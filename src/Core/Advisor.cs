using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SnowSweep
{
    enum Verdict { Unknown, Safe, Optional, Review, App, Personal, System }

    class Insight
    {
        public Verdict V = Verdict.Unknown;
        public string Title, What, Advice;
        public InstalledApp App;
        /// <summary>Actiune speciala: "recycle", "hiberfil", "winold", "dism".</summary>
        public string Special;
        /// <summary>La foldere "sigure": stergem doar continutul, pastram folderul (aplicatiile il asteapta).</summary>
        public bool KeepFolder = true;
        /// <summary>Nu il propunem la curatarea automata (decizie prea personala sau riscanta).</summary>
        public bool NoSweep;
    }

    /// <summary>
    /// "Creierul" aplicatiei: explica ce este un fisier/folder si daca poate fi sters in siguranta.
    /// Regulile sunt conservatoare: SAFE inseamna doar cache/temp/rapoarte care se refac singure.
    /// </summary>
    static class Advisor
    {
        static List<InstalledApp> apps = new List<InstalledApp>();
        static List<(string loc, InstalledApp app)> locs = new List<(string, InstalledApp)>();
        public static volatile bool Ready;
        static Task initTask;

        static string N(string p) => (p ?? "").Trim().Trim('"').TrimEnd('\\').ToLowerInvariant();

        static readonly string win = N(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        static readonly string sysRoot = N(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\");
        static readonly string pf = N(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        static readonly string pf86 = N(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        static readonly string pd = N(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
        static readonly string profile = N(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        static readonly string local = N(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        static readonly string roaming = N(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        static readonly string temp = N(Path.GetTempPath());
        static readonly string downloads = N(Native.DownloadsFolder());

        public static string SysDrive => sysRoot + "\\";

        public static Task Init()
        {
            if (initTask == null)
                initTask = Task.Run(() =>
                {
                    try
                    {
                        var a = Apps.Load();
                        var l = new List<(string, InstalledApp)>();
                        foreach (var x in a)
                        {
                            var il = N(x.InstallLocation);
                            if (il.Length < 4) continue;
                            // ignoram locatii prea generale (radacina, Program Files, Windows...)
                            if (il == pf || il == pf86 || il == win || il == pd || il == profile || il == local || il == roaming || il.Count(c => c == '\\') < 1) continue;
                            if (il == pf + "\\common files" || il == pf86 + "\\common files") continue;
                            l.Add((il, x));
                        }
                        apps = a;
                        locs = l.OrderByDescending(t => t.Item1.Length).ToList();
                    }
                    catch (Exception ex) { Log.Write("advisor init: " + ex.Message); }
                    Ready = true;
                });
            return initTask;
        }

        public static List<InstalledApp> InstalledApps => apps;

        static bool Under(string p, string root) => root.Length > 0 && (p == root || p.StartsWith(root + "\\"));
        static bool UnderStrict(string p, string root) => root.Length > 0 && p.StartsWith(root + "\\");

        static readonly HashSet<string> CacheNames = new HashSet<string>
        {
            "cache", "cache2", "caches", "code cache", "gpucache", "shadercache", "grshadercache", "graphitedawncache", "dawncache",
            "dawnwebgpucache", "dawngraphitecache", "cachedata", "cacheddata", "cache_data", "inetcache", "crashpad", "crashdumps",
            "crashreports", "crash reports", "crashes", "d3dscache", "dxcache", "glcache", "dxccache", "htmlcache", "httpcache",
            "media cache", "temp", "tmp", "squirreltemp", "logs", "log", "webcache", "blob_storage", "shader cache", "nv_cache",
            "pending pings", "startupcache", "thumbnails", "dumps"
        };

        static readonly HashSet<string> WinComponents = new HashSet<string>
        {
            "common files", "windows defender", "windows defender advanced threat protection", "windows nt", "windows mail",
            "windows media player", "windows photo viewer", "windows portable devices", "windows security", "windows sidebar",
            "windowspowershell", "internet explorer", "microsoft update health tools", "modifiablewindowsapps", "reference assemblies",
            "msbuild", "dotnet", "microsoft.net", "uninstall information", "windows journal", "windows multimedia platform", "microsoft"
        };

        public static string Badge(Verdict v)
        {
            switch (v)
            {
                case Verdict.Safe: return L.T("SAFE TO DELETE", "SIGUR DE ȘTERS");
                case Verdict.Optional: return L.T("YOUR CHOICE", "LA ALEGEREA TA");
                case Verdict.Review: return L.T("CHECK FIRST", "VERIFICĂ ÎNTÂI");
                case Verdict.App: return L.T("PROGRAM", "PROGRAM");
                case Verdict.Personal: return L.T("YOUR FILES", "FIȘIERELE TALE");
                case Verdict.System: return L.T("WINDOWS · KEEP", "WINDOWS · PĂSTREAZĂ");
                default: return null;
            }
        }

        static Insight I(Verdict v, string titleEn, string titleRo, string whatEn, string whatRo, string advEn = null, string advRo = null, string special = null)
            => new Insight { V = v, Title = L.T(titleEn, titleRo), What = L.T(whatEn, whatRo), Advice = advEn == null ? null : L.T(advEn, advRo), Special = special };

        static Insight NS(Insight i) { i.NoSweep = true; return i; }

        static Insight Cache(string what = null) => I(Verdict.Safe, "Cache", "Cache",
            "Temporary data an app saved so it loads faster. It is recreated automatically when needed.",
            "Date temporare salvate de o aplicație ca să se încarce mai repede. Se refac automat când e nevoie.",
            "Safe to delete. The app may be a little slower the first time you open it.",
            "Se poate șterge în siguranță. Aplicația poate porni puțin mai încet prima dată.");

        static Insight Temp() => I(Verdict.Safe, "Temporary files", "Fișiere temporare",
            "Files programs and installers create while running and forget to delete.",
            "Fișiere create de programe și instalatori în timp ce rulează, pe care uită să le șteargă.",
            "Safe to delete. Files still in use are skipped automatically.",
            "Se pot șterge în siguranță. Fișierele încă folosite sunt sărite automat.");

        static Insight Crash() => I(Verdict.Safe, "Crash dumps & error reports", "Crash dumps și rapoarte de erori",
            "Memory snapshots and reports saved when Windows or an app crashed. Only useful to developers for debugging.",
            "Instantanee de memorie și rapoarte salvate când Windows sau o aplicație s-a blocat. Utile doar programatorilor.",
            "Safe to delete.", "Se pot șterge în siguranță.");

        static Insight Logs() => I(Verdict.Safe, "Log files", "Fișiere jurnal (log)",
            "Text files where Windows and apps write what they did, for troubleshooting.",
            "Fișiere text în care Windows și aplicațiile notează ce au făcut, pentru depanare.",
            "Safe to delete.", "Se pot șterge în siguranță.");

        public static Insight Explain(string path, bool isDir)
        {
            var p = N(path);
            var name = Path.GetFileName(p);
            var parent = N(Path.GetDirectoryName(p) ?? "");
            var ext = isDir ? "" : Fmt.Ext(name);
            Insight r;

            // ---------- radacina discului de sistem ----------
            if (parent == sysRoot || parent + "\\" == sysRoot)
            {
                r = RootItem(name, isDir);
                if (r != null) return r;
            }

            // ---------- Windows ----------
            if (Under(p, win)) return WindowsItem(p, name, isDir);

            // ---------- Program Files: radacina si componente Windows ----------
            if (p == pf || p == pf86)
                return I(Verdict.System, "Program Files", "Program Files",
                    "Where installed programs live. It's big because of the programs (and games) you installed — open it to see exactly which one takes the space.",
                    "Aici stau programele instalate. E mare din cauza programelor (și jocurilor) pe care le-ai instalat — deschide-l ca să vezi exact care ocupă spațiul.",
                    "Never delete it. Uninstall the programs you don't use instead.",
                    "Nu-l șterge niciodată. Dezinstalează programele pe care nu le folosești.");
            if ((parent == pf || parent == pf86) && name == "windowsapps")
                return I(Verdict.System, "Microsoft Store apps", "Aplicații Microsoft Store",
                    "Apps and games installed from the Microsoft Store / Xbox app.", "Aplicații și jocuri instalate din Microsoft Store / aplicația Xbox.",
                    "Remove them from Settings → Apps → Installed apps.", "Elimină-le din Setări → Aplicații → Aplicații instalate.");
            if ((parent == pf || parent == pf86) && WinComponents.Contains(name))
                return I(Verdict.System, "Windows component", "Componentă Windows",
                    "Shared files used by Windows and many programs.", "Fișiere comune folosite de Windows și de multe programe.",
                    "Keep it.", "Păstrează-l.");

            // ---------- reguli precise pentru junk cunoscut ----------
            r = KnownJunk(p, name, parent, isDir);
            if (r != null) return r;

            // ---------- program instalat ----------
            r = AppItem(p, name);
            if (r != null) return r;

            // ---------- jocuri / launchere ----------
            r = GameItem(p, name, parent, isDir);
            if (r != null) return r;

            // ---------- folder orfan in Program Files ----------
            if (isDir && (parent == pf || parent == pf86))
            {
                if (!Ready) return I(Verdict.Unknown, name, name, L.T("Analyzing…", "Se analizează…"), "Se analizează…");
                return I(Verdict.Review, "Not linked to an installed program", "Nu aparține niciunui program instalat",
                    "No installed program uses this folder. It is often a leftover from something you already uninstalled — or a component shared by several apps.",
                    "Niciun program instalat nu folosește acest folder. De obicei e un rest de la ceva ce ai dezinstalat deja — sau o componentă folosită de mai multe aplicații.",
                    "If you don't recognize it, look inside first (Show in Explorer). Leftovers from uninstalled programs are safe to delete.",
                    "Dacă nu-l recunoști, uită-te întâi înăuntru (Arată în Explorer). Resturile programelor dezinstalate se pot șterge.");
            }

            // ---------- folderul utilizatorului ----------
            r = ProfileItem(p, name, parent, isDir);
            if (r != null) return r;

            // ---------- dupa tipul fisierului ----------
            if (!isDir)
            {
                r = FileItem(p, name, ext);
                if (r != null) return r;
            }

            return isDir
                ? I(Verdict.Unknown, "Folder", "Folder", "No specific information about this folder. Open it to see what takes the space.", "Nu am informații specifice despre acest folder. Deschide-l ca să vezi ce ocupă spațiul.")
                : I(Verdict.Unknown, "File", "Fișier", "No specific information about this file.", "Nu am informații specifice despre acest fișier.");
        }

        static Insight RootItem(string name, bool isDir)
        {
            switch (name)
            {
                case "hiberfil.sys":
                    return I(Verdict.Optional, "Hibernation file", "Fișierul de hibernare",
                        "Windows saves your RAM here when the PC hibernates, and it's also used by Fast Startup. It is usually 40–75% of your RAM size.",
                        "Windows salvează aici memoria RAM când PC-ul intră în hibernare; e folosit și de Fast Startup. De obicei are 40–75% din mărimea RAM-ului.",
                        "Turn off hibernation to remove it (one click). You lose Hibernate and Fast Startup; Sleep keeps working normally.",
                        "Dezactivează hibernarea ca să dispară (un click). Pierzi Hibernarea și Fast Startup; modul Sleep merge în continuare.", "hiberfil");
                case "pagefile.sys":
                    return I(Verdict.System, "Page file (virtual memory)", "Fișier de paginare (memorie virtuală)",
                        "Extra memory Windows uses when RAM is full. Without it some apps and games crash.",
                        "Memorie suplimentară folosită de Windows când RAM-ul e plin. Fără el unele aplicații și jocuri se închid.",
                        "Keep it. (It can be resized in System → Advanced → Performance → Virtual memory, but that's not recommended.)",
                        "Păstrează-l. (Se poate redimensiona din Sistem → Avansat → Performanță → Memorie virtuală, dar nu e recomandat.)");
                case "swapfile.sys":
                case "dumpstack.log.tmp":
                case "dumpstack.log":
                    return I(Verdict.System, "Windows system file", "Fișier de sistem Windows", "Managed by Windows.", "Gestionat de Windows.", "Keep it.", "Păstrează-l.");
                case "windows.old":
                    return I(Verdict.Optional, "Previous Windows installation", "Instalarea Windows anterioară",
                        "A full copy of your old Windows, kept after a big update so you can roll back. Often 10–30 GB.",
                        "O copie completă a Windows-ului vechi, păstrată după o actualizare mare ca să poți reveni. Deseori 10–30 GB.",
                        "If everything works fine, delete it. You just won't be able to go back to the previous Windows version.",
                        "Dacă totul merge bine, șterge-o. Doar că nu vei mai putea reveni la versiunea anterioară de Windows.", "winold");
                case "$windows.~bt":
                case "$windows.~ws":
                case "$winreagent":
                case "$getcurrent":
                case "esd":
                    return I(Verdict.Optional, "Windows upgrade leftovers", "Resturi de la actualizarea Windows",
                        "Temporary files left behind by a Windows upgrade.", "Fișiere temporare rămase după o actualizare de Windows.",
                        "Safe to remove once the upgrade has finished.", "Se pot șterge după ce actualizarea s-a terminat.", "winold");
                case "$recycle.bin":
                    return I(Verdict.Safe, "Recycle Bin", "Coșul de reciclare",
                        "Files you already deleted. They still take space until the bin is emptied.",
                        "Fișiere pe care le-ai șters deja. Ocupă spațiu până golești coșul.",
                        "Empty it if you don't need to recover anything.", "Golește-l dacă nu vrei să recuperezi nimic.", "recycle");
                case "system volume information":
                    return I(Verdict.System, "Restore points", "Puncte de restaurare",
                        "System Restore points and shadow copies that let you undo system changes.",
                        "Punctele de restaurare ale sistemului, care îți permit să anulezi modificări.",
                        "To use less space, lower the limit: Start → 'Create a restore point' → Configure.",
                        "Ca să ocupe mai puțin, scade limita: Start → „Creare punct de restaurare” → Configurare.");
                case "recovery":
                    return I(Verdict.System, "Recovery environment", "Mediul de recuperare", "Tools used to repair Windows when it doesn't start.", "Unelte folosite pentru repararea Windows-ului când nu pornește.", "Keep it.", "Păstrează-l.");
                case "nvidia":
                case "amd":
                    if (!isDir) return null;
                    return I(Verdict.Safe, "Driver installer leftovers", "Resturi de la instalarea driverelor",
                        "Files extracted when you installed graphics drivers. They are not needed after installation.",
                        "Fișiere extrase când ai instalat driverele plăcii video. Nu mai sunt necesare după instalare.",
                        "Safe to delete.", "Se pot șterge în siguranță.");
                case "perflogs":
                    return Logs();
                case "msocache":
                    return NS(I(Verdict.Optional, "Office setup cache", "Cache-ul de instalare Office", "A copy of the Office setup files used for repairs.", "O copie a fișierelor de instalare Office, folosită la reparare.",
                        "Can be deleted; Office may ask for the installer if it ever needs a repair.", "Se poate șterge; Office ți-ar putea cere kitul de instalare la o reparare."));
                case "users":
                    return I(Verdict.System, "User accounts", "Conturile de utilizator", "Each account's personal files, settings and app data.", "Fișierele personale, setările și datele aplicațiilor fiecărui cont.", "Open it to see what's inside.", "Deschide-l ca să vezi ce conține.");
                case "programdata":
                    return I(Verdict.System, "ProgramData", "ProgramData", "Data shared by programs for all users (settings, licenses, caches).", "Date comune ale programelor pentru toți utilizatorii (setări, licențe, cache).", "Don't delete it as a whole.", "Nu-l șterge în întregime.");
                case "xboxgames":
                    return I(Verdict.App, "Xbox / Microsoft Store games", "Jocuri Xbox / Microsoft Store", "Games installed with the Xbox app.", "Jocuri instalate cu aplicația Xbox.", "Uninstall games from the Xbox app or Settings → Apps.", "Dezinstalează jocurile din aplicația Xbox sau din Setări → Aplicații.");
            }
            return null;
        }

        static Insight WindowsItem(string p, string name, bool isDir)
        {
            if (p == win)
                return I(Verdict.System, "Windows", "Windows", "The operating system itself.", "Sistemul de operare propriu-zis.",
                    "Never delete it. Smart Clean safely removes the junk inside it.", "Nu-l șterge niciodată. Curățarea inteligentă elimină în siguranță junk-ul din el.");
            var rel = p.Substring(win.Length + 1);
            bool S(string x) => rel == x || rel.StartsWith(x + "\\");

            if (S("softwaredistribution\\download") || S("softwaredistribution\\deliveryoptimization") || S("serviceprofiles\\networkservice\\appdata\\local\\microsoft\\windows\\deliveryoptimization"))
                return I(Verdict.Safe, "Windows Update downloads", "Descărcări Windows Update",
                    "Update packages Windows already installed. They are kept only in case an update has to be installed again.",
                    "Pachete de actualizare deja instalate. Sunt păstrate doar în caz că o actualizare trebuie reinstalată.",
                    "Safe to delete.", "Se pot șterge în siguranță.");
            if (S("softwaredistribution"))
                return I(Verdict.System, "Windows Update database", "Baza de date Windows Update", "Tracks which updates are installed.", "Ține evidența actualizărilor instalate.", "Keep it.", "Păstrează-l.");
            if (S("temp")) return Temp();
            if (S("logs") || S("panther") || S("debug")) return Logs();
            if (S("minidump") || S("livekernelreports") || rel == "memory.dmp") return Crash();
            if (S("prefetch"))
                return NS(I(Verdict.Optional, "Prefetch", "Prefetch", "Helps your apps start faster. Small and rebuilt automatically.", "Ajută aplicațiile să pornească mai repede. E mic și se reface singur.",
                    "Not worth deleting — it frees almost nothing and slows the next app starts.", "Nu merită șters — eliberează aproape nimic și încetinește următoarele porniri."));
            if (S("installer\\$patchcache$"))
                return NS(I(Verdict.Optional, "Patch baseline cache", "Cache pentru patch-uri", "Original copies of files that patches modified.", "Copii originale ale fișierelor modificate de patch-uri.",
                    "Can be removed; future patches of some programs may ask for the original installer.", "Se poate șterge; unele patch-uri viitoare ar putea cere kitul original."));
            if (S("installer"))
                return I(Verdict.System, "Windows Installer cache", "Cache-ul Windows Installer",
                    "Copies of the installers (.msi) needed to update, repair and uninstall your programs.",
                    "Copii ale instalatorilor (.msi) necesare ca să actualizezi, repari și dezinstalezi programele.",
                    "Never delete manually — uninstallers would stop working. Uninstall unused programs instead.",
                    "Nu-l șterge manual — dezinstalatoarele n-ar mai funcționa. Dezinstalează programele nefolosite.");
            if (S("winsxs"))
                return I(Verdict.System, "Component store (WinSxS)", "Depozitul de componente (WinSxS)",
                    "Windows components plus backups of files replaced by updates. Explorer shows it bigger than it really is, because most files are shared with System32.",
                    "Componentele Windows plus copii de rezervă ale fișierelor înlocuite de actualizări. Pare mai mare decât e, pentru că majoritatea fișierelor sunt comune cu System32.",
                    "Never delete manually. Use 'Windows update cleanup' in Smart Clean to shrink it safely.",
                    "Nu-l șterge manual. Folosește „Curățare actualizări Windows” din Curățare inteligentă.", "dism");
            if (S("system32") || S("syswow64"))
                return I(Verdict.System, "Core system files", "Fișiere de bază ale sistemului", "Drivers, services and programs Windows needs to run.", "Drivere, servicii și programe de care Windows are nevoie ca să ruleze.", "Never delete.", "Nu șterge niciodată.");
            if (S("fonts")) return I(Verdict.System, "Fonts", "Fonturi", "The fonts installed on your PC.", "Fonturile instalate pe PC.", "Keep it.", "Păstrează-l.");
            if (S("assembly") || S("microsoft.net")) return I(Verdict.System, ".NET Framework", ".NET Framework", "Libraries many programs need.", "Biblioteci de care au nevoie multe programe.", "Keep it.", "Păstrează-l.");
            return I(Verdict.System, "Part of Windows", "Parte din Windows", "Required by the operating system.", "Necesar sistemului de operare.", "Keep it.", "Păstrează-l.");
        }

        static Insight KnownJunk(string p, string name, string parent, bool isDir)
        {
            if (Under(p, temp)) return Temp();
            if (Under(p, local + "\\microsoft\\windows\\inetcache") || Under(p, local + "\\microsoft\\windows\\explorer") && name.StartsWith("thumbcache"))
                return Cache();
            if (Under(p, pd + "\\microsoft\\windows\\wer") || Under(p, local + "\\microsoft\\windows\\wer") || Under(p, local + "\\crashdumps")) return Crash();
            if (Under(p, pd + "\\nvidia corporation\\downloader") || Under(p, pd + "\\nvidia corporation\\installer2") || Under(p, local + "\\nvidia corporation\\nv_cache"))
                return I(Verdict.Safe, "Old NVIDIA driver files", "Fișiere vechi de driver NVIDIA", "Downloaded driver installers and caches from NVIDIA.", "Instalatori și cache descărcate de driverul NVIDIA.", "Safe to delete.", "Se pot șterge în siguranță.");
            if (Under(p, pd + "\\package cache"))
                return NS(I(Verdict.Optional, "Installer package cache", "Cache de pachete de instalare",
                    "Setup files kept by Visual Studio, .NET, Office and other apps to repair or uninstall them.",
                    "Fișiere de instalare păstrate de Visual Studio, .NET, Office și alte aplicații pentru reparare sau dezinstalare.",
                    "Deleting can break repair/uninstall of those apps. Only remove it if you really need the space.",
                    "Ștergerea poate strica repararea/dezinstalarea acelor aplicații. Șterge doar dacă ai mare nevoie de spațiu."));

            // Steam
            int sa = p.IndexOf("\\steamapps\\", StringComparison.Ordinal);
            if (sa >= 0)
            {
                var rest = p.Substring(sa + 11);
                if (rest == "shadercache" || rest.StartsWith("shadercache\\"))
                    return I(Verdict.Safe, "Steam shader cache", "Cache shadere Steam", "Precompiled graphics shaders for your games.", "Shadere grafice precompilate pentru jocuri.",
                        "Safe to delete; games rebuild them (first launch may stutter briefly).", "Se poate șterge; jocurile le refac (prima pornire poate sacada puțin).");
                if (rest == "downloading" || rest.StartsWith("downloading\\") || rest == "temp" || rest.StartsWith("temp\\"))
                    return NS(I(Verdict.Optional, "Steam unfinished downloads", "Descărcări Steam neterminate", "Partially downloaded game updates.", "Actualizări de jocuri descărcate parțial.",
                        "Delete only if no download is paused or running in Steam.", "Șterge doar dacă nu ai nicio descărcare în pauză sau în curs în Steam."));
                if (rest == "workshop" || rest.StartsWith("workshop\\"))
                    return NS(I(Verdict.Optional, "Steam Workshop mods", "Moduri Steam Workshop", "Mods and community content for your games.", "Moduri și conținut al comunității pentru jocuri.",
                        "Unsubscribe in Steam for the mods you don't use.", "Dezabonează-te din Steam de la modurile nefolosite."));
            }
            if (p.EndsWith("\\steam\\appcache\\httpcache") || p.EndsWith("\\steam\\htmlcache") || p.EndsWith("\\steam\\dumps") || p.EndsWith("\\steam\\logs") || p.EndsWith("\\steam\\depotcache"))
                return Cache();

            // cache-uri pentru dezvoltatori
            if (Under(p, local + "\\npm-cache") || Under(p, roaming + "\\npm-cache") || Under(p, local + "\\pip\\cache") || Under(p, local + "\\yarn\\cache") || Under(p, local + "\\nuget\\v3-cache") || Under(p, local + "\\pnpm-cache"))
                return I(Verdict.Safe, "Developer package cache", "Cache de pachete pentru programare", "Downloaded packages (npm, pip, yarn, NuGet) kept for faster installs.", "Pachete descărcate (npm, pip, yarn, NuGet) păstrate pentru instalări mai rapide.",
                    "Safe to delete; they are downloaded again when needed.", "Se pot șterge; se descarcă din nou când e nevoie.");
            if (isDir && name == "node_modules")
                return I(Verdict.Optional, "Project dependencies (node_modules)", "Dependențe de proiect (node_modules)", "Libraries of a JavaScript project.", "Bibliotecile unui proiect JavaScript.",
                    "Safe for old projects — run 'npm install' to get them back.", "Sigur pentru proiecte vechi — rulează „npm install” ca să le refaci.");
            if (Under(p, profile + "\\.gradle\\caches") || Under(p, profile + "\\.nuget\\packages") || Under(p, profile + "\\.m2\\repository") || Under(p, profile + "\\.cache"))
                return I(Verdict.Optional, "Developer cache", "Cache pentru programare", "Libraries downloaded by build tools (Gradle, NuGet, Maven).", "Biblioteci descărcate de unelte de build (Gradle, NuGet, Maven).",
                    "Can be deleted; your next build downloads what it needs (slower once).", "Se pot șterge; următorul build descarcă ce îi trebuie (o dată mai lent).");
            if (Under(p, profile + "\\.android\\avd"))
                return NS(I(Verdict.Optional, "Android emulators", "Emulatoare Android", "Virtual Android phones created in Android Studio.", "Telefoane Android virtuale create în Android Studio.", "Delete the ones you don't use from Android Studio → Device Manager.", "Șterge-le pe cele nefolosite din Android Studio → Device Manager."));
            if (p.Contains("\\mobilesync\\backup"))
                return I(Verdict.Optional, "iPhone / iPad backups", "Backup-uri iPhone / iPad", "Backups made by iTunes or Apple Devices.", "Backup-uri făcute de iTunes sau Apple Devices.",
                    "Delete old backups of devices you no longer have.", "Șterge backup-urile vechi ale dispozitivelor pe care nu le mai ai.");

            // foldere cache in datele aplicatiilor
            if (isDir && CacheNames.Contains(name) && (Under(p, profile + "\\appdata") || UnderStrict(p, pd)))
                return name == "logs" || name == "log" ? Logs() : name.Contains("crash") || name == "dumps" ? Crash() : Cache();
            return null;
        }

        public static InstalledApp FindApp(string p)
        {
            foreach (var (loc, app) in locs)
                if (p == loc || p.StartsWith(loc + "\\")) return app;
            return null;
        }

        static Insight AppItem(string p, string name)
        {
            if (!Ready) return null;
            var app = FindApp(p);
            if (app != null)
            {
                var pub = string.IsNullOrEmpty(app.Publisher) ? "" : " (" + app.Publisher + ")";
                var size = app.Size > 0 ? L.T(" Registered size: ", " Mărime înregistrată: ") + Fmt.Size(app.Size) + "." : "";
                var ins = I(Verdict.App, app.Name, app.Name,
                    "Files of the installed program “" + app.Name + "”" + pub + "." + size,
                    "Fișierele programului instalat „" + app.Name + "”" + pub + "." + size,
                    "Don't delete the folder by hand — if you don't use the program, press Uninstall so it's removed cleanly.",
                    "Nu șterge folderul de mână — dacă nu folosești programul, apasă Dezinstalează ca să fie eliminat corect.");
                ins.App = app;
                return ins;
            }
            // folder care contine programe (ex. un folder de producator)
            var inside = locs.Where(t => t.loc.StartsWith(p + "\\")).Select(t => t.app).GroupBy(a => a.Name).Select(g => g.First()).ToList();
            if (inside.Count > 0)
            {
                var names = string.Join(", ", inside.Take(6).Select(a => a.Name)) + (inside.Count > 6 ? "…" : "");
                var ins = I(Verdict.App, "Contains installed programs", "Conține programe instalate",
                    "Installed here: " + names + ".", "Instalate aici: " + names + ".",
                    "Open it to see which program uses the most space, then uninstall the ones you don't need.",
                    "Deschide-l ca să vezi care program ocupă cel mai mult, apoi dezinstalează-le pe cele de care nu ai nevoie.");
                if (inside.Count == 1) { ins.App = inside[0]; ins.Title = inside[0].Name; }
                return ins;
            }
            return null;
        }

        static Insight GameItem(string p, string name, string parent, bool isDir)
        {
            if (!isDir) return null;
            if (parent.EndsWith("\\steamapps\\common"))
                return I(Verdict.App, "Steam game: " + Path.GetFileName(p), "Joc Steam: " + Path.GetFileName(p),
                    "A game installed through Steam.", "Un joc instalat prin Steam.",
                    "If you don't play it anymore, uninstall it from Steam: Library → right-click the game → Manage → Uninstall.",
                    "Dacă nu-l mai joci, dezinstalează-l din Steam: Bibliotecă → click dreapta pe joc → Gestionează → Dezinstalează.");
            if (p.EndsWith("\\steamapps\\common"))
                return I(Verdict.App, "Steam games", "Jocuri Steam", "Every game installed from Steam. Open it to see how big each one is.", "Toate jocurile instalate din Steam. Deschide-l ca să vezi cât ocupă fiecare.",
                    "Uninstall games you don't play from Steam.", "Dezinstalează din Steam jocurile pe care nu le mai joci.");
            if (p.EndsWith("\\steamapps"))
                return I(Verdict.App, "Steam library", "Biblioteca Steam", "Your Steam games, downloads and shader caches.", "Jocurile Steam, descărcările și cache-urile de shadere.", "Open it to see each game.", "Deschide-l ca să vezi fiecare joc.");
            var launchers = new (string folder, string launcher)[]
            {
                ("\\epic games", "Epic Games Launcher"), ("\\riot games", "Riot Client"), ("\\ea games", "EA app"),
                ("\\ubisoft game launcher\\games", "Ubisoft Connect"), ("\\gog galaxy\\games", "GOG Galaxy"), ("\\gog games", "GOG Galaxy"),
                ("\\xboxgames", "Xbox app"), ("\\rockstar games", "Rockstar Games Launcher"), ("\\battle.net", "Battle.net"),
            };
            foreach (var (folder, launcher) in launchers)
                if (parent.EndsWith(folder))
                    return I(Verdict.App, Path.GetFileName(p) + " (" + launcher + ")", Path.GetFileName(p) + " (" + launcher + ")",
                        "A game or app installed with " + launcher + ".", "Un joc sau o aplicație instalată cu " + launcher + ".",
                        "If you don't use it, uninstall it from " + launcher + ".", "Dacă nu-l folosești, dezinstalează-l din " + launcher + ".");
            return null;
        }

        static Insight ProfileItem(string p, string name, string parent, bool isDir)
        {
            if (p == profile)
                return I(Verdict.Personal, "Your user folder", "Folderul tău de utilizator", "Everything that belongs to your account: documents, downloads and app data.", "Tot ce ține de contul tău: documente, descărcări și datele aplicațiilor.", "Open it to see what takes the space.", "Deschide-l ca să vezi ce ocupă spațiul.");
            if (p == downloads)
                return I(Verdict.Personal, "Downloads", "Descărcări", "Everything you downloaded.", "Tot ce ai descărcat.",
                    "Old installers (.exe, .msi), archives and disk images (.iso) here are usually safe to delete after you used them.",
                    "Instalatorii vechi (.exe, .msi), arhivele și imaginile de disc (.iso) de aici se pot șterge de obicei după ce le-ai folosit.");
            if (parent == profile)
            {
                switch (name)
                {
                    case "documents": case "pictures": case "videos": case "music": case "desktop": case "saved games": case "favorites": case "contacts":
                        return I(Verdict.Personal, Cap(name), Cap(name), "Your personal files.", "Fișierele tale personale.", "Only you know what you still need. Look for old videos and duplicates.", "Doar tu știi ce mai îți trebuie. Caută videoclipuri vechi și dubluri.");
                    case "appdata":
                        return I(Verdict.Review, "App data (AppData)", "Datele aplicațiilor (AppData)", "Settings, saves and caches of your programs.", "Setările, salvările și cache-urile programelor tale.",
                            "Don't delete it as a whole — Smart Clean removes the caches inside safely.", "Nu-l șterge în întregime — Curățarea inteligentă elimină în siguranță cache-urile din el.");
                }
                if (name.StartsWith("onedrive") || name == "icloud drive" || name == "dropbox" || name == "google drive")
                    return I(Verdict.Personal, "Cloud folder", "Folder cloud", "Files synced with your cloud storage.", "Fișiere sincronizate cu cloud-ul.", "Use 'Free up space' in the cloud app to keep files online only.", "Folosește „Eliberează spațiu” din aplicația de cloud ca fișierele să rămână doar online.");
            }
            if (p == local || p == roaming || p == profile + "\\appdata\\locallow")
                return I(Verdict.Review, "App data", "Datele aplicațiilor", "Settings and data of your programs.", "Setările și datele programelor.", "Don't delete it as a whole.", "Nu-l șterge în întregime.");
            if (Under(p, local + "\\packages"))
                return I(Verdict.App, "Microsoft Store app data", "Date aplicații Microsoft Store", "Data of apps installed from the Microsoft Store.", "Datele aplicațiilor instalate din Microsoft Store.", "Remove unused Store apps from Settings → Apps.", "Elimină aplicațiile nefolosite din Setări → Aplicații.");
            if (Under(p, local + "\\docker") || Under(p, pd + "\\dockerdesktop") || p.EndsWith("ext4.vhdx"))
                return I(Verdict.Review, "Virtual Linux disk (WSL / Docker)", "Disc Linux virtual (WSL / Docker)", "Holds your Linux distributions or Docker images and containers.", "Conține distribuțiile Linux sau imaginile și containerele Docker.",
                    "Clean from inside: 'docker system prune' or remove unused WSL distros. Don't delete the file.", "Curăță din interior: „docker system prune” sau elimină distribuțiile WSL nefolosite. Nu șterge fișierul.");
            if (parent == local || parent == roaming || parent == profile + "\\appdata\\locallow")
                return I(Verdict.Review, "Data of “" + Path.GetFileName(p) + "”", "Datele „" + Path.GetFileName(p) + "”",
                    "Settings and data saved by this app.", "Setări și date salvate de această aplicație.",
                    "Deleting resets the app (you may lose settings, logins or game saves). Safe only if the app is uninstalled.",
                    "Ștergerea resetează aplicația (poți pierde setări, logări sau salvări de jocuri). Sigur doar dacă aplicația e dezinstalată.");
            return null;
        }

        static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        static Insight FileItem(string p, string name, string ext)
        {
            bool inDownloads = UnderStrict(p, downloads);
            switch (ext)
            {
                case ".dmp": case ".mdmp": case ".hdmp": return Crash();
                case ".tmp": case ".temp":
                    return I(Verdict.Optional, "Temporary file", "Fișier temporar", "A temporary file some program forgot to delete.", "Un fișier temporar pe care un program a uitat să-l șteargă.", "Usually safe to delete if it's old.", "De obicei se poate șterge dacă e vechi.");
                case ".log": case ".etl": return Logs();
                case ".iso": case ".img":
                    return I(Verdict.Optional, "Disk image", "Imagine de disc", "A copy of a DVD or installer (for example a Windows or Linux setup).", "O copie a unui DVD sau a unui kit de instalare (de ex. Windows sau Linux).",
                        "If you already installed what's inside, you can delete it (and download it again if ever needed).", "Dacă ai instalat deja ce e în ea, o poți șterge (și o descarci din nou dacă e nevoie).");
                case ".exe": case ".msi": case ".msix": case ".msixbundle": case ".appx":
                    if (!inDownloads) return null;
                    return I(Verdict.Optional, "Installer", "Kit de instalare", "A setup file you downloaded.", "Un fișier de instalare pe care l-ai descărcat.",
                        "Once the program is installed, the installer isn't needed anymore.", "După ce programul e instalat, kitul nu mai e necesar.");
                case ".zip": case ".rar": case ".7z": case ".tar": case ".gz":
                    if (!inDownloads) return null;
                    return I(Verdict.Optional, "Archive", "Arhivă", "A compressed archive you downloaded.", "O arhivă comprimată descărcată.",
                        "If you already extracted it, the archive is just a duplicate.", "Dacă ai dezarhivat-o deja, arhiva e doar o dublură.");
                case ".vhd": case ".vhdx": case ".vmdk": case ".vdi": case ".qcow2":
                    return I(Verdict.Review, "Virtual machine disk", "Disc de mașină virtuală", "The hard disk of a virtual machine (Hyper-V, VirtualBox, VMware, WSL).", "Hard disk-ul unei mașini virtuale (Hyper-V, VirtualBox, VMware, WSL).",
                        "Delete it only if you no longer need that virtual machine.", "Șterge-l doar dacă nu mai ai nevoie de mașina virtuală.");
                case ".bak": case ".old":
                    return I(Verdict.Optional, "Backup copy", "Copie de rezervă", "An old backup copy of a file.", "O copie de rezervă veche a unui fișier.", "Usually safe to delete if the original works.", "De obicei se poate șterge dacă originalul funcționează.");
                case ".esd": case ".wim":
                    return I(Verdict.Optional, "Windows install image", "Imagine de instalare Windows", "Compressed Windows setup files.", "Fișiere comprimate de instalare Windows.", "Can be deleted once Windows is installed or upgraded.", "Se poate șterge după instalarea/actualizarea Windows.");
                case ".pst":
                    return I(Verdict.Personal, "Outlook data file", "Fișier de date Outlook", "Your emails stored locally.", "E-mailurile tale stocate local.", "Keep it unless you archived it elsewhere.", "Păstrează-l, dacă nu l-ai arhivat în altă parte.");
                case ".ost":
                    return NS(I(Verdict.Optional, "Outlook offline mailbox", "Căsuța Outlook offline", "An offline copy of your mailbox; Outlook downloads it again from the server.", "O copie offline a căsuței de e-mail; Outlook o descarcă din nou de pe server.", "Can be deleted when Outlook is closed (it will re-sync).", "Se poate șterge cu Outlook închis (se resincronizează)."));
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv": case ".webm": case ".m4v":
                    return I(Verdict.Personal, "Video", "Video", "A video file.", "Un fișier video.", "Large videos are the easiest space to win back — move them to an external drive or the cloud.", "Videoclipurile mari sunt cel mai ușor spațiu de recuperat — mută-le pe un hard extern sau în cloud.");
                case ".jpg": case ".jpeg": case ".png": case ".heic": case ".raw": case ".cr2": case ".nef": case ".psd":
                    return I(Verdict.Personal, "Image", "Imagine", "A photo or image.", "O fotografie sau imagine.", null, null);
                case ".pak": case ".ucas": case ".utoc": case ".vpk": case ".bundle": case ".assets": case ".forge": case ".rpf": case ".bdt": case ".arc":
                    return I(Verdict.App, "Game data", "Date de joc", "Part of a game's assets (graphics, maps, sounds).", "O parte din resursele unui joc (grafică, hărți, sunete).", "Uninstall the game instead of deleting files.", "Dezinstalează jocul în loc să ștergi fișiere.");
            }
            return null;
        }

        // ------------------------------------------------------------ curatare

        public static long FreeSpace()
        {
            try { return new DriveInfo(SysDrive).AvailableFreeSpace; } catch { return 0; }
        }

        public static int RunHidden(string exe, string args, int timeoutMinutes = 30)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    p.StandardInput.Close();
                    p.OutputDataReceived += (s, e) => { };
                    p.ErrorDataReceived += (s, e) => { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMinutes * 60 * 1000)) { try { p.Kill(); } catch { } return -1; }
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { Log.Write("run " + exe + ": " + ex.Message); return -1; }
        }

        public static void ForceDelete(string dir)
        {
            if (!Directory.Exists(dir)) return;
            var sid = "*S-1-5-32-544"; // grupul Administrators, independent de limba Windows
            RunHidden("takeown.exe", "/F \"" + dir + "\" /R /A");
            RunHidden("icacls.exe", "\"" + dir + "\" /grant " + sid + ":F /T /C /Q");
            RunHidden("cmd.exe", "/c rd /s /q \"" + dir + "\"");
            if (Directory.Exists(dir)) FileOps.DeletePermanent(dir, true, out _);
        }

        /// <summary>Curata un element dupa verdictul lui. Returneaza (bytes eliberati, elemente esuate).</summary>
        public static (long freed, int failed) Clean(string path, bool isDir, Insight ins)
        {
            switch (ins.Special)
            {
                case "dism":
                {
                    long before = FreeSpace();
                    RunHidden("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 60);
                    return (Math.Max(0, FreeSpace() - before), 0);
                }
                case "recycle":
                {
                    long before = FreeSpace();
                    try { Native.SHEmptyRecycleBinW(IntPtr.Zero, null, 0x7); } catch { }
                    return (Math.Max(0, FreeSpace() - before), 0);
                }
                case "hiberfil":
                {
                    long before = FreeSpace();
                    RunHidden("powercfg.exe", "-h off", 2);
                    System.Threading.Thread.Sleep(1000);
                    return (Math.Max(0, FreeSpace() - before), 0);
                }
                case "winold":
                {
                    long before = FreeSpace();
                    ForceDelete(path);
                    return (Math.Max(0, FreeSpace() - before), Directory.Exists(path) ? 1 : 0);
                }
            }
            // plasa de siguranta: nu stergem niciodata ce nu e marcat sigur/optional
            if (ins.V != Verdict.Safe && ins.V != Verdict.Optional) return (0, 0);
            if (!isDir)
            {
                long f = FileOps.DeletePermanent(path, false, out int fl);
                return (f, fl);
            }
            if (ins.KeepFolder)
            {
                long f = FileOps.EmptyDir(path, out int fl);
                return (f, fl);
            }
            long freed = FileOps.DeletePermanent(path, true, out int failed);
            return (freed, failed);
        }
    }
}
