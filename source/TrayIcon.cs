using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using Forms = System.Windows.Forms;

namespace NetworkToggle
{
    // The icon in the notification area. Right-click it to open the app, check for updates or exit.
    class TrayIcon : IDisposable
    {
        const int MessageMilliseconds = 5000;

        readonly Forms.NotifyIcon icon;

        public event EventHandler OpenRequested;
        public event EventHandler CheckForUpdatesRequested;
        public event EventHandler ExitRequested;
        public event EventHandler MessageClicked;

        public TrayIcon()
        {
            Forms.ToolStripMenuItem open = new Forms.ToolStripMenuItem("Open Network Toggle", null, delegate { Raise(OpenRequested); });
            open.Font = new Font(open.Font, FontStyle.Bold);

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            menu.Items.Add(open);
            menu.Items.Add("Check for updates", null, delegate { Raise(CheckForUpdatesRequested); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Raise(ExitRequested); });

            icon = new Forms.NotifyIcon
            {
                Icon = LoadIcon(),
                Text = "Network Toggle",
                ContextMenuStrip = menu,
                Visible = true
            };
            icon.MouseClick += (sender, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left) Raise(OpenRequested);
            };
            icon.BalloonTipClicked += delegate { Raise(MessageClicked); };
        }

        static Icon LoadIcon()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            {
                return new Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
        }

        void Raise(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void ShowMessage(string title, string text)
        {
            icon.ShowBalloonTip(MessageMilliseconds, title, text, Forms.ToolTipIcon.None);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }
}
