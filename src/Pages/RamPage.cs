using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace SnowSweep
{
    class RamPage : PageBase
    {
        readonly Ring ring = new Ring { Width = 168, Height = 168, Thickness = 13 };
        readonly TextBlock pct = Th.Txt("", 32, Th.Text, FontWeights.SemiBold, Th.Display);
        readonly TextBlock usedTxt = Th.Txt("", 13, Th.Text2);
        readonly TextBlock sTotal = Th.Txt("", 14, Th.Text, FontWeights.SemiBold), sAvail = Th.Txt("", 14, Th.Text, FontWeights.SemiBold),
            sCache = Th.Txt("", 14, Th.Text, FontWeights.SemiBold), sProc = Th.Txt("", 14, Th.Text, FontWeights.SemiBold);
        readonly TextBlock resultTxt = Th.Txt("", 14, Th.Green, FontWeights.SemiBold);
        readonly StackPanel procList = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
        readonly Check standby = new Check(true);
        readonly Btn freeBtn;
        int tick;
        bool loadingProcs;

        public RamPage()
        {
            var sp = new StackPanel { Margin = PagePad };
            sp.Children.Add(Header(L.T("Memory (RAM)", "Memorie RAM"), L.T("See what's using your memory and free up RAM in one click — handy before games or heavy apps.", "Vezi cine folosește memoria și eliberează RAM-ul cu un click — util înainte de jocuri sau programe grele.")));

            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            top.ColumnDefinitions.Add(new ColumnDefinition());

            // stanga: inel + statistici
            var left = new Grid();
            left.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            left.ColumnDefinitions.Add(new ColumnDefinition());
            var rg = new Grid();
            rg.Children.Add(ring);
            var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            pct.HorizontalAlignment = HorizontalAlignment.Center;
            center.Children.Add(pct);
            var fol = Th.Txt(L.T("used", "folosită"), 12, Th.Text3);
            fol.HorizontalAlignment = HorizontalAlignment.Center;
            center.Children.Add(fol);
            rg.Children.Add(center);
            left.Children.Add(rg);
            var stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30, 0, 0, 0) };
            stats.Children.Add(usedTxt);
            stats.Children.Add(Stat(L.T("Total memory", "Memorie totală"), sTotal, Th.Text2));
            stats.Children.Add(Stat(L.T("Available", "Disponibilă"), sAvail, Th.Green));
            stats.Children.Add(Stat(L.T("System cache", "Cache sistem"), sCache, Th.Ice));
            stats.Children.Add(Stat(L.T("Running processes", "Procese active"), sProc, Th.Gold));
            Grid.SetColumn(stats, 1);
            left.Children.Add(stats);
            top.Children.Add(Th.Card(left, 24));

            // dreapta: optimizare
            var right = new StackPanel();
            right.Children.Add(Th.IconBubble("", Th.Gold, Th.GoldSoft, 44, 18));
            var rt = Th.Txt(L.T("Free up memory", "Eliberează memoria"), 17, Th.Text, FontWeights.SemiBold, Th.Display);
            rt.Margin = new Thickness(0, 14, 0, 6);
            right.Children.Add(rt);
            right.Children.Add(Th.Para(L.T("Trims memory that programs aren't actively using. Windows gives it back instantly when needed, so it's safe.", "Golește memoria nefolosită activ a programelor. Windows le-o redă instant când au nevoie, deci e sigur."), 12.5));
            var chkRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            chkRow.Children.Add(standby);
            var cl = Th.Txt(L.T("Also clear standby memory (cache)", "Golește și memoria standby (cache)"), 13, Th.Text);
            cl.Margin = new Thickness(10, 0, 0, 0);
            cl.MouseLeftButtonUp += (s, e) => standby.Toggle();
            chkRow.Children.Add(cl);
            right.Children.Add(chkRow);
            freeBtn = new Btn(L.T("Free RAM", "Eliberează RAM"), "", BtnKind.Primary, 44) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 18, 0, 0), Padding = new Thickness(24, 0, 24, 0) };
            freeBtn.Click += Free;
            right.Children.Add(freeBtn);
            resultTxt.Margin = new Thickness(0, 12, 0, 0);
            right.Children.Add(resultTxt);
            var rc = Th.Card(right, 24);
            Grid.SetColumn(rc, 2);
            top.Children.Add(rc);
            sp.Children.Add(top);

            var pt = new Grid { Margin = new Thickness(2, 28, 0, 12) };
            pt.Children.Add(Th.Txt(L.T("Programs using the most memory", "Programe care folosesc cea mai multă memorie"), 15, Th.Text, FontWeights.SemiBold));
            var hint = Th.Txt(L.T("updates automatically", "se actualizează automat"), 12, Th.Text3);
            hint.HorizontalAlignment = HorizontalAlignment.Right;
            pt.Children.Add(hint);
            sp.Children.Add(pt);
            var pc = new Border { Background = Th.CardBg, BorderBrush = Th.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(6), Child = procList };
            sp.Children.Add(pc);

            Children.Add(Scroll(sp));
            timer.Tick += (s, e) => { Update(false); if (++tick % 3 == 0) LoadProcs(); };
        }

        static UIElement Stat(string label, TextBlock value, Brush dot)
        {
            var g = new Grid { Margin = new Thickness(0, 10, 0, 0), MinWidth = 220 };
            var l = new StackPanel { Orientation = Orientation.Horizontal };
            l.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = dot, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
            l.Children.Add(Th.Txt(label, 13, Th.Text2));
            g.Children.Add(l);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(value);
            return g;
        }

        public override void OnShow()
        {
            Update(true);
            LoadProcs();
            timer.Start();
        }

        public override void OnHide() => timer.Stop();

        void Update(bool anim)
        {
            var (total, avail, load) = Ram.Status();
            if (total == 0) return;
            var (cache, procs) = Ram.Perf();
            double used = 1 - (double)avail / total;
            ring.Fill = Th.SolidForUsage(used);
            if (anim) ring.AnimateTo(used); else { ring.BeginAnimation(Ring.ValueProperty, null); ring.Value = used; }
            pct.Text = Fmt.Pct(used);
            usedTxt.Text = Fmt.Size(total - avail) + L.T(" used of ", " folosiți din ") + Fmt.Size(total);
            sTotal.Text = Fmt.Size(total);
            sAvail.Text = Fmt.Size(avail);
            sCache.Text = cache > 0 ? Fmt.Size(cache) : "—";
            sProc.Text = procs > 0 ? procs.ToString() : "—";
        }

        async void LoadProcs()
        {
            if (loadingProcs) return;
            loadingProcs = true;
            List<ProcGroup> groups;
            try { groups = await Task.Run(() => Ram.TopProcesses(14)); }
            finally { loadingProcs = false; }
            procList.Children.Clear();
            if (groups.Count == 0) return;
            long max = Math.Max(1, groups[0].Bytes);
            foreach (var g in groups)
            {
                var pg = g;
                var row = new Grid { Height = 44, Margin = new Thickness(10, 0, 6, 0) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
                row.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 160 });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                var letter = string.IsNullOrEmpty(pg.Name) ? "?" : pg.Name.Substring(0, 1).ToUpperInvariant();
                var av = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(8), Background = Th.Br("#1C2846"), Child = Th.Txt(letter, 13, Th.Ice, FontWeights.SemiBold) };
                ((TextBlock)av.Child).HorizontalAlignment = HorizontalAlignment.Center;
                row.Children.Add(av);
                var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
                nm.Children.Add(Th.Txt(pg.Name, 13.5, Th.Text, FontWeights.SemiBold));
                nm.Children.Add(Th.Txt(pg.Count > 1 ? Fmt.Count(pg.Count, "process", "processes", "proces", "procese") : (pg.Critical ? L.T("system process", "proces de sistem") : L.T("1 process", "1 proces")), 11.5, Th.Text3));
                Grid.SetColumn(nm, 1);
                row.Children.Add(nm);
                double v = (double)pg.Bytes / max;
                var bar = new Bar(6, v > 0.6 ? Th.RedGradient : v > 0.3 ? Th.GoldGradient : Th.IceGradient) { Value = v, Margin = new Thickness(0, 0, 18, 0) };
                Grid.SetColumn(bar, 2);
                row.Children.Add(bar);
                var sz = Th.Txt(Fmt.Size(pg.Bytes), 13.5, Th.Text, FontWeights.SemiBold);
                sz.HorizontalAlignment = HorizontalAlignment.Right;
                sz.Margin = new Thickness(0, 0, 14, 0);
                Grid.SetColumn(sz, 3);
                row.Children.Add(sz);
                if (!pg.Critical)
                {
                    var kill = new Btn(L.T("Close", "Închide"), null, BtnKind.Danger, 30);
                    kill.HorizontalAlignment = HorizontalAlignment.Right;
                    kill.Click += () => Kill(pg);
                    Grid.SetColumn(kill, 4);
                    row.Children.Add(kill);
                }
                var b = new Border { Child = row, CornerRadius = new CornerRadius(10) };
                b.MouseEnter += (s, e) => b.Background = Th.CardHi;
                b.MouseLeave += (s, e) => b.Background = Th.Clear;
                procList.Children.Add(b);
            }
        }

        async void Kill(ProcGroup g)
        {
            int r = await Ui.Ask(L.T("Close ", "Închizi ") + g.Name + "?",
                L.T("This closes ", "Se vor închide ") + Fmt.Count(g.Count, "process", "processes", "proces", "procese") + L.T(" and frees about ", " și se eliberează aproximativ ") + Fmt.Size(g.Bytes) + L.T(".\n\nUnsaved changes in this program will be lost.", ".\n\nModificările nesalvate din acest program se vor pierde."),
                "", Th.Red, (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Close program", "Închide programul"), BtnKind.Primary));
            if (r != 1) return;
            int n = await Task.Run(() => Ram.Kill(g));
            Ui.Toast(n > 0 ? g.Name + L.T(" was closed.", " a fost închis.") : L.T("Couldn't close ", "Nu am putut închide ") + g.Name + ".", n > 0);
            await Task.Delay(600);
            Update(true);
            LoadProcs();
        }

        async void Free()
        {
            freeBtn.IsEnabled = false;
            freeBtn.Text = L.T("Freeing…", "Se eliberează…");
            resultTxt.Text = "";
            bool sb = standby.IsChecked;
            long freed = await Task.Run(() => Ram.Optimize(sb));
            freeBtn.IsEnabled = true;
            freeBtn.Text = L.T("Free RAM", "Eliberează RAM");
            resultTxt.Text = freed > 0 ? L.T("✓  You freed ", "✓  Ai eliberat ") + Fmt.Size(freed) : L.T("✓  Memory was already optimized", "✓  Memoria era deja optimizată");
            Update(true);
            LoadProcs();
            Ui.Toast(freed > 0 ? L.T("Freed ", "Am eliberat ") + Fmt.Size(freed) + L.T(" of RAM ✨", " de RAM ✨") : L.T("Memory was already optimized.", "Memoria era deja optimizată."));
        }
    }
}
