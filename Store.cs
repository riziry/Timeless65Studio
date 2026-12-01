using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace T65
{
    /// <summary>Simple key=value file.</summary>
    public sealed class Ini
    {
        public readonly Dictionary<string, string> V = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly string path;
        public Ini(string p)
        {
            path = p;
            try { foreach (var l in File.ReadAllLines(p)) { int i = l.IndexOf('='); if (i > 0) V[l.Substring(0, i).Trim()] = l.Substring(i + 1); } } catch { }
        }
        public string S(string k, string d) { string v; return V.TryGetValue(k, out v) ? v : d; }
        public int I(string k, int d) { int v; return int.TryParse(S(k, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : d; }
        public double D(string k, double d) { double v; return double.TryParse(S(k, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : d; }
        public void Set(string k, object v) { V[k] = Convert.ToString(v, CultureInfo.InvariantCulture); }
        public void Save()
        {
            try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); File.WriteAllLines(path, V.Select(kv => kv.Key + "=" + kv.Value)); } catch { }
        }
    }

    public static class Store
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Timeless65Studio");
        static Ini settings;
        public static Ini Settings { get { if (settings == null) settings = new Ini(Path.Combine(Dir, "settings.ini")); return settings; } }

        public static void Log(string s)
        {
            try { Directory.CreateDirectory(Dir); File.AppendAllText(Path.Combine(Dir, "log.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine); } catch { }
        }
    }

    /// <summary>One of the keyboard's two screen animations.</summary>
    public sealed class Slot
    {
        public int Index;
        public Media Media;
        public Look Look = new Look();
        public List<int> Picked = new List<int>();          // source frame indices in use
        public List<byte[]> Out565 = new List<byte[]>();     // what will be sent
        public List<BitmapSource> Preview = new List<BitmapSource>(); // quantised preview of Out565
        public List<byte[]> Cached;                          // last frames sent (when the source is gone)

        string IniPath { get { return Path.Combine(Store.Dir, "screen" + (Index + 1) + ".ini"); } }
        string CachePath { get { return Path.Combine(Store.Dir, "screen" + (Index + 1) + ".sent"); } }

        public bool HasContent { get { return Media != null || (Cached != null && Cached.Count > 0); } }
        public int FrameCount { get { return Media != null ? Out565.Count : (Cached != null ? Cached.Count : 0); } }
        public string SourcePath;

        public void LoadState()
        {
            var ini = new Ini(IniPath);
            SourcePath = ini.S("source", "");
            Look.Fit = (FitMode)ini.I("fit", 0);
            Look.Zoom = ini.D("zoom", 1);
            Look.PanX = ini.D("panX", 0); Look.PanY = ini.D("panY", 0);
            Look.Rotation = ini.I("rotation", 0);
            Look.FlipH = ini.I("flip", 0) == 1;
            Look.MaxFrames = Math.Max(1, Math.Min(Keyboard.MaxFramesPerSlot, ini.I("maxFrames", Keyboard.MaxFramesPerSlot)));
            Look.Dither = ini.I("dither", 1) == 1;
            uint c; if (uint.TryParse(ini.S("bg", "FF000000"), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c))
                Look.Background = Color.FromArgb(255, (byte)(c >> 16), (byte)(c >> 8), (byte)c);
            Cached = LoadCache();
        }

        public void SaveState()
        {
            var ini = new Ini(IniPath);
            ini.Set("source", Media != null ? Media.Path : "");
            ini.Set("fit", (int)Look.Fit);
            ini.Set("zoom", Look.Zoom.ToString("0.###", CultureInfo.InvariantCulture));
            ini.Set("panX", Look.PanX.ToString("0.#", CultureInfo.InvariantCulture));
            ini.Set("panY", Look.PanY.ToString("0.#", CultureInfo.InvariantCulture));
            ini.Set("rotation", Look.Rotation);
            ini.Set("flip", Look.FlipH ? 1 : 0);
            ini.Set("maxFrames", Look.MaxFrames);
            ini.Set("dither", Look.Dither ? 1 : 0);
            ini.Set("bg", (Look.Background.R << 16 | Look.Background.G << 8 | Look.Background.B).ToString("X6"));
            ini.Save();
        }

        List<byte[]> LoadCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return null;
                var b = File.ReadAllBytes(CachePath);
                int n = b.Length / Keyboard.FrameBytes;
                var l = new List<byte[]>();
                for (int i = 0; i < n; i++) { var f = new byte[Keyboard.FrameBytes]; Array.Copy(b, i * Keyboard.FrameBytes, f, 0, f.Length); l.Add(f); }
                return l.Count > 0 ? l : null;
            }
            catch { return null; }
        }

        public void SaveCache(List<byte[]> frames)
        {
            try
            {
                Directory.CreateDirectory(Store.Dir);
                using (var f = File.Create(CachePath)) foreach (var fr in frames) f.Write(fr, 0, fr.Length);
                Cached = frames;
            }
            catch { }
        }

        public void ClearCache() { try { File.Delete(CachePath); } catch { } Cached = null; }

        /// <summary>Frames to send for this slot (a blank frame when empty, like the OEM app).</summary>
        public List<byte[]> FramesToSend()
        {
            if (Media != null && Out565.Count > 0) return Out565;
            if (Cached != null && Cached.Count > 0) return Cached;
            return new List<byte[]> { new byte[Keyboard.FrameBytes] };
        }

        /// <summary>Re-renders all picked frames (UI thread: uses WPF rendering).</summary>
        public void RenderAll()
        {
            Out565.Clear(); Preview.Clear();
            if (Media == null) return;
            Picked = Render.PickFrames(Media.Frames.Count, Look.MaxFrames);
            foreach (int i in Picked)
            {
                var pv = new byte[Render.W * Render.H * 4];
                Out565.Add(Render.To565(Render.Frame(Media.Frames[i], Look), Look.Dither, pv));
                Preview.Add(Render.Bitmap(pv));
            }
        }

        public BitmapSource RenderOne(int pickedIndex)
        {
            if (Media == null || Picked.Count == 0) return null;
            int i = Picked[Math.Max(0, Math.Min(Picked.Count - 1, pickedIndex))];
            var pv = new byte[Render.W * Render.H * 4];
            Render.To565(Render.Frame(Media.Frames[i], Look), Look.Dither, pv);
            return Render.Bitmap(pv);
        }

        /// <summary>Suggested frame time so the animation keeps its original duration.</summary>
        public int SuggestedIntervalMs()
        {
            if (Media == null || !Media.Animated) return 200;
            int n = Math.Max(1, Math.Min(Media.Frames.Count, Look.MaxFrames));
            return Math.Max(Keyboard.MinIntervalMs, Math.Min(Keyboard.MaxIntervalMs, (int)Math.Round(Media.TotalMs / (double)n / 10.0) * 10));
        }
    }
}
