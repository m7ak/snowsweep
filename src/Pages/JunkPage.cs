using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SnowSweep
{
    class JunkPage : PageBase
    {
        readonly StackPanel list = new StackPanel();
        readonly TextBlock total = Th.Txt("…", 38, Th.Text, FontWeights.SemiBold, Th.Display);
        readonly TextBlock totalSub = Th.Txt("Se caută fișiere inutile…", 13, Th.Text2);
        readonly TextBlock result = Th.Txt("", 13, Th.Green, FontWeights.SemiBold);
        readonly Shimmer shimmer = new Shimmer(3) { Margin = new Thickness(0, 14, 0, 0) };
        readonly Btn cleanBtn, rescanBtn;
        bool cleaning;
        JunkState J => Ui.Win.Junk;

        public JunkPage()
        {
            var sp = new StackPanel { Margin = PagePad };
            rescanBtn = new Btn("Scanează din nou", "\uE72C", BtnKind.Ghost);
            rescanBtn.Click += async () => { result.Text = ""; await J.ScanAsync(); };
            sp.Children.Add(Header("Curățare junk", "Fișiere temporare, cache-uri și resturi pe care Windows și programele le lasă în urmă.", rescanBtn));

            // card sumar
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var bubble = new Grid { Width = 74, Height = 74, Margin = new Thickness(0, 0, 22, 0) };
            bubble.Children.Add(new Border { CornerRadius = new CornerRadius(37), Background = Th.RedSoft });
            bubble.Children.Add(Th.Icon("\uEA99", 30, Th.Red));
            g.Children.Add(bubble);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Th.Txt("Spațiu care poate fi eliberat", 13, Th.Text2, FontWeights.SemiBold));
            info.Children.Add(total);
            info.Children.Add(totalSub);
            result.Margin = new Thickness(0, 6, 0, 0);
            info.Children.Add(result);
            Grid.SetColumn(info, 1);
            g.Children.Add(info);
            cleanBtn = new Btn("Curăță acum", "\uEA99", BtnKind.Primary, 46) { VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(26, 0, 26, 0) };
            cleanBtn.Click += Clean;
            Grid.SetColumn(cleanBtn, 2);
            g.Children.Add(cleanBtn);
            var sumStack = new StackPanel();
            sumStack.Children.Add(g);
            sumStack.Children.Add(shimmer);
            var sumCard = Th.Card(sumStack, 24);
            sumCard.Background = new LinearGradientBrush(Th.Col("#18233D"), Th.Col("#111A2E"), 90);
            sp.Children.Add(sumCard);

            var lt = Th.Txt("Categorii", 15, Th.Text, FontWeights.SemiBold);
            lt.Margin = new Thickness(2, 26, 0, 12);
            sp.Children.Add(lt);
            sp.Children.Add(list);

            // nota + curatare avansata
            var note = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            note.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            note.ColumnDefinitions.Add(new ColumnDefinition());
            note.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            note.Children.Add(Th.Icon("\uE946", 16, Th.Ice));
            var nt = Th.Para("Închide browserele înainte, pentru o curățare completă. Fișierele folosite de alte programe sunt sărite automat. Parolele, istoricul și documentele tale nu sunt atinse.", 12.5);
            nt.Margin = new Thickness(12, 0, 16, 0);
            nt.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(nt, 1);
            note.Children.Add(nt);
            var adv = new Btn("Curățare avansată Windows", "\uE8A7", BtnKind.Secondary, 34).Tip("Deschide Disk Cleanup (Windows.old, actualizări vechi etc.)");
            adv.Click += () => FileOps.Open("cleanmgr.exe", "/d " + (System.IO.Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").TrimEnd('\\'));
            Grid.SetColumn(adv, 2);
            note.Children.Add(adv);
            var noteCard = Th.Card(note, 16);
            noteCard.Background = Th.CardLo;
            noteCard.Margin = new Thickness(0, 8, 0, 0);
            sp.Children.Add(noteCard);

            Children.Add(Scroll(sp));
            J.Changed += Refresh;
        }

        public override void OnShow()
        {
            if (!J.Scanned && !J.Scanning) _ = J.ScanAsync();
            Refresh();
        }

        void Refresh()
        {
            bool busy = J.Scanning || cleaning;
            shimmer.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            cleanBtn.IsEnabled = !busy && J.Selected > 0;
            rescanBtn.IsEnabled = !busy;
            if (J.Scanning && !J.Cats.Any(c => c.Scanned)) { total.Text = "…"; totalSub.Text = "Se caută fișiere inutile…"; }
            else
            {
                total.Text = Fmt.Size(J.Selected);
                long files = J.Cats.Where(c => c.Checked).Sum(c => c.Count);
                totalSub.Text = cleaning ? "Se curăță…" : J.Scanning ? "Încă scanez… " + Fmt.Plural(files, "fișier găsit", "fișiere găsite")
                    : J.Selected > 0 ? Fmt.Plural(files, "fișier", "fișiere") + " în categoriile selectate" : "Nimic de curățat în categoriile selectate ✨";
            }
            BuildList();
        }

        void BuildList()
        {
            list.Children.Clear();
            foreach (var c in J.Cats)
            {
                var cat = c;
                var g = new Grid { Height = 52 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });

                var chk = new Check(cat.Checked) { HorizontalAlignment = HorizontalAlignment.Left };
                g.Children.Add(chk);
                var bub = Th.IconBubble(cat.Glyph, cat.Checked ? Th.Ice : Th.Text3, cat.Checked ? Th.IceSoft : Th.Press, 40, 16);
                Grid.SetColumn(bub, 1);
                g.Children.Add(bub);
                var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 16, 0) };
                nm.Children.Add(Th.Txt(cat.Name, 14, Th.Text, FontWeights.SemiBold));
                nm.Children.Add(Th.Txt(cat.Desc, 12, Th.Text3));
                Grid.SetColumn(nm, 2);
                g.Children.Add(nm);
                var sz = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                var big = Th.Txt(cat.Scanned ? Fmt.Size(cat.Size) : "…", 14, cat.Size > 0 ? Th.Text : Th.Text3, FontWeights.SemiBold);
                big.HorizontalAlignment = HorizontalAlignment.Right;
                sz.Children.Add(big);
                var cnt = Th.Txt(cat.Scanned ? Fmt.Plural(cat.Count, cat.IsRecycleBin ? "element" : "fișier", cat.IsRecycleBin ? "elemente" : "fișiere") : "se scanează", 11.5, Th.Text3);
                cnt.HorizontalAlignment = HorizontalAlignment.Right;
                sz.Children.Add(cnt);
                Grid.SetColumn(sz, 3);
                g.Children.Add(sz);

                var row = new Border
                {
                    Child = g, CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 6, 18, 6), Margin = new Thickness(0, 0, 0, 8),
                    BorderBrush = Th.Line, BorderThickness = new Thickness(1)
                };
                Interact.Clickable(row, () =>
                {
                    if (cleaning) return;
                    cat.Checked = !cat.Checked;
                    Refresh();
                }, Th.CardBg, Th.CardHi, Th.CardLo);
                list.Children.Add(row);
            }
        }

        async void Clean()
        {
            var sel = J.Cats.Where(c => c.Checked && c.Scanned && (c.Size > 0 || c.Count > 0)).ToList();
            if (sel.Count == 0) return;
            long expected = sel.Sum(c => c.Size);
            int ok = await Ui.Ask("Curăț " + Fmt.Size(expected) + "?",
                "Vor fi șterse definitiv fișierele din: " + string.Join(", ", sel.Select(c => c.Name)) + ".\n\nSunt doar fișiere temporare și cache-uri, care se refac singure când e nevoie.",
                "\uEA99", Th.Red, ("Anulează", BtnKind.Ghost), ("Curăță", BtnKind.Primary));
            if (ok != 1) return;

            cleaning = true;
            Refresh();
            long freed = 0; int failed = 0;
            foreach (var c in sel)
            {
                var cat = c;
                var (f, fl) = await Task.Run(() => { long x = Junk.Clean(cat, out int y); return (x, y); });
                freed += f; failed += fl;
            }
            cleaning = false;
            result.Text = "✓  Ai eliberat " + Fmt.Size(freed) + (failed > 0 ? "  ·  " + Fmt.Plural(failed, "fișier era folosit", "fișiere erau folosite") + " și a fost sărit" : "");
            Ui.Toast("Curățenie gata! Ai eliberat " + Fmt.Size(freed) + " ✨");
            await J.ScanAsync();
        }
    }
}
