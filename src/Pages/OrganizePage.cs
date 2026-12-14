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
            sp.Children.Add(Header(L.T("Organize files", "Organizează fișiere"), L.T("Tidy up a cluttered folder: files are moved into category subfolders automatically.", "Pune ordine într-un folder aglomerat: fișierele se mută automat în subfoldere pe categorii.")));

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
            var dl = new Btn(L.T("Downloads", "Descărcări"), "", BtnKind.Ghost);
            dl.Click += () => SetFolder(Native.DownloadsFolder());
            var desk = new Btn("Desktop", "", BtnKind.Ghost);
            desk.Click += () => SetFolder(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            var pick = new Btn(L.T("Choose…", "Alege…"), "", BtnKind.Secondary);
            pick.Click += Pick;
            btns.Children.Add(dl); btns.Children.Add(desk); btns.Children.Add(pick);
            Grid.SetColumn(btns, 2);
            fg.Children.Add(btns);
            sp.Children.Add(Th.Card(fg, 18));

            var pt = Th.Txt(L.T("What I'll move", "Ce voi muta"), 15, Th.Text, FontWeights.SemiBold);
            pt.Margin = new Thickness(2, 26, 0, 12);
            sp.Children.Add(pt);
            grid.Margin = new Thickness(-6, 0, -6, 0);
            sp.Children.Add(grid);

            var act = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
            runBtn = new Btn(L.T("Organize now", "Organizează acum"), "", BtnKind.Primary, 44) { Padding = new Thickness(24, 0, 24, 0) };
            runBtn.Click += Run;
            act.Children.Add(runBtn);
            undoBtn = new Btn(L.T("Undo last organize", "Anulează ultima organizare"), "", BtnKind.Secondary, 44) { Margin = new Thickness(10, 0, 0, 0), Visibility = Visibility.Collapsed };
            undoBtn.Click += Undo;
            act.Children.Add(undoBtn);
            status.Margin = new Thickness(16, 0, 0, 0);
            act.Children.Add(status);
            sp.Children.Add(act);

            var note = Th.Para(L.T("Only files directly in the folder are moved (not subfolders). Unfinished downloads and hidden files are ignored. You can undo while the app is open.", "Se mută doar fișierele aflate direct în folder (nu și subfolderele). Descărcările în curs și fișierele ascunse sunt ignorate. Poți anula oricât timp aplicația e deschisă."), 12.5);
            note.Margin = new Thickness(2, 16, 0, 0);
            note.Foreground = Th.Text3;
            sp.Children.Add(note);

            Children.Add(Scroll(sp));
        }

        public override void OnShow() => SetFolder(folder);

        void Pick()
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = L.T("Choose the folder to organize", "Alege folderul de organizat"), SelectedPath = folder })
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) SetFolder(dlg.SelectedPath);
        }

        async void SetFolder(string f)
        {
            folder = f;
            folderTxt.Text = Path.GetFileName(f.TrimEnd('\\'));
            folderSub.Text = f;
            grid.Children.Clear();
            try { preview = await Task.Run(() => Organizer.Preview(f)); }
            catch (Exception ex) { preview = new List<OrgCategory>(); status.Text = L.T("Can't read the folder: ", "Nu pot citi folderul: ") + ex.Message; }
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
                sp.Children.Add(Th.Txt(has ? Fmt.Files(c.Files.Count) + " · " + Fmt.Size(c.Size) : L.T("nothing to move", "nimic de mutat"), 12, Th.Text3));
                var card = Th.Card(sp, 16);
                card.Margin = new Thickness(6);
                card.Opacity = has ? 1 : 0.55;
                grid.Children.Add(card);
            }
            int total = preview.Sum(c => c.Files.Count);
            runBtn.IsEnabled = total > 0;
            status.Text = total > 0 ? Fmt.Files(total) + L.T(" to tidy up", " de pus în ordine") : L.T("This folder is already tidy ✨", "Folderul e deja ordonat ✨");
        }

        async void Run()
        {
            int total = preview.Sum(c => c.Files.Count);
            int r = await Ui.Ask(L.T("Organize ", "Organizez ") + Fmt.Files(total) + "?",
                L.T("Files in “", "Fișierele din „") + Path.GetFileName(folder.TrimEnd('\\')) + L.T("” will be moved into subfolders: ", "” vor fi mutate în subfoldere: ") +
                string.Join(", ", preview.Where(c => c.Files.Count > 0).Select(c => c.Folder)) + L.T(".\nNothing is deleted.", ".\nNimic nu se șterge."),
                "", Th.Ice, (L.T("Cancel", "Anulează"), BtnKind.Ghost), (L.T("Organize", "Organizează"), BtnKind.Primary));
            if (r != 1) return;
            int failed = 0;
            var p = preview; var f = folder;
            using (Ui.Busy(L.T("Tidying up files…", "Pun ordine în fișiere…")))
                lastMoves = await Task.Run(() => Organizer.Run(f, p, out failed));
            undoBtn.Visibility = lastMoves.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Ui.Toast(L.T("Moved ", "Am mutat ") + Fmt.Files(lastMoves.Count) + (failed > 0 ? " (" + failed + L.T(" were in use)", " erau folosite)") : "") + " ✨", failed == 0);
            SetFolder(folder);
        }

        async void Undo()
        {
            if (lastMoves == null) return;
            var m = lastMoves;
            int n = await Task.Run(() => Organizer.Undo(m));
            lastMoves = null;
            undoBtn.Visibility = Visibility.Collapsed;
            Ui.Toast(L.T("Moved ", "Am readus ") + Fmt.Files(n) + L.T(" back where they were.", " la locul lor."));
            SetFolder(folder);
        }
    }
}
