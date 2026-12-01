using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace T65
{
    /// <summary>Groups used to colour the Fn keys (they follow the sections of the Timeless65 manual).</summary>
    public enum FnCat { Connection, System, Screen, Lighting, Media, Shortcut, Key }

    /// <summary>What one keycode does when it sits on the Fn layer.</summary>
    public sealed class FnFx
    {
        public int Code;
        public FnCat Cat;
        public string Glyph, Title, Short, Info;
    }

    /// <summary>
    /// Names, icons, groups and short explanations for everything the Fn layer can hold.
    /// The keyboard's own functions are described the way the Timeless65 manual describes them.
    /// </summary>
    public static class FnCatalog
    {
        public static readonly string[] CatNames = { "Connection", "System", "Screen", "Lighting", "Media", "Shortcuts", "Keys" };
        static readonly Color[] catColors = { K.C("#5AA9FF"), K.C("#B48CFF"), K.C("#45D0C1"), K.C("#FFC857"), K.C("#3DDC97"), K.C("#FF8A3D"), K.C("#9AA0AD") };
        public static Color ColorOf(FnCat c) { return catColors[(int)c]; }

        static readonly Dictionary<int, FnFx> known = new Dictionary<int, FnFx>();

        // what the editor offers, tab by tab
        public static readonly int[] MediaOpts = { Keys.PlayPause, Keys.Next, Keys.Prev, Keys.Stop, Keys.Mute, Keys.VolUp, Keys.VolDown, Keys.BrightUp, Keys.BrightDown };
        public static readonly int[] WindowsOpts =
        {
            Keys.Win | 0x07, Keys.Win | 0x0F, Keys.Win | Keys.Tab, Keys.Win | Keys.Shift | 0x16, Keys.Win | 0x08, Keys.Win | 0x0C,
            Keys.Ctrl | Keys.Shift | Keys.Esc, Keys.Win | 0x19, Keys.Win | 0x37, Keys.Calc, Keys.Win | Keys.Ctrl | Keys.Left, Keys.Win | Keys.Ctrl | Keys.Right,
        };
        /// <summary>Keys a 65 % keyboard has no room for.</summary>
        public static readonly int[] KeyOpts = { 0x35, 0x4C, 0x49, 0x4A, 0x4D, 0x4B, 0x4E, 0x46, 0x48, 0x47, 0x65, 0x39 };
        /// <summary>F1–F19. F20–F24 are left out because this app listens for them (next knob preset and knob helpers, see Switcher).</summary>
        public static readonly int[] FKeyOpts = Enumerable.Range(0, 12).Select(i => 0x3A + i).Concat(Enumerable.Range(0, 7).Select(i => 0x68 + i)).ToArray();
        public static readonly int[] LightOpts = { 0x7821, 0x7822, 0x7827, 0x7828, 0x7829, 0x782A, 0x7823, 0x7824, 0x7825, 0x7826, 0x7F0A, 0x7820, 0x7F0B };
        public static readonly int[] KeyboardOpts = { 0x7F01, 0x7F02, 0x7F03, 0x7F00, 0x7F04, 0x7F08, 0x7F09, 0x7F06, 0x7F07, Switcher.KeyNextPreset, 0x7F0D, 0x7F0E, Keys.Boot, 0x7F05, 0x7F0C };

        /// <summary>
        /// Fn + 1 … = after Fn + Tab (the manual's "2nd Layer Combination"). The firmware does this itself:
        /// it is not in the keymap, so it can only be shown, not changed.
        /// </summary>
        public static readonly FnFx[] SecondSet =
        {
            Fx(FnCat.Media, "", "Screen dimmer", "Bright −", "Makes the computer's screen dimmer."),
            Fx(FnCat.Media, "", "Screen brighter", "Bright +", "Makes the computer's screen brighter."),
            Fx(FnCat.Shortcut, "", "Task view / Mission Control", "Task view", "Win + Tab in Windows mode, Mission Control in macOS mode."),
            Fx(FnCat.Shortcut, "", "Explorer / Launchpad", "Explorer", "Win + E in Windows mode, Launchpad in macOS mode."),
            Fx(FnCat.Lighting, "", "Backlight dimmer", "Light −", null),
            Fx(FnCat.Lighting, "", "Backlight brighter", "Light +", null),
            Fx(FnCat.Media, "", "Previous track", "Prev", null),
            Fx(FnCat.Media, "", "Play / pause", "Play", null),
            Fx(FnCat.Media, "", "Next track", "Next", null),
            Fx(FnCat.Media, "", "Mute", "Mute", null),
            Fx(FnCat.Media, "", "Volume down", "Vol −", null),
            Fx(FnCat.Media, "", "Volume up", "Vol +", null),
        };

        static FnFx Fx(FnCat cat, string glyph, string title, string shortName, string info)
        {
            return new FnFx { Cat = cat, Glyph = glyph, Title = title, Short = shortName, Info = info };
        }

        static void Add(int code, FnCat cat, string glyph, string title, string shortName, string info)
        {
            var f = Fx(cat, glyph, title, shortName, info); f.Code = code;
            known[code] = f;
        }

        static FnCatalog()
        {
            // connection (manual: "Connection and Sleep Modes")
            Add(0x7F00, FnCat.Connection, "", "2.4 GHz wireless", "2.4G",
                "Tap to use the 2.4 GHz receiver. Hold to pair it again (the light blinks green fast). The switch on the keyboard has to be in the 2.4 GHz position.");
            for (int i = 1; i <= 3; i++)
                Add(0x7F00 + i, FnCat.Connection, "", "Bluetooth " + i, "BT " + i,
                    "Tap to connect to Bluetooth device " + i + ". Hold to pair a new device (the light blinks blue fast). The switch on the keyboard has to be in the Bluetooth position.");

            // system (manual: "System Button Combinations")
            Add(Keys.Boot, FnCat.System, "", "` ~, hold for factory reset", "` ~ / Reset",
                "Tap to type ` or ~. Hold for 3 seconds to reset the keyboard to its factory settings.");
            Add(0x7F04, FnCat.System, "", "Win key lock", "Win lock", "Turns the Windows key off and on, so it can't interrupt a game. Windows mode only.");
            Add(0x7F08, FnCat.System, "", "Windows / macOS mode", "Win / Mac", "Switches between Windows and macOS mode. In macOS mode the Win and Alt keys swap places.");
            Add(0x7F09, FnCat.System, "", "Second set on Fn + 1 … =", "2nd set",
                "Switches Fn + 1 … = between F1–F12 and the second set: screen brightness, task view, Explorer, backlight, tracks and volume.");
            Add(0x7F05, FnCat.System, "", "Key scan delay", "Scan delay", "A setting for how the keyboard reads its keys. The manual doesn't describe it.");
            Add(0x7F0C, FnCat.System, "", "Keyboard test", "Test", "A factory test function. The manual doesn't describe it.");

            // done by this app (Switcher catches the key)
            Add(Switcher.KeyNextPreset, FnCat.System, "", "Next knob preset", "Next preset",
                "Switches the knob to its next preset (see the Knob page). Done by this app, so it works while the app is running (window or tray).");

            // screen (manual: "Display screen function")
            Add(0x7F06, FnCat.Screen, "", "Switch screen content", "Switch screen", "Switches what the screen on the keyboard shows.");
            Add(0x7F07, FnCat.Screen, "", "Screen animation on / off", "Screen on/off", "Turns the screen animation off and on.");

            // lighting (manual: "Lighting Button Combinations")
            Add(0x7821, FnCat.Lighting, "", "Next lighting effect", "Effect +", "Steps through the built-in lighting effects.");
            Add(0x7822, FnCat.Lighting, "", "Previous lighting effect", "Effect −", "Steps back through the built-in lighting effects.");
            Add(0x7827, FnCat.Lighting, "", "Backlight brighter", "Light +", "Makes the backlight brighter.");
            Add(0x7828, FnCat.Lighting, "", "Backlight dimmer", "Light −", "Makes the backlight dimmer.");
            Add(0x7829, FnCat.Lighting, "", "Lighting faster", "Faster", "Speeds up the lighting effect.");
            Add(0x782A, FnCat.Lighting, "", "Lighting slower", "Slower", "Slows down the lighting effect.");
            Add(0x7823, FnCat.Lighting, "", "Next backlight colour", "Colour +", "Changes the backlight colour. The colour can only be changed from the keyboard, so keep this on a key.");
            Add(0x7824, FnCat.Lighting, "", "Previous backlight colour", "Colour −", "Changes the backlight colour the other way.");
            Add(0x7825, FnCat.Lighting, "", "Colour strength +", "Sat +", "Makes the backlight colour stronger.");
            Add(0x7826, FnCat.Lighting, "", "Colour strength −", "Sat −", "Makes the backlight colour paler, down to white.");
            Add(0x7F0A, FnCat.Lighting, "", "Lighting direction", "Effect dir", "Changes the direction the lighting effect moves in.");
            Add(0x7820, FnCat.Lighting, "", "Backlight on / off", "Light on/off", "Turns the backlight off and on.");
            Add(0x7F0B, FnCat.Lighting, "", "Backlight and screen on / off", "Lights + screen", "Turns the backlight and the screen off and on together.");

            // media
            Add(Keys.PlayPause, FnCat.Media, "", "Play / pause", "Play", null);
            Add(Keys.Next, FnCat.Media, "", "Next track", "Next", null);
            Add(Keys.Prev, FnCat.Media, "", "Previous track", "Prev", null);
            Add(Keys.Stop, FnCat.Media, "", "Stop", "Stop", null);
            Add(Keys.Mute, FnCat.Media, "", "Mute", "Mute", null);
            Add(Keys.VolUp, FnCat.Media, "", "Volume up", "Vol +", null);
            Add(Keys.VolDown, FnCat.Media, "", "Volume down", "Vol −", null);
            Add(Keys.BrightUp, FnCat.Media, "", "Screen brighter", "Bright +", "Makes the computer's screen brighter (laptops and some monitors).");
            Add(Keys.BrightDown, FnCat.Media, "", "Screen dimmer", "Bright −", "Makes the computer's screen dimmer (laptops and some monitors).");

            // Windows shortcuts
            Add(Keys.Win | 0x07, FnCat.Shortcut, "", "Show desktop", "Desktop", "Win + D");
            Add(Keys.Win | 0x0F, FnCat.Shortcut, "", "Lock PC", "Lock PC", "Win + L");
            Add(Keys.Win | Keys.Tab, FnCat.Shortcut, "", "Task view", "Task view", "Win + Tab");
            Add(Keys.Win | Keys.Shift | 0x16, FnCat.Shortcut, "", "Screenshot", "Snip", "Win + Shift + S");
            Add(Keys.Win | 0x08, FnCat.Shortcut, "", "File Explorer", "Explorer", "Win + E");
            Add(Keys.Win | 0x0C, FnCat.Shortcut, "", "Settings", "Settings", "Win + I");
            Add(Keys.Ctrl | Keys.Shift | Keys.Esc, FnCat.Shortcut, "", "Task Manager", "Task Mgr", "Ctrl + Shift + Esc");
            Add(Keys.Win | 0x19, FnCat.Shortcut, "", "Clipboard history", "Clipboard", "Win + V");
            Add(Keys.Win | 0x37, FnCat.Shortcut, "", "Emoji", "Emoji", "Win + .");
            Add(Keys.Calc, FnCat.Shortcut, "", "Calculator", "Calc", "Opens the calculator.");
            Add(Keys.Win | Keys.Ctrl | Keys.Left, FnCat.Shortcut, "", "Desktop left", "Desk ←", "Win + Ctrl + ←, the previous virtual desktop.");
            Add(Keys.Win | Keys.Ctrl | Keys.Right, FnCat.Shortcut, "", "Desktop right", "Desk →", "Win + Ctrl + →, the next virtual desktop.");
            Add(0x7F0D, FnCat.Shortcut, "", "Task view (Win + Tab)", "Task view", "The keyboard's own Win + Tab key.");
            Add(0x7F0E, FnCat.Shortcut, "", "File Explorer (Win + E)", "Explorer", "The keyboard's own Win + E key.");

            // keys a 65 % keyboard has no room for
            Add(0x35, FnCat.Key, null, "Grave / tilde", "` ~", "The ` ~ key.");
            Add(0x4C, FnCat.Key, null, "Delete", "Del", null);
            Add(0x49, FnCat.Key, null, "Insert", "Ins", null);
            Add(0x4A, FnCat.Key, null, "Home", "Home", null);
            Add(0x4D, FnCat.Key, null, "End", "End", null);
            Add(0x4B, FnCat.Key, null, "Page Up", "PgUp", null);
            Add(0x4E, FnCat.Key, null, "Page Down", "PgDn", null);
            Add(0x46, FnCat.Key, null, "Print Screen", "PrtSc", null);
            Add(0x48, FnCat.Key, null, "Pause", "Pause", null);
            Add(0x47, FnCat.Key, null, "Scroll Lock", "ScrLk", null);
            Add(0x65, FnCat.Key, null, "Menu", "Menu", "The context-menu key.");
            Add(0x39, FnCat.Key, null, "Caps Lock", "Caps", null);
        }

        /// <summary>The catalog entry for a keycode, or null.</summary>
        public static FnFx Find(int kc) { FnFx f; return known.TryGetValue(kc, out f) ? f : null; }

        /// <summary>A description for any keycode (made up from its name when it isn't in the catalog).</summary>
        public static FnFx Describe(int kc)
        {
            var f = Find(kc);
            if (f != null) return f;
            string n = Keys.Name(kc);
            if (kc < 0x2000 && (kc & 0x0F00) == 0)
            {
                int b = kc & 0xFF;
                bool media = b >= 0xA5 && b <= 0xC2;
                return new FnFx { Code = kc, Cat = media ? FnCat.Media : FnCat.Key, Glyph = media ? "" : null, Title = n, Short = n };
            }
            if (kc < 0x2000) return new FnFx { Code = kc, Cat = FnCat.Shortcut, Glyph = "", Title = n, Short = n.Replace(" + ", "+"), Info = "Presses " + n + "." };
            if ((kc & 0xFFE0) == 0x5220) return new FnFx { Code = kc, Cat = FnCat.System, Glyph = "", Title = n, Short = "Fn", Info = "Switches to keymap layer " + (kc & 0x1F) + " while held." };
            return new FnFx { Code = kc, Cat = FnCat.System, Glyph = "", Title = n, Short = kc.ToString("X4"), Info = "A keyboard function this app doesn't know." };
        }
    }

    /// <summary>"Fn keys" page: the keyboard as it looks, what Fn + each key does (keymap layer 1), and an editor for it.</summary>
    public class FnPage : Grid
    {
        const int FnLayer = 1;
        const double U = 60, Gap = 5;          // key pitch and the gap between keys on the drawing
        static readonly string[] Tabs = { "Media", "Windows", "Keys", "Lighting", "Keyboard", "Custom" };

        /// <summary>A physical key: matrix position, place on the drawing (in key units) and its normal legend.</summary>
        sealed class KeyDef
        {
            public int R, C; public double X, Y, W; public string Label; public bool Locked;
            public int I { get { return R * 16 + C; } }
        }

        /// <summary>The drawn keycap of one key.</summary>
        sealed class Cap
        {
            public KeyDef Key; public Border Root; public SolidColorBrush Bg; public TextBlock Legend, Icon, Label; public Ellipse Dot; public Color Rest, Hover;
        }

        sealed class SheetRow { public string Chip, Title, Glyph; public Color Tint; public bool Changed; public Action Click; }

        static readonly List<KeyDef> Layout = BuildLayout();

        static List<KeyDef> BuildLayout()
        {
            var l = new List<KeyDef>();
            Action<int, int, double, double, double, string> k = (r, c, x, y, w, s) => l.Add(new KeyDef { R = r, C = c, X = x, Y = y, W = w, Label = s });
            // row 1 (number row) — matrix row 1
            string[] num = { "Esc", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            for (int i = 0; i < 13; i++) k(1, i, i, 0, 1, num[i]);
            k(1, 13, 13, 0, 2, "Backspace");
            // row 2
            k(2, 0, 0, 1, 1.5, "Tab");
            string[] q = { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]" };
            for (int i = 0; i < 12; i++) k(2, i + 1, 1.5 + i, 1, 1, q[i]);
            k(2, 13, 13.5, 1, 1.5, "\\");
            // row 3
            k(3, 0, 0, 2, 1.75, "Caps");
            string[] a = { "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'" };
            for (int i = 0; i < 11; i++) k(3, i + 1, 1.75 + i, 2, 1, a[i]);
            k(3, 13, 12.75, 2, 2.25, "Enter");
            // row 4
            k(4, 0, 0, 3, 2.25, "Shift");
            string[] z = { "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/" };
            for (int i = 0; i < 10; i++) k(4, i + 2, 2.25 + i, 3, 1, z[i]);
            k(4, 13, 12.25, 3, 1.75, "Shift");
            k(4, 14, 14, 3, 1, "↑");
            // row 5
            k(5, 0, 0, 4, 1.25, "Ctrl"); k(5, 1, 1.25, 4, 1.25, "Win"); k(5, 2, 2.5, 4, 1.25, "Alt");
            k(5, 8, 3.75, 4, 6.25, "Space");
            k(5, 10, 10, 4, 1, "Alt");
            l.Add(new KeyDef { R = 5, C = 11, X = 11, Y = 4, W = 1, Label = "Fn", Locked = true });
            k(5, 13, 13, 4, 1, "←"); k(5, 14, 14, 4, 1, "↓"); k(5, 15, 15, 4, 1, "→");
            return l;
        }

        /// <summary>The 63 keys as this page draws them: { x, y, width } in key units (16 × 5), for other pages' drawings.</summary>
        public static List<double[]> KeyBoxes() { return Layout.Select(d => new[] { d.X, d.Y, d.W }).ToList(); }

        /// <summary>Legends of the keys whose code on the given layer is kc, e.g. "↑" or "Q / W" (null if none).</summary>
        public static string LabelsFor(int[] layer, int kc)
        {
            var ks = Layout.Where(d => !d.Locked && layer[d.I] == kc).Select(d => d.Label).ToList();
            return ks.Count == 0 ? null : string.Join(" / ", ks);
        }

        readonly Action<string> toast;
        readonly Action<int> goPage;
        int[] normal = new int[128], fn = new int[128], factory;
        bool loaded, busy, second;
        KeyDef sel;
        int tab;

        ScrollViewer sv;
        StackPanel page;
        Border overlay, editor, secondNote, halo;
        TextBlock secondText;
        readonly List<Cap> caps = new List<Cap>();
        Seg setSeg, tabSeg;
        WrapPanel legend;
        FrameworkElement knobView, screenView;
        Image screenImg;
        StackPanel screenClock;
        TextBlock clockTime, clockDate;
        readonly DispatcherTimer clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };

        // editor
        FrameworkElement emptyL, emptyR, selL, selR, lockedR;
        StackPanel tips, tabBody;
        Border bigCap, cameRow, warnBox;
        TextBlock bigLegend, bigIcon, selKey, selCat, selFx, selInfo, selCame, warnText, lockedText;
        Ellipse selCatDot;
        Btn clearBtn;
        Recorder recorder;

        // all shortcuts
        TextBlock sheetCount;
        Grid sheetCols;
        Btn restoreAll;

        static string FactoryPath { get { return System.IO.Path.Combine(Store.Dir, "fn-layer-factory.txt"); } }

        public FnPage(Action<string> toast, Action<int> goPage)
        {
            this.toast = toast;
            this.goPage = goPage;
            page = new StackPanel();
            page.Children.Add(BuildBoardCard());
            page.Children.Add(BuildEditor());
            page.Children.Add(BuildSheet());
            sv = new ScrollViewer { Content = page, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
            Children.Add(sv);

            var ov = K.T("Reading the Fn shortcuts from your keyboard…", 14, K.Sub, FontWeights.Medium);
            ov.HorizontalAlignment = HorizontalAlignment.Center; ov.VerticalAlignment = VerticalAlignment.Center; ov.TextAlignment = TextAlignment.Center;
            overlay = new Border { Background = K.B(K.Bg, 0.85), Child = ov };
            Children.Add(overlay);

            setSeg.Select(0, false); tabSeg.Select(0, false);
            clockTimer.Tick += (s, e) => { if (IsVisible) UpdateClock(); };
            clockTimer.Start();
            UpdateClock();
            Refresh();
        }

        // ───────────── layout ─────────────

        UIElement BuildBoardCard()
        {
            var sp = new StackPanel();

            // which set the number row shows, and a hint
            var bar = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            setSeg = new Seg("Standard", "Second set") { Width = 340, ToolTip = "What Fn + 1 … = does: the standard set, or the second set that Fn + Tab switches to" };
            setSeg.Changed += i => { second = i == 1; Refresh(); };
            bar.Children.Add(setSeg);
            var hint = K.T("Hold Fn and press a key. Click a key to change what it does.", 12.5, K.Dim);
            hint.HorizontalAlignment = HorizontalAlignment.Right; hint.VerticalAlignment = VerticalAlignment.Center; hint.TextAlignment = TextAlignment.Right; hint.Margin = new Thickness(16, 0, 0, 0);
            Grid.SetColumn(hint, 1); bar.Children.Add(hint);
            sp.Children.Add(bar);

            secondNote = Note("", K.Accent, out secondText);
            secondNote.Margin = new Thickness(0, 0, 0, 14); secondNote.Visibility = Visibility.Collapsed;
            sp.Children.Add(secondNote);

            // the keyboard: keys, the knob (top right) and the screen (right column), like the real one
            var board = new Canvas { Width = 16 * U, Height = 5 * U };
            halo = new Border { CornerRadius = new CornerRadius(9), BorderBrush = K.B(K.Accent), BorderThickness = new Thickness(2), Visibility = Visibility.Collapsed, IsHitTestVisible = false,
                Effect = new DropShadowEffect { Color = K.Accent, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.8 } };
            board.Children.Add(halo);
            foreach (var kd in Layout) board.Children.Add(BuildCap(kd));
            knobView = BuildKnob(); Canvas.SetLeft(knobView, 15 * U); Canvas.SetTop(knobView, 0); board.Children.Add(knobView);
            screenView = BuildScreen(); Canvas.SetLeft(screenView, 15 * U); Canvas.SetTop(screenView, U); board.Children.Add(screenView);

            var bodyBrush = new LinearGradientBrush(K.C("#1D2028"), K.C("#15171C"), 90);
            var shell = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 14, 14 - Gap, 14 - Gap), Background = bodyBrush,
                BorderBrush = K.B(K.C("#2E323C")), BorderThickness = new Thickness(1), Child = board };
            shell.MouseLeftButtonUp += (s, e) => { if (sel != null) Select(null); };
            // shadow drawn by a separate empty element, so the key text keeps its sharp (ClearType) rendering
            var shadow = new Border { CornerRadius = new CornerRadius(18), Background = bodyBrush, Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.45 } };
            var body = new Grid(); body.Children.Add(shadow); body.Children.Add(shell);
            TextOptions.SetTextFormattingMode(body, TextFormattingMode.Ideal);   // stays crisp when the drawing is scaled down
            sp.Children.Add(new Viewbox { Child = body, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, 2, 0, 0) });

            legend = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            sp.Children.Add(legend);
            return K.Card(null, null, sp);
        }

        UIElement BuildCap(KeyDef d)
        {
            var c = new Cap { Key = d, Bg = K.B(K.C("#181A20")) };
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            c.Legend = K.T(d.Label, 10.5, K.Dim, FontWeights.Medium); c.Legend.TextWrapping = TextWrapping.NoWrap;
            g.Children.Add(c.Legend);
            c.Icon = K.Icon("", 12, K.Dim); c.Icon.HorizontalAlignment = HorizontalAlignment.Right; c.Icon.VerticalAlignment = VerticalAlignment.Top; c.Icon.Margin = new Thickness(0, 1, 0, 0);
            g.Children.Add(c.Icon);
            c.Label = K.T("", 11, K.Text, FontWeights.SemiBold);
            c.Label.TextTrimming = TextTrimming.CharacterEllipsis; c.Label.VerticalAlignment = VerticalAlignment.Bottom;
            c.Label.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; c.Label.LineHeight = 12.5; c.Label.MaxHeight = 27;   // two lines
            Grid.SetRow(c.Label, 1); g.Children.Add(c.Label);
            c.Dot = new Ellipse { Width = 6, Height = 6, Fill = K.B(K.Accent), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3), Visibility = Visibility.Collapsed };
            Grid.SetRow(c.Dot, 1); g.Children.Add(c.Dot);
            c.Root = new Border { Width = d.W * U - Gap, Height = U - Gap, CornerRadius = new CornerRadius(7), Background = c.Bg, BorderThickness = new Thickness(1), Padding = new Thickness(7, 5, 6, 5), Child = g };
            if (d.Locked)
            {
                // the Fn key itself: the one you hold
                c.Root.Background = new LinearGradientBrush(K.AccentHi, K.Accent, 90);
                c.Root.BorderBrush = K.B(K.AccentHi);
                c.Legend.Foreground = K.B(K.C("#3A1C08")); c.Label.Text = "hold"; c.Label.Foreground = K.B(K.C("#1A1006"));
                c.Root.ToolTip = "Fn: hold it, then press another key";
            }
            else
            {
                c.Root.Cursor = Cursors.Hand;
                c.Root.MouseEnter += (s, e) => K.Tint(c.Bg, c.Hover, 90);
                c.Root.MouseLeave += (s, e) => K.Tint(c.Bg, c.Rest, 160);
                c.Root.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (loaded) Select(d); };
            }
            Canvas.SetLeft(c.Root, d.X * U); Canvas.SetTop(c.Root, d.Y * U);
            caps.Add(c);
            return c.Root;
        }

        FrameworkElement BuildKnob()
        {
            double s = U - Gap, m = s / 2;
            var g = new Grid { Width = s, Height = s, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            g.Children.Add(new Ellipse { Fill = new RadialGradientBrush(K.C("#3C404A"), K.C("#121318")) { GradientOrigin = new Point(0.35, 0.3) } });
            var ticks = new Canvas { Width = s, Height = s };
            for (int i = 0; i < 40; i++)
            {
                double a = i * 9 * Math.PI / 180;
                ticks.Children.Add(new Line { X1 = m + Math.Cos(a) * (m - 5), Y1 = m + Math.Sin(a) * (m - 5), X2 = m + Math.Cos(a) * (m - 1.5), Y2 = m + Math.Sin(a) * (m - 1.5), Stroke = K.B(K.C("#4C515D")), StrokeThickness = 1.2 });
            }
            g.Children.Add(ticks);
            g.Children.Add(new Ellipse { Width = s * 0.68, Height = s * 0.68, Fill = new LinearGradientBrush(K.C("#32353E"), K.C("#1B1D23"), 60), Stroke = K.B(K.C("#42464F")), StrokeThickness = 1 });
            g.Children.Add(new Ellipse { Width = 4, Height = 4, Fill = K.B(K.Accent), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, s * 0.22, 0, 0) });
            var ring = new Ellipse { Stroke = K.B(K.Accent), StrokeThickness = 2, Opacity = 0 };
            g.Children.Add(ring);
            g.MouseEnter += (a, e) => K.Fade(ring, 1, 120);
            g.MouseLeave += (a, e) => K.Fade(ring, 0, 200);
            g.MouseLeftButtonUp += (a, e) => { e.Handled = true; goPage(1); };
            return g;
        }

        FrameworkElement BuildScreen()
        {
            double w = U - Gap, h = 3 * U - Gap, iw = w - 12;
            var face = new Grid();
            screenImg = new Image { Stretch = Stretch.Fill, Visibility = Visibility.Collapsed };
            RenderOptions.SetBitmapScalingMode(screenImg, BitmapScalingMode.HighQuality);
            face.Children.Add(screenImg);
            clockTime = K.T("", 12, K.Text, FontWeights.SemiBold); clockTime.HorizontalAlignment = HorizontalAlignment.Center; clockTime.TextWrapping = TextWrapping.NoWrap;
            clockDate = K.T("", 7, K.Sub); clockDate.HorizontalAlignment = HorizontalAlignment.Center; clockDate.TextWrapping = TextWrapping.NoWrap;
            screenClock = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            screenClock.Children.Add(clockTime); screenClock.Children.Add(clockDate);
            face.Children.Add(screenClock);
            var glass = new Border { Width = iw, Height = iw * 2, CornerRadius = new CornerRadius(3), Background = K.B(K.C("#050608")), Child = face, ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 0, 0) };
            var vents = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 12) };
            for (int i = 0; i < 4; i++) vents.Children.Add(new Border { Width = 2.5, Height = 10, CornerRadius = new CornerRadius(1), Background = K.B(K.C("#30343E")), Margin = new Thickness(1.5, 0, 1.5, 0) });
            var inner = new Grid(); inner.Children.Add(glass); inner.Children.Add(vents);
            var bezel = new Border { Width = w, Height = h, CornerRadius = new CornerRadius(9), Background = K.B(K.C("#0E0F13")), BorderBrush = K.B(K.C("#2C303A")), BorderThickness = new Thickness(1), Child = inner, Cursor = Cursors.Hand };
            bezel.MouseEnter += (a, e) => bezel.BorderBrush = K.B(K.Accent);
            bezel.MouseLeave += (a, e) => bezel.BorderBrush = K.B(K.C("#2C303A"));
            bezel.MouseLeftButtonUp += (a, e) => { e.Handled = true; goPage(0); };
            return bezel;
        }

        void UpdateClock()
        {
            var now = DateTime.Now;
            clockTime.Text = now.ToString("HH:mm");
            clockDate.Text = now.ToString("ddd d MMM");
        }

        UIElement BuildEditor()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            g.ColumnDefinitions.Add(new ColumnDefinition());

            // ── nothing picked yet ──
            var el = new StackPanel();
            el.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Background = K.B(K.AccentSoft), HorizontalAlignment = HorizontalAlignment.Left, Child = K.Icon("", 20, K.Accent) });
            var et = K.T("Pick a key", 18, K.Text, FontWeights.SemiBold); et.Margin = new Thickness(0, 14, 0, 0); el.Children.Add(et);
            var es = K.T("Click any key on the keyboard above to see what Fn + that key does, and to change it.", 13, K.Sub); es.Margin = new Thickness(0, 6, 0, 0); el.Children.Add(es);
            var ed = K.T("Changes are saved inside the keyboard right away, so they work on any computer, even without this app.", 12, K.Dim); ed.Margin = new Thickness(0, 10, 0, 0); el.Children.Add(ed);
            emptyL = el;

            var er = new StackPanel();
            er.Children.Add(K.T("Good to know", 15, K.Text, FontWeights.SemiBold));
            var ers = K.T("From the Timeless65 manual, for the keys your keyboard has now.", 12.5, K.Sub); ers.Margin = new Thickness(0, 3, 0, 0); er.Children.Add(ers);
            tips = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            er.Children.Add(tips);
            Grid.SetColumn(er, 2);
            emptyR = er;

            // ── a key is picked: what it does now ──
            var sl = new StackPanel();
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            bigLegend = K.T("", 13, K.Sub, FontWeights.Medium); bigLegend.TextWrapping = TextWrapping.NoWrap;
            bigIcon = K.Icon("", 18, K.Dim); bigIcon.HorizontalAlignment = HorizontalAlignment.Right; bigIcon.VerticalAlignment = VerticalAlignment.Bottom;
            var bc = new Grid(); bc.Children.Add(bigLegend); bc.Children.Add(bigIcon);
            bigCap = new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1.5), Padding = new Thickness(9, 7, 9, 9), Child = bc };
            head.Children.Add(bigCap);
            var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            selKey = K.T("", 20, K.Text, FontWeights.SemiBold); selKey.TextWrapping = TextWrapping.NoWrap;
            hs.Children.Add(selKey);
            var cr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            selCatDot = new Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center };
            selCat = K.T("", 12.5, K.Sub); selCat.Margin = new Thickness(7, 0, 0, 0); selCat.VerticalAlignment = VerticalAlignment.Center;
            cr.Children.Add(selCatDot); cr.Children.Add(selCat);
            hs.Children.Add(cr);
            Grid.SetColumn(hs, 1); head.Children.Add(hs);
            sl.Children.Add(head);

            selFx = K.T("", 15, K.Text, FontWeights.SemiBold); selFx.Margin = new Thickness(0, 18, 0, 0); sl.Children.Add(selFx);
            selInfo = K.T("", 12.5, K.Sub); selInfo.Margin = new Thickness(0, 5, 0, 0); sl.Children.Add(selInfo);

            var cg = new Grid();
            cg.ColumnDefinitions.Add(new ColumnDefinition());
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selCame = K.T("", 12.5, K.Sub); selCame.VerticalAlignment = VerticalAlignment.Center;
            cg.Children.Add(selCame);
            var restoreKey = new Btn("Restore", "", BtnKind.Normal) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            restoreKey.Click += () => { if (sel != null && factory != null) Write(sel, factory[sel.I]); };
            Grid.SetColumn(restoreKey, 1); cg.Children.Add(restoreKey);
            cameRow = new Border { Child = cg, Margin = new Thickness(0, 14, 0, 0), Padding = new Thickness(12, 8, 8, 8), CornerRadius = new CornerRadius(10), Background = K.B(K.Bg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1) };
            sl.Children.Add(cameRow);

            warnBox = Note("", K.Warn, out warnText);
            warnBox.Margin = new Thickness(0, 12, 0, 0);
            sl.Children.Add(warnBox);

            clearBtn = new Btn("Remove", "", BtnKind.Normal) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
            clearBtn.Click += () => { if (sel != null) Write(sel, Keys.Transparent); };
            sl.Children.Add(clearBtn);
            selL = sl;

            // ── a key is picked: what it can do instead ──
            var sr = new StackPanel();
            sr.Children.Add(K.T("Change it to", 15, K.Text, FontWeights.SemiBold));
            tabSeg = new Seg(Tabs) { Margin = new Thickness(0, 12, 0, 0) };
            tabSeg.Changed += i => { tab = i; FillOptions(); };
            sr.Children.Add(tabSeg);
            tabBody = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            sr.Children.Add(tabBody);
            recorder = new Recorder("Shortcut");
            recorder.Recorded += kc => { if (sel != null) Write(sel, kc); };
            Grid.SetColumn(sr, 2);
            selR = sr;

            // ── a second-set key is picked: built in, can't be changed ──
            var lr = new StackPanel();
            lr.Children.Add(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(12), Background = K.B(K.Card2), HorizontalAlignment = HorizontalAlignment.Left, Child = K.Icon("", 19, K.Sub) });
            var lt = K.T("Built into the keyboard", 15, K.Text, FontWeights.SemiBold); lt.Margin = new Thickness(0, 14, 0, 0); lr.Children.Add(lt);
            lockedText = K.T("", 13, K.Sub); lockedText.Margin = new Thickness(0, 6, 0, 0); lr.Children.Add(lockedText);
            var back = new Btn("Show the standard set", "", BtnKind.Normal) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 16, 0, 0) };
            back.Click += () => setSeg.Select(0, true);
            lr.Children.Add(back);
            Grid.SetColumn(lr, 2);
            lockedR = lr;

            g.Children.Add(el); g.Children.Add(er); g.Children.Add(sl); g.Children.Add(sr); g.Children.Add(lr);
            editor = K.Card(null, null, g);
            return editor;
        }

        UIElement BuildSheet()
        {
            var sp = new StackPanel();
            var head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ht = new StackPanel();
            ht.Children.Add(K.T("All Fn shortcuts", 15, K.Text, FontWeights.SemiBold));
            sheetCount = K.T("", 12.5, K.Sub); sheetCount.Margin = new Thickness(0, 3, 0, 0);
            ht.Children.Add(sheetCount);
            head.Children.Add(ht);
            restoreAll = new Btn("Restore all", "", BtnKind.Normal) { VerticalAlignment = VerticalAlignment.Center, ToolTip = "Put every Fn key back to how it came" };
            restoreAll.Click += RestoreAll;
            Grid.SetColumn(restoreAll, 1); head.Children.Add(restoreAll);
            sp.Children.Add(head);
            sheetCols = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) sheetCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
                sheetCols.ColumnDefinitions.Add(new ColumnDefinition());
            }
            sp.Children.Add(sheetCols);
            return K.Card(null, null, sp);
        }

        /// <summary>Small boxed message with an icon (info or warning).</summary>
        static Border Note(string glyph, Color c, out TextBlock text)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = K.Icon(glyph, 14, c); ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(0, 2, 10, 0);
            g.Children.Add(ic);
            text = K.T("", 12.5, K.Text); Grid.SetColumn(text, 1); g.Children.Add(text);
            return new Border { Background = K.B(K.Mix(K.CardBg, c, 0.08)), BorderBrush = K.B(K.Mix(K.Line, c, 0.35)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Child = g };
        }

        /// <summary>A small keycap with text, used for key names in lists.</summary>
        static Border MiniCap(string text, double size)
        {
            var t = K.T(text, size, K.Sub, FontWeights.Medium); t.TextWrapping = TextWrapping.NoWrap; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            return new Border { MinWidth = 28, Height = 22, CornerRadius = new CornerRadius(6), Background = K.B(K.Card2), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), Padding = new Thickness(6, 0, 6, 0), Child = t, VerticalAlignment = VerticalAlignment.Center };
        }

        // ───────────── state ─────────────

        /// <summary>A key "has an Fn shortcut" when its Fn-layer code differs from its normal one and isn't transparent.</summary>
        bool HasFn(int i) { return fn[i] != Keys.Transparent && fn[i] != 0 && fn[i] != normal[i]; }

        /// <summary>Transparent means "same as the normal key", so compare what the key actually does.</summary>
        int Norm(int kc, int i) { return kc == Keys.Transparent ? normal[i] : kc; }

        bool Changed(int i) { return factory != null && Norm(factory[i], i) != Norm(fn[i], i); }

        bool IsSecondKey(KeyDef d) { return second && d != null && d.R == 1 && d.C >= 1 && d.C <= 12; }

        /// <summary>What the drawing shows on a key: the second set on the number row when that view is on, otherwise the Fn layer.</summary>
        FnFx FxAt(KeyDef d)
        {
            if (d.Locked) return null;
            if (IsSecondKey(d)) return FnCatalog.SecondSet[d.C - 1];
            return HasFn(d.I) ? FnCatalog.Describe(fn[d.I]) : null;
        }

        string NameOf(int kc, int i)
        {
            int n = Norm(kc, i);
            return n == normal[i] ? "nothing extra (types " + Keys.Name(normal[i]) + ")" : FnCatalog.Describe(n).Title;
        }

        /// <summary>Normal legends of the keys whose Fn function is kc, e.g. "Q / W".</summary>
        string KeysWith(int kc)
        {
            var ks = Layout.Where(d => !d.Locked && fn[d.I] == kc).Select(d => d.Label).ToList();
            return ks.Count == 0 ? null : string.Join(" / ", ks);
        }

        /// <summary>Called when the page becomes visible: reads the Fn layer (quietly again on later visits).</summary>
        public void Shown()
        {
            UpdateClock();
            if (busy) return;
            bool quiet = loaded;
            busy = true;
            if (!quiet)
            {
                overlay.BeginAnimation(UIElement.OpacityProperty, null);   // a finished fade would otherwise keep it hidden
                overlay.Visibility = Visibility.Visible; overlay.Opacity = 1; overlay.IsHitTestVisible = true;
                ((TextBlock)overlay.Child).Text = "Reading the Fn shortcuts from your keyboard…";
            }
            int slot = Math.Max(0, Math.Min(1, Store.Settings.I("activeSlot", 0)));
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int[] n0 = null, n1 = null, fac = null;
                try
                {
                    using (var v = Via.Open()) { n0 = v.ReadLayer(0); n1 = v.ReadLayer(FnLayer); }
                    // remember how the Fn layer came from the factory (first time only, before any change)
                    if (!File.Exists(FactoryPath))
                    {
                        Directory.CreateDirectory(Store.Dir);
                        File.WriteAllText(FactoryPath, string.Join(" ", n1.Select(x => x.ToString("X4"))));
                    }
                    fac = File.ReadAllText(FactoryPath).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => Convert.ToInt32(s, 16)).ToArray();
                    if (fac.Length != 128) fac = null;
                    if (!quiet) Store.Log("fn layer read");
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn read: " + ex); }
                var face = ShotArg("--clock") ? null : LoadScreenFace(slot);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    // the drawing's screen shows the picture last sent to the keyboard, or a clock when there is none
                    screenImg.Source = face;
                    screenImg.Visibility = face != null ? Visibility.Visible : Visibility.Collapsed;
                    screenClock.Visibility = face != null ? Visibility.Collapsed : Visibility.Visible;
                    if (err != null)
                    {
                        if (quiet) return;
                        ((TextBlock)overlay.Child).Text = "Couldn't read the keyboard: " + err + "\nConnect it with the USB cable, then open this page again.";
                        return;
                    }
                    normal = n0; fn = n1; factory = fac;
                    if (!quiet) { K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false; }
                    loaded = true;
                    Refresh();
                    if (!quiet) ApplyShotArgs();
                }));
            });
        }

        public void Invalidate() { if (!busy) loaded = false; }

        /// <summary>The first frame last sent to the screen the keyboard shows, for the drawing (null if none).</summary>
        static BitmapSource LoadScreenFace(int slot)
        {
            try
            {
                var p = System.IO.Path.Combine(Store.Dir, "screen" + (slot + 1) + ".sent");
                if (!File.Exists(p)) return null;
                var f = new byte[Keyboard.FrameBytes];
                using (var s = File.OpenRead(p))
                    for (int got = 0; got < f.Length; )
                    {
                        int n = s.Read(f, got, f.Length - got);
                        if (n <= 0) return null;
                        got += n;
                    }
                return Render.From565(f);
            }
            catch { return null; }
        }

        static bool ShotArg(string name) { var a = Environment.GetCommandLineArgs(); return a.Contains("--shot") && a.Contains(name); }

        /// <summary>Test hooks for screenshots: --shot … --fn [--second] [--select row,col] [--tab n] [--bottom] [--clock].</summary>
        void ApplyShotArgs()
        {
            var a = Environment.GetCommandLineArgs().ToList();
            if (!a.Contains("--shot")) return;
            if (a.Contains("--second")) setSeg.Select(1, true);
            int ix = a.IndexOf("--select"), r, c, t;
            if (ix >= 0 && ix + 1 < a.Count)
            {
                var p = a[ix + 1].Split(',');
                if (p.Length == 2 && int.TryParse(p[0], out r) && int.TryParse(p[1], out c))
                {
                    var d = Layout.FirstOrDefault(k => k.R == r && k.C == c);
                    if (d != null) Select(d);
                }
            }
            ix = a.IndexOf("--tab");
            if (ix >= 0 && ix + 1 < a.Count && int.TryParse(a[ix + 1], out t) && t >= 0 && t < Tabs.Length) tabSeg.Select(t, true);
            if (a.Contains("--bottom")) Dispatcher.BeginInvoke(new Action(() => sv.ScrollToEnd()), DispatcherPriority.Loaded);
        }

        void Select(KeyDef d)
        {
            sel = d;
            if (d != null && !IsSecondKey(d))
            {
                int t = TabOf(fn[d.I]);
                if (t >= 0 && t != tab) { tab = t; tabSeg.Select(t, false); }
            }
            Refresh();
            if (d != null) Dispatcher.BeginInvoke(new Action(RevealEditor), DispatcherPriority.Loaded);
        }

        /// <summary>The editor tab that offers this keycode (-1: none, keep the current tab).</summary>
        static int TabOf(int kc)
        {
            if (FnCatalog.MediaOpts.Contains(kc)) return 0;
            if (FnCatalog.WindowsOpts.Contains(kc)) return 1;
            if (FnCatalog.KeyOpts.Contains(kc) || FnCatalog.FKeyOpts.Contains(kc)) return 2;
            if (FnCatalog.LightOpts.Contains(kc)) return 3;
            if (FnCatalog.KeyboardOpts.Contains(kc)) return 4;
            if (kc != Keys.Transparent && kc != 0 && kc < 0x2000) return 5;
            return -1;
        }

        /// <summary>Scrolls just enough to bring the editor into view after a key is picked.</summary>
        void RevealEditor()
        {
            if (!IsVisible || editor.ActualHeight <= 0) return;
            double top = editor.TranslatePoint(new Point(0, 0), page).Y;
            double want = top + Math.Min(editor.ActualHeight, 380) - sv.ViewportHeight + 12;
            // keep the picked key itself on screen too
            var cap = caps.FirstOrDefault(c => c.Key == sel);
            if (cap != null) want = Math.Min(want, cap.Root.TranslatePoint(new Point(0, 0), page).Y - 12);
            if (top < sv.VerticalOffset) ScrollTo(Math.Max(0, top - 16));
            else if (want > sv.VerticalOffset + 2) ScrollTo(Math.Min(want, sv.ScrollableHeight));
        }

        EventHandler scrolling;

        /// <summary>Smooth scroll (ease-out, about 0.3 s).</summary>
        void ScrollTo(double to)
        {
            if (scrolling != null) CompositionTarget.Rendering -= scrolling;
            double from = sv.VerticalOffset;
            var start = DateTime.Now;
            EventHandler step = null;
            step = (s, e) =>
            {
                double t = Math.Min(1, (DateTime.Now - start).TotalMilliseconds / 280.0), k = 1 - Math.Pow(1 - t, 3);
                sv.ScrollToVerticalOffset(from + (to - from) * k);
                if (t >= 1) { CompositionTarget.Rendering -= step; scrolling = null; }
            };
            scrolling = step;
            CompositionTarget.Rendering += step;
        }

        void Refresh()
        {
            foreach (var c in caps) PaintCap(c);
            PlaceHalo();
            RefreshLegend();
            RefreshEditor();
            RefreshSheet();
            RefreshExtras();
        }

        void PaintCap(Cap c)
        {
            var d = c.Key;
            if (d.Locked) return;
            var fx = FxAt(d);
            bool changed = !IsSecondKey(d) && Changed(d.I);
            Color border;
            if (fx != null)
            {
                var cc = FnCatalog.ColorOf(fx.Cat);
                c.Rest = K.Mix(K.Card2, cc, 0.16); border = K.Mix(K.Line, cc, 0.5);
                c.Icon.Text = fx.Glyph ?? ""; c.Icon.Foreground = K.B(cc);
                c.Label.Text = fx.Short;
                c.Label.FontSize = FitSize(fx.Short, d.W * U - Gap - 15 - (changed ? 8 : 0));
                c.Legend.Foreground = K.B(K.Sub);
                c.Root.ToolTip = "Fn + " + d.Label + ": " + fx.Title + (IsSecondKey(d) ? " (second set)" : "");
            }
            else
            {
                c.Rest = K.C("#181A20"); border = K.C("#25282F");
                c.Icon.Text = ""; c.Label.Text = "";
                c.Legend.Foreground = K.B(K.Dim);
                c.Root.ToolTip = "Fn + " + d.Label + ": nothing extra";
            }
            c.Hover = K.Mix(c.Rest, Colors.White, 0.07);
            c.Bg.BeginAnimation(SolidColorBrush.ColorProperty, null);
            c.Bg.Color = c.Root.IsMouseOver ? c.Hover : c.Rest;
            bool isSel = d == sel;
            c.Root.BorderBrush = K.B(isSel ? K.Text : border);
            c.Dot.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
            c.Label.Margin = new Thickness(0, 0, changed ? 8 : 0, 0);
        }

        static readonly Typeface LabelFace = new Typeface(K.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        /// <summary>Font size for a keycap label: 11, or smaller when one of its words is too wide to fit (so words don't break in the middle).</summary>
        static double FitSize(string s, double width)
        {
            double widest = s.Split(' ').Max(w => new FormattedText(w, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LabelFace, 11, Brushes.White, 1.0).WidthIncludingTrailingWhitespace);
            return widest <= width ? 11 : Math.Max(8.5, Math.Floor(11 * width / widest * 2) / 2);
        }

        /// <summary>Glow behind the selected key.</summary>
        void PlaceHalo()
        {
            if (sel == null) { halo.Visibility = Visibility.Collapsed; return; }
            halo.Width = sel.W * U - Gap + 6; halo.Height = U - Gap + 6;
            Canvas.SetLeft(halo, sel.X * U - 3); Canvas.SetTop(halo, sel.Y * U - 3);
            halo.Visibility = Visibility.Visible;
        }

        void RefreshLegend()
        {
            legend.Children.Clear();
            var cats = Layout.Select(FxAt).Where(f => f != null).Select(f => f.Cat).Distinct().OrderBy(c => c).ToList();
            foreach (var c in cats) legend.Children.Add(LegendItem(FnCatalog.ColorOf(c), FnCatalog.CatNames[(int)c], false));
            if (!second && Layout.Any(d => !d.Locked && Changed(d.I))) legend.Children.Add(LegendItem(K.Accent, "Changed by you", true));
        }

        static UIElement LegendItem(Color c, string text, bool dot)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 0, 9, 4) };
            if (dot) sp.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = K.B(c), VerticalAlignment = VerticalAlignment.Center });
            else sp.Children.Add(new Border { Width = 13, Height = 13, CornerRadius = new CornerRadius(3.5), Background = K.B(K.Mix(K.Card2, c, 0.3)), BorderBrush = K.B(K.Mix(K.Line, c, 0.75)), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center });
            var t = K.T(text, 12, K.Sub); t.Margin = new Thickness(7, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap;
            sp.Children.Add(t);
            return sp;
        }

        void RefreshEditor()
        {
            bool has = sel != null && loaded;
            emptyL.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
            emptyR.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
            selL.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            if (!has) { selR.Visibility = Visibility.Collapsed; lockedR.Visibility = Visibility.Collapsed; RefreshTips(); return; }

            int i = sel.I;
            bool ro = IsSecondKey(sel);
            var fx = FxAt(sel);
            var cc = fx != null ? FnCatalog.ColorOf(fx.Cat) : K.Dim;
            bigLegend.Text = sel.Label;
            bigIcon.Text = fx != null ? fx.Glyph ?? "" : ""; bigIcon.Foreground = K.B(cc);
            bigCap.Background = K.B(fx != null ? K.Mix(K.Card2, cc, 0.16) : K.C("#181A20"));
            bigCap.BorderBrush = K.B(fx != null ? K.Mix(K.Line, cc, 0.5) : K.Line);
            selKey.Text = "Fn + " + sel.Label;
            selCatDot.Fill = K.B(cc);
            selCat.Text = fx == null ? "No Fn shortcut" : (ro ? "Second set · " : "") + FnCatalog.CatNames[(int)fx.Cat];
            selFx.Text = fx != null ? fx.Title : "Types " + Keys.Name(normal[i]) + ", the same as without Fn";
            selInfo.Text = fx != null ? fx.Info ?? "" : "Pick something on the right to give Fn + " + sel.Label + " a job.";
            selInfo.Visibility = selInfo.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

            bool changed = !ro && Changed(i);
            cameRow.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
            if (changed) selCame.Text = "Came with: " + NameOf(factory[i], i);
            string w = ro ? null : UniqueWarning(sel);
            warnBox.Visibility = w != null ? Visibility.Visible : Visibility.Collapsed;
            warnText.Text = w ?? "";
            clearBtn.Visibility = !ro && HasFn(i) ? Visibility.Visible : Visibility.Collapsed;
            clearBtn.Text = "Remove (types " + Keys.Name(normal[i]) + ")";

            selR.Visibility = ro ? Visibility.Collapsed : Visibility.Visible;
            lockedR.Visibility = ro ? Visibility.Visible : Visibility.Collapsed;
            if (ro)
            {
                string tk = KeysWith(0x7F09);
                lockedText.Text = "With the second set on, Fn + " + sel.Label + " does “" + fx.Title + "”. The keyboard has this set built in, so it can't be changed here. "
                    + (tk != null ? "Fn + " + tk + " switches between the two sets." : "") + "\n\nTo change what Fn + " + sel.Label + " does normally, show the standard set.";
            }
            else FillOptions();
        }

        /// <summary>A warning when the picked key holds the only copy of one of the keyboard's own functions.</summary>
        string UniqueWarning(KeyDef d)
        {
            int kc = fn[d.I];
            if (!HasFn(d.I) || kc < 0x7000 || kc >= 0x8000) return null;
            if (Layout.Any(o => o != d && !o.Locked && fn[o.I] == kc)) return null;
            if (kc == Keys.Boot) return "This is the only key that types ` ~ and that can reset the keyboard (hold 3 s). If you give it another job, Restore puts it back.";
            return "This is the only key for “" + FnCatalog.Describe(kc).Title + "”. If you give it another job, the keyboard can't do that any more until you put it back (Restore does).";
        }

        void RefreshTips()
        {
            tips.Children.Clear();
            if (!loaded) return;
            var bt = string.Join(" / ", new[] { 0x7F01, 0x7F02, 0x7F03 }.Select(KeysWith).Where(s => s != null));
            AddTip("", FnCat.Connection, bt, "Tap to switch Bluetooth device. Hold to pair a new one.");
            AddTip("", FnCat.Connection, KeysWith(0x7F00), "Tap for the 2.4 GHz receiver. Hold to pair it again.");
            AddTip("", FnCat.System, KeysWith(0x7F09), "Switches Fn + 1 … = to the second set (media, volume, backlight) and back.");
            AddTip("", FnCat.System, KeysWith(0x7F08), "Windows / macOS mode. In macOS mode Win and Alt swap places.");
            AddTip("", FnCat.System, KeysWith(Keys.Boot), "Tap to type ` ~. Hold 3 seconds to reset the keyboard to factory settings.");
            AddTip("", FnCat.Lighting, KeysWith(0x7823), "Changes the backlight colour. Only the keyboard can do this.");
            AddTip("", FnCat.System, KeysWith(Switcher.KeyNextPreset), "Switches the knob to its next preset (while this app is running).");
            if (tips.Children.Count == 0) tips.Children.Add(K.T("None of the keyboard's own functions are on a key right now.", 12.5, K.Dim));
        }

        void AddTip(string glyph, FnCat cat, string keys, string text)
        {
            if (string.IsNullOrEmpty(keys)) return;
            var g = new Grid { Margin = new Thickness(0, 0, 0, 11) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var ic = K.Icon(glyph, 15, FnCatalog.ColorOf(cat)); ic.HorizontalAlignment = HorizontalAlignment.Left; ic.VerticalAlignment = VerticalAlignment.Top; ic.Margin = new Thickness(0, 1, 0, 0);
            g.Children.Add(ic);
            var k = K.T("Fn + " + keys, 13, K.Text, FontWeights.SemiBold); Grid.SetColumn(k, 1); g.Children.Add(k);
            var t = K.T(text, 12.5, K.Sub); Grid.SetColumn(t, 2); g.Children.Add(t);
            tips.Children.Add(g);
        }

        void FillOptions()
        {
            tabBody.Children.Clear();
            if (sel == null || !loaded) return;
            int cur = fn[sel.I];
            if (tab == 5)
            {
                tabBody.Children.Add(recorder);
                var h = K.T("Click the box, then press a key or shortcut on your PC keyboard, for example Ctrl + Shift + T.", 12, K.Dim); h.Margin = new Thickness(2, 2, 0, 0);
                tabBody.Children.Add(h);
                recorder.Show(cur);
                return;
            }
            int[] list = tab == 0 ? FnCatalog.MediaOpts : tab == 1 ? FnCatalog.WindowsOpts : tab == 2 ? FnCatalog.KeyOpts : tab == 3 ? FnCatalog.LightOpts : FnCatalog.KeyboardOpts;
            var grid = new UniformGrid { Columns = 3 };
            foreach (int kc in list) grid.Children.Add(OptionTile(FnCatalog.Describe(kc), kc == cur, tab == 2));
            tabBody.Children.Add(grid);
            if (tab == 2)
            {
                var fl = K.T("Function keys", 12.5, K.Sub, FontWeights.Medium); fl.Margin = new Thickness(2, 6, 0, 8);
                tabBody.Children.Add(fl);
                var fg = new UniformGrid { Columns = 10 };
                foreach (int kc in FnCatalog.FKeyOpts) fg.Children.Add(FChip(kc, kc == cur));
                tabBody.Children.Add(fg);
            }
        }

        Border OptionTile(FnFx fx, bool current, bool keyCap)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            UIElement ic = keyCap ? (UIElement)MiniCap(fx.Short, 10.5) : new Border { Width = 20, Child = K.Icon(fx.Glyph ?? "", 14, FnCatalog.ColorOf(fx.Cat)) };
            row.Children.Add(ic);
            var t = K.T(fx.Title, 12.5, K.Text, FontWeights.Medium);
            t.Margin = new Thickness(9, 0, 0, 0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(t, 1); row.Children.Add(t);
            if (current) { var ck = K.Icon("", 12, K.Accent); ck.Margin = new Thickness(6, 0, 0, 0); Grid.SetColumn(ck, 2); row.Children.Add(ck); }
            var rest = current ? K.AccentSoft : K.Bg;
            var bg = K.B(rest);
            var b = new Border { Background = bg, BorderBrush = K.B(current ? K.Accent : K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, keyCap ? 6 : 9, 10, keyCap ? 6 : 9), Margin = new Thickness(0, 0, 8, 8), Child = row, Cursor = Cursors.Hand, ToolTip = fx.Info ?? fx.Title };
            b.MouseEnter += (s, e) => K.Tint(bg, K.Mix(rest, Colors.White, 0.06), 100);
            b.MouseLeave += (s, e) => K.Tint(bg, rest, 150);
            b.MouseLeftButtonUp += (s, e) => { if (sel != null) Write(sel, fx.Code); };
            return b;
        }

        Border FChip(int kc, bool current)
        {
            var t = K.T(Keys.Name(kc), 12, current ? K.Text : K.Sub, FontWeights.Medium); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap;
            var rest = current ? K.AccentSoft : K.Bg;
            var bg = K.B(rest);
            var b = new Border { Height = 32, Background = bg, BorderBrush = K.B(current ? K.Accent : K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 6), Child = t, Cursor = Cursors.Hand };
            b.MouseEnter += (s, e) => K.Tint(bg, K.Mix(rest, Colors.White, 0.06), 100);
            b.MouseLeave += (s, e) => K.Tint(bg, rest, 150);
            b.MouseLeftButtonUp += (s, e) => { if (sel != null) Write(sel, kc); };
            return b;
        }

        void RefreshSheet()
        {
            var groups = new Dictionary<int, List<SheetRow>>();
            Action<int, SheetRow> add = (g, r) => { List<SheetRow> l; if (!groups.TryGetValue(g, out l)) groups[g] = l = new List<SheetRow>(); l.Add(r); };
            bool fRange = loaded && Enumerable.Range(1, 12).All(c => fn[16 + c] == 0x3A + c - 1);
            int count = 0, changedCount = 0;
            foreach (var d in Layout)
            {
                if (d.Locked) continue;
                if (Changed(d.I)) changedCount++;
                if (!HasFn(d.I)) continue;
                count++;
                var dd = d;
                if (fRange && d.R == 1 && d.C >= 1 && d.C <= 12)
                {
                    if (d.C == 1) add((int)FnCat.Key, new SheetRow { Chip = "1 – =", Title = "F1 – F12", Tint = FnCatalog.ColorOf(FnCat.Key), Click = () => Select(dd) });
                    continue;
                }
                var fx = FnCatalog.Describe(fn[d.I]);
                add((int)fx.Cat, new SheetRow { Chip = d.Label, Title = fx.Title, Glyph = fx.Glyph, Tint = FnCatalog.ColorOf(fx.Cat), Changed = Changed(d.I), Click = () => Select(dd) });
            }
            if (loaded)
            {
                // the knob's Fn actions live on the same layer (press at (1,15), turning at (7,14) / (7,15))
                int press = fn[1 * 16 + 15], ccw = fn[7 * 16 + 14], cw = fn[7 * 16 + 15];
                Action knob = () => goPage(1);
                add(100, new SheetRow { Chip = "Turn", Title = KnobTurnName(ccw, cw), Glyph = "", Tint = K.Sub, Click = knob });
                add(100, new SheetRow { Chip = "Press", Title = KnobPressName(press), Glyph = "", Tint = K.Sub, Click = knob });
            }

            sheetCount.Text = !loaded ? "" : count + " shortcuts" + (changedCount > 0 ? " · " + changedCount + " changed by you" : "") + ". Click one to change it.";
            restoreAll.IsEnabled = loaded && factory != null && changedCount > 0;

            // spread the groups over three columns of about the same height (biggest group first, each into the
            // shortest column), then keep the manual's order inside each column and from column to column
            var cols = new List<int>[] { new List<int>(), new List<int>(), new List<int>() };
            var height = new double[3];
            foreach (var key in groups.Keys.OrderByDescending(k => groups[k].Count).ThenBy(k => k))
            {
                int ci = Array.IndexOf(height, height.Min());
                cols[ci].Add(key);
                height[ci] += groups[key].Count + 2;
            }
            sheetCols.Children.Clear();
            int n = 0;
            foreach (var col in cols.Where(c => c.Count > 0).OrderBy(c => c.Min()))
            {
                var sp = new StackPanel();
                foreach (var key in col.OrderBy(k => k))
                    sp.Children.Add(SheetGroup(key == 100 ? "Knob, with Fn" : FnCatalog.CatNames[key], key == 100 ? K.Sub : FnCatalog.ColorOf((FnCat)key), groups[key]));
                Grid.SetColumn(sp, 2 * n++);
                sheetCols.Children.Add(sp);
            }
        }

        UIElement SheetGroup(string title, Color tint, List<SheetRow> rows)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            h.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = K.B(tint), VerticalAlignment = VerticalAlignment.Center });
            var ht = K.T(title, 12.5, tint, FontWeights.SemiBold); ht.Margin = new Thickness(8, 0, 0, 0); ht.VerticalAlignment = VerticalAlignment.Center;
            h.Children.Add(ht);
            sp.Children.Add(h);
            foreach (var r in rows)
            {
                var rr = r;
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var chip = MiniCap(r.Chip, 11); chip.HorizontalAlignment = HorizontalAlignment.Left;
                g.Children.Add(chip);
                var t = K.T(r.Title, 12.5, K.Text, FontWeights.Medium); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(t, 1); g.Children.Add(t);
                if (r.Changed)
                {
                    var dot = new Ellipse { Width = 6, Height = 6, Fill = K.B(K.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 2, 0), ToolTip = "Changed by you" };
                    Grid.SetColumn(dot, 2); g.Children.Add(dot);
                }
                var bg = K.B(K.Clear);
                var row = new Border { Child = g, Padding = new Thickness(6, 4, 8, 4), Margin = new Thickness(-6, 0, 0, 2), CornerRadius = new CornerRadius(8), Background = bg, Cursor = Cursors.Hand };
                row.MouseEnter += (s, e) => K.Tint(bg, K.Hover, 90);
                row.MouseLeave += (s, e) => K.Tint(bg, K.Clear, 150);
                row.MouseLeftButtonUp += (s, e) => rr.Click();
                sp.Children.Add(row);
            }
            return sp;
        }

        static string KnobTurnName(int ccw, int cw)
        {
            if (ccw == Switcher.KeyLeft && cw == Switcher.KeyRight) return "Switch windows";
            return Keys.Name(ccw) + " / " + Keys.Name(cw);
        }

        static string KnobPressName(int kc)
        {
            return kc == Switcher.AssistKey(1) && Switcher.Assist[1] != 0 ? Keys.Name(Switcher.Assist[1]) : Keys.Name(kc);
        }

        void RefreshExtras()
        {
            string tk = loaded ? KeysWith(0x7F09) : null;
            setSeg.SetText(1, tk != null ? "Second set (Fn + " + tk + ")" : "Second set");
            secondNote.Visibility = second ? Visibility.Visible : Visibility.Collapsed;
            secondText.Text = (tk != null ? "Fn + " + tk + " on the keyboard switches" : "The keyboard can switch") + " Fn + 1 … = between the standard set and this second set (from the manual). "
                + "The second set is built into the keyboard, so it can't be changed here.";

            knobView.ToolTip = !loaded ? "The knob. Click to set it up on the Knob page."
                : "The knob, with Fn held: turn = " + KnobTurnName(fn[7 * 16 + 14], fn[7 * 16 + 15]) + ", press = " + KnobPressName(fn[1 * 16 + 15]) + ".\nClick to change it on the Knob page.";
            var parts = new List<string>();
            string b = loaded ? KeysWith(0x7F07) : null, en = loaded ? KeysWith(0x7F06) : null;
            if (b != null) parts.Add("Fn + " + b + " turns the animation off and on");
            if (en != null) parts.Add("Fn + " + en + " switches what it shows");
            screenView.ToolTip = "The screen" + (parts.Count > 0 ? ". " + string.Join(", ", parts) + "." : ".") + "\nClick to change the picture on the Screen page.";
        }

        // ───────────── device ─────────────

        void Write(KeyDef d, int kc)
        {
            if (busy || !loaded || d.Locked) return;
            int i = d.I;
            if (fn[i] == kc) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int got = -1;
                try
                {
                    using (var v = Via.Open()) { v.SetKeyBuf(FnLayer, d.R, d.C, kc); got = v.GetKeyBuf(FnLayer, d.R, d.C); }
                    if (got != kc) err = "the keyboard didn't keep it";
                    Store.Log(string.Format("fn set ({0},{1}) {2:X4} -> {3:X4}{4}", d.R, d.C, fn[i], got, err == null ? "" : " FAILED"));
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn set: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (got >= 0) fn[i] = got;
                    Refresh();
                    if (err != null) toast("Couldn't save: " + err);
                    else toast(HasFn(i) ? "Fn + " + d.Label + " → " + FnCatalog.Describe(got).Title : "Fn + " + d.Label + " now types " + Keys.Name(normal[i]));
                }));
            });
        }

        void RestoreAll()
        {
            if (busy || !loaded || factory == null) return;
            // only the keys on the drawing — the knob's slots (1,15), (7,14), (7,15) belong to the Knob page
            var diffs = Layout.Where(d => !d.Locked).Select(d => d.I).Where(Changed).ToList();
            if (diffs.Count == 0) { toast("All Fn keys are already as they came"); return; }
            if (!AppDialog.Ask(this, DlgKind.Question, "Restore all Fn keys?", "Put " + diffs.Count + (diffs.Count == 1 ? " changed Fn key" : " changed Fn keys") + " back to how they came from the factory?", "Restore all", "Cancel")) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null; int[] after = null;
                try
                {
                    using (var v = Via.Open())
                    {
                        foreach (int i in diffs) v.SetKeyBuf(FnLayer, i / 16, i % 16, factory[i]);
                        after = v.ReadLayer(FnLayer);
                    }
                    Store.Log("fn restore all: " + diffs.Count);
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn restore: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (after != null) fn = after;
                    Refresh();
                    toast(err == null ? "Fn keys restored" : "Couldn't restore: " + err);
                }));
            });
        }
    }
}
