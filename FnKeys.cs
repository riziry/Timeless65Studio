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

namespace T65
{
    /// <summary>"Fn keys" page: shows every Fn + key shortcut (keymap layer 1) and lets you change it.</summary>
    public class FnPage : Grid
    {
        const int FnLayer = 1;

        /// <summary>A physical key: matrix position, place on the drawing (in key units) and its normal legend.</summary>
        sealed class KeyDef { public int R, C; public double X, Y, W; public string Label; public bool Locked; }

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

        sealed class Option { public string Title, Glyph; public int Code; public Option(string t, string g, int c) { Title = t; Glyph = g; Code = c; } }

        static readonly string[] Categories = { "Media", "Windows", "Backlight", "Keyboard", "Custom" };
        static readonly Option[][] Options =
        {
            new[] {
                new Option("Play / pause", "", Keys.PlayPause), new Option("Next track", "", Keys.Next), new Option("Previous track", "", Keys.Prev),
                new Option("Stop", "", Keys.Stop), new Option("Mute", "", Keys.Mute), new Option("Volume up", "", Keys.VolUp),
                new Option("Volume down", "", Keys.VolDown), new Option("Screen brighter", "", Keys.BrightUp), new Option("Screen dimmer", "", Keys.BrightDown),
            },
            new[] {
                new Option("Show desktop", "", Keys.Win | 0x07), new Option("Lock PC", "", Keys.Win | 0x0F), new Option("Task view", "", Keys.Win | Keys.Tab),
                new Option("Screenshot", "", Keys.Win | Keys.Shift | 0x16), new Option("File Explorer", "", Keys.Win | 0x08), new Option("Settings", "", Keys.Win | 0x0C),
                new Option("Task Manager", "", Keys.Ctrl | Keys.Shift | Keys.Esc), new Option("Clipboard history", "", Keys.Win | 0x19), new Option("Emoji", "", Keys.Win | 0x37),
                new Option("Calculator", "", Keys.Calc), new Option("Desktop left", "", Keys.Win | Keys.Ctrl | Keys.Left), new Option("Desktop right", "", Keys.Win | Keys.Ctrl | Keys.Right),
            },
            Keys.Lighting.Select(kv => new Option(kv.Value, "", kv.Key)).ToArray(),
            Enumerable.Range(0, Keys.Special.Length).Select(i => new Option(Keys.Special[i], "", 0x7F00 + i)).ToArray(),
            new Option[0],
        };

        readonly Action<string> toast;
        int[] normal = new int[128], fn = new int[128], factory;
        bool loaded, busy;
        KeyDef sel;
        int cat;

        Border overlay;
        Canvas board;
        readonly Dictionary<KeyDef, Border> keyViews = new Dictionary<KeyDef, Border>();
        TextBlock selTitle, selNow, selDefault, listCount;
        Border editor, defaultRow, bootWarn;
        Btn restoreKey, noneBtn;
        Seg catSeg;
        UniformGrid optGrid;
        Recorder recorder;
        StackPanel list;

        static string FactoryPath { get { return Path.Combine(Store.Dir, "fn-layer-factory.txt"); } }

        public FnPage(Action<string> toast)
        {
            this.toast = toast;
            var sp = new StackPanel();
            sp.Children.Add(BuildBoard());

            var cols = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            cols.ColumnDefinitions.Add(new ColumnDefinition());
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
            cols.Children.Add(BuildEditor());
            var lc = BuildList(); Grid.SetColumn(lc, 2); cols.Children.Add(lc);
            sp.Children.Add(cols);

            Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) });
            var ov = K.T("Reading the Fn shortcuts from your keyboard…", 14, K.Sub, FontWeights.Medium);
            ov.HorizontalAlignment = HorizontalAlignment.Center; ov.VerticalAlignment = VerticalAlignment.Center; ov.TextAlignment = TextAlignment.Center;
            overlay = new Border { Background = K.B(K.Bg, 0.85), Child = ov };
            Children.Add(overlay);
        }

        // ───────────── layout ─────────────

        UIElement BuildBoard()
        {
            const double U = 58;
            board = new Canvas { Width = 16 * U + 4, Height = 5 * U + 4, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var kd in Layout)
            {
                var d = kd;
                var top = K.T(d.Label, 10.5, K.Dim, FontWeights.Medium); top.TextWrapping = TextWrapping.NoWrap;
                var main = K.T("", 11.5, K.Text, FontWeights.SemiBold); main.TextWrapping = TextWrapping.Wrap; main.TextTrimming = TextTrimming.CharacterEllipsis; main.LineHeight = 13; main.MaxHeight = 28;
                var sp = new StackPanel(); sp.Children.Add(top); sp.Children.Add(main);
                var bg = K.B(K.Card2);
                var b = new Border { Width = d.W * U - 5, Height = U - 5, CornerRadius = new CornerRadius(8), Background = bg, BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1.5),
                    Padding = new Thickness(7, 5, 5, 4), Child = sp, Cursor = d.Locked ? Cursors.Arrow : Cursors.Hand };
                b.MouseEnter += (s, e) => { if (!d.Locked) K.Tint(bg, K.Hover, 100); };
                b.MouseLeave += (s, e) => K.Tint(bg, K.Card2, 150);
                b.MouseLeftButtonUp += (s, e) => { if (loaded && !d.Locked) Select(d); };
                Canvas.SetLeft(b, d.X * U + 2); Canvas.SetTop(b, d.Y * U + 2);
                board.Children.Add(b); keyViews[d] = b;
            }
            var legend = K.T("Orange keys do something when you hold Fn. Click any key to change what Fn + that key does.", 12.5, K.Sub);
            legend.HorizontalAlignment = HorizontalAlignment.Center; legend.Margin = new Thickness(0, 14, 0, 0);
            var sp2 = new StackPanel(); sp2.Children.Add(board); sp2.Children.Add(legend);
            return K.Card(null, null, sp2);
        }

        UIElement BuildEditor()
        {
            var sp = new StackPanel();
            selTitle = K.T("Pick a key above", 18, K.Text, FontWeights.SemiBold);
            sp.Children.Add(selTitle);
            selNow = K.T("", 13, K.Sub); selNow.Margin = new Thickness(0, 4, 0, 0);
            sp.Children.Add(selNow);

            var dg = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            dg.ColumnDefinitions.Add(new ColumnDefinition());
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            selDefault = K.T("", 12.5, K.Dim); selDefault.VerticalAlignment = VerticalAlignment.Center;
            dg.Children.Add(selDefault);
            restoreKey = new Btn("Restore", "", BtnKind.Ghost); restoreKey.Click += () => { if (sel != null && factory != null) Write(sel, factory[sel.R * 16 + sel.C]); };
            Grid.SetColumn(restoreKey, 1); dg.Children.Add(restoreKey);
            defaultRow = new Border { Child = dg, Visibility = Visibility.Collapsed };
            sp.Children.Add(defaultRow);

            var bw = K.T("By default Fn + Esc puts the keyboard into firmware-update mode (used by the official updater). You can reassign it, and Restore puts it back.", 12, K.Text);
            bootWarn = new Border { Background = K.B(K.C("#2A2516")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 12, 9), Margin = new Thickness(0, 10, 0, 0), Child = bw, Visibility = Visibility.Collapsed };
            sp.Children.Add(bootWarn);

            sp.Children.Add(K.Gap(16));
            catSeg = new Seg(Categories);
            catSeg.Changed += i => { cat = i; FillOptions(); };
            sp.Children.Add(catSeg);
            optGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 12, 0, 0) };
            sp.Children.Add(optGrid);
            recorder = new Recorder("Shortcut") { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) };
            recorder.Recorded += kc => { if (sel != null) Write(sel, kc); };
            sp.Children.Add(recorder);

            noneBtn = new Btn("Remove — Fn + key types the normal key", "", BtnKind.Normal) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            noneBtn.Click += () => { if (sel != null) Write(sel, Keys.Transparent); };
            sp.Children.Add(noneBtn);

            editor = (Border)K.Card(null, null, sp);
            editor.IsEnabled = false; editor.Opacity = 0.55;
            catSeg.Select(0, false); FillOptions();
            return editor;
        }

        UIElement BuildList()
        {
            var sp = new StackPanel();
            listCount = K.T("", 12.5, K.Sub);
            sp.Children.Add(listCount);
            list = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            sp.Children.Add(list);
            var all = new Btn("Restore all Fn keys", "", BtnKind.Normal) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 0) };
            all.Click += RestoreAll;
            sp.Children.Add(all);
            return K.Card("All Fn shortcuts", null, sp);
        }

        void FillOptions()
        {
            optGrid.Children.Clear();
            recorder.Visibility = cat == 4 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var o in Options[cat])
            {
                var op = o;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(K.Icon(o.Glyph, 14, K.Accent));
                var t = K.T(o.Title, 12.5, K.Text, FontWeights.Medium); t.Margin = new Thickness(8, 0, 0, 0); t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(t);
                var bg = K.B(K.Bg);
                bool cur = sel != null && fn[sel.R * 16 + sel.C] == o.Code;
                var b = new Border { Background = bg, BorderBrush = K.B(cur ? K.Accent : K.Line), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 9, 8, 9), Margin = new Thickness(0, 0, 8, 8), Child = row, Cursor = Cursors.Hand, ToolTip = o.Title };
                b.MouseEnter += (s, e) => K.Tint(bg, K.Card2, 100);
                b.MouseLeave += (s, e) => K.Tint(bg, K.Bg, 150);
                b.MouseLeftButtonUp += (s, e) => { if (sel != null) Write(sel, op.Code); };
                optGrid.Children.Add(b);
            }
        }

        // ───────────── state ─────────────

        /// <summary>A key "has an Fn action" when its Fn-layer code differs from the normal one and isn't transparent.</summary>
        bool HasFn(KeyDef d) { int i = d.R * 16 + d.C; return fn[i] != Keys.Transparent && fn[i] != normal[i] && fn[i] != 0; }

        public void Shown()
        {
            if (loaded || busy) return;
            busy = true;
            overlay.Visibility = Visibility.Visible; overlay.Opacity = 1; overlay.IsHitTestVisible = true;
            ((TextBlock)overlay.Child).Text = "Reading the Fn shortcuts from your keyboard…";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    using (var v = Via.Open()) { normal = v.ReadLayer(0); fn = v.ReadLayer(FnLayer); }
                    // remember how the Fn layer came from the factory (first time only, before any change)
                    if (!File.Exists(FactoryPath))
                    {
                        Directory.CreateDirectory(Store.Dir);
                        File.WriteAllText(FactoryPath, string.Join(" ", fn.Select(x => x.ToString("X4"))));
                    }
                    factory = File.ReadAllText(FactoryPath).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => Convert.ToInt32(s, 16)).ToArray();
                    if (factory.Length != 128) factory = null;
                    Store.Log("fn layer read: " + Layout.Count(HasFn) + " shortcuts");
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn read: " + ex); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    busy = false;
                    if (err != null) { ((TextBlock)overlay.Child).Text = "Couldn't read the keyboard: " + err + "\nConnect it with the USB cable, then open this page again."; return; }
                    loaded = true;
                    K.Fade(overlay, 0, 250); overlay.IsHitTestVisible = false;
                    Refresh();
                }));
            });
        }

        public void Invalidate() { if (!busy) loaded = false; }

        void Refresh()
        {
            foreach (var kv in keyViews)
            {
                var d = kv.Key; var b = kv.Value; int i = d.R * 16 + d.C;
                var sp = (StackPanel)b.Child; var main = (TextBlock)sp.Children[1];
                bool has = HasFn(d);
                main.Text = d.Locked ? "hold" : has ? Short(fn[i]) : "";
                b.BorderBrush = K.B(d == sel ? K.Text : has ? K.Accent : d.Locked ? K.AccentSoft : K.Line);
                b.BorderThickness = new Thickness(d == sel ? 2.5 : 1.5);
                main.Foreground = K.B(has ? K.Text : K.Dim);
                b.ToolTip = d.Locked ? "Fn — hold it to use the shortcuts" : "Fn + " + d.Label + ": " + (has ? Keys.Name(fn[i]) : "nothing extra");
            }
            // list
            list.Children.Clear();
            var used = Layout.Where(HasFn).ToList();
            listCount.Text = used.Count + " shortcuts. Click one to edit it.";
            foreach (var d in used)
            {
                var dd = d; int i = d.R * 16 + d.C;
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                var k = K.T("Fn + " + d.Label, 12.5, K.Sub, FontWeights.Medium); k.TextWrapping = TextWrapping.NoWrap; g.Children.Add(k);
                bool changed = factory != null && factory[i] != fn[i];
                var v = K.T(Keys.Name(fn[i]) + (changed ? "  •" : ""), 12.5, changed ? K.Accent : K.Text, FontWeights.Medium); v.TextWrapping = TextWrapping.NoWrap; v.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(v, 1); g.Children.Add(v);
                var row = new Border { Child = g, Padding = new Thickness(8, 6, 8, 6), CornerRadius = new CornerRadius(8), Background = K.B(dd == sel ? K.Hover : K.Clear), Cursor = Cursors.Hand };
                row.MouseLeftButtonUp += (s, e) => Select(dd);
                list.Children.Add(row);
            }
            UpdateEditor();
        }

        static string Short(int kc)
        {
            if (kc >= 0x7820 && kc <= 0x782A)
            {
                string[] s = { "Light", "Effect +", "Effect −", "Hue +", "Hue −", "Sat +", "Sat −", "Light +", "Light −", "Speed +", "Speed −" };
                return s[kc - 0x7820];
            }
            if (kc >= 0x7F00 && kc < 0x7F00 + Keys.Special.Length)
            {
                string[] s = { "2.4G", "BT 1", "BT 2", "BT 3", "Win lock", "Delay", "Screen set", "Screen", "Mac", "F-keys swap", "Trend", "LEDs off", "Test", "Win+Tab", "Win+E" };
                return s[kc - 0x7F00];
            }
            if (kc == Keys.Boot) return "Update";
            var n = Keys.Name(kc);
            return n.Replace("Ctrl + ", "Ctrl+").Replace("Shift + ", "Shift+").Replace("Alt + ", "Alt+").Replace("Win + ", "Win+");
        }

        void Select(KeyDef d)
        {
            sel = d;
            Refresh();
        }

        void UpdateEditor()
        {
            bool on = sel != null && loaded;
            editor.IsEnabled = on; editor.Opacity = on ? 1 : 0.55;
            if (!on) return;
            int i = sel.R * 16 + sel.C;
            selTitle.Text = "Fn + " + sel.Label;
            selNow.Text = HasFn(sel) ? "Now: " + Keys.Name(fn[i]) : "Now: nothing extra (types " + sel.Label + ")";
            bool hasFactory = factory != null;
            int def = hasFactory ? factory[i] : fn[i];
            defaultRow.Visibility = hasFactory && def != fn[i] ? Visibility.Visible : Visibility.Collapsed;
            selDefault.Text = "Came with: " + (def == Keys.Transparent || def == normal[i] || def == 0 ? "nothing extra" : Keys.Name(def));
            bootWarn.Visibility = def == Keys.Boot ? Visibility.Visible : Visibility.Collapsed;
            noneBtn.IsEnabled = HasFn(sel);
            recorder.Show(fn[i]);
            FillOptions();
        }

        // ───────────── device ─────────────

        void Write(KeyDef d, int kc)
        {
            if (busy || !loaded || d.Locked) return;
            int i = d.R * 16 + d.C;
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
                    toast(err == null ? "Fn + " + d.Label + " → " + Keys.Name(got) : "Couldn't save: " + err);
                }));
            });
        }

        void RestoreAll()
        {
            if (busy || !loaded || factory == null) return;
            // only the keys on the map — the knob's slots (1,15), (7,14), (7,15) belong to the Knob page
            var diffs = Layout.Where(d => !d.Locked).Select(d => d.R * 16 + d.C).Where(i => fn[i] != factory[i]).ToList();
            if (diffs.Count == 0) { toast("All Fn keys are already as they came"); return; }
            if (MessageBox.Show(Window.GetWindow(this), "Put " + diffs.Count + " changed Fn key(s) back to how they came?", "Timeless65 Studio", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string err = null;
                try
                {
                    using (var v = Via.Open())
                    {
                        foreach (int i in diffs) v.SetKeyBuf(FnLayer, i / 16, i % 16, factory[i]);
                        fn = v.ReadLayer(FnLayer);
                    }
                    Store.Log("fn restore all: " + diffs.Count);
                }
                catch (Exception ex) { err = ex.Message; Store.Log("fn restore: " + ex); }
                Dispatcher.BeginInvoke(new Action(() => { busy = false; Refresh(); toast(err == null ? "Fn keys restored" : "Couldn't restore: " + err); }));
            });
        }
    }
}
