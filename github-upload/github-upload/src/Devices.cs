using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Foundation;

namespace BatteryTracker
{
    internal sealed class Peripheral
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Connection;
        public readonly int? Battery;
        public readonly DeviceKind Kind;

        public Peripheral(string id, string name, string connection, int? battery, DeviceKind kind)
        {
            Id = id;
            Name = name;
            Connection = connection;
            Battery = battery;
            Kind = kind;
        }

        public string BatteryText { get { return Battery.HasValue ? Battery.Value + "%" : "Battery unavailable"; } }
    }

    internal sealed class Snapshot
    {
        public Peripheral[] Devices;
        public string[] Errors;
    }

    internal sealed class DeviceMonitor
    {
        private readonly LogitechReceiver receiver = new LogitechReceiver();
        private Peripheral[] classic = new Peripheral[0];
        private Peripheral[] lowEnergy = new Peripheral[0];

        internal static DeviceWatcher WatchConnections(bool le, Action changed)
        {
            var watcher = DeviceInformation.CreateWatcher(ConnectionSelector(le), new string[0],
                DeviceInformationKind.AssociationEndpoint);
            watcher.Added += delegate { changed(); };
            watcher.Removed += delegate { changed(); };
            watcher.EnumerationCompleted += delegate { changed(); };
            watcher.Start();
            return watcher;
        }

        public Snapshot Refresh()
        {
            var errors = new List<string>();
            var battery = ReadBatteryProperties(errors);
            RefreshBluetooth(false, battery, errors, ref classic);
            RefreshBluetooth(true, battery, errors, ref lowEnergy);

            Peripheral[] wireless = receiver.Refresh(errors);
            var bluetooth = lowEnergy.Concat(classic)
                .GroupBy(device => device.Id, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var reading = group.OrderByDescending(device => device.Battery.HasValue).First();
                    var identified = group.FirstOrDefault(device => device.Kind != DeviceKind.Other);
                    return identified == null || reading.Kind != DeviceKind.Other ? reading :
                        new Peripheral(reading.Id, reading.Name, reading.Connection, reading.Battery, identified.Kind);
                });

            return new Snapshot {
                Devices = bluetooth.Concat(wireless).OrderBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase).ToArray(),
                Errors = errors.ToArray()
            };
        }

        private static Dictionary<string, int> ReadBatteryProperties(List<string> errors)
        {
            var batteries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string enumerator in new[] { "BTHENUM", "BTHLE", "BTHLEDevice" })
                {
                    foreach (string id in WindowsDevices.PresentIds(enumerator))
                    {
                        string address = AddressAtEnd(id.Substring(id.LastIndexOf('\\') + 1));
                        if (address == null || batteries.ContainsKey(address)) continue;

                        int? battery = WindowsDevices.BatteryPercent(id);
                        if (battery.HasValue) batteries.Add(address, battery.Value);
                    }
                }
            }
            catch (InvalidOperationException error)
            {
                errors.Add("Windows battery properties: " + error.Message);
            }
            return batteries;
        }

        private static void RefreshBluetooth(bool le, Dictionary<string, int> batteries, List<string> errors,
            ref Peripheral[] previous)
        {
            const string addressProperty = "System.Devices.Aep.DeviceAddress";
            const string categoryProperty = "System.Devices.Aep.Category";
            const string appearanceProperty = "System.Devices.Aep.Bluetooth.Le.Appearance";
            string transport = le ? "Bluetooth LE" : "Bluetooth Classic";
            try
            {
                var operation = DeviceInformation.FindAllAsync(ConnectionSelector(le),
                    new[] { addressProperty, categoryProperty, appearanceProperty },
                    DeviceInformationKind.AssociationEndpoint);
                try
                {
                    var timeout = System.Diagnostics.Stopwatch.StartNew();
                    while (operation.Status == AsyncStatus.Started && timeout.ElapsedMilliseconds < 5000)
                        Thread.Sleep(25);
                    if (operation.Status == AsyncStatus.Started)
                    {
                        operation.Cancel();
                        throw new TimeoutException("Windows did not finish the connection check.");
                    }

                    var connected = new List<Peripheral>();
                    foreach (var device in operation.GetResults())
                    {
                        object addressValue;
                        string address = device.Properties.TryGetValue(addressProperty, out addressValue)
                            ? AddressAtEnd(addressValue as string) : null;
                        address = address ?? AddressAtEnd(device.Id);
                        string id = address ?? device.Id;
                        string stableId = StableId("bluetooth", id);
                        int battery;
                        int? percent = address != null && batteries.TryGetValue(address, out battery) ? (int?)battery : null;
                        if (!percent.HasValue)
                        {
                            var lastReading = previous.FirstOrDefault(item => item.Id == stableId);
                            if (lastReading != null) percent = lastReading.Battery;
                        }
                        string name = string.IsNullOrWhiteSpace(device.Name) ? "Bluetooth device" : device.Name;
                        object categories;
                        object appearance;
                        device.Properties.TryGetValue(categoryProperty, out categories);
                        device.Properties.TryGetValue(appearanceProperty, out appearance);
                        connected.Add(new Peripheral(stableId, name, transport, percent,
                            DeviceKinds.Detect(name, categories as string[], appearance as ushort?)));
                    }
                    previous = connected.ToArray();
                }
                finally
                {
                    if (operation.Status != AsyncStatus.Started) operation.Close();
                }
            }
            catch (Exception error)
            {
                errors.Add(transport + ": " + error.Message);
            }
        }

        private static string ConnectionSelector(bool le)
        {
            return le
                ? BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)
                : BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
        }

        private static string AddressAtEnd(string value)
        {
            if (value == null) return null;
            var match = Regex.Match(value, @"(?i)(?<![0-9a-f])(?:[0-9a-f]{2}:){5}[0-9a-f]{2}$|(?<![0-9a-f])[0-9a-f]{12}(?=(?:_C[0-9a-f]+)?$)");
            return match.Success ? match.Value.Replace(":", "").ToUpperInvariant() : null;
        }

        internal static string StableId(string transport, string identity)
        {
            using (var hash = SHA256.Create())
            {
                return transport + "-" + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(identity.ToUpperInvariant())))
                    .Replace("-", "");
            }
        }
    }
}
