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
        readonly TextBlock totalSub = Th.Txt(L.T("Looking for junk…", "Se caută fișiere inutile…"), 13, Th.Text2);
        readonly TextBlock result = Th.Txt("", 13, Th.Green, FontWeights.SemiBold);
        readonly Shimmer shimmer = new Shimmer(3) { Margin = new Thickness(0, 14, 0, 0) };
        readonly Btn cleanBtn, rescanBtn;
        Btn safeBtn;
        readonly StackPanel sumStack = new StackPanel();
        readonly TextBlock safeInfo = Th.Txt("", 13, Th.Text2);
        bool cleaning;
        JunkState J => Ui.Win.Junk;

        public JunkPage()
        {
            var sp = new StackPanel { Margin = PagePad };
            rescanBtn = new Btn(L.T("Scan again", "Scanează din nou"), "\uE72C", BtnKind.Ghost);
            rescanBtn.Click += async () => { result.Text = ""; await J.ScanAsync(); };
            sp.Children.Add(Header(L.T("Smart Clean", "Curățare inteligentă"), L.T("Only things that are safe to remove: temp files, caches and leftovers. Windows, your programs and your files are never touched.", "Doar lucruri sigure de șters: fișiere temporare, cache-uri și resturi. Windows, programele și fișierele tale nu sunt atinse."), rescanBtn));

            // summary card
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var bubble = new Grid { Width = 74, Height = 74, Margin = new Thickness(0, 0, 22, 0) };
            bubble.Children.Add(new Border { CornerRadius = new CornerRadius(37), Background = Th.RedSoft });
            bubble.Children.Add(Th.Icon("\uEA99", 30, Th.Red));
            g.Children.Add(bubble);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Th.Txt(L.T("Space you will free", "Spațiu care va fi eliberat"), 13, Th.Text2, FontWeights.SemiBold));
            info.Children.Add(total);
            info.Children.Add(totalSub);
            result.Margin = new Thickness(0, 6, 0, 0);
            info.Children.Add(result);
            Grid.SetColumn(info, 1);
            g.Children.Add(info);
            cleanBtn = new Btn(L.T("Clean selected", "Curăță selecția"), "\uEA99", BtnKind.Primary, 46) { VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(26, 0, 26, 0) };
            cleanBtn.Click += Clean;
            Grid.SetColumn(cleanBtn, 2);
            g.Children.Add(cleanBtn);
            sumStack.Children.Add(g);
            sumStack.Children.Add(shimmer);
            var sumCard = Th.Card(sumStack, 24);
            sumCard.Background = new LinearGradientBrush(Th.Col("#18233D"), Th.Col("#111A2E"), 90);
            sp.Children.Add(sumCard);

            var safeRow = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            safeRow.ColumnDefinitions.Add(new ColumnDefinition());
            safeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            safeInfo.VerticalAlignment = VerticalAlignment.Center;
            safeRow.Children.Add(safeInfo);
            safeBtn = new Btn(L.T("Clean everything safe", "Curăță tot ce e sigur"), "\uE73E", BtnKind.Success, 40) { Padding = new Thickness(20, 0, 20, 0) };
            safeBtn.Click += () => { foreach (var c in J.Cats) c.Checked = c.Group == 0; Clean(); };
            Grid.SetColumn(safeBtn, 1);
            safeRow.Children.Add(safeBtn);
            sumStack.Children.Add(safeRow);
            sp.Children.Add(list);

            // note + advanced cleanup
            var note = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            note.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            note.ColumnDefinitions.Add(new ColumnDefinition());
            note.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            note.Children.Add(Th.Icon("\uE946", 16, Th.Ice));
            var nt = Th.Para(L.T("Close your browsers first for a full clean. Files in use are skipped automatically. Passwords, history and documents are never touched.", "Închide browserele înainte, pentru o curățare completă. Fișierele folosite de alte programe sunt sărite automat. Parolele, istoricul și documentele tale nu sunt atinse."), 12.5);
            nt.Margin = new Thickness(12, 0, 16, 0);
            nt.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(nt, 1);
            note.Children.Add(nt);
            var adv = new Btn(L.T("Windows Disk Cleanup", "Disk Cleanup Windows"), "\uE8A7", BtnKind.Secondary, 34).Tip(L.T("Opens the built-in Windows Disk Cleanup", "Deschide Disk Cleanup din Windows"));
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
            safeBtn.IsEnabled = !busy && J.SafeTotal > 0;
            safeInfo.Text = J.Scanning ? "" : J.SafeTotal > 0
                ? Fmt.Size(J.SafeTotal) + L.T(" is 100% safe to remove — one click cleans it all.", " sunt 100% sigure de șters — un click și le curăț pe toate.")
                : L.T("Nothing safe left to clean ✨", "Nimic sigur de curățat ✨");
            if (J.Scanning && !J.Cats.Any(c => c.Scanned)) { total.Text = "…"; totalSub.Text = L.T("Looking for junk…", "Se caută fișiere inutile…"); }
            else
            {
                total.Text = Fmt.Size(J.Selected);
                long files = J.Cats.Where(c => c.Checked).Sum(c => c.Count);
                totalSub.Text = cleaning ? L.T("Cleaning…", "Se curăță…") : J.Scanning ? L.T("Still scanning… ", "Încă scanez… ") + Fmt.Files(files)
                    : J.Selected > 0 ? Fmt.Files(files) + L.T(" in the selected categories", " în categoriile selectate") : L.T("Nothing to clean in the selected categories ✨", "Nimic de curățat în categoriile selectate ✨");
            }
            BuildList();
        }

        void BuildList()
        {
            list.Children.Clear();
            int lastGroup = -1;
            foreach (var c in J.Cats.OrderBy(x => x.Group))
            {
                var cat = c;
                if (cat.Group != lastGroup)
                {
                    lastGroup = cat.Group;
                    var gt = new StackPanel { Margin = new Thickness(2, 26, 0, 12) };
                    gt.Children.Add(Th.Txt(cat.Group == 0 ? L.T("Safe to delete", "Sigur de șters") : L.T("Your choice — read first", "La alegerea ta — citește întâi"), 15, cat.Group == 0 ? Th.Green : Th.Gold, FontWeights.SemiBold));
                    gt.Children.Add(Th.Txt(cat.Group == 0
                        ? L.T("Rebuilt automatically when needed. Nothing you'd miss.", "Se refac automat când e nevoie. Nu pierzi nimic.")
                        : L.T("Frees a lot of space, but each has a small trade-off explained below.", "Eliberează mult spațiu, dar fiecare are un mic compromis explicat mai jos."), 12, Th.Text3));
                    list.Children.Add(gt);
                }
                var g = new Grid { MinHeight = 52 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });

                var chk = new Check(cat.Checked) { HorizontalAlignment = HorizontalAlignment.Left };
                g.Children.Add(chk);
                var bub = Th.IconBubble(cat.Glyph, cat.Checked ? Th.Ice : Th.Text3, cat.Checked ? Th.IceSoft : Th.Press, 40, 16);
                Grid.SetColumn(bub, 1);
                g.Children.Add(bub);
                var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 16, 0) };
                nm.Children.Add(Th.Txt(cat.Name, 14, Th.Text, FontWeights.SemiBold));
                var dsc = Th.Para(cat.Desc, 12);
                dsc.Foreground = Th.Text3;
                nm.Children.Add(dsc);
                Grid.SetColumn(nm, 2);
                g.Children.Add(nm);
                var sz = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
                var big = Th.Txt(!cat.Scanned ? "…" : cat.Size == 0 && cat.Note != null ? cat.Note : Fmt.Size(cat.Size), 14, cat.Size > 0 ? Th.Text : Th.Text3, FontWeights.SemiBold);
                big.HorizontalAlignment = HorizontalAlignment.Right;
                sz.Children.Add(big);
                var cnt = Th.Txt(!cat.Scanned ? L.T("scanning", "se scanează") : cat.Custom != null ? "" : cat.IsRecycleBin ? Fmt.Count(cat.Count, "item", "items", "element", "elemente") : Fmt.Files(cat.Count), 11.5, Th.Text3);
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
            Refresh();
            var sel = J.Cats.Where(c => c.Checked && c.Scanned && (c.Size > 0 || c.Count > 0 || c.Custom != null)).ToList();
            if (sel.Count == 0) return;
            long expected = sel.Sum(c => c.Size);
            var msg = L.T("These will be permanently removed:\n", "Vor fi eliminate definitiv:\n") + string.Join("\n", sel.Select(c => "•  " + c.Name));
            if (sel.Any(c => c.Group == 1))
                msg += "\n\n" + L.T("Includes “your choice” items — some can take several minutes (Windows update cleanup). Don't turn off the PC meanwhile.", "Include elemente „la alegerea ta” — unele pot dura câteva minute (curățarea actualizărilor Windows). Nu opri PC-ul între timp.");
            else
                msg += "\n\n" + L.T("Only temp files and caches that rebuild automatically.", "Doar fișiere temporare și cache-uri care se refac singure.");
            int ok = await Ui.Ask(L.T("Clean ", "Curăț ") + Fmt.Size(expected) + "?", msg,
                "\uEA99", Th.Red, (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Clean", "Curăță"), BtnKind.Primary));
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
            result.Text = L.T("✓  You freed ", "✓  Ai eliberat ") + Fmt.Size(freed) + (failed > 0 ? "  ·  " + Fmt.Files(failed) + L.T(" in use, skipped", " folosite, sărite") : "");
            Ui.Toast(L.T("All clean! You freed ", "Curățenie gata! Ai eliberat ") + Fmt.Size(freed) + " ✨");
            await J.ScanAsync();
        }
    }
}
