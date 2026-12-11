using System;
using System.Net.NetworkInformation;

namespace NetworkToggle
{
    static class NetworkTests
    {
        static readonly string[] Stores = { "ActiveStore", "PersistentStore" };

        static int failures;

        static void Check(string name, object expected, object actual)
        {
            if (Equals(expected, actual)) return;
            failures++;
            Console.WriteLine("FAILED: " + name);
            Console.WriteLine("  expected: " + expected);
            Console.WriteLine("  actual:   " + actual);
        }

        static void CheckAdapter(string description, NetworkInterfaceType type, LinkKind kind, string title)
        {
            LinkKind actual = Network.Classify(type, description);
            Check(description + " kind", kind, actual);
            Check(description + " title", title, Network.TitleFor(actual, description));
        }

        static string Command(string quotedAlias, string family, string store, string settings)
        {
            return "Set-NetIPInterface -InterfaceAlias " + quotedAlias + " -AddressFamily " + family
                + " -PolicyStore " + store + " " + settings + " -ErrorAction SilentlyContinue;";
        }

        // Checks that the script sets these settings for the family in both the live and saved stores.
        static void CheckSets(string name, string script, string quotedAlias, string family, string settings)
        {
            foreach (string store in Stores)
            {
                Check(name + " (" + family + ", " + store + ")", true,
                    script.Contains(Command(quotedAlias, family, store, settings)));
            }
        }

        static void CheckMetric(string name, string script, string quotedAlias, int metric)
        {
            string settings = "-AutomaticMetric Disabled -InterfaceMetric " + metric;
            CheckSets(name, script, quotedAlias, "IPv4", settings);
            CheckSets(name, script, quotedAlias, "IPv6", settings);
        }

        static int Main()
        {
            CheckAdapter("Intel(R) I211 Gigabit Network Connection", NetworkInterfaceType.Ethernet, LinkKind.Ethernet, "Ethernet");
            CheckAdapter("Realtek USB GbE Family Controller #2", NetworkInterfaceType.Ethernet, LinkKind.Ethernet, "USB Ethernet");
            CheckAdapter("Intel(R) Dual Band Wireless-AC 3165", NetworkInterfaceType.Wireless80211, LinkKind.WiFi, "Wi-Fi");
            CheckAdapter("Apple Mobile Device Ethernet", NetworkInterfaceType.Ethernet, LinkKind.Tethering, "USB Tethering");
            CheckAdapter("Remote NDIS based Internet Sharing Device", NetworkInterfaceType.Ethernet, LinkKind.Tethering, "USB Tethering");
            CheckAdapter("SAMSUNG Mobile USB Remote NDIS Network Device", NetworkInterfaceType.Ethernet, LinkKind.Tethering, "USB Tethering");

            Check("Hyper-V adapter is skipped", true, Network.IsSkipped("Hyper-V Virtual Ethernet Adapter"));
            Check("Wi-Fi Direct adapter is skipped", true, Network.IsSkipped("Microsoft Wi-Fi Direct Virtual Adapter"));
            Check("Bluetooth adapter is skipped", true, Network.IsSkipped("Bluetooth Device (Personal Area Network)"));
            Check("Real adapter is kept", false, Network.IsSkipped("Intel(R) I211 Gigabit Network Connection"));

            string withIPv6 = Network.PriorityScript("Wi-Fi", new[] { "Ethernet" }, true);
            CheckMetric("Chosen adapter gets the top priority", withIPv6, "'Wi-Fi'", 1);
            CheckMetric("Other adapters go on standby", withIPv6, "'Ethernet'", 1000);
            CheckSets("Chosen adapter keeps its IPv6 route", withIPv6, "'Wi-Fi'", "IPv6", "-IgnoreDefaultRoutes Disabled");
            CheckSets("Others keep their IPv6 route when the choice has IPv6", withIPv6, "'Ethernet'", "IPv6", "-IgnoreDefaultRoutes Disabled");
            Check("No IPv6 route is removed when the choice has IPv6", false, withIPv6.Contains("Remove-NetRoute"));

            string ipv4Only = Network.PriorityScript("Ethernet 4", new[] { "Ethernet" }, false);
            CheckMetric("IPv4-only phone gets the top priority", ipv4Only, "'Ethernet 4'", 1);
            CheckSets("IPv4-only phone keeps its IPv6 setting", ipv4Only, "'Ethernet 4'", "IPv6", "-IgnoreDefaultRoutes Disabled");
            CheckSets("Others ignore IPv6 routes when the choice has none", ipv4Only, "'Ethernet'", "IPv6", "-IgnoreDefaultRoutes Enabled");
            Check("Others lose their current IPv6 route when the choice has none", true,
                ipv4Only.Contains("Remove-NetRoute -InterfaceAlias 'Ethernet' -DestinationPrefix '::/0' -Confirm:$false -ErrorAction SilentlyContinue;"));
            int saved = ipv4Only.IndexOf("Set-ItemProperty -Path 'HKLM:\\SOFTWARE\\NetworkToggle\\IPv6Gateways' -Name 'Ethernet' -Value $route.NextHop");
            Check("A dropped IPv6 gateway is saved before the route is removed", true,
                saved >= 0 && saved < ipv4Only.IndexOf("Remove-NetRoute"));
            Check("A saved IPv6 gateway is put back when IPv6 is used again", true,
                withIPv6.Contains("New-NetRoute -InterfaceAlias 'Ethernet' -DestinationPrefix '::/0' -NextHop $hop -PolicyStore ActiveStore -ValidLifetime (New-TimeSpan -Minutes 30)"));
            Check("A put-back gateway is forgotten", true,
                withIPv6.Contains("Remove-ItemProperty -Path 'HKLM:\\SOFTWARE\\NetworkToggle\\IPv6Gateways' -Name 'Ethernet'"));
            Check("Restore puts saved IPv6 gateways back", true,
                Network.RestoreScript(new[] { "Ethernet" }).Contains("New-NetRoute -InterfaceAlias 'Ethernet' -DestinationPrefix '::/0' -NextHop $hop"));

            CheckMetric("Apostrophes in adapter names are escaped",
                Network.PriorityScript("Sam's LAN", new string[0], true), "'Sam''s LAN'", 1);

            string restore = Network.RestoreScript(new[] { "Ethernet" });
            CheckSets("Restore turns automatic metrics back on", restore, "'Ethernet'", "IPv4", "-AutomaticMetric Enabled");
            CheckSets("Restore turns automatic metrics back on", restore, "'Ethernet'", "IPv6", "-AutomaticMetric Enabled");
            CheckSets("Restore turns IPv6 routes back on", restore, "'Ethernet'", "IPv6", "-IgnoreDefaultRoutes Disabled");

            Check("Release tag is read", new Version(1, 0, 1), Updates.ParseTag("{\"name\": \"x\", \"tag_name\": \"v1.0.1\", \"draft\": false}"));
            Check("Release tag without v is read", new Version(2, 3), Updates.ParseTag("{\"tag_name\":\"2.3\"}"));
            Check("Missing release gives no version", null, Updates.ParseTag("{\"message\": \"Not Found\"}"));
            Check("Newer release is offered", true, Updates.IsNewer(new Version(1, 0, 1), new Version(1, 0, 0, 0)));
            Check("Same release is not offered", false, Updates.IsNewer(new Version(1, 0, 0), new Version(1, 0, 0, 0)));
            Check("Older release is not offered", false, Updates.IsNewer(new Version(0, 9), new Version(1, 0, 0, 0)));
            Check("Version is shown with three parts", "1.2.0", Updates.Display(new Version(1, 2, 0, 0)));

            Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
            return failures == 0 ? 0 : 1;
        }
    }
}
