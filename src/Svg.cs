// ElgatoLink V1.00 - F5PBG 2026 - mini rendu SVG (sous-ensemble utilise par l'ecran meteo) vers GDI+
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace ElgatoLink
{
    static class Svg
    {
        class St
        {
            public string Fill = "#000000", Stroke = null, Cap = "butt", Join = "miter", Anchor = "start", Weight = "400", Dash = null, Order = "";
            public float SW = 1, Op = 1, SOp = 1, FS = 16;
            public St Copy() { return (St)MemberwiseClone(); }
        }
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static float F(string s, float d = 0) { float v; return s != null && float.TryParse(s.Trim(), NumberStyles.Float, IC, out v) ? v : d; }
        static string A(XmlElement e, string n) { return e.HasAttribute(n) ? e.GetAttribute(n) : null; }

        public static Bitmap Render(string svg, int px)
        {
            var bmp = new Bitmap(px, px);
            var doc = new XmlDocument(); doc.XmlResolver = null;
            doc.LoadXml(svg);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                g.ScaleTransform(px / 144f, px / 144f);
                var grads = new Dictionary<string, Color[]>();
                Node(g, doc.DocumentElement, new St(), grads);
            }
            return bmp;
        }

        static Color Col(string s, float alpha)
        {
            Color c;
            try { c = ColorTranslator.FromHtml(s); } catch { c = Color.Black; }
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(alpha * 255))), c);
        }

        static void Apply(XmlElement e, St s)
        {
            string v;
            if ((v = A(e, "fill")) != null) s.Fill = v;
            if ((v = A(e, "stroke")) != null) s.Stroke = v == "none" ? null : v;
            if ((v = A(e, "stroke-width")) != null) s.SW = F(v, 1);
            if ((v = A(e, "stroke-linecap")) != null) s.Cap = v;
            if ((v = A(e, "stroke-linejoin")) != null) s.Join = v;
            if ((v = A(e, "stroke-dasharray")) != null) s.Dash = v;
            if ((v = A(e, "text-anchor")) != null) s.Anchor = v;
            if ((v = A(e, "font-weight")) != null) s.Weight = v;
            if ((v = A(e, "font-size")) != null) s.FS = F(v, 16);
            if ((v = A(e, "paint-order")) != null) s.Order = v;
            if ((v = A(e, "opacity")) != null) s.Op *= F(v, 1);
            if ((v = A(e, "stroke-opacity")) != null) s.SOp = F(v, 1);
        }

        static void Xform(Graphics g, string t)
        {
            if (string.IsNullOrEmpty(t)) return;
            foreach (Match m in Regex.Matches(t, @"(translate|scale)\(([^)]*)\)"))
            {
                var n = Regex.Split(m.Groups[2].Value.Trim(), @"[\s,]+");
                if (m.Groups[1].Value == "translate") g.TranslateTransform(F(n[0]), n.Length > 1 ? F(n[1]) : 0);
                else g.ScaleTransform(F(n[0]), n.Length > 1 ? F(n[1]) : F(n[0]));
            }
        }

        static void Node(Graphics g, XmlElement e, St parent, Dictionary<string, Color[]> grads)
        {
            var st = parent.Copy(); Apply(e, st);
            var saved = g.Save();
            Xform(g, A(e, "transform"));
            switch (e.Name)
            {
                case "svg": case "g": foreach (XmlNode c in e.ChildNodes) if (c is XmlElement) Node(g, (XmlElement)c, st, grads); break;
                case "defs":
                    foreach (XmlElement lg in e.GetElementsByTagName("linearGradient"))
                    {
                        var cols = new List<Color>();
                        foreach (XmlElement sp in lg.GetElementsByTagName("stop")) cols.Add(Col(A(sp, "stop-color") ?? "#000", 1));
                        grads[lg.GetAttribute("id")] = cols.ToArray();
                    }
                    break;
                case "rect": Rect(g, e, st, grads); break;
                case "circle": { float cx = F(A(e, "cx")), cy = F(A(e, "cy")), r = F(A(e, "r")); using (var p = new GraphicsPath()) { p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r); Paint(g, p, st, grads); } break; }
                case "line": { using (var p = new GraphicsPath()) { p.AddLine(F(A(e, "x1")), F(A(e, "y1")), F(A(e, "x2")), F(A(e, "y2"))); var s2 = st.Copy(); s2.Fill = "none"; Paint(g, p, s2, grads); } break; }
                case "polygon": { var pts = Regex.Split(A(e, "points").Trim(), @"[\s,]+"); var l = new List<PointF>(); for (int i = 0; i + 1 < pts.Length; i += 2) l.Add(new PointF(F(pts[i]), F(pts[i + 1]))); using (var p = new GraphicsPath()) { p.AddPolygon(l.ToArray()); Paint(g, p, st, grads); } break; }
                case "path": using (var p = PathD(A(e, "d"))) Paint(g, p, st, grads); break;
                case "text": Text(g, e, st); break;
            }
            g.Restore(saved);
        }

        static void Rect(Graphics g, XmlElement e, St st, Dictionary<string, Color[]> grads)
        {
            float x = F(A(e, "x")), y = F(A(e, "y")), w = F(A(e, "width")), h = F(A(e, "height")), rx = F(A(e, "rx"));
            using (var p = new GraphicsPath())
            {
                if (rx > 0)
                {
                    float d = rx * 2; p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); p.CloseFigure();
                }
                else p.AddRectangle(new RectangleF(x, y, w, h));
                Paint(g, p, st, grads, new RectangleF(x, y, w, h));
            }
        }

        static void Paint(Graphics g, GraphicsPath p, St st, Dictionary<string, Color[]> grads, RectangleF? box = null)
        {
            if (st.Fill != "none")
            {
                Brush br = null;
                var m = Regex.Match(st.Fill, @"url\(#([^)]+)\)");
                if (m.Success && grads.ContainsKey(m.Groups[1].Value) && box.HasValue)
                {
                    var c = grads[m.Groups[1].Value]; var b = box.Value;
                    br = new LinearGradientBrush(new RectangleF(b.X, b.Y - 0.5f, b.Width, b.Height + 1), c[0], c[c.Length - 1], LinearGradientMode.Vertical);
                }
                else br = new SolidBrush(Col(st.Fill, st.Op));
                g.FillPath(br, p); br.Dispose();
            }
            if (st.Stroke != null) using (var pen = MakePen(st)) g.DrawPath(pen, p);
        }

        static Pen MakePen(St st)
        {
            var pen = new Pen(Col(st.Stroke, st.Op * st.SOp), st.SW);
            pen.LineJoin = st.Join == "round" ? LineJoin.Round : LineJoin.Miter;
            if (st.Cap == "round") { pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; }
            if (st.Dash != null)
            {
                var n = Regex.Split(st.Dash.Trim(), @"[\s,]+"); var d = new float[n.Length];
                for (int i = 0; i < n.Length; i++) d[i] = F(n[i]) / st.SW;
                pen.DashPattern = d;
            }
            return pen;
        }

        static GraphicsPath PathD(string d)
        {
            var gp = new GraphicsPath();
            var toks = Regex.Matches(d, @"[a-zA-Z]|-?(?:\d+\.?\d*|\.\d+)(?:e-?\d+)?");
            int i = 0; float cx = 0, cy = 0, sx = 0, sy = 0; char cmd = 'M';
            Func<float> num = () => F(toks[i++].Value);
            bool figure = false;
            while (i < toks.Count)
            {
                if (char.IsLetter(toks[i].Value[0])) cmd = toks[i++].Value[0];
                switch (cmd)
                {
                    case 'M': case 'm':
                        { float x = num(), y = num(); if (cmd == 'm') { x += cx; y += cy; } cx = sx = x; cy = sy = y; gp.StartFigure(); figure = true; cmd = cmd == 'm' ? 'l' : 'L'; break; }
                    case 'L': case 'l':
                        { float x = num(), y = num(); if (cmd == 'l') { x += cx; y += cy; } gp.AddLine(cx, cy, x, y); cx = x; cy = y; break; }
                    case 'H': case 'h': { float x = num(); if (cmd == 'h') x += cx; gp.AddLine(cx, cy, x, cy); cx = x; break; }
                    case 'V': case 'v': { float y = num(); if (cmd == 'v') y += cy; gp.AddLine(cx, cy, cx, y); cy = y; break; }
                    case 'C': case 'c':
                        { float a = num(), b = num(), c = num(), dd = num(), x = num(), y = num(); if (cmd == 'c') { a += cx; b += cy; c += cx; dd += cy; x += cx; y += cy; } gp.AddBezier(cx, cy, a, b, c, dd, x, y); cx = x; cy = y; break; }
                    case 'A': case 'a':
                        {
                            float rx = num(), ry = num(); num(); bool large = num() != 0, sweep = num() != 0; float x = num(), y = num();
                            if (cmd == 'a') { x += cx; y += cy; }
                            Arc(gp, cx, cy, rx, ry, large, sweep, x, y); cx = x; cy = y; break;
                        }
                    case 'Z': case 'z': gp.CloseFigure(); cx = sx; cy = sy; break;
                    default: i++; break;
                }
            }
            return gp;
        }

        static void Arc(GraphicsPath gp, float x1, float y1, float rx, float ry, bool large, bool sweep, float x2, float y2)
        {
            if (rx == 0 || ry == 0 || (x1 == x2 && y1 == y2)) { gp.AddLine(x1, y1, x2, y2); return; }
            double dx = (x1 - x2) / 2.0, dy = (y1 - y2) / 2.0;
            double lam = dx * dx / ((double)rx * rx) + dy * dy / ((double)ry * ry);
            if (lam > 1) { double s = Math.Sqrt(lam); rx = (float)(rx * s); ry = (float)(ry * s); }
            double rx2 = (double)rx * rx, ry2 = (double)ry * ry;
            double num = rx2 * ry2 - rx2 * dy * dy - ry2 * dx * dx, den = rx2 * dy * dy + ry2 * dx * dx;
            double co = Math.Sqrt(Math.Max(0, num / den)); if (large == sweep) co = -co;
            double cxp = co * rx * dy / ry, cyp = -co * ry * dx / rx;
            double cx = cxp + (x1 + x2) / 2.0, cy = cyp + (y1 + y2) / 2.0;
            double th1 = Math.Atan2((dy - cyp) / ry, (dx - cxp) / rx);
            double th2 = Math.Atan2((-dy - cyp) / ry, (-dx - cxp) / rx);
            double dth = th2 - th1;
            if (!sweep && dth > 0) dth -= 2 * Math.PI; else if (sweep && dth < 0) dth += 2 * Math.PI;
            gp.AddArc((float)(cx - rx), (float)(cy - ry), 2 * rx, 2 * ry, (float)(th1 * 180 / Math.PI), (float)(dth * 180 / Math.PI));
        }

        // ---- texte : suite de segments (texte + tspan) ancres comme en SVG
        static void Text(Graphics g, XmlElement e, St st)
        {
            float x = F(A(e, "x")), y = F(A(e, "y"));
            var runs = new List<KeyValuePair<string, St>>();
            foreach (XmlNode n in e.ChildNodes)
            {
                if (n is XmlText || n is XmlSignificantWhitespace || n is XmlWhitespace) runs.Add(new KeyValuePair<string, St>(n.Value, st));
                else if (n is XmlElement && n.Name == "tspan") { var s2 = st.Copy(); Apply((XmlElement)n, s2); runs.Add(new KeyValuePair<string, St>(n.InnerText, s2)); }
            }
            float total = 0; var widths = new List<float>();
            foreach (var r in runs) { float w = Measure(g, r.Key, r.Value); widths.Add(w); total += w; }
            float px = st.Anchor == "middle" ? x - total / 2 : st.Anchor == "end" ? x - total : x;
            for (int i = 0; i < runs.Count; i++) { DrawRun(g, runs[i].Key, runs[i].Value, px, y); px += widths[i]; }
        }

        static FontStyle Style(St s) { int w; return int.TryParse(s.Weight, out w) ? (w >= 600 ? FontStyle.Bold : FontStyle.Regular) : (s.Weight == "bold" ? FontStyle.Bold : FontStyle.Regular); }
        static FontFamily fam;
        static FontFamily Fam() { if (fam == null) { try { fam = new FontFamily("Segoe UI"); } catch { fam = FontFamily.GenericSansSerif; } } return fam; }

        static float Measure(Graphics g, string t, St s)
        {
            if (string.IsNullOrEmpty(t)) return 0;
            using (var f = new Font(Fam(), s.FS, Style(s), GraphicsUnit.Pixel))
            {
                var sf = new StringFormat(StringFormat.GenericTypographic); sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                return g.MeasureString(t, f, 10000, sf).Width;
            }
        }

        static void DrawRun(Graphics g, string t, St s, float x, float y)
        {
            if (string.IsNullOrEmpty(t)) return;
            var fs = Style(s); var fm = Fam();
            float asc = fm.GetCellAscent(fs) / (float)fm.GetEmHeight(fs) * s.FS;
            using (var p = new GraphicsPath())
            {
                var sf = new StringFormat(StringFormat.GenericTypographic); sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                p.AddString(t, fm, (int)fs, s.FS, new PointF(x, y - asc), sf);
                bool strokeFirst = s.Order.StartsWith("stroke");
                if (s.Stroke != null && strokeFirst) using (var pen = MakePen(s)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
                if (s.Fill != "none") using (var br = new SolidBrush(Col(s.Fill, s.Op))) g.FillPath(br, p);
                if (s.Stroke != null && !strokeFirst) using (var pen = MakePen(s)) g.DrawPath(pen, p);
            }
        }
    }
}
