// ElgatoLink V1.00 - F5PBG 2026 - dessin des touches statiques
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.IO;

namespace ElgatoLink
{
    static class KeyRender
    {
        static readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>();
        static readonly Dictionary<string, Bitmap> images = new Dictionary<string, Bitmap>();

        public static Color Col(string s, Color def)
        {
            try { if (!string.IsNullOrEmpty(s)) return ColorTranslator.FromHtml(s); } catch { }
            return def;
        }

        // icone haute definition (jusqu'a 256 px, canal alpha) par l'interface du shell ; sert aussi aux applications du Store (shell:AppsFolder\...)
        [StructLayout(LayoutKind.Sequential)] struct SZ { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct BMP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public short bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SZ size, int flags, out IntPtr hbm); }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);
        [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int cb, ref BMP bm);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

        static Bitmap ShellIcon(string path)
        {
            try
            {
                var iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"); IShellItemImageFactory f;
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f);
                IntPtr hb; if (f.GetImage(new SZ { cx = 256, cy = 256 }, (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? 0x1 : 0x4 | 0x1), out hb) != 0 || hb == IntPtr.Zero) return null;
                try
                {
                    var bm = new BMP(); GetObject(hb, Marshal.SizeOf(typeof(BMP)), ref bm);
                    if (bm.bmBits == IntPtr.Zero || bm.bmBitsPixel != 32) { using (var t = Image.FromHbitmap(hb)) return new Bitmap(t); }
                    using (var t = new Bitmap(bm.bmWidth, bm.bmHeight, bm.bmWidthBytes, PixelFormat.Format32bppPArgb, bm.bmBits)) return new Bitmap(t);
                }
                finally { DeleteObject(hb); }
            }
            catch { return null; }
        }

        // Update.exe (Discord, Slack, Teams classique...) : l'icone est celle de l'application installee a cote
        static string RealExe(string p)
        {
            try
            {
                if (!p.EndsWith("Update.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(p)) return p;
                string dir = Path.GetDirectoryName(p), name = Path.GetFileName(dir) + ".exe";
                string best = null;
                foreach (var d in Directory.GetDirectories(dir, "app-*")) { var e = Path.Combine(d, name); if (File.Exists(e) && (best == null || string.CompareOrdinal(e, best) > 0)) best = e; }
                return best ?? p;
            }
            catch { return p; }
        }

        static Bitmap AppIcon(KeyCfg k)
        {
            var cand = new[] { k.Exec, k.Path };
            foreach (var p0 in cand)
            {
                if (string.IsNullOrEmpty(p0)) continue;
                string p = RealExe(p0);
                Bitmap b;
                if (icons.TryGetValue(p, out b)) { if (b != null) return b; continue; }
                b = ShellIcon(p);
                if (b == null && p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) { try { using (var ic = Icon.ExtractAssociatedIcon(p)) b = ic.ToBitmap(); } catch { b = null; } }
                icons[p] = b; if (b != null) return b;
            }
            return null;
        }

        public static Bitmap UserImage(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Bitmap b;
            if (images.TryGetValue(name, out b)) return b;
            try
            {
                using (var fs = File.OpenRead(Path.Combine(Config.ImgDir, name))) using (var im = Image.FromStream(fs)) b = new Bitmap(im);
            }
            catch { b = null; }
            images[name] = b; return b;
        }
        public static void ForgetImages() { images.Clear(); icons.Clear(); }

        // dessin haute definition : rendu a 4x puis reduction de qualite vers 96 px (bords et textes lisses)
        public const int SS = 4;
        public static Bitmap Hd(Action<Graphics> draw)
        {
            var small = new Bitmap(Deck.Px, Deck.Px);
            using (var big = new Bitmap(Deck.Px * SS, Deck.Px * SS))
            {
                using (var g = Graphics.FromImage(big))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.ScaleTransform(SS, SS); draw(g);
                }
                using (var g2 = Graphics.FromImage(small))
                {
                    g2.InterpolationMode = InterpolationMode.HighQualityBicubic; g2.PixelOffsetMode = PixelOffsetMode.HighQuality; g2.CompositingQuality = CompositingQuality.HighQuality;
                    g2.DrawImage(big, new Rectangle(0, 0, Deck.Px, Deck.Px), 0, 0, big.Width, big.Height, GraphicsUnit.Pixel);
                }
            }
            return small;
        }

        public static Bitmap Render(KeyCfg k, bool blank)
        {
            return Hd(g =>
            {
                g.Clear(Color.Black);
                if (k == null || blank) return;
                var im = UserImage(k.Image);
                if (im != null) g.DrawImage(im, 0, 0, Deck.Px, Deck.Px);
                else
                {
                    var ic = (k.Type == "app" || k.Type == "open") ? AppIcon(k) : k.Type == "website" ? Favicon.Get(k.Path) : null;
                    if (ic != null)
                    {
                        bool tt = k.ShowTitle && !string.IsNullOrEmpty(k.Title); int sz = tt ? 64 : 84, y = tt ? 3 : 6;
                        if (tt && k.Align == "top") y = 28; else if (tt && k.Align == "middle") { sz = 56; y = 20; }
                        g.DrawImage(ic, (Deck.Px - sz) / 2, y, sz, sz);
                    }
                    else Glyph(g, k);
                }
                if (k.ShowTitle && !string.IsNullOrEmpty(k.Title)) Title(g, k);
            });
        }

        static void Glyph(Graphics g, KeyCfg k)
        {
            string t = null;
            switch (k.Type)
            {
                case "folder": t = "📁"; break; case "back": t = "↩"; break; case "next": t = "▶"; break; case "prev": t = "◀"; break;
                case "media": t = new[] { "⏮", "⏯", "⏭", "⏹", "🔇", "🔊", "🔉" }[Math.Max(0, Math.Min(6, k.Idx))]; break;
                case "brightness": t = k.Idx == 0 ? "☀+" : "☀−"; break; case "sleep": t = "☾"; break;
                case "website": t = "🌐"; break; case "net": t = "⇄"; break; case "text": t = "Aa"; break; case "multi": t = "▶▶"; break; case "open": t = "📂"; break;
            }
            if (t == null) return;
            using (var f = new Font("Segoe UI Symbol", 30, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                var sz = g.MeasureString(t, f);
                g.DrawString(t, f, Brushes.White, (Deck.Px - sz.Width) / 2, 12);
            }
        }

        public static void DrawTitle(Graphics g, KeyCfg k) { Title(g, k); }
        static void Title(Graphics g, KeyCfg k)
        {
            var lines = k.Title.Replace("\r", "").Split('\n');
            float px = Math.Max(9, k.FontSize * 1.25f);
            using (var f = new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var path = new GraphicsPath())
            {
                float lh = px * 1.15f, total = lines.Length * lh;
                float y0 = k.Align == "top" ? 4 : (k.Align == "middle" ? (Deck.Px - total) / 2 : Deck.Px - total - 4);
                var sf = new StringFormat { Alignment = StringAlignment.Center };
                for (int i = 0; i < lines.Length; i++)
                    path.AddString(lines[i], f.FontFamily, (int)f.Style, px, new PointF(Deck.Px / 2f, y0 + i * lh), sf);
                using (var pen = new Pen(Color.Black, 3) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
                using (var br = new SolidBrush(Col(k.TitleColor, Color.White))) g.FillPath(br, path);
            }
        }
    }
}
