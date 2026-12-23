// ElgatoLink V1.00 - F5PBG 2026 - Stream Deck XL (protocole V2 : JPEG 96x96, 8x4 touches)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;

namespace ElgatoLink
{
    class Deck : IDisposable
    {
        public const int Cols = 8, Rows = 4, Keys = 32, Px = 96;
        public event Action<int, bool> KeyChanged;
        public event Action<bool> Connection;
        Hid.Dev dev; Thread reader; volatile bool stop; readonly object wl = new object();
        public bool Connected { get { return dev != null; } }
        public string Model = "";
        static ImageCodecInfo jpg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");

        public void Start()
        {
            stop = false;
            var t = new Thread(Loop) { IsBackground = true, Name = "deck" }; t.Start();
        }

        void Loop()
        {
            while (!stop)
            {
                if (dev == null)
                {
                    try
                    {
                        var l = Hid.Find(0x0FD9).Where(i => i.Pid == 0x006C || i.Pid == 0x008F || i.Pid == 0x00BA).ToList();
                        if (l.Count > 0)
                        {
                            var d = Hid.Dev.Open(l[0]);
                            if (d != null) { dev = d; Model = "XL " + l[0].Pid.ToString("X4"); ReadInfo(); var h = Connection; if (h != null) h(true); }
                        }
                    }
                    catch { }
                    if (dev == null) { Thread.Sleep(2000); continue; }
                }
                var buf = new byte[Math.Max(64, dev.Info.InLen)];
                bool[] prev = new bool[Keys];
                try
                {
                    while (!stop)
                    {
                        int n = dev.Read(buf);
                        if (n <= 0) throw new IOException("lecture");
                        if (buf[0] != 1) continue;
                        for (int k = 0; k < Keys; k++)
                        {
                            bool p = buf[4 + k] != 0;
                            if (p != prev[k]) { prev[k] = p; var h = KeyChanged; if (h != null) h(k, p); }
                        }
                    }
                }
                catch { }
                var d2 = dev; dev = null; try { d2.Dispose(); } catch { }
                var c = Connection; if (c != null) c(false);
                Thread.Sleep(1500);
            }
        }

        public void SetBrightness(int pct)
        {
            var d = dev; if (d == null) return;
            var b = new byte[32]; b[0] = 3; b[1] = 8; b[2] = (byte)Math.Max(0, Math.Min(100, pct));
            lock (wl) { try { d.Feature(b); } catch { } }
        }
        public string Firmware = "", Serial = "";
        static string Ascii(byte[] b, int from) { int e = from; while (e < b.Length && b[e] != 0) e++; return e > from ? System.Text.Encoding.ASCII.GetString(b, from, e - from).Trim() : ""; }
        void ReadInfo()
        {
            var d = dev; if (d == null) return;
            lock (wl)
            {
                try
                {
                    var b = new byte[32]; b[0] = 5; if (d.GetFeature(b)) Firmware = Ascii(b, 6);
                    var c = new byte[32]; c[0] = 6; if (d.GetFeature(c)) Serial = Ascii(c, 2);
                }
                catch { }
            }
        }

        public void Reset()
        {
            var d = dev; if (d == null) return;
            var b = new byte[32]; b[0] = 3; b[1] = 2;
            lock (wl) { try { d.Feature(b); } catch { } }
        }

        public static byte[] Jpeg(Bitmap src)
        {
            using (var b = new Bitmap(Px, Px, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, Px, Px); }
                b.RotateFlip(RotateFlipType.Rotate180FlipNone);
                using (var ms = new MemoryStream())
                {
                    var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(Encoder.Quality, 100L);
                    b.Save(ms, jpg, ep); return ms.ToArray();
                }
            }
        }

        public void SetKey(int key, byte[] jpeg)
        {
            var d = dev; if (d == null || key < 0 || key >= Keys) return;
            int outLen = Math.Max(1024, d.Info.OutLen), room = outLen - 8, page = 0, pos = 0;
            lock (wl)
            {
                try
                {
                    while (pos < jpeg.Length)
                    {
                        int n = Math.Min(room, jpeg.Length - pos);
                        var p = new byte[outLen];
                        p[0] = 2; p[1] = 7; p[2] = (byte)key; p[3] = (byte)(pos + n >= jpeg.Length ? 1 : 0);
                        p[4] = (byte)(n & 255); p[5] = (byte)(n >> 8); p[6] = (byte)(page & 255); p[7] = (byte)(page >> 8);
                        Buffer.BlockCopy(jpeg, pos, p, 8, n);
                        d.Write(p); pos += n; page++;
                    }
                }
                catch { }
            }
        }

        public void Dispose() { stop = true; var d = dev; dev = null; if (d != null) d.Dispose(); }
    }
}
