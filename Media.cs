using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace T65
{
    /// <summary>A decoded picture or animation (fully composited frames, frozen, any thread).</summary>
    public sealed class Media
    {
        public string Path;
        public int Width, Height;
        public List<BitmapSource> Frames = new List<BitmapSource>();
        public List<int> DelaysMs = new List<int>();
        public int TotalMs { get { return DelaysMs.Sum(); } }
        public bool Animated { get { return Frames.Count > 1; } }

        public static readonly string[] Extensions = { ".gif", ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".webp", ".ico", ".jxr" };

        public static Media Load(string path)
        {
            var m = new Media { Path = path };
            byte[] bytes = File.ReadAllBytes(path);
            BitmapDecoder dec;
            using (var ms = new MemoryStream(bytes))
                dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

            if (dec is GifBitmapDecoder && dec.Frames.Count > 1) LoadGif(m, dec);
            else
            {
                var f = ToBgra(dec.Frames[0]);
                m.Width = f.PixelWidth; m.Height = f.PixelHeight;
                m.Frames.Add(f); m.DelaysMs.Add(100);
            }
            if (m.Frames.Count == 0) throw new Exception("No pictures found in this file.");
            return m;
        }

        static BitmapSource ToBgra(BitmapSource s)
        {
            BitmapSource c = s.Format == PixelFormats.Bgra32 ? s : new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0);
            // normalise DPI to 96 so DIP sizes == pixel sizes
            int w = c.PixelWidth, h = c.PixelHeight;
            var px = new byte[w * h * 4];
            c.CopyPixels(px, w * 4, 0);
            var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            r.Freeze();
            return r;
        }

        static T Q<T>(BitmapMetadata md, string q, T def)
        {
            try { if (md != null && md.ContainsQuery(q)) return (T)Convert.ChangeType(md.GetQuery(q), typeof(T), CultureInfo.InvariantCulture); }
            catch { }
            return def;
        }

        /// <summary>Composites GIF frames honouring offsets, transparency and disposal.</summary>
        static void LoadGif(Media m, BitmapDecoder dec)
        {
            int W = 0, H = 0;
            try { var md = dec.Metadata; W = Q(md, "/logscrdesc/Width", 0); H = Q(md, "/logscrdesc/Height", 0); } catch { }
            var metas = new List<BitmapMetadata>();
            foreach (var f in dec.Frames)
            {
                var md = f.Metadata as BitmapMetadata; metas.Add(md);
                W = Math.Max(W, Q(md, "/imgdesc/Left", 0) + f.PixelWidth);
                H = Math.Max(H, Q(md, "/imgdesc/Top", 0) + f.PixelHeight);
            }
            m.Width = W; m.Height = H;
            var canvas = new byte[W * H * 4];
            for (int i = 0; i < dec.Frames.Count; i++)
            {
                var md = metas[i];
                int left = Q(md, "/imgdesc/Left", 0), top = Q(md, "/imgdesc/Top", 0);
                int disposal = Q(md, "/grctlext/Disposal", 0);
                int delay = Q(md, "/grctlext/Delay", 10) * 10;
                if (delay < 20) delay = 100;   // browsers treat 0/1 as 100 ms
                byte[] before = disposal == 3 ? (byte[])canvas.Clone() : null;

                var src = new FormatConvertedBitmap(dec.Frames[i], PixelFormats.Bgra32, null, 0);
                int fw = src.PixelWidth, fh = src.PixelHeight;
                var px = new byte[fw * fh * 4];
                src.CopyPixels(px, fw * 4, 0);
                for (int y = 0; y < fh; y++)
                {
                    int cy = top + y; if (cy >= H) break;
                    for (int x = 0; x < fw; x++)
                    {
                        int cx = left + x; if (cx >= W) break;
                        int s = (y * fw + x) * 4;
                        if (px[s + 3] < 128) continue;   // GIF transparency is on/off
                        int d = (cy * W + cx) * 4;
                        canvas[d] = px[s]; canvas[d + 1] = px[s + 1]; canvas[d + 2] = px[s + 2]; canvas[d + 3] = 255;
                    }
                }
                var bmp = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, canvas, W * 4);
                bmp.Freeze();
                m.Frames.Add(bmp); m.DelaysMs.Add(delay);

                if (disposal == 2)
                {
                    for (int y = top; y < Math.Min(H, top + fh); y++)
                        Array.Clear(canvas, (y * W + left) * 4, Math.Min(fw, W - left) * 4);
                }
                else if (disposal == 3 && before != null) canvas = before;
            }
        }
    }

    public enum FitMode { Fill = 0, Fit = 1, Stretch = 2 }

    /// <summary>How a source is placed on the 240x480 screen.</summary>
    public sealed class Look
    {
        public FitMode Fit = FitMode.Fill;
        public double Zoom = 1, PanX, PanY;   // pan in screen pixels
        public int Rotation;                    // 0, 90, 180, 270
        public bool FlipH;
        public Color Background = Colors.Black;
        public int MaxFrames = Keyboard.MaxFramesPerSlot;
        public bool Dither = true;

        public Look Clone() { return (Look)MemberwiseClone(); }

        public void Reset() { Zoom = 1; PanX = PanY = 0; }
    }

    public static class Render
    {
        public const int W = Keyboard.W, H = Keyboard.H;

        /// <summary>Indices of the source frames used (evenly picked when there are too many).</summary>
        public static List<int> PickFrames(int count, int max)
        {
            var l = new List<int>();
            int n = Math.Max(1, Math.Min(count, max));
            for (int i = 0; i < n; i++) l.Add((int)Math.Floor(i * (double)count / n));
            return l;
        }

        /// <summary>Renders one source frame onto the screen. Returns straight BGRA (opaque).</summary>
        public static byte[] Frame(BitmapSource src, Look l)
        {
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (var dc = dv.RenderOpen())
            {
                var bg = new SolidColorBrush(l.Background); bg.Freeze();
                dc.DrawRectangle(bg, null, new Rect(0, 0, W, H));
                if (src != null)
                {
                    double w = src.PixelWidth, h = src.PixelHeight;
                    bool swap = (l.Rotation % 180) != 0;
                    double bw = swap ? h : w, bh = swap ? w : h;
                    double sx, sy;
                    if (l.Fit == FitMode.Stretch) { sx = W / bw; sy = H / bh; }
                    else
                    {
                        double s = l.Fit == FitMode.Fill ? Math.Max(W / bw, H / bh) : Math.Min(W / bw, H / bh);
                        sx = sy = s;
                    }
                    sx *= l.Zoom; sy *= l.Zoom;
                    var tg = new TransformGroup();
                    tg.Children.Add(new ScaleTransform(l.FlipH ? -1 : 1, 1));
                    tg.Children.Add(new RotateTransform(l.Rotation));
                    tg.Children.Add(new ScaleTransform(sx, sy));
                    tg.Children.Add(new TranslateTransform(W / 2.0 + l.PanX, H / 2.0 + l.PanY));
                    dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, H)));
                    dc.PushTransform(tg);
                    dc.DrawImage(src, new Rect(-w / 2, -h / 2, w, h));
                    dc.Pop(); dc.Pop();
                }
            }
            var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var px = new byte[W * H * 4];
            rtb.CopyPixels(px, W * 4, 0);
            return px;
        }

        static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>BGRA -> RGB565 big-endian (what the keyboard stores). Also returns the quantised preview.</summary>
        public static byte[] To565(byte[] bgra, bool dither, byte[] previewOut)
        {
            var o = new byte[W * H * 2];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, s = i * 4;
                    int b = bgra[s], g = bgra[s + 1], r = bgra[s + 2];
                    if (dither)
                    {
                        int t = Bayer[(y & 3) * 4 + (x & 3)];   // 0..15
                        r = Math.Min(255, r + (t >> 1)); b = Math.Min(255, b + (t >> 1)); g = Math.Min(255, g + (t >> 2));
                    }
                    int r5 = r >> 3, g6 = g >> 2, b5 = b >> 3;
                    int v = (r5 << 11) | (g6 << 5) | b5;
                    o[i * 2] = (byte)(v >> 8); o[i * 2 + 1] = (byte)v;
                    if (previewOut != null)
                    {
                        previewOut[s] = (byte)((b5 << 3) | (b5 >> 2));
                        previewOut[s + 1] = (byte)((g6 << 2) | (g6 >> 4));
                        previewOut[s + 2] = (byte)((r5 << 3) | (r5 >> 2));
                        previewOut[s + 3] = 255;
                    }
                }
            return o;
        }

        public static BitmapSource Bitmap(byte[] bgra)
        {
            var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, bgra, W * 4);
            b.Freeze();
            return b;
        }

        public static BitmapSource From565(byte[] f)
        {
            var px = new byte[W * H * 4];
            for (int i = 0; i < W * H; i++)
            {
                int v = f[i * 2] << 8 | f[i * 2 + 1];
                int r5 = v >> 11, g6 = (v >> 5) & 63, b5 = v & 31;
                px[i * 4] = (byte)((b5 << 3) | (b5 >> 2)); px[i * 4 + 1] = (byte)((g6 << 2) | (g6 >> 4)); px[i * 4 + 2] = (byte)((r5 << 3) | (r5 >> 2)); px[i * 4 + 3] = 255;
            }
            return Bitmap(px);
        }

        public static void SavePng(BitmapSource b, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(path)) enc.Save(f);
        }
    }
}
