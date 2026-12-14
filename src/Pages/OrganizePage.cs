using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SnowSweep
{
    class OrganizePage : PageBase
    {
        string folder = Native.DownloadsFolder();
        readonly TextBlock folderTxt = Th.Txt("", 14, Th.Text, FontWeights.SemiBold);
        readonly TextBlock folderSub = Th.Txt("", 12, Th.Text3);
        readonly UniformGrid grid = new UniformGrid { Columns = 4 };
        readonly Btn runBtn, undoBtn;
        readonly TextBlock status = Th.Txt("", 13, Th.Text2);
        List<OrgCategory> preview = new List<OrgCategory>();
        List<(string from, string to)> lastMoves;

        public OrganizePage()
        {
            var sp = new StackPanel { Margin = PagePad };
            sp.Children.Add(Header("Organizează fișiere", "Pune ordine într-un folder aglomerat: fișierele se mută automat în subfoldere pe categorii."));

            var fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fg.ColumnDefinitions.Add(new ColumnDefinition());
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fg.Children.Add(Th.IconBubble("", Th.Gold, Th.GoldSoft, 44, 18));
            var ft = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 16, 0) };
            ft.Children.Add(folderTxt);
            ft.Children.Add(folderSub);
            Grid.SetColumn(ft, 1);
            fg.Children.Add(ft);
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var dl = new Btn("Descărcări", "", BtnKind.Ghost);
            dl.Click += () => SetFolder(Native.DownloadsFolder());
            var desk = new Btn("Desktop", "", BtnKind.Ghost);
            desk.Click += () => SetFolder(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            var pick = new Btn("Alege…", "", BtnKind.Secondary);
            pick.Click += Pick;
            btns.Children.Add(dl); btns.Children.Add(desk); btns.Children.Add(pick);
            Grid.SetColumn(btns, 2);
            fg.Children.Add(btns);
            sp.Children.Add(Th.Card(fg, 18));

            var pt = Th.Txt("Ce voi muta", 15, Th.Text, FontWeights.SemiBold);
            pt.Margin = new Thickness(2, 26, 0, 12);
            sp.Children.Add(pt);
            grid.Margin = new Thickness(-6, 0, -6, 0);
            sp.Children.Add(grid);

            var act = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
            runBtn = new Btn("Organizează acum", "", BtnKind.Primary, 44) { Padding = new Thickness(24, 0, 24, 0) };
            runBtn.Click += Run;
            act.Children.Add(runBtn);
            undoBtn = new Btn("Anulează ultima organizare", "", BtnKind.Secondary, 44) { Margin = new Thickness(10, 0, 0, 0), Visibility = Visibility.Collapsed };
            undoBtn.Click += Undo;
            act.Children.Add(undoBtn);
            status.Margin = new Thickness(16, 0, 0, 0);
            act.Children.Add(status);
            sp.Children.Add(act);

            var note = Th.Para("Se mută doar fișierele aflate direct în folder (nu și subfolderele). Descărcările în curs și fișierele ascunse sunt ignorate. Poți anula oricât timp aplicația e deschisă.", 12.5);
            note.Margin = new Thickness(2, 16, 0, 0);
            note.Foreground = Th.Text3;
            sp.Children.Add(note);

            Children.Add(Scroll(sp));
        }

        public override void OnShow() => SetFolder(folder);

        void Pick()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Alege folderul de organizat", SelectedPath = folder })
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) SetFolder(dlg.SelectedPath);
        }

        async void SetFolder(string f)
        {
            folder = f;
            folderTxt.Text = Path.GetFileName(f.TrimEnd('\\'));
            folderSub.Text = f;
            grid.Children.Clear();
            try { preview = await Task.Run(() => Organizer.Preview(f)); }
            catch (Exception ex) { preview = new List<OrgCategory>(); status.Text = "Nu pot citi folderul: " + ex.Message; }
            if (f != folder) return;
            RenderPreview();
        }

        void RenderPreview()
        {
            grid.Children.Clear();
            foreach (var c in preview)
            {
                var sp = new StackPanel();
                bool has = c.Files.Count > 0;
                sp.Children.Add(Th.IconBubble(c.Glyph, has ? Th.Ice : Th.Text3, has ? Th.IceSoft : Th.Press, 38, 16));
                var n = Th.Txt(c.Folder, 14, has ? Th.Text : Th.Text2, FontWeights.SemiBold);
                n.HorizontalAlignment = HorizontalAlignment.Left;
                n.Margin = new Thickness(0, 12, 0, 2);
                sp.Children.Add(n);
                sp.Children.Add(Th.Txt(has ? Fmt.Plural(c.Files.Count, "fișier", "fișiere") + " · " + Fmt.Size(c.Size) : "nimic de mutat", 12, Th.Text3));
                var card = Th.Card(sp, 16);
                card.Margin = new Thickness(6);
                card.Opacity = has ? 1 : 0.55;
                grid.Children.Add(card);
            }
            int total = preview.Sum(c => c.Files.Count);
            runBtn.IsEnabled = total > 0;
            status.Text = total > 0 ? Fmt.Plural(total, "fișier", "fișiere") + " de pus în ordine" : "Folderul e deja ordonat ✨";
        }

        async void Run()
        {
            int total = preview.Sum(c => c.Files.Count);
            int r = await Ui.Ask("Organizez " + Fmt.Plural(total, "fișier", "fișiere") + "?",
                "Fișierele din „" + Path.GetFileName(folder.TrimEnd('\\')) + "” vor fi mutate în subfoldere: " +
                string.Join(", ", preview.Where(c => c.Files.Count > 0).Select(c => c.Folder)) + ".\nNimic nu se șterge.",
                "", Th.Ice, ("Anulează", BtnKind.Ghost), ("Organizează", BtnKind.Primary));
            if (r != 1) return;
            int failed = 0;
            var p = preview; var f = folder;
            using (Ui.Busy("Pun ordine în fișiere…"))
                lastMoves = await Task.Run(() => Organizer.Run(f, p, out failed));
            undoBtn.Visibility = lastMoves.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Ui.Toast("Am mutat " + Fmt.Plural(lastMoves.Count, "fișier", "fișiere") + (failed > 0 ? " (" + failed + " erau folosite)" : "") + " ✨", failed == 0);
            SetFolder(folder);
        }

        async void Undo()
        {
            if (lastMoves == null) return;
            var m = lastMoves;
            int n = await Task.Run(() => Organizer.Undo(m));
            lastMoves = null;
            undoBtn.Visibility = Visibility.Collapsed;
            Ui.Toast("Am readus " + Fmt.Plural(n, "fișier", "fișiere") + " la locul lor.");
            SetFolder(folder);
        }
    }
}
