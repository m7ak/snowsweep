using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SnowSweep
{
    class StartupPage : PageBase
    {
        readonly StackPanel list = new StackPanel();
        readonly TextBlock summary = Th.Txt("", 13, Th.Text2);
        List<StartupItem> items = new List<StartupItem>();
        bool loaded;

        public StartupPage()
        {
            var sp = new StackPanel { Margin = PagePad };
            var refresh = new Btn("Reîmprospătează", "", BtnKind.Ghost);
            refresh.Click += Load;
            sp.Children.Add(Header("Pornire Windows", "Programele care pornesc odată cu Windows. Mai puține = PC care pornește mai repede.", refresh));

            var info = new Grid();
            info.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            info.ColumnDefinitions.Add(new ColumnDefinition());
            info.Children.Add(Th.IconBubble("", Th.Green, Th.GreenSoft, 40, 16));
            var it = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            it.Children.Add(summary);
            it.Children.Add(Th.Txt("Dezactivarea nu șterge programul — doar nu mai pornește singur. O poți reactiva oricând.", 12, Th.Text3));
            Grid.SetColumn(it, 1);
            info.Children.Add(it);
            var ic = Th.Card(info, 18);
            ic.Margin = new Thickness(0, 0, 0, 16);
            sp.Children.Add(ic);
            sp.Children.Add(list);
            Children.Add(Scroll(sp));
        }

        public override void OnShow() { if (!loaded) Load(); }

        async void Load()
        {
            loaded = true;
            summary.Text = "Se încarcă…";
            items = await Task.Run(() =>
            {
                var l = Startup.Load();
                foreach (var i in l) { var exe = Startup.TargetExe(i); if (exe != null) i.Icon = Apps.IconFromFile(exe); }
                return l;
            });
            Render();
        }

        void UpdateSummary()
        {
            int on = items.Count(i => i.Enabled);
            summary.Text = Fmt.Plural(on, "program pornește", "programe pornesc") + " automat  ·  " + Fmt.Plural(items.Count - on, "dezactivat", "dezactivate");
            summary.FontWeight = FontWeights.SemiBold;
            summary.Foreground = Th.Text;
        }

        void Render()
        {
            UpdateSummary();
            list.Children.Clear();
            if (items.Count == 0)
            {
                list.Children.Add(Th.Txt("Nu am găsit programe la pornire.", 13, Th.Text3));
                return;
            }
            foreach (var i in items) list.Children.Add(Row(i));
        }

        UIElement Row(StartupItem it)
        {
            var g = new Grid { Height = 50 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

            UIElement icon;
            if (it.Icon != null) icon = new Image { Source = it.Icon, Width = 26, Height = 26, HorizontalAlignment = HorizontalAlignment.Left };
            else icon = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(9), Background = Th.Br("#1C2846"), HorizontalAlignment = HorizontalAlignment.Left, Child = Th.Icon("", 14, Th.Ice) };
            g.Children.Add(icon);

            var nm = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            nm.Children.Add(Th.Txt(it.Name, 14, it.Enabled ? Th.Text : Th.Text2, FontWeights.SemiBold));
            nm.Children.Add(Th.Txt(it.Command, 11.5, Th.Text3));
            nm.ToolTip = it.Command;
            Grid.SetColumn(nm, 1);
            g.Children.Add(nm);

            var src = new Border { CornerRadius = new CornerRadius(8), Background = Th.Br("#17223B"), Padding = new Thickness(10, 3, 10, 3), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Child = Th.Txt(it.Source, 11.5, Th.Text2) };
            Grid.SetColumn(src, 2);
            g.Children.Add(src);

            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var state = Th.Txt(it.Enabled ? "Activ" : "Oprit", 12, it.Enabled ? Th.Green : Th.Text3, FontWeights.SemiBold);
            state.Margin = new Thickness(0, 0, 10, 0);
            state.Width = 40;
            state.TextAlignment = TextAlignment.Right;
            right.Children.Add(state);
            var tg = new Toggle(it.Enabled);
            tg.Changed += on =>
            {
                if (Startup.SetEnabled(it, on))
                {
                    state.Text = on ? "Activ" : "Oprit";
                    state.Foreground = on ? Th.Green : Th.Text3;
                    UpdateSummary();
                    Ui.Toast(it.Name + (on ? " va porni cu Windows." : " nu mai pornește cu Windows."));
                }
                else
                {
                    tg.IsOn = !on;
                    Ui.Toast("Nu am putut modifica " + it.Name + ".", false);
                }
            };
            right.Children.Add(tg);
            Grid.SetColumn(right, 3);
            g.Children.Add(right);

            var row = Th.Card(g, 0);
            row.Padding = new Thickness(16, 4, 16, 4);
            row.Margin = new Thickness(0, 0, 0, 8);
            row.CornerRadius = new CornerRadius(12);
            return row;
        }
    }
}
