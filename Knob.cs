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

        public static string Name(int kc)
        {
            if (kc == Transparent) return "Same as normal key";
            if ((kc & 0xFFE0) == 0x5220) return "Fn (layer " + (kc & 0x1F) + ")";
            // the keyboard's own functions (lighting 0x78xx, Fn + Esc 0x7C00, specials 0x7F00+) are named in FnCatalog
            if (kc >= 0x7000) { var fx = FnCatalog.Find(kc); if (fx != null) return fx.Title; }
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
    public sealed class PressPreset { public string Title, Glyph, Tip; public int Code; }

    /// <summary>
    /// A saved knob setup: what turning left/right and pressing do, normally [0] and while holding Fn [1].
    /// Press holds the action itself: a shortcut the app performs (see KnobPage.NeedsApp) is stored as the shortcut.
    /// </summary>
    public sealed class KnobPreset
    {
        public int Id;
        public string Name;
        public readonly int[] Ccw = new int[2], Cw = new int[2], Press = new int[2];

        public void CopyFrom(KnobPreset o) { for (int l = 0; l < 2; l++) { Ccw[l] = o.Ccw[l]; Cw[l] = o.Cw[l]; Press[l] = o.Press[l]; } }
    }

    /// <summary>The knob presets, kept in knob-presets.txt: one per line, "id|name|ccw cw press|ccw cw press" (hex, normal then Fn).</summary>
    public static class KnobPresets
    {
        public const int Max = 8, MaxName = 32;
        static List<KnobPreset> all;
        static string FilePath { get { return System.IO.Path.Combine(Store.Dir, "knob-presets.txt"); } }

        public static List<KnobPreset> All { get { if (all == null) all = Load(); return all; } }

        /// <summary>How the knob came: volume and mute; with Fn, previous / next track and play / pause.</summary>
        public static KnobPreset Factory() { return Make(0, "As it came", Keys.VolDown, Keys.VolUp, Keys.Mute, Keys.Prev, Keys.Next, Keys.PlayPause); }

        static KnobPreset Make(int id, string name, int ccw0, int cw0, int press0, int ccw1, int cw1, int press1)
        {
            var p = new KnobPreset { Id = id, Name = name };
            p.Ccw[0] = ccw0; p.Cw[0] = cw0; p.Press[0] = press0;
            p.Ccw[1] = ccw1; p.Cw[1] = cw1; p.Press[1] = press1;
            return p;
        }

        static List<KnobPreset> Load()
        {
            try
            {
                if (System.IO.File.Exists(FilePath))
                    return System.IO.File.ReadAllLines(FilePath).Select(Parse).Where(p => p != null).ToList();
            }
            catch (Exception ex) { Store.Log("knob presets: " + ex.Message); }
            // first run: two starters
            return new List<KnobPreset>
            {
                Make(1, "Volume & music", Keys.VolDown, Keys.VolUp, Keys.Mute, Keys.Prev, Keys.Next, Keys.PlayPause),
                Make(2, "Scroll & tabs", Keys.WheelUp, Keys.WheelDown, Keys.Mute, Keys.Ctrl | Keys.Shift | Keys.Tab, Keys.Ctrl | Keys.Tab, Keys.PlayPause),
            };
        }

        public static void Save()
        {
            try
            {
                System.IO.Directory.CreateDirectory(Store.Dir);
                System.IO.File.WriteAllLines(FilePath, All.Select(p => p.Id + "|" + p.Name + "|" + Hex(p, 0) + "|" + Hex(p, 1)));
            }
            catch (Exception ex) { Store.Log("knob presets save: " + ex.Message); }
        }

        static string Hex(KnobPreset p, int l) { return p.Ccw[l].ToString("X4") + " " + p.Cw[l].ToString("X4") + " " + p.Press[l].ToString("X4"); }

        static KnobPreset Parse(string line)
        {
            var f = line.Split('|');
            int id;
            if (f.Length != 4 || !int.TryParse(f[0], out id)) return null;
            var a = f[2].Split(' '); var b = f[3].Split(' ');
            if (a.Length != 3 || b.Length != 3) return null;
            try
            {
                return Make(id, CleanName(f[1], "Preset"), Convert.ToInt32(a[0], 16), Convert.ToInt32(a[1], 16), Upgrade(Convert.ToInt32(a[2], 16)),
                    Convert.ToInt32(b[0], 16), Convert.ToInt32(b[1], 16), Upgrade(Convert.ToInt32(b[2], 16)));
            }
            catch { return null; }
        }

        /// <summary>
        /// The "Task view" press used to be the keyboard's own Win + Tab key (0x7F0D). It is now done by the app
        /// (Win + Tab, then Enter on the next press), so presets saved the old way get the new one.
        /// </summary>
        static int Upgrade(int press) { return press == 0x7F0D ? Keys.Win | Keys.Tab : press; }

        /// <summary>A usable preset name: no line breaks or "|", at most MaxName characters, never empty.</summary>
        public static string CleanName(string s, string fallback)
        {
            s = (s ?? "").Replace("|", "/").Replace("\r", " ").Replace("\n", " ").Trim();
            if (s.Length > MaxName) s = s.Substring(0, MaxName).Trim();
            return s.Length > 0 ? s : fallback;
        }

        public static int NextId() { return All.Count == 0 ? 1 : All.Max(p => p.Id) + 1; }

        /// <summary>Id of the preset last put on the knob (0 = none).</summary>
        public static int LastApplied
        {
            get { return Store.Settings.I("knobPresetLast", 0); }
            set { Store.Settings.Set("knobPresetLast", value); Store.Settings.Save(); }
        }
    }

    /// <summary>"Knob" page: presets, and what turning left/right and pressing the knob do (normally and while holding Fn).</summary>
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
            new PressPreset { Title = "Task view", Glyph = "", Code = Keys.Win | Keys.Tab,   // done by the app: press once to open, again to pick (Switcher.TaskViewPress)
                Tip = "The first press opens Task view. Press again to open the window you picked (turn the knob with “Arrows ← →” to move between windows). Done by this app, so it keeps running in the tray." },
            new PressPreset { Title = "Screenshot", Glyph = "", Code = Keys.Win | Keys.Shift | 0x16 },
            new PressPreset { Title = "File Explorer", Glyph = "", Code = 0x7F0E },   // keyboard's own Win+E
            new PressPreset { Title = "Calculator", Glyph = "", Code = Keys.Calc },
            new PressPreset { Title = "Reset zoom", Glyph = "", Code = Keys.Ctrl | Keys.Zero },
        };

        /// <summary>Friendlier names for the shortcuts the turn tiles use.</summary>
        static readonly Dictionary<int, string> actNames = new Dictionary<int, string>
        {
            { Switcher.KeyLeft, "Previous window" }, { Switcher.KeyRight, "Next window" },
            { Keys.Ctrl | Keys.Minus, "Zoom out" }, { Keys.Ctrl | Keys.Equal, "Zoom in" },
            { Keys.Ctrl | 0x1D, "Undo" }, { Keys.Ctrl | 0x1C, "Redo" },
            { Keys.Ctrl | Keys.Shift | Keys.Tab, "Previous tab" }, { Keys.Ctrl | Keys.Tab, "Next tab" },
            { Keys.Win | Keys.Ctrl | Keys.Left, "Previous desktop" }, { Keys.Win | Keys.Ctrl | Keys.Right, "Next desktop" },
        };

        /// <summary>One knob action in words.</summary>
        static string Act(int kc) { string s; return actNames.TryGetValue(kc, out s) ? s : Keys.Name(kc); }

        /// <summary>A turn left / right pair in words: the tile's title when it is one of the tiles.</summary>
        static string TurnName(int ccw, int cw)
        {
            var t = Turns.FirstOrDefault(p => p.Ccw == ccw && p.Cw == cw);
            return t != null ? t.Title : Act(ccw) + " / " + Act(cw);
        }

        static string PressName(int kc)
        {
            var p = Presses.FirstOrDefault(x => x.Code == kc);
            return p != null ? p.Title : Act(kc);
        }

        readonly Action<string> toast;
        readonly Action trayChanged;
        Switch traySw, autoSw, keySw;
        Border switchNote;
        int layer;                          // 0 = normal, 1 = while holding Fn
        readonly int[] click = new int[2], ccw = new int[2], cw = new int[2];
        bool loaded, busy;
        int renaming;                       // id of the preset whose name is being edited (0 = none)

        Seg layerSeg;
        UniformGrid turnGrid, pressGrid, presetGrid;
        Border turnCustom, pressCustom, overlay, presetNote, oldTaskNote;
        Recorder recLeft, recRight, recPress;
        TextBlock status, nowTitle, presetNoteText;
        readonly TextBlock[,] nowCells = new TextBlock[3, 2];
        readonly TextBlock[] nowHeads = new TextBlock[2];
        Canvas knobArt;
        RotateTransform knobRot;
        ScrollViewer scroll;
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
            sp.Children.Add(BuildPresetsCard());
            var part = K.T("Change one part", 15, K.Text, FontWeights.SemiBold); part.Margin = new Thickness(2, 6, 0, 10);
            sp.Children.Add(part);
            layerSeg = new Seg("Normal", "While holding Fn") { Margin = new Thickness(0, 0, 0, 14) };
            layerSeg.Changed += i => { layer = i; Refresh(); };
            sp.Children.Add(layerSeg);
            sp.Children.Add(BuildTurnCard());
            sp.Children.Add(BuildPressCard());
            sp.Children.Add(BuildBackgroundCard());
            sp.Children.Add(BuildResetCard());
            var sv = scroll = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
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

            knobArt = new Canvas { Width = 300, Height = 300, Margin = new Thickness(0, 16, 0, 8) };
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

            sp.Children.Add(BuildNowTable());
            status = K.T("Changes are stored inside the keyboard right away. They work on any PC, even without this app.", 12, K.Dim);
            status.Margin = new Thickness(4, 14, 4, 0); status.TextAlignment = TextAlignment.Center; status.MaxWidth = 340;
            sp.Children.Add(status);
            g.Children.Add(sp);
            return g;
        }

        /// <summary>"Right now": what the knob does on both layers; the column being changed on the right is highlighted.</summary>
        UIElement BuildNowTable()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 5; r++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            nowTitle = K.T("Right now", 13.5, K.Text, FontWeights.SemiBold);
            nowTitle.TextWrapping = TextWrapping.NoWrap; nowTitle.TextTrimming = TextTrimming.CharacterEllipsis; nowTitle.Margin = new Thickness(0, 0, 0, 10);
            Grid.SetColumnSpan(nowTitle, 3); g.Children.Add(nowTitle);
            string[] heads = { "Normal", "With Fn" };
            for (int l = 0; l < 2; l++)
            {
                int ll = l;
                var h = K.T(heads[l], 12, K.Dim, FontWeights.SemiBold);
                h.Cursor = Cursors.Hand; h.ToolTip = "Change this one on the right";
                h.MouseLeftButtonUp += (s, e) => layerSeg.Select(ll, true);
                Grid.SetRow(h, 1); Grid.SetColumn(h, 1 + l); g.Children.Add(h);
                nowHeads[l] = h;
            }
            string[] rows = { "Turn left", "Turn right", "Press" };
            string[] glyphs = { "", "", "" };
            for (int r = 0; r < 3; r++)
            {
                var lab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) };
                var ic = K.Icon(glyphs[r], 14, K.Accent);
                if (r == 0) { ic.RenderTransformOrigin = new Point(0.5, 0.5); ic.RenderTransform = new ScaleTransform(-1, 1); }
                lab.Children.Add(ic);
                var lt = K.T(rows[r], 12.5, K.Sub); lt.Margin = new Thickness(8, 0, 0, 0); lt.VerticalAlignment = VerticalAlignment.Center;
                lab.Children.Add(lt);
                Grid.SetRow(lab, 2 + r); g.Children.Add(lab);
                for (int l = 0; l < 2; l++)
                {
                    var v = K.T("…", 12.5, K.Text, FontWeights.SemiBold);
                    v.TextWrapping = TextWrapping.NoWrap; v.TextTrimming = TextTrimming.CharacterEllipsis; v.Margin = new Thickness(0, 9, 8, 0);
                    Grid.SetRow(v, 2 + r); Grid.SetColumn(v, 1 + l); g.Children.Add(v);
                    nowCells[r, l] = v;
                }
            }
            return new Border { Width = 360, Background = K.B(K.CardBg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(16, 14, 10, 14), Child = g };
        }

        static Path Arc(double cx, double cy, double r, double a0, double a1, Color c)
        {
            Func<double, Point> P = a => new Point(cx + r * Math.Cos(a * Math.PI / 180), cy + r * Math.Sin(a * Math.PI / 180));
            var fig = new PathFigure { StartPoint = P(a0) };
            fig.Segments.Add(new ArcSegment(P(a1), new Size(r, r), 0, false, SweepDirection.Clockwise, true));
            var geo = new PathGeometry(); geo.Figures.Add(fig);
            return new Path { Data = geo, Stroke = K.B(c, 0.55), StrokeThickness = 3, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        }

        UIElement BuildPresetsCard()
        {
            var sp = new StackPanel();
            presetGrid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -10, 0) };
            sp.Children.Add(presetGrid);
            sp.SizeChanged += (s, e) => presetGrid.Columns = e.NewSize.Width >= 560 ? 2 : 1;   // one per row when the window is narrow

            // shown when the knob was changed after a preset was put on it
            var ng = new Grid();
            ng.ColumnDefinitions.Add(new ColumnDefinition());
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ng.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            presetNoteText = K.T("", 12.5, K.Text); presetNoteText.VerticalAlignment = VerticalAlignment.Center;
            ng.Children.Add(presetNoteText);
            var upd = new Btn("Update preset", "", BtnKind.Normal) { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            upd.Click += () => { var p = LastPreset(); if (p != null) UpdatePreset(p); };
            Grid.SetColumn(upd, 1); ng.Children.Add(upd);
            var saveNew = new Btn("Save as new", "", BtnKind.Ghost) { Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            saveNew.Click += SaveCurrentAsNew;
            Grid.SetColumn(saveNew, 2); ng.Children.Add(saveNew);
            presetNote = new Border { Child = ng, Background = K.B(K.Mix(K.CardBg, K.Accent, 0.07)), BorderBrush = K.B(K.Mix(K.Line, K.Accent, 0.35)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 6, 6, 6), Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed };
            sp.Children.Add(presetNote);

            keySw = new Switch(false);
            keySw.Changed += SetPresetKey;
            var kr = SwitchRow("Fn + N switches to the next preset", "Press Fn + N on the keyboard to go through the presets. A note on the screen shows which one is on. Works while this app is running.", keySw);
            kr.Margin = new Thickness(2, 4, 0, 10);
            sp.Children.Add(kr);

            var tip = K.T("With “Keep running in the tray” on (below), you can also switch presets from the tray icon.", 12, K.Dim); tip.Margin = new Thickness(2, 0, 0, 0);
            sp.Children.Add(tip);
            return K.Card("Presets", "One click sets the whole knob: turning and pressing, normally and while holding Fn.", sp);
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
            foreach (var p in Presses)
            {
                var pp = p;
                var t = Tile(p.Glyph, p.Title, null, () => Apply(ccw[layer], cw[layer], pp.Code, pp.Title));
                if (p.Tip != null) t.ToolTip = p.Tip;
                pressTiles.Add(t); pressGrid.Children.Add(t);
            }
            var ct = Tile("", "Custom", null, () => { pressCustom.Visibility = Visibility.Visible; HighlightPress(-1, true); });
            pressTiles.Add(ct); pressGrid.Children.Add(ct);
            sp.Children.Add(pressGrid);
            recPress = new Recorder("Press");
            recPress.Recorded += kc => Apply(ccw[layer], cw[layer], kc, "Custom");
            pressCustom = new Border { Child = recPress, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
            // the knob still has the keyboard's own Task view key (from before Task view was done by the app)
            var ot = K.T("This press uses the keyboard's own Task view key, so pressing again only closes Task view. Click “Task view” above once to switch to the new one: "
                + "press to open Task view, turn with “Arrows ← →” to move, press again to open that window.", 12, K.Text);
            oldTaskNote = new Border { Background = K.B(K.C("#2A2516")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 6, 8, 0), Child = ot, Visibility = Visibility.Collapsed };
            sp.Children.Add(oldTaskNote);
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
            sp.Children.Add(SwitchRow("Keep running in the tray", "Closing the window leaves a small icon next to the clock. Right-click it to switch knob presets.", traySw));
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
            return K.Card("Running in the background", "Needed for “Switch windows”, and handy for switching presets.", sp);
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
            tx.Children.Add(K.T("Turn = volume, press = mute. With Fn: previous / next track, play / pause.", 12, K.Dim));
            g.Children.Add(tx);
            var rb = new Btn("Reset", "", BtnKind.Normal) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            rb.Click += () => ApplyPreset(KnobPresets.Factory(), From.Page);
            Grid.SetColumn(rb, 1); g.Children.Add(rb);
            return K.Card(null, null, g);
        }

        // ───────────── presets ─────────────

        void FillPresets()
        {
            presetGrid.Children.Clear();
            var all = KnobPresets.All;
            int active = loaded ? all.FindIndex(Matches) : -1;
            for (int i = 0; i < all.Count; i++) presetGrid.Children.Add(PresetCard(all[i], i, i == active));
            if (all.Count < KnobPresets.Max) presetGrid.Children.Add(AddCard());
            var last = LastPreset();
            bool drifted = loaded && active < 0 && last != null;
            presetNote.Visibility = drifted ? Visibility.Visible : Visibility.Collapsed;
            if (drifted) presetNoteText.Text = "The knob changed since you put “" + last.Name + "” on it.";
            nowTitle.Text = !loaded ? "Right now" : active >= 0 ? "Right now: " + all[active].Name : "Right now: your own setup";
        }

        UIElement PresetCard(KnobPreset p, int index, bool active)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // number, name, and on hover: rename / update / delete
            var nt = K.T((index + 1).ToString(), 12, active ? K.C("#1A1006") : K.Sub, FontWeights.SemiBold);
            nt.HorizontalAlignment = HorizontalAlignment.Center; nt.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = K.B(active ? K.Accent : K.Card2), Child = nt, VerticalAlignment = VerticalAlignment.Center });
            FrameworkElement name;
            if (renaming == p.Id) name = RenameBox(p);
            else
            {
                var t = K.T(p.Name, 14, K.Text, FontWeights.SemiBold);
                t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
                name = t;
            }
            name.Margin = new Thickness(10, 0, 6, 0); name.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(name, 1); g.Children.Add(name);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };   // shown on hover, in place of the badge
            actions.Children.Add(IconBtn("", "Rename", () => { renaming = p.Id; FillPresets(); }));
            actions.Children.Add(IconBtn("", "Save the knob's current settings into this preset", () => UpdatePreset(p)));
            actions.Children.Add(IconBtn("", "Delete this preset", () => DeletePreset(p)));
            right.Children.Add(actions);
            Border badge = null;
            if (active)
            {
                var bt = K.T("On the knob", 11, K.Accent, FontWeights.SemiBold);
                badge = new Border { Background = K.B(K.AccentSoft), CornerRadius = new CornerRadius(9), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(4, 0, 0, 0), Child = bt, VerticalAlignment = VerticalAlignment.Center };
                right.Children.Add(badge);
            }
            Grid.SetColumn(right, 2); g.Children.Add(right);

            // what it does: turning and pressing, normally and with Fn
            var tg = new Grid { Margin = new Thickness(2, 10, 0, 0) };
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            for (int r = 0; r < 3; r++) tg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Cell(tg, 0, 1, "Turn", 11, K.Dim); Cell(tg, 0, 2, "Press", 11, K.Dim);
            Cell(tg, 1, 0, "Normal", 12, K.Sub); Cell(tg, 1, 1, TurnName(p.Ccw[0], p.Cw[0]), 12.5, K.Text); Cell(tg, 1, 2, PressName(p.Press[0]), 12.5, K.Text);
            Cell(tg, 2, 0, "With Fn", 12, K.Sub); Cell(tg, 2, 1, TurnName(p.Ccw[1], p.Cw[1]), 12.5, K.Text); Cell(tg, 2, 2, PressName(p.Press[1]), 12.5, K.Text);
            Grid.SetRow(tg, 1); Grid.SetColumnSpan(tg, 3); g.Children.Add(tg);

            var rest = active ? K.Mix(K.Bg, K.Accent, 0.06) : K.Bg;
            var bg = K.B(rest);
            var card = new Border { Background = bg, BorderBrush = K.B(active ? K.Accent : K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 11, 8, 12), Margin = new Thickness(0, 0, 10, 10), Child = g, Cursor = Cursors.Hand,
                ToolTip = active ? "This preset is on the knob now" : "Click to put this preset on the knob" };
            card.MouseEnter += (s, e) =>
            {
                actions.Visibility = Visibility.Visible; if (badge != null) badge.Visibility = Visibility.Collapsed;
                K.Tint(bg, K.Mix(rest, Colors.White, 0.05), 100);
            };
            card.MouseLeave += (s, e) =>
            {
                actions.Visibility = Visibility.Collapsed; if (badge != null) badge.Visibility = Visibility.Visible;
                K.Tint(bg, rest, 150);
            };
            card.MouseLeftButtonUp += (s, e) => { if (renaming != p.Id) ApplyPreset(p, From.Page); };
            return card;
        }

        static void Cell(Grid g, int r, int c, string text, double size, Color color)
        {
            var t = K.T(text, size, color, r > 0 && c > 0 ? FontWeights.Medium : FontWeights.Normal);
            t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, r > 0 ? 4 : 0, 8, 0);
            if (r > 0 && c > 0) t.ToolTip = text;
            Grid.SetRow(t, r); Grid.SetColumn(t, c); g.Children.Add(t);
        }

        static Btn IconBtn(string glyph, string tip, Action click)
        {
            var b = new Btn(null, glyph, BtnKind.Ghost) { ToolTip = tip, Padding = new Thickness(7, 5, 7, 5) };
            b.Click += click;
            return b;
        }

        /// <summary>Dashed "save current setup as a new preset" tile.</summary>
        UIElement AddCard()
        {
            var g = new Grid { Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 10, 10), MinHeight = 96, Background = Brushes.Transparent,
                ToolTip = "Saves what the knob does now (turning and pressing, normally and with Fn) as a new preset" };
            var r = new Rectangle { RadiusX = 12, RadiusY = 12, Stroke = K.B(K.Line), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 } };
            g.Children.Add(r);
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(K.Icon("", 16, K.Accent));
            var t = K.T("Save current setup", 13, K.Text, FontWeights.SemiBold); t.Margin = new Thickness(0, 7, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var s2 = K.T("as a new preset", 12, K.Sub); s2.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(s2);
            g.Children.Add(sp);
            g.MouseEnter += (a, e) => r.Stroke = K.B(K.Accent);
            g.MouseLeave += (a, e) => r.Stroke = K.B(K.Line);
            g.MouseLeftButtonUp += (a, e) => SaveCurrentAsNew();
            return g;
        }

        static Style editStyle;

        /// <summary>Flat dark text box (the default one turns blue on hover and focus).</summary>
        static Style EditStyle
        {
            get
            {
                if (editStyle == null)
                    editStyle = (Style)System.Windows.Markup.XamlReader.Parse(
@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='7'>
          <ScrollViewer x:Name='PART_ContentHost' Margin='{TemplateBinding Padding}' VerticalAlignment='Center'/>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");
                return editStyle;
            }
        }

        /// <summary>Inline name editor: Enter or clicking elsewhere keeps the name, Esc cancels.</summary>
        FrameworkElement RenameBox(KnobPreset p)
        {
            var tb = new TextBox { Text = p.Name, MaxLength = KnobPresets.MaxName, FontSize = 14, FontWeight = FontWeights.SemiBold, FontFamily = K.Font,
                Foreground = K.B(K.Text), Background = K.B(K.Card2), BorderBrush = K.B(K.Accent), BorderThickness = new Thickness(1.5), CaretBrush = K.B(K.Text),
                SelectionBrush = K.B(K.Accent), Padding = new Thickness(6, 2, 6, 3), Style = EditStyle };
            Action<bool> done = keep =>
            {
                if (renaming != p.Id) return;
                renaming = 0;
                if (keep) { p.Name = KnobPresets.CleanName(tb.Text, p.Name); KnobPresets.Save(); }
                FillPresets();
            };
            tb.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; done(true); }
                else if (e.Key == Key.Escape) { e.Handled = true; done(false); }
            };
            tb.LostKeyboardFocus += (s, e) => done(true);
            tb.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            return tb;
        }

        KnobPreset CurrentAsPreset()
        {
            var p = new KnobPreset();
            for (int l = 0; l < 2; l++) { p.Ccw[l] = ccw[l]; p.Cw[l] = cw[l]; p.Press[l] = PressAction(l); }
            return p;
        }

        bool Matches(KnobPreset p)
        {
            for (int l = 0; l < 2; l++) if (p.Ccw[l] != ccw[l] || p.Cw[l] != cw[l] || p.Press[l] != PressAction(l)) return false;
            return true;
        }

        KnobPreset LastPreset() { int id = KnobPresets.LastApplied; return id == 0 ? null : KnobPresets.All.FirstOrDefault(p => p.Id == id); }

        /// <summary>
        /// Index of the preset that is on the knob: from the values read from the keyboard, or, before the knob
        /// has been read, the preset applied last. -1 if none.
        /// </summary>
        public int ActivePresetIndex()
        {
            var all = KnobPresets.All;
            if (loaded) return all.FindIndex(Matches);
            int id = KnobPresets.LastApplied;
            return id == 0 ? -1 : all.FindIndex(p => p.Id == id);
        }

        void SaveCurrentAsNew()
        {
            if (!loaded) return;
            var all = KnobPresets.All;
            if (all.Count >= KnobPresets.Max) { toast("You can keep up to " + KnobPresets.Max + " presets"); return; }
            var p = CurrentAsPreset();
            p.Id = KnobPresets.NextId();
            p.Name = "Preset " + (all.Count + 1);
            all.Add(p);
            KnobPresets.Save();
            KnobPresets.LastApplied = p.Id;
            renaming = p.Id;      // name it right away
            FillPresets();
        }

        void UpdatePreset(KnobPreset p)
        {
            if (!loaded) return;
            p.CopyFrom(CurrentAsPreset());
            KnobPresets.Save();
            KnobPresets.LastApplied = p.Id;
            FillPresets();
            toast("Saved the knob's current settings into “" + p.Name + "”");
        }

        void DeletePreset(KnobPreset p)
        {
            if (!AppDialog.Ask(this, DlgKind.Danger, "Delete this preset?", "“" + p.Name + "” will be removed. The knob keeps what it does now.", "Delete", "Cancel")) return;
            KnobPresets.All.Remove(p);
            KnobPresets.Save();
            if (KnobPresets.LastApplied == p.Id) KnobPresets.LastApplied = 0;
            FillPresets();
        }

        /// <summary>Where a preset change came from: this page, the tray menu, or the next-preset key (Fn + N).</summary>
        public enum From { Page, Tray, Keyboard }

        bool nextQueued;   // the next-preset key was pressed again while the knob was still busy

        /// <summary>Puts the next preset on the knob (the next-preset key, Fn + N). A note on the screen shows which one.</summary>
        public void NextPreset()
        {
            var all = KnobPresets.All;
            if (all.Count == 0) { ScreenNote.Pop("", "No knob presets yet", "Save one on the Knob page of Timeless65 Studio"); return; }
            if (busy) { nextQueued = true; return; }
            int cur = ActivePresetIndex();
            if (cur < 0) cur = all.FindIndex(p => p.Id == KnobPresets.LastApplied);
            ApplyPreset(all[(cur + 1) % all.Count], From.Keyboard);
        }

        /// <summary>Puts a preset on the knob (both layers), reads it back and updates the page. Also used by the tray menu and Fn + N.</summary>
        public void ApplyPreset(KnobPreset p, From from)
        {
            if (busy) { if (from == From.Keyboard) nextQueued = true; else Say(from, p, "The knob is busy, try again in a moment"); return; }
            renaming = 0;
            if (loaded && Matches(p))
            {
                if (p.Id > 0) KnobPresets.LastApplied = p.Id;
                Refresh();
                Say(from, p, p.Id == 0 ? "The knob is already as it came" : "“" + p.Name + "” is already on the knob");
                return;
            }
            // shortcuts with Ctrl/Shift/Alt/Win on the press are performed by the app (see NeedsApp)
            var code = new int[2];
            for (int l = 0; l < 2; l++)
            {
                bool assisted = NeedsApp(p.Press[l]);
                Switcher.SetAssist(l, assisted ? p.Press[l] : 0);
                code[l] = assisted ? Switcher.AssistKey(l) : p.Press[l];
            }
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; bool read = false;
                int[] a = new int[2], b = new int[2], c = new int[2];
                try
                {
                    using (var v = Via.Open())
                    {
                        for (int l = 0; l < 2; l++)
                        {
                            v.SetTurn(l, false, p.Ccw[l]); v.SetTurn(l, true, p.Cw[l]);
                            v.SetKeyBuf(l, Via.KnobRow, Via.KnobCol, code[l]);
                        }
                        for (int l = 0; l < 2; l++) { a[l] = v.GetTurn(l, false); b[l] = v.GetTurn(l, true); c[l] = v.GetKeyBuf(l, Via.KnobRow, Via.KnobCol); }
                        read = true;
                    }
                    for (int l = 0; l < 2; l++) if (a[l] != p.Ccw[l] || b[l] != p.Cw[l] || c[l] != code[l]) err = "the keyboard didn't keep the new setting";
                    Store.Log(string.Format("knob preset {0}: L0 {1:X4}/{2:X4}/{3:X4}  L1 {4:X4}/{5:X4}/{6:X4}{7}", p.Name, c[0], a[0], b[0], c[1], a[1], b[1], err == null ? "" : " FAILED"));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("knob preset: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (read)
                    {
                        for (int l = 0; l < 2; l++) { ccw[l] = a[l]; cw[l] = b[l]; click[l] = c[l]; }
                        if (!loaded) { loaded = true; K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false; }
                    }
                    if (err == null && p.Id > 0) KnobPresets.LastApplied = p.Id;
                    if (!read)
                    {
                        // the knob's state is unknown now: read it again (shows the error if the keyboard is gone)
                        Invalidate();
                        if (IsVisible) Shown();
                        Fail(from, err);
                        return;
                    }
                    Refresh();
                    if (err != null) { Fail(from, err); return; }
                    bool switching = (ccw[0] == Switcher.KeyLeft && cw[0] == Switcher.KeyRight) || (ccw[1] == Switcher.KeyLeft && cw[1] == Switcher.KeyRight);
                    bool assisted = click[0] == Switcher.AssistKey(0) || click[1] == Switcher.AssistKey(1);
                    if (!((switching || assisted) && EnsureBackground(switching ? "the knob can switch windows" : "the knob press shortcut works")))
                        Say(from, p, p.Id == 0 ? "The knob is back to how it came" : "“" + p.Name + "” is on the knob now");
                    Wiggle();
                    if (nextQueued) { nextQueued = false; NextPreset(); }
                }));
            });
        }

        /// <summary>
        /// Tells what happened: a toast in the window; a tray notification when the change came from the tray while the
        /// window is hidden; a note on the screen (over any app) when it came from the next-preset key.
        /// </summary>
        void Say(From from, KnobPreset p, string msg)
        {
            if (from == From.Keyboard)
            {
                var all = KnobPresets.All;
                int i = all.IndexOf(p);
                ScreenNote.Pop("", p.Name, (i >= 0 ? "Knob preset " + (i + 1) + " of " + all.Count + "  ·  " : "") + Summary(p));
                return;
            }
            var w = Window.GetWindow(this);
            if (from == From.Tray && (w == null || !w.IsVisible || w.WindowState == WindowState.Minimized)) Tray.Balloon(msg);
            else toast(msg);
        }

        void Fail(From from, string err)
        {
            nextQueued = false;
            if (from == From.Keyboard) ScreenNote.Pop("", "Couldn't change the knob", err);
            else Say(from, null, "Couldn't change the knob: " + err);
        }

        /// <summary>What a preset does normally, in a few words: "Turn: Scroll, press: Task view".</summary>
        static string Summary(KnobPreset p) { return "Turn: " + TurnName(p.Ccw[0], p.Cw[0]) + ", press: " + PressName(p.Press[0]); }

        // ───────────── state ─────────────

        /// <summary>Called when the page becomes visible.</summary>
        public void Shown()
        {
            if (busy) return;
            if (loaded) { ReadPresetKey(); return; }   // Fn + N may have been changed on the Fn keys page meanwhile
            busy = true;
            overlay.Visibility = Visibility.Visible;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int key = -1;
                try
                {
                    using (var v = Via.Open())
                    {
                        for (int l = 0; l < 2; l++)
                        {
                            click[l] = v.GetKeyBuf(l, Via.KnobRow, Via.KnobCol);
                            ccw[l] = v.GetTurn(l, false);
                            cw[l] = v.GetTurn(l, true);
                        }
                        key = v.GetKeyBuf(1, PresetKeyRow, PresetKeyCol);
                    }
                    Store.Log(string.Format("knob read: L0 {0:X4}/{1:X4}/{2:X4}  L1 {3:X4}/{4:X4}/{5:X4}  Fn+N {6:X4}", click[0], ccw[0], cw[0], click[1], ccw[1], cw[1], key));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("knob read: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (err != null) { ((TextBlock)overlay.Child).Text = "Couldn't read the knob: " + err + "\nConnect the keyboard with the USB cable, then open this page again."; return; }
                    loaded = true;
                    fnN = key; keySw.IsOn = key == Switcher.KeyNextPreset;
                    K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false;
                    Refresh();
                    if (nextQueued) { nextQueued = false; NextPreset(); }
                    // test hook for screenshots: --shot … --knob --bottom
                    var args = Environment.GetCommandLineArgs();
                    if (args.Contains("--shot") && args.Contains("--bottom")) Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToEnd()), System.Windows.Threading.DispatcherPriority.Loaded);
                }));
            });
        }

        // ───────────── next-preset key (Fn + N) ─────────────

        const int PresetKeyRow = 4, PresetKeyCol = 7;   // N in the keyboard matrix; Fn + N lives on keymap layer 1
        int fnN = -1;                                   // what Fn + N does now (-1: not read yet)

        /// <summary>Reads what Fn + N does now, for the "Fn + N switches presets" switch.</summary>
        void ReadPresetKey()
        {
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int key = -1;
                try { using (var v = Via.Open()) key = v.GetKeyBuf(1, PresetKeyRow, PresetKeyCol); }
                catch (Exception ex) { Store.Log("fn+n read: " + ex.Message); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (key >= 0) { fnN = key; keySw.IsOn = key == Switcher.KeyNextPreset; }
                    if (nextQueued) { nextQueued = false; NextPreset(); }
                }));
            });
        }

        /// <summary>
        /// Switch on: Fn + N sends the next-preset key (F20), which this app catches. Switch off: Fn + N gets back
        /// what it did before (kept in the settings), or just types N.
        /// </summary>
        void SetPresetKey(bool on)
        {
            if (busy || !loaded || fnN < 0) { keySw.IsOn = fnN == Switcher.KeyNextPreset; return; }
            int target = Keys.Transparent;
            if (on)
            {
                target = Switcher.KeyNextPreset;
                if (fnN != target) { Store.Settings.Set("presetKeyOld", fnN.ToString("X4")); Store.Settings.Save(); }
            }
            else
            {
                try { int old = Convert.ToInt32(Store.Settings.S("presetKeyOld", ""), 16); if (old != Switcher.KeyNextPreset) target = old; } catch { }
            }
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int got = -1;
                try
                {
                    using (var v = Via.Open()) { v.SetKeyBuf(1, PresetKeyRow, PresetKeyCol, target); got = v.GetKeyBuf(1, PresetKeyRow, PresetKeyCol); }
                    if (got != target) err = "the keyboard didn't keep it";
                    Store.Log(string.Format("fn+n set {0:X4} -> {1:X4}{2}", fnN, got, err == null ? "" : " FAILED"));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn+n set: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (got >= 0) fnN = got;
                    keySw.IsOn = fnN == Switcher.KeyNextPreset;
                    if (err != null) { toast("Couldn't save: " + err); return; }
                    if (on) { if (!EnsureBackground("Fn + N can switch knob presets")) toast("Fn + N now switches to the next knob preset"); }
                    else toast(target == Keys.Transparent ? "Fn + N types N again" : "Fn + N is back to “" + FnCatalog.Describe(target).Title + "”");
                }));
            });
        }

        public void Invalidate()
        {
            loaded = false;
            overlay.BeginAnimation(UIElement.OpacityProperty, null);   // a finished fade would otherwise keep it hidden
            overlay.Opacity = 1; overlay.IsHitTestVisible = true;
            ((TextBlock)overlay.Child).Text = "Reading the knob settings from your keyboard…";
        }

        void Refresh()
        {
            // "Right now" table, both layers; the one being changed is highlighted
            for (int l = 0; l < 2; l++)
            {
                bool on = l == layer;
                nowHeads[l].Foreground = K.B(on ? K.Accent : K.Dim);
                nowCells[0, l].Text = Act(ccw[l]);
                nowCells[1, l].Text = Act(cw[l]);
                nowCells[2, l].Text = PressName(PressAction(l));
                for (int r = 0; r < 3; r++) { nowCells[r, l].Foreground = K.B(on ? K.Text : K.Sub); nowCells[r, l].ToolTip = nowCells[r, l].Text; }
                if (click[l] == Switcher.AssistKey(l)) nowCells[2, l].ToolTip = nowCells[2, l].Text + " (done by this app, so it needs the app running)";
            }
            UpdateSwitchNote();
            int press = PressAction(layer);
            int ti = Array.FindIndex(Turns, p => p.Ccw == ccw[layer] && p.Cw == cw[layer]);
            HighlightTurn(ti < 0 ? Turns.Length : ti);
            ShowTurnCustom(ti < 0);
            int pi = Array.FindIndex(Presses, p => p.Code == press);
            HighlightPress(pi < 0 ? Presses.Length : pi, false);
            pressCustom.Visibility = pi < 0 ? Visibility.Visible : Visibility.Collapsed;
            oldTaskNote.Visibility = click[layer] == 0x7F0D ? Visibility.Visible : Visibility.Collapsed;
            recLeft.Show(ccw[layer]); recRight.Show(cw[layer]); recPress.Show(press);
            FillPresets();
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
            string assistSaved = newClick == (Keys.Win | Keys.Tab) ? "Saved — press once for Task view, press again to open the window you picked" : "Saved — the app performs this shortcut";
            if (newClick != click[l] || assisted) Switcher.SetAssist(l, assisted ? newClick : 0);
            if (assisted) newClick = Switcher.AssistKey(l);
            if (newCcw == ccw[l] && newCw == cw[l] && newClick == click[l])
            {
                Refresh();
                if (assisted) { EnsureBackground("the knob press shortcut"); toast(assistSaved); Wiggle(); }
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
                        else toast(assisted ? assistSaved : "Saved to the keyboard — give the knob a try");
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
