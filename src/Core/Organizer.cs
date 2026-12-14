using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SnowSweep
{
    class OrgCategory
    {
        public string Folder, Glyph;
        public string[] Exts;
        public List<FileInfo> Files = new List<FileInfo>();
        public long Size => Files.Sum(f => f.Length);
    }

    static class Organizer
    {
        public static List<OrgCategory> Categories() => new List<OrgCategory>
        {
            new OrgCategory { Folder = L.T("Images", "Imagini"), Glyph = "", Exts = new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".heif", ".svg", ".tif", ".tiff", ".ico", ".raw", ".cr2", ".nef", ".psd", ".avif" } },
            new OrgCategory { Folder = L.T("Videos", "Video"), Glyph = "", Exts = new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".mpg", ".mpeg", ".3gp" } },
            new OrgCategory { Folder = L.T("Music", "Muzică"), Glyph = "", Exts = new[] { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".wma", ".opus", ".aiff" } },
            new OrgCategory { Folder = L.T("Documents", "Documente"), Glyph = "", Exts = new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".rtf", ".odt", ".ods", ".odp", ".csv", ".md", ".epub", ".xps" } },
            new OrgCategory { Folder = L.T("Archives", "Arhive"), Glyph = "", Exts = new[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".img", ".cab" } },
            new OrgCategory { Folder = L.T("Installers", "Instalatori"), Glyph = "", Exts = new[] { ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".apk" } },
            new OrgCategory { Folder = L.T("Code", "Cod"), Glyph = "", Exts = new[] { ".py", ".js", ".ts", ".html", ".htm", ".css", ".json", ".xml", ".cs", ".cpp", ".c", ".h", ".java", ".php", ".sql", ".ps1", ".bat", ".sh", ".ipynb" } },
            new OrgCategory { Folder = L.T("Torrents", "Torrente"), Glyph = "", Exts = new[] { ".torrent" } },
        };

        static readonly string[] Skip = { ".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload" };

        public static List<OrgCategory> Preview(string dir)
        {
            var cats = Categories();
            var di = new DirectoryInfo(dir);
            foreach (var f in di.EnumerateFiles())
            {
                try
                {
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    var ext = f.Extension.ToLowerInvariant();
                    if (Skip.Contains(ext) || f.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    var c = cats.FirstOrDefault(x => x.Exts.Contains(ext));
                    c?.Files.Add(f);
                }
                catch { }
            }
            return cats;
        }

        public static List<(string from, string to)> Run(string dir, List<OrgCategory> cats, out int failed)
        {
            var moves = new List<(string, string)>();
            failed = 0;
            foreach (var c in cats)
            {
                if (c.Files.Count == 0) continue;
                var target = Path.Combine(dir, c.Folder);
                try { Directory.CreateDirectory(target); } catch { failed += c.Files.Count; continue; }
                foreach (var f in c.Files)
                {
                    try
                    {
                        var dest = Unique(Path.Combine(target, f.Name));
                        File.Move(f.FullName, dest);
                        moves.Add((f.FullName, dest));
                    }
                    catch { failed++; }
                }
            }
            return moves;
        }

        public static int Undo(List<(string from, string to)> moves)
        {
            int n = 0;
            var dirs = new HashSet<string>();
            foreach (var (from, to) in moves)
            {
                try
                {
                    if (!File.Exists(to)) continue;
                    File.Move(to, Unique(from));
                    dirs.Add(Path.GetDirectoryName(to));
                    n++;
                }
                catch { }
            }
            foreach (var d in dirs)
                try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
            return n;
        }

        static string Unique(string path)
        {
            if (!File.Exists(path)) return path;
            var dir = Path.GetDirectoryName(path);
            var name = Path.GetFileNameWithoutExtension(path);
            var ext = Path.GetExtension(path);
            for (int i = 2; ; i++)
            {
                var p = Path.Combine(dir, $"{name} ({i}){ext}");
                if (!File.Exists(p)) return p;
            }
        }
    }
}
