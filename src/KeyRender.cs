// ElgatoLink V1.00 - F5PBG 2026 - dessin des touches statiques
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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

        static Bitmap AppIcon(KeyCfg k)
        {
            foreach (var p in new[] { k.Exec, k.Path })
            {
                if (string.IsNullOrEmpty(p) || p.StartsWith("shell:") || !p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                Bitmap b;
                if (icons.TryGetValue(p, out b)) { if (b != null) return b; continue; }
                try { using (var ic = Icon.ExtractAssociatedIcon(p)) b = ic.ToBitmap(); } catch { b = null; }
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
                    var ic = k.Type == "app" ? AppIcon(k) : null;
                    if (ic != null) g.DrawImage(ic, 24, 10, 48, 48);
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
                case "website": t = "🌐"; break; case "text": t = "Aa"; break; case "multi": t = "▶▶"; break; case "open": t = "📂"; break;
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
