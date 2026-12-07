using System;
using System.Runtime.InteropServices;

namespace BatteryTracker
{
    internal static class WindowsDevices
    {
        private const int BufferSmall = 0x1a;

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid Format;
            public uint Id;
        }

        private static readonly PropertyKey BluetoothBattery = new PropertyKey {
            Format = new Guid("104ea319-6ee2-4701-bd47-8ddbf425bbe5"), Id = 2
        };
        private static readonly PropertyKey DeviceBattery = new PropertyKey {
            Format = new Guid("49cd1f76-5626-4b17-a4e8-18b4aa1a2213"), Id = 10
        };

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_ID_List_Size(out uint length, string filter, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_ID_List(string filter, [Out] char[] buffer, uint length, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_Interface_List_Size(out uint length, ref Guid kind, string id, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_Device_Interface_List(ref Guid kind, string id, [Out] char[] buffer, uint length, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Locate_DevNode(out uint handle, string id, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Get_DevNode_Property(uint handle, ref PropertyKey key, out uint type,
            [Out] byte[] value, ref uint length, uint flags);

        internal static string[] PresentIds(string enumerator)
        {
            const uint flags = 0x101; // Filter by enumerator and include only present nodes.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint length;
                Check(CM_Get_Device_ID_List_Size(out length, enumerator, flags));
                var data = new char[length];
                int result = CM_Get_Device_ID_List(enumerator, data, length, flags);
                if (result == BufferSmall) continue;
                Check(result);
                return Split(data);
            }
            throw new InvalidOperationException("The device list changed during the scan.");
        }

        internal static string[] HidInterfaces()
        {
            var hid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint length;
                Check(CM_Get_Device_Interface_List_Size(out length, ref hid, null, 0));
                var data = new char[length];
                int result = CM_Get_Device_Interface_List(ref hid, null, data, length, 0);
                if (result == BufferSmall) continue;
                Check(result);
                return Split(data);
            }
            throw new InvalidOperationException("The HID interface list changed during the scan.");
        }

        internal static int? BatteryPercent(string id)
        {
            uint handle;
            if (CM_Locate_DevNode(out handle, id, 0) != 0) return null;
            return ReadPercent(handle, BluetoothBattery) ?? ReadPercent(handle, DeviceBattery);
        }

        private static int? ReadPercent(uint handle, PropertyKey key)
        {
            var data = new byte[1];
            uint length = 1;
            uint type;
            const uint byteProperty = 3;
            int result = CM_Get_DevNode_Property(handle, ref key, out type, data, ref length, 0);
            return result == 0 && type == byteProperty && length == 1 && data[0] <= 100 ? (int?)data[0] : null;
        }

        private static string[] Split(char[] data)
        {
            return new string(data).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static void Check(int result)
        {
            if (result != 0) throw new InvalidOperationException("Windows device enumeration returned 0x" + result.ToString("X") + ".");
        }
    }
}
