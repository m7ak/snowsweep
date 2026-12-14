using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using Microsoft.Win32;

namespace SnowSweep
{
    class StartupItem
    {
        public string Name, Command, Source, ValueName, FilePath;
        public RegistryHive ApprovedHive;
        public string ApprovedKey;
        public bool Enabled;
        public ImageSource Icon;
    }

    static class Startup
    {
        const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static List<StartupItem> Load()
        {
            var list = new List<StartupItem>();
            AddRegistry(list, RegistryHive.CurrentUser, RegistryView.Registry64, Approved + "Run", L.T("Current user", "Utilizator curent"));
            AddRegistry(list, RegistryHive.LocalMachine, RegistryView.Registry64, Approved + "Run", L.T("All users", "Toți utilizatorii"));
            AddRegistry(list, RegistryHive.LocalMachine, RegistryView.Registry32, Approved + "Run32", L.T("All users", "Toți utilizatorii"));
            AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, L.T("Startup folder", "Folder pornire"));
            AddFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, L.T("Startup folder (all users)", "Folder pornire (toți)"));
            return list.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static void AddRegistry(List<StartupItem> list, RegistryHive hive, RegistryView view, string approvedKey, string source)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(hive, view))
                using (var k = bk.OpenSubKey(Run))
                {
                    if (k == null) return;
                    foreach (var v in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(v)) continue;
                        var cmd = k.GetValue(v)?.ToString() ?? "";
                        list.Add(new StartupItem
                        {
                            Name = v, ValueName = v, Command = cmd, Source = source,
                            ApprovedHive = hive, ApprovedKey = approvedKey,
                            Enabled = IsEnabled(hive, approvedKey, v),
                        });
                    }
                }
            }
            catch { }
        }

        static void AddFolder(List<StartupItem> list, string folder, RegistryHive hive, string source)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                foreach (var f in Directory.GetFiles(folder))
                {
                    var fn = Path.GetFileName(f);
                    if (fn.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    list.Add(new StartupItem
                    {
                        Name = Path.GetFileNameWithoutExtension(f), ValueName = fn, Command = f, FilePath = f, Source = source,
                        ApprovedHive = hive, ApprovedKey = Approved + "StartupFolder",
                        Enabled = IsEnabled(hive, Approved + "StartupFolder", fn),
                    });
                }
            }
            catch { }
        }

        static bool IsEnabled(RegistryHive hive, string key, string value)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = bk.OpenSubKey(key))
                {
                    if (k?.GetValue(value) is byte[] b && b.Length > 0) return (b[0] & 1) == 0;
                }
            }
            catch { }
            return true;
        }

        public static bool SetEnabled(StartupItem it, bool enabled)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(it.ApprovedHive, RegistryView.Registry64))
                using (var k = bk.CreateSubKey(it.ApprovedKey, true))
                {
                    var data = new byte[12];
                    if (enabled) data[0] = 2;
                    else
                    {
                        data[0] = 3;
                        BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()).CopyTo(data, 4);
                    }
                    k.SetValue(it.ValueName, data, RegistryValueKind.Binary);
                }
                it.Enabled = enabled;
                return true;
            }
            catch { return false; }
        }

        public static string TargetExe(StartupItem it)
        {
            if (it.FilePath != null) return it.FilePath;
            try
            {
                var (exe, _) = Apps.SplitCommand(it.Command);
                return File.Exists(exe) ? exe : null;
            }
            catch { return null; }
        }
    }
}
