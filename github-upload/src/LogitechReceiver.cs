using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace BatteryTracker
{
    internal sealed class LogitechReceiver
    {
        private const string SupportedInterface = "HID#VID_046D&PID_C53F&MI_02&COL02#";
        private const byte Slot = 1;
        private const int MissesBeforeRemoval = 3;
        private readonly Dictionary<string, ReceiverState> receivers =
            new Dictionary<string, ReceiverState>(StringComparer.OrdinalIgnoreCase);

        private sealed class ReceiverState
        {
            public Peripheral Device;
            public int Misses;
        }

        internal Peripheral[] Refresh(List<string> errors)
        {
            string[] paths;
            try
            {
                paths = WindowsDevices.HidInterfaces()
                    .Where(path => path.IndexOf(SupportedInterface, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (InvalidOperationException error)
            {
                errors.Add("2.4 GHz: " + error.Message);
                return OnlineDevices();
            }

            foreach (string path in receivers.Keys.Except(paths, StringComparer.OrdinalIgnoreCase).ToArray())
                receivers.Remove(path);

            foreach (string path in paths)
            {
                ReceiverState state;
                if (!receivers.TryGetValue(path, out state))
                {
                    state = new ReceiverState();
                    receivers.Add(path, state);
                }

                Peripheral device = null;
                try { device = ReadDevice(path, state.Device); }
                catch (Exception error)
                {
                    if (!(error is IOException || error is Win32Exception || error is UnauthorizedAccessException)) throw;
                    errors.Add("Logitech LIGHTSPEED: " + error.Message);
                }

                if (device != null)
                {
                    state.Device = device;
                    state.Misses = 0;
                }
                else if (state.Device != null && ++state.Misses >= MissesBeforeRemoval)
                {
                    state.Device = null;
                }
            }
            return OnlineDevices();
        }

        private Peripheral[] OnlineDevices()
        {
            return receivers.Values.Select(state => state.Device).Where(device => device != null).ToArray();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security,
            uint creation, uint flags, IntPtr template);

        private static Peripheral ReadDevice(string path, Peripheral previous)
        {
            using (var handle = CreateFile(path, 0xc0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero))
            {
                if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                using (var stream = new FileStream(handle, FileAccess.ReadWrite, 20, true))
                {
                    // Legacy Battery Status (0x1000) is the feature observed on the G304.
                    byte[] root = Query(stream, 0, 0x0b, 0x10, 0x00);
                    if (root == null) return null;

                    byte[] level = null;
                    if (root[4] != 0)
                        level = Query(stream, root[4], 0x0b, 0, 0);
                    else
                    {
                        root = Query(stream, 0, 0x0b, 0x10, 0x04);
                        if (root != null && root[4] != 0) level = Query(stream, root[4], 0x1b, 0, 0);
                    }

                    string model = previous == null || previous.Name == "Logitech LIGHTSPEED device"
                        ? ReadName(stream) : previous.Name;
                    if (model == null) model = "Logitech LIGHTSPEED device";
                    if (!model.StartsWith("Logitech", StringComparison.OrdinalIgnoreCase)) model = "Logitech " + model;
                    int? battery = level == null && previous != null ? previous.Battery : null;
                    if (level != null && level[4] <= 100) battery = level[4];
                    return new Peripheral(DeviceMonitor.StableId("lightspeed", path), model, "2.4 GHz LIGHTSPEED", battery,
                        DeviceKinds.Detect(model, null, null));
                }
            }
        }

        private static string ReadName(FileStream stream)
        {
            var root = Query(stream, 0, 0x0b, 0, 5);
            if (root == null || root[4] == 0) return null;
            var length = Query(stream, root[4], 0x0b, 0, 0);
            if (length == null || length[4] == 0 || length[4] > 100) return null;

            var name = new byte[length[4]];
            for (int offset = 0; offset < name.Length; offset += 16)
            {
                var part = Query(stream, root[4], 0x1b, (byte)offset, 0);
                if (part == null) return null;
                Array.Copy(part, 4, name, offset, Math.Min(16, name.Length - offset));
            }
            return Encoding.UTF8.GetString(name).Trim('\0', ' ');
        }

        private static byte[] Query(FileStream stream, byte index, byte function, byte first, byte second)
        {
            const int reportLength = 20;
            var request = new byte[reportLength];
            request[0] = 0x11; // Long HID++ report.
            request[1] = Slot;
            request[2] = index;
            request[3] = function;
            request[4] = first;
            request[5] = second;
            using (var timeout = new CancellationTokenSource(750))
            {
                try
                {
                    stream.WriteAsync(request, 0, request.Length, timeout.Token).GetAwaiter().GetResult();
                    stream.Flush();
                    for (int packet = 0; packet < 16; packet++)
                    {
                        var reply = new byte[reportLength];
                        int count = stream.ReadAsync(reply, 0, reply.Length, timeout.Token).GetAwaiter().GetResult();
                        if (count < 8 || reply[1] != Slot) continue;
                        if (reply[2] == index && reply[3] == function) return reply;
                        if ((reply[2] == 0xff || reply[2] == 0x8f) && reply[3] == index && reply[4] == function)
                            return null;
                    }
                }
                catch (OperationCanceledException) { }
            }
            return null;
        }
    }
}
