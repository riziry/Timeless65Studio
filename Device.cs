using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace T65
{
    /// <summary>
    /// Timeless65 screen protocol (captured from the OEM app, see README):
    /// 64-byte output reports on the vendor interface MI_03, report ID 4:
    ///   [0]=04 [1..2]=LE16 sum(bytes 3..63) [3]=cmd [4]=len [5..7]=LE24 offset [8..]=data
    /// The keyboard answers every report with an 8-byte echo (reads carry 4 data bytes).
    /// </summary>
    public sealed class Keyboard : IDisposable
    {
        public const int W = 240, H = 480, FrameBytes = W * H * 2, SlotBytes = 0x40000, Chunk = 56;
        public const int ConfigLen = 0x36, MaxFramesPerSlot = 20, MinIntervalMs = 100, MaxIntervalMs = 2000;
        public const int CfgActive = 0x21, CfgCount1 = 0x22, CfgClock = 0x23, CfgInterval = 0x2B, CfgCount2 = 0x2E;

        HidPort port;
        StreamWriter dry;           // dry-run: log packets instead of sending
        public string Name = "Timeless65";
        public bool Wireless;

        public static string[] Ids = { "vid_320f&pid_5055", "vid_320f&pid_5088" };

        /// <summary>Finds the keyboard's screen interface (vendor collection, 64-byte output).</summary>
        public static HidPort FindPort()
        {
            var all = HidPort.Find(p => Ids.Any(id => p.Contains(id)));
            var cands = all.Where(p => p.UsagePage >= 0xFF00 && p.OutLen == 64 && p.InLen > 0).ToList();
            var best = cands.FirstOrDefault(p => p.Path.ToLowerInvariant().Contains("mi_03")) ?? cands.FirstOrDefault();
            return best;
        }

        public static bool IsPresent() { try { return FindPort() != null; } catch { return false; } }

        public static Keyboard Open()
        {
            var p = FindPort();
            if (p == null) throw new Exception("Keyboard not found. Connect the Timeless65 with the USB cable.");
            p.Open();
            var k = new Keyboard { port = p, Wireless = p.Path.ToLowerInvariant().Contains("pid_5088") };
            return k;
        }

        public static Keyboard OpenDry(string logPath)
        {
            return new Keyboard { dry = new StreamWriter(logPath, false) { AutoFlush = true } };
        }

        public void Dispose()
        {
            if (port != null) port.Dispose();
            if (dry != null) dry.Dispose();
            port = null; dry = null;
        }

        public static byte[] Packet(int cmd, int len, int off, byte[] data, int dataOff)
        {
            var p = new byte[64];
            p[0] = 4; p[3] = (byte)cmd; p[4] = (byte)len;
            p[5] = (byte)off; p[6] = (byte)(off >> 8); p[7] = (byte)(off >> 16);
            if (data != null && len > 0) Array.Copy(data, dataOff, p, 8, Math.Min(len, Math.Max(0, data.Length - dataOff)));
            int sum = 0;
            for (int i = 3; i < 64; i++) sum += p[i];
            p[1] = (byte)sum; p[2] = (byte)(sum >> 8);
            return p;
        }

        /// <summary>Sends a report and waits for the keyboard's echo of the same command.</summary>
        byte[] Xfer(byte[] pkt, int timeoutMs)
        {
            if (dry != null)
            {
                dry.WriteLine("W " + BitConverter.ToString(pkt).Replace("-", ""));
                var echo = new byte[8]; Array.Copy(pkt, echo, 8);
                return echo;
            }
            port.Write(pkt, 2000);
            var until = Environment.TickCount + timeoutMs;
            while (true)
            {
                int left = until - Environment.TickCount;
                if (left <= 0) throw new TimeoutException("The keyboard did not answer (command 0x" + pkt[3].ToString("X2") + ").");
                var r = port.Read(Math.Min(left, 1000));
                if (r == null) continue;
                // input reports start with the report ID 4; ignore anything that is not our echo
                if (r.Length >= 8 && r[0] == 4 && r[3] == pkt[3]) return r;
            }
        }

        public void Begin() { Xfer(Packet(1, 0, 0, null, 0), 3000); }
        public void End() { Xfer(Packet(2, 0, 0, null, 0), 3000); }

        public byte[] ReadConfig()
        {
            var cfg = new byte[ConfigLen];
            for (int off = 0; off < ConfigLen; off += 4)
            {
                int len = Math.Min(4, ConfigLen - off);
                var r = Xfer(Packet(5, len, off, null, 0), 3000);
                if (dry != null) continue;
                Array.Copy(r, 4, cfg, off, len);
            }
            return cfg;
        }

        public void WriteConfig(byte[] cfg) { Xfer(Packet(6, ConfigLen, 0, cfg, 0), 3000); }

        static byte Bcd(int v) { return (byte)(((v / 10) << 4) | (v % 10)); }

        public static void SetClock(byte[] cfg, DateTime t)
        {
            cfg[CfgClock + 0] = Bcd(t.Second);
            cfg[CfgClock + 1] = Bcd(t.Minute);
            cfg[CfgClock + 2] = Bcd(t.Hour);
            cfg[CfgClock + 3] = (byte)(int)t.DayOfWeek;
            cfg[CfgClock + 4] = Bcd(t.Day);
            cfg[CfgClock + 5] = Bcd(t.Month);
            cfg[CfgClock + 6] = Bcd(t.Year % 100);
        }

        public static int GetInterval(byte[] cfg) { return cfg[CfgInterval] | cfg[CfgInterval + 1] << 8; }

        /// <summary>Read-modify-write of the config block, exactly like the OEM app does.</summary>
        public byte[] UpdateConfig(Action<byte[]> change)
        {
            Begin();
            var cfg = ReadConfig();
            End();
            change(cfg);
            Begin();
            WriteConfig(cfg);
            End();
            return cfg;
        }

        public byte[] ReadConfigOnce()
        {
            Begin();
            try { return ReadConfig(); } finally { End(); }
        }

        public void SyncClock() { UpdateConfig(c => SetClock(c, DateTime.Now)); }

        /// <summary>
        /// Uploads both screen slots. stream = slot1 frames then slot2 frames, each frame in a 0x40000 slot.
        /// progress(stage, done, total); stage 0 = config, 1 = erasing, 2 = uploading.
        /// </summary>
        public void UploadScreens(byte[] stream, int frames1, int frames2, int activeSlot, int intervalMs,
                                  Action<int, long, long> progress, Func<bool> cancelled)
        {
            progress(0, 0, stream.Length);
            UpdateConfig(cfg =>
            {
                cfg[CfgActive] = (byte)(activeSlot + 1);
                cfg[CfgCount1] = (byte)frames1;
                cfg[CfgCount2] = (byte)frames2;
                int iv = Math.Max(MinIntervalMs, Math.Min(MaxIntervalMs, intervalMs));
                cfg[CfgInterval] = (byte)iv; cfg[CfgInterval + 1] = (byte)(iv >> 8);
                SetClock(cfg, DateTime.Now);
            });
            if (cancelled()) return;

            progress(1, 0, stream.Length);
            Xfer(Packet(0x23, 0, 0, null, 0), 40000);   // erase screen memory (takes ~12 s)

            int total = stream.Length;
            long lastReport = 0;
            for (int off = 0; off < total; off += Chunk)
            {
                if (cancelled()) break;
                int len = Math.Min(Chunk, total - off);
                var pkt = Packet(0x21, len, off, stream, off);
                var r = Xfer(pkt, 3000);
                if (dry == null && (r[4] != pkt[4] || r[5] != pkt[5] || r[6] != pkt[6] || r[7] != pkt[7]))
                    throw new Exception("The keyboard answered out of order at 0x" + off.ToString("X6") + ".");
                if (off == 0 && dry == null) Thread.Sleep(500);   // the OEM app pauses after the first block
                if (Environment.TickCount - lastReport > 80 || off + len >= total)
                {
                    lastReport = Environment.TickCount;
                    progress(2, off + len, total);
                }
            }
            End();
        }

        /// <summary>Packs frames (RGB565 big-endian, 230400 bytes each) into the slot layout.</summary>
        public static byte[] BuildStream(System.Collections.Generic.IList<byte[]> slot1, System.Collections.Generic.IList<byte[]> slot2)
        {
            int n = slot1.Count + slot2.Count;
            var s = new byte[n * SlotBytes];
            int i = 0;
            foreach (var f in slot1.Concat(slot2)) { Array.Copy(f, 0, s, i * SlotBytes, FrameBytes); i++; }
            return s;
        }

        public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", " "); }
    }
}
