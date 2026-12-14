using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SnowSweep
{
    class SweepItem
    {
        public string Path;
        public bool IsDir;
        public long Size;
        public Insight Ins;
        public DirNode Node;
        public bool Checked;
    }

    static class VerdictUi
    {
        public static Brush Color(Verdict v)
        {
            switch (v)
            {
                case Verdict.Safe: return Th.Green;
                case Verdict.Optional: return Th.Gold;
                case Verdict.Review: return Th.Br("#F59E42");
                case Verdict.App: return Th.Ice;
                case Verdict.Personal: return Th.Br("#B48CFF");
                case Verdict.System: return Th.Red;
                default: return Th.Text3;
            }
        }

        public static string Glyph(Verdict v)
        {
            switch (v)
            {
                case Verdict.Safe: return "";
                case Verdict.Optional: return "";
                case Verdict.Review: return "";
                case Verdict.App: return "";
                case Verdict.Personal: return "";
                case Verdict.System: return "";
                default: return "";
            }
        }

        public static UIElement Badge(Verdict v)
        {
            var text = Advisor.Badge(v);
            if (text == null) return null;
            var col = ((SolidColorBrush)Color(v)).Color;
            return new Border
            {
                CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(34, col.R, col.G, col.B)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = text, FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Color(v), FontFamily = Th.Font }
            };
        }

        public static string Tip(Insight ins)
        {
            var s = ins.Title + "\n" + ins.What;
            if (!string.IsNullOrEmpty(ins.Advice)) s += "\n\n→ " + ins.Advice;
            return s;
        }
    }

    class DiskPage : PageBase
    {
        const int MaxRows = 400;
        const long MB = 1024 * 1024;
        readonly WrapPanel driveChips = new WrapPanel();
        readonly Border body = new Border();
        readonly StackPanel list = new StackPanel();
        readonly ScrollViewer listScroll;
        readonly StackPanel crumbs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock summary = Th.Txt("", 12.5, Th.Text2);
        readonly TextBlock totalInfo = Th.Txt("", 12.5, Th.Text2);
        readonly Segmented tabs = new Segmented(L.T("Folders & files", "Foldere și fișiere"), L.T("Largest files", "Cele mai mari fișiere"));
        readonly Grid crumbRow = new Grid { Margin = new Thickness(0, 12, 0, 8) };
        readonly Border banner = new Border { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
        Grid results;
        Btn backBtn;

        DiskScanner scanner;
        CancellationTokenSource cts;
        DirNode root, current;
        string scanPath;
        TimeSpan scanTime;
        int renderVersion, analyzeVersion;
        List<SweepItem> finds = new List<SweepItem>();

        readonly TextBlock scanTitle = Th.Txt("", 18, Th.Text, FontWeights.SemiBold, Th.Display);
        readonly TextBlock scanStats = Th.Txt("", 14, Th.Text2);
        readonly TextBlock scanCurrent = Th.Txt("", 12, Th.Text3);
        readonly DispatcherTimer scanTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        UIElement scanView, emptyView;
        Stopwatch sw;

        public DiskPage()
        {
            Margin = PagePad;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());

            var pick = new Btn(L.T("Choose a folder", "Alege un folder"), "", BtnKind.Secondary);
            pick.Click += PickFolder;
            Children.Add(Header(L.T("Disk space", "Spațiu pe disk"),
                L.T("See what takes the most space, what each item is, and what's safe to delete.", "Vezi ce ocupă cel mai mult, ce este fiecare element și ce se poate șterge în siguranță."), pick));

            driveChips.Margin = new Thickness(0, 0, 0, 14);
            Grid.SetRow(driveChips, 1);
            Children.Add(driveChips);

            Grid.SetRow(body, 2);
            Children.Add(body);

            listScroll = Scroll(list);
            emptyView = BuildEmpty();
            scanView = BuildScanView();
            results = BuildResults();
            body.Child = emptyView;
            scanTimer.Tick += (s, e) => UpdateScanStats();
        }

        public override void OnShow() => BuildChips();

        void BuildChips()
        {
            driveChips.Children.Clear();
            DriveInfo[] all;
            try { all = DriveInfo.GetDrives(); } catch { return; }
            foreach (var d in all)
            {
                try
                {
                    if (!d.IsReady || (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)) continue;
                    double used = 1 - (double)d.TotalFreeSpace / d.TotalSize;
                    var g = new Grid { Width = 196 };
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.Children.Add(Th.Icon("", 18, Th.Ice));
                    var sp = new StackPanel();
                    var name = string.IsNullOrWhiteSpace(d.VolumeLabel) ? L.T("Local disk", "Disc local") : d.VolumeLabel;
                    sp.Children.Add(Th.Txt(name + " (" + d.Name.TrimEnd('\\') + ")", 13, Th.Text, FontWeights.SemiBold));
                    sp.Children.Add(Th.Txt(Fmt.Size(d.TotalSize - d.TotalFreeSpace) + " / " + Fmt.Size(d.TotalSize), 11.5, Th.Text3));
                    sp.Children.Add(new Bar(4, Th.ForUsage(used)) { Value = used, Margin = new Thickness(0, 6, 0, 0) });
                    Grid.SetColumn(sp, 1);
                    g.Children.Add(sp);
                    var chip = new Border
                    {
                        Child = g, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 10, 14, 10),
                        Margin = new Thickness(0, 0, 10, 10), BorderBrush = Th.Line, BorderThickness = new Thickness(1)
                    };
                    var rootPath = d.Name;
                    Interact.Clickable(chip, () => StartScan(rootPath), Th.CardBg, Th.CardHi, Th.CardLo);
                    chip.ToolTip = L.T("Scan ", "Scanează ") + d.Name;
                    driveChips.Children.Add(chip);
                }
                catch { }
            }
        }

        UIElement BuildEmpty()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 60) };
            var f = Art.Flake(64, 0.35, Th.Ice);
            f.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(f);
            var t = Th.Txt(L.T("Pick a drive above", "Alege o unitate de mai sus"), 18, Th.Text, FontWeights.SemiBold, Th.Display);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 14, 0, 6);
            sp.Children.Add(t);
            var s = Th.Txt(L.T("I'll show what takes the most space, explain each item and find what's safe to delete.", "Îți arăt ce ocupă cel mai mult, îți explic fiecare element și găsesc ce se poate șterge în siguranță."), 13, Th.Text2);
            s.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(s);
            return sp;
        }

        UIElement BuildScanView()
        {
            var sp = new StackPanel { Width = 520, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 60) };
            var flake = Art.Flake(54, 0.95, Th.Ice);
            flake.HorizontalAlignment = HorizontalAlignment.Center;
            flake.RenderTransformOrigin = new Point(0.5, 0.5);
            var rt = new RotateTransform();
            flake.RenderTransform = rt;
            rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(4)) { RepeatBehavior = RepeatBehavior.Forever });
            sp.Children.Add(flake);
            scanTitle.HorizontalAlignment = HorizontalAlignment.Center;
            scanTitle.Margin = new Thickness(0, 16, 0, 6);
            sp.Children.Add(scanTitle);
            scanStats.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(scanStats);
            sp.Children.Add(new Shimmer(4) { Margin = new Thickness(0, 18, 0, 10) });
            scanCurrent.HorizontalAlignment = HorizontalAlignment.Center;
            scanCurrent.MaxWidth = 520;
            sp.Children.Add(scanCurrent);
            var cancel = new Btn(L.T("Stop scan", "Oprește scanarea"), "", BtnKind.Ghost) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            cancel.Click += () => cts?.Cancel();
            sp.Children.Add(cancel);
            return sp;
        }

        Grid BuildResults()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());

            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(tabs);
            tabs.Changed += i => Render();
            summary.HorizontalAlignment = HorizontalAlignment.Right;
            summary.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(summary, 1);
            top.Children.Add(summary);
            var rescan = new Btn(null, "", BtnKind.Ghost, 34).Tip(L.T("Scan again", "Scanează din nou"));
            rescan.Click += () => { if (scanPath != null) StartScan(scanPath); };
            Grid.SetColumn(rescan, 2);
            top.Children.Add(rescan);
            g.Children.Add(top);

            Grid.SetRow(banner, 1);
            g.Children.Add(banner);

            crumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            crumbRow.ColumnDefinitions.Add(new ColumnDefinition());
            crumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            backBtn = new Btn(null, "", BtnKind.Secondary, 32).Tip(L.T("Back", "Înapoi"));
            backBtn.Click += () => { if (current?.Parent != null) { current = current.Parent; Render(); } };
            crumbRow.Children.Add(backBtn);
            crumbs.Margin = new Thickness(12, 0, 12, 0);
            Grid.SetColumn(crumbs, 1);
            crumbRow.Children.Add(crumbs);
            Grid.SetColumn(totalInfo, 2);
            crumbRow.Children.Add(totalInfo);
            Grid.SetRow(crumbRow, 2);
            g.Children.Add(crumbRow);

            var listCard = new Border
            {
                Background = Th.CardBg, BorderBrush = Th.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 6, 2, 6), Child = listScroll
            };
            Grid.SetRow(listCard, 3);
            g.Children.Add(listCard);
            return g;
        }

        // ------------------------------------------------------------ scanare

        public async void StartScan(string path)
        {
            cts?.Cancel();
            var my = cts = new CancellationTokenSource();
            scanPath = path;
            scanner = new DiskScanner();
            scanTitle.Text = L.T("Analyzing ", "Analizez ") + path;
            scanStats.Text = L.T("Starting…", "Pornesc…");
            scanCurrent.Text = "";
            body.Child = scanView;
            sw = Stopwatch.StartNew();
            scanTimer.Start();
            var sc = scanner;
            DirNode r = null;
            try { r = await Task.Run(() => sc.Scan(path, my.Token)); }
            catch (Exception ex) { Log.Write("scan: " + ex); }
            if (my != cts) return;
            scanTimer.Stop();
            scanTime = sw.Elapsed;
            if (my.IsCancellationRequested || r == null)
            {
                body.Child = root != null ? (UIElement)results : emptyView;
                if (my.IsCancellationRequested) Ui.Toast(L.T("Scan stopped.", "Scanare oprită."), false);
                return;
            }
            root = current = r;
            tabs.Select(0);
            body.Child = results;
            Render();
            Ui.Toast(L.T("Done! ", "Gata! ") + Fmt.Size(r.Size) + L.T(" analyzed in ", " analizați în ") + Fmt.Duration(scanTime));
            Analyze();
        }

        void UpdateScanStats()
        {
            if (scanner == null) return;
            scanStats.Text = Fmt.Files(Interlocked.Read(ref scanner.Files)) + "  ·  " + Fmt.Size(Interlocked.Read(ref scanner.Bytes)) + "  ·  " + Fmt.Duration(sw.Elapsed);
            scanCurrent.Text = scanner.Current;
        }

        void PickFolder()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = L.T("Choose the folder to analyze", "Alege folderul pe care vrei să-l analizezi"), ShowNewFolderButton = false })
            {
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                    StartScan(dlg.SelectedPath);
            }
        }

        // ------------------------------------------------------------ analiza "ce e sigur de sters"

        async void Analyze()
        {
            int ver = ++analyzeVersion;
            ShowBannerBusy();
            await Advisor.Init();
            var r = root;
            var topFiles = scanner.TopFiles.ToList();
            List<SweepItem> f;
            try { f = await Task.Run(() => Collect(r, topFiles)); }
            catch (Exception ex) { Log.Write("analyze: " + ex); f = new List<SweepItem>(); }
            if (ver != analyzeVersion || r != root) return;
            finds = f;
            ShowBanner();
            Render(); // badge-urile pentru folderele din Program Files depind de lista de programe
        }

        static List<SweepItem> Collect(DirNode root, List<FileEntry> top)
        {
            var list = new List<SweepItem>();
            void Consider(DirNode n)
            {
                var ins = Advisor.Explain(n.Path, true);
                if (ins.V == Verdict.Safe)
                {
                    if (n.Size >= MB) list.Add(new SweepItem { Path = n.Path, IsDir = true, Size = n.Size, Ins = ins, Node = n, Checked = true });
                    return;
                }
                if (ins.V == Verdict.Optional && !ins.NoSweep && (ins.Special != null || n.Size >= 100 * MB))
                {
                    list.Add(new SweepItem { Path = n.Path, IsDir = true, Size = n.Size, Ins = ins, Node = n, Checked = false });
                    return;
                }
                foreach (var c in n.Children.ToList())
                    if (c.Size > 0) Consider(c);
            }
            Consider(root);
            foreach (var f in top)
            {
                if (list.Any(x => x.IsDir && f.Path.StartsWith(x.Path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))) continue;
                var ins = Advisor.Explain(f.Path, false);
                if (ins.NoSweep) continue;
                if (ins.V == Verdict.Safe && f.Size >= MB) list.Add(new SweepItem { Path = f.Path, Size = f.Size, Ins = ins, Checked = true });
                else if (ins.V == Verdict.Optional && (f.Size >= 50 * MB || ins.Special != null)) list.Add(new SweepItem { Path = f.Path, Size = f.Size, Ins = ins, Checked = false });
            }
            return list.OrderBy(x => x.Ins.V == Verdict.Safe ? 0 : 1).ThenByDescending(x => x.Size).ToList();
        }

        void ShowBannerBusy()
        {
            var g = new StackPanel { Orientation = Orientation.Horizontal };
            g.Children.Add(Th.IconBubble("", Th.Ice, Th.IceSoft, 34, 14));
            var t = Th.Txt(L.T("Checking what's safe to delete…", "Verific ce se poate șterge în siguranță…"), 13.5, Th.Text2, FontWeights.SemiBold);
            t.Margin = new Thickness(12, 0, 0, 0);
            g.Children.Add(t);
            var sp = new StackPanel();
            sp.Children.Add(g);
            sp.Children.Add(new Shimmer(3) { Margin = new Thickness(0, 10, 0, 0) });
            banner.Child = sp;
            banner.Background = Th.CardBg;
            banner.BorderBrush = Th.Line;
            banner.BorderThickness = new Thickness(1);
            banner.CornerRadius = new CornerRadius(14);
            banner.Padding = new Thickness(16, 12, 16, 12);
            banner.Visibility = Visibility.Visible;
        }

        void ShowBanner()
        {
            long safe = finds.Where(f => f.Ins.V == Verdict.Safe).Sum(f => f.Size);
            long opt = finds.Where(f => f.Ins.V != Verdict.Safe).Sum(f => f.Size);
            if (safe + opt < MB) { banner.Visibility = Visibility.Collapsed; return; }
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(Th.IconBubble("", Th.Green, Th.GreenSoft, 40, 17));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
            t.Children.Add(Th.Txt(Fmt.Size(safe) + L.T(" can be freed safely in this scan", " pot fi eliberați în siguranță în această scanare"), 15, Th.Text, FontWeights.SemiBold));
            t.Children.Add(Th.Txt(opt > 0
                ? L.T("Caches, temp files and leftovers that rebuild automatically  ·  +", "Cache-uri, fișiere temporare și resturi care se refac singure  ·  +") + Fmt.Size(opt) + L.T(" more you can choose to remove", " în plus, la alegerea ta")
                : L.T("Caches, temp files and leftovers that rebuild automatically.", "Cache-uri, fișiere temporare și resturi care se refac singure."), 12, Th.Text2));
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            var b = new Btn(L.T("Review & clean", "Revizuiește și curăță"), "", BtnKind.Success, 40) { Padding = new Thickness(20, 0, 20, 0) };
            b.Click += ShowReview;
            Grid.SetColumn(b, 2);
            g.Children.Add(b);
            banner.Child = g;
            banner.Background = new LinearGradientBrush(Th.Col("#163326"), Th.Col("#111A2E"), 0);
            banner.BorderBrush = Th.Br("#2A5A44");
            banner.Visibility = Visibility.Visible;
        }

        void ShowReview()
        {
            var items = finds;
            var total = Th.Txt("", 15, Th.Text, FontWeights.SemiBold);
            void Update() => total.Text = L.T("Selected: ", "Selectat: ") + Fmt.Size(items.Where(i => i.Checked).Sum(i => i.Size));

            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(Th.IconBubble("", Th.Green, Th.GreenSoft, 42, 18));
            var ht = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            ht.Children.Add(Th.Txt(L.T("Free up space safely", "Eliberează spațiu în siguranță"), 18, Th.Text, FontWeights.SemiBold, Th.Display));
            ht.Children.Add(Th.Txt(L.T("Nothing Windows or your programs need is on this list.", "Pe listă nu e nimic de care Windows sau programele tale au nevoie."), 12.5, Th.Text2));
            head.Children.Add(ht);
            sp.Children.Add(head);

            var rows = new StackPanel();
            bool optHeader = false;
            rows.Children.Add(GroupTitle(L.T("SAFE TO DELETE — rebuilt automatically", "SIGUR DE ȘTERS — se refac automat"), Th.Green));
            foreach (var it in items)
            {
                if (it.Ins.V != Verdict.Safe && !optHeader)
                {
                    optHeader = true;
                    rows.Children.Add(GroupTitle(L.T("YOUR CHOICE — read the note before selecting", "LA ALEGEREA TA — citește nota înainte să bifezi"), Th.Gold));
                }
                rows.Children.Add(ReviewRow(it, Update));
            }
            var sc = new ScrollViewer { Content = rows, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 16, 0, 0) };
            sp.Children.Add(sc);

            var foot = new Grid { Margin = new Thickness(0, 18, 0, 0) };
            foot.ColumnDefinitions.Add(new ColumnDefinition());
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foot.Children.Add(total);
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var cancel = new Btn(L.T("Cancel", "Anulează"), null, BtnKind.Ghost);
            cancel.Click += () => Ui.Win.ClosePanel();
            var go = new Btn(L.T("Clean selected", "Curăță selecția"), "", BtnKind.Primary) { Margin = new Thickness(8, 0, 0, 0) };
            go.Click += () => { Ui.Win.ClosePanel(); CleanSelected(items.Where(i => i.Checked).ToList()); };
            btns.Children.Add(cancel);
            btns.Children.Add(go);
            Grid.SetColumn(btns, 1);
            foot.Children.Add(btns);
            sp.Children.Add(foot);
            Update();
            Ui.Win.ShowPanel(sp, 780);
        }

        static UIElement GroupTitle(string text, Brush color)
        {
            var t = Th.Txt(text, 11, color, FontWeights.Bold);
            t.Margin = new Thickness(4, 10, 0, 6);
            return t;
        }

        UIElement ReviewRow(SweepItem it, Action changed)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            var chk = new Check(it.Checked) { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0), IsHitTestVisible = false };
            g.Children.Add(chk);
            var info = new StackPanel();
            var l1 = new StackPanel { Orientation = Orientation.Horizontal };
            var badge = VerdictUi.Badge(it.Ins.V);
            if (badge != null) l1.Children.Add(badge);
            l1.Children.Add(Th.Txt(it.Ins.Title, 13.5, Th.Text, FontWeights.SemiBold));
            info.Children.Add(l1);
            var path = Th.Txt(it.Path, 11.5, Th.Text3);
            path.Margin = new Thickness(0, 3, 12, 0);
            info.Children.Add(path);
            if (it.Ins.V != Verdict.Safe && !string.IsNullOrEmpty(it.Ins.Advice))
            {
                var adv = Th.Para("→ " + it.Ins.Advice, 12);
                adv.Margin = new Thickness(0, 3, 12, 0);
                info.Children.Add(adv);
            }
            Grid.SetColumn(info, 1);
            g.Children.Add(info);
            var sz = Th.Txt(Fmt.Size(it.Size), 13.5, Th.Text, FontWeights.SemiBold);
            sz.HorizontalAlignment = HorizontalAlignment.Right;
            sz.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(sz, 2);
            g.Children.Add(sz);
            var row = new Border { Child = g, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 12, 8), Margin = new Thickness(0, 1, 0, 1), ToolTip = VerdictUi.Tip(it.Ins) };
            Interact.Clickable(row, () => { it.Checked = !it.Checked; chk.IsChecked = it.Checked; changed(); }, Th.Clear, Th.CardHi, Th.CardLo);
            return row;
        }

        async void CleanSelected(List<SweepItem> sel)
        {
            if (sel.Count == 0) return;
            long freed = 0; int failed = 0;
            using (Ui.Busy(L.T("Cleaning ", "Curăț ") + Fmt.Count(sel.Count, "item", "items", "element", "elemente") + "…"))
            {
                foreach (var it in sel)
                {
                    var x = it;
                    var (f, fl) = await Task.Run(() => Advisor.Clean(x.Path, x.IsDir, x.Ins));
                    freed += f; failed += fl;
                    UpdateTreeAfterClean(x, f);
                }
            }
            Ui.Toast(L.T("Freed ", "Am eliberat ") + Fmt.Size(freed) + " ✨" + (failed > 0 ? L.T("  ·  " + failed + " in use, skipped", "  ·  " + failed + " folosite, sărite") : ""));
            Render();
            Analyze();
        }

        void UpdateTreeAfterClean(SweepItem it, long freed)
        {
            if (root == null) return;
            if (it.IsDir && it.Node != null)
            {
                bool gone = !Directory.Exists(it.Path);
                if (gone && it.Node.Parent != null)
                {
                    it.Node.Parent.Children.Remove(it.Node);
                    DiskScanner.Subtract(it.Node.Parent, it.Node.Size, it.Node.FileCount);
                    if (IsUnder(current, it.Node)) current = it.Node.Parent;
                }
                else
                {
                    DiskScanner.Subtract(it.Node, Math.Min(freed, it.Node.Size), 0);
                    if (it.Node.Size < MB) it.Node.Children.Clear();
                }
            }
            else if (!it.IsDir && !File.Exists(it.Path))
            {
                var dn = DiskScanner.Find(root, Path.GetDirectoryName(it.Path) ?? "");
                if (dn != null) DiskScanner.Subtract(dn, it.Size, 1);
                scanner.TopFiles.RemoveAll(f => string.Equals(f.Path, it.Path, StringComparison.OrdinalIgnoreCase));
            }
            else if (it.Ins.Special == "hiberfil")
            {
                var dn = DiskScanner.Find(root, Path.GetDirectoryName(it.Path) ?? "");
                if (dn != null) DiskScanner.Subtract(dn, it.Size, 1);
                scanner.TopFiles.RemoveAll(f => string.Equals(f.Path, it.Path, StringComparison.OrdinalIgnoreCase));
            }
        }

        // ------------------------------------------------------------ afisare

        async void Render()
        {
            int ver = ++renderVersion;
            if (root == null) return;
            bool topMode = tabs.Selected == 1;
            crumbRow.Visibility = topMode ? Visibility.Collapsed : Visibility.Visible;
            summary.Text = scanPath + "  ·  " + Fmt.Size(root.Size) + "  ·  " + Fmt.Files(root.FileCount);
            list.Children.Clear();
            listScroll.ScrollToTop();

            if (topMode)
            {
                var files = scanner.TopFiles;
                if (files.Count == 0) { list.Children.Add(EmptyNote(L.T("No files larger than 1 MB found.", "Nu am găsit fișiere mai mari de 1 MB."))); return; }
                long max = files[0].Size;
                int rank = 0;
                foreach (var f in files.ToList())
                {
                    rank++;
                    var fe = f;
                    list.Children.Add(Row(fe.Name, fe.Path, Path.GetDirectoryName(fe.Path), fe.Size, max, false, null,
                        Fmt.Pct((double)fe.Size / Math.Max(1, root.Size)), rank, null));
                }
                return;
            }

            BuildCrumbs();
            backBtn.IsEnabled = current.Parent != null;
            totalInfo.Text = Fmt.Size(current.Size) + "  ·  " + Fmt.Files(current.FileCount);

            var dir = current;
            List<FileEntry> files2 = await Task.Run(() => DiskScanner.ListFiles(dir.Path));
            if (ver != renderVersion) return;

            var items = new List<(string name, string path, long size, bool isDir, DirNode node, long count, bool denied, DateTime mod)>();
            foreach (var c in dir.Children.ToList()) items.Add((c.Name, c.Path, c.Size, true, c, c.FileCount, c.Denied, DateTime.MinValue));
            foreach (var f in files2) items.Add((f.Name, f.Path, f.Size, false, null, 0, false, f.Modified));
            items.Sort((a, b) => b.size.CompareTo(a.size));

            if (items.Count == 0) { list.Children.Add(EmptyNote(dir.Denied ? L.T("Access denied to this folder.", "Acces refuzat la acest folder.") : L.T("This folder is empty.", "Folderul este gol."))); return; }
            long parent = Math.Max(1, dir.Size);
            int shown = 0;
            foreach (var it in items)
            {
                if (shown++ >= MaxRows) break;
                var x = it;
                string meta = x.isDir
                    ? (x.denied && x.size == 0 ? L.T("Access denied", "Acces refuzat") : Fmt.Files(x.count))
                    : Fmt.Ext(x.name).TrimStart('.').ToUpperInvariant() + (x.mod > DateTime.MinValue ? " · " + Fmt.Date(x.mod.ToLocalTime()) : "");
                list.Children.Add(Row(x.name, x.path, meta, x.size, parent, x.isDir, x.node, Fmt.Pct((double)x.size / parent), 0,
                    x.isDir ? (Action)(() => { current = x.node; Render(); }) : null));
            }
            if (items.Count > MaxRows)
                list.Children.Add(EmptyNote(L.T("… and ", "… și încă ") + Fmt.Count(items.Count - MaxRows, "smaller item", "smaller items", "element mai mic", "elemente mai mici")));
        }

        void BuildCrumbs()
        {
            crumbs.Children.Clear();
            var chain = new List<DirNode>();
            for (var n = current; n != null; n = n.Parent) chain.Insert(0, n);
            int start = Math.Max(0, chain.Count - 5);
            if (start > 0)
            {
                crumbs.Children.Add(Th.Txt("…", 13, Th.Text3));
                crumbs.Children.Add(Chevron());
            }
            for (int i = start; i < chain.Count; i++)
            {
                var n = chain[i];
                bool last = i == chain.Count - 1;
                var t = Th.Txt(n.Name.TrimEnd('\\'), 13, last ? Th.Text : Th.Text2, last ? FontWeights.SemiBold : FontWeights.Normal);
                t.MaxWidth = 220;
                var b = new Border { Child = t, Padding = new Thickness(6, 3, 6, 3), CornerRadius = new CornerRadius(6) };
                if (!last) Interact.Clickable(b, () => { current = n; Render(); });
                crumbs.Children.Add(b);
                if (!last) crumbs.Children.Add(Chevron());
            }
        }

        static UIElement Chevron() => new TextBlock { Text = "", FontFamily = Th.Icons, FontSize = 9, Foreground = Th.Text3, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };

        static UIElement EmptyNote(string text)
        {
            var t = Th.Txt(text, 13, Th.Text3);
            t.Margin = new Thickness(16, 14, 16, 14);
            return t;
        }

        static (string glyph, Brush color) FileIcon(string name, bool isDir)
        {
            if (isDir) return ("", Th.Gold);
            switch (Fmt.Ext(name))
            {
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv": case ".webm": return ("", Th.Br("#B48CFF"));
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp": case ".webp": case ".heic": case ".raw": case ".psd": return ("", Th.Green);
                case ".mp3": case ".wav": case ".flac": case ".m4a": case ".ogg": return ("", Th.Br("#FF8BD1"));
                case ".zip": case ".rar": case ".7z": case ".iso": case ".gz": case ".tar": case ".cab": return ("", Th.Br("#F59E42"));
                case ".exe": case ".msi": case ".dll": case ".sys": return ("", Th.Ice);
                case ".vhd": case ".vhdx": case ".vmdk": case ".pak": case ".bin": case ".dat": return ("", Th.Br("#7FA2D6"));
                default: return ("", Th.Text2);
            }
        }

        UIElement Row(string name, string fullPath, string meta, long size, long parentSize, bool isDir, DirNode node, string pct, int rank, Action click)
        {
            var ins = Advisor.Explain(fullPath, isDir);
            var g = new Grid { Height = 52 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rank > 0 ? 34 : 0) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            g.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 200 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });

            if (rank > 0)
            {
                var r = Th.Txt(rank.ToString(), 12, rank <= 3 ? Th.Gold : Th.Text3, FontWeights.SemiBold);
                r.HorizontalAlignment = HorizontalAlignment.Center;
                g.Children.Add(r);
            }
            var (glyph, color) = FileIcon(name, isDir);
            var ic = new Border
            {
                Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(((SolidColorBrush)color).Color) { Opacity = 0.13 },
                Child = Th.Icon(glyph, 15, color)
            };
            Grid.SetColumn(ic, 1);
            g.Children.Add(ic);

            var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 16, 0) };
            nm.Children.Add(Th.Txt(name, 13.5, Th.Text, FontWeights.SemiBold));
            var l2 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 0) };
            var badge = VerdictUi.Badge(ins.V);
            if (badge != null) l2.Children.Add(badge);
            string desc = ins.V != Verdict.Unknown && !string.Equals(ins.Title, name, StringComparison.OrdinalIgnoreCase) ? ins.Title + "  ·  " + meta : meta;
            l2.Children.Add(Th.Txt(desc ?? "", 11.5, Th.Text3));
            nm.Children.Add(l2);
            nm.ToolTip = VerdictUi.Tip(ins);
            Grid.SetColumn(nm, 2);
            g.Children.Add(nm);

            double v = (double)size / Math.Max(1, parentSize);
            var bar = new Bar(6, v > 0.4 ? Th.RedGradient : v > 0.15 ? Th.GoldGradient : Th.IceGradient) { Value = v, Margin = new Thickness(0, 0, 14, 0) };
            Grid.SetColumn(bar, 3);
            g.Children.Add(bar);

            var p = Th.Txt(pct, 12, Th.Text3);
            p.HorizontalAlignment = HorizontalAlignment.Right;
            p.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(p, 4);
            g.Children.Add(p);

            var s = Th.Txt(Fmt.Size(size), 14, Th.Text, FontWeights.SemiBold);
            s.HorizontalAlignment = HorizontalAlignment.Right;
            s.Margin = new Thickness(0, 0, 12, 0);
            Grid.SetColumn(s, 5);
            g.Children.Add(s);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.6 };
            var infoB = new Btn(null, "", BtnKind.Ghost, 32).Tip(L.T("What is this?", "Ce este asta?"));
            infoB.Click += () => ShowInfo(name, fullPath, isDir, size, node, ins);
            actions.Children.Add(infoB);
            var ob = new Btn(null, "", BtnKind.Ghost, 32).Tip(L.T("Show in Explorer", "Arată în Explorer"));
            ob.Click += () => FileOps.ShowInExplorer(fullPath, isDir);
            actions.Children.Add(ob);
            if (ins.V == Verdict.App && ins.App != null)
            {
                var ub = new Btn(null, "", BtnKind.Danger, 32).Tip(L.T("Uninstall ", "Dezinstalează ") + ins.App.Name);
                ub.Click += () => Uninstall(ins.App);
                ub.Margin = new Thickness(0, 0, 4, 0);
                actions.Children.Add(ub);
            }
            else if (ins.V != Verdict.System)
            {
                var db = new Btn(null, "", BtnKind.Danger, 32).Tip(L.T("Delete", "Șterge"));
                db.Click += () => Delete(fullPath, isDir, size, node);
                db.Margin = new Thickness(0, 0, 4, 0);
                actions.Children.Add(db);
            }
            else actions.Children.Add(new Border { Width = 36 });
            Grid.SetColumn(actions, 6);
            g.Children.Add(actions);

            var row = new Border { Child = g, CornerRadius = new CornerRadius(10), Padding = new Thickness(6, 0, 4, 0), Margin = new Thickness(0, 1, 0, 1) };
            if (click != null) Interact.Clickable(row, click, Th.Clear, Th.CardHi, Th.CardLo);
            else
            {
                row.Background = Th.Clear;
                row.MouseEnter += (a, b) => row.Background = Th.CardHi;
                row.MouseLeave += (a, b) => row.Background = Th.Clear;
            }
            row.MouseEnter += (a, b) => actions.Opacity = 1;
            row.MouseLeave += (a, b) => actions.Opacity = 0.6;
            return row;
        }

        // ------------------------------------------------------------ informatii + actiuni

        async void ShowInfo(string name, string path, bool isDir, long size, DirNode node, Insight ins)
        {
            var title = ins.V == Verdict.Unknown ? name : ins.Title;
            var msg = path + "  ·  " + Fmt.Size(size) + "\n\n" + ins.What;
            if (!string.IsNullOrEmpty(ins.Advice)) msg += "\n\n" + L.T("What to do: ", "Ce să faci: ") + ins.Advice;
            var accent = VerdictUi.Color(ins.V);
            var glyph = VerdictUi.Glyph(ins.V);
            var close = (L.T("Close", "Închide"), BtnKind.Ghost);

            if (ins.V == Verdict.Safe)
            {
                int r = await Ui.Ask(title, msg, glyph, accent, close, (L.T("Clean it", "Curăță"), BtnKind.Success));
                if (r == 1) await CleanOne(new SweepItem { Path = path, IsDir = isDir, Size = size, Ins = ins, Node = node });
            }
            else if (ins.V == Verdict.App && ins.App != null)
            {
                int r = await Ui.Ask(title, msg, glyph, accent, close, (L.T("Uninstall", "Dezinstalează"), BtnKind.Primary));
                if (r == 1) Uninstall(ins.App);
            }
            else if (ins.V == Verdict.Optional && ins.Special != null)
            {
                string act = ins.Special == "hiberfil" ? L.T("Turn off hibernation", "Dezactivează hibernarea") : L.T("Delete it", "Șterge");
                int r = await Ui.Ask(title, msg, glyph, accent, close, (act, BtnKind.Primary));
                if (r == 1) await CleanOne(new SweepItem { Path = path, IsDir = isDir, Size = size, Ins = ins, Node = node });
            }
            else
            {
                int r = await Ui.Ask(title, msg, glyph, accent, close, (L.T("Show in Explorer", "Arată în Explorer"), BtnKind.Secondary));
                if (r == 1) FileOps.ShowInExplorer(path, isDir);
            }
        }

        async Task CleanOne(SweepItem it)
        {
            long freed; int failed;
            using (Ui.Busy(L.T("Cleaning…", "Se curăță…")))
                (freed, failed) = await Task.Run(() => Advisor.Clean(it.Path, it.IsDir, it.Ins));
            UpdateTreeAfterClean(it, freed);
            Ui.Toast(L.T("Freed ", "Am eliberat ") + Fmt.Size(freed) + " ✨" + (failed > 0 ? L.T("  ·  " + failed + " in use, skipped", "  ·  " + failed + " folosite, sărite") : ""));
            Render();
            Analyze();
        }

        async void Uninstall(InstalledApp app)
        {
            int r = await Ui.Ask(L.T("Uninstall ", "Dezinstalezi ") + app.Name + "?",
                L.T("The program's own uninstaller will open", "Se va deschide dezinstalatorul programului") + (app.Size > 0 ? " (" + Fmt.Size(app.Size) + ")" : "") + ".\n" +
                L.T("Follow its steps, then scan again to see the space you got back.", "Urmează pașii lui, apoi scanează din nou ca să vezi spațiul recuperat."),
                "", Th.Red, (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Uninstall", "Dezinstalează"), BtnKind.Primary));
            if (r != 1) return;
            var err = Apps.RunUninstall(app);
            Ui.Toast(err == null ? L.T("Uninstaller for ", "Dezinstalatorul pentru ") + app.Name + L.T(" started.", " a pornit.") : L.T("Couldn't start the uninstaller: ", "Nu am putut porni dezinstalarea: ") + err, err == null);
        }

        async void Delete(string path, bool isDir, long size, DirNode node)
        {
            var name = Path.GetFileName(path.TrimEnd('\\'));
            var safe = FileOps.Check(path, isDir);
            if (safe.Blocked)
            {
                if (safe.OfferHibernateOff)
                {
                    int r = await Ui.Ask(L.T("Protected file", "Fișier protejat"), safe.Message, "", Th.Gold,
                        (L.T("Close", "Închide"), BtnKind.Ghost), (L.T("Turn off hibernation", "Dezactivează hibernarea"), BtnKind.Primary));
                    if (r == 1) await CleanOne(new SweepItem { Path = path, IsDir = false, Size = size, Ins = Advisor.Explain(path, false) });
                }
                else await Ui.Ask(L.T("Windows needs this", "Windows are nevoie de asta"), safe.Message, "", Th.Gold, (L.T("Got it", "Am înțeles"), BtnKind.Secondary));
                return;
            }

            string msg = (isDir ? L.T("This folder takes ", "Folderul ocupă ") : L.T("This file takes ", "Fișierul ocupă ")) + Fmt.Size(size) + ".\n" + path;
            if (safe.Message != null) msg += "\n\n⚠  " + safe.Message;
            msg += "\n\n" + L.T("The Recycle Bin lets you restore it later. Deleting permanently frees the space right away.", "Coșul de reciclare îți permite să-l recuperezi. Ștergerea definitivă eliberează spațiul imediat.");
            int choice = await Ui.Ask(L.T("Delete “", "Ștergi „") + name + L.T("”?", "”?"), msg, "", Th.Red,
                (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Move to Recycle Bin", "Mută în Coș"), BtnKind.Secondary), (L.T("Delete permanently", "Șterge definitiv"), BtnKind.Primary));
            if (choice <= 0) return;

            long freed;
            int failed = 0;
            using (Ui.Busy(L.T("Deleting “", "Se șterge „") + name + "”…"))
            {
                if (choice == 1)
                {
                    var err = await FileOps.ToRecycleBin(path, isDir);
                    if (err != null) { Ui.Toast(L.T("Couldn't move to Recycle Bin: ", "Nu am putut muta în Coș: ") + err, false); return; }
                    freed = size;
                }
                else freed = await Task.Run(() => FileOps.DeletePermanent(path, isDir, out failed));
            }

            bool gone = isDir ? !Directory.Exists(path) : !File.Exists(path);
            ApplyDeletion(path, isDir, gone ? size : freed, gone ? node : null);
            if (failed > 0 && !gone)
                Ui.Toast(L.T("Freed ", "Am eliberat ") + Fmt.Size(freed) + ". " + L.T(failed + " items were in use by other programs.", failed + " elemente erau folosite de alte programe."), false);
            else
                Ui.Toast((choice == 1 ? L.T("Moved to Recycle Bin · ", "Mutat în Coș · ") : L.T("Deleted · ", "Șters definitiv · ")) + Fmt.Size(gone ? size : freed) + L.T(" freed", " eliberați"));
            Analyze();
        }

        void ApplyDeletion(string path, bool isDir, long bytes, DirNode node)
        {
            if (root == null) return;
            if (node != null && node.Parent != null)
            {
                node.Parent.Children.Remove(node);
                DiskScanner.Subtract(node.Parent, node.Size, node.FileCount);
                if (IsUnder(current, node)) current = node.Parent;
            }
            else
            {
                var dirNode = DiskScanner.Find(root, Path.GetDirectoryName(path) ?? "");
                if (dirNode != null) DiskScanner.Subtract(dirNode, bytes, isDir ? 0 : 1);
            }
            scanner.TopFiles.RemoveAll(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)
                || f.Path.StartsWith(path.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));
            Render();
        }

        static bool IsUnder(DirNode n, DirNode ancestor)
        {
            for (var x = n; x != null; x = x.Parent) if (x == ancestor) return true;
            return false;
        }
    }
}
