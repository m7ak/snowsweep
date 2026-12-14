using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SnowSweep
{
    class HomePage : PageBase
    {
        readonly Ring diskRing = new Ring { Width = 92, Height = 92 }, ramRing = new Ring { Width = 92, Height = 92 };
        readonly TextBlock diskPct = Th.Txt("", 17, Th.Text, FontWeights.SemiBold, Th.Display), ramPct = Th.Txt("", 17, Th.Text, FontWeights.SemiBold, Th.Display);
        readonly TextBlock diskBig = Th.Txt("", 20, Th.Text, FontWeights.SemiBold, Th.Display), diskSub = Th.Txt("", 12.5, Th.Text2);
        readonly TextBlock ramBig = Th.Txt("", 20, Th.Text, FontWeights.SemiBold, Th.Display), ramSub = Th.Txt("", 12.5, Th.Text2);
        readonly TextBlock junkBig = Th.Txt("…", 20, Th.Text, FontWeights.SemiBold, Th.Display), junkSub = Th.Txt(L.T("Calculating…", "Se calculează…"), 12.5, Th.Text2);
        readonly StackPanel drives = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        Btn ramBtn;
        string sysDrive = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";

        public HomePage()
        {
            var sp = new StackPanel { Margin = PagePad };
            int h = DateTime.Now.Hour;
            string hello = h < 5 ? L.T("Good night", "Noapte liniștită") : h < 12 ? L.T("Good morning", "Bună dimineața") : h < 18 ? L.T("Good afternoon", "Bună ziua") : L.T("Good evening", "Bună seara");
            sp.Children.Add(Header(hello + " ❄", L.T("Here’s how your PC is doing today.", "Iată cum arată calculatorul tău astăzi.")));
            sp.Children.Add(Banner());

            var cards = new Grid { Margin = new Thickness(0, 18, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                cards.ColumnDefinitions.Add(new ColumnDefinition());
                if (i < 2) cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            }
            var b1 = new Btn(L.T("Analyze", "Analizează"), "\uE721", BtnKind.Secondary, 34);
            b1.Click += () => { Ui.Go("disk"); Ui.Win.Disk.StartScan(sysDrive); };
            var c1 = StatCard(L.T("System disk (", "Disk sistem (") + sysDrive.TrimEnd('\\') + ")", diskRing, diskPct, diskBig, diskSub, b1);
            cards.Children.Add(c1);

            ramBtn = new Btn(L.T("Free up", "Eliberează"), "\uE9F5", BtnKind.Secondary, 34);
            ramBtn.Click += FreeRam;
            var c2 = StatCard(L.T("Memory (RAM)", "Memorie RAM"), ramRing, ramPct, ramBig, ramSub, ramBtn);
            Grid.SetColumn(c2, 2);
            cards.Children.Add(c2);

            var b3 = new Btn(L.T("Clean now", "Curăță acum"), "\uEA99", BtnKind.Primary, 34);
            b3.Click += () => Ui.Go("junk");
            var junkIcon = new Grid { Width = 92, Height = 92 };
            junkIcon.Children.Add(new Border { Width = 76, Height = 76, CornerRadius = new CornerRadius(38), Background = Th.RedSoft });
            junkIcon.Children.Add(Th.Icon("\uEA99", 30, Th.Red));
            var c3 = StatCard(L.T("Junk files", "Fișiere inutile"), junkIcon, null, junkBig, junkSub, b3);
            Grid.SetColumn(c3, 4);
            cards.Children.Add(c3);
            sp.Children.Add(cards);

            var dt = Th.Txt(L.T("Drives", "Unități de stocare"), 15, Th.Text, FontWeights.SemiBold);
            dt.Margin = new Thickness(2, 28, 0, 12);
            sp.Children.Add(dt);
            sp.Children.Add(drives);

            Children.Add(Scroll(sp));
            timer.Tick += (s, e) => UpdateRam(false);
            Ui.Win.Junk.Changed += UpdateJunk;
        }

        UIElement Banner()
        {
            var today = DateTime.Today;
            var xmas = new DateTime(today.Year, 12, 25);
            if (today > new DateTime(today.Year, 12, 26)) xmas = xmas.AddYears(1);
            int days = (int)(xmas - today).TotalDays;
            string title = days == 0 ? L.T("Merry Christmas! ★", "Crăciun fericit! ★") : days < 0 ? L.T("Happy holidays!", "Sărbători fericite!") : days == 1 ? L.T("Christmas is tomorrow!", "Mâine e Crăciunul!") :
                L.T(days + " days until Christmas", "Mai sunt " + Fmt.Count(days, "", "", "zi", "zile") + " până la Crăciun");
            if (days < 0) days = 0;

            var g = new Grid { Height = 136, ClipToBounds = true };
            var bg = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Th.Col("#8E2236"), 0), new GradientStop(Th.Col("#4A1832"), 0.45), new GradientStop(Th.Col("#16264A"), 1)
                }, new Point(0, 0), new Point(1, 1)),
                BorderBrush = Th.Br("#3AFFFFFF"), BorderThickness = new Thickness(1)
            };
            g.Children.Add(bg);

            // decorative snowflakes
            var deco = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
            var rnd = new Random(3);
            for (int i = 0; i < 16; i++)
            {
                var f = Art.Flake(8 + rnd.NextDouble() * 18, 0.08 + rnd.NextDouble() * 0.18);
                Canvas.SetLeft(f, 320 + rnd.NextDouble() * 700);
                Canvas.SetTop(f, rnd.NextDouble() * 120 - 10);
                deco.Children.Add(f);
            }
            g.Children.Add(deco);

            var trees = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 36, 10) };
            var t1 = Art.Tree(1.6); t1.Margin = new Thickness(0, 0, 6, 0); t1.VerticalAlignment = VerticalAlignment.Bottom;
            var t2 = Art.Tree(2.6); t2.Margin = new Thickness(0, 0, 4, 0); t2.VerticalAlignment = VerticalAlignment.Bottom;
            var t3 = Art.Tree(1.9); t3.VerticalAlignment = VerticalAlignment.Bottom;
            trees.Children.Add(t1); trees.Children.Add(t2); trees.Children.Add(t3);
            g.Children.Add(trees);

            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30, 0, 260, 0) };
            var tag = Th.Txt(L.T("HOLIDAY SEASON", "SEZONUL SĂRBĂTORILOR"), 11, Th.Gold, FontWeights.SemiBold);
            txt.Children.Add(tag);
            var big = Th.Txt(title, 24, Brushes.White, FontWeights.SemiBold, Th.Display);
            big.Margin = new Thickness(0, 6, 0, 6);
            txt.Children.Add(big);
            txt.Children.Add(Th.Txt(L.T("Give your PC a holiday clean-up — more room for new memories.", "Fă-i PC-ului o curățenie de sărbători — mai mult loc pentru amintiri noi."), 13, Th.Br("#D9E2F2")));
            g.Children.Add(txt);
            return g;
        }

        static Border StatCard(string title, FrameworkElement visual, TextBlock center, TextBlock big, TextBlock sub, Btn action)
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var t = Th.Txt(title, 13, Th.Text2, FontWeights.SemiBold);
            g.Children.Add(t);

            var mid = new Grid { Margin = new Thickness(0, 16, 0, 16) };
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mid.ColumnDefinitions.Add(new ColumnDefinition());
            var vis = new Grid();
            vis.Children.Add(visual);
            if (center != null) { center.HorizontalAlignment = HorizontalAlignment.Center; vis.Children.Add(center); }
            mid.Children.Add(vis);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            info.Children.Add(big);
            sub.Margin = new Thickness(0, 3, 0, 0);
            info.Children.Add(sub);
            Grid.SetColumn(info, 1);
            mid.Children.Add(info);
            Grid.SetRow(mid, 1);
            g.Children.Add(mid);

            action.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetRow(action, 2);
            g.Children.Add(action);
            return Th.Card(g, 20);
        }

        public override void OnShow()
        {
            UpdateDisk();
            UpdateRam(true);
            UpdateJunk();
            BuildDrives();
            timer.Start();
        }

        public override void OnHide() => timer.Stop();

        void UpdateDisk()
        {
            try
            {
                var d = new DriveInfo(sysDrive);
                double used = 1 - (double)d.TotalFreeSpace / d.TotalSize;
                diskRing.Fill = Th.SolidForUsage(used);
                diskRing.AnimateTo(used);
                diskPct.Text = Fmt.Pct(used);
                diskBig.Text = Fmt.Size(d.TotalFreeSpace) + L.T(" free", " liberi");
                diskSub.Text = L.T("of ", "din ") + Fmt.Size(d.TotalSize);
            }
            catch { diskBig.Text = "—"; }
        }

        void UpdateRam(bool anim)
        {
            var (total, avail, load) = Ram.Status();
            if (total == 0) return;
            double used = 1 - (double)avail / total;
            ramRing.Fill = Th.SolidForUsage(used);
            if (anim) ramRing.AnimateTo(used); else { ramRing.BeginAnimation(Ring.ValueProperty, null); ramRing.Value = used; }
            ramPct.Text = Fmt.Pct(used);
            ramBig.Text = Fmt.Size(total - avail) + L.T(" used", " folosiți");
            ramSub.Text = L.T("of ", "din ") + Fmt.Size(total);
        }

        void UpdateJunk()
        {
            var j = Ui.Win.Junk;
            if (j.Scanning && !j.Scanned) { junkBig.Text = "…"; junkSub.Text = L.T("Calculating…", "Se calculează…"); return; }
            junkBig.Text = Fmt.Size(j.SafeTotal);
            junkSub.Text = j.SafeTotal > 0 ? L.T("can be freed safely", "pot fi eliberați în siguranță") : L.T("All clean ✨", "Totul e curat ✨");
        }

        async void FreeRam()
        {
            ramBtn.IsEnabled = false;
            ramBtn.Text = L.T("Freeing…", "Se eliberează…");
            long freed = await Task.Run(() => Ram.Optimize(true));
            ramBtn.IsEnabled = true;
            ramBtn.Text = L.T("Free up", "Eliberează");
            UpdateRam(true);
            Ui.Toast(freed > 0 ? L.T("Freed ", "Am eliberat ") + Fmt.Size(freed) + L.T(" of RAM ✨", " de RAM ✨") : L.T("Memory was already optimized.", "Memoria era deja optimizată."));
        }

        void BuildDrives()
        {
            drives.Children.Clear();
            DriveInfo[] all;
            try { all = DriveInfo.GetDrives(); } catch { return; }
            foreach (var d in all)
            {
                try
                {
                    if (!d.IsReady || (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)) continue;
                    double used = 1 - (double)d.TotalFreeSpace / d.TotalSize;
                    var g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(52) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                    g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    g.Children.Add(Th.IconBubble(d.DriveType == DriveType.Removable ? "\uE88E" : "\uEDA2", Th.Ice, Th.IceSoft, 38, 16));
                    var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    var label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? (d.DriveType == DriveType.Removable ? L.T("USB drive", "Stick USB") : L.T("Local disk", "Disc local")) : d.VolumeLabel;
                    nm.Children.Add(Th.Txt(label + " (" + d.Name.TrimEnd('\\') + ")", 14, Th.Text, FontWeights.SemiBold));
                    nm.Children.Add(Th.Txt(d.DriveFormat + " · " + Fmt.Pct(used) + L.T(" used", " ocupat"), 12, Th.Text3));
                    Grid.SetColumn(nm, 1);
                    g.Children.Add(nm);
                    var bar = new Bar(8, Th.ForUsage(used)) { Value = used, Margin = new Thickness(0, 0, 24, 0) };
                    Grid.SetColumn(bar, 2);
                    g.Children.Add(bar);
                    var free = Th.Txt(Fmt.Size(d.TotalFreeSpace) + L.T(" free of ", " liberi din ") + Fmt.Size(d.TotalSize), 13, Th.Text2);
                    Grid.SetColumn(free, 3);
                    g.Children.Add(free);
                    var root = d.Name;
                    var btn = new Btn(L.T("Scan", "Scanează"), null, BtnKind.Ghost, 32);
                    btn.Click += () => { Ui.Go("disk"); Ui.Win.Disk.StartScan(root); };
                    Grid.SetColumn(btn, 4);
                    g.Children.Add(btn);
                    var card = Th.Card(g, 14);
                    card.Padding = new Thickness(16, 12, 12, 12);
                    card.Margin = new Thickness(0, 0, 0, 10);
                    drives.Children.Add(card);
                }
                catch { }
            }
        }
    }
}
