using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace T65
{
    /// <summary>One opened HID interface with overlapped (timeout-able) report I/O.</summary>
    public sealed class HidPort : IDisposable
    {
        public string Path;
        public int InLen, OutLen;
        public int UsagePage, Usage;

        SafeFileHandle h;
        IntPtr inBuf, outBuf, ovW, ovR, evW, evR;

        public static List<HidPort> Find(Func<string, bool> pathFilter)
        {
            var list = new List<HidPort>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevs(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set == new IntPtr(-1)) return list;
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int req;
                    SetupDiGetDeviceInterfaceDetail(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req <= 0) continue;
                    IntPtr det = Marshal.AllocHGlobal(req);
                    try
                    {
                        Marshal.WriteInt32(det, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref d, det, req, out req, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(det + 4);
                        if (path == null || !pathFilter(path.ToLowerInvariant())) continue;
                        var p = new HidPort { Path = path };
                        if (p.ReadCaps()) list.Add(p);
                    }
                    finally { Marshal.FreeHGlobal(det); }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return list;
        }

        bool ReadCaps()
        {
            using (var hh = CreateFile(Path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (hh.IsInvalid) return false;
                IntPtr pd;
                if (!HidD_GetPreparsedData(hh, out pd)) return false;
                IntPtr caps = Marshal.AllocHGlobal(64);
                try
                {
                    if (HidP_GetCaps(pd, caps) != 0x110000) return false;
                    Usage = (ushort)Marshal.ReadInt16(caps, 0);
                    UsagePage = (ushort)Marshal.ReadInt16(caps, 2);
                    InLen = (ushort)Marshal.ReadInt16(caps, 4);
                    OutLen = (ushort)Marshal.ReadInt16(caps, 6);
                    return true;
                }
                finally { Marshal.FreeHGlobal(caps); HidD_FreePreparsedData(pd); }
            }
        }

        public void Open()
        {
            h = CreateFile(Path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (h.IsInvalid) throw new Exception("Could not open the keyboard (error " + Marshal.GetLastWin32Error() + ").");
            inBuf = Marshal.AllocHGlobal(Math.Max(InLen, 64));
            outBuf = Marshal.AllocHGlobal(Math.Max(OutLen, 64));
            ovW = Marshal.AllocHGlobal(32); ovR = Marshal.AllocHGlobal(32);
            evW = CreateEvent(IntPtr.Zero, true, false, null); evR = CreateEvent(IntPtr.Zero, true, false, null);
            HidD_FlushQueue(h);
        }

        void PrepOv(IntPtr ov, IntPtr ev)
        {
            for (int i = 0; i < 32; i += 8) Marshal.WriteInt64(ov, i, 0);
            Marshal.WriteIntPtr(ov, IntPtr.Size == 8 ? 24 : 16, ev);
            ResetEvent(ev);
        }

        public void Write(byte[] report, int timeoutMs)
        {
            var buf = new byte[OutLen];
            Array.Copy(report, buf, Math.Min(report.Length, OutLen));
            Marshal.Copy(buf, 0, outBuf, OutLen);
            PrepOv(ovW, evW);
            int n;
            if (!WriteFile(h, outBuf, OutLen, IntPtr.Zero, ovW))
            {
                int err = Marshal.GetLastWin32Error();
                if (err != 997) throw new Exception("Write to keyboard failed (error " + err + ").");
                if (WaitForSingleObject(evW, (uint)timeoutMs) != 0)
                {
                    CancelIo(h); GetOverlappedResult(h, ovW, out n, true);
                    throw new TimeoutException("The keyboard stopped accepting data.");
                }
            }
            if (!GetOverlappedResult(h, ovW, out n, false)) throw new Exception("Write to keyboard failed (error " + Marshal.GetLastWin32Error() + ").");
        }

        /// <summary>Returns the input report, or null on timeout.</summary>
        public byte[] Read(int timeoutMs)
        {
            PrepOv(ovR, evR);
            int n;
            if (!ReadFile(h, inBuf, InLen, IntPtr.Zero, ovR))
            {
                int err = Marshal.GetLastWin32Error();
                if (err != 997) throw new Exception("Read from keyboard failed (error " + err + ").");
                if (WaitForSingleObject(evR, (uint)timeoutMs) != 0)
                {
                    CancelIo(h); GetOverlappedResult(h, ovR, out n, true);
                    return null;
                }
            }
            if (!GetOverlappedResult(h, ovR, out n, false)) throw new Exception("Read from keyboard failed (error " + Marshal.GetLastWin32Error() + ").");
            var r = new byte[n];
            Marshal.Copy(inBuf, r, 0, n);
            return r;
        }

        public void Dispose()
        {
            if (h != null && !h.IsInvalid) { CancelIo(h); h.Dispose(); }
            h = null;
            if (evW != IntPtr.Zero) { CloseHandle(evW); CloseHandle(evR); evW = evR = IntPtr.Zero; }
            if (inBuf != IntPtr.Zero) { Marshal.FreeHGlobal(inBuf); Marshal.FreeHGlobal(outBuf); Marshal.FreeHGlobal(ovW); Marshal.FreeHGlobal(ovR); inBuf = IntPtr.Zero; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid g; public int flags; public IntPtr reserved; }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pd);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr pd);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr pd, IntPtr caps);
        [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr hwnd, int flags);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr di, ref Guid g, int idx, ref SP_DEVICE_INTERFACE_DATA d);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA d, IntPtr det, int size, out int req, IntPtr di);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string p, uint access, uint share, IntPtr sa, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int n, IntPtr written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int n, IntPtr read, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr ov, out int n, bool wait);
        [DllImport("kernel32.dll")] static extern bool CancelIo(SafeFileHandle h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateEvent(IntPtr sa, bool manual, bool init, string name);
        [DllImport("kernel32.dll")] static extern bool ResetEvent(IntPtr e);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }
}
