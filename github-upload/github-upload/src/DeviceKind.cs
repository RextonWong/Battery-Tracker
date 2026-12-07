using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace BatteryTracker
{
    internal enum DeviceKind
    {
        Other,
        Headphones,
        Mouse,
        Keyboard,
        Speaker
    }

    internal static class DeviceKinds
    {
        internal static DeviceKind Detect(string name, string[] categories, ushort? appearance)
        {
            // Bluetooth SIG appearance values for HID keyboards, mice, speakers, and audio wearables.
            switch (appearance)
            {
                case 0x03C1: return DeviceKind.Keyboard;
                case 0x03C2: return DeviceKind.Mouse;
                case 0x0841:
                case 0x0842:
                case 0x0843:
                case 0x0844:
                case 0x0845: return DeviceKind.Speaker;
                case 0x0941:
                case 0x0942:
                case 0x0943:
                case 0x0944: return DeviceKind.Headphones;
            }

            DeviceKind named = FromText(name);
            if (named != DeviceKind.Other) return named;
            return (categories ?? new string[0]).Select(FromText).FirstOrDefault(kind => kind != DeviceKind.Other);
        }

        private static DeviceKind FromText(string text)
        {
            if (string.IsNullOrEmpty(text)) return DeviceKind.Other;
            const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            if (Regex.IsMatch(text, @"\b(?:headphones?|headsets?|earbuds?|earphones?)\b", options)) return DeviceKind.Headphones;
            if (Regex.IsMatch(text, @"\b(?:mouse|mice|trackball)\b", options)) return DeviceKind.Mouse;
            if (Regex.IsMatch(text, @"\b(?:keyboards?|lucky65)(?:\b|_)", options)) return DeviceKind.Keyboard;
            if (Regex.IsMatch(text, @"\b(?:speakers?|loudspeakers?|soundbars?)\b", options)) return DeviceKind.Speaker;
            return DeviceKind.Other;
        }
    }
}
