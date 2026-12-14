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

        public static List<JunkCategory> Build()
        {
            return new List<JunkCategory>
            {
                new JunkCategory
                {
                    Name = "Fișiere temporare", Glyph = "", Checked = true,
                    Desc = "Fișiere lăsate în urmă de programe și instalări (folderul Temp).",
                    Targets = () => new[]
                    {
                        new JunkTarget(Path.GetTempPath(), "*", true, 2),
                        new JunkTarget(Path.Combine(Win, "Temp"), "*", true, 2),
                    }
                },
                new JunkCategory
                {
                    Name = "Coș de reciclare", Glyph = "", Checked = true, IsRecycleBin = true,
                    Desc = "Fișierele pe care le-ai șters deja, dar care încă ocupă spațiu.",
                    Targets = () => new JunkTarget[0]
                },
                new JunkCategory
                {
                    Name = "Cache browsere", Glyph = "", Checked = true,
                    Desc = "Chrome, Edge, Firefox, Brave, Opera, Vivaldi — fără parole, istoric sau cookie-uri.",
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
                    Name = "Cache aplicații", Glyph = "", Checked = true,
                    Desc = "Discord, Spotify, Steam, Teams, Slack, VS Code — se refac singure.",
                    Targets = () => Electron(Path.Combine(Roaming, "discord"))
                        .Concat(Electron(Path.Combine(Roaming, "Slack")))
                        .Concat(Electron(Path.Combine(Roaming, "Microsoft", "Teams")))
                        .Concat(Electron(Path.Combine(Roaming, "Code")))
                        .Concat(new[]
                        {
                            T(Roaming, "Code", "CachedData"),
                            T(Local, "Spotify", "Data"),
                            T(Local, "Steam", "htmlcache"),
                            T(Local, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache", "Microsoft", "MSTeams", "EBWebView", "Default", "Cache"),
                        })
                },
                new JunkCategory
                {
                    Name = "Cache Windows Update", Glyph = "", Checked = true,
                    Desc = "Pachete de actualizare deja instalate, păstrate inutil.",
                    Targets = () => new[] { T(Win, "SoftwareDistribution", "Download") }
                },
                new JunkCategory
                {
                    Name = "Optimizare livrare", Glyph = "", Checked = true,
                    Desc = "Fișiere Delivery Optimization descărcate pentru actualizări.",
                    Targets = () => new[]
                    {
                        T(Win, "ServiceProfiles", "NetworkService", "AppData", "Local", "Microsoft", "Windows", "DeliveryOptimization", "Cache"),
                        T(Win, "SoftwareDistribution", "DeliveryOptimization"),
                    }
                },
                new JunkCategory
                {
                    Name = "Rapoarte de erori și crash dumps", Glyph = "", Checked = true,
                    Desc = "Rapoarte trimise deja la Microsoft și fișiere de memorie după blocări.",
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
                    Name = "Jurnale Windows", Glyph = "", Checked = true,
                    Desc = "Fișiere de log mai vechi de 2 zile.",
                    Targets = () => new[]
                    {
                        new JunkTarget(Path.Combine(Win, "Logs"), "*.log", true, 48),
                        new JunkTarget(Path.Combine(Win, "Logs"), "*.etl", true, 48),
                        new JunkTarget(Path.Combine(Win, "Logs", "CBS"), "*.cab", true, 48),
                        new JunkTarget(Path.Combine(Win, "Panther"), "*.log", true, 48),
                    }
                },
                new JunkCategory
                {
                    Name = "Cache shadere GPU", Glyph = "", Checked = false,
                    Desc = "NVIDIA / AMD / Intel / DirectX. Se regenerează; primul start al jocurilor poate dura puțin.",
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
                    Name = "Miniaturi imagini", Glyph = "", Checked = false,
                    Desc = "Cache-ul de previzualizări din Explorer. Se refac când deschizi folderele.",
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
