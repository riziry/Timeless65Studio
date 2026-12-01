using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace T65
{
    public static class K
    {
        public static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static readonly Color Bg = C("#0D0E12"), Panel = C("#121419"), CardBg = C("#171920"), Card2 = C("#1F222A"), Hover = C("#272B35"),
            Line = C("#2A2E38"), Text = C("#ECEEF3"), Sub = C("#9AA0AD"), Dim = C("#6A7180"),
            Accent = C("#FF8A3D"), AccentHi = C("#FFA463"), AccentSoft = C("#33241A"), Clear = Color.FromArgb(0, 0x27, 0x2B, 0x35), Good = C("#3DDC97"), Bad = C("#FF5C6C"), Warn = C("#FFC857");
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        /// <summary>Blend of two colours: t = 0 gives a, t = 1 gives b.</summary>
        public static Color Mix(Color a, Color b, double t)
        {
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        public static SolidColorBrush B(Color c) { return new SolidColorBrush(c); }
        public static SolidColorBrush B(Color c, double a) { return new SolidColorBrush(Color.FromArgb((byte)(a * 255), c.R, c.G, c.B)); }

        public static TextBlock T(string s, double size, Color c, FontWeight w)
        {
            return new TextBlock { Text = s, FontSize = size, Foreground = B(c), FontWeight = w, FontFamily = size >= 18 ? Display : Font, TextWrapping = TextWrapping.Wrap };
        }
        public static TextBlock T(string s, double size, Color c) { return T(s, size, c, FontWeights.Normal); }

        public static TextBlock Icon(string glyph, double size, Color c)
        {
            return new TextBlock { Text = glyph, FontFamily = Icons, FontSize = size, Foreground = B(c), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        public static Border Card(string title, string sub, UIElement content)
        {
            var sp = new StackPanel();
            if (title != null)
            {
                sp.Children.Add(T(title, 15, Text, FontWeights.SemiBold));
                if (sub != null) { var s = T(sub, 12.5, Sub); s.Margin = new Thickness(0, 3, 0, 0); sp.Children.Add(s); }
            }
            if (content != null) { var fe = content as FrameworkElement; if (fe != null && title != null) fe.Margin = new Thickness(0, 14, 0, 0); sp.Children.Add(content); }
            return new Border { Background = B(CardBg), BorderBrush = B(Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 18, 20, 20), Margin = new Thickness(0, 0, 0, 14), Child = sp };
        }

        public static void Fade(UIElement e, double to, int ms)
        {
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        public static void Tint(SolidColorBrush b, Color to, int ms)
        {
            b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        public static FrameworkElement Row(params UIElement[] items)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var i in items) sp.Children.Add(i);
            return sp;
        }

        public static FrameworkElement Gap(double h) { return new Border { Height = h }; }

        /// <summary>Label on the left, value text on the right.</summary>
        public static Grid LabelRow(string label, TextBlock value)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var l = T(label, 13, Sub); g.Children.Add(l);
            if (value != null) { Grid.SetColumn(value, 1); value.HorizontalAlignment = HorizontalAlignment.Right; g.Children.Add(value); }
            return g;
        }
    }

    public enum BtnKind { Normal, Primary, Ghost, Danger }

    public enum DlgKind { Question, Warning, Danger, Info }

    /// <summary>The app's own dialog, dark and rounded like the rest of the app, used instead of the Windows message box.</summary>
    public sealed class AppDialog : Window
    {
        bool answer;

        AppDialog(Window owner, DlgKind kind, string title, string text, string yes, string no)
        {
            Title = title;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; ShowInTaskbar = false;
            FontFamily = K.Font; UseLayoutRounding = true;
            if (owner != null) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else { WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true; }

            Color tone = kind == DlgKind.Danger ? K.Bad : kind == DlgKind.Warning ? K.Warn : K.Accent;
            string glyph = kind == DlgKind.Danger ? "" : kind == DlgKind.Warning ? "" : kind == DlgKind.Info ? "" : "";

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 3; i++) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var icon = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = K.B(K.Mix(K.CardBg, tone, 0.16)), Child = K.Icon(glyph, 18, tone),
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 16, 0) };
            Grid.SetRowSpan(icon, 2); g.Children.Add(icon);
            var t = K.T(title, 16, K.Text, FontWeights.SemiBold); t.Margin = new Thickness(0, 1, 0, 0); t.MaxWidth = 380;
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var b = K.T(text, 13, K.Sub); b.Margin = new Thickness(0, 6, 0, 0); b.MaxWidth = 380;
            Grid.SetColumn(b, 1); Grid.SetRow(b, 1); g.Children.Add(b);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            if (no != null) { var nb = new Btn(no, null, BtnKind.Normal); nb.Click += () => Done(false); buttons.Children.Add(nb); }
            var yb = new Btn(yes, null, kind == DlgKind.Danger ? BtnKind.Danger : BtnKind.Primary) { Margin = new Thickness(no != null ? 8 : 0, 0, 0, 0) };
            yb.Click += () => Done(true);
            buttons.Children.Add(yb);
            Grid.SetRow(buttons, 2); Grid.SetColumnSpan(buttons, 2); g.Children.Add(buttons);

            var card = new Border { Background = K.B(K.CardBg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
                Padding = new Thickness(22, 20, 20, 18), MinWidth = 380, Child = g };
            var shadow = new Border { CornerRadius = new CornerRadius(16), Background = K.B(K.CardBg), Effect = new DropShadowEffect { BlurRadius = 32, ShadowDepth = 8, Opacity = 0.6 } };
            var root = new Grid { Margin = new Thickness(28) };   // room for the shadow
            root.Children.Add(shadow); root.Children.Add(card);
            Content = root;

            // fade and grow in
            root.Opacity = 0; root.RenderTransformOrigin = new Point(0.5, 0.5);
            var sc = new ScaleTransform(0.96, 0.96); root.RenderTransform = sc;
            Loaded += (s, e) =>
            {
                K.Fade(root, 1, 140);
                var a = new DoubleAnimation(1, TimeSpan.FromMilliseconds(170)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, a); sc.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Done(false); }
                else if (e.Key == Key.Enter) { e.Handled = true; Done(true); }
            };
            card.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
        }

        void Done(bool yes) { answer = yes; Close(); }

        /// <summary>Asks something in the app's style. True when the main button (or Enter) was used; false for the other button or Esc.</summary>
        public static bool Ask(DependencyObject from, DlgKind kind, string title, string text, string yes, string no)
        {
            var owner = OwnerOf(from);
            var d = new AppDialog(owner, kind, title, text, yes, no);
            // dim the window behind while the dialog is open
            var host = owner != null ? owner.Content as Panel : null;
            Border dim = null;
            if (host != null)
            {
                dim = new Border { Background = K.B(Colors.Black, 0.4), Opacity = 0 };
                Grid.SetRowSpan(dim, 99); Grid.SetColumnSpan(dim, 99);
                host.Children.Add(dim);
                K.Fade(dim, 1, 140);
            }
            try { d.ShowDialog(); }
            finally { if (dim != null) host.Children.Remove(dim); }
            return d.answer;
        }

        /// <summary>A message with one OK button.</summary>
        public static void Tell(DependencyObject from, DlgKind kind, string title, string text) { Ask(from, kind, title, text, "OK", null); }

        static Window OwnerOf(DependencyObject from)
        {
            var w = from as Window;
            if (w == null && from != null) w = Window.GetWindow(from);
            if (w == null && Application.Current != null) w = Application.Current.MainWindow;
            return w != null && w.IsVisible ? w : null;
        }
    }

    /// <summary>
    /// A short note at the bottom of the screen, like the volume flyout of Windows: it shows over any app for a moment and
    /// never takes the keyboard focus or the mouse. Used when Fn + N switches the knob preset.
    /// </summary>
    public sealed class ScreenNote : Window
    {
        static ScreenNote one;
        readonly TextBlock icon, title, sub;
        readonly Grid root;
        readonly System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };

        ScreenNote()
        {
            Title = "Timeless65 Studio";
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
            ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight; FontFamily = K.Font; UseLayoutRounding = true; Focusable = false; IsHitTestVisible = false;
            icon = K.Icon("", 18, K.Accent);
            var badge = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = K.B(K.AccentSoft), Child = icon, VerticalAlignment = VerticalAlignment.Center };
            title = K.T("", 15, K.Text, FontWeights.SemiBold); title.TextWrapping = TextWrapping.NoWrap;
            sub = K.T("", 12.5, K.Sub); sub.TextWrapping = TextWrapping.NoWrap; sub.Margin = new Thickness(0, 2, 0, 0);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 6, 0) };
            tx.Children.Add(title); tx.Children.Add(sub);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(badge); row.Children.Add(tx);
            var card = new Border { Background = K.B(K.CardBg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
                Padding = new Thickness(14, 12, 20, 12), MinWidth = 280, Child = row };
            var shadow = new Border { CornerRadius = new CornerRadius(16), Background = K.B(K.CardBg), Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.55 } };
            root = new Grid { Margin = new Thickness(24) };   // room for the shadow
            root.Children.Add(shadow); root.Children.Add(card);
            Content = root;
            SourceInitialized += (s, e) =>
            {
                var h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(260));
                a.Completed += (x, y) => { if (!timer.IsEnabled) Hide(); };
                root.BeginAnimation(OpacityProperty, a);
            };
        }

        /// <summary>Shows the note (or updates the one already showing) for about two seconds.</summary>
        public static void Pop(string glyph, string title, string sub)
        {
            if (one == null) one = new ScreenNote();
            one.icon.Text = glyph; one.title.Text = title; one.sub.Text = sub ?? "";
            one.sub.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Collapsed : Visibility.Visible;
            one.root.BeginAnimation(OpacityProperty, null);
            if (!one.IsVisible) { one.root.Opacity = 0; one.Left = -10000; one.Top = -10000; one.Show(); }
            one.UpdateLayout();
            var wa = SystemParameters.WorkArea;   // bottom centre of the main screen, above the taskbar
            one.Left = wa.Left + (wa.Width - one.ActualWidth) / 2;
            one.Top = wa.Bottom - one.ActualHeight - 40;
            K.Fade(one.root, 1, 140);
            one.timer.Stop(); one.timer.Start();
        }

        const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    }

    /// <summary>Rounded button with hover/press animation and optional icon.</summary>
    public class Btn : Border
    {
        public event Action Click;
        readonly SolidColorBrush bg;
        readonly TextBlock label, icon;
        readonly BtnKind kind;
        bool down;

        public Btn(string text, string glyph, BtnKind kind)
        {
            this.kind = kind;
            bg = K.B(Rest);
            Background = bg;
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(text == null ? 9 : 14, 8, text == null ? 9 : 16, 8);
            Cursor = Cursors.Hand;
            Color fg = kind == BtnKind.Primary ? K.C("#1A1006") : kind == BtnKind.Danger ? K.Bad : K.Text;
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (glyph != null) { icon = K.Icon(glyph, 15, fg); sp.Children.Add(icon); }
            if (text != null)
            {
                label = K.T(text, 13.5, fg, kind == BtnKind.Primary ? FontWeights.SemiBold : FontWeights.Medium);
                label.TextWrapping = TextWrapping.NoWrap; label.VerticalAlignment = VerticalAlignment.Center;
                if (glyph != null) label.Margin = new Thickness(8, 0, 0, 0);
                sp.Children.Add(label);
            }
            Child = sp;
            MouseEnter += (s, e) => { if (IsEnabled) K.Tint(bg, HoverC, 120); };
            MouseLeave += (s, e) => { down = false; K.Tint(bg, Rest, 180); RenderTransform = null; };
            MouseLeftButtonDown += (s, e) => { if (!IsEnabled) return; down = true; CaptureMouse(); RenderTransformOrigin = new Point(0.5, 0.5); RenderTransform = new ScaleTransform(0.97, 0.97); e.Handled = true; };
            MouseLeftButtonUp += (s, e) =>
            {
                bool was = down; down = false; ReleaseMouseCapture(); RenderTransform = null;
                var p = e.GetPosition(this);
                if (was && IsEnabled && p.X >= 0 && p.Y >= 0 && p.X <= ActualWidth && p.Y <= ActualHeight && Click != null) Click();
                e.Handled = true;
            };
            IsEnabledChanged += (s, e) => { Opacity = IsEnabled ? 1 : 0.38; Cursor = IsEnabled ? Cursors.Hand : Cursors.Arrow; };
        }

        Color Rest { get { return kind == BtnKind.Primary ? K.Accent : kind == BtnKind.Ghost ? Color.FromArgb(0, 0x27, 0x2B, 0x35) : K.Card2; } }
        Color HoverC { get { return kind == BtnKind.Primary ? K.AccentHi : K.Hover; } }

        public string Text { set { if (label != null) label.Text = value; } }
        public string Glyph { set { if (icon != null) icon.Text = value; } }
    }

    /// <summary>Segmented picker.</summary>
    public class Seg : Border
    {
        public event Action<int> Changed;
        readonly List<Border> items = new List<Border>();
        int sel = -1;

        public Seg(params string[] options)
        {
            Background = K.B(K.Bg);
            BorderBrush = K.B(K.Line); BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(11); Padding = new Thickness(3);
            var g = new UniformGrid { Rows = 1 };
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var t = K.T(options[i], 13, K.Sub, FontWeights.Medium);
                t.HorizontalAlignment = HorizontalAlignment.Center; t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
                var b = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7), Background = K.B(K.Clear), Child = t, Cursor = Cursors.Hand };
                b.MouseEnter += (s, e) => { if (sel != idx && IsEnabled) K.Tint((SolidColorBrush)b.Background, K.Card2, 120); };
                b.MouseLeave += (s, e) => { if (sel != idx) K.Tint((SolidColorBrush)b.Background, K.Clear, 160); };
                b.MouseLeftButtonDown += (s, e) => { if (IsEnabled) { Select(idx, true); e.Handled = true; } };
                items.Add(b); g.Children.Add(b);
            }
            Child = g;
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.45;
        }

        public int Selected { get { return sel; } }

        public void Select(int i, bool notify)
        {
            if (i == sel) return;
            sel = i;
            for (int k = 0; k < items.Count; k++)
            {
                var b = items[k]; var t = (TextBlock)b.Child;
                K.Tint((SolidColorBrush)b.Background, k == i ? K.Hover : K.Clear, 160);
                t.Foreground = K.B(k == i ? K.Text : K.Sub);
                t.FontWeight = k == i ? FontWeights.SemiBold : FontWeights.Medium;
            }
            if (notify && Changed != null) Changed(i);
        }

        public void SetText(int i, string s) { ((TextBlock)items[i].Child).Text = s; }
    }

    /// <summary>Flat slider: drag, click, wheel. Changed(value, final).</summary>
    public class Slide : Grid
    {
        public event Action<double, bool> Changed;
        public double Min, Max, Step;
        double val;
        readonly Border track, fill;
        readonly Ellipse thumb;
        bool drag;

        public Slide(double min, double max, double step, double value)
        {
            Min = min; Max = max; Step = step; val = value;
            Height = 26; Cursor = Cursors.Hand; Background = Brushes.Transparent;
            track = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = K.B(K.Line), VerticalAlignment = VerticalAlignment.Center };
            fill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = K.B(K.Accent), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            thumb = new Ellipse { Width = 16, Height = 16, Fill = K.B(K.Text), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 8, ShadowDepth = 1, Opacity = 0.5 } };
            Children.Add(track); Children.Add(fill); Children.Add(thumb);
            SizeChanged += (s, e) => Layout();
            MouseLeftButtonDown += (s, e) => { if (!IsEnabled) return; drag = true; CaptureMouse(); FromMouse(e.GetPosition(this).X, false); e.Handled = true; };
            MouseMove += (s, e) => { if (drag) FromMouse(e.GetPosition(this).X, false); };
            MouseLeftButtonUp += (s, e) => { if (!drag) return; drag = false; ReleaseMouseCapture(); if (Changed != null) Changed(val, true); };
            MouseWheel += (s, e) => { if (!IsEnabled) return; Set(val + Math.Sign(e.Delta) * Step, true); e.Handled = true; };
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.4;
        }

        /// <summary>Custom track (e.g. a rainbow) without the accent fill.</summary>
        public void SetTrack(Brush b, double height)
        {
            track.Background = b; track.Height = height; track.CornerRadius = new CornerRadius(height / 2);
            fill.Visibility = Visibility.Collapsed;
        }

        void FromMouse(double x, bool final)
        {
            double w = Math.Max(1, ActualWidth - 16);
            double t = Math.Max(0, Math.Min(1, (x - 8) / w));
            Set(Min + t * (Max - Min), final);
        }

        public double Value { get { return val; } set { val = Snap(value); Layout(); } }

        double Snap(double v)
        {
            v = Math.Max(Min, Math.Min(Max, v));
            if (Step > 0) v = Min + Math.Round((v - Min) / Step) * Step;
            return Math.Max(Min, Math.Min(Max, v));
        }

        void Set(double v, bool final)
        {
            v = Snap(v);
            bool changed = v != val;
            val = v; Layout();
            if ((changed || final) && Changed != null) Changed(val, final);
        }

        void Layout()
        {
            double w = Math.Max(0, ActualWidth - 16);
            double t = Max > Min ? (val - Min) / (Max - Min) : 0;
            thumb.Margin = new Thickness(t * w, 0, 0, 0);
            fill.Width = Math.Max(0, t * w + 8);
        }
    }

    /// <summary>On/off switch.</summary>
    public class Switch : Border
    {
        public event Action<bool> Changed;
        readonly Ellipse knob;
        readonly SolidColorBrush bg;
        bool on;

        public Switch(bool value)
        {
            Width = 38; Height = 22; CornerRadius = new CornerRadius(11); Cursor = Cursors.Hand;
            bg = K.B(value ? K.Accent : K.Line); Background = bg;
            knob = new Ellipse { Width = 16, Height = 16, Fill = K.B(K.Text), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(value ? 19 : 3, 0, 0, 0) };
            Child = knob; on = value;
            MouseLeftButtonDown += (s, e) => { if (IsEnabled) { IsOn = !on; if (Changed != null) Changed(on); e.Handled = true; } };
        }

        public bool IsOn
        {
            get { return on; }
            set
            {
                on = value;
                K.Tint(bg, on ? K.Accent : K.Line, 150);
                knob.BeginAnimation(MarginProperty, new ThicknessAnimation(new Thickness(on ? 19 : 3, 0, 0, 0), TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase() });
            }
        }
    }

    /// <summary>Thin progress bar.</summary>
    public class Bar : Grid
    {
        readonly Border fill;
        public Bar()
        {
            Height = 8;
            Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = K.B(K.Line) });
            fill = new Border { CornerRadius = new CornerRadius(4), Background = new LinearGradientBrush(K.Accent, K.AccentHi, 0), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
            Children.Add(fill);
        }
        public void Set(double t)
        {
            double w = Math.Max(0, Math.Min(1, t)) * ActualWidth;
            fill.BeginAnimation(WidthProperty, new DoubleAnimation(w, TimeSpan.FromMilliseconds(160)));
        }
    }
}
