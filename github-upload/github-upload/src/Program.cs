using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace BatteryTracker
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--scan")
            {
                using (var writer = new StreamWriter(args[1]))
                {
                    try
                    {
                        var snapshot = new DeviceMonitor().Refresh();
                        foreach (var device in snapshot.Devices)
                            writer.WriteLine("{0} | {1} | {2} | {3}", device.Name, device.Connection, device.BatteryText, device.Kind);
                        foreach (var error in snapshot.Errors)
                            writer.WriteLine("Check failed: " + error);
                        return snapshot.Errors.Length == 0 ? 0 : 1;
                    }
                    catch (Exception error)
                    {
                        writer.WriteLine(error);
                        return 1;
                    }
                }
            }

            bool firstInstance;
            using (var mutex = new Mutex(true, @"Local\BatteryTracker.Tray", out firstInstance))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\BatteryTracker.Show"))
            {
                bool showOnStart = args.Length != 1 || args[0] != "--background";
                if (!firstInstance)
                {
                    if (showOnStart) show.Set();
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApplication(show, showOnStart));
            }
            return 0;
        }
    }
}
