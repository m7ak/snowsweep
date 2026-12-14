using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SnowSweep
{
    class InstalledApp
    {
        public string Name, Publisher, Version, Uninstall, InstallLocation, DisplayIcon;
        public DateTime? InstallDate;
        public long Size;
        public bool SizeFromFolder;
        public ImageSource Icon;
    }

    static class Apps
    {
        const string Key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        public static List<InstalledApp> Load()
        {
            var list = new List<InstalledApp>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sources = new[]
            {
                (RegistryHive.LocalMachine, RegistryView.Registry64),
                (RegistryHive.LocalMachine, RegistryView.Registry32),
                (RegistryHive.CurrentUser, RegistryView.Registry64),
                (RegistryHive.CurrentUser, RegistryView.Registry32),
            };
            foreach (var (hive, view) in sources)
            {
                try
                {
                    using (var bk = RegistryKey.OpenBaseKey(hive, view))
                    using (var k = bk.OpenSubKey(Key))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                        {
                            try
                            {
                                using (var a = k.OpenSubKey(sub))
                                {
                                    if (a == null) continue;
                                    var name = (a.GetValue("DisplayName") as string)?.Trim();
                                    var un = (a.GetValue("UninstallString") as string)?.Trim();
                                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(un)) continue;
                                    if (Convert.ToInt32(a.GetValue("SystemComponent", 0)) == 1) continue;
                                    if (a.GetValue("ParentKeyName") != null) continue;
                                    var rt = a.GetValue("ReleaseType") as string;
                                    if (rt != null && (rt.Contains("Update") || rt.Contains("Hotfix"))) continue;
                                    var ver = (a.GetValue("DisplayVersion") as string) ?? "";
                                    if (!seen.Add(name + "|" + ver)) continue;
                                    long kb = 0;
                                    try { kb = Convert.ToInt64(a.GetValue("EstimatedSize", 0)); } catch { }
                                    DateTime? date = null;
                                    var ds = a.GetValue("InstallDate") as string;
                                    if (ds != null && DateTime.TryParseExact(ds.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) date = d;
                                    list.Add(new InstalledApp
                                    {
                                        Name = name,
                                        Publisher = (a.GetValue("Publisher") as string)?.Trim() ?? "",
                                        Version = ver,
                                        Uninstall = un,
                                        InstallLocation = (a.GetValue("InstallLocation") as string)?.Trim().Trim('"'),
                                        DisplayIcon = a.GetValue("DisplayIcon") as string,
                                        InstallDate = date,
                                        Size = kb * 1024,
                                    });
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            return list;
        }

        public static void ComputeMissingSizes(List<InstalledApp> apps)
        {
            foreach (var a in apps.Where(x => x.Size == 0 && !string.IsNullOrEmpty(x.InstallLocation)).Take(80))
            {
                try
                {
                    if (!Directory.Exists(a.InstallLocation)) continue;
                    var root = Path.GetPathRoot(a.InstallLocation);
                    if (string.Equals(root.TrimEnd('\\'), a.InstallLocation.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                    a.Size = Native.FolderSize(a.InstallLocation, TimeSpan.FromSeconds(3));
                    a.SizeFromFolder = true;
                }
                catch { }
            }
        }

        public static void LoadIcons(List<InstalledApp> apps)
        {
            foreach (var a in apps)
            {
                try
                {
                    var path = IconPath(a.DisplayIcon);
                    if (path == null && !string.IsNullOrEmpty(a.InstallLocation) && Directory.Exists(a.InstallLocation))
                    {
                        // look for an .exe with a similar name
                        var exe = Directory.EnumerateFiles(a.InstallLocation, "*.exe").FirstOrDefault(f =>
                            !Path.GetFileName(f).StartsWith("unins", StringComparison.OrdinalIgnoreCase));
                        path = exe;
                    }
                    if (path != null) a.Icon = IconFromFile(path);
                }
                catch { }
            }
        }

        public static string IconPath(string displayIcon)
        {
            if (string.IsNullOrWhiteSpace(displayIcon)) return null;
            var s = displayIcon.Trim();
            var m = Regex.Match(s, "^\"([^\"]+)\"");
            if (m.Success) s = m.Groups[1].Value;
            else
            {
                int comma = s.LastIndexOf(',');
                if (comma > 2) s = s.Substring(0, comma);
            }
            s = Environment.ExpandEnvironmentVariables(s.Trim());
            return File.Exists(s) ? s : null;
        }

        public static ImageSource IconFromFile(string path)
        {
            try
            {
                System.Drawing.Icon ico = path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)
                    ? new System.Drawing.Icon(path, 32, 32)
                    : System.Drawing.Icon.ExtractAssociatedIcon(path);
                if (ico == null) return null;
                using (ico)
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
            }
            catch { return null; }
        }

        public static (string exe, string args) SplitCommand(string cmd)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\""))
            {
                int end = cmd.IndexOf('"', 1);
                if (end > 0) return (cmd.Substring(1, end - 1), cmd.Substring(end + 1).Trim());
            }
            int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i >= 0) return (cmd.Substring(0, i + 4), cmd.Substring(i + 4).Trim());
            int sp = cmd.IndexOf(' ');
            return sp > 0 ? (cmd.Substring(0, sp), cmd.Substring(sp + 1)) : (cmd, "");
        }

        public static string RunUninstall(InstalledApp a)
        {
            var cmd = a.Uninstall;
            if (Regex.IsMatch(cmd, @"msiexec", RegexOptions.IgnoreCase))
                cmd = Regex.Replace(cmd, @"/I\s*\{", "/X{", RegexOptions.IgnoreCase);
            try
            {
                var (exe, args) = SplitCommand(cmd);
                Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true });
                return null;
            }
            catch
            {
                try
                {
                    Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { UseShellExecute = false, CreateNoWindow = true });
                    return null;
                }
                catch (Exception ex) { return ex.Message; }
            }
        }
    }
}
