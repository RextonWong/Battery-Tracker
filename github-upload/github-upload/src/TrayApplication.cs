using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Devices.Enumeration;

namespace BatteryTracker
{
    internal sealed class TrayApplication : ApplicationContext
    {
        private readonly Settings settings = new Settings();
        private readonly DeviceMonitor monitor = new DeviceMonitor();
        private readonly Icon appIcon = TrayGraphics.CreateAppIcon();
        private readonly NotifyIcon tray;
        private readonly ContextMenuStrip trayMenu;
        private readonly Timer timer;
        private readonly System.Threading.EventWaitHandle showRequested;
        private readonly bool showOnStart;
        private System.Threading.RegisteredWaitHandle showRegistration;
        private readonly List<DeviceWatcher> watchers = new List<DeviceWatcher>();
        private DeviceWindow deviceWindow;
        private readonly Dictionary<string, PinnedIcon> pinned = new Dictionary<string, PinnedIcon>();
        private Snapshot snapshot;
        private bool refreshing;
        private bool exiting;
        private string startupError;

        private sealed class PinnedIcon : IDisposable
        {
            public readonly NotifyIcon Tray;
            private Icon icon;
            private ChargeLevel level;
            private DeviceKind kind;
            private bool lightTaskbar;

            public PinnedIcon(NotifyIcon tray)
            {
                Tray = tray;
            }

            public void Update(string text, int? percent, DeviceKind deviceKind, bool useLightTaskbar)
            {
                Tray.Text = TrayGraphics.Tooltip(text);
                ChargeLevel nextLevel = TrayGraphics.LevelFor(percent);
                if (icon != null && level == nextLevel && kind == deviceKind && lightTaskbar == useLightTaskbar) return;

                Icon old = icon;
                icon = TrayGraphics.CreatePinnedIcon(deviceKind, nextLevel, useLightTaskbar);
                level = nextLevel;
                kind = deviceKind;
                lightTaskbar = useLightTaskbar;
                Tray.Icon = icon;
                Tray.Visible = true;
                if (old != null) old.Dispose();
            }

            public void Dispose()
            {
                Tray.ContextMenuStrip = null;
                Tray.Dispose();
                if (icon != null) icon.Dispose();
            }
        }

        public TrayApplication(System.Threading.EventWaitHandle showRequested, bool showOnStart)
        {
            this.showRequested = showRequested;
            this.showOnStart = showOnStart;
            try { settings.InitializeStartup(); }
            catch (Exception error) { startupError = "Startup setting: " + error.Message; }

            trayMenu = new ContextMenuStrip { ShowImageMargin = false };
            trayMenu.Opening += delegate { FillMenu(trayMenu); };
            tray = CreateTrayIcon();
            tray.Icon = appIcon;
            tray.Text = "Battery Tracker";
            tray.Visible = true;
            timer = new Timer { Interval = 2000 };
            timer.Tick += delegate { Refresh(); };
            timer.Start();
            Application.Idle += StartMonitoring;
        }

        private void StartMonitoring(object sender, EventArgs args)
        {
            Application.Idle -= StartMonitoring;
            var ui = System.Threading.SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            showRegistration = System.Threading.ThreadPool.RegisterWaitForSingleObject(showRequested,
                (state, timedOut) => ui.Post(ignored => ShowDevices(), null), null, -1, false);
            if (showOnStart) ShowDevices();
            foreach (bool le in new[] { false, true })
            {
                try
                {
                    watchers.Add(DeviceMonitor.WatchConnections(le, () => ui.Post(state => Refresh(), null)));
                }
                catch (UnauthorizedAccessException) { } // The timer retries checks if a watcher cannot be started.
                catch (COMException) { }
            }
            Refresh();
        }

        private NotifyIcon CreateTrayIcon()
        {
            var icon = new NotifyIcon { ContextMenuStrip = trayMenu };
            icon.MouseClick += delegate(object sender, MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Left) ShowDevices();
            };
            return icon;
        }

        private async void Refresh()
        {
            if (refreshing || exiting) return;
            refreshing = true;
            try
            {
                var next = await Task.Run(() => monitor.Refresh());
                if (exiting) return;
                if (!SameSnapshot(snapshot, next)) snapshot = next;
                UpdateTray();
                if (deviceWindow != null) deviceWindow.UpdateDevices(snapshot, Label, startupError);
            }
            catch (Exception error)
            {
                if (exiting) return;
                snapshot = new Snapshot {
                    Devices = snapshot == null ? new Peripheral[0] : snapshot.Devices,
                    Errors = new[] { error.Message }
                };
                if (deviceWindow != null) deviceWindow.UpdateDevices(snapshot, Label, startupError);
            }
            finally { refreshing = false; }
        }

        private static bool SameSnapshot(Snapshot first, Snapshot second)
        {
            if (first == null || first.Devices.Length != second.Devices.Length || !first.Errors.SequenceEqual(second.Errors))
                return false;

            return first.Devices.Zip(second.Devices, (a, b) =>
                a.Id == b.Id && a.Name == b.Name && a.Connection == b.Connection && a.Battery == b.Battery &&
                a.Kind == b.Kind).All(equal => equal);
        }

        private void UpdateTray()
        {
            var devices = snapshot.Devices.Where(device => settings.IsPinned(device.Id)).ToArray();
            var visible = new HashSet<string>(devices.Select(device => device.Id));
            foreach (string key in pinned.Keys.Where(id => !visible.Contains(id)).ToArray())
            {
                pinned[key].Dispose();
                pinned.Remove(key);
            }

            bool lightTaskbar = devices.Length > 0 && settings.UsesLightTaskbar();
            foreach (var device in devices)
            {
                PinnedIcon icon;
                if (!pinned.TryGetValue(device.Id, out icon))
                {
                    icon = new PinnedIcon(CreateTrayIcon());
                    pinned.Add(device.Id, icon);
                }
                icon.Update(device.BatteryText + " · " + Label(device), device.Battery, device.Kind, lightTaskbar);
            }
        }

        private void ShowDevices()
        {
            if (exiting) return;
            if (deviceWindow == null)
            {
                var window = new DeviceWindow(settings, Refresh, EditNickname, TogglePin);
                window.FormClosed += delegate { deviceWindow = null; };
                deviceWindow = window;
                window.UpdateDevices(snapshot, Label, startupError);
                window.Show();
            }
            deviceWindow.WindowState = FormWindowState.Normal;
            deviceWindow.Activate();
        }

        private void FillMenu(ContextMenuStrip menu)
        {
            var oldItems = menu.Items.Cast<ToolStripItem>().ToArray();
            menu.Items.Clear();
            foreach (var item in oldItems) item.Dispose();
            if (snapshot == null)
                menu.Items.Add(new ToolStripMenuItem("Checking connected devices…") { Enabled = false });
            else if (snapshot.Devices.Length == 0)
                menu.Items.Add(new ToolStripMenuItem("No connected devices detected") { Enabled = false });
            else
            {
                foreach (var device in snapshot.Devices)
                {
                    var item = new ToolStripMenuItem(EscapeMenuText(Label(device)) + "  ·  " + device.BatteryText);
                    item.DropDownItems.Add(new ToolStripMenuItem(device.Connection) { Enabled = false });
                    var pin = new ToolStripMenuItem("Pin battery icon to tray") { Checked = settings.IsPinned(device.Id) };
                    pin.Click += delegate { TogglePin(device); };
                    item.DropDownItems.Add(pin);
                    item.DropDownItems.Add("Edit nickname…", null, delegate { EditNickname(device); });
                    menu.Items.Add(item);
                }
            }

            var errors = snapshot == null ? new string[0] : snapshot.Errors;
            if (startupError != null) errors = errors.Concat(new[] { startupError }).ToArray();
            if (errors.Length > 0)
            {
                string message = string.Join(Environment.NewLine, errors);
                menu.Items.Add("View check errors…", null, delegate
                {
                    MessageBox.Show(message, "Battery Tracker", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                });
            }

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Open device list", null, delegate { ShowDevices(); });
            var startup = new ToolStripMenuItem("Start with Windows") { Checked = settings.StartsWithWindows };
            startup.Click += delegate
            {
                try { settings.SetStartup(!settings.StartsWithWindows); startupError = null; }
                catch (Exception error) { MessageBox.Show(error.Message, "Could not change startup setting"); }
            };
            menu.Items.Add(startup);
            menu.Items.Add("Refresh now", null, delegate { Refresh(); });
            menu.Items.Add("Exit", null, delegate { trayMenu.BeginInvoke((Action)ExitThread); });
        }

        private void TogglePin(Peripheral device)
        {
            settings.SetPinned(device.Id, !settings.IsPinned(device.Id));
            UpdateTray();
            if (deviceWindow != null) deviceWindow.UpdateDevices(snapshot, Label, startupError);
        }

        private string Label(Peripheral device)
        {
            string nickname = settings.Nickname(device.Id);
            if (nickname.Length > 0) return device.Name + " · " + nickname;

            var sameModel = snapshot.Devices.Where(other =>
                string.Equals(other.Name, device.Name, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            if (sameModel.Length < 2) return device.Name;

            var sameConnection = sameModel.Where(other => other.Connection == device.Connection)
                .OrderBy(other => other.Id, StringComparer.Ordinal).ToArray();
            if (sameConnection.Length == 1) return device.Name + " · " + device.Connection;
            return device.Name + " · " + device.Connection + " " + (Array.IndexOf(sameConnection, device) + 1);
        }

        private static string EscapeMenuText(string name)
        {
            return name.Replace("&", "&&");
        }

        private void EditNickname(Peripheral device)
        {
            using (var dialog = new Form { Text = "Edit nickname", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                StartPosition = FormStartPosition.CenterScreen, ShowInTaskbar = true, TopMost = true })
            {
                var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12) };
                var label = new Label { Text = device.Name, AutoSize = true };
                var input = new TextBox { Width = 300, Text = settings.Nickname(device.Id), MaxLength = 32, AccessibleName = "Nickname" };
                var save = new Button { Text = "Save", DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
                var buttons = new FlowLayoutPanel { AutoSize = true };
                buttons.Controls.AddRange(new Control[] { save, cancel });
                layout.Controls.AddRange(new Control[] { label, input, buttons });
                dialog.Controls.Add(layout);
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = input;
                if (dialog.ShowDialog() != DialogResult.OK) return;
                settings.SetNickname(device.Id, input.Text.Trim());
                UpdateTray();
                if (deviceWindow != null) deviceWindow.UpdateDevices(snapshot, Label, startupError);
            }
        }

        protected override void ExitThreadCore()
        {
            exiting = true;
            Application.Idle -= StartMonitoring;
            if (showRegistration != null) showRegistration.Unregister(null);
            timer.Dispose();
            foreach (var watcher in watchers)
            {
                if (watcher.Status == DeviceWatcherStatus.Started || watcher.Status == DeviceWatcherStatus.EnumerationCompleted)
                    watcher.Stop();
            }
            if (deviceWindow != null) deviceWindow.Close();
            foreach (var icon in pinned.Values) icon.Dispose();
            tray.ContextMenuStrip = null;
            tray.Dispose();
            trayMenu.Dispose();
            appIcon.Dispose();
            base.ExitThreadCore();
        }
    }

}
