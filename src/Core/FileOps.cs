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
            string profile = Norm(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (p.Length <= 2)
                return new SafetyResult { Blocked = true, Message = L.T("You can't delete a whole drive.", "Nu poți șterge o unitate întreagă.") };
            if (p == profile)
                return new SafetyResult { Blocked = true, Message = L.T("This is your user folder and can't be deleted.", "Acesta e folderul tău de utilizator și nu poate fi șters.") };
            var ins = Advisor.Explain(path, isDir);
            if (ins.Special == "hiberfil")
                return new SafetyResult { Blocked = true, OfferHibernateOff = true, Message = ins.What + "\n\n" + ins.Advice };
            if (ins.V == Verdict.System)
                return new SafetyResult { Blocked = true, Message = ins.What + (ins.Advice != null ? "\n\n" + ins.Advice : "") };
            if (ins.V == Verdict.App)
                return new SafetyResult { Message = ins.What + " " + L.T("Better: uninstall it from the Programs page so nothing breaks or stays behind.", "Mai bine: dezinstalează-l din pagina Programe, ca să nu se strice nimic și să nu rămână resturi.") };
            if (ins.V == Verdict.Review)
                return new SafetyResult { Message = ins.Advice ?? ins.What };
            return new SafetyResult();
        }

        /// <summary>Goleste un folder (sterge tot continutul), dar pastreaza folderul.</summary>
        public static long EmptyDir(string dir, out int failed)
        {
            long freed = 0; int f = 0;
            var subs = new System.Collections.Generic.List<(string path, bool link)>();
            Native.Enumerate(dir, (n, attr, size, time) =>
            {
                var full = Native.Combine(dir, n);
                if ((attr & Native.ATTR_DIRECTORY) != 0) subs.Add((full, (attr & Native.ATTR_REPARSE) != 0));
                else if (Native.DeleteFileForce(full)) freed += Native.IsCloudOnly(attr) ? 0 : size;
                else f++;
            });
            foreach (var (sp, link) in subs)
            {
                if (link) { if (!Native.RemoveDirectoryW(Native.LongPath(sp))) f++; continue; }
                freed += DeletePermanent(sp, true, out int ff);
                f += ff;
            }
            failed = f;
            return freed;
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
                catch (OperationCanceledException) { tcs.SetResult(L.T("Cancelled.", "Operațiune anulată.")); }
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
