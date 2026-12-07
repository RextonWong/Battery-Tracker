using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BatteryTracker
{
    internal sealed class DeviceWindow : Form
    {
        private readonly Settings settings;
        private readonly ListView list = new ListView();
        private readonly ImageList deviceImages = new ImageList { ImageSize = new Size(20, 20), ColorDepth = ColorDepth.Depth32Bit };
        private readonly Label status = new Label();
        private readonly Button pin = new Button { AutoSize = true };
        private readonly Button nickname = new Button { Text = "Edit nickname…", AutoSize = true };
        private readonly Button errors = new Button { Text = "Check details…", AutoSize = true, Visible = false };
        private readonly CheckBox startup = new CheckBox { Text = "Start with Windows", AutoSize = true };
        private string errorText;
        private bool updatingStartup;

        internal DeviceWindow(Settings settings, Action refresh, Action<Peripheral> editNickname, Action<Peripheral> togglePin)
        {
            this.settings = settings;
            Text = "Battery Tracker";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(650, 300);
            MinimumSize = new Size(475, 250);
            AutoScaleMode = AutoScaleMode.Dpi;

            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.HideSelection = false;
            list.AccessibleName = "Connected devices";
            list.SmallImageList = deviceImages;
            // Create the native image list so each Add copies the bitmap before it is disposed.
            GC.KeepAlive(deviceImages.Handle);
            foreach (DeviceKind kind in Enum.GetValues(typeof(DeviceKind)))
            {
                foreach (ChargeLevel level in Enum.GetValues(typeof(ChargeLevel)))
                {
                    using (var image = TrayGraphics.CreateDeviceImage(kind, level))
                        deviceImages.Images.Add(TrayGraphics.ImageKey(kind, level), image);
                }
            }
            list.Dock = DockStyle.Fill;
            list.Columns.Add("Device", 330);
            list.Columns.Add("Connection", 145);
            list.Columns.Add("Battery", 140);
            list.Resize += delegate
            {
                int width = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
                if (width > 300) list.Columns[0].Width = Math.Max(100, width - list.Columns[1].Width - list.Columns[2].Width);
            };
            list.SelectedIndexChanged += delegate { RefreshSelection(); };
            list.ItemActivate += delegate { if (Selected != null) editNickname(Selected); };
            nickname.Click += delegate { if (Selected != null) editNickname(Selected); };
            pin.Click += delegate { if (Selected != null) togglePin(Selected); };
            errors.Click += delegate { MessageBox.Show(this, errorText, "Battery Tracker checks"); };

            var refreshButton = new Button { Text = "Refresh now", AutoSize = true };
            refreshButton.Click += delegate { refresh(); };
            startup.CheckedChanged += delegate
            {
                if (updatingStartup) return;
                try { settings.SetStartup(startup.Checked); }
                catch (Exception error)
                {
                    MessageBox.Show(this, error.Message, "Could not change startup setting");
                    RefreshStartup();
                }
            };

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            actions.Controls.AddRange(new Control[] { refreshButton, pin, nickname, errors });
            var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            status.AutoSize = true;
            status.Margin = new Padding(12, 5, 0, 0);
            footer.Controls.AddRange(new Control[] { startup, status });

            var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(list, 0, 0);
            layout.Controls.Add(actions, 0, 1);
            layout.Controls.Add(footer, 0, 2);
            Controls.Add(layout);
            RefreshSelection();
        }

        private Peripheral Selected
        {
            get { return list.SelectedItems.Count == 0 ? null : (Peripheral)list.SelectedItems[0].Tag; }
        }

        internal void UpdateDevices(Snapshot snapshot, Func<Peripheral, string> label, string startupError)
        {
            string selectedId = Selected == null ? null : Selected.Id;
            if (snapshot != null)
            {
                var rows = snapshot.Devices.Select(device => new ListViewItem(
                    new[] { label(device), device.Connection, device.BatteryText },
                    TrayGraphics.ImageKey(device.Kind, TrayGraphics.LevelFor(device.Battery))) { Tag = device }).ToArray();

                bool changed = rows.Length != list.Items.Count;
                for (int i = 0; !changed && i < rows.Length; i++)
                {
                    var old = list.Items[i];
                    changed = ((Peripheral)old.Tag).Id != ((Peripheral)rows[i].Tag).Id || old.ImageKey != rows[i].ImageKey ||
                        !old.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(item => item.Text)
                            .SequenceEqual(rows[i].SubItems.Cast<ListViewItem.ListViewSubItem>().Select(item => item.Text));
                }

                if (changed)
                {
                    list.BeginUpdate();
                    try
                    {
                        list.Items.Clear();
                        list.Items.AddRange(rows);
                        var selected = rows.FirstOrDefault(item => ((Peripheral)item.Tag).Id == selectedId);
                        if (selected != null) selected.Selected = true;
                    }
                    finally { list.EndUpdate(); }
                }
            }

            var messages = snapshot == null ? new string[0] : snapshot.Errors;
            if (startupError != null) messages = messages.Concat(new[] { startupError }).ToArray();
            errorText = string.Join(Environment.NewLine, messages);
            errors.Visible = messages.Length > 0;
            status.Text = snapshot == null ? "Checking connected devices…" : snapshot.Devices.Length == 0
                ? "No connected devices detected" : "";
            RefreshSelection();
            RefreshStartup();
        }

        private void RefreshSelection()
        {
            var device = Selected;
            bool isPinned = device != null && settings.IsPinned(device.Id);
            pin.Text = isPinned ? "Unpin from tray" : "Pin to tray";
            pin.Enabled = nickname.Enabled = device != null;
        }

        private void RefreshStartup()
        {
            updatingStartup = true;
            try { startup.Checked = settings.StartsWithWindows; }
            finally { updatingStartup = false; }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) deviceImages.Dispose();
        }
    }
}
