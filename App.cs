using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace T65
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            var a = args.ToList();
            Func<string, string> arg = k => { int i = a.IndexOf(k); return i >= 0 && i + 1 < a.Count ? a[i + 1] : null; };
            try
            {
                if (a.Contains("--probe")) return Cli.Probe(arg("--probe"));
                if (a.Contains("--render")) return Cli.RenderSheet(a[a.IndexOf("--render") + 1], a[a.IndexOf("--render") + 2]);
                if (a.Contains("--upload")) return Cli.Upload(a[a.IndexOf("--upload") + 1], a[a.IndexOf("--upload") + 2], a.Contains("--dry"));
                if (a.Contains("--sync")) return Cli.Sync(arg("--sync"));
                if (a.Contains("--knob-probe")) return Cli.KnobProbe(arg("--knob-probe"));
                if (a.Contains("--knob-cleanup")) return Cli.KnobCleanup(arg("--knob-cleanup"));
                if (a.Contains("--light-probe")) return Cli.LightProbe(arg("--light-probe"));
                if (a.Contains("--light-watch")) return Cli.LightWatch(arg("--light-watch"), int.Parse(a[a.IndexOf("--light-watch") + 2]));
                if (a.Contains("--light-set")) return Cli.LightSet(a.Skip(a.IndexOf("--light-set") + 1).ToArray());
                if (a.Contains("--keymap")) return Cli.KeymapDump(arg("--keymap"));
                if (a.Contains("--knob-selftest")) return Cli.KnobSelfTest(arg("--knob-selftest"));
            }
            catch (Exception ex) { Store.Log("cli error: " + ex); return 2; }

            bool shot = a.Contains("--shot");
            // one copy only: a second launch just brings the running one (maybe in the tray) to the front
            bool first;
            var mutex = new Mutex(true, "Timeless65Studio.Instance", out first);
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Timeless65Studio.Show");
            if (!first && !shot) { showEvent.Set(); return 0; }

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            try { app.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), System.Windows.Markup.XamlReader.Parse(ScrollBarXaml)); } catch (Exception ex) { Store.Log("scrollbar style: " + ex.Message); }
            bool showingError = false;
            app.DispatcherUnhandledException += (s, e) =>
            {
                Store.Log("ui error: " + e.Exception);
                e.Handled = true;
                if (showingError) return;   // an error while the error dialog is up: logged only
                showingError = true;
                try { AppDialog.Tell(null, DlgKind.Warning, "Something went wrong", e.Exception.Message); }
                catch { MessageBox.Show(e.Exception.Message, "Timeless65 Studio"); }
                finally { showingError = false; }
            };
            var w = new MainWin(arg("--load"), arg("--shot"), arg("--slot"));
            if (!shot)
            {
                Switcher.Start();
                var waiter = new Thread(() => { while (showEvent.WaitOne()) w.Dispatcher.BeginInvoke(new Action(w.ShowFromTray)); }) { IsBackground = true };
                waiter.Start();
            }
            if (a.Contains("--tray") && Tray.KeepRunning) w.StartHidden();
            else w.Show();
            app.Run();
            Switcher.Stop();
            Tray.Hide();
            GC.KeepAlive(mutex);
            return 0;
        }

        // thin dark scrollbar (thumb only)
        const string ScrollBarXaml =
@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='8'/>
  <Setter Property='MinWidth' Value='8'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.Thumb>
            <Thumb>
              <Thumb.Template>
                <ControlTemplate TargetType='Thumb'>
                  <Border x:Name='b' CornerRadius='4' Background='#3A3F4A' Margin='1,2'/>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#555B68'/></Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Thumb.Template>
            </Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
    }

    public class MainWin : Window
    {
        readonly Slot[] slots = { new Slot { Index = 0 }, new Slot { Index = 1 } };
        int cur, frame, interval = 180, activeSlot;
        bool playing = true, busy, cancelReq, deviceOk, oemRunning;
        readonly DispatcherTimer play = new DispatcherTimer(), poll = new DispatcherTimer(), rerender = new DispatcherTimer();
        readonly string shotPath;

        // ui
        bool quitting;

        public void EnsureTray()
        {
            if (Tray.KeepRunning) Tray.Show(ShowFromTray, Quit); else Tray.Hide();
        }

        public void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        public void StartHidden()
        {
            // create the window handle without showing it, so timers and device polling run
            new WindowInteropHelper(this).EnsureHandle();
            EnsureTray();
        }

        public void Quit() { quitting = true; Close(); }

        Seg slotSeg, fitSeg, showSeg, navSeg;
        FrameworkElement screenPage;
        KnobPage knobPage;
        LightPage lightPage;
        FnPage fnPage;

        void ShowPage(int i)
        {
            if (busy && i != 0) { navSeg.Select(0, false); Toast("Wait until the upload finishes"); return; }
            screenPage.Visibility = i == 0 ? Visibility.Visible : Visibility.Collapsed;
            knobPage.Visibility = i == 1 ? Visibility.Visible : Visibility.Collapsed;
            lightPage.Visibility = i == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (i == 2) lightPage.Shown();
            fnPage.Visibility = i == 3 ? Visibility.Visible : Visibility.Collapsed;
            if (i == 3) fnPage.Shown();
            Store.Settings.Set("page", i);
            if (i == 1) knobPage.Shown();
        }
        Image screenImg;
        Grid screenGrid;
        FrameworkElement emptyHint;
        TextBlock frameText, mediaName, mediaInfo, zoomText, speedText, framesText, sendSummary, sendStatus, devText, previewNote, toastText, oemText;
        Ellipse devDot;
        Border mediaInfoBox, dropZone, landscapeChip, toast, progressBox, oemWarn;
        Slide zoomSlide, speedSlide, framesSlide;
        Switch ditherSw;
        Btn playBtn, sendBtn, cancelBtn, syncBtn;
        UniformGrid thumbs; WrapPanel swatches; ScrollViewer scroll;
        Bar bar;
        StackPanel controls;
        readonly List<Color> bgColors = new List<Color> { Colors.Black, Colors.White, K.C("#1B1F3B"), K.C("#2B1B12"), K.C("#103B2E"), K.C("#3B1020"), K.C("#FF8A3D"), K.C("#808080") };

        public MainWin(string load, string shot, string slotArg)
        {
            shotPath = shot;
            Title = "Timeless65 Studio";
            Width = 1180; Height = 800; MinWidth = 980; MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = K.B(K.Bg);
            FontFamily = K.Font;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UseLayoutRounding = true;
            try { Icon = Tray.AppImage; } catch { }

            var ini = Store.Settings;
            interval = Math.Max(Keyboard.MinIntervalMs, Math.Min(Keyboard.MaxIntervalMs, ini.I("interval", 180)));
            activeSlot = Math.Max(0, Math.Min(1, ini.I("activeSlot", 0)));
            cur = Math.Max(0, Math.Min(1, ini.I("slot", 0)));
            if (slotArg != null) cur = Math.Max(0, Math.Min(1, int.Parse(slotArg) - 1));

            Content = Build();
            foreach (var s in slots) s.LoadState();

            // knob presets in the tray menu
            Tray.PresetNames = () => KnobPresets.All.Select(p => p.Name).ToList();
            Tray.PresetActive = () => knobPage.ActivePresetIndex();
            Tray.PresetApply = i => { var all = KnobPresets.All; if (i >= 0 && i < all.Count) knobPage.ApplyPreset(all[i], KnobPage.From.Tray); };
            // the next-preset key (Fn + N) is caught on the keyboard hook's thread; the knob is changed on this one
            Switcher.NextPreset = () => Dispatcher.BeginInvoke(new Action(knobPage.NextPreset));

            play.Tick += (s, e) => Advance();
            rerender.Interval = TimeSpan.FromMilliseconds(140);
            rerender.Tick += (s, e) => { rerender.Stop(); Rerender(true); };
            poll.Interval = TimeSpan.FromSeconds(2);
            poll.Tick += (s, e) => PollDevice();

            SourceInitialized += (s, e) => DarkTitleBar();
            Loaded += (s, e) =>
            {
                slotSeg.Select(cur, false); showSeg.Select(activeSlot, false);
                int startPage = Environment.GetCommandLineArgs().Contains("--knob") ? 1 : Environment.GetCommandLineArgs().Contains("--light") ? 2 : Environment.GetCommandLineArgs().Contains("--fn") ? 3 : 0;
                navSeg.Select(startPage, false); ShowPage(startPage);
                ApplySlotToUi();
                PollDevice(); poll.Start(); EnsureTray();
                ReadDeviceSpeed();
                for (int i = 0; i < 2; i++)
                {
                    var sl = slots[i];
                    string p = (i == cur && load != null) ? load : sl.SourcePath;
                    if (!string.IsNullOrEmpty(p) && File.Exists(p)) LoadFile(p, sl, load != null && i == cur);
                }
                if (shotPath != null) ScheduleShot();
            };
            Closing += (s, e) =>
            {
                SaveAll();
                if (!quitting && Tray.KeepRunning && shotPath == null)
                {
                    // keep going in the tray so the knob can still switch windows
                    e.Cancel = true;
                    Hide();
                    EnsureTray();
                    if (Store.Settings.I("trayHintShown", 0) == 0) { Tray.Balloon("Still running here so the knob can switch windows. Right-click to quit."); Store.Settings.Set("trayHintShown", 1); Store.Settings.Save(); }
                    return;
                }
                if (busy && !AppDialog.Ask(this, DlgKind.Warning, "Stop the upload?", "An upload to the keyboard is still running. Stop it and close the app?", "Stop and close", "Keep uploading")) { e.Cancel = true; quitting = false; return; }
                cancelReq = true;
            };
            Closed += (s, e) => Application.Current.Shutdown();
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = DroppedFile(e) != null ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) => { var f = DroppedFile(e); if (f != null && !busy) LoadFile(f, slots[cur], true); };
            PreviewKeyDown += OnKey;
        }

        Slot S { get { return slots[cur]; } }

        // ───────────────────────────── layout ─────────────────────────────

        UIElement Build()
        {
            var root = new Grid { Background = K.B(K.Bg) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());

            // header
            var header = new Grid { Margin = new Thickness(28, 20, 28, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            var logo = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Background = new LinearGradientBrush(K.Accent, K.C("#FF5E3A"), 45), Child = K.Icon("", 18, K.C("#1A1006")) };
            title.Children.Add(logo);
            var tt = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            tt.Children.Add(K.T("Timeless65 Studio", 19, K.Text, FontWeights.SemiBold));
            tt.Children.Add(K.T("Screen and knob for your keyboard", 12.5, K.Sub));
            title.Children.Add(tt);
            header.Children.Add(title);

            navSeg = new Seg("Screen", "Knob", "Lighting", "Fn keys") { Width = 470, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            navSeg.Changed += i => ShowPage(i);
            Grid.SetColumnSpan(navSeg, 2);
            header.Children.Add(navSeg);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            devDot = new Ellipse { Width = 9, Height = 9, Fill = K.B(K.Dim), VerticalAlignment = VerticalAlignment.Center };
            devText = K.T("Looking for keyboard…", 13, K.Sub, FontWeights.Medium); devText.TextWrapping = TextWrapping.NoWrap; devText.Margin = new Thickness(8, 0, 0, 0); devText.VerticalAlignment = VerticalAlignment.Center;
            var pill = new Border { Background = K.B(K.CardBg), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = new Thickness(14, 8, 16, 8), Child = K.Row(devDot, devText) };
            syncBtn = new Btn("Sync clock", "", BtnKind.Normal) { Margin = new Thickness(10, 0, 0, 0), ToolTip = "Set the keyboard's clock to this PC's time" };
            syncBtn.Click += SyncClock;
            right.Children.Add(pill); right.Children.Add(syncBtn);
            Grid.SetColumn(right, 1);
            header.Children.Add(right);
            root.Children.Add(header);

            // body
            var body = new Grid { Margin = new Thickness(28, 8, 28, 24) };
            Grid.SetRow(body, 1);
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            body.ColumnDefinitions.Add(new ColumnDefinition());
            body.Children.Add(BuildPreview());

            controls = new StackPanel();
            controls.Children.Add(BuildMediaCard());
            controls.Children.Add(BuildFitCard());
            controls.Children.Add(BuildAnimCard());
            controls.Children.Add(BuildSendCard());
            var sv = scroll = new ScrollViewer { Content = controls, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(sv, 2);
            body.Children.Add(sv);
            root.Children.Add(body);
            screenPage = body;

            knobPage = new KnobPage(Toast, EnsureTray) { Margin = new Thickness(28, 8, 28, 24), Visibility = Visibility.Collapsed };
            Grid.SetRow(knobPage, 1);
            root.Children.Add(knobPage);
            lightPage = new LightPage(Toast) { Margin = new Thickness(28, 8, 28, 24), Visibility = Visibility.Collapsed };
            Grid.SetRow(lightPage, 1);
            root.Children.Add(lightPage);
            fnPage = new FnPage(Toast, i => navSeg.Select(i, true)) { Margin = new Thickness(28, 8, 28, 24), Visibility = Visibility.Collapsed };
            Grid.SetRow(fnPage, 1);
            root.Children.Add(fnPage);

            // toast
            toastText = K.T("", 13.5, K.Text, FontWeights.Medium); toastText.TextWrapping = TextWrapping.NoWrap;
            toast = new Border { Background = K.B(K.Card2), BorderBrush = K.B(K.Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 11, 18, 11),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 26), Child = toastText, Opacity = 0, IsHitTestVisible = false,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.5 } };
            Grid.SetRowSpan(toast, 2);
            root.Children.Add(toast);
            return root;
        }

        UIElement BuildPreview()
        {
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            slotSeg = new Seg("Screen 1", "Screen 2") { Margin = new Thickness(0, 0, 0, 14) };
            slotSeg.Changed += i => { if (busy) { slotSeg.Select(cur, false); return; } cur = i; frame = 0; Store.Settings.Set("slot", cur); ApplySlotToUi(); };
            g.Children.Add(slotSeg);

            // the keyboard screen, always drawn at its true 1:2 shape
            screenImg = new Image { Width = Keyboard.W, Height = Keyboard.H, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(screenImg, BitmapScalingMode.HighQuality);
            var hint = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            hint.Children.Add(K.Icon("", 30, K.Dim));
            var ht = K.T("Drop a GIF or picture here", 13, K.Sub, FontWeights.Medium); ht.TextAlignment = TextAlignment.Center; ht.Margin = new Thickness(20, 10, 20, 2); hint.Children.Add(ht);
            var ht2 = K.T("or click to browse", 11.5, K.Dim); ht2.TextAlignment = TextAlignment.Center; hint.Children.Add(ht2);
            emptyHint = hint;
            screenGrid = new Grid { Width = Keyboard.W, Height = Keyboard.H, Background = Brushes.Black, ClipToBounds = true, Cursor = Cursors.SizeAll };
            TextOptions.SetTextFormattingMode(screenGrid, TextFormattingMode.Ideal);
            screenGrid.Children.Add(screenImg);
            screenGrid.Children.Add(emptyHint);
            HookPreviewMouse();

            var screenBorder = new Border { CornerRadius = new CornerRadius(4), Child = screenGrid, ClipToBounds = true };
            var vb = new Viewbox { Child = screenBorder, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both };
            var bezel = new Border
            {
                CornerRadius = new CornerRadius(26), Padding = new Thickness(14),
                Background = new LinearGradientBrush(K.C("#2B2E37"), K.C("#16181D"), 90),
                BorderBrush = K.B(K.C("#3A3F4A")), BorderThickness = new Thickness(1),
                Child = vb, HorizontalAlignment = HorizontalAlignment.Center, MaxHeight = 480 * 1.5 + 30,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 8, Opacity = 0.55 }
            };
            Grid.SetRow(bezel, 1);
            g.Children.Add(bezel);

            var under = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            var pr = new Grid();
            pr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pr.ColumnDefinitions.Add(new ColumnDefinition());
            playBtn = new Btn(null, "", BtnKind.Normal) { ToolTip = "Play / pause (Space)" };
            playBtn.Click += () => { playing = !playing; UpdatePlay(); };
            pr.Children.Add(playBtn);
            var info = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            frameText = K.T("No picture yet", 13, K.Text, FontWeights.Medium);
            previewNote = K.T("Real 240 × 480 screen — what you see is what the keyboard shows", 11.5, K.Dim);
            info.Children.Add(frameText); info.Children.Add(previewNote);
            Grid.SetColumn(info, 1);
            pr.Children.Add(info);
            under.Children.Add(pr);
            Grid.SetRow(under, 2);
            g.Children.Add(under);
            return g;
        }

        UIElement BuildMediaCard()
        {
            var sp = new StackPanel();
            // drop zone
            var dash = new Rectangle { Stroke = K.B(K.Line), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 5, 4 }, RadiusX = 12, RadiusY = 12 };
            var dz = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            dz.Children.Add(K.Icon("", 22, K.Accent));
            var dzt = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
            dzt.Children.Add(K.T("Drop a GIF, PNG or JPG anywhere", 14, K.Text, FontWeights.Medium));
            dzt.Children.Add(K.T("or click here to choose a file", 12.5, K.Sub));
            dz.Children.Add(dzt);
            var dzg = new Grid { Height = 86 };
            dzg.Children.Add(dash); dzg.Children.Add(dz);
            dropZone = new Border { Child = dzg, Background = K.B(K.Bg), CornerRadius = new CornerRadius(12), Cursor = Cursors.Hand };
            dropZone.MouseEnter += (s, e) => dash.Stroke = K.B(K.Accent);
            dropZone.MouseLeave += (s, e) => dash.Stroke = K.B(K.Line);
            dropZone.MouseLeftButtonUp += (s, e) => Browse();
            sp.Children.Add(dropZone);

            // loaded file
            var mi = new Grid();
            mi.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mi.ColumnDefinitions.Add(new ColumnDefinition());
            mi.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ic = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(10), Background = K.B(K.AccentSoft), Child = K.Icon("", 19, K.Accent) };
            mi.Children.Add(ic);
            var tx = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            mediaName = K.T("", 14, K.Text, FontWeights.Medium); mediaName.TextWrapping = TextWrapping.NoWrap; mediaName.TextTrimming = TextTrimming.CharacterEllipsis;
            mediaInfo = K.T("", 12.5, K.Sub);
            tx.Children.Add(mediaName); tx.Children.Add(mediaInfo);
            Grid.SetColumn(tx, 1); mi.Children.Add(tx);
            var replace = new Btn("Replace", "", BtnKind.Normal); replace.Click += Browse;
            var remove = new Btn(null, "", BtnKind.Ghost) { ToolTip = "Remove from this screen", Margin = new Thickness(6, 0, 0, 0) }; remove.Click += RemoveMedia;
            var bb = K.Row(replace, remove); ((StackPanel)bb).VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(bb, 2); mi.Children.Add(bb);
            mediaInfoBox = new Border { Child = mi, Visibility = Visibility.Collapsed };
            sp.Children.Add(mediaInfoBox);
            return K.Card("Picture or animation", "Anything works — it is resized for the 240 × 480 screen automatically.", sp);
        }

        UIElement BuildFitCard()
        {
            var sp = new StackPanel();
            fitSeg = new Seg("Fill screen", "Fit inside", "Stretch");
            fitSeg.Changed += i => { S.Look.Fit = (FitMode)i; S.Look.Reset(); SyncLookUi(); Rerender(true); };
            sp.Children.Add(fitSeg);
            var fitHelp = K.T("Fill crops the edges · Fit shows everything with bars · Stretch squeezes it", 12, K.Dim); fitHelp.Margin = new Thickness(2, 8, 0, 0);
            sp.Children.Add(fitHelp);

            // landscape helper
            var chip = new Grid();
            chip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            chip.ColumnDefinitions.Add(new ColumnDefinition());
            chip.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            chip.Children.Add(K.Icon("", 16, K.Warn));
            var ct = K.T("This picture is wide but the screen is tall. Rotate it to use the whole screen?", 12.5, K.Text); ct.Margin = new Thickness(10, 0, 10, 0); ct.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ct, 1); chip.Children.Add(ct);
            var rot = new Btn("Rotate 90°", null, BtnKind.Normal); rot.Click += () => Rotate(90);
            Grid.SetColumn(rot, 2); chip.Children.Add(rot);
            landscapeChip = new Border { Background = K.B(K.C("#2A2516")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 9, 9, 9), Margin = new Thickness(0, 12, 0, 0), Child = chip, Visibility = Visibility.Collapsed };
            sp.Children.Add(landscapeChip);

            sp.Children.Add(K.Gap(16));
            zoomText = K.T("100%", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Zoom", zoomText));
            zoomSlide = new Slide(25, 400, 1, 100);
            zoomSlide.Changed += (v, fin) => { S.Look.Zoom = v / 100.0; zoomText.Text = (int)v + "%"; QuickRender(); if (fin) Rerender(true); else rerender.Stop(); if (!fin) { rerender.Start(); } };
            sp.Children.Add(zoomSlide);
            var tip = K.T("Tip: drag the picture on the screen to move it, scroll to zoom.", 12, K.Dim); tip.Margin = new Thickness(2, 4, 0, 0);
            sp.Children.Add(tip);

            sp.Children.Add(K.Gap(16));
            var tools = new WrapPanel();
            var rl = new Btn("Rotate left", "", BtnKind.Normal) { Margin = new Thickness(0, 0, 8, 8) };
            ((StackPanel)rl.Child).Children[0].RenderTransformOrigin = new Point(0.5, 0.5);
            ((StackPanel)rl.Child).Children[0].RenderTransform = new ScaleTransform(-1, 1);
            rl.Click += () => Rotate(-90);
            var rr = new Btn("Rotate right", "", BtnKind.Normal) { Margin = new Thickness(0, 0, 8, 8) }; rr.Click += () => Rotate(90);
            var fl = new Btn("Mirror", "", BtnKind.Normal) { Margin = new Thickness(0, 0, 8, 8) }; fl.Click += () => { S.Look.FlipH = !S.Look.FlipH; Rerender(true); };
            var ce = new Btn("Re-center", "", BtnKind.Normal) { Margin = new Thickness(0, 0, 8, 8) }; ce.Click += () => { S.Look.Reset(); SyncLookUi(); Rerender(true); };
            tools.Children.Add(rl); tools.Children.Add(rr); tools.Children.Add(fl); tools.Children.Add(ce);
            sp.Children.Add(tools);

            sp.Children.Add(K.Gap(8));
            sp.Children.Add(K.LabelRow("Background (shows where the picture doesn't cover)", null));
            swatches = new WrapPanel();
            foreach (var c in bgColors)
            {
                var col = c;
                var sw = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = K.B(col), BorderThickness = new Thickness(2), BorderBrush = K.B(K.Line), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, Tag = col };
                sw.MouseLeftButtonUp += (s, e) => { S.Look.Background = col; SyncLookUi(); Rerender(true); };
                swatches.Children.Add(sw);
            }
            sp.Children.Add(swatches);
            return K.Card("Fit on the screen", null, sp);
        }

        UIElement BuildAnimCard()
        {
            var sp = new StackPanel();
            speedText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Speed — time per frame", speedText));
            speedSlide = new Slide(Keyboard.MinIntervalMs, 1000, 10, interval);
            speedSlide.Changed += (v, fin) => { interval = (int)v; UpdateSpeedUi(); if (fin) Store.Settings.Set("interval", interval); };
            sp.Children.Add(speedSlide);
            var useGif = new Btn("Match the GIF's speed", "", BtnKind.Ghost) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-8, 4, 0, 0) };
            useGif.Click += () => { if (S.Media != null && S.Media.Animated) { interval = S.SuggestedIntervalMs(); speedSlide.Value = interval; UpdateSpeedUi(); Toast("Speed set to " + interval + " ms per frame"); } };
            sp.Children.Add(useGif);

            sp.Children.Add(K.Gap(12));
            framesText = K.T("", 13, K.Text, FontWeights.Medium);
            sp.Children.Add(K.LabelRow("Frames used", framesText));
            framesSlide = new Slide(1, Keyboard.MaxFramesPerSlot, 1, Keyboard.MaxFramesPerSlot);
            framesSlide.Changed += (v, fin) => { S.Look.MaxFrames = (int)v; UpdateFramesText(); if (fin) Rerender(true); };
            sp.Children.Add(framesSlide);
            var fh = K.T("The keyboard holds up to 20 frames per screen. Longer GIFs are thinned out evenly.", 12, K.Dim); fh.Margin = new Thickness(2, 4, 0, 10);
            sp.Children.Add(fh);
            thumbs = new UniformGrid { Columns = 10, HorizontalAlignment = HorizontalAlignment.Left };
            sp.Children.Add(thumbs);

            sp.Children.Add(K.Gap(10));
            var dg = new Grid();
            dg.ColumnDefinitions.Add(new ColumnDefinition());
            dg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var dl = new StackPanel();
            dl.Children.Add(K.T("Smooth gradients", 13, K.Text, FontWeights.Medium));
            dl.Children.Add(K.T("Reduces colour banding (the screen has 65 thousand colours)", 12, K.Dim));
            dg.Children.Add(dl);
            ditherSw = new Switch(true) { VerticalAlignment = VerticalAlignment.Center };
            ditherSw.Changed += on => { S.Look.Dither = on; Rerender(true); };
            Grid.SetColumn(ditherSw, 1); dg.Children.Add(ditherSw);
            sp.Children.Add(dg);
            return K.Card("Animation", "Speed is a keyboard setting, so it applies to both screens.", sp);
        }

        UIElement BuildSendCard()
        {
            var sp = new StackPanel();
            sendSummary = K.T("", 13, K.Sub);
            sp.Children.Add(sendSummary);
            sp.Children.Add(K.Gap(14));
            sp.Children.Add(K.LabelRow("Show on the keyboard after sending", null));
            showSeg = new Seg("Screen 1", "Screen 2");
            showSeg.Changed += i => { activeSlot = i; Store.Settings.Set("activeSlot", i); UpdateSummary(); };
            sp.Children.Add(showSeg);

            oemText = K.T("", 12.5, K.Text);
            var ow = new Grid();
            ow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ow.ColumnDefinitions.Add(new ColumnDefinition());
            ow.Children.Add(K.Icon("", 16, K.Warn));
            oemText.Margin = new Thickness(10, 0, 0, 0); Grid.SetColumn(oemText, 1); ow.Children.Add(oemText);
            oemWarn = new Border { Background = K.B(K.C("#2A2516")), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 14, 0, 0), Child = ow, Visibility = Visibility.Collapsed };
            sp.Children.Add(oemWarn);

            sp.Children.Add(K.Gap(16));
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sendBtn = new Btn("Send to keyboard", "", BtnKind.Primary) { Padding = new Thickness(18, 12, 20, 12) };
            sendBtn.Click += Send;
            row.Children.Add(sendBtn);
            cancelBtn = new Btn("Stop", "", BtnKind.Danger) { Margin = new Thickness(10, 0, 0, 0), Visibility = Visibility.Collapsed };
            cancelBtn.Click += () => { cancelReq = true; sendStatus.Text = "Stopping…"; };
            Grid.SetColumn(cancelBtn, 1); row.Children.Add(cancelBtn);
            sp.Children.Add(row);

            var pb = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
            bar = new Bar();
            sendStatus = K.T("", 12.5, K.Sub); sendStatus.Margin = new Thickness(0, 8, 0, 0);
            pb.Children.Add(bar); pb.Children.Add(sendStatus);
            progressBox = new Border { Child = pb, Visibility = Visibility.Collapsed };
            sp.Children.Add(progressBox);

            var note = K.T("The keyboard keeps both screens in one memory, so sending always rewrites Screen 1 and Screen 2. A screen you didn't change is sent again exactly as it was.", 12, K.Dim);
            note.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(note);
            return K.Card("Send to keyboard", null, sp);
        }

        // ───────────────────────────── state → ui ─────────────────────────────

        void ApplySlotToUi()
        {
            var s = S;
            mediaInfoBox.Visibility = s.Media != null ? Visibility.Visible : Visibility.Collapsed;
            dropZone.Visibility = s.Media != null ? Visibility.Collapsed : Visibility.Visible;
            if (s.Media != null)
            {
                mediaName.Text = System.IO.Path.GetFileName(s.Media.Path);
                mediaInfo.Text = s.Media.Width + " × " + s.Media.Height + (s.Media.Animated ? "  ·  " + s.Media.Frames.Count + " frames  ·  " + (s.Media.TotalMs / 1000.0).ToString("0.0") + " s" : "  ·  still picture");
            }
            SyncLookUi();
            UpdateSpeedUi();
            UpdateFramesText();
            frame = 0;
            ShowFrame();
            BuildThumbs();
            UpdateSummary();
            UpdatePlay();
        }

        void SyncLookUi()
        {
            var l = S.Look;
            fitSeg.Select((int)l.Fit, false);
            zoomSlide.Value = l.Zoom * 100; zoomText.Text = (int)Math.Round(l.Zoom * 100) + "%";
            ditherSw.IsOn = l.Dither;
            framesSlide.Max = Math.Max(1, Math.Min(Keyboard.MaxFramesPerSlot, S.Media != null ? S.Media.Frames.Count : Keyboard.MaxFramesPerSlot));
            framesSlide.Value = Math.Min(l.MaxFrames, framesSlide.Max);
            framesSlide.IsEnabled = S.Media != null && S.Media.Animated;
            foreach (Border sw in swatches.Children)
                sw.BorderBrush = K.B(((Color)sw.Tag) == l.Background ? K.Accent : K.Line);
            bool editable = S.Media != null && !busy;
            foreach (var e in new UIElement[] { fitSeg, zoomSlide, ditherSw }) e.IsEnabled = editable;
            landscapeChip.Visibility = S.Media != null && S.Media.Width > S.Media.Height * 1.15 && l.Rotation % 180 == 0 && l.Fit != FitMode.Stretch ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateSpeedUi()
        {
            speedText.Text = interval + " ms  ·  " + (1000.0 / interval).ToString("0.#") + " fps";
            play.Interval = TimeSpan.FromMilliseconds(interval);
        }

        void UpdateFramesText()
        {
            var s = S;
            if (s.Media == null) { framesText.Text = "—"; return; }
            int n = Math.Min(s.Media.Frames.Count, s.Look.MaxFrames);
            framesText.Text = s.Media.Animated ? n + " of " + s.Media.Frames.Count : "1 (still picture)";
        }

        List<BitmapSource> cachedPreview0, cachedPreview1;

        List<BitmapSource> CurrentFrames()
        {
            var s = S;
            if (s.Media != null) return s.Preview;
            if (s.Cached == null) return new List<BitmapSource>();
            var cp = cur == 0 ? cachedPreview0 : cachedPreview1;
            if (cp == null || cp.Count != s.Cached.Count)
            {
                cp = s.Cached.Select(Render.From565).ToList();
                if (cur == 0) cachedPreview0 = cp; else cachedPreview1 = cp;
            }
            return cp;
        }

        void ShowFrame()
        {
            var fr = CurrentFrames();
            if (fr.Count == 0)
            {
                screenImg.Source = null; emptyHint.Visibility = Visibility.Visible;
                frameText.Text = "Screen " + (cur + 1) + " is empty";
                previewNote.Text = "Drop a GIF or picture to start";
                screenGrid.Cursor = Cursors.Hand;
                HighlightThumb(-1);
                return;
            }
            emptyHint.Visibility = Visibility.Collapsed;
            screenGrid.Cursor = S.Media != null ? Cursors.SizeAll : Cursors.Arrow;
            frame = ((frame % fr.Count) + fr.Count) % fr.Count;
            screenImg.Source = fr[frame];
            frameText.Text = fr.Count > 1 ? "Frame " + (frame + 1) + " of " + fr.Count : "Still picture";
            previewNote.Text = S.Media != null ? "Real 240 × 480 screen — what you see is what the keyboard shows" : "Last version sent to the keyboard (source file not loaded)";
            HighlightThumb(frame);
        }

        void Advance()
        {
            var fr = CurrentFrames();
            if (fr.Count <= 1 || dragging) return;
            frame = (frame + 1) % fr.Count;
            ShowFrame();
        }

        void UpdatePlay()
        {
            bool anim = CurrentFrames().Count > 1;
            playBtn.IsEnabled = anim;
            playBtn.Glyph = playing ? "" : "";
            if (playing && anim) play.Start(); else play.Stop();
        }

        void BuildThumbs()
        {
            thumbs.Children.Clear();
            var fr = CurrentFrames();
            if (fr.Count <= 1) { thumbs.Visibility = Visibility.Collapsed; return; }
            thumbs.Visibility = Visibility.Visible;
            for (int i = 0; i < fr.Count; i++)
            {
                int idx = i;
                var im = new Image { Source = fr[i], Width = 30, Height = 60, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
                var b = new Border { Child = im, BorderThickness = new Thickness(2), BorderBrush = K.B(Colors.Transparent), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, ToolTip = "Frame " + (i + 1) };
                b.MouseLeftButtonUp += (s, e) => { playing = false; frame = idx; ShowFrame(); UpdatePlay(); };
                thumbs.Children.Add(b);
            }
            HighlightThumb(frame);
        }

        void HighlightThumb(int i)
        {
            for (int k = 0; k < thumbs.Children.Count; k++)
                ((Border)thumbs.Children[k]).BorderBrush = K.B(k == i ? K.Accent : Colors.Transparent);
        }

        void UpdateSummary()
        {
            Func<Slot, string> d = s => s.Media != null ? (s.Out565.Count == 1 ? "1 picture" : s.Out565.Count + " frames")
                                       : s.Cached != null ? s.Cached.Count + (s.Cached.Count == 1 ? " frame" : " frames") + " (kept)" : "empty";
            int frames = slots.Sum(x => x.FramesToSend().Count);
            double rate = Math.Max(5000, Store.Settings.D("bytesPerSec", 30000));
            double secs = 14 + frames * (double)Keyboard.SlotBytes / rate;
            sendSummary.Text = "Screen 1: " + d(slots[0]) + "   ·   Screen 2: " + d(slots[1]) + "\nTakes about " + Dur(secs) + ". You can keep typing while it sends.";
            sendBtn.IsEnabled = !busy && deviceOk && slots.Any(x => x.HasContent);
        }

        static string Dur(double s)
        {
            if (s < 60) return Math.Max(5, (int)Math.Round(s / 5) * 5) + " seconds";
            int m = (int)(s / 60), r = (int)(s % 60);
            return m + " min" + (r >= 10 ? " " + r + " s" : "");
        }

        // ───────────────────────────── editing ─────────────────────────────

        void Rerender(bool all)
        {
            var s = S;
            if (s.Media == null) { ShowFrame(); return; }
            s.RenderAll();
            s.SaveState();
            SyncLookUi();
            ShowFrame();
            BuildThumbs();
            UpdateFramesText();
            UpdateSummary();
            UpdatePlay();
        }

        /// <summary>Instant feedback while dragging/zooming: render only the visible frame.</summary>
        void QuickRender()
        {
            var s = S;
            if (s.Media == null || s.Picked.Count == 0) return;
            screenImg.Source = s.RenderOne(frame);
        }

        void Rotate(int by)
        {
            if (S.Media == null) return;
            S.Look.Rotation = ((S.Look.Rotation + by) % 360 + 360) % 360;
            S.Look.Reset(); SyncLookUi(); Rerender(true);
        }

        bool dragging;
        Point dragStart; double panX0, panY0;

        void HookPreviewMouse()
        {
            screenGrid.MouseLeftButtonDown += (s, e) =>
            {
                if (busy) return;
                if (S.Media == null) { Browse(); return; }
                dragging = true; dragStart = e.GetPosition(screenGrid); panX0 = S.Look.PanX; panY0 = S.Look.PanY;
                screenGrid.CaptureMouse(); e.Handled = true;
            };
            screenGrid.MouseMove += (s, e) =>
            {
                if (!dragging) return;
                var p = e.GetPosition(screenGrid);
                S.Look.PanX = Math.Round(panX0 + p.X - dragStart.X);
                S.Look.PanY = Math.Round(panY0 + p.Y - dragStart.Y);
                QuickRender();
            };
            screenGrid.MouseLeftButtonUp += (s, e) =>
            {
                if (!dragging) return;
                dragging = false; screenGrid.ReleaseMouseCapture();
                Rerender(true);
            };
            screenGrid.MouseWheel += (s, e) =>
            {
                if (busy || S.Media == null) return;
                var l = S.Look;
                double z0 = l.Zoom, z1 = Math.Max(0.25, Math.Min(4, z0 * Math.Pow(1.12, e.Delta / 120.0)));
                var p = e.GetPosition(screenGrid);
                double cx = p.X - Keyboard.W / 2.0, cy = p.Y - Keyboard.H / 2.0;
                l.PanX = Math.Round(cx - (cx - l.PanX) * z1 / z0);
                l.PanY = Math.Round(cy - (cy - l.PanY) * z1 / z0);
                l.Zoom = z1;
                zoomSlide.Value = z1 * 100; zoomText.Text = (int)Math.Round(z1 * 100) + "%";
                QuickRender();
                rerender.Stop(); rerender.Start();
                e.Handled = true;
            };
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (busy || Keyboard_FocusIsText()) return;
            if (e.Key == Key.Space) { playing = !playing; UpdatePlay(); e.Handled = true; }
            else if (e.Key == Key.Right) { playing = false; frame++; ShowFrame(); UpdatePlay(); e.Handled = true; }
            else if (e.Key == Key.Left) { playing = false; frame--; ShowFrame(); UpdatePlay(); e.Handled = true; }
            else if (e.Key == Key.O && (System.Windows.Input.Keyboard.Modifiers & ModifierKeys.Control) != 0) { Browse(); e.Handled = true; }
        }

        static bool Keyboard_FocusIsText() { return System.Windows.Input.Keyboard.FocusedElement is TextBox; }

        static string DroppedFile(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return null;
            return Media.Extensions.Contains(System.IO.Path.GetExtension(files[0]).ToLowerInvariant()) ? files[0] : null;
        }

        void Browse()
        {
            if (busy) return;
            var d = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose a picture or GIF for Screen " + (cur + 1),
                Filter = "Pictures and GIFs|*.gif;*.png;*.jpg;*.jpeg;*.bmp;*.webp;*.tif;*.tiff|All files|*.*"
            };
            var last = Store.Settings.S("lastDir", "");
            if (Directory.Exists(last)) d.InitialDirectory = last;
            if (d.ShowDialog(this) == true)
            {
                Store.Settings.Set("lastDir", System.IO.Path.GetDirectoryName(d.FileName));
                LoadFile(d.FileName, S, true);
            }
        }

        void LoadFile(string path, Slot slot, bool fresh)
        {
            if (slot == S) { frameText.Text = "Opening " + System.IO.Path.GetFileName(path) + "…"; }
            Task.Factory.StartNew(() => Media.Load(path)).ContinueWith(t =>
            {
                if (t.IsFaulted)
                {
                    var ex = t.Exception.GetBaseException();
                    Store.Log("load failed " + path + ": " + ex.Message);
                    if (fresh) Toast("Couldn't open that file: " + ex.Message);
                    if (slot == S) ShowFrame();
                    return;
                }
                slot.Media = t.Result;
                if (fresh)
                {
                    slot.Look.Reset(); slot.Look.Rotation = 0; slot.Look.FlipH = false; slot.Look.Fit = FitMode.Fill;
                    slot.Look.MaxFrames = Keyboard.MaxFramesPerSlot;
                    if (slot.Media.Animated)
                    {
                        interval = slot.SuggestedIntervalMs(); speedSlide.Value = interval; Store.Settings.Set("interval", interval);
                        Toast("Loaded " + slot.Media.Frames.Count + " frames — speed set to match the GIF");
                    }
                }
                slot.RenderAll();
                slot.SaveState();
                if (slot == S) { frame = 0; ApplySlotToUi(); } else UpdateSummary();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void RemoveMedia()
        {
            if (busy) return;
            S.Media = null; S.Out565.Clear(); S.Preview.Clear(); S.Picked.Clear();
            S.SaveState();
            ApplySlotToUi();
            Toast(S.Cached != null ? "Removed. The version already on the keyboard is kept." : "Screen " + (cur + 1) + " cleared");
        }

        void SaveAll()
        {
            foreach (var s in slots) s.SaveState();
            Store.Settings.Set("interval", interval);
            Store.Settings.Save();
        }

        // ───────────────────────────── device ─────────────────────────────

        void PollDevice()
        {
            if (busy) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                HidPort p = null; bool oem = false;
                try { p = Keyboard.FindPort(); } catch { }
                try { oem = Process.GetProcessesByName("Timeless65").Length > 0; } catch { }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (deviceOk && p == null) { knobPage.Invalidate(); lightPage.Invalidate(); fnPage.Invalidate(); }
                    deviceOk = p != null; oemRunning = oem;
                    devDot.Fill = K.B(deviceOk ? K.Good : K.Bad);
                    devText.Text = deviceOk ? (p.Path.ToLowerInvariant().Contains("pid_5088") ? "Connected · 2.4 GHz" : "Connected · USB") : "Keyboard not connected";
                    syncBtn.IsEnabled = deviceOk && !busy;
                    oemWarn.Visibility = oem ? Visibility.Visible : Visibility.Collapsed;
                    oemText.Text = "The original Timeless65 app is running. Close it (also from the system tray) before sending — both apps talking to the keyboard at once can break the upload.";
                    UpdateSummary();
                }));
            });
        }

        /// <summary>Read-only: take the current speed from the keyboard if we never saved one.</summary>
        void ReadDeviceSpeed()
        {
            if (Store.Settings.V.ContainsKey("interval")) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    using (var k = Keyboard.Open())
                    {
                        var cfg = k.ReadConfigOnce();
                        int iv = Keyboard.GetInterval(cfg);
                        if (iv >= Keyboard.MinIntervalMs && iv <= 1000)
                            Dispatcher.BeginInvoke(new Action(() => { interval = iv; speedSlide.Value = iv; UpdateSpeedUi(); }));
                    }
                }
                catch (Exception ex) { Store.Log("read config: " + ex.Message); }
            });
        }

        void SyncClock()
        {
            if (busy) return;
            syncBtn.IsEnabled = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string msg;
                try { using (var k = Keyboard.Open()) k.SyncClock(); msg = "Keyboard clock set to " + DateTime.Now.ToString("HH:mm"); Store.Log("clock synced"); }
                catch (Exception ex) { msg = "Clock sync failed: " + ex.Message; Store.Log("clock: " + ex); }
                Dispatcher.BeginInvoke(new Action(() => { Toast(msg); syncBtn.IsEnabled = deviceOk; }));
            });
        }

        void Send()
        {
            if (busy) return;
            if (oemRunning && !AppDialog.Ask(this, DlgKind.Warning, "The original app is running",
                "The original Timeless65 app is still running. It also talks to the keyboard and can break the upload.\n\nClose it first (check the system tray), or send anyway.", "Send anyway", "Cancel")) return;

            var f1 = slots[0].FramesToSend().ToList();
            var f2 = slots[1].FramesToSend().ToList();
            byte[] stream = Keyboard.BuildStream(f1, f2);
            int show = activeSlot, iv = interval;
            busy = true; cancelReq = false;
            SetBusyUi(true);
            sendStatus.Text = "Starting…"; bar.Set(0);
            Store.Log("upload start: " + f1.Count + "+" + f2.Count + " frames, interval " + iv + ", show " + (show + 1));
            var t0 = DateTime.Now;
            var th = new Thread(() =>
            {
                string err = null; bool cancelled = false;
                DateTime dataStart = DateTime.MinValue;
                try
                {
                    using (var k = Keyboard.Open())
                    {
                        k.UploadScreens(stream, f1.Count, f2.Count, show, iv, (stage, done, total) =>
                        {
                            if (stage == 2 && dataStart == DateTime.MinValue) dataStart = DateTime.Now;
                            Dispatcher.BeginInvoke(new Action(() => Progress(stage, done, total, dataStart)));
                        }, () => cancelReq);
                    }
                    cancelled = cancelReq;
                }
                catch (Exception ex) { err = ex.Message; Store.Log("upload error: " + ex); }
                double secs = (DateTime.Now - dataStart).TotalSeconds;
                if (err == null && !cancelled && dataStart != DateTime.MinValue && secs > 3)
                    Store.Settings.Set("bytesPerSec", (int)(stream.Length / secs));
                Dispatcher.BeginInvoke(new Action(() => Finished(err, cancelled, f1, f2, (DateTime.Now - t0).TotalSeconds)));
            }) { IsBackground = true, Name = "upload" };
            th.Start();
        }

        void Progress(int stage, long done, long total, DateTime dataStart)
        {
            if (stage == 0) { sendStatus.Text = "Preparing the keyboard…"; bar.Set(0.01); }
            else if (stage == 1) { sendStatus.Text = "Clearing the screen memory (about 12 seconds)…"; bar.Set(0.02); }
            else
            {
                double t = total > 0 ? done / (double)total : 0;
                bar.Set(0.03 + 0.97 * t);
                string eta = "";
                double el = (DateTime.Now - dataStart).TotalSeconds;
                if (t > 0.02 && el > 2) eta = "  ·  about " + Dur(el / t - el) + " left";
                sendStatus.Text = "Sending " + (int)(t * 100) + "%" + eta;
            }
        }

        void Finished(string err, bool cancelled, List<byte[]> f1, List<byte[]> f2, double secs)
        {
            busy = false;
            SetBusyUi(false);
            if (err != null)
            {
                bar.Set(0);
                sendStatus.Text = "Upload failed: " + err + " Try again — if it keeps failing, re-plug the USB cable.";
                sendStatus.Foreground = K.B(K.Bad);
            }
            else if (cancelled)
            {
                sendStatus.Text = "Stopped. The screen may look incomplete until you send again.";
                sendStatus.Foreground = K.B(K.Warn);
            }
            else
            {
                bar.Set(1);
                sendStatus.Foreground = K.B(K.Good);
                sendStatus.Text = "Done in " + Dur(secs) + " — the keyboard is showing Screen " + (activeSlot + 1) + ".";
                // remember exactly what is on the keyboard so the other screen survives future uploads
                if (slots[0].Media != null) slots[0].SaveCache(f1);
                if (slots[1].Media != null) slots[1].SaveCache(f2);
                Toast("Sent to your keyboard ✓");
                Store.Log("upload done in " + (int)secs + " s");
            }
            Store.Settings.Save();
            UpdateSummary();
        }

        void SetBusyUi(bool on)
        {
            progressBox.Visibility = Visibility.Visible;
            if (on) sendStatus.Foreground = K.B(K.Sub);
            cancelBtn.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            sendBtn.IsEnabled = !on && deviceOk;
            sendBtn.Text = on ? "Sending…" : "Send to keyboard";
            syncBtn.IsEnabled = !on && deviceOk;
            slotSeg.IsEnabled = !on; showSeg.IsEnabled = !on;
            foreach (UIElement c in controls.Children) if (c != controls.Children[controls.Children.Count - 1]) c.IsEnabled = !on;
            SyncLookUi();
        }

        // ───────────────────────────── misc ─────────────────────────────

        DispatcherTimer toastTimer;
        void Toast(string s)
        {
            toastText.Text = s;
            K.Fade(toast, 1, 180);
            if (toastTimer == null) { toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) }; toastTimer.Tick += (a, b) => { toastTimer.Stop(); K.Fade(toast, 0, 400); }; }
            toastTimer.Stop(); toastTimer.Start();
        }

        void DarkTitleBar()
        {
            try { var h = new WindowInteropHelper(this).Handle; int on = 1; DwmSetWindowAttribute(h, 20, ref on, 4); } catch { }
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        void ScheduleShot()
        {
            if (Environment.GetCommandLineArgs().Contains("--bottom")) scroll.ScrollToEnd();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try
                {
                    var el = (FrameworkElement)Content;
                    var dpi = VisualTreeHelper.GetDpi(this);
                    var rtb = new RenderTargetBitmap((int)(el.ActualWidth * dpi.DpiScaleX), (int)(el.ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
                    rtb.Render(el);
                    Render.SavePng(rtb, shotPath);
                }
                catch (Exception ex) { Store.Log("shot: " + ex); }
                Close();
            };
            t.Start();
        }
    }

    /// <summary>Command-line helpers used for testing without clicking.</summary>
    static class Cli
    {
        public static int Probe(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in HidPort.Find(x => Keyboard.Ids.Any(id => x.Contains(id))))
                sb.AppendLine(string.Format("{0}  page=0x{1:X4} usage=0x{2:X2} in={3} out={4}", p.Path, p.UsagePage, p.Usage, p.InLen, p.OutLen));
            var port = Keyboard.FindPort();
            sb.AppendLine("screen interface: " + (port == null ? "NOT FOUND" : port.Path));
            if (port != null)
            {
                using (var k = Keyboard.Open())
                {
                    var cfg = k.ReadConfigOnce();
                    sb.AppendLine("config: " + Keyboard.Hex(cfg));
                    sb.AppendLine(string.Format("active={0} frames1={1} frames2={2} interval={3}ms clock={4:X2}:{5:X2}:{6:X2} {7:X2}-{8:X2}-{9:X2}",
                        cfg[Keyboard.CfgActive], cfg[Keyboard.CfgCount1], cfg[Keyboard.CfgCount2], Keyboard.GetInterval(cfg),
                        cfg[0x25], cfg[0x24], cfg[0x23], cfg[0x27], cfg[0x28], cfg[0x29]));
                }
            }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Read-only: VIA protocol version, layers and current knob mapping.</summary>
        public static int KnobProbe(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            try
            {
                v.Trace = s => sb.AppendLine("  " + s);
                sb.AppendLine("protocol " + v.ProtocolVersion());
                int layers = v.LayerCount();
                sb.AppendLine("layers " + layers);
                for (int l = 0; l < layers; l++)
                    try { sb.AppendLine(string.Format("layer {0} buf: click=0x{1:X4} esc(1,0)=0x{2:X4} ccw=0x{3:X4} cw=0x{4:X4}", l, v.GetKeyBuf(l, 0, 15), v.GetKeyBuf(l, 1, 0), v.GetTurn(l, false), v.GetTurn(l, true))); }
                    catch (Exception ex) { sb.AppendLine("buf error " + ex.Message); }
                for (int l = 0; l < layers; l++)
                {
                    string turn;
                    try { turn = string.Format("ccw=0x{0:X4} cw=0x{1:X4}", v.GetTurn(l, false), v.GetTurn(l, true)); }
                    catch (Exception ex) { turn = "encoder: " + ex.Message; }
                    sb.AppendLine(string.Format("layer {0}: click(0,15)=0x{1:X4}  {2}", l, v.GetKey(l, Via.KnobRow, Via.KnobCol), turn));
                }
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex.Message); }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Restores key (0,15) to 0x0000 (factory) on every layer — earlier builds wrote the knob press there.</summary>
        public static int KnobCleanup(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            try
            {
                int layers = v.LayerCount();
                for (int l = 0; l < layers; l++)
                {
                    int was = v.GetKeyBuf(l, 0, 15);
                    if (was != 0) v.SetKeyBuf(l, 0, 15, 0);
                    sb.AppendLine(string.Format("layer {0}: (0,15) 0x{1:X4} -> 0x{2:X4}   click(1,15)=0x{3:X4}", l, was, v.GetKeyBuf(l, 0, 15), v.GetKeyBuf(l, 1, 15)));
                }
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex.Message); }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Test hook: --light-watch out.txt seconds logs every change of lighting values (read-only).</summary>
        public static int LightWatch(string outPath, int seconds)
        {
            var sb = new System.Text.StringBuilder(); string last = null;
            using (var v = Via.Open())
            {
                var end = Environment.TickCount + seconds * 1000;
                while (Environment.TickCount < end)
                {
                    var c = v.GetValue(Via.LightCh, Via.LColor, 2);
                    string s = string.Format("effect {0} bright {1} hue {2} sat {3}", v.GetValue(Via.LightCh, Via.LEffect, 1)[0], v.GetValue(Via.LightCh, Via.LBrightness, 1)[0], c[0], c[1]);
                    if (s != last) { sb.AppendLine(DateTime.Now.ToString("HH:mm:ss.f") + "  " + s); last = s; File.WriteAllText(outPath, sb.ToString()); }
                    Thread.Sleep(150);
                }
            }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Test hook: --light-set out.txt b0 [b1 b2 ...] writes raw bytes to colour id 4 (not saved), reads back.</summary>
        public static int LightSet(string[] p)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            {
                v.Trace = s => sb.AppendLine("  " + s);
                v.RawCmd(0x08, 3, 4);
                if (p.Length > 1) v.SetValue(Via.LightCh, Via.LColor, p.Skip(1).Select(x => (byte)int.Parse(x)).ToArray());
                v.RawCmd(0x08, 3, 4);
            }
            File.WriteAllText(p[0], sb.ToString());
            return 0;
        }

        /// <summary>Read-only: tries the VIA lighting "get value" formats.</summary>
        public static int LightProbe(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            {
                v.Trace = s => sb.AppendLine("  " + s);
                // VIA v3 custom UI: 0x08 channel id
                for (int id = 1; id <= 4; id++) { try { v.RawCmd(0x08, 3, (byte)id); } catch (Exception ex) { sb.AppendLine("  ch3 id" + id + ": " + ex.Message); } }
                // legacy lighting ids
                // same-value write test (no change, not saved)
                if (outPath.EndsWith("w.txt"))
                {
                    var b = v.GetValue(Via.LightCh, Via.LBrightness, 1)[0];
                    v.SetValue(Via.LightCh, Via.LBrightness, b);
                    sb.AppendLine("brightness before " + b + " after " + v.GetValue(Via.LightCh, Via.LBrightness, 1)[0]);
                }
            }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Read-only: dumps the whole 8x16 keymap of every layer.</summary>
        public static int KeymapDump(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            try
            {
                int layers = v.LayerCount();
                for (int l = 0; l < layers; l++)
                {
                    sb.AppendLine("layer " + l);
                    for (int r = 0; r < 8; r++)
                    {
                        sb.Append("  r" + r + ":");
                        for (int c = 0; c < 16; c++) sb.Append(" " + v.GetKeyBuf(l, r, c).ToString("X4"));
                        sb.AppendLine();
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex.Message); }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        /// <summary>Writes back the CURRENT layer-0 knob values (no change) and reads them again.</summary>
        public static int KnobSelfTest(string outPath)
        {
            var sb = new System.Text.StringBuilder();
            using (var v = Via.Open())
            try
            {
                v.Trace = s => sb.AppendLine("  " + s);
                int click = v.GetKeyBuf(0, Via.KnobRow, Via.KnobCol), ccw = v.GetTurn(0, false), cw = v.GetTurn(0, true);
                sb.AppendLine(string.Format("before: click=0x{0:X4} ccw=0x{1:X4} cw=0x{2:X4}", click, ccw, cw));
                v.SetKeyBuf(0, Via.KnobRow, Via.KnobCol, click);
                v.SetTurn(0, false, ccw);
                v.SetTurn(0, true, cw);
                sb.AppendLine(string.Format("after:  click=0x{0:X4} ccw=0x{1:X4} cw=0x{2:X4}", v.GetKeyBuf(0, Via.KnobRow, Via.KnobCol), v.GetTurn(0, false), v.GetTurn(0, true)));
            }
            catch (Exception ex) { sb.AppendLine("ERROR " + ex.Message); }
            File.WriteAllText(outPath, sb.ToString());
            return 0;
        }

        public static int Sync(string outPath)
        {
            using (var k = Keyboard.Open())
            {
                k.SyncClock();
                var cfg = k.ReadConfigOnce();
                if (outPath != null) File.WriteAllText(outPath, "config after: " + Keyboard.Hex(cfg));
            }
            return 0;
        }

        public static int RenderSheet(string src, string outPng)
        {
            var m = Media.Load(src);
            var slot = new Slot { Media = m };
            slot.RenderAll();
            int n = slot.Preview.Count, cols = Math.Min(n, 10), rows = (n + cols - 1) / cols;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                for (int i = 0; i < n; i++) dc.DrawImage(slot.Preview[i], new Rect((i % cols) * 244, (i / cols) * 484, 240, 480));
            var rtb = new RenderTargetBitmap(cols * 244, rows * 484, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            Render.SavePng(rtb, outPng);
            File.WriteAllText(outPng + ".txt", string.Format("source {0}x{1}, {2} frames, {3} ms total; sent {4} frames; suggested interval {5} ms",
                m.Width, m.Height, m.Frames.Count, m.TotalMs, n, slot.SuggestedIntervalMs()));
            return 0;
        }

        /// <summary>--upload file log [--dry] : sends file to screen 1 (screen 2 from cache/blank).</summary>
        public static int Upload(string src, string logPath, bool dryRun)
        {
            var log = new StreamWriter(logPath + (dryRun ? ".status" : ""), false) { AutoFlush = true };
            var s1 = new Slot { Index = 0 }; var s2 = new Slot { Index = 1 };
            s1.LoadState(); s2.LoadState();
            s1.Media = Media.Load(src); s1.Look = new Look();
            s1.RenderAll();
            int iv = Store.Settings.I("interval", s1.SuggestedIntervalMs());
            var f1 = s1.FramesToSend(); var f2 = s2.FramesToSend();
            var stream = Keyboard.BuildStream(f1, f2);
            log.WriteLine("frames " + f1.Count + "+" + f2.Count + " bytes " + stream.Length + " interval " + iv);
            var t0 = DateTime.Now; int lastPct = -1;
            using (var k = dryRun ? Keyboard.OpenDry(logPath) : Keyboard.Open())
            {
                k.UploadScreens(stream, f1.Count, f2.Count, 0, iv, (stage, done, total) =>
                {
                    int pct = (int)(done * 100 / Math.Max(1, total));
                    if (stage < 2 || pct / 5 != lastPct / 5) { lastPct = pct; log.WriteLine(string.Format("{0,6:0.0}s stage {1} {2}%", (DateTime.Now - t0).TotalSeconds, stage, pct)); }
                }, () => false);
            }
            log.WriteLine(string.Format("done in {0:0.0}s", (DateTime.Now - t0).TotalSeconds));
            if (!dryRun) { s1.SaveCache(f1); s1.SaveState(); }
            return 0;
        }
    }
}
