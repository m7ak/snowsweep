using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SnowSweep
{
    class DirNode
    {
        public string Name, Path;
        public DirNode Parent;
        public List<DirNode> Children = new List<DirNode>(0);
        public long Size, FileCount;
        public bool Denied;
    }

    class FileEntry
    {
        public string Path, Name;
        public long Size;
        public DateTime Modified;
    }

    class DiskScanner
    {
        public long Files, Bytes, Dirs;
        public volatile string Current = "";
        const int TopN = 250;
        readonly object topLock = new object();
        readonly List<FileEntry> top = new List<FileEntry>();
        long topMin = 1024 * 1024; // ignoram fisierele sub 1 MB pentru "cele mai mari"
        CancellationToken ct;

        public DirNode Root;
        public List<FileEntry> TopFiles = new List<FileEntry>();

        public DirNode Scan(string rootPath, CancellationToken token)
        {
            ct = token;
            var name = rootPath.Length <= 3 ? rootPath : System.IO.Path.GetFileName(rootPath.TrimEnd('\\'));
            Root = new DirNode { Name = name, Path = rootPath };
            ScanRec(Root, 0);
            lock (topLock) TopFiles = top.OrderByDescending(f => f.Size).Take(TopN).ToList();
            return Root;
        }

        void ScanRec(DirNode node, int depth)
        {
            if (ct.IsCancellationRequested) return;
            Current = node.Path;
            long own = 0, cnt = 0;
            var kids = new List<DirNode>();
            bool ok = Native.Enumerate(node.Path, (n, attr, size, time) =>
            {
                if ((attr & Native.ATTR_DIRECTORY) != 0)
                {
                    if ((attr & Native.ATTR_REPARSE) != 0) return; // jonctiuni / link-uri: evitam buclele
                    kids.Add(new DirNode { Name = n, Path = Native.Combine(node.Path, n), Parent = node });
                }
                else
                {
                    if (Native.IsCloudOnly(attr)) return; // fisiere OneDrive doar online: nu ocupa disk
                    own += size; cnt++;
                    if (size > Volatile.Read(ref topMin)) AddTop(Native.Combine(node.Path, n), n, size, time);
                }
            });
            if (!ok) node.Denied = true;
            Interlocked.Add(ref Files, cnt);
            Interlocked.Add(ref Bytes, own);
            Interlocked.Add(ref Dirs, kids.Count);
            node.Children = kids;

            if (kids.Count > 1 && depth < 4)
            {
                try
                {
                    Parallel.ForEach(kids, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount), CancellationToken = ct },
                        k => ScanRec(k, depth + 1));
                }
                catch (OperationCanceledException) { return; }
            }
            else
            {
                foreach (var k in kids) { if (ct.IsCancellationRequested) return; ScanRec(k, depth + 1); }
            }

            long total = own, files = cnt;
            foreach (var k in kids) { total += k.Size; files += k.FileCount; }
            node.Size = total;
            node.FileCount = files;
        }

        void AddTop(string path, string name, long size, DateTime t)
        {
            lock (topLock)
            {
                top.Add(new FileEntry { Path = path, Name = name, Size = size, Modified = t });
                if (top.Count >= TopN * 2)
                {
                    top.Sort((a, b) => b.Size.CompareTo(a.Size));
                    top.RemoveRange(TopN, top.Count - TopN);
                    Volatile.Write(ref topMin, top[top.Count - 1].Size);
                }
            }
        }

        public static List<FileEntry> ListFiles(string dir)
        {
            var list = new List<FileEntry>();
            Native.Enumerate(dir, (n, attr, size, time) =>
            {
                if ((attr & Native.ATTR_DIRECTORY) != 0 || Native.IsCloudOnly(attr)) return;
                list.Add(new FileEntry { Name = n, Path = Native.Combine(dir, n), Size = size, Modified = time });
            });
            return list;
        }

        /// <summary>Gaseste nodul pentru un folder (dupa calea completa).</summary>
        public static DirNode Find(DirNode root, string dirPath)
        {
            if (root == null) return null;
            var rp = root.Path.TrimEnd('\\');
            var dp = dirPath.TrimEnd('\\');
            if (string.Equals(rp, dp, StringComparison.OrdinalIgnoreCase)) return root;
            if (!dp.StartsWith(rp + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            var parts = dp.Substring(rp.Length + 1).Split('\\');
            var cur = root;
            foreach (var p in parts)
            {
                cur = cur.Children.FirstOrDefault(c => string.Equals(c.Name, p, StringComparison.OrdinalIgnoreCase));
                if (cur == null) return null;
            }
            return cur;
        }

        public static void Subtract(DirNode from, long bytes, long files)
        {
            for (var n = from; n != null; n = n.Parent)
            {
                n.Size = Math.Max(0, n.Size - bytes);
                n.FileCount = Math.Max(0, n.FileCount - files);
            }
        }
    }
}
