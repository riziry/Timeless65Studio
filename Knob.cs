using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace T65
{
    /// <summary>QMK keycodes (legacy set used by VIA protocol 11) + friendly names.</summary>
    public static class Keys
    {
        public const int Ctrl = 0x0100, Shift = 0x0200, Alt = 0x0400, Win = 0x0800;
        public const int VolUp = 0xA9, VolDown = 0xAA, Mute = 0xA8, Next = 0xAB, Prev = 0xAC, Stop = 0xAD, PlayPause = 0xAE,
            Calc = 0xB2, BrightUp = 0xBD, BrightDown = 0xBE, WheelUp = 0xD9, WheelDown = 0xDA,   // new QMK keycodes (the firmware uses MO(1)=0x5221, RGB 0x78xx)
            Transparent = 0x0001, Boot = 0x7C00,
            Left = 0x50, Right = 0x4F, Up = 0x52, Down = 0x51, PgUp = 0x4B, PgDn = 0x4E, Tab = 0x2B, Minus = 0x2D, Equal = 0x2E, Zero = 0x27, Esc = 0x29;

        static readonly Dictionary<int, string> names = new Dictionary<int, string>();
        static readonly Dictionary<Key, int> fromWpf = new Dictionary<Key, int>();

        static Keys()
        {
            for (int i = 0; i < 26; i++) Add((Key)((int)Key.A + i), 0x04 + i, ((char)('A' + i)).ToString());
            for (int i = 1; i <= 9; i++) Add((Key)((int)Key.D1 + i - 1), 0x1D + i, i.ToString());
            Add(Key.D0, 0x27, "0");
            for (int i = 0; i < 12; i++) Add((Key)((int)Key.F1 + i), 0x3A + i, "F" + (i + 1));
            for (int i = 0; i < 12; i++) Add((Key)((int)Key.F13 + i), 0x68 + i, "F" + (i + 13));
            Add(Key.Enter, 0x28, "Enter"); Add(Key.Escape, 0x29, "Esc"); Add(Key.Back, 0x2A, "Backspace"); Add(Key.Tab, 0x2B, "Tab"); Add(Key.Space, 0x2C, "Space");
            Add(Key.OemMinus, 0x2D, "-"); Add(Key.OemPlus, 0x2E, "="); Add(Key.OemOpenBrackets, 0x2F, "["); Add(Key.Oem6, 0x30, "]"); Add(Key.Oem5, 0x31, "\\");
            Add(Key.Oem1, 0x33, ";"); Add(Key.OemQuotes, 0x34, "'"); Add(Key.Oem3, 0x35, "`"); Add(Key.OemComma, 0x36, ","); Add(Key.OemPeriod, 0x37, "."); Add(Key.OemQuestion, 0x38, "/");
            Add(Key.CapsLock, 0x39, "Caps Lock"); Add(Key.Snapshot, 0x46, "Print Screen"); Add(Key.Scroll, 0x47, "Scroll Lock"); Add(Key.Pause, 0x48, "Pause");
            Add(Key.Insert, 0x49, "Insert"); Add(Key.Home, 0x4A, "Home"); Add(Key.PageUp, 0x4B, "Page Up"); Add(Key.Delete, 0x4C, "Delete"); Add(Key.End, 0x4D, "End"); Add(Key.PageDown, 0x4E, "Page Down");
            Add(Key.Right, 0x4F, "→"); Add(Key.Left, 0x50, "←"); Add(Key.Down, 0x51, "↓"); Add(Key.Up, 0x52, "↑"); Add(Key.Apps, 0x65, "Menu");
            Add(Key.VolumeMute, Mute, "Mute"); Add(Key.VolumeUp, VolUp, "Volume up"); Add(Key.VolumeDown, VolDown, "Volume down");
            Add(Key.MediaNextTrack, Next, "Next track"); Add(Key.MediaPreviousTrack, Prev, "Previous track"); Add(Key.MediaStop, Stop, "Stop"); Add(Key.MediaPlayPause, PlayPause, "Play / pause");
            names[Calc] = "Calculator"; names[BrightUp] = "Brightness up"; names[BrightDown] = "Brightness down";
            names[WheelUp] = "Scroll up"; names[WheelDown] = "Scroll down"; names[0] = "Nothing";
            names[0xB1] = "Mail"; names[0xB3] = "My Computer"; names[0xB5] = "Browser home"; names[0xB6] = "Browser back"; names[0xB7] = "Browser forward"; names[0xB9] = "Refresh";
        }

        static void Add(Key k, int hid, string name) { fromWpf[k] = hid; if (!names.ContainsKey(hid)) names[hid] = name; }

        public static int FromWpf(Key k) { int v; return fromWpf.TryGetValue(k, out v) ? v : -1; }

        /// <summary>Keyboard (HID) code → Windows virtual-key code, for keys the app has to press itself.</summary>
        public static int VkFromHid(int hid)
        {
            foreach (var kv in fromWpf) if (kv.Value == hid) return KeyInterop.VirtualKeyFromKey(kv.Key);
            return -1;
        }

        /// <summary>Lighting keycodes (QMK QK_UNDERGLOW_*), as used by the stock Fn layer.</summary>
        public static readonly Dictionary<int, string> Lighting = new Dictionary<int, string>
        {
            { 0x7820, "Backlight on / off" }, { 0x7821, "Next backlight effect" }, { 0x7822, "Previous backlight effect" },
            { 0x7823, "Backlight colour +" }, { 0x7824, "Backlight colour −" }, { 0x7825, "Colour strength +" }, { 0x7826, "Colour strength −" },
            { 0x7827, "Backlight brighter" }, { 0x7828, "Backlight dimmer" }, { 0x7829, "Backlight faster" }, { 0x782A, "Backlight slower" },
        };

        /// <summary>Keyboard-specific functions 0x7F00+i, in the order of the keyboard's VIA definition.</summary>
        public static readonly string[] Special =
        {
            "2.4 GHz mode", "Bluetooth 1", "Bluetooth 2", "Bluetooth 3", "Win key lock", "Key scan delay", "Screen setting (OLED SET)",
            "Screen on / off", "Mac mode", "Swap F1–F12", "LED trend", "All LEDs off", "Keyboard test", "Win + Tab", "Win + E"
        };

        public static string Name(int kc)
        {
            if (kc == Transparent) return "Same as normal key";
            if (kc == Boot) return "Firmware update mode";
            if ((kc & 0xFFE0) == 0x5220) return "Fn (layer " + (kc & 0x1F) + ")";
            string ln; if (Lighting.TryGetValue(kc, out ln)) return ln;
            if (kc >= 0x7F00 && kc < 0x7F00 + Special.Length) return Special[kc - 0x7F00];
            if (kc >= 0x2000) return "Special key (0x" + kc.ToString("X4") + ")";
            string s = "";
            if ((kc & Ctrl) != 0) s += "Ctrl + ";
            if ((kc & Shift) != 0) s += "Shift + ";
            if ((kc & Alt) != 0) s += "Alt + ";
            if ((kc & Win) != 0) s += "Win + ";
            int b = kc & 0xFF;
            string n; s += names.TryGetValue(b, out n) ? n : "Key 0x" + b.ToString("X2");
            return s;
        }
    }

    public sealed class TurnPreset { public string Title, Sub, Glyph; public int Ccw, Cw; }
    public sealed class PressPreset { public string Title, Glyph; public int Code; }

    /// <summary>"Knob" page: what turning left/right and pressing the knob do.</summary>
    public class KnobPage : Grid
    {
        static readonly TurnPreset[] Turns =
        {
            new TurnPreset { Title = "Switch windows", Sub = "Like Alt + Tab", Glyph = "", Ccw = Switcher.KeyLeft, Cw = Switcher.KeyRight },
            new TurnPreset { Title = "Volume", Sub = "Quieter / louder", Glyph = "", Ccw = Keys.VolDown, Cw = Keys.VolUp },
            new TurnPreset { Title = "Tracks", Sub = "Previous / next song", Glyph = "", Ccw = Keys.Prev, Cw = Keys.Next },
            new TurnPreset { Title = "Brightness", Sub = "Laptop screens", Glyph = "", Ccw = Keys.BrightDown, Cw = Keys.BrightUp },
            new TurnPreset { Title = "Scroll", Sub = "Like a mouse wheel", Glyph = "", Ccw = Keys.WheelUp, Cw = Keys.WheelDown },
            new TurnPreset { Title = "Zoom", Sub = "Ctrl − / Ctrl +", Glyph = "", Ccw = Keys.Ctrl | Keys.Minus, Cw = Keys.Ctrl | Keys.Equal },
            new TurnPreset { Title = "Undo / redo", Sub = "Ctrl Z / Ctrl Y", Glyph = "", Ccw = Keys.Ctrl | 0x1D, Cw = Keys.Ctrl | 0x1C },
            new TurnPreset { Title = "Browser tabs", Sub = "Previous / next tab", Glyph = "", Ccw = Keys.Ctrl | Keys.Shift | Keys.Tab, Cw = Keys.Ctrl | Keys.Tab },
            new TurnPreset { Title = "Arrows ← →", Sub = "Seek video, move cursor", Glyph = "", Ccw = Keys.Left, Cw = Keys.Right },
            new TurnPreset { Title = "Arrows ↑ ↓", Sub = "Lists, menus", Glyph = "", Ccw = Keys.Up, Cw = Keys.Down },
            new TurnPreset { Title = "Page up / down", Sub = "Documents", Glyph = "", Ccw = Keys.PgUp, Cw = Keys.PgDn },
            new TurnPreset { Title = "Desktops", Sub = "Switch virtual desktop", Glyph = "", Ccw = Keys.Win | Keys.Ctrl | Keys.Left, Cw = Keys.Win | Keys.Ctrl | Keys.Right },
        };

        static readonly PressPreset[] Presses =
        {
            new PressPreset { Title = "Nothing", Glyph = "", Code = 0 },
            new PressPreset { Title = "Mute", Glyph = "", Code = Keys.Mute },
            new PressPreset { Title = "Play / pause", Glyph = "", Code = Keys.PlayPause },
            new PressPreset { Title = "Next track", Glyph = "", Code = Keys.Next },
            new PressPreset { Title = "Lock PC", Glyph = "", Code = Keys.Win | 0x0F },
            new PressPreset { Title = "Show desktop", Glyph = "", Code = Keys.Win | 0x07 },
            new PressPreset { Title = "Task view", Glyph = "", Code = 0x7F0D },   // keyboard's own Win+Tab
            new PressPreset { Title = "Screenshot", Glyph = "", Code = Keys.Win | Keys.Shift | 0x16 },
            new PressPreset { Title = "File Explorer", Glyph = "", Code = 0x7F0E },   // keyboard's own Win+E
            new PressPreset { Title = "Calculator", Glyph = "", Code = Keys.Calc },
            new PressPreset { Title = "Reset zoom", Glyph = "", Code = Keys.Ctrl | Keys.Zero },
        };

        readonly Action<string> toast;
        readonly Action trayChanged;
        Switch traySw, autoSw;
        Border switchNote;
        int layer;                          // 0 = normal, 1 = while holding Fn
        readonly int[] click = new int[2], ccw = new int[2], cw = new int[2];
        bool loaded, busy;

        Seg layerSeg;
        UniformGrid turnGrid, pressGrid;
        Border turnCustom, pressCustom, overlay;
        Recorder recLeft, recRight, recPress;
        TextBlock lblLeft, lblRight, lblPress, status;
        Canvas knobArt;
        RotateTransform knobRot;
        readonly List<Border> turnTiles = new List<Border>(), pressTiles = new List<Border>();

        public KnobPage(Action<string> toast, Action trayChanged)
        {
            this.toast = toast;
            this.trayChanged = trayChanged;
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            ColumnDefinitions.Add(new ColumnDefinition());
            Children.Add(BuildArt());
            var sp = new StackPanel();
            layerSeg = new Seg("Normal", "While holding Fn") { Margin = new Thickness(0, 0, 0, 14) };
            layerSeg.Changed += i => { layer = i; Refresh(); };
            sp.Children.Add(layerSeg);
            sp.Children.Add(BuildTurnCard());
            sp.Children.Add(BuildPressCard());
            sp.Children.Add(BuildBackgroundCard());
            sp.Children.Add(BuildResetCard());
            var sv = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(sv, 2);
            Children.Add(sv);

            // "loading" veil
            var ov = K.T("Reading the knob settings from your keyboard…", 14, K.Sub, FontWeights.Medium);
            ov.HorizontalAlignment = HorizontalAlignment.Center; ov.VerticalAlignment = VerticalAlignment.Center;
            overlay = new Border { Background = K.B(K.Bg, 0.85), Child = ov };
            Grid.SetColumnSpan(overlay, 3);
            Children.Add(overlay);
            layerSeg.Select(0, false);
        }

        // ───────────── layout ─────────────

        UIElement BuildArt()
        {
            var g = new Grid { VerticalAlignment = VerticalAlignment.Top };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            knobArt = new Canvas { Width = 300, Height = 300, Margin = new Thickness(0, 30, 0, 10) };
            // arrows around the knob
            knobArt.Children.Add(Arc(150, 150, 140, 200, 250, K.Accent));
            knobArt.Children.Add(Arc(150, 150, 140, 290, 340, K.Accent));
            var ccwI = K.Icon("", 22, K.Accent); ccwI.RenderTransformOrigin = new Point(0.5, 0.5); ccwI.RenderTransform = new ScaleTransform(-1, 1);
            Canvas.SetLeft(ccwI, 6); Canvas.SetTop(ccwI, 24); knobArt.Children.Add(ccwI);
            var cwI = K.Icon("", 22, K.Accent);
            Canvas.SetLeft(cwI, 272); Canvas.SetTop(cwI, 24); knobArt.Children.Add(cwI);

            // the knob: shadow, knurled ring, cap
            var body = new Grid { Width = 220, Height = 220 };
            body.Children.Add(new Ellipse { Fill = new RadialGradientBrush(K.C("#3A3E48"), K.C("#15171C")), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 10, Opacity = 0.6 } });
            var ticks = new Canvas { Width = 220, Height = 220 };
            for (int i = 0; i < 72; i++)
            {
                double a = i * 5 * Math.PI / 180;
                ticks.Children.Add(new Line { X1 = 110 + Math.Cos(a) * 98, Y1 = 110 + Math.Sin(a) * 98, X2 = 110 + Math.Cos(a) * 108, Y2 = 110 + Math.Sin(a) * 108, Stroke = K.B(K.C("#4A4F5B")), StrokeThickness = 2 });
            }
            body.Children.Add(ticks);
            body.Children.Add(new Ellipse { Width = 176, Height = 176, Fill = new LinearGradientBrush(K.C("#30333C"), K.C("#1B1D23"), 60), Stroke = K.B(K.C("#3F4450")), StrokeThickness = 1 });
            var dot = new Ellipse { Width = 12, Height = 12, Fill = K.B(K.Accent), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 34, 0, 0) };
            body.Children.Add(dot);
            var press = K.Icon("", 26, K.Sub);
            body.Children.Add(press);
            knobRot = new RotateTransform(0, 110, 110);
            body.RenderTransform = knobRot;
            Canvas.SetLeft(body, 40); Canvas.SetTop(body, 40);
            knobArt.Children.Add(body);
            sp.Children.Add(knobArt);

            // legend
            lblLeft = Legend(sp, "", true, "Turn left");
            lblRight = Legend(sp, "", false, "Turn right");
            lblPress = Legend(sp, "", false, "Press");
            status = K.T("Changes are stored inside the keyboard right away. They work on any PC, even without this app.", 12, K.Dim);
            status.Margin = new Thickness(4, 14, 4, 0); status.TextAlignment = TextAlignment.Center; status.MaxWidth = 340;
            sp.Children.Add(status);
            g.Children.Add(sp);
            return g;
        }

        static TextBlock Legend(StackPanel sp, string glyph, bool mirror, string what)
        {
            var row = new Grid { Width = 330, Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = K.Icon(glyph, 16, K.Accent);
            if (mirror) { ic.RenderTransformOrigin = new Point(0.5, 0.5); ic.RenderTransform = new ScaleTransform(-1, 1); }
            row.Children.Add(ic);
            var w = K.T(what, 13, K.Sub); w.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(w, 1); row.Children.Add(w);
            var v = K.T("…", 13.5, K.Text, FontWeights.SemiBold); v.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(v, 2); row.Children.Add(v);
            var b = new Border { Background = K.B(K.CardBg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 9, 12, 9), Child = row, Margin = new Thickness(0, 0, 0, 8) };
            sp.Children.Add(b);
            return v;
        }

        static Path Arc(double cx, double cy, double r, double a0, double a1, Color c)
        {
            Func<double, Point> P = a => new Point(cx + r * Math.Cos(a * Math.PI / 180), cy + r * Math.Sin(a * Math.PI / 180));
            var fig = new PathFigure { StartPoint = P(a0) };
            fig.Segments.Add(new ArcSegment(P(a1), new Size(r, r), 0, false, SweepDirection.Clockwise, true));
            var geo = new PathGeometry(); geo.Figures.Add(fig);
            return new Path { Data = geo, Stroke = K.B(c, 0.55), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        }

        Border Tile(string glyph, string title, string sub, Action click)
        {
            var sp = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(K.Icon(glyph, 16, K.Accent));
            var t = K.T(title, 13.5, K.Text, FontWeights.SemiBold); t.Margin = new Thickness(9, 0, 0, 0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
            top.Children.Add(t);
            sp.Children.Add(top);
            if (sub != null) { var s = K.T(sub, 11.5, K.Dim); s.Margin = new Thickness(25, 3, 0, 0); s.TextWrapping = TextWrapping.NoWrap; s.TextTrimming = TextTrimming.CharacterEllipsis; sp.Children.Add(s); }
            var bg = K.B(K.Bg);
            var b = new Border { Background = bg, BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 11, 10, 11), Margin = new Thickness(0, 0, 8, 8), Child = sp, Cursor = Cursors.Hand };
            b.MouseEnter += (s, e) => K.Tint(bg, K.Card2, 120);
            b.MouseLeave += (s, e) => K.Tint(bg, K.Bg, 160);
            b.MouseLeftButtonUp += (s, e) => { if (!busy) click(); };
            return b;
        }

        UIElement BuildTurnCard()
        {
            var sp = new StackPanel();
            turnGrid = new UniformGrid { Columns = 3 };
            foreach (var p in Turns) { var pp = p; var t = Tile(p.Glyph, p.Title, p.Sub, () => Apply(pp.Ccw, pp.Cw, click[layer], pp.Title)); turnTiles.Add(t); turnGrid.Children.Add(t); }
            var ct = Tile("", "Custom", "Any key or shortcut", () => { ShowTurnCustom(true); });
            turnTiles.Add(ct); turnGrid.Children.Add(ct);
            sp.Children.Add(turnGrid);

            var cs = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            recLeft = new Recorder("Turn left");
            recRight = new Recorder("Turn right");
            recLeft.Recorded += kc => Apply(kc, cw[layer], click[layer], "Custom");
            recRight.Recorded += kc => Apply(ccw[layer], kc, click[layer], "Custom");
            cs.Children.Add(recLeft); cs.Children.Add(recRight);
            var hint = K.T("Click a box, then press the key or shortcut on your keyboard (for example Ctrl + Z).", 12, K.Dim); hint.Margin = new Thickness(2, 2, 0, 0);
            cs.Children.Add(hint);
            turnCustom = new Border { Child = cs, Visibility = Visibility.Collapsed };
            sp.Children.Add(turnCustom);
            return K.Card("Turning the knob", "Pick what left and right do.", sp);
        }

        UIElement BuildPressCard()
        {
            var sp = new StackPanel();
            pressGrid = new UniformGrid { Columns = 3 };
            foreach (var p in Presses) { var pp = p; var t = Tile(p.Glyph, p.Title, null, () => Apply(ccw[layer], cw[layer], pp.Code, pp.Title)); pressTiles.Add(t); pressGrid.Children.Add(t); }
            var ct = Tile("", "Custom", null, () => { pressCustom.Visibility = Visibility.Visible; HighlightPress(-1, true); });
            pressTiles.Add(ct); pressGrid.Children.Add(ct);
            sp.Children.Add(pressGrid);
            recPress = new Recorder("Press");
            recPress.Recorded += kc => Apply(ccw[layer], cw[layer], kc, "Custom");
            pressCustom = new Border { Child = recPress, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            sp.Children.Add(pressCustom);
            return K.Card("Pressing the knob", null, sp);
        }

        static Grid SwitchRow(string title, string sub, Switch sw)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tx = new StackPanel();
            tx.Children.Add(K.T(title, 13.5, K.Text, FontWeights.Medium));
            tx.Children.Add(K.T(sub, 12, K.Dim));
            g.Children.Add(tx);
            sw.VerticalAlignment = VerticalAlignment.Center; sw.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(sw, 1); g.Children.Add(sw);
            return g;
        }

        UIElement BuildBackgroundCard()
        {
            var sp = new StackPanel();
            traySw = new Switch(Tray.KeepRunning);
            traySw.Changed += on => { Tray.KeepRunning = on; trayChanged(); UpdateSwitchNote(); };
            sp.Children.Add(SwitchRow("Keep running in the tray", "Closing the window leaves a small icon next to the clock.", traySw));
            autoSw = new Switch(Tray.StartWithWindows);
            autoSw.Changed += on =>
            {
                Tray.StartWithWindows = on;
                if (on && !Tray.KeepRunning) { Tray.KeepRunning = true; traySw.IsOn = true; trayChanged(); }
                UpdateSwitchNote();
            };
            sp.Children.Add(SwitchRow("Start with Windows", "Starts quietly in the tray when you sign in.", autoSw));
            var nt = K.T("“Switch windows” is done by this app, so it only works while the app is running (window open or in the tray). Everything else is stored in the keyboard and works anywhere.", 12, K.Text);
            switchNote = new Border { Background = K.B(K.C("#2A2516")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Child = nt, Visibility = Visibility.Collapsed };
            sp.Children.Add(switchNote);
            return K.Card("Running in the background", "Needed for “Switch windows”.", sp);
        }

        /// <summary>Turns on tray mode (once) when a feature needs the app running. Returns true if it showed a toast.</summary>
        bool EnsureBackground(string why)
        {
            if (Tray.KeepRunning) return false;
            Tray.KeepRunning = true; traySw.IsOn = true; trayChanged();
            toast("Saved — the app now stays in the tray so " + why);
            return true;
        }

        void UpdateSwitchNote()
        {
            bool used = (ccw[0] == Switcher.KeyLeft && cw[0] == Switcher.KeyRight) || (ccw[1] == Switcher.KeyLeft && cw[1] == Switcher.KeyRight)
                     || click[0] == Switcher.AssistKey(0) || click[1] == Switcher.AssistKey(1);
            switchNote.Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }

        UIElement BuildResetCard()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tx = new StackPanel();
            tx.Children.Add(K.T("Back to how it came", 13.5, K.Text, FontWeights.Medium));
            tx.Children.Add(K.T("Turn = volume, press = mute (for this layer).", 12, K.Dim));
            g.Children.Add(tx);
            var rb = new Btn("Reset", "", BtnKind.Normal) { VerticalAlignment = VerticalAlignment.Center };
            rb.Click += () => Apply(Keys.VolDown, Keys.VolUp, Keys.Mute, "Default");
            Grid.SetColumn(rb, 1); g.Children.Add(rb);
            return K.Card(null, null, g);
        }

        // ───────────── state ─────────────

        /// <summary>Called when the page becomes visible.</summary>
        public void Shown()
        {
            if (loaded || busy) return;
            busy = true;
            overlay.Visibility = Visibility.Visible;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    using (var v = Via.Open())
                        for (int l = 0; l < 2; l++)
                        {
                            click[l] = v.GetKeyBuf(l, Via.KnobRow, Via.KnobCol);
                            ccw[l] = v.GetTurn(l, false);
                            cw[l] = v.GetTurn(l, true);
                        }
                    Store.Log(string.Format("knob read: L0 {0:X4}/{1:X4}/{2:X4}  L1 {3:X4}/{4:X4}/{5:X4}", click[0], ccw[0], cw[0], click[1], ccw[1], cw[1]));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("knob read: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (err != null) { ((TextBlock)overlay.Child).Text = "Couldn't read the knob: " + err + "\nConnect the keyboard with the USB cable, then open this page again."; return; }
                    loaded = true;
                    K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false;
                    Refresh();
                }));
            });
        }

        public void Invalidate() { loaded = false; overlay.Opacity = 1; overlay.IsHitTestVisible = true; ((TextBlock)overlay.Child).Text = "Reading the knob settings from your keyboard…"; }

        void Refresh()
        {
            lblLeft.Text = Keys.Name(ccw[layer]);
            lblRight.Text = Keys.Name(cw[layer]);
            if (ccw[layer] == Switcher.KeyLeft && cw[layer] == Switcher.KeyRight) { lblLeft.Text = "Previous window"; lblRight.Text = "Next window"; }
            UpdateSwitchNote();
            int press = PressAction(layer);
            lblPress.Text = Keys.Name(press) + (click[layer] == Switcher.AssistKey(layer) ? "  (via app)" : "");
            int ti = Array.FindIndex(Turns, p => p.Ccw == ccw[layer] && p.Cw == cw[layer]);
            HighlightTurn(ti < 0 ? Turns.Length : ti);
            ShowTurnCustom(ti < 0);
            int pi = Array.FindIndex(Presses, p => p.Code == press);
            HighlightPress(pi < 0 ? Presses.Length : pi, false);
            pressCustom.Visibility = pi < 0 ? Visibility.Visible : Visibility.Collapsed;
            recLeft.Show(ccw[layer]); recRight.Show(cw[layer]); recPress.Show(press);
        }

        void ShowTurnCustom(bool on)
        {
            turnCustom.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) HighlightTurn(Turns.Length);
        }

        void HighlightTurn(int i) { for (int k = 0; k < turnTiles.Count; k++) turnTiles[k].BorderBrush = K.B(k == i ? K.Accent : K.Line); }
        void HighlightPress(int i, bool customOnly)
        {
            if (customOnly) i = Presses.Length;
            for (int k = 0; k < pressTiles.Count; k++) pressTiles[k].BorderBrush = K.B(k == i ? K.Accent : K.Line);
        }

        /// <summary>What pressing does on a layer: the app-performed shortcut when the knob sends the helper key.</summary>
        int PressAction(int l) { return click[l] == Switcher.AssistKey(l) && Switcher.Assist[l] != 0 ? Switcher.Assist[l] : click[l]; }

        /// <summary>
        /// The knob press can't run shortcuts with Ctrl/Shift/Alt/Win (the firmware stores them but ignores
        /// the modifiers on this key), so those are sent by the app instead.
        /// </summary>
        static bool NeedsApp(int kc) { return kc > 0 && kc < 0x2000 && (kc & 0x0F00) != 0; }

        /// <summary>Writes the knob for the current layer, reads it back, updates the page.</summary>
        void Apply(int newCcw, int newCw, int newClick, string what)
        {
            if (busy || !loaded) return;
            int l = layer;
            // shortcut presses: the keyboard sends F21/F22 and the app performs the shortcut
            bool assisted = NeedsApp(newClick);
            if (newClick != click[l] || assisted) Switcher.SetAssist(l, assisted ? newClick : 0);
            if (assisted) newClick = Switcher.AssistKey(l);
            if (newCcw == ccw[l] && newCw == cw[l] && newClick == click[l])
            {
                Refresh();
                if (assisted) { EnsureBackground("the knob press shortcut"); toast("Saved — the app performs this shortcut"); Wiggle(); }
                return;
            }
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    using (var v = Via.Open())
                    {
                        if (newCcw != ccw[l]) v.SetTurn(l, false, newCcw);
                        if (newCw != cw[l]) v.SetTurn(l, true, newCw);
                        if (newClick != click[l]) v.SetKeyBuf(l, Via.KnobRow, Via.KnobCol, newClick);
                        ccw[l] = v.GetTurn(l, false); cw[l] = v.GetTurn(l, true); click[l] = v.GetKeyBuf(l, Via.KnobRow, Via.KnobCol);
                    }
                    if (ccw[l] != newCcw || cw[l] != newCw || click[l] != newClick) err = "the keyboard didn't keep the new setting";
                    Store.Log(string.Format("knob set L{0}: {1:X4}/{2:X4}/{3:X4} ({4}){5}", l, click[l], ccw[l], cw[l], what, err == null ? "" : " FAILED"));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("knob set: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    Refresh();
                    if (err != null) toast("Couldn't save: " + err);
                    else
                    {
                        bool switching = ccw[l] == Switcher.KeyLeft && cw[l] == Switcher.KeyRight;
                        if ((switching || assisted) && EnsureBackground(switching ? "the knob can switch windows" : "the knob press shortcut works")) { }
                        else toast(assisted ? "Saved — the app performs this shortcut" : "Saved to the keyboard — give the knob a try");
                        Wiggle();
                    }
                }));
            });
        }

        void Wiggle()
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(700) };
            a.KeyFrames.Add(new EasingDoubleKeyFrame(-24, KeyTime.FromPercent(0.25), new CubicEase()));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(24, KeyTime.FromPercent(0.65), new CubicEase()));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1), new CubicEase()));
            knobRot.BeginAnimation(RotateTransform.AngleProperty, a);
        }
    }

    /// <summary>Box that records a key or shortcut pressed on the PC keyboard.</summary>
    public class Recorder : Border
    {
        public event Action<int> Recorded;
        readonly TextBlock value, hint;
        bool listening;
        int current;

        public Recorder(string label)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = K.T(label, 13, K.Sub); l.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(l);
            value = K.T("", 13.5, K.Text, FontWeights.SemiBold); value.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(value, 1); g.Children.Add(value);
            hint = K.T("Click to change", 12, K.Dim); hint.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(hint, 2); g.Children.Add(hint);
            Child = g;
            Background = K.B(K.Bg); BorderBrush = K.B(K.Line); BorderThickness = new Thickness(1.5); CornerRadius = new CornerRadius(10);
            Padding = new Thickness(12, 10, 12, 10); Margin = new Thickness(0, 0, 0, 8); Cursor = Cursors.Hand; Focusable = true;
            MouseLeftButtonUp += (s, e) => { Focus(); Listen(true); };
            LostKeyboardFocus += (s, e) => Listen(false);
            PreviewKeyDown += OnKey;
        }

        public void Show(int kc) { current = kc; if (!listening) value.Text = Keys.Name(kc); }

        void Listen(bool on)
        {
            listening = on;
            BorderBrush = K.B(on ? K.Accent : K.Line);
            hint.Text = on ? "Esc to cancel" : "Click to change";
            value.Text = on ? "Press a key or shortcut…" : Keys.Name(current);
            value.Foreground = K.B(on ? K.Accent : K.Text);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (!listening) return;
            e.Handled = true;
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftShift || k == Key.RightShift || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LWin || k == Key.RWin)
            {
                value.Text = Mods() + "…";
                return;
            }
            if (k == Key.Escape && System.Windows.Input.Keyboard.Modifiers == ModifierKeys.None) { Listen(false); return; }
            int hid = Keys.FromWpf(k);
            if (hid < 0) { value.Text = "That key can't be used — try another"; return; }
            var m = System.Windows.Input.Keyboard.Modifiers;
            int kc = hid | ((m & ModifierKeys.Control) != 0 ? Keys.Ctrl : 0) | ((m & ModifierKeys.Shift) != 0 ? Keys.Shift : 0)
                         | ((m & ModifierKeys.Alt) != 0 ? Keys.Alt : 0) | ((m & ModifierKeys.Windows) != 0 ? Keys.Win : 0);
            current = kc;
            Listen(false);
            Keyboard_ClearFocus();
            if (Recorded != null) Recorded(kc);
        }

        static string Mods()
        {
            var m = System.Windows.Input.Keyboard.Modifiers; string s = "";
            if ((m & ModifierKeys.Control) != 0) s += "Ctrl + ";
            if ((m & ModifierKeys.Shift) != 0) s += "Shift + ";
            if ((m & ModifierKeys.Alt) != 0) s += "Alt + ";
            if ((m & ModifierKeys.Windows) != 0) s += "Win + ";
            return s;
        }

        void Keyboard_ClearFocus() { var w = Window.GetWindow(this); if (w != null) System.Windows.Input.Keyboard.Focus(w); }
    }
}
