using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace SnowSweep
{
    class SafetyResult
    {
        public bool Blocked;
        public string Message;
        public bool OfferHibernateOff;
    }

    static class FileOps
    {
        static string Norm(string p) => (p ?? "").TrimEnd('\\').ToLowerInvariant();

        public static SafetyResult Check(string path, bool isDir)
        {
            var p = Norm(path);
            var name = Path.GetFileName(p);
            string win = Norm(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            string pf = Norm(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            string pf86 = Norm(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            string pd = Norm(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
            string profile = Norm(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            string users = Norm(Path.GetDirectoryName(profile) ?? "");

            if (p.Length <= 2)
                return new SafetyResult { Blocked = true, Message = "Nu poți șterge o unitate întreagă." };
            if (name == "hiberfil.sys")
                return new SafetyResult { Blocked = true, OfferHibernateOff = true, Message = "Acesta este fișierul de hibernare, gestionat de Windows. Nu poate fi șters direct, dar îl poți elimina dezactivând hibernarea (Fast Startup va fi și el oprit)." };
            if (name == "pagefile.sys" || name == "swapfile.sys")
                return new SafetyResult { Blocked = true, Message = "Acesta este fișierul de paginare (memorie virtuală) al Windows. Mărimea lui se poate schimba din Setări avansate de sistem → Performanță → Memorie virtuală." };
            if (name == "dumpstack.log.tmp" || p.Contains("\\system volume information") || p.Contains("\\$recycle.bin") || p.EndsWith("\\$windows.~ws") || p.Contains("\\windows\\winsxs"))
                return new SafetyResult { Blocked = true, Message = "Acesta este un element protejat al sistemului. Pentru a curăța coșul sau fișierele de sistem folosește secțiunea Curățare junk." };
            if (p == win || p.StartsWith(win + "\\"))
                return new SafetyResult { Blocked = true, Message = "Folderul Windows conține fișiere de sistem. Ștergerea lor poate face PC-ul să nu mai pornească. Folosește Curățare junk pentru partea sigură." };
            if (p == pf || p == pf86 || p == pd || p == users || p == profile || p == win)
                return new SafetyResult { Blocked = true, Message = "Acesta este un folder de bază al Windows și nu poate fi șters." };

            if (p.StartsWith(pf + "\\") || (pf86.Length > 0 && p.StartsWith(pf86 + "\\")))
                return new SafetyResult { Message = "Folderul aparține probabil unui program instalat. Recomandat: dezinstalează-l din secțiunea Programe, ca să nu rămână resturi în sistem." };
            if (p.StartsWith(pd + "\\") || p.Contains("\\appdata\\"))
                return new SafetyResult { Message = "Folderul conține date ale unor aplicații. Unele programe s-ar putea să-și piardă setările sau să nu mai funcționeze corect." };
            return new SafetyResult();
        }

        /// <summary>Muta in Cosul de reciclare (ruleaza pe un fir STA dedicat).</summary>
        public static Task<string> ToRecycleBin(string path, bool isDir)
        {
            var tcs = new TaskCompletionSource<string>();
            var t = new Thread(() =>
            {
                try
                {
                    if (isDir) FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    else FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                    tcs.SetResult(null);
                }
                catch (OperationCanceledException) { tcs.SetResult("Operațiune anulată."); }
                catch (Exception ex) { tcs.SetResult(ex.Message); }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            return tcs.Task;
        }

        /// <summary>Stergere definitiva. Returneaza bytes eliberati; failed = cate elemente nu s-au putut sterge.</summary>
        public static long DeletePermanent(string path, bool isDir, out int failed)
        {
            failed = 0;
            if (!isDir)
            {
                long size = 0;
                try { size = new FileInfo(path).Length; } catch { }
                if (Native.DeleteFileForce(path)) return size;
                failed = 1; return 0;
            }
            long freed = 0; int f = 0;
            DeleteDirRec(path, ref freed, ref f);
            failed = f;
            return freed;
        }

        static void DeleteDirRec(string dir, ref long freed, ref int failed)
        {
            var subdirs = new System.Collections.Generic.List<(string path, bool link)>();
            long fr = 0; int fl = 0;
            Native.Enumerate(dir, (n, attr, size, time) =>
            {
                var full = Native.Combine(dir, n);
                if ((attr & Native.ATTR_DIRECTORY) != 0) subdirs.Add((full, (attr & Native.ATTR_REPARSE) != 0));
                else if (Native.DeleteFileForce(full)) fr += Native.IsCloudOnly(attr) ? 0 : size;
                else fl++;
            });
            freed += fr; failed += fl;
            foreach (var (p, link) in subdirs)
            {
                if (!link) DeleteDirRec(p, ref freed, ref failed);
                else if (!Native.RemoveDirectoryW(Native.LongPath(p))) failed++;
            }
            var lp = Native.LongPath(dir);
            if (!Native.RemoveDirectoryW(lp))
            {
                Native.SetFileAttributesW(lp, Native.ATTR_NORMAL);
                if (!Native.RemoveDirectoryW(lp) && failed == 0) failed++;
            }
        }

        public static void ShowInExplorer(string path, bool isDir)
        {
            try
            {
                if (isDir) System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
                else System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
            }
            catch { }
        }

        public static void Open(string target, string args = null)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true };
                if (args != null) psi.Arguments = args;
                System.Diagnostics.Process.Start(psi);
            }
            catch { }
        }
    }
}
