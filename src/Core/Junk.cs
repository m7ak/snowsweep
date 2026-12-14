using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SnowSweep
{
    class JunkTarget
    {
        public string Dir;
        public Regex Pattern; // null = toate fisierele
        public bool Recursive = true;
        public double MinAgeHours;

        public JunkTarget(string dir, string pattern = "*", bool recursive = true, double minAgeHours = 0)
        {
            Dir = dir;
            Recursive = recursive;
            MinAgeHours = minAgeHours;
            if (pattern != "*")
                Pattern = new Regex("^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    class JunkCategory
    {
        public string Name, Desc, Glyph;
        public bool Checked;
        public bool IsRecycleBin;
        public Func<IEnumerable<JunkTarget>> Targets;
        /// <summary>0 = sigur de sters, 1 = la alegerea ta (are un compromis).</summary>
        public int Group;
        /// <summary>Pentru categorii speciale: masurarea marimii si curatarea proprie.</summary>
        public Func<long> Probe;
        public Func<(long freed, int failed)> Custom;
        /// <summary>Text afisat cand marimea nu se poate estima dinainte.</summary>
        public string Note;

        // rezultate
        public long Size, Count;
        public bool Scanned;
        public List<(string path, long size)> Found = new List<(string, long)>();
        public List<JunkTarget> Roots = new List<JunkTarget>();
    }

    static class Junk
    {
        static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        static string Win => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        static string ProgData => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        static string LocalLow => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow");

        static JunkTarget T(params string[] parts) => new JunkTarget(Path.Combine(parts));

        static IEnumerable<JunkTarget> Chromium(string userData)
        {
            if (!Directory.Exists(userData)) yield break;
            foreach (var s in new[] { "ShaderCache", "GrShaderCache", "GraphiteDawnCache", "Crashpad\\reports" })
                yield return T(userData, s);
            string[] dirs = new string[0];
            try { dirs = Directory.GetDirectories(userData); } catch { }
            foreach (var p in dirs)
            {
                var n = Path.GetFileName(p);
                if (n == "Default" || n.StartsWith("Profile ") || n == "Guest Profile")
                {
                    foreach (var c in new[] { "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "Media Cache" })
                        yield return T(p, c);
                }
            }
        }

        static IEnumerable<JunkTarget> Firefox()
        {
            var prof = Path.Combine(Local, "Mozilla", "Firefox", "Profiles");
            if (!Directory.Exists(prof)) yield break;
            string[] dirs = new string[0];
            try { dirs = Directory.GetDirectories(prof); } catch { }
            foreach (var p in dirs)
            {
                yield return T(p, "cache2");
                yield return T(p, "startupCache");
                yield return T(p, "thumbnails");
            }
        }

        static IEnumerable<JunkTarget> Electron(string root)
        {
            foreach (var c in new[] { "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache" })
                yield return T(root, c);
        }

        static string Steam()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (k?.GetValue("SteamPath") is string sp) return sp.Replace('/', '\\');
            }
            catch { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        }

        static long RootFileSize(string name)
        {
            long size = 0;
            Native.Enumerate(Advisor.SysDrive, (n, a, s, t) => { if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) size = s; });
            return size;
        }

        static string Sys(string name) => Path.Combine(Advisor.SysDrive, name);

        public static List<JunkCategory> Build()
        {
            string dl = Native.DownloadsFolder();
            string steam = Steam();
            var upgradeDirs = new[] { "Windows.old", "$Windows.~BT", "$Windows.~WS", "$WinREAgent", "$GetCurrent" };
            return new List<JunkCategory>
            {
                // ----------------------------- SIGUR DE STERS -----------------------------
                new JunkCategory
                {
                    Name = L.T("Temporary files", "Fișiere temporare"), Glyph = "\uE7C3", Checked = true,
                    Desc = L.T("Leftovers from programs and installers (Temp folders).", "Resturi lăsate de programe și instalatori (folderele Temp)."),
                    Targets = () => new[]
                    {
                        new JunkTarget(Path.GetTempPath(), "*", true, 2),
                        new JunkTarget(Path.Combine(Win, "Temp"), "*", true, 2),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Recycle Bin", "Coș de reciclare"), Glyph = "\uE74D", Checked = true, IsRecycleBin = true,
                    Desc = L.T("Files you already deleted that still take space.", "Fișiere deja șterse care încă ocupă spațiu."),
                    Targets = () => new JunkTarget[0]
                },
                new JunkCategory
                {
                    Name = L.T("Browser cache", "Cache browsere"), Glyph = "\uE774", Checked = true,
                    Desc = L.T("Chrome, Edge, Firefox, Brave, Opera, Vivaldi — passwords, history and cookies are NOT touched.", "Chrome, Edge, Firefox, Brave, Opera, Vivaldi — parolele, istoricul și cookie-urile NU sunt atinse."),
                    Targets = () => Chromium(Path.Combine(Local, "Google", "Chrome", "User Data"))
                        .Concat(Chromium(Path.Combine(Local, "Microsoft", "Edge", "User Data")))
                        .Concat(Chromium(Path.Combine(Local, "BraveSoftware", "Brave-Browser", "User Data")))
                        .Concat(Chromium(Path.Combine(Local, "Vivaldi", "User Data")))
                        .Concat(new[]
                        {
                            T(Local, "Opera Software", "Opera Stable", "Cache"),
                            T(Local, "Opera Software", "Opera GX Stable", "Cache"),
                            T(Roaming, "Opera Software", "Opera Stable", "Default", "Code Cache"),
                            T(Roaming, "Opera Software", "Opera GX Stable", "Code Cache"),
                        })
                        .Concat(Firefox())
                },
                new JunkCategory
                {
                    Name = L.T("App cache", "Cache aplicații"), Glyph = "\uE71D", Checked = true,
                    Desc = L.T("Discord, Spotify, Teams, Slack, VS Code — rebuilt automatically.", "Discord, Spotify, Teams, Slack, VS Code — se refac automat."),
                    Targets = () => Electron(Path.Combine(Roaming, "discord"))
                        .Concat(Electron(Path.Combine(Roaming, "Slack")))
                        .Concat(Electron(Path.Combine(Roaming, "Microsoft", "Teams")))
                        .Concat(Electron(Path.Combine(Roaming, "Code")))
                        .Concat(new[]
                        {
                            T(Roaming, "Code", "CachedData"),
                            T(Local, "Spotify", "Data"),
                            T(Local, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache", "Microsoft", "MSTeams", "EBWebView", "Default", "Cache"),
                            T(Local, "Microsoft", "Windows", "INetCache"),
                        })
                },
                new JunkCategory
                {
                    Name = L.T("Steam leftovers", "Resturi Steam"), Glyph = "\uE7FC", Checked = true,
                    Desc = L.T("Steam web cache, logs and crash dumps. Your games are not touched.", "Cache web, loguri și crash dumps Steam. Jocurile nu sunt atinse."),
                    Targets = () => new[]
                    {
                        T(steam, "appcache", "httpcache"), T(steam, "dumps"), T(steam, "logs"), T(steam, "depotcache"),
                        T(Local, "Steam", "htmlcache"),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Windows Update cache", "Cache Windows Update"), Glyph = "\uE896", Checked = true,
                    Desc = L.T("Update packages that are already installed.", "Pachete de actualizare deja instalate."),
                    Targets = () => new[]
                    {
                        T(Win, "SoftwareDistribution", "Download"),
                        T(Win, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache"),
                        T(Win, "SoftwareDistribution", "DeliveryOptimization"),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Driver installer leftovers", "Resturi instalare drivere"), Glyph = "\uE7F8", Checked = true,
                    Desc = L.T("Files extracted by NVIDIA / AMD driver setups (C:\\NVIDIA, C:\\AMD) and old driver downloads.", "Fișiere extrase la instalarea driverelor NVIDIA / AMD (C:\\NVIDIA, C:\\AMD) și descărcări vechi."),
                    Targets = () => new[]
                    {
                        new JunkTarget(Sys("NVIDIA")), new JunkTarget(Sys("AMD")),
                        T(ProgData, "NVIDIA Corporation", "Downloader"),
                        T(Local, "NVIDIA Corporation", "NV_Cache"),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Crash dumps & error reports", "Crash dumps și rapoarte de erori"), Glyph = "\uE7BA", Checked = true,
                    Desc = L.T("Reports already sent to Microsoft and memory dumps from crashes.", "Rapoarte deja trimise la Microsoft și fișiere de memorie după blocări."),
                    Targets = () => new[]
                    {
                        T(ProgData, "Microsoft", "Windows", "WER", "ReportArchive"),
                        T(ProgData, "Microsoft", "Windows", "WER", "ReportQueue"),
                        T(ProgData, "Microsoft", "Windows", "WER", "Temp"),
                        T(Local, "Microsoft", "Windows", "WER"),
                        T(Local, "CrashDumps"),
                        T(Win, "Minidump"),
                        T(Win, "LiveKernelReports"),
                        new JunkTarget(Win, "MEMORY.DMP", false),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Windows logs", "Jurnale Windows"), Glyph = "\uE8FD", Checked = true,
                    Desc = L.T("Log files older than 2 days.", "Fișiere log mai vechi de 2 zile."),
                    Targets = () => new[]
                    {
                        new JunkTarget(Path.Combine(Win, "Logs"), "*.log", true, 48),
                        new JunkTarget(Path.Combine(Win, "Logs"), "*.etl", true, 48),
                        new JunkTarget(Path.Combine(Win, "Logs", "CBS"), "*.cab", true, 48),
                        new JunkTarget(Path.Combine(Win, "Panther"), "*.log", true, 48),
                        new JunkTarget(Sys("PerfLogs")),
                    }
                },
                new JunkCategory
                {
                    Name = L.T("Developer caches", "Cache pentru programatori"), Glyph = "\uE943", Checked = true,
                    Desc = L.T("npm, pip, yarn and NuGet download caches — re-downloaded when needed.", "Cache-urile npm, pip, yarn și NuGet — se descarcă din nou la nevoie."),
                    Targets = () => new[]
                    {
                        T(Local, "npm-cache"), T(Roaming, "npm-cache"), T(Local, "pip", "cache"), T(Local, "Yarn", "Cache"),
                        T(Local, "NuGet", "v3-cache"), T(Local, "pnpm-cache"),
                    }
                },

                // ----------------------------- LA ALEGEREA TA -----------------------------
                new JunkCategory
                {
                    Group = 1, Name = L.T("Previous Windows installation", "Instalarea Windows anterioară"), Glyph = "\uE7EF", Checked = false,
                    Desc = L.T("Windows.old and upgrade leftovers. Often 10–30 GB. You won't be able to roll back to the old Windows version.", "Windows.old și resturi de actualizare. Deseori 10–30 GB. Nu vei mai putea reveni la versiunea veche de Windows."),
                    Targets = () => new JunkTarget[0],
                    Probe = () => upgradeDirs.Select(Sys).Where(Directory.Exists).Sum(d => Native.FolderSize(d, TimeSpan.FromSeconds(25))),
                    Custom = () =>
                    {
                        long before = Advisor.FreeSpace();
                        foreach (var d in upgradeDirs.Select(Sys)) Advisor.ForceDelete(d);
                        return (Math.Max(0, Advisor.FreeSpace() - before), upgradeDirs.Select(Sys).Count(Directory.Exists));
                    }
                },
                new JunkCategory
                {
                    Group = 1, Name = L.T("Hibernation file", "Fișierul de hibernare"), Glyph = "\uE708", Checked = false,
                    Desc = L.T("hiberfil.sys. Turning hibernation off removes it. You lose Hibernate and Fast Startup; Sleep still works.", "hiberfil.sys. Dezactivarea hibernării îl elimină. Pierzi Hibernarea și Fast Startup; Sleep merge în continuare."),
                    Targets = () => new JunkTarget[0],
                    Probe = () => RootFileSize("hiberfil.sys"),
                    Custom = () =>
                    {
                        long before = Advisor.FreeSpace();
                        Advisor.RunHidden("powercfg.exe", "-h off", 2);
                        System.Threading.Thread.Sleep(1000);
                        return (Math.Max(0, Advisor.FreeSpace() - before), 0);
                    }
                },
                new JunkCategory
                {
                    Group = 1, Name = L.T("Windows update cleanup", "Curățare actualizări Windows"), Glyph = "\uE90F", Checked = false,
                    Note = L.T("1–5 GB, est.", "1–5 GB, estimat"),
                    Desc = L.T("Microsoft's official tool (DISM) removes old versions of system files replaced by updates. Safe, but can take 5–15 minutes.", "Unealta oficială Microsoft (DISM) elimină versiunile vechi ale fișierelor înlocuite de actualizări. Sigur, dar poate dura 5–15 minute."),
                    Targets = () => new JunkTarget[0],
                    Probe = () => 0,
                    Custom = () =>
                    {
                        long before = Advisor.FreeSpace();
                        int code = Advisor.RunHidden("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 40);
                        return (Math.Max(0, Advisor.FreeSpace() - before), code == 0 ? 0 : 1);
                    }
                },
                new JunkCategory
                {
                    Group = 1, Name = L.T("Old installers in Downloads", "Kituri vechi din Descărcări"), Glyph = "\uE896", Checked = false,
                    Desc = L.T("Setup files (.exe, .msi) and disk images (.iso) older than a week, sitting in Downloads.", "Fișiere de instalare (.exe, .msi) și imagini de disc (.iso) mai vechi de o săptămână din Descărcări."),
                    Targets = () => new[] { "*.exe", "*.msi", "*.msix", "*.msixbundle", "*.iso", "*.img" }.Select(x => new JunkTarget(dl, x, false, 24 * 7))
                },
                new JunkCategory
                {
                    Group = 1, Name = L.T("GPU shader cache", "Cache shadere GPU"), Glyph = "\uE7FC", Checked = false,
                    Desc = L.T("NVIDIA / AMD / Intel / DirectX. Rebuilt automatically; games may stutter briefly on first launch.", "NVIDIA / AMD / Intel / DirectX. Se refac; jocurile pot sacada puțin la prima pornire."),
                    Targets = () => new[]
                    {
                        T(Local, "D3DSCache"),
                        T(Local, "NVIDIA", "DXCache"),
                        T(Local, "NVIDIA", "GLCache"),
                        T(LocalLow, "NVIDIA", "PerDriverVersion", "DXCache"),
                        T(Local, "AMD", "DxCache"),
                        T(Local, "AMD", "DxcCache"),
                        T(Local, "AMD", "GLCache"),
                        T(LocalLow, "Intel", "ShaderCache"),
                    }
                },
                new JunkCategory
                {
                    Group = 1, Name = L.T("Thumbnail cache", "Cache miniaturi"), Glyph = "\uE8B9", Checked = false,
                    Desc = L.T("Picture previews in Explorer. Rebuilt when you open the folders.", "Previzualizările din Explorer. Se refac când deschizi folderele."),
                    Targets = () => new[]
                    {
                        new JunkTarget(Path.Combine(Local, "Microsoft", "Windows", "Explorer"), "thumbcache_*.db", false),
                    }
                },
            };
        }

        public static void Scan(JunkCategory c, CancellationToken ct)
        {
            c.Found = new List<(string, long)>();
            c.Roots = new List<JunkTarget>();
            c.Size = 0; c.Count = 0;
            if (c.IsRecycleBin)
            {
                var info = new Native.SHQUERYRBINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.SHQUERYRBINFO)) };
                try
                {
                    if (Native.SHQueryRecycleBinW(null, ref info) == 0) { c.Size = info.i64Size; c.Count = info.i64NumItems; }
                }
                catch { }
                c.Scanned = true;
                return;
            }

            if (c.Probe != null)
            {
                try { c.Size = c.Probe(); } catch { c.Size = 0; }
                c.Count = c.Size > 0 ? 1 : 0;
                c.Scanned = true;
                return;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable<JunkTarget> targets;
            try { targets = c.Targets().ToList(); } catch { targets = new JunkTarget[0]; }
            foreach (var t in targets)
            {
                if (ct.IsCancellationRequested) break;
                if (string.IsNullOrEmpty(t.Dir) || !Directory.Exists(t.Dir)) continue;
                c.Roots.Add(t);
                var cutoff = DateTime.UtcNow.AddHours(-t.MinAgeHours);
                var stack = new Stack<string>();
                stack.Push(t.Dir);
                while (stack.Count > 0 && !ct.IsCancellationRequested)
                {
                    var d = stack.Pop();
                    Native.Enumerate(d, (n, attr, size, time) =>
                    {
                        var full = Native.Combine(d, n);
                        if ((attr & Native.ATTR_DIRECTORY) != 0)
                        {
                            if (t.Recursive && (attr & Native.ATTR_REPARSE) == 0) stack.Push(full);
                            return;
                        }
                        if (t.Pattern != null && !t.Pattern.IsMatch(n)) return;
                        if (t.MinAgeHours > 0 && time > cutoff) return;
                        if (!seen.Add(full)) return;
                        c.Found.Add((full, size));
                        c.Size += size;
                        c.Count++;
                    });
                }
            }
            c.Scanned = true;
        }

        /// <summary>Sterge fisierele gasite. Returneaza bytes eliberati.</summary>
        public static long Clean(JunkCategory c, out int failed)
        {
            failed = 0;
            if (c.IsRecycleBin)
            {
                long before = c.Size;
                try
                {
                    // SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND
                    int hr = Native.SHEmptyRecycleBinW(IntPtr.Zero, null, 0x7);
                    if (hr != 0 && before > 0) failed = 1;
                    return hr == 0 ? before : 0;
                }
                catch { failed = 1; return 0; }
            }

            if (c.Custom != null)
            {
                try { var (fr, fl) = c.Custom(); failed = fl; return fr; }
                catch (Exception ex) { Log.Write("custom clean: " + ex.Message); failed = 1; return 0; }
            }

            long freed = 0;
            foreach (var (path, size) in c.Found)
            {
                if (Native.DeleteFileForce(path)) freed += size;
                else failed++;
            }
            // stergem folderele ramase goale (dar nu folderul radacina)
            foreach (var r in c.Roots)
                if (r.Pattern == null && r.Recursive) RemoveEmptyDirs(r.Dir, true);
            return freed;
        }

        static void RemoveEmptyDirs(string dir, bool isRoot)
        {
            var subs = new List<string>();
            Native.Enumerate(dir, (n, attr, s, t) =>
            {
                if ((attr & Native.ATTR_DIRECTORY) != 0 && (attr & Native.ATTR_REPARSE) == 0) subs.Add(Native.Combine(dir, n));
            });
            foreach (var s in subs) RemoveEmptyDirs(s, false);
            if (!isRoot) Native.RemoveDirectoryW(Native.LongPath(dir)); // esueaza singur daca nu e gol
        }
    }

    /// <summary>Starea comuna a scanarii de junk (folosita de Acasa si de pagina Curatare).</summary>
    class JunkState
    {
        public List<JunkCategory> Cats = Junk.Build();
        public bool Scanning;
        public bool Scanned;
        public event Action Changed;

        public long Total => Cats.Sum(c => c.Size);
        public long Selected => Cats.Where(c => c.Checked).Sum(c => c.Size);
        public long SafeTotal => Cats.Where(c => c.Group == 0).Sum(c => c.Size);

        public async Task ScanAsync()
        {
            if (Scanning) return;
            Scanning = true;
            foreach (var c in Cats) c.Scanned = false;
            Changed?.Invoke();
            var tasks = Cats.Select(c => Task.Run(() => Junk.Scan(c, CancellationToken.None))
                .ContinueWith(_ => Changed?.Invoke(), TaskScheduler.FromCurrentSynchronizationContext())).ToList();
            await Task.WhenAll(tasks);
            Scanning = false;
            Scanned = true;
            Changed?.Invoke();
        }
    }
}
