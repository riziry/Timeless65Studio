using System;
using System.Linq;

namespace T65
{
    /// <summary>
    /// Standard VIA raw-HID protocol (usage page 0xFF60, usage 0x61, 32-byte reports).
    /// Used for the rotary knob: click = matrix key (1,15), turning = encoder 0 (stored at keys 7,14 / 7,15).
    /// </summary>
    public sealed class Via : IDisposable
    {
        public const int KnobRow = 1, KnobCol = 15, Encoder = 0;   // click = (1,15) on this firmware (the VIA JSON wrongly says 0,15)
        const byte GetProtocol = 0x01, GetKeycode = 0x04, SetKeycode = 0x05, GetLayerCount = 0x11, GetEncoder = 0x14, SetEncoder = 0x15;

        HidPort port;
        public Action<string> Trace;

        public static HidPort FindPort()
        {
            return HidPort.Find(p => Keyboard.Ids.Any(id => p.Contains(id)))
                .FirstOrDefault(p => p.UsagePage == 0xFF60 && p.Usage == 0x61);
        }

        public static Via Open()
        {
            var p = FindPort();
            if (p == null) throw new Exception("The keyboard's VIA interface was not found. Connect it with the USB cable.");
            p.Open();
            return new Via { port = p };
        }

        public void Dispose() { if (port != null) port.Dispose(); port = null; }

        /// <summary>Sends one VIA command and returns the 32-byte answer (without report ID).</summary>
        byte[] Cmd(params byte[] data)
        {
            var r = new byte[port.OutLen];          // [0] = report ID 0
            Array.Copy(data, 0, r, 1, data.Length);
            port.Write(r, 2000);
            var until = Environment.TickCount + 2000;
            while (Environment.TickCount < until)
            {
                var a = port.Read(1000);
                if (a == null) continue;
                var body = a.Skip(1).ToArray();     // strip report ID
                if (Trace != null) Trace("tx " + BitConverter.ToString(data) + "  rx " + BitConverter.ToString(a));
                if (body.Length > 0 && body[0] == data[0]) return body;
                if (body.Length > 0 && body[0] == 0xFF) throw new Exception("The keyboard does not support this VIA command (0x" + data[0].ToString("X2") + ").");
            }
            throw new TimeoutException("The keyboard did not answer (VIA 0x" + data[0].ToString("X2") + ").");
        }

        public int ProtocolVersion() { var r = Cmd(GetProtocol); return r[1] << 8 | r[2]; }
        public int LayerCount() { return Cmd(GetLayerCount)[1]; }

        public int GetKey(int layer, int row, int col) { var r = Cmd(GetKeycode, (byte)layer, (byte)row, (byte)col); return r[4] << 8 | r[5]; }
        public void SetKey(int layer, int row, int col, int kc) { Cmd(SetKeycode, (byte)layer, (byte)row, (byte)col, (byte)(kc >> 8), (byte)kc); }

        public byte[] RawCmd(params byte[] data) { return Cmd(data); }

        // VIA custom values (lighting = channel 3: 1 brightness 0-9, 2 effect, 3 speed 0-4, 4 colour hue+sat)
        public const byte LightCh = 3, LBrightness = 1, LEffect = 2, LSpeed = 3, LColor = 4;
        public byte[] GetValue(byte ch, byte id, int n) { var r = Cmd(0x08, ch, id); return r.Skip(3).Take(n).ToArray(); }
        public void SetValue(byte ch, byte id, params byte[] v)
        {
            var d = new byte[3 + v.Length]; d[0] = 0x07; d[1] = ch; d[2] = id; Array.Copy(v, 0, d, 3, v.Length);
            Cmd(d);
        }
        public void SaveValues(byte ch) { Cmd(0x09, ch); }

        /// <summary>Keymap buffer read: keycode at (layer,row,col) of an 8x16 matrix.</summary>
        public int GetKeyBuf(int layer, int row, int col)
        {
            int off = ((layer * 8 + row) * 16 + col) * 2;
            var r = Cmd(0x12, (byte)(off >> 8), (byte)off, 2);
            return r[4] << 8 | r[5];
        }

        /// <summary>Reads a whole layer (8x16 keycodes) with bulk buffer reads.</summary>
        public int[] ReadLayer(int layer)
        {
            var kc = new int[128];
            int baseOff = layer * 256;
            for (int done = 0; done < 256; )
            {
                int n = Math.Min(28, 256 - done), off = baseOff + done;
                var r = Cmd(0x12, (byte)(off >> 8), (byte)off, (byte)n);
                for (int i = 0; i < n; i += 2) kc[(done + i) / 2] = r[4 + i] << 8 | r[5 + i];
                done += n;
            }
            return kc;
        }

        /// <summary>Keymap buffer write (0x13). Used instead of 0x05, which this firmware answers oddly.</summary>
        public void SetKeyBuf(int layer, int row, int col, int kc)
        {
            int off = ((layer * 8 + row) * 16 + col) * 2;
            Cmd(0x13, (byte)(off >> 8), (byte)off, 2, (byte)(kc >> 8), (byte)kc);
        }

        public int GetTurn(int layer, bool clockwise) { var r = Cmd(GetEncoder, (byte)layer, Encoder, (byte)(clockwise ? 1 : 0)); return r[4] << 8 | r[5]; }
        public void SetTurn(int layer, bool clockwise, int kc) { Cmd(SetEncoder, (byte)layer, Encoder, (byte)(clockwise ? 1 : 0), (byte)(kc >> 8), (byte)kc); }
    }
}
