using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SnowSweep
{
    class AppsPage : PageBase
    {
        readonly StackPanel list = new StackPanel();
        readonly TextBlock summary = Th.Txt(L.T("Loading programs…", "Se încarcă programele…"), 13, Th.Text2);
        readonly Segmented sort = new Segmented(L.T("Size", "Mărime"), L.T("Name", "Nume"), L.T("Install date", "Dată instalare"));
        readonly SearchBox search = new SearchBox(L.T("Search programs…", "Caută un program…"), 260);
        readonly ScrollViewer scroll;
        List<InstalledApp> apps = new List<InstalledApp>();
        bool loaded, loading;
        string filter = "";

        public AppsPage()
        {
            Margin = PagePad;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());

            var right = new StackPanel { Orientation = Orientation.Horizontal };
            right.Children.Add(search);
            var refresh = new Btn(null, "", BtnKind.Secondary, 38).Tip(L.T("Refresh", "Reîmprospătează"));
            refresh.Margin = new Thickness(8, 0, 0, 0);
            refresh.Click += () => Load(true);
            right.Children.Add(refresh);
            var settings = new Btn(null, "", BtnKind.Secondary, 38).Tip(L.T("Apps in Windows Settings", "Aplicații în Setări Windows"));
            settings.Margin = new Thickness(8, 0, 0, 0);
            settings.Click += () => FileOps.Open("ms-settings:appsfeatures");
            right.Children.Add(settings);
            Children.Add(Header(L.T("Installed programs", "Programe instalate"), L.T("Sorted by how much space they take. Uninstall what you no longer use.", "Ordonate după cât spațiu ocupă. Dezinstalează ce nu mai folosești."), right));

            var bar = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            bar.Children.Add(sort);
            summary.HorizontalAlignment = HorizontalAlignment.Right;
            bar.Children.Add(summary);
            Grid.SetRow(bar, 1);
            Children.Add(bar);

            scroll = Scroll(list);
            var card = new Border { Background = Th.CardBg, BorderBrush = Th.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(6, 6, 2, 6), Child = scroll };
            Grid.SetRow(card, 2);
            Children.Add(card);

            sort.Changed += i => Render();
            search.TextChanged += t => { filter = t.Trim(); Render(); };
        }

        public override void OnShow() { if (!loaded) Load(false); }

        async void Load(bool force)
        {
            if (loading) return;
            loading = true;
            summary.Text = L.T("Loading programs…", "Se încarcă programele…");
            list.Children.Clear();
            list.Children.Add(new Shimmer(3) { Margin = new Thickness(16) });
            apps = await Task.Run(() => Apps.Load());
            loaded = true;
            Render();
            summary.Text += L.T("  ·  measuring missing sizes…", "  ·  calculez mărimile lipsă…");
            var copy = apps;
            await Task.Run(() => { Apps.ComputeMissingSizes(copy); Apps.LoadIcons(copy); });
            loading = false;
            if (copy == apps) Render();
        }

        void Render()
        {
            if (!loaded) return;
            IEnumerable<InstalledApp> q = apps;
            if (filter.Length > 0)
                q = q.Where(a => a.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0 || a.Publisher.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) >= 0);
            switch (sort.Selected)
            {
                case 1: q = q.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase); break;
                case 2: q = q.OrderByDescending(a => a.InstallDate ?? DateTime.MinValue); break;
                default: q = q.OrderByDescending(a => a.Size); break;
            }
            var items = q.ToList();
            summary.Text = Fmt.Count(apps.Count, "program", "programs", "program", "programe") + "  ·  " + Fmt.Size(apps.Sum(a => a.Size)) + L.T(" in total", " în total");
            list.Children.Clear();
            scroll.ScrollToTop();
            if (items.Count == 0)
            {
                var t = Th.Txt(filter.Length > 0 ? L.T("No program matches your search.", "Niciun program nu se potrivește căutării.") : L.T("No programs found.", "Nu am găsit programe."), 13, Th.Text3);
                t.Margin = new Thickness(16);
                list.Children.Add(t);
                return;
            }
            long max = Math.Max(1, apps.Max(a => a.Size));
            foreach (var a in items) list.Children.Add(Row(a, max));
        }

        UIElement Row(InstalledApp a, long max)
        {
            var g = new Grid { Height = 54 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            g.ColumnDefinitions.Add(new ColumnDefinition { MinWidth = 180 });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });

            UIElement icon;
            if (a.Icon != null) icon = new Image { Source = a.Icon, Width = 28, Height = 28 };
            else
            {
                var letter = a.Name.Substring(0, 1).ToUpperInvariant();
                var palette = new[] { "#E5484D", "#2FB37A", "#F4C152", "#8CCBFF", "#B48CFF", "#FF8BD1" };
                var col = Th.Col(palette[Math.Abs(a.Name.GetHashCode()) % palette.Length]);
                var tb = Th.Txt(letter, 14, new SolidColorBrush(col), FontWeights.Bold);
                tb.HorizontalAlignment = HorizontalAlignment.Center;
                icon = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromArgb(36, col.R, col.G, col.B)), Child = tb };
            }
            g.Children.Add(icon);

            var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 16, 0) };
            nm.Children.Add(Th.Txt(a.Name, 13.5, Th.Text, FontWeights.SemiBold));
            var meta = new List<string>();
            if (!string.IsNullOrEmpty(a.Publisher)) meta.Add(a.Publisher);
            if (!string.IsNullOrEmpty(a.Version)) meta.Add("v" + a.Version);
            if (a.InstallDate.HasValue) meta.Add(Fmt.Date(a.InstallDate.Value));
            nm.Children.Add(Th.Txt(string.Join("  ·  ", meta), 11.5, Th.Text3));
            nm.ToolTip = a.Name;
            Grid.SetColumn(nm, 1);
            g.Children.Add(nm);

            double v = (double)a.Size / max;
            var bar = new Bar(6, v > 0.5 ? Th.RedGradient : v > 0.2 ? Th.GoldGradient : Th.IceGradient) { Value = v, Margin = new Thickness(0, 0, 18, 0) };
            Grid.SetColumn(bar, 2);
            g.Children.Add(bar);

            var sz = Th.Txt(a.Size > 0 ? Fmt.Size(a.Size) : "—", 13.5, a.Size > 0 ? Th.Text : Th.Text3, FontWeights.SemiBold);
            sz.HorizontalAlignment = HorizontalAlignment.Right;
            sz.Margin = new Thickness(0, 0, 16, 0);
            if (a.SizeFromFolder) sz.ToolTip = L.T("Measured from the install folder", "Calculat din folderul de instalare");
            Grid.SetColumn(sz, 3);
            g.Children.Add(sz);

            var un = new Btn(L.T("Uninstall", "Dezinstalează"), "", BtnKind.Danger, 32) { HorizontalAlignment = HorizontalAlignment.Right };
            un.Click += () => Uninstall(a);
            Grid.SetColumn(un, 4);
            g.Children.Add(un);

            var row = new Border { Child = g, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 0, 6, 0), Margin = new Thickness(0, 1, 0, 1), Background = Th.Clear };
            row.MouseEnter += (s, e) => row.Background = Th.CardHi;
            row.MouseLeave += (s, e) => row.Background = Th.Clear;
            return row;
        }

        async void Uninstall(InstalledApp a)
        {
            int r = await Ui.Ask(L.T("Uninstall ", "Dezinstalezi ") + a.Name + "?",
                L.T("The program's own uninstaller will open", "Se va deschide dezinstalatorul programului") + (a.Size > 0 ? " (" + Fmt.Size(a.Size) + ")" : "") + L.T(". Follow its steps, then press Refresh.", ". Urmează pașii din fereastra lui, apoi apasă Reîmprospătează."),
                "", Th.Red, (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Uninstall", "Dezinstalează"), BtnKind.Primary));
            if (r != 1) return;
            var err = Apps.RunUninstall(a);
            if (err != null) Ui.Toast(L.T("Couldn't start the uninstaller: ", "Nu am putut porni dezinstalarea: ") + err, false);
            else Ui.Toast(L.T("Uninstaller for ", "Dezinstalatorul pentru ") + a.Name + L.T(" started.", " a pornit."));
        }
    }
}
