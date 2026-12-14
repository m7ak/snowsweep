using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace SnowSweep
{
    abstract class PageBase : Grid
    {
        public virtual void OnShow() { }
        public virtual void OnHide() { }

        protected static Grid Header(string title, string subtitle, UIElement right = null)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 22) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel();
            sp.Children.Add(Th.Txt(title, 28, Th.Text, FontWeights.SemiBold, Th.Display));
            var sub = Th.Txt(subtitle, 13.5, Th.Text2);
            sub.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(sub);
            g.Children.Add(sp);
            if (right != null)
            {
                if (right is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Bottom;
                Grid.SetColumn(right, 1);
                g.Children.Add(right);
            }
            return g;
        }

        protected static ScrollViewer Scroll(UIElement content) => new ScrollViewer
        {
            Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
        };

        protected static Thickness PagePad => new Thickness(36, 6, 36, 28);
    }

    static class Ui
    {
        public static MainWindow Win;

        public static Task<int> Ask(string title, string message, string glyph, Brush accent, params (string text, BtnKind kind)[] buttons)
            => Win.ShowDialogCard(title, message, glyph, accent, buttons);

        public static void Toast(string msg, bool ok = true) => Win.ShowToast(msg, ok);

        public static IDisposable Busy(string text) => Win.ShowBusy(text);

        public static void Go(string page) => Win.Navigate(page);
    }

    class MainWindow : Window
    {
        readonly Border frame = new Border();
        readonly Border host = new Border { ClipToBounds = false };
        readonly Grid dialogLayer = new Grid { Visibility = Visibility.Collapsed };
        readonly StackPanel toasts = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 24, 24) };
        readonly SnowLayer snow = new SnowLayer();
        readonly Dictionary<string, (Border item, Border bar, TextBlock icon, TextBlock label)> navs = new Dictionary<string, (Border, Border, TextBlock, TextBlock)>();
        readonly Dictionary<string, PageBase> pages = new Dictionary<string, PageBase>();
        PageBase current;
        string currentKey;
        TaskCompletionSource<int> dialogTcs;
        Btn snowBtn, maxBtn;

        public readonly JunkState Junk = new JunkState();
        public DiskPage Disk => (DiskPage)GetPage("disk");

        public MainWindow()
        {
            Ui.Win = this;
            Title = "SnowSweep — Smart PC Cleaner";
            Width = 1220; Height = 800; MinWidth = 1020; MinHeight = 660;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            Background = Th.Bg;
            FontFamily = Th.Font;
            Foreground = Th.Text;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                ResizeBorderThickness = new Thickness(6),
                GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            Content = frame;
            frame.Child = BuildRoot();

            Closed += (s, e) => { current?.OnHide(); snow.Stop(); };
            StateChanged += (s, e) =>
            {
                frame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
                if (maxBtn != null) maxBtn.Glyph = WindowState == WindowState.Maximized ? "" : "";
                if (WindowState == WindowState.Minimized) snow.Stop(); else if (Settings.Snow) snow.Start();
            };
            SourceInitialized += (s, e) =>
            {
                try
                {
                    var hwnd = new WindowInteropHelper(this).Handle;
                    int pref = 2; // colturi rotunjite pe Windows 11
                    Native.DwmSetWindowAttribute(hwnd, 33, ref pref, sizeof(int));
                    int dark = 1;
                    Native.DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
                }
                catch { }
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && dialogLayer.Visibility == Visibility.Visible && dialogTcs != null) { CloseDialog(-1); e.Handled = true; }
            };
            Loaded += async (s, e) =>
            {
                Navigate("home");
                if (Settings.Snow) snow.Start();
                _ = Advisor.Init();
                await Junk.ScanAsync();
            };
        }

        UIElement BuildRoot()
        {
            var root = new Grid();
            root.Background = new LinearGradientBrush(Th.Col("#0D1527"), Th.Col("#080C18"), 90);
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // lumina rece difuza in coltul din dreapta-sus
            var glow = new Ellipse
            {
                Width = 700, Height = 520, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -260, -220, 0), IsHitTestVisible = false,
                Fill = new RadialGradientBrush(Th.Col("#2A3F7A"), Th.Col("#002A3F7A")), Opacity = 0.45
            };
            Grid.SetColumn(glow, 1);
            root.Children.Add(glow);
            var glow2 = new Ellipse
            {
                Width = 520, Height = 380, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(-160, 0, 0, -220), IsHitTestVisible = false,
                Fill = new RadialGradientBrush(Th.Col("#5A1E2E"), Th.Col("#005A1E2E")), Opacity = 0.35
            };
            Grid.SetColumn(glow2, 1);
            root.Children.Add(glow2);

            root.Children.Add(BuildSidebar());

            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            content.RowDefinitions.Add(new RowDefinition());
            Grid.SetColumn(content, 1);

            var lights = new LightsLayer { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 196, 0) };
            content.Children.Add(lights);

            var caption = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
            var langBtn = CaptionBtn(L.Ro ? "RO" : "EN", false, Th.Font);
            ((TextBlock)langBtn.Child).FontSize = 11.5;
            ((TextBlock)langBtn.Child).FontWeight = FontWeights.SemiBold;
            langBtn.ToolTip = L.T("Schimbă în română", "Switch to English");
            langBtn.Click += SwitchLanguage;
            caption.Children.Add(langBtn);
            snowBtn = CaptionBtn("❄", false, Th.Symbol);
            snowBtn.Click += ToggleSnow;
            caption.Children.Add(snowBtn);
            var minB = CaptionBtn("", false);
            minB.Click += () => WindowState = WindowState.Minimized;
            caption.Children.Add(minB);
            maxBtn = CaptionBtn("", false);
            maxBtn.Click += () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            caption.Children.Add(maxBtn);
            var closeB = CaptionBtn("", true);
            closeB.Click += Close;
            caption.Children.Add(closeB);
            content.Children.Add(caption);
            UpdateSnowBtn();

            Grid.SetRow(host, 1);
            content.Children.Add(host);
            root.Children.Add(content);

            Grid.SetColumnSpan(snow, 2);
            Panel.SetZIndex(snow, 50);
            root.Children.Add(snow);
            snow.Visibility = Settings.Snow ? Visibility.Visible : Visibility.Collapsed;

            Grid.SetColumnSpan(dialogLayer, 2);
            Panel.SetZIndex(dialogLayer, 100);
            dialogLayer.Background = Th.Br("#B3040710");
            root.Children.Add(dialogLayer);

            Grid.SetColumnSpan(toasts, 2);
            Panel.SetZIndex(toasts, 200);
            root.Children.Add(toasts);
            return root;
        }

        Btn CaptionBtn(string glyph, bool close, FontFamily font = null)
        {
            var b = new Border { Width = 46, Height = 36, CornerRadius = new CornerRadius(0, 0, close ? 0 : 0, 0) };
            var tb = Th.Icon(glyph, glyph == "❄" ? 14 : 10.5, Th.Text2);
            if (font != null) tb.FontFamily = font;
            var btn = new Btn(null, null, BtnKind.Ghost, 36) { Width = 46, CornerRadius = new CornerRadius(0), Child = tb };
            if (close)
            {
                btn.MouseEnter += (s, e) => { btn.Background = Th.Br("#E5484D"); tb.Foreground = Brushes.White; };
                btn.MouseLeave += (s, e) => { btn.Background = Th.Clear; tb.Foreground = Th.Text2; };
            }
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);
            return btn;
        }

        void ToggleSnow()
        {
            Settings.Snow = !Settings.Snow;
            Settings.Save();
            snow.Visibility = Settings.Snow ? Visibility.Visible : Visibility.Collapsed;
            if (Settings.Snow) snow.Start(); else snow.Stop();
            UpdateSnowBtn();
            ShowToast(Settings.Snow ? L.T("Snow is on ❄", "Ninsoarea a pornit ❄") : L.T("Snow is off", "Ninsoarea s-a oprit"), true);
        }

        void SwitchLanguage()
        {
            Settings.Lang = L.Ro ? "en" : "ro";
            Settings.Save();
            var w = new MainWindow { Left = Left, Top = Top, Width = Width, Height = Height, WindowStartupLocation = WindowStartupLocation.Manual };
            if (WindowState == WindowState.Maximized) w.WindowState = WindowState.Maximized;
            Application.Current.MainWindow = w;
            w.Show();
            snow.Stop();
            Close();
        }

        // panou personalizat (folosit de "Review & clean")
        public void ShowPanel(UIElement content, double width)
        {
            if (dialogTcs != null) CloseDialog(-1);
            ShowCard(content, width);
        }

        public void ClosePanel()
        {
            dialogLayer.Visibility = Visibility.Collapsed;
            dialogLayer.Children.Clear();
        }

        void UpdateSnowBtn()
        {
            if (snowBtn == null) return;
            ((TextBlock)snowBtn.Child).Foreground = Settings.Snow ? Th.Ice : Th.Text3;
            snowBtn.ToolTip = Settings.Snow ? L.T("Turn snow off", "Oprește ninsoarea") : L.T("Turn snow on", "Pornește ninsoarea");
        }

        UIElement BuildSidebar()
        {
            var side = new Border { Background = Th.Side, BorderBrush = Th.Line, BorderThickness = new Thickness(0, 0, 1, 0) };
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var logo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(24, 26, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            var tree = Art.Tree(1.05);
            tree.Margin = new Thickness(0, 2, 12, 0);
            logo.Children.Add(tree);
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(Th.Txt("SnowSweep", 18, Th.Text, FontWeights.SemiBold, Th.Display));
            names.Children.Add(Th.Txt(L.T("Smart PC Cleaner · Christmas Edition", "PC Cleaner · Ediția de Crăciun"), 11, Th.Text3));
            logo.Children.Add(names);
            g.Children.Add(logo);

            var nav = new StackPanel { Margin = new Thickness(14, 6, 14, 0) };
            nav.Children.Add(Section("GENERAL"));
            nav.Children.Add(NavItem("home", "", L.T("Home", "Acasă")));
            nav.Children.Add(NavItem("disk", "", L.T("Disk space", "Spațiu pe disk")));
            nav.Children.Add(Section(L.T("CLEANUP", "CURĂȚARE")));
            nav.Children.Add(NavItem("junk", "", L.T("Smart Clean", "Curățare inteligentă")));
            nav.Children.Add(NavItem("ram", "", L.T("Memory (RAM)", "Memorie RAM")));
            nav.Children.Add(Section(L.T("ORGANIZE", "ORDINE")));
            nav.Children.Add(NavItem("apps", "", L.T("Programs", "Programe")));
            nav.Children.Add(NavItem("startup", "", L.T("Startup apps", "Pornire Windows")));
            nav.Children.Add(NavItem("organize", "", L.T("Organize files", "Organizează fișiere")));
            Grid.SetRow(nav, 1);
            g.Children.Add(nav);

            // troian de zapada + status
            var bottom = new Grid { Height = 120 };
            var pile = new Path
            {
                Data = Geometry.Parse("M0,60 C30,38 60,46 90,40 C125,33 150,52 180,44 C205,38 220,42 232,40 L232,120 L0,120 Z"),
                Fill = new LinearGradientBrush(Th.Col("#33DDEBFF"), Th.Col("#08DDEBFF"), 90),
                Stretch = Stretch.None, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false
            };
            bottom.Children.Add(pile);
            var small = Art.Tree(0.75, true);
            small.HorizontalAlignment = HorizontalAlignment.Right;
            small.VerticalAlignment = VerticalAlignment.Top;
            small.Margin = new Thickness(0, 14, 30, 0);
            small.Opacity = 0.85;
            bottom.Children.Add(small);
            var small2 = Art.Tree(0.55, false);
            small2.HorizontalAlignment = HorizontalAlignment.Right;
            small2.VerticalAlignment = VerticalAlignment.Top;
            small2.Margin = new Thickness(0, 26, 62, 0);
            small2.Opacity = 0.6;
            bottom.Children.Add(small2);

            bool admin = Native.IsAdmin();
            var status = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(24, 0, 0, 22) };
            status.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = admin ? Th.Green : Th.Gold, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            status.Children.Add(Th.Txt(admin ? L.T("Administrator mode", "Mod administrator") : L.T("Limited mode", "Mod limitat"), 11.5, Th.Text2));
            bottom.Children.Add(status);
            Grid.SetRow(bottom, 2);
            g.Children.Add(bottom);

            side.Child = g;
            return side;
        }

        static UIElement Section(string t)
        {
            var tb = Th.Txt(t, 10.5, Th.Text3, FontWeights.SemiBold);
            tb.Margin = new Thickness(12, 16, 0, 6);
            return tb;
        }

        UIElement NavItem(string key, string glyph, string text)
        {
            var g = new Grid { Height = 40 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var bar = new Border { Width = 3, Height = 18, CornerRadius = new CornerRadius(2), Background = Th.Red, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-1, 0, 0, 0), Visibility = Visibility.Hidden };
            g.Children.Add(bar);
            var icon = Th.Icon(glyph, 15, Th.Text2);
            g.Children.Add(icon);
            var label = Th.Txt(text, 13.5, Th.Text2);
            Grid.SetColumn(label, 1);
            g.Children.Add(label);
            var b = new Border { CornerRadius = new CornerRadius(10), Child = g, Margin = new Thickness(0, 1, 0, 1) };
            Interact.Clickable(b, () => Navigate(key));
            navs[key] = (b, bar, icon, label);
            return b;
        }

        PageBase GetPage(string key)
        {
            if (pages.TryGetValue(key, out var p)) return p;
            switch (key)
            {
                case "home": p = new HomePage(); break;
                case "disk": p = new DiskPage(); break;
                case "junk": p = new JunkPage(); break;
                case "ram": p = new RamPage(); break;
                case "apps": p = new AppsPage(); break;
                case "startup": p = new StartupPage(); break;
                default: p = new OrganizePage(); break;
            }
            pages[key] = p;
            return p;
        }

        public void Navigate(string key)
        {
            if (key == currentKey) return;
            current?.OnHide();
            currentKey = key;
            foreach (var kv in navs)
            {
                bool sel = kv.Key == key;
                var (item, bar, icon, label) = kv.Value;
                item.Background = sel ? Th.Br("#16203A") : Th.Clear;
                bar.Visibility = sel ? Visibility.Visible : Visibility.Hidden;
                icon.Foreground = sel ? Th.Red : Th.Text2;
                label.Foreground = sel ? Th.Text : Th.Text2;
                label.FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
            }
            // pastram fundalul corect al elementului selectat cand iese mouse-ul
            foreach (var kv in navs)
            {
                var item = kv.Value.item;
                if (kv.Key == key) item.MouseLeave += KeepSelected;
                else item.MouseLeave -= KeepSelected;
            }
            current = GetPage(key);
            host.Child = current;
            var tt = new TranslateTransform(0, 10);
            current.RenderTransform = tt;
            current.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            current.OnShow();
        }

        void KeepSelected(object sender, MouseEventArgs e)
        {
            if (sender is Border b && navs.TryGetValue(currentKey, out var n) && n.item == b) b.Background = Th.Br("#16203A");
        }

        // ---------------- dialoguri ----------------

        public Task<int> ShowDialogCard(string title, string message, string glyph, Brush accent, (string text, BtnKind kind)[] buttons)
        {
            if (dialogTcs != null) CloseDialog(-1);
            var tcs = new TaskCompletionSource<int>();
            dialogTcs = tcs;

            var sp = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            var bubbleBg = new SolidColorBrush(((accent as SolidColorBrush)?.Color ?? Th.Col("#8CCBFF"))) { Opacity = 0.14 };
            head.Children.Add(Th.IconBubble(glyph ?? "", accent ?? Th.Ice, bubbleBg, 42, 18));
            var t = Th.Txt(title, 18, Th.Text, FontWeights.SemiBold, Th.Display);
            t.Margin = new Thickness(14, 0, 0, 0);
            t.TextWrapping = TextWrapping.Wrap;
            t.TextTrimming = TextTrimming.None;
            t.MaxWidth = 380;
            head.Children.Add(t);
            sp.Children.Add(head);
            var msg = Th.Para(message, 13.5);
            sp.Children.Add(msg);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
            for (int i = 0; i < buttons.Length; i++)
            {
                int idx = i;
                var b = new Btn(buttons[i].text, null, buttons[i].kind) { Margin = new Thickness(8, 0, 0, 0) };
                b.Click += () => CloseDialog(idx);
                row.Children.Add(b);
            }
            sp.Children.Add(row);

            ShowCard(sp, 480);
            return tcs.Task;
        }

        void ShowCard(UIElement content, double width)
        {
            var card = new Border
            {
                Background = Th.Br("#131D33"), BorderBrush = Th.Line2, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18), Padding = new Thickness(26, 24, 26, 22), Width = width,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = Th.Shadow(40, 0.6), Child = content
            };
            var st = new ScaleTransform(0.96, 0.96);
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = st;
            dialogLayer.Children.Clear();
            dialogLayer.Children.Add(card);
            dialogLayer.Visibility = Visibility.Visible;
            dialogLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
        }

        void CloseDialog(int result)
        {
            var tcs = dialogTcs;
            dialogTcs = null;
            dialogLayer.Visibility = Visibility.Collapsed;
            dialogLayer.Children.Clear();
            tcs?.TrySetResult(result);
        }

        class Disposer : IDisposable
        {
            readonly Action a; bool done;
            public Disposer(Action a) { this.a = a; }
            public void Dispose() { if (!done) { done = true; a(); } }
        }

        public IDisposable ShowBusy(string text)
        {
            if (dialogTcs != null) CloseDialog(-1);
            var sp = new StackPanel();
            var flake = Art.Flake(34, 0.9, Th.Ice);
            flake.HorizontalAlignment = HorizontalAlignment.Center;
            flake.RenderTransformOrigin = new Point(0.5, 0.5);
            var rt = new RotateTransform();
            flake.RenderTransform = rt;
            rt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(3)) { RepeatBehavior = RepeatBehavior.Forever });
            sp.Children.Add(flake);
            var tb = Th.Txt(text, 15, Th.Text, FontWeights.SemiBold);
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.Margin = new Thickness(0, 12, 0, 14);
            sp.Children.Add(tb);
            sp.Children.Add(new Shimmer(4));
            ShowCard(sp, 360);
            return new Disposer(() => { dialogLayer.Visibility = Visibility.Collapsed; dialogLayer.Children.Clear(); });
        }

        public void ShowToast(string msg, bool ok)
        {
            var g = new StackPanel { Orientation = Orientation.Horizontal };
            g.Children.Add(Th.IconBubble(ok ? "" : "", ok ? Th.Green : Th.Gold, ok ? Th.GreenSoft : Th.GoldSoft, 28, 12));
            var t = Th.Txt(msg, 13, Th.Text);
            t.Margin = new Thickness(12, 0, 4, 0);
            t.MaxWidth = 420;
            g.Children.Add(t);
            var b = new Border
            {
                Background = Th.Br("#18233D"), BorderBrush = Th.Line2, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 10, 18, 10), Margin = new Thickness(0, 8, 0, 0),
                Effect = Th.Shadow(24, 0.5), Child = g, HorizontalAlignment = HorizontalAlignment.Right
            };
            var tt = new TranslateTransform(0, 16);
            b.RenderTransform = tt;
            toasts.Children.Add(b);
            b.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3.8) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
                fade.Completed += (s2, e2) => toasts.Children.Remove(b);
                b.BeginAnimation(OpacityProperty, fade);
            };
            timer.Start();
        }
    }
}
