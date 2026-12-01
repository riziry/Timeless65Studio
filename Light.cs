using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace T65
{
    /// <summary>"Lighting" page: backlight effect, brightness, speed and colour (VIA channel 3).</summary>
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
            "", "", "", "", "", "", "", "", "",
            "", "", "", "", "", "", "", "", "", ""
        };
        readonly Action<string> toast;
        int brightness, effect, speed;
        bool loaded, busy, dirty;
        readonly object sendLock = new object();
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };

        Border overlay;
        UniformGrid effectGrid;
        readonly List<Border> effectTiles = new List<Border>();
        Slide brightSlide, speedSlide;
        TextBlock brightText, speedText, nowText;
        Canvas board;
        readonly List<System.Windows.Shapes.Rectangle> caps = new List<System.Windows.Shapes.Rectangle>();
        System.Windows.Shapes.Rectangle glow;
        Border colorCard;

        public LightPage(Action<string> toast)
        {
            this.toast = toast;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            ColumnDefinitions.Add(new ColumnDefinition());
            Children.Add(BuildPreview());
            var sp = new StackPanel();
            sp.Children.Add(BuildEffectCard());
            sp.Children.Add(BuildLevelCard());
            colorCard = (Border)BuildColorCard();
            sp.Children.Add(colorCard);
            var sv = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(sv, 2);
            Children.Add(sv);

            var ov = K.T("Reading the backlight settings from your keyboard…", 14, K.Sub, FontWeights.Medium);
            ov.HorizontalAlignment = HorizontalAlignment.Center; ov.VerticalAlignment = VerticalAlignment.Center; ov.TextAlignment = TextAlignment.Center;
            overlay = new Border { Background = K.B(K.Bg, 0.85), Child = ov };
            Grid.SetColumnSpan(overlay, 3);
            Children.Add(overlay);

            saveTimer.Tick += (s, e) => { saveTimer.Stop(); SaveToKeyboard(); };
        }

        // ───────────── layout ─────────────

        UIElement BuildPreview()
        {
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 30, 0, 0) };
            // a little 65% keyboard that glows in the chosen colour
            board = new Canvas { Width = 380, Height = 150, HorizontalAlignment = HorizontalAlignment.Center };
            glow = new System.Windows.Shapes.Rectangle { Width = 380, Height = 150, RadiusX = 18, RadiusY = 18, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 40 } };
            board.Children.Add(glow);
            board.Children.Add(new System.Windows.Shapes.Rectangle { Width = 380, Height = 150, RadiusX = 16, RadiusY = 16, Fill = new LinearGradientBrush(K.C("#2B2E37"), K.C("#16181D"), 90), Stroke = K.B(K.C("#3A3F4A")) });
            double[][] rows =
            {
                new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 1 },
                new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5, 1 },
                new double[] { 1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25, 1 },
                new double[] { 2.25, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.75, 1, 1 },
                new double[] { 1.25, 1.25, 1.25, 6.25, 1, 1, 1, 1, 1, 1 },
            };
            double u = 22.5, x0 = 13, y0 = 14;
            for (int r = 0; r < rows.Length; r++)
            {
                double x = x0;
                foreach (var w in rows[r])
                {
                    var cap = new System.Windows.Shapes.Rectangle { Width = w * u - 3, Height = u - 3, RadiusX = 4, RadiusY = 4 };
                    Canvas.SetLeft(cap, x); Canvas.SetTop(cap, y0 + r * (u + 2.5));
                    board.Children.Add(cap); caps.Add(cap);
                    x += w * u;
                }
            }
            sp.Children.Add(board);

            nowText = K.T("", 13, K.Sub);
            nowText.TextAlignment = TextAlignment.Center; nowText.Margin = new Thickness(10, 26, 10, 0);
            sp.Children.Add(nowText);
            var note = K.T("Settings are saved inside the keyboard, so they stay after unplugging and work on any PC.", 12, K.Dim);
            note.TextAlignment = TextAlignment.Center; note.Margin = new Thickness(20, 12, 20, 0);
            sp.Children.Add(note);
            return sp;
        }

        Border Tile(string glyph, string title, Action click)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(K.Icon(glyph, 15, K.Accent));
            var t = K.T(title, 13.5, K.Text, FontWeights.SemiBold); t.Margin = new Thickness(9, 0, 0, 0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            row.Children.Add(t);
            var bg = K.B(K.Bg);
            var b = new Border { Background = bg, BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 11, 10, 11), Margin = new Thickness(0, 0, 8, 8), Child = row, Cursor = Cursors.Hand };
            b.MouseEnter += (s, e) => K.Tint(bg, K.Card2, 120);
            b.MouseLeave += (s, e) => K.Tint(bg, K.Bg, 160);
            b.MouseLeftButtonUp += (s, e) => { if (loaded) click(); };
            return b;
        }

        UIElement BuildEffectCard()
        {
            effectGrid = new UniformGrid { Columns = 3 };
            for (int i = 0; i < Effects.Length; i++)
            {
                int id = i;
                var t = Tile(EffectGlyphs[i], Effects[i], () => { effect = id; Send(Via.LEffect, (byte)id); UpdateUi(); });
                effectTiles.Add(t); effectGrid.Children.Add(t);
            }
            return K.Card("Effect", "How the keys light up. Try a few — it changes instantly.", effectGrid);
        }

        UIElement BuildLevelCard()
        {
            var sp = new StackPanel();
            brightText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Brightness", brightText));
            brightSlide = new Slide(0, 9, 1, 5);
            brightSlide.Changed += (v, fin) => { brightness = (int)v; Send(Via.LBrightness, (byte)brightness); UpdateUi(); };
            sp.Children.Add(brightSlide);
            sp.Children.Add(K.Gap(14));
            speedText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Speed", speedText));
            speedSlide = new Slide(0, 4, 1, 2);
            speedSlide.Changed += (v, fin) => { speed = (int)v; Send(Via.LSpeed, (byte)speed); UpdateUi(); };
            sp.Children.Add(speedSlide);
            return K.Card("Brightness and speed", null, sp);
        }

        UIElement BuildColorCard()
        {
            // The app never writes the colour: this firmware's colour value doesn't match its VIA definition, and a PC
            // can't press Fn (the keyboard handles it itself). So the page just points to the keyboard's own Fn + ].
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(KeyCap("Fn"));
            var plus = K.T("+", 15, K.Sub, FontWeights.SemiBold); plus.VerticalAlignment = VerticalAlignment.Center; plus.Margin = new Thickness(10, 0, 10, 0);
            row.Children.Add(plus);
            row.Children.Add(KeyCap("]"));
            var t = K.T("Press on the keyboard to change the colour", 13.5, K.Text, FontWeights.Medium);
            t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(16, 0, 0, 0); t.TextWrapping = TextWrapping.Wrap;
            row.Children.Add(t);
            var sp = new StackPanel();
            sp.Children.Add(row);
            var hint = K.T("Press it again for the next colour. Some effects use their own rainbow colours and ignore this.", 12, K.Dim);
            hint.TextWrapping = TextWrapping.Wrap; hint.Margin = new Thickness(2, 12, 0, 0);
            sp.Children.Add(hint);
            return K.Card("Colour", null, sp);
        }

        static Border KeyCap(string label)
        {
            var t = K.T(label, 14, K.Text, FontWeights.SemiBold);
            t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            return new Border { MinWidth = 40, Height = 36, Padding = new Thickness(10, 0, 10, 0), CornerRadius = new CornerRadius(8), Background = K.B(K.Card2), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1, 1, 1, 3), Child = t };
        }

        // ───────────── state ─────────────

        public void Shown()
        {
            if (loaded || busy) return;
            busy = true;
            overlay.Visibility = Visibility.Visible; overlay.Opacity = 1; overlay.IsHitTestVisible = true;
            ((TextBlock)overlay.Child).Text = "Reading the backlight settings from your keyboard…";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    lock (sendLock)
                        using (var v = Via.Open())
                        {
                            brightness = v.GetValue(Via.LightCh, Via.LBrightness, 1)[0];
                            effect = v.GetValue(Via.LightCh, Via.LEffect, 1)[0];
                            speed = v.GetValue(Via.LightCh, Via.LSpeed, 1)[0];
                        }
                    Store.Log(string.Format("light read: bright {0} effect {1} speed {2}", brightness, effect, speed));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("light read: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (err != null) { ((TextBlock)overlay.Child).Text = "Couldn't read the backlight: " + err + "\nConnect the keyboard with the USB cable, then open this page again."; return; }
                    loaded = true;
                    K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false;
                    brightSlide.Value = Math.Min(9, brightness);
                    speedSlide.Value = Math.Min(4, speed);
                    UpdateUi();
                }));
            });
        }

        public void Invalidate() { if (busy) return; loaded = false; }

        void UpdateUi()
        {
            for (int i = 0; i < effectTiles.Count; i++) effectTiles[i].BorderBrush = K.B(i == effect ? K.Accent : K.Line);
            brightText.Text = brightness == 0 ? "0 (dark)" : brightness + " of 9";
            speedText.Text = speed > 4 ? "—" : new[] { "Slowest", "Slow", "Medium", "Fast", "Fastest" }[speed];
            bool on = effect != 0;
            brightSlide.IsEnabled = on; speedSlide.IsEnabled = on;
            colorCard.IsEnabled = on; colorCard.Opacity = on ? 1 : 0.5;
            var col = K.C("#AEB8CC");   // the colour itself is set on the keyboard, so the preview only shows light
            // preview
            double level = on ? 0.25 + 0.75 * brightness / 9.0 : 0;
            var capC = on && brightness > 0 ? Mix(K.C("#1C1E24"), col, 0.12 + 0.78 * brightness / 9.0) : K.C("#1C1E24");
            foreach (var c in caps) c.Fill = K.B(capC);
            glow.Fill = K.B(col, on && brightness > 0 ? 0.55 * level : 0);
            nowText.Text = !on ? "Backlight is off" : Effects[Math.Min(effect, Effects.Length - 1)] + "  ·  brightness " + brightness;
        }

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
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
                                    next = new KeyValuePair<byte, byte[]>(pending.Keys.Min(), null);
                                    next = new KeyValuePair<byte, byte[]>(next.Key, pending[next.Key]);
                                    pending.Remove(next.Key);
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
