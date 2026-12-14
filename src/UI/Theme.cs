using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace SnowSweep
{
    static class Th
    {
        public static Color Col(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        public static SolidColorBrush Br(string hex) { var b = new SolidColorBrush(Col(hex)); b.Freeze(); return b; }

        public static readonly Brush
            Bg = Br("#0B1120"), Side = Br("#080D19"), CardBg = Br("#111A2E"), CardHi = Br("#16213A"), CardLo = Br("#0E1628"),
            Line = Br("#1C2742"), Line2 = Br("#2A3A5E"),
            Text = Br("#EEF2FA"), Text2 = Br("#98A3BC"), Text3 = Br("#5F6C89"),
            Red = Br("#E5484D"), RedHi = Br("#F0646A"), RedLo = Br("#C63B40"), RedSoft = Br("#26E5484D"),
            Green = Br("#2FB37A"), GreenSoft = Br("#222FB37A"),
            Gold = Br("#F4C152"), GoldSoft = Br("#22F4C152"),
            Ice = Br("#8CCBFF"), IceSoft = Br("#1A8CCBFF"),
            Hover = Br("#12FFFFFF"), Press = Br("#08FFFFFF"), Clear = Brushes.Transparent;

        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static readonly FontFamily Symbol = new FontFamily("Segoe UI Symbol, Segoe UI");

        public static Brush IceGradient = Grad("#5AA2FF", "#9BE3FF");
        public static Brush GoldGradient = Grad("#F59E42", "#F4D35E");
        public static Brush RedGradient = Grad("#D93A4A", "#F27A6B");
        public static Brush GreenGradient = Grad("#1F9D6A", "#5BD69C");

        public static LinearGradientBrush Grad(string a, string b, double angle = 0)
        {
            var g = new LinearGradientBrush(Col(a), Col(b), angle);
            g.Freeze();
            return g;
        }

        public static Brush ForUsage(double v) => v >= 0.9 ? RedGradient : v >= 0.75 ? GoldGradient : IceGradient;
        public static Brush SolidForUsage(double v) => v >= 0.9 ? Red : v >= 0.75 ? Gold : Ice;

        public static TextBlock Txt(string s, double size = 13, Brush fg = null, FontWeight? w = null, FontFamily ff = null)
            => new TextBlock
            {
                Text = s, FontSize = size, Foreground = fg ?? Text, FontWeight = w ?? FontWeights.Normal,
                FontFamily = ff ?? Font, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            };

        public static TextBlock Para(string s, double size = 13, Brush fg = null)
            => new TextBlock { Text = s, FontSize = size, Foreground = fg ?? Text2, FontFamily = Font, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.45 };

        public static TextBlock Icon(string glyph, double size = 16, Brush fg = null)
            => new TextBlock
            {
                Text = glyph, FontFamily = Icons, FontSize = size, Foreground = fg ?? Text2,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };

        public static Border Card(UIElement child, double pad = 20) => new Border
        {
            Background = Th.CardBg, BorderBrush = Line, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(pad), Child = child
        };

        public static Border IconBubble(string glyph, Brush fg, Brush bg, double size = 40, double iconSize = 17) => new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = bg,
            Child = Icon(glyph, iconSize, fg), VerticalAlignment = VerticalAlignment.Center
        };

        public static DropShadowEffect Shadow(double blur = 30, double opacity = 0.45) =>
            new DropShadowEffect { BlurRadius = blur, ShadowDepth = 6, Direction = 270, Opacity = opacity, Color = Colors.Black };

        /// <summary>Thin scrollbar style (loaded from XAML at startup; falls back to the default if it fails).</summary>
        public static void Install(Application app)
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
  <Setter Property='Width' Value='10'/>
  <Setter Property='MinWidth' Value='10'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type ScrollBar}'>
        <Grid Background='Transparent'>
          <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='{TemplateBinding Orientation}' Margin='2,4,2,4'>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Border x:Name='b' CornerRadius='3' Background='#30FFFFFF'/>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='b' Property='Background' Value='#60FFFFFF'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            try
            {
                var style = (Style)XamlReader.Parse(xaml);
                app.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = style;
            }
            catch (Exception ex) { Log.Write("scrollbar style: " + ex.Message); }

            try
            {
                var tip = new Style(typeof(ToolTip));
                tip.Setters.Add(new Setter(Control.BackgroundProperty, Br("#1B2540")));
                tip.Setters.Add(new Setter(Control.ForegroundProperty, Text));
                tip.Setters.Add(new Setter(Control.BorderBrushProperty, Line2));
                tip.Setters.Add(new Setter(Control.FontFamilyProperty, Font));
                tip.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 4, 8, 4)));
                app.Resources[typeof(ToolTip)] = tip;
            }
            catch { }
        }
    }

    static class Log
    {
        static readonly object l = new object();
        public static string Dir => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SnowSweep");

        public static void Write(string s)
        {
            try
            {
                lock (l)
                {
                    System.IO.Directory.CreateDirectory(Dir);
                    System.IO.File.AppendAllText(System.IO.Path.Combine(Dir, "log.txt"), DateTime.Now.ToString("s") + "  " + s + Environment.NewLine);
                }
            }
            catch { }
        }
    }

    static class Settings
    {
        static string FilePath => System.IO.Path.Combine(Log.Dir, "settings.ini");
        public static bool Snow = true;
        public static string Lang = "en";

        public static void Load()
        {
            try
            {
                if (!System.IO.File.Exists(FilePath)) return;
                foreach (var line in System.IO.File.ReadAllLines(FilePath))
                {
                    if (line.StartsWith("snow=")) Snow = line.Substring(5).Trim() != "0";
                    if (line.StartsWith("lang=")) Lang = line.Substring(5).Trim() == "ro" ? "ro" : "en";
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Log.Dir);
                System.IO.File.WriteAllText(FilePath, "snow=" + (Snow ? "1" : "0") + Environment.NewLine + "lang=" + Lang + Environment.NewLine);
            }
            catch { }
        }
    }

    /// <summary>Translations: English by default, Romanian optional.</summary>
    static class L
    {
        public static bool Ro => Settings.Lang == "ro";
        public static string T(string en, string ro) => Ro ? ro : en;
    }
}
