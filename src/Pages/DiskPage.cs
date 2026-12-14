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
    class DiskPage : PageBase
    {
        const int MaxRows = 400;
        readonly WrapPanel driveChips = new WrapPanel();
        readonly Border body = new Border();
        readonly StackPanel list = new StackPanel();
        readonly ScrollViewer listScroll;
        readonly StackPanel crumbs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock summary = Th.Txt("", 12.5, Th.Text2);
        readonly TextBlock totalInfo = Th.Txt("", 12.5, Th.Text2);
        readonly Segmented tabs = new Segmented("Foldere și fișiere", "Cele mai mari fișiere");
        readonly Grid crumbRow = new Grid { Margin = new Thickness(0, 14, 0, 8) };
        Grid results;
        Btn backBtn;

        // scanare
        DiskScanner scanner;
        CancellationTokenSource cts;
        DirNode root, current;
        string scanPath;
        TimeSpan scanTime;
        int renderVersion;

        // ecran de scanare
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

            var pick = new Btn("Alege un folder", "", BtnKind.Secondary);
            pick.Click += PickFolder;
            Children.Add(Header("Spațiu pe disk", "Vezi exact ce ocupă cel mai mult — de la cel mai mare la cel mai mic — și șterge ce nu-ți trebuie.", pick));

            driveChips.Margin = new Thickness(0, 0, 0, 16);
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
                    var name = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Disc local" : d.VolumeLabel;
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
                    chip.ToolTip = "Scanează " + d.Name;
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
            var t = Th.Txt("Alege o unitate de mai sus", 18, Th.Text, FontWeights.SemiBold, Th.Display);
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.Margin = new Thickness(0, 14, 0, 6);
            sp.Children.Add(t);
            var s = Th.Txt("Îți arăt imediat folderele și fișierele care ocupă cel mai mult spațiu.", 13, Th.Text2);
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
            var sh = new Shimmer(4) { Margin = new Thickness(0, 18, 0, 10) };
            sp.Children.Add(sh);
            scanCurrent.HorizontalAlignment = HorizontalAlignment.Center;
            scanCurrent.MaxWidth = 520;
            sp.Children.Add(scanCurrent);
            var cancel = new Btn("Oprește scanarea", "", BtnKind.Ghost) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            cancel.Click += () => cts?.Cancel();
            sp.Children.Add(cancel);
            return sp;
        }

        Grid BuildResults()
        {
            var g = new Grid();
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
            var rescan = new Btn(null, "", BtnKind.Ghost, 34).Tip("Scanează din nou");
            rescan.Click += () => { if (scanPath != null) StartScan(scanPath); };
            Grid.SetColumn(rescan, 2);
            top.Children.Add(rescan);
            g.Children.Add(top);

            crumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            crumbRow.ColumnDefinitions.Add(new ColumnDefinition());
            crumbRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            backBtn = new Btn(null, "", BtnKind.Secondary, 32).Tip("Înapoi");
            backBtn.Click += () => { if (current?.Parent != null) { current = current.Parent; Render(); } };
            crumbRow.Children.Add(backBtn);
            crumbs.Margin = new Thickness(12, 0, 12, 0);
            Grid.SetColumn(crumbs, 1);
            crumbRow.Children.Add(crumbs);
            Grid.SetColumn(totalInfo, 2);
            crumbRow.Children.Add(totalInfo);
            Grid.SetRow(crumbRow, 1);
            g.Children.Add(crumbRow);

            var listCard = new Border
            {
                Background = Th.CardBg, BorderBrush = Th.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 6, 2, 6), Child = listScroll
            };
            Grid.SetRow(listCard, 2);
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
            scanTitle.Text = "Analizez " + path;
            scanStats.Text = "Pornesc…";
            scanCurrent.Text = "";
            body.Child = scanView;
            sw = Stopwatch.StartNew();
            scanTimer.Start();
            var sc = scanner;
            DirNode r = null;
            try { r = await Task.Run(() => sc.Scan(path, my.Token)); }
            catch (Exception ex) { Log.Write("scan: " + ex); }
            if (my != cts) return; // a pornit alta scanare intre timp
            scanTimer.Stop();
            scanTime = sw.Elapsed;
            if (my.IsCancellationRequested || r == null)
            {
                body.Child = root != null ? (UIElement)results : emptyView;
                if (my.IsCancellationRequested) Ui.Toast("Scanare oprită.", false);
                return;
            }
            root = current = r;
            tabs.Select(0);
            body.Child = results;
            Render();
            Ui.Toast("Gata! " + Fmt.Size(r.Size) + " analizați în " + Fmt.Duration(scanTime));
        }

        void UpdateScanStats()
        {
            if (scanner == null) return;
            scanStats.Text = Fmt.Plural(Interlocked.Read(ref scanner.Files), "fișier", "fișiere") + "  ·  " + Fmt.Size(Interlocked.Read(ref scanner.Bytes)) + "  ·  " + Fmt.Duration(sw.Elapsed);
            scanCurrent.Text = scanner.Current;
        }

        void PickFolder()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Alege folderul pe care vrei să-l analizezi", ShowNewFolderButton = false })
            {
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrEmpty(dlg.SelectedPath))
                    StartScan(dlg.SelectedPath);
            }
        }

        // ------------------------------------------------------------ afisare

        async void Render()
        {
            int ver = ++renderVersion;
            if (root == null) return;
            bool topMode = tabs.Selected == 1;
            crumbRow.Visibility = topMode ? Visibility.Collapsed : Visibility.Visible;
            summary.Text = scanPath + "  ·  " + Fmt.Size(root.Size) + "  ·  " + Fmt.Plural(root.FileCount, "fișier", "fișiere");
            list.Children.Clear();
            listScroll.ScrollToTop();

            if (topMode)
            {
                var files = scanner.TopFiles;
                if (files.Count == 0) { list.Children.Add(EmptyNote("Nu am găsit fișiere mai mari de 1 MB.")); return; }
                long max = files[0].Size;
                int rank = 0;
                foreach (var f in files)
                {
                    rank++;
                    var fe = f;
                    list.Children.Add(Row(fe.Name, Path.GetDirectoryName(fe.Path), fe.Size, max, false, Fmt.Pct((double)fe.Size / Math.Max(1, root.Size)) + " din total", rank,
                        open: () => FileOps.ShowInExplorer(fe.Path, false),
                        del: () => Delete(fe.Path, false, fe.Size, null),
                        click: null));
                }
                return;
            }

            BuildCrumbs();
            backBtn.IsEnabled = current.Parent != null;
            totalInfo.Text = Fmt.Size(current.Size) + "  ·  " + Fmt.Plural(current.FileCount, "fișier", "fișiere");

            var dir = current;
            List<FileEntry> files2 = await Task.Run(() => DiskScanner.ListFiles(dir.Path));
            if (ver != renderVersion) return;

            var items = new List<(string name, string path, long size, bool isDir, DirNode node, long count, bool denied, DateTime mod)>();
            foreach (var c in dir.Children) items.Add((c.Name, c.Path, c.Size, true, c, c.FileCount, c.Denied, DateTime.MinValue));
            foreach (var f in files2) items.Add((f.Name, f.Path, f.Size, false, null, 0, false, f.Modified));
            items.Sort((a, b) => b.size.CompareTo(a.size));

            if (items.Count == 0) { list.Children.Add(EmptyNote(dir.Denied ? "Acces refuzat la acest folder." : "Folderul este gol.")); return; }
            long parent = Math.Max(1, dir.Size);
            int shown = 0;
            foreach (var it in items)
            {
                if (shown++ >= MaxRows) break;
                var x = it;
                string sub = x.isDir
                    ? (x.denied && x.size == 0 ? "Acces refuzat" : Fmt.Plural(x.count, "fișier", "fișiere"))
                    : Fmt.Ext(x.name).TrimStart('.').ToUpperInvariant() + " · " + (x.mod > DateTime.MinValue ? x.mod.ToLocalTime().ToString("dd MMM yyyy", Fmt.Ro) : "");
                list.Children.Add(Row(x.name, sub, x.size, parent, x.isDir, Fmt.Pct((double)x.size / parent), 0,
                    open: () => FileOps.ShowInExplorer(x.path, x.isDir),
                    del: () => Delete(x.path, x.isDir, x.size, x.node),
                    click: x.isDir ? (Action)(() => { current = x.node; Render(); }) : null));
            }
            if (items.Count > MaxRows)
                list.Children.Add(EmptyNote("… și încă " + Fmt.Plural(items.Count - MaxRows, "element mai mic", "elemente mai mici")));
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

        UIElement Row(string name, string sub, long size, long parentSize, bool isDir, string pct, int rank, Action open, Action del, Action click)
        {
            var g = new Grid { Height = 46 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rank > 0 ? 34 : 0) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            g.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 160 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });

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
            nm.Children.Add(Th.Txt(sub ?? "", 11.5, Th.Text3));
            nm.ToolTip = name;
            Grid.SetColumn(nm, 2);
            g.Children.Add(nm);

            double v = (double)size / Math.Max(1, parentSize);
            var bar = new Bar(6, v > 0.4 ? Th.RedGradient : v > 0.15 ? Th.GoldGradient : Th.IceGradient) { Value = v, Margin = new Thickness(0, 0, 18, 0) };
            Grid.SetColumn(bar, 3);
            g.Children.Add(bar);

            var p = Th.Txt(pct, 12, Th.Text3);
            p.HorizontalAlignment = HorizontalAlignment.Right;
            p.Margin = new Thickness(0, 0, 14, 0);
            Grid.SetColumn(p, 4);
            g.Children.Add(p);

            var s = Th.Txt(Fmt.Size(size), 14, Th.Text, FontWeights.SemiBold);
            s.HorizontalAlignment = HorizontalAlignment.Right;
            s.Margin = new Thickness(0, 0, 14, 0);
            Grid.SetColumn(s, 5);
            g.Children.Add(s);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.55 };
            var ob = new Btn(null, "", BtnKind.Ghost, 32).Tip("Arată în Explorer");
            ob.Click += open;
            var db = new Btn(null, "", BtnKind.Danger, 32).Tip("Șterge");
            db.Click += del;
            db.Margin = new Thickness(4, 0, 4, 0);
            actions.Children.Add(ob);
            actions.Children.Add(db);
            Grid.SetColumn(actions, 6);
            g.Children.Add(actions);

            var row = new Border { Child = g, CornerRadius = new CornerRadius(10), Padding = new Thickness(6, 0, 4, 0), Margin = new Thickness(0, 1, 0, 1) };
            if (click != null)
            {
                Interact.Clickable(row, click, Th.Clear, Th.CardHi, Th.CardLo);
                row.ToolTip = "Deschide " + name;
            }
            else
            {
                row.Background = Th.Clear;
                row.MouseEnter += (a, b) => row.Background = Th.CardHi;
                row.MouseLeave += (a, b) => row.Background = Th.Clear;
            }
            row.MouseEnter += (a, b) => actions.Opacity = 1;
            row.MouseLeave += (a, b) => actions.Opacity = 0.55;
            return row;
        }

        // ------------------------------------------------------------ stergere

        async void Delete(string path, bool isDir, long size, DirNode node)
        {
            var name = Path.GetFileName(path.TrimEnd('\\'));
            var safe = FileOps.Check(path, isDir);
            if (safe.Blocked)
            {
                if (safe.OfferHibernateOff)
                {
                    int r = await Ui.Ask("Fișier protejat", safe.Message, "", Th.Gold, ("Închide", BtnKind.Ghost), ("Dezactivează hibernarea", BtnKind.Primary));
                    if (r == 1)
                    {
                        try
                        {
                            var p = Process.Start(new ProcessStartInfo("powercfg.exe", "-h off") { CreateNoWindow = true, UseShellExecute = false });
                            p?.WaitForExit(5000);
                            Ui.Toast("Hibernarea a fost dezactivată. Ai recuperat aproximativ " + Fmt.Size(size) + ".");
                            ApplyDeletion(path, false, size, null);
                        }
                        catch (Exception ex) { Ui.Toast("Nu am putut dezactiva hibernarea: " + ex.Message, false); }
                    }
                }
                else await Ui.Ask("Element protejat", safe.Message, "", Th.Gold, ("Am înțeles", BtnKind.Secondary));
                return;
            }

            string msg = (isDir ? "Folderul" : "Fișierul") + " ocupă " + Fmt.Size(size) + ".\n" + path;
            if (safe.Message != null) msg += "\n\n⚠  " + safe.Message;
            msg += "\n\nCoșul de reciclare îți permite să-l recuperezi. Ștergerea definitivă eliberează spațiul imediat.";
            int choice = await Ui.Ask("Ștergi „" + name + "”?", msg, "", Th.Red,
                ("Anulează", BtnKind.Ghost), ("Mută în Coș", BtnKind.Secondary), ("Șterge definitiv", BtnKind.Primary));
            if (choice <= 0) return;

            long freed;
            int failed = 0;
            using (Ui.Busy("Se șterge „" + name + "”…"))
            {
                if (choice == 1)
                {
                    var err = await FileOps.ToRecycleBin(path, isDir);
                    if (err != null) { Ui.Toast("Nu am putut muta în Coș: " + err, false); return; }
                    freed = size;
                }
                else
                {
                    freed = await Task.Run(() => FileOps.DeletePermanent(path, isDir, out failed));
                }
            }

            bool gone = isDir ? !Directory.Exists(path) : !File.Exists(path);
            ApplyDeletion(path, isDir, gone ? size : freed, gone ? node : null);
            if (failed > 0 && !gone)
                Ui.Toast("Am eliberat " + Fmt.Size(freed) + ". " + Fmt.Plural(failed, "element era", "elemente erau") + " folosite de alte programe.", false);
            else
                Ui.Toast((choice == 1 ? "Mutat în Coș · " : "Șters definitiv · ") + Fmt.Size(gone ? size : freed) + " eliberați");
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
