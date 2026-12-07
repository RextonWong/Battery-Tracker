using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BatteryTracker
{
    internal sealed class Settings
    {
        private const string SettingsPath = @"Software\BatteryTracker";
        private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "BatteryTracker";

        internal bool UsesLightTaskbar()
        {
            const string path = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            using (var key = Registry.CurrentUser.OpenSubKey(path))
                return key != null && object.Equals(key.GetValue("SystemUsesLightTheme"), 1);
        }

        internal void InitializeStartup()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsPath))
            {
                bool firstLaunch = key.GetValue("Initialized") == null;
                if (firstLaunch || StartsWithWindows) SetStartup(true);
                if (firstLaunch) key.SetValue("Initialized", 1);
            }
        }

        internal bool StartsWithWindows
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunPath))
                    return key != null && key.GetValue(RunName) != null;
            }
        }

        internal void SetStartup(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunPath))
            {
                if (enabled) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --background");
                else key.DeleteValue(RunName, false);
            }
        }

        internal string Nickname(string id)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsPath + @"\Nicknames"))
                return key == null ? "" : key.GetValue(id, "") as string ?? "";
        }

        internal void SetNickname(string id, string nickname)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsPath + @"\Nicknames"))
            {
                if (nickname.Length == 0) key.DeleteValue(id, false);
                else key.SetValue(id, nickname);
            }
        }

        internal bool IsPinned(string id)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(SettingsPath + @"\Pinned"))
                return key != null && key.GetValue(id) != null;
        }

        internal void SetPinned(string id, bool pinned)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(SettingsPath + @"\Pinned"))
            {
                if (pinned) key.SetValue(id, 1);
                else key.DeleteValue(id, false);
            }
        }
    }
}
