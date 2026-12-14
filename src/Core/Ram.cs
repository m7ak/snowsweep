using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace SnowSweep
{
    class ProcGroup
    {
        public string Name;
        public int Count;
        public long Bytes;
        public List<int> Pids = new List<int>();
        public bool Critical;
    }

    static class Ram
    {
        public static (ulong total, ulong avail, uint load) Status()
        {
            var m = new Native.MEMORYSTATUSEX();
            if (Native.GlobalMemoryStatusEx(m)) return (m.ullTotalPhys, m.ullAvailPhys, m.dwMemoryLoad);
            return (0, 0, 0);
        }

        public static (ulong cache, uint processes) Perf()
        {
            var pi = new Native.PERFORMANCE_INFORMATION { cb = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.PERFORMANCE_INFORMATION)) };
            try
            {
                if (Native.GetPerformanceInfo(ref pi, pi.cb))
                    return ((ulong)pi.SystemCache * (ulong)pi.PageSize, pi.ProcessCount);
            }
            catch { }
            return (0, 0);
        }

        /// <summary>Goleste working set-ul proceselor si (optional) lista standby. Returneaza bytes eliberati.</summary>
        public static long Optimize(bool purgeStandby)
        {
            var before = Status().avail;
            Native.EnablePrivilege("SeDebugPrivilege");
            int self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id <= 4 || p.Id == self) continue;
                    var h = Native.OpenProcess(0x0400 | 0x0100, false, p.Id); // QUERY_INFORMATION | SET_QUOTA
                    if (h == IntPtr.Zero) h = Native.OpenProcess(0x1000 | 0x0100, false, p.Id); // QUERY_LIMITED
                    if (h != IntPtr.Zero)
                    {
                        Native.EmptyWorkingSet(h);
                        Native.CloseHandle(h);
                    }
                }
                catch { }
                finally { p.Dispose(); }
            }
            if (purgeStandby && Native.EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                try
                {
                    int cmd = 3; // MemoryFlushModifiedList
                    Native.NtSetSystemInformation(80, ref cmd, sizeof(int));
                    cmd = 4;     // MemoryPurgeStandbyList
                    Native.NtSetSystemInformation(80, ref cmd, sizeof(int));
                }
                catch { }
            }
            Thread.Sleep(800);
            var after = Status().avail;
            return after > before ? (long)(after - before) : 0;
        }

        static readonly HashSet<string> CriticalNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "LsaIso", "svchost",
            "dwm", "fontdrvhost", "Memory Compression", "explorer", "sihost", "ctfmon", "MsMpEng", "NisSrv", "audiodg",
            "conhost", "spoolsv", "WUDFHost", "SecurityHealthService", "StartMenuExperienceHost", "ShellExperienceHost",
            "TextInputHost", "SearchHost", "SearchIndexer", "RuntimeBroker", "dllhost", "taskhostw", "SnowSweep", "Secure System",
            "MpDefenderCoreService", "smartscreen", "SgrmBroker", "WmiPrvSE", "unsecapp"
        };

        public static List<ProcGroup> TopProcesses(int n)
        {
            var groups = new Dictionary<string, ProcGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    var name = p.ProcessName;
                    long ws = p.WorkingSet64;
                    if (!groups.TryGetValue(name, out var g))
                        groups[name] = g = new ProcGroup { Name = name, Critical = CriticalNames.Contains(name) };
                    g.Count++;
                    g.Bytes += ws;
                    g.Pids.Add(p.Id);
                }
                catch { }
                finally { p.Dispose(); }
            }
            return groups.Values.OrderByDescending(g => g.Bytes).Take(n).ToList();
        }

        public static int Kill(ProcGroup g)
        {
            int killed = 0;
            foreach (var pid in g.Pids)
            {
                try { using (var p = Process.GetProcessById(pid)) { p.Kill(); killed++; } } catch { }
            }
            return killed;
        }
    }
}
