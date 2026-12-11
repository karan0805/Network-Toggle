using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace NetworkToggle
{
    public enum LinkKind { Ethernet, WiFi, Tethering }

    public class Link
    {
        public string Id;
        public string Alias;
        public string Title;
        public LinkKind Kind;
        public bool Connected;
        public long Speed;
        public NetworkInterface Adapter;
    }

    static class Network
    {
        const string TestAddress = "1.1.1.1";
        const int PreferredMetric = 1;
        // Windows adds each route's own metric to the interface metric, and a gateway can carry 50 or
        // more, so standby connections need a value well above any route metric to stay behind.
        const int StandbyMetric = 1000;
        const string SavedGatewaysKey = @"HKLM:\SOFTWARE\NetworkToggle\IPv6Gateways";
        const int RestoredRouteMinutes = 30;
        const int MaxLinks = 5;

        static readonly string[] PolicyStores = { "ActiveStore", "PersistentStore" };

        static readonly string[] SkippedAdapters = { "Virtual", "Bluetooth", "Hyper-V", "TAP", "VPN", "Loopback" };
        static readonly string[] PhoneAdapters = { "Apple Mobile Device", "iPhone", "Remote NDIS", "RNDIS", "Internet Sharing", "Tether", "Android" };

        static bool Mentions(string text, IEnumerable<string> words)
        {
            return words.Any(word => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        internal static bool IsSkipped(string description)
        {
            return Mentions(description, SkippedAdapters);
        }

        static bool IsListed(NetworkInterface adapter)
        {
            return (adapter.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                    || adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                && !IsSkipped(adapter.Description);
        }

        internal static LinkKind Classify(NetworkInterfaceType type, string description)
        {
            if (type == NetworkInterfaceType.Wireless80211) return LinkKind.WiFi;
            return Mentions(description, PhoneAdapters) ? LinkKind.Tethering : LinkKind.Ethernet;
        }

        internal static string TitleFor(LinkKind kind, string description)
        {
            if (kind == LinkKind.WiFi) return "Wi-Fi";
            if (kind == LinkKind.Tethering) return "USB Tethering";
            return Mentions(description, new[] { "USB" }) ? "USB Ethernet" : "Ethernet";
        }

        static bool HasGateway(NetworkInterface adapter)
        {
            return adapter != null
                && adapter.OperationalStatus == OperationalStatus.Up
                && adapter.GetIPProperties().GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
        }

        static bool HasIPv6Gateway(NetworkInterface adapter)
        {
            return adapter != null
                && adapter.OperationalStatus == OperationalStatus.Up
                && adapter.GetIPProperties().GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetworkV6 && !g.Address.Equals(IPAddress.IPv6Any));
        }

        static Link ToLink(NetworkInterface adapter)
        {
            LinkKind kind = Classify(adapter.NetworkInterfaceType, adapter.Description);
            return new Link
            {
                Id = adapter.Id,
                Alias = adapter.Name,
                Title = TitleFor(kind, adapter.Description),
                Kind = kind,
                Connected = HasGateway(adapter),
                Speed = adapter.Speed,
                Adapter = adapter
            };
        }

        public static List<Link> Links()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(IsListed)
                .Select(ToLink)
                .Where(link => link.Connected || link.Kind == LinkKind.WiFi)
                .OrderBy(link => link.Kind)
                .ThenBy(link => link.Alias)
                .Take(MaxLinks)
                .ToList();
        }

        public static string ActiveId()
        {
            IPAddress local;
            try
            {
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Connect(IPAddress.Parse(TestAddress), 53);
                    local = ((IPEndPoint)socket.LocalEndPoint).Address;
                }
            }
            catch (SocketException)
            {
                return null;
            }

            NetworkInterface active = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n =>
                n.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(local)));
            return active == null ? null : active.Id;
        }

        public static string Use(Link link)
        {
            List<string> others = ListedAliases().Where(alias => alias != link.Alias).ToList();
            RunPowerShell(PriorityScript(link.Alias, others, HasIPv6Gateway(link.Adapter)));
            return WaitFor(() => ActiveId() == link.Id, 5) ? null : "Windows did not switch. Please try again.";
        }

        public static void RestoreDefaults()
        {
            RunPowerShell(RestoreScript(ListedAliases()));
        }

        public static string OpenWifiList()
        {
            try
            {
                Process.Start(new ProcessStartInfo("ms-availablenetworks:") { UseShellExecute = true });
                return "Pick a network in the Windows Wi-Fi list.";
            }
            catch (Win32Exception)
            {
                return "Connect to Wi-Fi from the Windows taskbar.";
            }
        }

        static IEnumerable<string> ListedAliases()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(IsListed).Select(n => n.Name);
        }

        // Phones usually tether over IPv4 only. If the chosen connection has no IPv6 route,
        // the others must drop theirs too, or IPv6 sites keep using the old connection.
        internal static string PriorityScript(string preferred, IEnumerable<string> others, bool preferredHasIPv6)
        {
            StringBuilder script = new StringBuilder(SetMetric(preferred, PreferredMetric));
            script.Append(UseIPv6DefaultRoute(preferred));
            foreach (string alias in others)
            {
                script.Append(SetMetric(alias, StandbyMetric));
                script.Append(preferredHasIPv6 ? UseIPv6DefaultRoute(alias) : DropIPv6DefaultRoute(alias));
            }
            return script.ToString();
        }

        internal static string RestoreScript(IEnumerable<string> aliases)
        {
            StringBuilder script = new StringBuilder();
            foreach (string alias in aliases)
            {
                script.Append(SetInterface(alias, "IPv4", "-AutomaticMetric Enabled"));
                script.Append(SetInterface(alias, "IPv6", "-AutomaticMetric Enabled"));
                script.Append(UseIPv6DefaultRoute(alias));
            }
            return script.ToString();
        }

        // Windows only brings a removed IPv6 route back when the router next announces itself, which
        // can take many minutes. So the route's gateway is saved when it is dropped and put back here.
        // The restored route expires, so the router's own announcements take over and a stale gateway can't linger.
        static string UseIPv6DefaultRoute(string alias)
        {
            string name = Quote(alias);
            return SetInterface(alias, "IPv6", "-IgnoreDefaultRoutes Disabled")
                + "$hop = (Get-ItemProperty -Path '" + SavedGatewaysKey + "' -Name " + name + " -ErrorAction SilentlyContinue)." + name + ";"
                + "if ($hop -and -not (Get-NetRoute -InterfaceAlias " + name + " -DestinationPrefix '::/0' -ErrorAction SilentlyContinue)"
                + " -and (Get-NetIPInterface -InterfaceAlias " + name + " -AddressFamily IPv6 -ErrorAction SilentlyContinue).ConnectionState -eq 'Connected')"
                + " { New-NetRoute -InterfaceAlias " + name + " -DestinationPrefix '::/0' -NextHop $hop -PolicyStore ActiveStore"
                + " -ValidLifetime (New-TimeSpan -Minutes " + RestoredRouteMinutes + ") -PreferredLifetime (New-TimeSpan -Minutes " + RestoredRouteMinutes + ")"
                + " -ErrorAction SilentlyContinue | Out-Null };"
                + "if ($hop) { Remove-ItemProperty -Path '" + SavedGatewaysKey + "' -Name " + name + " -ErrorAction SilentlyContinue };";
        }

        static string DropIPv6DefaultRoute(string alias)
        {
            string name = Quote(alias);
            return SetInterface(alias, "IPv6", "-IgnoreDefaultRoutes Enabled")
                + "$route = Get-NetRoute -InterfaceAlias " + name + " -DestinationPrefix '::/0' -ErrorAction SilentlyContinue | Select-Object -First 1;"
                + "if ($route) { New-Item -Path '" + SavedGatewaysKey + "' -Force | Out-Null;"
                + " Set-ItemProperty -Path '" + SavedGatewaysKey + "' -Name " + name + " -Value $route.NextHop };"
                + "Remove-NetRoute -InterfaceAlias " + name
                + " -DestinationPrefix '::/0' -Confirm:$false -ErrorAction SilentlyContinue;";
        }

        static string SetMetric(string alias, int metric)
        {
            string settings = "-AutomaticMetric Disabled -InterfaceMetric " + metric;
            return SetInterface(alias, "IPv4", settings) + SetInterface(alias, "IPv6", settings);
        }

        // Windows keeps the live and saved settings of each address family apart, and changing
        // the live ones did not keep IPv6 across a restart, so every family and store is set on its own.
        static string SetInterface(string alias, string family, string settings)
        {
            StringBuilder command = new StringBuilder();
            foreach (string store in PolicyStores)
            {
                command.Append("Set-NetIPInterface -InterfaceAlias " + Quote(alias) + " -AddressFamily " + family
                    + " -PolicyStore " + store + " " + settings + " -ErrorAction SilentlyContinue;");
            }
            return command.ToString();
        }

        static string Quote(string alias)
        {
            return "'" + alias.Replace("'", "''") + "'";
        }

        public static string WifiName()
        {
            ProcessStartInfo info = new ProcessStartInfo("netsh.exe", "wlan show interfaces")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using (Process process = Process.Start(info))
            {
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(5000);
                Match match = Regex.Match(output, @"^\s*SSID\s*:\s*(.+?)\s*$", RegexOptions.Multiline);
                return match.Success ? match.Groups[1].Value : null;
            }
        }

        static bool WaitFor(Func<bool> condition, int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                if (condition()) return true;
                Thread.Sleep(1000);
            }
            return condition();
        }

        static void RunPowerShell(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded);
        }

        static void Run(string file, string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process process = Process.Start(info))
            {
                process.WaitForExit(30000);
            }
        }
    }
}
