using System;
using System.Threading;
using System.Windows;

namespace NetworkToggle
{
    static class Program
    {
        const string InstanceName = "NetworkToggle.SingleInstance";
        const string ShowSignalName = "NetworkToggle.Show";

        [STAThread]
        static void Main()
        {
            // Opening the app while it's already in the tray shows the running copy instead of a second icon.
            bool firstInstance;
            Mutex instance = new Mutex(true, InstanceName, out firstInstance);
            EventWaitHandle showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSignalName);
            if (!firstInstance)
            {
                showSignal.Set();
                return;
            }

            MainWindow window = new MainWindow();
            Thread listener = new Thread(delegate()
            {
                while (showSignal.WaitOne())
                {
                    window.Dispatcher.BeginInvoke(new Action(window.ShowFromTray));
                }
            });
            listener.IsBackground = true;
            listener.Start();

            new Application().Run(window);
            GC.KeepAlive(instance);
        }
    }
}
