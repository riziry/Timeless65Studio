using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace T65
{
    /// <summary>
    /// "Lighting" page: an animated preview of the backlight effect, the effects in groups, brightness and speed
    /// (VIA channel 3), and the keyboard's own lighting keys. The colour can only be changed on the keyboard (Fn + ]).
    /// </summary>
    public class LightPage : Grid
    {
        // order = effect id (from the keyboard's VIA definition)
        static readonly string[] Effects =
        {
            "Off", "Wave", "Colour cloud", "Vortex", "Mixed colours", "Breathing", "Solid", "Fade after typing", "Ripple",
            "Laser", "Starry", "Flowers", "Traverse", "Wave bar", "Meteor", "Rain", "Scan", "Colour on press", "Centre spread"
        };
        static readonly string[] EffectGlyphs =
        {
            "", "", "", "", "", "", "", "", "",
            "", "", "", "", "", "", "", "", "", ""
        };
        static readonly int[][] Groups = { new[] { 6, 5 }, new[] { 7, 8, 17 }, new[] { 1, 13, 16, 9, 12, 3, 18, 11, 14, 15, 10, 2, 4 } };
        static readonly string[] GroupNames = { "Steady", "Reacts to typing", "Moving" };
        /// <summary>Effects that show many colours (the others use the keyboard's one colour).</summary>
        static readonly int[] Multi = { 2, 4, 17 };
        static readonly string[] SpeedNames = { "Slowest", "Slow", "Medium", "Fast", "Fastest" };

        readonly Action<string> toast;
        int brightness, effect, speed;
        bool loaded, busy, dirty, polling;
        int preview = -1;                    // effect shown while the mouse is over its tile
        DateTime lastLocal;                  // last change made on this page
        readonly object sendLock = new object();
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        readonly DispatcherTimer pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };

        Border overlay;
        readonly Dictionary<int, Border> tiles = new Dictionary<int, Border>();
        Slide brightSlide, speedSlide;
        TextBlock brightText, speedText, fxTitle, fxSub;
        Switch onSw;
        StackPanel keysList;
        ScrollViewer scroll;

        public LightPage(Action<string> toast)
        {
            this.toast = toast;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(420) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            ColumnDefinitions.Add(new ColumnDefinition());

            var left = new StackPanel();
            left.Children.Add(BuildPreview());
            left.Children.Add(BuildLevelCard());
            Children.Add(left);

            var sp = new StackPanel();
            sp.Children.Add(BuildEffectCard());
            sp.Children.Add(BuildKeysCard());
            var sv = scroll = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(sv, 2);
            Children.Add(sv);

            var ov = K.T("Reading the backlight settings from your keyboard…", 14, K.Sub, FontWeights.Medium);
            ov.HorizontalAlignment = HorizontalAlignment.Center; ov.VerticalAlignment = VerticalAlignment.Center; ov.TextAlignment = TextAlignment.Center;
            overlay = new Border { Background = K.B(K.Bg, 0.85), Child = ov };
            Grid.SetColumnSpan(overlay, 3);
            Children.Add(overlay);

            saveTimer.Tick += (s, e) => { saveTimer.Stop(); SaveToKeyboard(); };
            pollTimer.Tick += (s, e) => Poll();
            anim.Tick += (s, e) => Frame();
            IsVisibleChanged += (s, e) =>
            {
                if (IsVisible) { anim.Start(); pollTimer.Start(); }
                else { anim.Stop(); pollTimer.Stop(); }
            };
            UpdateUi();
        }

        // ───────────── layout ─────────────

        UIElement BuildPreview()
        {
            var sp = new StackPanel();
            var head = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ht = new StackPanel();
            fxTitle = K.T("", 19, K.Text, FontWeights.SemiBold); fxTitle.TextWrapping = TextWrapping.NoWrap; fxTitle.TextTrimming = TextTrimming.CharacterEllipsis;
            fxSub = K.T("", 12.5, K.Sub); fxSub.Margin = new Thickness(0, 3, 0, 0);
            ht.Children.Add(fxTitle); ht.Children.Add(fxSub);
            head.Children.Add(ht);
            var sw = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 4, 0, 0) };
            var swl = K.T("Backlight", 12.5, K.Sub, FontWeights.Medium); swl.VerticalAlignment = VerticalAlignment.Center; swl.Margin = new Thickness(0, 0, 10, 0);
            sw.Children.Add(swl);
            onSw = new Switch(false);
            onSw.Changed += SetOn;
            sw.Children.Add(onSw);
            Grid.SetColumn(sw, 1); head.Children.Add(sw);
            sp.Children.Add(head);

            sp.Children.Add(BuildBoard());

            var note = K.T("A preview of how the effect moves. The keyboard lights up in its own colour, which you pick with Fn + ].", 12, K.Dim);
            note.Margin = new Thickness(2, 14, 2, 0);
            sp.Children.Add(note);
            return K.Card(null, null, sp);
        }

        UIElement BuildLevelCard()
        {
            var sp = new StackPanel();
            brightText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Brightness", brightText));
            brightSlide = new Slide(0, 9, 1, 5);
            brightSlide.Changed += (v, fin) => { brightness = (int)v; Send(Via.LBrightness, (byte)brightness); UpdateUi(); };
            sp.Children.Add(SliderRow("", brightSlide, ""));
            sp.Children.Add(K.Gap(16));
            speedText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Speed", speedText));
            speedSlide = new Slide(0, 4, 1, 2);
            speedSlide.Changed += (v, fin) => { speed = (int)v; Send(Via.LSpeed, (byte)speed); UpdateUi(); };
            sp.Children.Add(SliderRow("", speedSlide, ""));
            return K.Card(null, null, sp);
        }

        /// <summary>A slider with a small icon at each end.</summary>
        static UIElement SliderRow(string lowGlyph, Slide s, string highGlyph)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lo = K.Icon(lowGlyph, 14, K.Dim); lo.Margin = new Thickness(0, 0, 10, 0); g.Children.Add(lo);
            Grid.SetColumn(s, 1); g.Children.Add(s);
            var hi = K.Icon(highGlyph, 14, K.Dim); hi.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(hi, 2); g.Children.Add(hi);
            s.IsEnabledChanged += (a, e) => { lo.Opacity = hi.Opacity = s.IsEnabled ? 1 : 0.4; };
            return g;
        }

        UIElement BuildEffectCard()
        {
            var sp = new StackPanel();
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                var h = K.T(GroupNames[gi], 12.5, K.Sub, FontWeights.SemiBold); h.Margin = new Thickness(2, gi == 0 ? 0 : 10, 0, 8);
                sp.Children.Add(h);
                var grid = new UniformGrid { Columns = 3 };
                foreach (int id in Groups[gi]) { var t = Tile(id); tiles[id] = t; grid.Children.Add(t); }
                sp.Children.Add(grid);
            }
            return K.Card("Effect", "Point at one to preview it on the left. Click to use it.", sp);
        }

        Border Tile(int id)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(K.Icon(EffectGlyphs[id], 15, K.Accent));
            var t = K.T(Effects[id], 13.5, K.Text, FontWeights.SemiBold); t.Margin = new Thickness(9, 0, 0, 0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var ck = K.Icon("", 12, K.Accent); ck.Margin = new Thickness(6, 0, 0, 0); ck.Visibility = Visibility.Collapsed;
            Grid.SetColumn(ck, 2); g.Children.Add(ck);
            var bg = K.B(K.Bg);
            var b = new Border { Background = bg, BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 11, 10, 11), Margin = new Thickness(0, 0, 8, 8), Child = g, Cursor = Cursors.Hand, Tag = ck };
            b.MouseEnter += (s, e) => { K.Tint(bg, K.Card2, 120); preview = id; UpdateCaption(); };
            b.MouseLeave += (s, e) => { K.Tint(bg, K.Bg, 160); if (preview == id) { preview = -1; UpdateCaption(); } };
            b.MouseLeftButtonUp += (s, e) => { if (loaded) SetEffect(id); };
            return b;
        }

        UIElement BuildKeysCard()
        {
            keysList = new StackPanel();
            return K.Card("On the keyboard", "Hold Fn and press these. The colour can only be changed here, on the keyboard.", keysList);
        }

        /// <summary>The keyboard's own lighting keys, as they are on the Fn layer now (the manual's keys until it has been read).</summary>
        void FillKeys(int[] fnLayer)
        {
            keysList.Children.Clear();
            var rows = new[]
            {
                new { Codes = new[] { 0x7823, 0x7824 }, Title = "Next / previous colour", Glyph = "", Default = "]" },
                new { Codes = new[] { 0x7821, 0x7822 }, Title = "Next / previous effect", Glyph = "", Default = "\\" },
                new { Codes = new[] { 0x7827, 0x7828 }, Title = "Brighter / dimmer", Glyph = "", Default = "↑ / ↓" },
                new { Codes = new[] { 0x7829, 0x782A }, Title = "Faster / slower", Glyph = "", Default = "→ / ←" },
                new { Codes = new[] { 0x7F0A }, Title = "Effect direction", Glyph = "", Default = "[" },
                new { Codes = new[] { 0x7F0B }, Title = "Backlight and screen on / off", Glyph = "", Default = "Space" },
                new { Codes = new[] { 0x7820 }, Title = "Backlight on / off", Glyph = "", Default = (string)null },
            };
            foreach (var r in rows)
            {
                string keys;
                if (fnLayer == null) keys = r.Default;
                else
                {
                    var parts = r.Codes.Select(c => FnPage.LabelsFor(fnLayer, c)).Where(s => s != null).ToList();
                    keys = parts.Count == 0 ? null : string.Join(" / ", parts);
                }
                if (keys == null) continue;
                var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(118) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var ic = K.Icon(r.Glyph, 14, FnCatalog.ColorOf(FnCat.Lighting)); ic.HorizontalAlignment = HorizontalAlignment.Left;
                g.Children.Add(ic);
                var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                chips.Children.Add(Chip("Fn"));
                var plus = K.T("+", 12, K.Dim); plus.Margin = new Thickness(5, 0, 5, 0); plus.VerticalAlignment = VerticalAlignment.Center;
                chips.Children.Add(plus);
                chips.Children.Add(Chip(keys));
                Grid.SetColumn(chips, 1); g.Children.Add(chips);
                var t = K.T(r.Title, 13, K.Text, FontWeights.Medium); t.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(t, 2); g.Children.Add(t);
                keysList.Children.Add(g);
            }
        }

        static Border Chip(string text)
        {
            var t = K.T(text, 11.5, K.Sub, FontWeights.Medium); t.TextWrapping = TextWrapping.NoWrap; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            return new Border { MinWidth = 28, Height = 24, CornerRadius = new CornerRadius(6), Background = K.B(K.Card2), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(7, 0, 7, 0), Child = t };
        }

        // ───────────── the preview ─────────────

        const double U = 23.5, Gap = 2.5;
        static readonly Color Dark = K.C("#191B21"), Light = K.C("#DDE6FF");

        sealed class Cap { public SolidColorBrush Brush; public double X, Y; public double Level, Seed, Rate; }
        sealed class Hit { public int Key; public double X, Y, T, Hue; }

        readonly List<Cap> caps = new List<Cap>();
        readonly List<Hit> hits = new List<Hit>();
        readonly Random rnd = new Random(65);
        readonly DispatcherTimer anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        readonly DateTime t0 = DateTime.Now;
        double lastT, nextHit;
        Rectangle glow;

        UIElement BuildBoard()
        {
            var board = new Canvas { Width = 16 * U, Height = 5 * U };
            foreach (var k in FnPage.KeyBoxes())
            {
                var c = new Cap { Brush = K.B(Dark), X = k[0] + k[2] / 2, Y = k[1] + 0.5, Seed = rnd.NextDouble(), Rate = 0.5 + rnd.NextDouble() };
                var r = new Border { Width = k[2] * U - Gap, Height = U - Gap, CornerRadius = new CornerRadius(4), Background = c.Brush,
                    BorderBrush = K.B(K.C("#262931")), BorderThickness = new Thickness(0.8) };
                Canvas.SetLeft(r, k[0] * U); Canvas.SetTop(r, k[1] * U);
                board.Children.Add(r);
                caps.Add(c);
            }
            // the knob (top right) and the screen (right column), like the real keyboard
            var knob = new Ellipse { Width = U - Gap, Height = U - Gap, Fill = new RadialGradientBrush(K.C("#3C404A"), K.C("#121318")) { GradientOrigin = new Point(0.35, 0.3) }, Stroke = K.B(K.C("#2E323C")) };
            Canvas.SetLeft(knob, 15 * U); board.Children.Add(knob);
            var screen = new Border { Width = U - Gap, Height = 3 * U - Gap, CornerRadius = new CornerRadius(4), Background = K.B(K.C("#0B0C10")), BorderBrush = K.B(K.C("#2A2E38")), BorderThickness = new Thickness(0.8) };
            Canvas.SetLeft(screen, 15 * U); Canvas.SetTop(screen, U); board.Children.Add(screen);

            var bodyBrush = new LinearGradientBrush(K.C("#1D2028"), K.C("#15171C"), 90);
            var shell = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(9, 9, 9 - Gap, 9 - Gap), Background = bodyBrush, BorderBrush = K.B(K.C("#2E323C")), BorderThickness = new Thickness(1), Child = board };
            glow = new Rectangle { RadiusX = 16, RadiusY = 16, Margin = new Thickness(6), Fill = K.B(Light, 0), Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 34 } };
            var g = new Grid();
            g.Children.Add(glow); g.Children.Add(shell);
            return new Viewbox { Child = g, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
        }

        double SpeedFactor() { return speed > 4 ? 1 : new[] { 0.45, 0.7, 1.0, 1.4, 1.9 }[speed]; }

        void Frame()
        {
            double t = (DateTime.Now - t0).TotalSeconds, dt = Math.Min(0.1, t - lastT); lastT = t;
            int fx = preview >= 0 ? preview : effect;
            bool lit = fx != 0 && (preview >= 0 || brightness > 0);
            double level = preview >= 0 && brightness == 0 ? 0.75 : 0.22 + 0.78 * Math.Min(9, brightness) / 9.0;
            double sp = SpeedFactor();
            if (fx == 7 || fx == 8 || fx == 17 || fx == 11) Simulate(fx, t, sp);
            double sum = 0;
            for (int i = 0; i < caps.Count; i++)
            {
                var k = caps[i];
                Color c = Light;
                double a = lit ? Intensity(fx, i, k, t, dt, sp, ref c) : 0;
                a = Math.Max(0, Math.Min(1, a)) * level;
                k.Brush.Color = K.Mix(Dark, c, a);
                sum += a;
            }
            glow.Fill = K.B(Multi.Contains(fx) ? K.C("#B9A6FF") : Light, Math.Min(0.5, sum / caps.Count * 0.9));
        }

        /// <summary>Roughly how bright key i is at time t for an effect (0–1); c can be changed for many-colour effects.</summary>
        double Intensity(int fx, int i, Cap k, double t, double dt, double sp, ref Color c)
        {
            double x = k.X / 16, y = k.Y / 5;
            switch (fx)
            {
                case 1: return Wave(x * 1.3 - t * 0.45 * sp);                                                     // wave
                case 2: c = Rainbow(x * 0.45 + y * 0.3 - t * 0.07 * sp); return 0.9;                               // colour cloud
                case 3: return Wave(Math.Atan2(k.Y - 2.5, k.X - 8) / (2 * Math.PI) * 2 - t * 0.45 * sp);           // vortex
                case 4: c = Rainbow(k.Seed + t * 0.05 * sp); return 0.95;                                         // mixed colours
                case 5: return 0.08 + 0.92 * Wave(t * 0.32 * sp + 0.5);                                           // breathing
                case 6: return 1;                                                                                  // solid
                case 7: case 17:                                                                                   // fade after typing / colour on press
                {
                    k.Level *= Math.Exp(-dt * (fx == 7 ? 1.3 : 2.4) * sp);
                    foreach (var h in hits) if (h.Key == i && h.T > t - dt - 0.001) { k.Level = 1; if (fx == 17) k.Seed = h.Hue; }
                    if (fx == 17) c = Rainbow(k.Seed);
                    return k.Level;
                }
                case 8:                                                                                            // ripple: rings from each key press
                {
                    double best = 0;
                    foreach (var h in hits)
                    {
                        double age = t - h.T, d = Dist(k.X, k.Y, h.X, h.Y), r = age * 7 * sp;
                        best = Math.Max(best, Band(d, r, 1.1) * Math.Exp(-age * 1.3));
                        if (h.Key == i) best = Math.Max(best, Math.Exp(-age * 3));
                    }
                    return best;
                }
                case 9: return Band(x, Tri(t * 0.3 * sp), 0.035);                                                  // laser: a thin line going back and forth
                case 10: return Math.Pow(Math.Max(0, Math.Sin(2 * Math.PI * (t * k.Rate * 0.35 * sp + k.Seed))), 10);  // starry
                case 11:                                                                                           // flowers: blooms opening here and there
                {
                    double best = 0;
                    foreach (var h in hits) { double age = t - h.T, d = Dist(k.X, k.Y, h.X, h.Y), r = age * 4.5 * sp; best = Math.Max(best, (d < r ? 0.8 : Band(d, r, 1)) * Math.Exp(-age * 1.1)); }
                    return best;
                }
                case 12: return Band(y, Frac(t * 0.28 * sp) * 1.5 - 0.25, 0.2);                                   // traverse: a band from top to bottom
                case 13: { double hgt = 0.5 + 0.45 * Math.Sin(k.X * 0.9 + t * 2.1 * sp); return y > 1 - hgt ? 1 : 0.06; }  // wave bar
                case 14: { double head = Frac(t * 0.32 * sp + Math.Floor(k.Y) * 0.37) * 1.4 - 0.2; return x <= head ? Math.Exp(-(head - x) * 9) : 0; }  // meteor
                case 15: { double drop = Frac(t * 0.42 * sp + Hash(Math.Floor(k.X))) * 1.5 - 0.25; return Band(y, drop, 0.24); }  // rain
                case 16: return Band(x, Tri(t * 0.28 * sp), 0.13);                                                 // scan
                case 18: return Wave(Dist(k.X, k.Y, 8, 2.5) / 6.0 - t * 0.55 * sp);                               // centre spread
            }
            return 0;
        }

        /// <summary>Pretend key presses for the effects that react to typing (and the blooms of "Flowers").</summary>
        void Simulate(int fx, double t, double sp)
        {
            if (t >= nextHit)
            {
                int i = rnd.Next(caps.Count);
                hits.Add(new Hit { Key = i, X = caps[i].X, Y = caps[i].Y, T = t, Hue = rnd.NextDouble() });
                nextHit = t + (fx == 11 ? 0.9 / sp : 0.16 + rnd.NextDouble() * 0.42);
            }
            hits.RemoveAll(h => t - h.T > 3.5);
        }

        static double Wave(double v) { return 0.5 + 0.5 * Math.Cos(2 * Math.PI * v); }
        static double Frac(double v) { return v - Math.Floor(v); }
        static double Tri(double v) { return 1 - Math.Abs(2 * Frac(v) - 1); }
        static double Band(double v, double p, double w) { return Math.Max(0, 1 - Math.Abs(v - p) / w); }
        static double Dist(double ax, double ay, double bx, double by) { double dx = ax - bx, dy = ay - by; return Math.Sqrt(dx * dx + dy * dy); }
        static double Hash(double v) { return Frac(Math.Sin(v * 12.9898) * 43758.5453); }
        static Color Rainbow(double h) { return Hsv((int)(Frac(h) * 255), 190); }

        // ───────────── state ─────────────

        public void Shown()
        {
            if (loaded || busy) return;
            busy = true;
            overlay.BeginAnimation(UIElement.OpacityProperty, null);   // a finished fade would otherwise keep it hidden
            overlay.Visibility = Visibility.Visible; overlay.Opacity = 1; overlay.IsHitTestVisible = true;
            ((TextBlock)overlay.Child).Text = "Reading the backlight settings from your keyboard…";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int[] fnLayer = null;
                try
                {
                    lock (sendLock)
                        using (var v = Via.Open())
                        {
                            brightness = v.GetValue(Via.LightCh, Via.LBrightness, 1)[0];
                            effect = v.GetValue(Via.LightCh, Via.LEffect, 1)[0];
                            speed = v.GetValue(Via.LightCh, Via.LSpeed, 1)[0];
                            try { fnLayer = v.ReadLayer(1); } catch (Exception ex) { Store.Log("light fn keys: " + ex.Message); }
                        }
                    Store.Log(string.Format("light read: bright {0} effect {1} speed {2}", brightness, effect, speed));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("light read: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (err != null) { ((TextBlock)overlay.Child).Text = "Couldn't read the backlight: " + err + "\nConnect the keyboard with the USB cable, then open this page again."; return; }
                    loaded = true;
                    if (effect > 0 && effect < Effects.Length) { Store.Settings.Set("lightLast", effect); Store.Settings.Save(); }
                    K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false;
                    FillKeys(fnLayer);
                    UpdateUi();
                    // test hooks for screenshots: --shot … --light [--fx N] [--bottom]
                    var a = Environment.GetCommandLineArgs().ToList();
                    if (a.Contains("--shot"))
                    {
                        int ix = a.IndexOf("--fx"), n;
                        if (ix >= 0 && ix + 1 < a.Count && int.TryParse(a[ix + 1], out n)) { preview = n; UpdateCaption(); }
                        if (a.Contains("--bottom")) Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToEnd()), DispatcherPriority.Loaded);
                    }
                }));
            });
        }

        public void Invalidate() { if (busy) return; loaded = false; }

        /// <summary>Follows changes made on the keyboard itself (Fn + ↑, Fn + \ …) while the page is open.</summary>
        void Poll()
        {
            if (!loaded || busy || polling || dirty || (DateTime.Now - lastLocal).TotalSeconds < 2.5) return;
            lock (pending) if (sending) return;
            polling = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int b = -1, e = -1, s = -1;
                try
                {
                    lock (sendLock)
                        using (var v = Via.Open())
                        {
                            b = v.GetValue(Via.LightCh, Via.LBrightness, 1)[0];
                            e = v.GetValue(Via.LightCh, Via.LEffect, 1)[0];
                            s = v.GetValue(Via.LightCh, Via.LSpeed, 1)[0];
                        }
                }
                catch { }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    polling = false;
                    if (b < 0 || dirty || (DateTime.Now - lastLocal).TotalSeconds < 2.5) return;
                    if (b == brightness && e == effect && s == speed) return;
                    brightness = b; effect = e; speed = s;
                    if (effect > 0 && effect < Effects.Length) { Store.Settings.Set("lightLast", effect); Store.Settings.Save(); }
                    UpdateUi();
                }));
            });
        }

        void SetEffect(int id)
        {
            effect = id;
            if (id > 0) { Store.Settings.Set("lightLast", id); Store.Settings.Save(); }
            Send(Via.LEffect, (byte)id);
            UpdateUi();
        }

        /// <summary>The Backlight switch: off is effect 0; on brings back the effect used last.</summary>
        void SetOn(bool on)
        {
            if (!loaded) { onSw.IsOn = effect != 0; return; }
            int last = Store.Settings.I("lightLast", 6);
            SetEffect(on ? (last > 0 && last < Effects.Length ? last : 6) : 0);
        }

        void UpdateUi()
        {
            bool on = effect != 0;
            foreach (var kv in tiles)
            {
                bool cur = kv.Key == effect;
                kv.Value.BorderBrush = K.B(cur ? K.Accent : K.Line);
                ((UIElement)kv.Value.Tag).Visibility = cur ? Visibility.Visible : Visibility.Collapsed;
            }
            if (onSw.IsOn != on) onSw.IsOn = on;
            brightSlide.Value = Math.Min(9, brightness);
            speedSlide.Value = speed > 4 ? 2 : speed;
            brightText.Text = brightness == 0 ? "0 (dark)" : brightness + " of 9";
            speedText.Text = speed > 4 ? "Keyboard default" : SpeedNames[speed];
            brightSlide.IsEnabled = on;
            speedSlide.IsEnabled = on && effect != 6;   // a solid light doesn't move
            if (effect == 6) speedText.Text = "Not used by Solid";
            UpdateCaption();
        }

        void UpdateCaption()
        {
            int fx = preview >= 0 ? preview : effect;
            fxTitle.Text = fx == 0 ? "Backlight off" : fx < Effects.Length ? Effects[fx] : "Effect " + fx;
            if (!loaded) fxSub.Text = "";
            else if (preview >= 0 && preview != effect) fxSub.Text = "Preview. Click it to use it on the keyboard.";
            else if (effect == 0) fxSub.Text = "Turn the backlight on, or pick an effect.";
            else fxSub.Text = "Brightness " + brightness + " of 9" + (effect == 6 ? "" : "  ·  speed " + (speed > 4 ? "default" : SpeedNames[speed].ToLowerInvariant()));
        }

        /// <summary>QMK HSV (0-255 each, value = 255) to RGB.</summary>
        public static Color Hsv(int h, int s)
        {
            double hh = h / 255.0 * 6, ss = s / 255.0, v = 1;
            int i = (int)Math.Floor(hh) % 6; double f = hh - Math.Floor(hh);
            double p = v * (1 - ss), q = v * (1 - ss * f), t = v * (1 - ss * (1 - f));
            double r, g, b;
            switch (i) { case 0: r = v; g = t; b = p; break; case 1: r = q; g = v; b = p; break; case 2: r = p; g = v; b = t; break; case 3: r = p; g = q; b = v; break; case 4: r = t; g = p; b = v; break; default: r = v; g = p; b = q; break; }
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
        }

        // ───────────── device ─────────────

        // latest-wins queue so dragging a slider never piles up USB writes
        readonly Dictionary<byte, byte[]> pending = new Dictionary<byte, byte[]>();
        bool sending;

        void Send(byte id, params byte[] val)
        {
            if (!loaded) return;
            lastLocal = DateTime.Now;
            lock (pending) { pending[id] = val; if (sending) return; sending = true; }
            dirty = true;
            saveTimer.Stop(); saveTimer.Start();
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    lock (sendLock)
                        using (var v = Via.Open())
                            while (true)
                            {
                                KeyValuePair<byte, byte[]> next;
                                lock (pending)
                                {
                                    if (pending.Count == 0) { sending = false; break; }
                                    byte key = pending.Keys.Min();
                                    next = new KeyValuePair<byte, byte[]>(key, pending[key]);
                                    pending.Remove(key);
                                }
                                v.SetValue(Via.LightCh, next.Key, next.Value);
                            }
                }
                catch (Exception ex) { err = ex.Message; lock (pending) { pending.Clear(); sending = false; } Store.Log("light set: " + ex); }
                if (err != null) Dispatcher.BeginInvoke(new Action(() => toast("Couldn't change the lighting: " + err)));
            });
        }

        /// <summary>Makes the current lighting survive unplugging (one EEPROM write after you stop adjusting).</summary>
        void SaveToKeyboard()
        {
            if (!dirty) return;
            lock (pending) if (sending || pending.Count > 0) { saveTimer.Start(); return; }
            dirty = false;
            int b = brightness, e = effect, s = speed;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    lock (sendLock) using (var v = Via.Open()) v.SaveValues(Via.LightCh);
                    Store.Log(string.Format("light saved: bright {0} effect {1} speed {2}", b, e, s));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("light save: " + ex); }
                Dispatcher.BeginInvoke(new Action(() => toast(err == null ? "Lighting saved to the keyboard" : "Couldn't save the lighting: " + err)));
            });
        }
    }
}
