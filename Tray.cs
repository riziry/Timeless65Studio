using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace T65
{
    /// <summary>
    /// Window switching with the knob. The knob sends F23 (left) / F24 (right); a low-level keyboard
    /// hook swallows those and drives the real Alt+Tab switcher: Alt is held while the knob turns and
    /// released shortly after it stops, which picks the highlighted window.
    /// The same hook handles the knob-press shortcuts (F21 / F22) and the next-preset key (F20).
    /// </summary>
    public static class Switcher
    {
        public const int KeyLeft = 0x72, KeyRight = 0x73;   // QMK KC_F23 / KC_F24
        const int VK_F21 = 0x84, VK_F22 = 0x85, WM_APP_ASSIST = 0x8002;

        // ── next knob preset: an Fn key (Fn + N when it's switched on on the Knob page) sends F20 ──
        public const int KeyNextPreset = 0x6F;   // QMK KC_F20
        const int VK_F20 = 0x83, WM_APP_PRESET = 0x8003;
        /// <summary>Called (on the hook's thread) when the next-preset key is pressed; set by the main window.</summary>
        public static Action NextPreset;
        static bool f20Down;
        const int VK_F23 = 0x86, VK_F24 = 0x87, VK_TAB = 0x09, VK_SHIFT = 0x10, VK_LMENU = 0xA4;

        // ── knob-press shortcuts performed by the app (the knob sends F21 on the normal layer, F22 with Fn) ──
        public static readonly int[] Assist = { Store.Settings.I("pressAssist0", 0), Store.Settings.I("pressAssist1", 0) };
        public static int AssistKey(int layer) { return layer == 0 ? 0x70 : 0x71; }   // QMK KC_F21 / KC_F22
        public static void SetAssist(int layer, int combo)
        {
            Assist[layer] = combo;
            Store.Settings.Set("pressAssist" + layer, combo); Store.Settings.Save();
        }

        static void RunAssist(int layer)
        {
            int kc = Assist[layer];
            if (kc == 0) return;
            if (kc == (Keys.Win | 0x0F)) { LockWorkStation(); return; }   // Windows refuses a simulated Win+L
            if (kc == (Keys.Win | Keys.Tab)) { TaskViewPress(); return; }
            int vk = Keys.VkFromHid(kc & 0xFF);
            if (vk <= 0) { Store.Log("assist: no key for " + kc.ToString("X4")); return; }
            var mods = new List<int>();
            if ((kc & Keys.Ctrl) != 0) mods.Add(0xA2);
            if ((kc & Keys.Shift) != 0) mods.Add(0xA0);
            if ((kc & Keys.Alt) != 0) mods.Add(VK_LMENU);
            if ((kc & Keys.Win) != 0) mods.Add(0x5B);
            foreach (var m in mods) Key(m, false);
            Key(vk, false); Key(vk, true);
            for (int i = mods.Count - 1; i >= 0; i--) Key(mods[i], true);
        }

        // ── knob press = Task view: the first press opens it, the next press while it is still open picks the window (Enter) ──
        const int VK_RETURN = 0x0D, VK_LWIN = 0x5B;
        static IntPtr tvBefore, tvWindow, tvTimer;
        static int tvTicks;

        static void TaskViewPress()
        {
            if (altHeld) { Release(); return; }   // pressing while turning through windows (Alt + Tab) picks the window right away
            var fg = GetForegroundWindow();
            if (fg != IntPtr.Zero && (fg == tvWindow || IsTaskView(fg)))
            {
                Store.Log("knob press: task view open (" + ClassOf(fg) + "), Enter");
                tvWindow = IntPtr.Zero;
                Key(VK_RETURN, false); Key(VK_RETURN, true);
                return;
            }
            Store.Log("knob press: opening task view (from " + ClassOf(fg) + ")");
            tvBefore = fg; tvWindow = IntPtr.Zero; tvTicks = 0;
            Key(VK_LWIN, false); Key(VK_TAB, false); Key(VK_TAB, true); Key(VK_LWIN, true);
            // find out which window Task view is: the one that takes the foreground next (checked by a timer, never by waiting here,
            // because this thread also runs the keyboard hook)
            if (tvTimer != IntPtr.Zero) KillTimer(IntPtr.Zero, tvTimer);
            tvTimer = SetTimer(IntPtr.Zero, IntPtr.Zero, 50, IntPtr.Zero);
        }

        static void TaskViewTick()
        {
            var fg = GetForegroundWindow();
            bool found = fg != IntPtr.Zero && fg != tvBefore;
            if (found) { tvWindow = fg; Store.Log("knob press: task view is " + ClassOf(fg)); }
            else if (tvTicks + 1 >= 40) Store.Log("knob press: no task view window showed up");
            if (found || ++tvTicks >= 40) { KillTimer(IntPtr.Zero, tvTimer); tvTimer = IntPtr.Zero; }   // gives up after about 2 s
        }

        /// <summary>Task view or Alt + Tab of Windows 11 / 10, also when they were opened some other way.</summary>
        static bool IsTaskView(IntPtr h)
        {
            var c = ClassOf(h);
            return IsWindowVisible(h) && (c == "XamlExplorerHostIslandWindow" || c == "MultitaskingViewFrame");
        }

        static string ClassOf(IntPtr h) { var sb = new System.Text.StringBuilder(256); GetClassName(h, sb, sb.Capacity); return sb.ToString(); }

        const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104, WM_TIMER = 0x113, WM_APP_STEP = 0x8001, WM_QUIT = 0x12;
        const int LLKHF_INJECTED = 0x10;

        public static int ReleaseMs = 650;
        static Thread thread;
        static uint threadId;
        static IntPtr hook, timer;
        static HookProc proc;
        static bool altHeld;
        public static int Steps;   // for diagnostics

        public static void Start()
        {
            if (thread != null) return;
            ReleaseMs = Math.Max(250, Math.Min(2000, Store.Settings.I("switchReleaseMs", 650)));
            thread = new Thread(Loop) { IsBackground = true, Name = "knob-switcher" };
            thread.Start();
        }

        public static void Stop()
        {
            if (thread == null) return;
            PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            thread.Join(1000);
            thread = null;
        }

        static void Loop()
        {
            threadId = GetCurrentThreadId();
            proc = Hook;
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) { Store.Log("switcher: hook failed " + Marshal.GetLastWin32Error()); return; }
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
            {
                if (m.message == WM_APP_STEP) Step(m.wParam != IntPtr.Zero);
                else if (m.message == WM_APP_ASSIST) RunAssist(m.wParam.ToInt32());
                else if (m.message == WM_TIMER && m.wParam == timer) Release();
                else if (m.message == WM_TIMER && tvTimer != IntPtr.Zero && m.wParam == tvTimer) TaskViewTick();
                else if (m.message == WM_APP_PRESET) { var next = NextPreset; if (next != null) next(); }
            }
            Release();
            UnhookWindowsHookEx(hook);
        }

        static IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8);
                if ((vk == VK_F23 || vk == VK_F24) && (flags & LLKHF_INJECTED) == 0)
                {
                    int msg = w.ToInt32();
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                        PostThreadMessage(threadId, WM_APP_STEP, (IntPtr)(vk == VK_F24 ? 1 : 0), IntPtr.Zero);
                    return (IntPtr)1;   // the knob keys never reach other apps
                }
                if (vk == VK_F20 && (flags & LLKHF_INJECTED) == 0)
                {
                    int msg = w.ToInt32();
                    bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                    if (down && !f20Down) PostThreadMessage(threadId, WM_APP_PRESET, IntPtr.Zero, IntPtr.Zero);   // once per press, not on key repeat
                    f20Down = down;
                    return (IntPtr)1;
                }
                if ((vk == VK_F21 || vk == VK_F22) && (flags & LLKHF_INJECTED) == 0)
                {
                    int msg = w.ToInt32();
                    int layer = vk == VK_F21 ? 0 : 1;
                    if (Assist[layer] != 0)
                    {
                        if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN) PostThreadMessage(threadId, WM_APP_ASSIST, (IntPtr)layer, IntPtr.Zero);
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(hook, code, w, l);
        }

        static void Step(bool forward)
        {
            Steps++;
            if (!altHeld) { Key(VK_LMENU, false); altHeld = true; }
            if (!forward) Key(VK_SHIFT, false);
            Key(VK_TAB, false); Key(VK_TAB, true);
            if (!forward) Key(VK_SHIFT, true);
            if (timer != IntPtr.Zero) KillTimer(IntPtr.Zero, timer);
            timer = SetTimer(IntPtr.Zero, IntPtr.Zero, (uint)ReleaseMs, IntPtr.Zero);
        }

        static void Release()
        {
            if (timer != IntPtr.Zero) { KillTimer(IntPtr.Zero, timer); timer = IntPtr.Zero; }
            if (altHeld) { Key(VK_LMENU, true); altHeld = false; }
        }

        static void Key(int vk, bool up)
        {
            // Win, arrows, Ins/Del/Home/End/PgUp/PgDn are "extended" keys
            bool ext = vk == 0x5B || vk == 0x5C || (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E;
            var i = new INPUT { type = 1, wVk = (ushort)vk, wScan = (ushort)MapVirtualKey((uint)vk, 0), dwFlags = (up ? 2u : 0u) | (ext ? 1u : 0u) };
            SendInput(1, new[] { i }, Marshal.SizeOf(typeof(INPUT)));
        }

        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public int message; public IntPtr wParam, lParam; public int time, x, y; }
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        struct INPUT
        {
            [FieldOffset(0)] public int type;
            [FieldOffset(8)] public ushort wVk;
            [FieldOffset(10)] public ushort wScan;
            [FieldOffset(12)] public uint dwFlags;
            [FieldOffset(16)] public uint time;
            [FieldOffset(24)] public IntPtr extra;
        }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint tid);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint tid, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr fn);
        [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, IntPtr id);
        [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int max);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    }

    /// <summary>System-tray icon and "start with Windows".</summary>
    public static class Tray
    {
        static System.Windows.Forms.NotifyIcon icon;
        static System.Drawing.Icon appIcon;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Timeless65Studio";

        public static bool KeepRunning
        {
            get { return Store.Settings.I("tray", 0) == 1; }
            set { Store.Settings.Set("tray", value ? 1 : 0); Store.Settings.Save(); }
        }

        public static bool StartWithWindows
        {
            get
            {
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(RunName) != null; }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                        if (value) k.SetValue(RunName, "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --tray");
                        else k.DeleteValue(RunName, false);
                }
                catch (Exception ex) { Store.Log("autostart: " + ex.Message); }
            }
        }

        /// <summary>Orange rounded square with a knob — used for the window and the tray.</summary>
        public static System.Drawing.Icon AppIcon
        {
            get
            {
                if (appIcon != null) return appIcon;
                using (var bmp = new System.Drawing.Bitmap(32, 32))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                        {
                            int r = 9; var rc = new System.Drawing.Rectangle(1, 1, 30, 30);
                            path.AddArc(rc.X, rc.Y, r, r, 180, 90); path.AddArc(rc.Right - r, rc.Y, r, r, 270, 90);
                            path.AddArc(rc.Right - r, rc.Bottom - r, r, r, 0, 90); path.AddArc(rc.X, rc.Bottom - r, r, r, 90, 90);
                            path.CloseFigure();
                            using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(rc, System.Drawing.Color.FromArgb(255, 138, 61), System.Drawing.Color.FromArgb(255, 94, 58), 45f))
                                g.FillPath(br, path);
                        }
                        using (var dark = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(26, 16, 6))) g.FillEllipse(dark, 8, 8, 16, 16);
                        using (var dot = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, 164, 99))) g.FillEllipse(dot, 14.5f, 10, 3, 3);
                    }
                    appIcon = System.Drawing.Icon.FromHandle(bmp.GetHicon());
                }
                return appIcon;
            }
        }

        public static System.Windows.Media.ImageSource AppImage
        {
            get
            {
                return System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(AppIcon.Handle, System.Windows.Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
        }

        // knob presets for the menu (set by the main window)
        public static Func<List<string>> PresetNames;
        public static Func<int> PresetActive;
        public static Action<int> PresetApply;
        static readonly List<System.Windows.Forms.ToolStripItem> presetItems = new List<System.Windows.Forms.ToolStripItem>();

        public static void Show(Action open, Action quit)
        {
            if (icon != null) return;
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open Timeless65 Studio", null, (s, e) => open());
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => quit());
            menu.Opening += (s, e) => FillPresets(menu);
            icon = new System.Windows.Forms.NotifyIcon { Icon = AppIcon, Text = "Timeless65 Studio — knob window switching is on", ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) open(); };
        }

        /// <summary>Puts the knob presets in the menu, between "Open" and "Quit", with a tick on the one that is on the knob.</summary>
        static void FillPresets(System.Windows.Forms.ContextMenuStrip menu)
        {
            foreach (var it in presetItems) { menu.Items.Remove(it); it.Dispose(); }
            presetItems.Clear();
            var names = PresetNames != null ? PresetNames() : null;
            if (names == null || names.Count == 0) return;
            int active = PresetActive != null ? PresetActive() : -1;
            presetItems.Add(new System.Windows.Forms.ToolStripMenuItem("Knob preset") { Enabled = false });
            for (int i = 0; i < names.Count; i++)
            {
                int idx = i;
                var it = new System.Windows.Forms.ToolStripMenuItem(names[i].Replace("&", "&&")) { Checked = i == active };   // "&" would underline the next letter
                it.Click += (s, e) => { if (PresetApply != null) PresetApply(idx); };
                presetItems.Add(it);
            }
            presetItems.Add(new System.Windows.Forms.ToolStripSeparator());
            for (int i = 0; i < presetItems.Count; i++) menu.Items.Insert(2 + i, presetItems[i]);
        }

        public static void Balloon(string text)
        {
            if (icon != null) icon.ShowBalloonTip(3000, "Timeless65 Studio", text, System.Windows.Forms.ToolTipIcon.None);
        }

        public static void Hide() { if (icon != null) { icon.Visible = false; icon.Dispose(); icon = null; } }
    }
}
