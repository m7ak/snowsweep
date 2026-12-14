using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace SnowSweep
{
    enum BtnKind { Primary, Secondary, Ghost, Danger, Success }

    static class Interact
    {
        /// <summary>Face un Border clicabil, cu hover. Click-ul e declansat la eliberarea mouse-ului peste element.</summary>
        public static T Clickable<T>(T b, Action click, Brush normal = null, Brush hover = null, Brush press = null) where T : Border
        {
            normal = normal ?? Th.Clear;
            hover = hover ?? Th.Hover;
            press = press ?? Th.Press;
            b.Background = normal;
            b.Cursor = Cursors.Hand;
            b.MouseEnter += (s, e) => { if (!b.IsMouseCaptured) b.Background = hover; };
            b.MouseLeave += (s, e) => { if (!b.IsMouseCaptured) b.Background = normal; };
            b.MouseLeftButtonDown += (s, e) => { b.CaptureMouse(); b.Background = press; e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                if (!b.IsMouseCaptured) return;
                b.ReleaseMouseCapture();
                bool inside = b.IsMouseOver;
                b.Background = inside ? hover : normal;
                e.Handled = true;
                if (inside) click?.Invoke();
            };
            b.LostMouseCapture += (s, e) => b.Background = b.IsMouseOver ? hover : normal;
            return b;
        }
    }

    class Btn : Border
    {
        public event Action Click;
        readonly TextBlock label, icon;
        Brush bg, bgHover, bgPress;

        public Btn(string text, string glyph = null, BtnKind kind = BtnKind.Secondary, double height = 38)
        {
            Height = height;
            CornerRadius = new CornerRadius(height / 3.4);
            Padding = new Thickness(text == null ? 0 : 16, 0, text == null ? 0 : 16, 0);
            if (text == null) Width = height;
            Brush fg;
            switch (kind)
            {
                case BtnKind.Primary: bg = Th.Red; bgHover = Th.RedHi; bgPress = Th.RedLo; fg = Brushes.White; break;
                case BtnKind.Success: bg = Th.Br("#24A46D"); bgHover = Th.Br("#2FBA7E"); bgPress = Th.Br("#1E8C5D"); fg = Brushes.White; break;
                case BtnKind.Ghost: bg = Th.Clear; bgHover = Th.Hover; bgPress = Th.Press; fg = Th.Text2; break;
                case BtnKind.Danger: bg = Th.Clear; bgHover = Th.RedSoft; bgPress = Th.Br("#18E5484D"); fg = Th.Text2; break;
                default:
                    bg = Th.Br("#18223B"); bgHover = Th.Br("#202C4A"); bgPress = Th.Br("#151E34"); fg = Th.Text;
                    BorderBrush = Th.Line2; BorderThickness = new Thickness(1);
                    break;
            }
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (glyph != null)
            {
                icon = Th.Icon(glyph, text == null ? 15 : 14, fg);
                if (text != null) icon.Margin = new Thickness(0, 0, 8, 0);
                sp.Children.Add(icon);
            }
            if (text != null)
            {
                label = Th.Txt(text, 13, fg, FontWeights.SemiBold);
                sp.Children.Add(label);
            }
            Child = sp;
            Interact.Clickable(this, () => Click?.Invoke(), bg, bgHover, bgPress);
            if (kind == BtnKind.Danger && icon != null)
            {
                MouseEnter += (s, e) => icon.Foreground = Th.Red;
                MouseLeave += (s, e) => icon.Foreground = fg;
            }
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.4;
        }

        public string Text { get => label?.Text; set { if (label != null) label.Text = value; } }
        public string Glyph { set { if (icon != null) icon.Text = value; } }

        public Btn Tip(string t) { ToolTip = t; return this; }
    }

    /// <summary>Bara de progres simpla, bazata pe coloane "star".</summary>
    class Bar : Grid
    {
        readonly ColumnDefinition c0, c1;
        readonly Border fill;

        public Bar(double height = 6, Brush fillBrush = null, Brush track = null)
        {
            Height = height;
            VerticalAlignment = VerticalAlignment.Center;
            c0 = new ColumnDefinition { Width = new GridLength(0, GridUnitType.Star) };
            c1 = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            ColumnDefinitions.Add(c0);
            ColumnDefinitions.Add(c1);
            var tr = new Border { Background = track ?? Th.Br("#1A2440"), CornerRadius = new CornerRadius(height / 2) };
            SetColumnSpan(tr, 2);
            Children.Add(tr);
            fill = new Border { Background = fillBrush ?? Th.IceGradient, CornerRadius = new CornerRadius(height / 2) };
            Children.Add(fill);
        }

        public double Value
        {
            set
            {
                var v = double.IsNaN(value) ? 0 : Math.Max(0, Math.Min(1, value));
                c0.Width = new GridLength(v, GridUnitType.Star);
                c1.Width = new GridLength(1 - v, GridUnitType.Star);
            }
        }

        public Brush Fill { set => fill.Background = value; }
    }

    /// <summary>Bara de progres nedeterminata (o stralucire care aluneca).</summary>
    class Shimmer : Grid
    {
        readonly TranslateTransform tt = new TranslateTransform();

        public Shimmer(double height = 4)
        {
            Height = height;
            ClipToBounds = true;
            Children.Add(new Border { Background = Th.Br("#1A2440"), CornerRadius = new CornerRadius(height / 2) });
            var glow = new Border
            {
                Width = 160, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(height / 2),
                RenderTransform = tt,
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Th.Col("#008CCBFF"), 0), new GradientStop(Th.Col("#FF8CCBFF"), 0.5), new GradientStop(Th.Col("#008CCBFF"), 1)
                }, 0)
            };
            Children.Add(glow);
            SizeChanged += (s, e) => Restart();
            IsVisibleChanged += (s, e) => Restart();
        }

        void Restart()
        {
            if (!IsVisible || ActualWidth <= 0) { tt.BeginAnimation(TranslateTransform.XProperty, null); return; }
            tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-160, ActualWidth, TimeSpan.FromSeconds(1.3))
            {
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            });
        }
    }

    /// <summary>Indicator circular (inel) cu animatie.</summary>
    class Ring : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register("Value", typeof(double), typeof(Ring),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public double Thickness = 9;
        public Brush Track = Th.Br("#1A2440");
        public Brush Fill = Th.Ice;

        public void AnimateTo(double v)
        {
            BeginAnimation(ValueProperty, new DoubleAnimation(Math.Max(0, Math.Min(1, v)), TimeSpan.FromMilliseconds(900))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        protected override void OnRender(DrawingContext dc)
        {
            double s = Math.Min(ActualWidth, ActualHeight);
            if (s <= Thickness) return;
            var c = new Point(ActualWidth / 2, ActualHeight / 2);
            double r = (s - Thickness) / 2;
            dc.DrawEllipse(null, new Pen(Track, Thickness), c, r, r);
            double v = Math.Max(0, Math.Min(0.9999, Value));
            if (v < 0.002) return;
            Point P(double deg) => new Point(c.X + r * Math.Cos(deg * Math.PI / 180), c.Y + r * Math.Sin(deg * Math.PI / 180));
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(P(-90), false, false);
                ctx.ArcTo(P(-90 + 360 * v), new Size(r, r), 0, v > 0.5, SweepDirection.Clockwise, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, new Pen(Fill, Thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
        }
    }

    class Check : Border
    {
        bool on;
        readonly TextBlock mark;
        public event Action<bool> Changed;

        public Check(bool isChecked)
        {
            Width = Height = 20;
            CornerRadius = new CornerRadius(6);
            BorderThickness = new Thickness(1.5);
            Cursor = Cursors.Hand;
            mark = Th.Icon("", 11, Brushes.White);
            mark.FontWeight = FontWeights.Bold;
            Child = mark;
            on = isChecked;
            Update();
            MouseLeftButtonUp += (s, e) => { Toggle(); e.Handled = true; };
        }

        public void Toggle() { IsChecked = !on; Changed?.Invoke(on); }

        public bool IsChecked { get => on; set { on = value; Update(); } }

        void Update()
        {
            Background = on ? Th.Red : Th.Clear;
            BorderBrush = on ? Th.Red : Th.Line2;
            mark.Visibility = on ? Visibility.Visible : Visibility.Hidden;
        }
    }

    class Toggle : Border
    {
        bool on;
        readonly Border knob;
        readonly TranslateTransform tt = new TranslateTransform();
        public event Action<bool> Changed;

        public Toggle(bool isOn)
        {
            Width = 42; Height = 24;
            CornerRadius = new CornerRadius(12);
            Cursor = Cursors.Hand;
            knob = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 0, 0, 0), RenderTransform = tt
            };
            Child = knob;
            on = isOn;
            Apply(false);
            MouseLeftButtonUp += (s, e) => { on = !on; Apply(true); Changed?.Invoke(on); e.Handled = true; };
        }

        public bool IsOn { get => on; set { on = value; Apply(true); } }

        void Apply(bool anim)
        {
            Background = on ? Th.Green : Th.Line2;
            double x = on ? 18 : 0;
            if (anim) tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase() });
            else { tt.BeginAnimation(TranslateTransform.XProperty, null); tt.X = x; }
        }
    }

    class Segmented : Border
    {
        readonly List<Border> items = new List<Border>();
        public int Selected { get; private set; }
        public event Action<int> Changed;

        public Segmented(params string[] labels)
        {
            Background = Th.CardLo;
            BorderBrush = Th.Line;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(3);
            HorizontalAlignment = HorizontalAlignment.Left;
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6, 14, 6), Child = Th.Txt(labels[i], 12.5, Th.Text2, FontWeights.SemiBold) };
                b.Cursor = Cursors.Hand;
                b.MouseLeftButtonUp += (s, e) => { Select(idx); Changed?.Invoke(idx); };
                items.Add(b);
                sp.Children.Add(b);
            }
            Child = sp;
            Select(0);
        }

        public void Select(int i)
        {
            Selected = i;
            for (int k = 0; k < items.Count; k++)
            {
                items[k].Background = k == i ? Th.Br("#22304F") : Th.Clear;
                ((TextBlock)items[k].Child).Foreground = k == i ? Th.Text : Th.Text2;
            }
        }
    }

    class SearchBox : Border
    {
        public readonly TextBox Box;
        public event Action<string> TextChanged;

        public SearchBox(string placeholder, double width = 240)
        {
            Width = width; Height = 38;
            Background = Th.CardLo;
            BorderBrush = Th.Line2;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(11);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(Th.Icon("", 13, Th.Text3));
            var ph = Th.Txt(placeholder, 13, Th.Text3);
            ph.IsHitTestVisible = false;
            Grid.SetColumn(ph, 1);
            Box = new TextBox
            {
                Background = Th.Clear, BorderThickness = new Thickness(0), Foreground = Th.Text, CaretBrush = Th.Text,
                FontFamily = Th.Font, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-2, 0, 10, 0),
                SelectionBrush = Th.Ice
            };
            Grid.SetColumn(Box, 1);
            Box.TextChanged += (s, e) =>
            {
                ph.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                TextChanged?.Invoke(Box.Text);
            };
            Box.GotKeyboardFocus += (s, e) => BorderBrush = Th.Ice;
            Box.LostKeyboardFocus += (s, e) => BorderBrush = Th.Line2;
            g.Children.Add(ph);
            g.Children.Add(Box);
            Child = g;
        }
    }

    static class Art
    {
        /// <summary>Un brad stilizat, cu steluta si globulete.</summary>
        public static Canvas Tree(double scale = 1, bool ornaments = true)
        {
            var c = new Canvas { Width = 28 * scale, Height = 36 * scale };
            var body = new Path
            {
                Data = Geometry.Parse("M14,4 L21,13 L17.5,13 L24,21.5 L19.5,21.5 L27,31 L1,31 L8.5,21.5 L4,21.5 L10.5,13 L7,13 Z"),
                Fill = new LinearGradientBrush(Th.Col("#3CCB8A"), Th.Col("#16784F"), 90),
                Stretch = Stretch.None,
                RenderTransform = new ScaleTransform(scale, scale)
            };
            c.Children.Add(body);
            var trunk = new Rectangle { Width = 5 * scale, Height = 4 * scale, Fill = Th.Br("#8A5A3C"), RadiusX = 1, RadiusY = 1 };
            Canvas.SetLeft(trunk, 11.5 * scale); Canvas.SetTop(trunk, 31 * scale);
            c.Children.Add(trunk);
            if (ornaments)
            {
                void Dot(double x, double y, string col)
                {
                    var e = new Ellipse { Width = 2.8 * scale, Height = 2.8 * scale, Fill = Th.Br(col) };
                    Canvas.SetLeft(e, x * scale); Canvas.SetTop(e, y * scale);
                    c.Children.Add(e);
                }
                Dot(12, 15, "#E5484D"); Dot(16, 23, "#F4C152"); Dot(8.5, 25, "#8CCBFF"); Dot(18.5, 27, "#E5484D"); Dot(13, 9.5, "#F4C152");
            }
            var star = new TextBlock { Text = "★", FontFamily = Th.Symbol, FontSize = 10 * scale, Foreground = Th.Gold };
            Canvas.SetLeft(star, 9.4 * scale); Canvas.SetTop(star, -5.5 * scale);
            c.Children.Add(star);
            return c;
        }

        public static TextBlock Flake(double size, double opacity, Brush fg = null) =>
            new TextBlock { Text = "❄", FontFamily = Th.Symbol, FontSize = size, Foreground = fg ?? Brushes.White, Opacity = opacity };
    }
}
