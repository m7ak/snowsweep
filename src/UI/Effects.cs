using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace SnowSweep
{
    /// <summary>Ninsoare desenata direct (un singur element, foarte usor pentru procesor).</summary>
    class SnowLayer : FrameworkElement
    {
        class Flake { public double X, Y, R, Speed, Phase, Sway, Layer; }

        readonly List<Flake> flakes = new List<Flake>();
        readonly Random rnd = new Random();
        readonly Brush[] brushes;
        TimeSpan last = TimeSpan.Zero;
        double time;
        bool running;

        public SnowLayer()
        {
            IsHitTestVisible = false;
            brushes = new Brush[3];
            brushes[0] = Th.Br("#40FFFFFF");
            brushes[1] = Th.Br("#80FFFFFF");
            var near = new RadialGradientBrush(Th.Col("#E6FFFFFF"), Th.Col("#00FFFFFF")) { GradientOrigin = new Point(0.5, 0.5) };
            near.GradientStops[0].Offset = 0.35;
            near.Freeze();
            brushes[2] = near;
            SizeChanged += (s, e) => Populate();
            IsVisibleChanged += (s, e) => { if (IsVisible) Start(); else Stop(); };
        }

        public void Start()
        {
            if (running || !IsVisible) return;
            running = true;
            last = TimeSpan.Zero;
            CompositionTarget.Rendering += OnFrame;
        }

        public void Stop()
        {
            if (!running) return;
            running = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        Flake NewFlake(bool anywhere)
        {
            double layer = rnd.NextDouble();
            int l = layer < 0.55 ? 0 : layer < 0.88 ? 1 : 2;
            return new Flake
            {
                Layer = l,
                X = rnd.NextDouble() * Math.Max(1, ActualWidth),
                Y = anywhere ? rnd.NextDouble() * ActualHeight : -10 - rnd.NextDouble() * 40,
                R = l == 0 ? 0.8 + rnd.NextDouble() * 0.7 : l == 1 ? 1.4 + rnd.NextDouble() * 0.9 : 2.6 + rnd.NextDouble() * 1.8,
                Speed = l == 0 ? 16 + rnd.NextDouble() * 14 : l == 1 ? 30 + rnd.NextDouble() * 20 : 55 + rnd.NextDouble() * 30,
                Phase = rnd.NextDouble() * Math.PI * 2,
                Sway = 6 + rnd.NextDouble() * 18,
            };
        }

        void Populate()
        {
            int target = (int)Math.Min(240, ActualWidth * ActualHeight / 7000);
            while (flakes.Count < target) flakes.Add(NewFlake(true));
            if (flakes.Count > target) flakes.RemoveRange(target, flakes.Count - target);
        }

        void OnFrame(object sender, EventArgs e)
        {
            var rt = ((RenderingEventArgs)e).RenderingTime;
            if (rt == last) return;
            double dt = last == TimeSpan.Zero ? 0.016 : Math.Min(0.05, (rt - last).TotalSeconds);
            last = rt;
            time += dt;
            double wind = Math.Sin(time * 0.15) * 14 + Math.Sin(time * 0.43) * 5;
            double h = ActualHeight, w = ActualWidth;
            for (int i = 0; i < flakes.Count; i++)
            {
                var f = flakes[i];
                f.Y += f.Speed * dt;
                f.X += (wind * (0.4 + f.Layer * 0.35) + Math.Cos(time * 0.9 + f.Phase) * f.Sway * 0.35) * dt;
                if (f.Y > h + 10) flakes[i] = NewFlake(false);
                else if (f.X > w + 10) f.X = -8;
                else if (f.X < -10) f.X = w + 8;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            foreach (var f in flakes)
            {
                int l = (int)f.Layer;
                double r = l == 2 ? f.R * 1.6 : f.R;
                dc.DrawEllipse(brushes[l], null, new Point(f.X, f.Y), r, r);
            }
        }
    }

    /// <summary>Instalatie de Craciun cu becuri care sclipesc.</summary>
    class LightsLayer : FrameworkElement
    {
        static readonly Color[] Colors = { Th.Col("#FF5A5F"), Th.Col("#F4C152"), Th.Col("#3DDC97"), Th.Col("#6CB8FF"), Th.Col("#FF8BD1") };
        readonly Pen wire = new Pen(Th.Br("#3A4A6B"), 1.4);
        readonly Pen cap = new Pen(Th.Br("#556484"), 2.2);
        readonly Random rnd = new Random(7);
        readonly List<(double speed, double phase)> bulbs = new List<(double, double)>();
        StreamGeometry wireGeo;
        System.Windows.Threading.DispatcherTimer timer;
        double t;
        const double Spacing = 44;

        public LightsLayer()
        {
            IsHitTestVisible = false;
            Height = 34;
            SizeChanged += (s, e) => BuildWire();
            timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
            timer.Tick += (s, e) => { t += 0.06; InvalidateVisual(); };
            IsVisibleChanged += (s, e) => { if (IsVisible) timer.Start(); else timer.Stop(); };
        }

        double WireY(double x) => 3 + 9 * Math.Abs(Math.Sin(Math.PI * x / (Spacing * 2)));

        void BuildWire()
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, WireY(0)), false, false);
                for (double x = 3; x <= ActualWidth; x += 3) c.LineTo(new Point(x, WireY(x)), true, true);
            }
            g.Freeze();
            wireGeo = g;
            int n = (int)(ActualWidth / Spacing) + 1;
            while (bulbs.Count < n) bulbs.Add((1.2 + rnd.NextDouble() * 2.2, rnd.NextDouble() * Math.PI * 2));
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (wireGeo == null) return;
            dc.DrawGeometry(null, wire, wireGeo);
            int i = 0;
            for (double x = Spacing / 2; x < ActualWidth - 6; x += Spacing, i++)
            {
                if (i >= bulbs.Count) break;
                var (speed, phase) = bulbs[i];
                double glow = 0.55 + 0.45 * Math.Sin(t * speed + phase);
                var col = Colors[i % Colors.Length];
                double y = WireY(x);
                var center = new Point(x, y + 9);
                var halo = new RadialGradientBrush(Color.FromArgb((byte)(110 * glow), col.R, col.G, col.B), Color.FromArgb(0, col.R, col.G, col.B));
                dc.DrawEllipse(halo, null, center, 13, 13);
                dc.DrawLine(cap, new Point(x, y + 1), new Point(x, y + 4));
                var bulb = new SolidColorBrush(Color.FromArgb((byte)(150 + 105 * glow), col.R, col.G, col.B));
                dc.DrawEllipse(bulb, null, center, 3.6, 5.2);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(120 * glow), 255, 255, 255)), null, new Point(x - 1.1, y + 7.5), 1, 1.6);
            }
        }
    }
}
