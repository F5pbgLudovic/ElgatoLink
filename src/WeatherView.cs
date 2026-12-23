// ElgatoLink V1.00 - F5PBG 2026 - dessin des ecrans meteo (SVG identiques a StreamDeckMeteo V1.03)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ElgatoLink
{
    partial class WeatherKey
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static string S(double v) { return v.ToString(IC); }
        static string F1(double v) { return v.ToString("F1", IC); }
        static int R(double v) { return (int)Math.Floor(v + 0.5); }
        static string Esc(string t) { return (t ?? "").Replace("&", "&amp;").Replace("<", "&lt;"); }
        static string Num(double? v) { return v == null ? "--" : R(v.Value).ToString(IC); }
        static string Gcol(double v) { return v >= 90 ? "#FF3B30" : v >= 70 ? "#FFA500" : "#4ADE80"; }
        static readonly string[] DN = { "dim", "lun", "mar", "mer", "jeu", "ven", "sam" };
        static DateTime Loc(double t, double off) { return Epoch.AddSeconds(t + off); }
        static string HourLabel(double t, double off, double nowSec)
        {
            var d = Loc(t, off); var n = Loc(nowSec, off); string hh = d.Hour + "h";
            if (d.Day == n.Day && d.Month == n.Month) return hh;
            return DN[(int)d.DayOfWeek] + " " + hh;
        }
        static string InLabel(double t, double nowSec)
        {
            int m = R((t - nowSec) / 60); if (m <= 5) return "maintenant";
            return m < 90 ? "dans " + m + " min" : "dans " + R(m / 60.0) + " h";
        }

        // ---------------- icones
        static string Cloud(string fill) { return "<g fill='" + fill + "'><circle cx='15' cy='30' r='8'/><circle cx='25' cy='24' r='10'/><circle cx='34' cy='31' r='7'/><rect x='15' y='30' width='19' height='8'/></g>"; }
        static string Sun(double cx, double cy, double r)
        {
            var rays = new StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4, c = Math.Cos(a), sn = Math.Sin(a);
                rays.Append("<line x1='" + F1(cx + c * (r + 4)) + "' y1='" + F1(cy + sn * (r + 4)) + "' x2='" + F1(cx + c * (r + 8)) + "' y2='" + F1(cy + sn * (r + 8)) + "'/>");
            }
            return "<g stroke='#FFC83D' stroke-width='3' stroke-linecap='round'>" + rays + "</g><circle cx='" + S(cx) + "' cy='" + S(cy) + "' r='" + S(r) + "' fill='#FFC83D'/>";
        }
        const string MOON = "<path d='M30 6a17 17 0 1 0 12 28 14 14 0 0 1-12-28z' fill='#F2F0C8'/>";
        const string BOLT = "<polygon points='25,30 17,42 24,42 21,52 33,38 26,38 30,30' fill='#FFD21E'/>";
        static string Drops(int n, string col)
        {
            var g = new StringBuilder("<g stroke='" + col + "' stroke-width='3' stroke-linecap='round'>");
            foreach (int x in n == 2 ? new[] { 19, 29 } : new[] { 15, 25, 35 }) g.Append("<line x1='" + x + "' y1='40' x2='" + (x - 3) + "' y2='47'/>");
            return g + "</g>";
        }
        static string Flakes()
        {
            var g = new StringBuilder("<g fill='#FFFFFF'>");
            foreach (int x in new[] { 15, 25, 35 }) g.Append("<circle cx='" + x + "' cy='42' r='2.4'/><circle cx='" + (x - 2) + "' cy='49' r='2.4'/>");
            return g + "</g>";
        }
        static string WIcon(int code, bool day, double x, double y, double size)
        {
            string g;
            if (code == 0 || code == 1) g = day ? Sun(24, 24, 10) : MOON;
            else if (code == 2) g = (day ? Sun(32, 17, 8) : "<g transform='translate(8 -6) scale(.6)'>" + MOON + "</g>") + "<g transform='translate(-2 4)'>" + Cloud("#E6EDF5") + "</g>";
            else if (code == 3) g = Cloud("#C5CFDB");
            else if (code == 45 || code == 48) g = "<g transform='translate(0 -4)'>" + Cloud("#C5CFDB") + "</g><g stroke='#B8C2CE' stroke-width='3' stroke-linecap='round'><line x1='10' y1='40' x2='38' y2='40'/><line x1='14' y1='46' x2='42' y2='46'/></g>";
            else if (code >= 51 && code <= 57) g = "<g transform='translate(0 -3)'>" + Cloud("#AEB9C7") + "</g>" + Drops(2, "#8FD0F5");
            else if ((code >= 61 && code <= 67) || (code >= 80 && code <= 82)) g = "<g transform='translate(0 -3)'>" + Cloud("#8D99A8") + "</g>" + Drops(3, "#4DA8F0");
            else if ((code >= 71 && code <= 77) || code == 85 || code == 86) g = "<g transform='translate(0 -6)'>" + Cloud("#AEB9C7") + "</g>" + Flakes();
            else if (code >= 95) g = "<g transform='translate(0 -6)'>" + Cloud("#6F7B8C") + "</g>" + BOLT;
            else g = Cloud("#C5CFDB");
            return "<g transform='translate(" + S(x) + " " + S(y) + ") scale(" + (size / 50).ToString("F3", IC) + ")'>" + g + "</g>";
        }
        static string Bg(int? code, bool day)
        {
            string a, b;
            if (code == null) { a = "#E8FF00"; b = "#E8FF00"; }
            else if (code >= 95) { a = "#4b3a78"; b = "#1d1738"; }
            else if (code >= 51 || (code >= 80 && code <= 86)) { a = "#3b5470"; b = "#1b2836"; }
            else if (code == 3 || code == 45 || code == 48) { a = "#5a6573"; b = "#2b323b"; }
            else if (!day) { a = "#1c2a52"; b = "#0b1226"; }
            else { a = "#2f7fd0"; b = "#12396b"; }
            return "<defs><linearGradient id='g' x1='0' y1='0' x2='0' y2='1'><stop offset='0' stop-color='" + a + "'/><stop offset='1' stop-color='" + b + "'/></linearGradient></defs><rect width='144' height='144' fill='url(#g)'/>";
        }
        static string WindIcon(double x, double y, string col, double k)
        {
            return "<g transform='translate(" + S(x) + " " + S(y) + ") scale(" + S(k) + ")' fill='none' stroke='" + col + "' stroke-width='2.2' stroke-linecap='round'><path d='M1 7h13a3.5 3.5 0 1 0-3.5-3.5'/><path d='M1 12h18a3.5 3.5 0 1 1-3.5 3.5'/><path d='M1 17h8'/></g>";
        }
        static string BoltSmall(double x, double y, string col, double k)
        {
            return "<polygon transform='translate(" + S(x) + " " + S(y) + ") scale(" + S(k) + ")' points='9,0 1,11 7,11 5,20 15,8 9,8 13,0' fill='" + col + "'/>";
        }
        static string Arrow(double cx, double cy, int dir, string col)
        {
            string p = dir > 0 ? "0,-6 6,2 -6,2" : dir < 0 ? "0,6 6,-2 -6,-2" : "6,0 -2,-5 -2,5";
            return "<polygon transform='translate(" + S(cx) + " " + S(cy) + ")' points='" + p + "' fill='" + col + "'/>";
        }
        static string Svg_(string inner) { return "<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>" + inner + "</svg>"; }
        static string Message(string l1, string l2)
        {
            return Svg_(Bg(null, true) + "<text x='72' y='62' text-anchor='middle' font-size='26' font-weight='700' fill='#111'>" + Esc(l1) + "</text><text x='72' y='96' text-anchor='middle' font-size='22' fill='#222'>" + Esc(l2) + "</text>");
        }
        static string Dots(int idx)
        {
            int n = VIEWS.Length - 1; var g = new StringBuilder();
            for (int i = 1; i <= n; i++) g.Append("<circle cx='" + (72 - (n - 1) * 4.5 + (i - 1) * 9).ToString("F1", IC) + "' cy='140' r='2' fill='" + (i == idx ? "#ffffff" : "#3d4960") + "'/>");
            return g.ToString();
        }
        string Panel(string title, int idx, string inner)
        {
            return Svg_("<rect width='144' height='144' fill='#1b2230'/><text x='72' y='17' text-anchor='middle' font-size='13' fill='#9aa7b8'>" + Esc(title) + "</text>" + inner + Dots(idx));
        }
        string NoData(string title, int idx) { return Panel(title, idx, "<text x='72' y='80' text-anchor='middle' font-size='16' fill='#9aa7b8'>pas de données</text>"); }
        double?[] WindArr()
        {
            bool mean = s.WindKind == "mean";
            var a = mean ? data.A("wind_speed_10m") : data.A("wind_gusts_10m"); var b = mean ? data.A("wind_gusts_10m") : data.A("wind_speed_10m");
            return Weather.Has(a) ? a : (b ?? new double?[0]);
        }
        static int Nearest(double[] T, double t) { int bi = -1; double bd = 1e12; for (int i = 0; i < T.Length; i++) { double dd = Math.Abs(T[i] - t); if (dd < bd) { bd = dd; bi = i; } } return bi; }
        static string ChartPath(List<double[]> pts, Func<double, double> X, Func<double, double> Y)
        {
            var sb = new StringBuilder(); for (int i = 0; i < pts.Count; i++) sb.Append((i > 0 ? "L" : "M") + F1(X(pts[i][0])) + " " + F1(Y(pts[i][1])) + " ");
            return sb.ToString().Trim();
        }
        static double? Nn(double?[] a, int i) { return a != null && i >= 0 && i < a.Length ? a[i] : null; }

        // ---------------- alerte plein format
        string AlertFlash(bool blinkOn)
        {
            var d = data; var a = an;
            string hh = a.StormAlert ? HourLabel(a.StormT.Value, d.Off, Weather.Now()) : "";
            bool on = BOLT_PATTERN[(int)(ftick % BOLT_PATTERN.Length)] == 1;
            bool w = a.WindAlert, st = a.StormAlert; int spd = R(a.GustPeak ?? a.WindPeak ?? 0);
            string bgc = st ? (on ? "#5a1414" : "#220606") : "#3a2300";
            var o = new StringBuilder("<rect width='144' height='144' fill='" + bgc + "'/>");
            Func<double, double, double, string> bolt = (x, y, k) => "<polygon transform='translate(" + S(x) + " " + S(y) + ") scale(" + S(k) + ")' points='9,0 1,11 7,11 5,20 15,8 9,8 13,0' fill='" + (on ? "#FFE14A" : "#5a4a10") + "' opacity='" + (on ? "1" : "0.5") + "'/>";
            if (w && st)
            {
                o.Append(WindIcon(10, 12, "#FFA500", 2.3));
                o.Append("<text x='64' y='22' font-size='19' font-weight='700' fill='#FFA500'>VENT</text><text x='54' y='63' font-size='" + (spd >= 100 ? 28 : 32) + "' font-weight='700' fill='#fff'>" + spd + "<tspan font-size='12'> km/h</tspan></text>");
                o.Append("<line x1='10' y1='72' x2='134' y2='72' stroke='#ffffff' stroke-opacity='0.3' stroke-width='2'/>");
                o.Append(bolt(18, 82, 2.4));
                o.Append("<text x='64' y='102' font-size='22' font-weight='700' fill='#FF5A4D'>ORAGE</text><text x='64' y='132' font-size='26' font-weight='700' fill='#fff'>" + Esc(hh) + "</text>");
            }
            else if (w)
            {
                int bf = spd >= 100 ? 44 : 54;
                o.Append(WindIcon(44, 6, "#FFA500", 2.5));
                o.Append("<text x='72' y='78' text-anchor='middle' font-size='22' font-weight='700' fill='#FFA500'>VENT</text><text x='72' y='123' text-anchor='middle' font-size='" + bf + "' font-weight='700' fill='#fff'>" + spd + "</text><text x='72' y='138' text-anchor='middle' font-size='13' fill='#fff'>km/h</text>");
            }
            else
            {
                o.Append(bolt(45, 6, 3.6));
                o.Append("<text x='72' y='108' text-anchor='middle' font-size='32' font-weight='700' fill='#FF5A4D'>ORAGE</text><text x='72' y='137' text-anchor='middle' font-size='25' font-weight='700' fill='#fff'>" + Esc(hh) + "</text>");
            }
            o.Append("<rect x='3' y='3' width='138' height='138' rx='6' fill='none' stroke='#FFE600' stroke-width='6' opacity='" + (blinkOn ? "1" : "0.2") + "'/>");
            return Svg_(o.ToString());
        }

        string Main()
        {
            var d = data; var a = an;
            if (flash && AlertActive()) return AlertFlash(blinkOn);
            int code = (int)(d.C("weather_code") ?? 3); bool day = d.C("is_day") != 0;
            string temp = d.C("temperature_2m") != null ? R(d.C("temperature_2m").Value).ToString(IC) : "--";
            bool stale = (DateTime.UtcNow - d.Ts).TotalMilliseconds > Math.Max(5, s.Refresh) * 60000.0 * 3;
            var o = new StringBuilder(Bg(code, day) + WIcon(code, day, 8, 6, 50));
            double? gustNow = d.C("wind_gusts_10m") ?? d.C("wind_speed_10m");
            if (gustNow != null)
            {
                string gc = Gcol(gustNow.Value); int gs = R(gustNow.Value); bool big = gs.ToString().Length >= 3; int gf = big ? 30 : 38, uf = big ? 11 : 13;
                o.Append("<text x='60' y='41' font-size='" + gf + "' font-weight='700' fill='" + gc + "'>" + gs + "</text><text x='" + (60 + gs.ToString().Length * R(gf * 0.56) + (big ? 6 : 9)) + "' y='41' font-size='" + uf + "' fill='" + gc + "'>km/h</text>");
            }
            string hh = a.StormAlert ? HourLabel(a.StormT.Value, d.Off, Weather.Now()) : "";
            int sp = hh.IndexOf(' '); if (sp >= 0) hh = hh.Substring(sp + 1);
            int py = 47;
            const string Y = "#FFE600", TX = "font-weight='700' fill='#FFE600' stroke='#000' stroke-opacity='0.55' stroke-width='2.4' paint-order='stroke'";
            Func<double, double, double, string> ybolt = (x, y, k) => "<polygon transform='translate(" + S(x) + " " + S(y) + ") scale(" + S(k) + ")' points='9,0 1,11 7,11 5,20 15,8 9,8 13,0' fill='" + Y + "' stroke='#000' stroke-opacity='0.55' stroke-width='1.6' paint-order='stroke'/>";
            int gp = R(a.GustPeak ?? a.WindPeak ?? 0);
            if (a.WindAlert && a.StormAlert)
            {
                o.Append("<text x='58' y='" + (py + 22) + "' font-size='24' " + TX + ">" + gp + "</text>");
                o.Append(ybolt(100, py + 3, 0.7) + "<text x='134' y='" + (py + 19) + "' text-anchor='end' font-size='14' " + TX + ">" + hh + "</text>");
            }
            else if (a.WindAlert)
                o.Append("<text x='134' y='" + (py + 29) + "' text-anchor='end' font-size='" + (gp.ToString().Length >= 3 ? 28 : 32) + "' " + TX + ">" + gp + "</text>");
            else if (a.StormAlert)
                o.Append(ybolt(58, py + 2, 0.8) + "<text x='134' y='" + (py + 18) + "' text-anchor='end' font-size='14' " + TX + ">Orage " + hh + "</text>");
            o.Append("<text x='6' y='110' font-size='" + (temp.Length > 2 ? 48 : 54) + "' font-weight='700' fill='#fff'>" + temp + "°</text>");
            if (a.Tmin != null)
                o.Append("<text x='138' y='86' text-anchor='end' font-size='9' fill='#bcd3ee'>mini demain</text><text x='138' y='108' text-anchor='end' font-size='22' font-weight='600' fill='" + (a.Tmin < 4 ? "#FFE600" : "#9fd0ff") + "'>" + R(a.Tmin.Value) + "°</text>");
            if (d.C("pressure_msl") != null)
                o.Append("<text x='62' y='134' text-anchor='middle' font-size='21' fill='#e6edf5'>" + R(d.C("pressure_msl").Value) + " mbar</text>" + Arrow(122, 128, a.Trend, a.Trend > 0 ? "#7CE08A" : a.Trend < 0 ? "#FF9B7A" : "#cfd6df"));
            if (stale) o.Append("<circle cx='132' cy='76' r='5' fill='#F59E0B'/>");
            if (a.WindAlert || a.StormAlert)
                o.Append("<rect x='3' y='3' width='138' height='138' rx='6' fill='none' stroke='#FFE600' stroke-width='6' opacity='" + (blinkOn || !s.Blink || !AlertActive() ? "1" : "0.2") + "'/>");
            if (auto) o.Append(Dots(0));
            return Svg_(o.ToString());
        }

        string Detail()
        {
            var d = data; var a = an; double now = Weather.Now();
            var o = new StringBuilder("<rect width='144' height='144' fill='#1b2230'/>");
            o.Append("<text x='72' y='21' text-anchor='middle' font-size='17' font-weight='700' fill='#9aa7b8'>prochaines " + (s.Lead > 0 ? s.Lead : 24) + " h</text>");
            string wcol = a.WindAlert ? "#FFA500" : "#e6edf5";
            o.Append(WindIcon(6, 30, wcol, 1.7));
            if (a.WindPeak != null)
            {
                int wv = R(a.WindPeak.Value); bool big3 = wv.ToString().Length >= 3; int nf = big3 ? 34 : 46;
                o.Append("<text x='46' y='66' font-size='" + nf + "' font-weight='700' fill='" + wcol + "'>" + wv + "</text><text x='" + (46 + wv.ToString().Length * R(nf * 0.58) + 3) + "' y='66' font-size='14' fill='" + wcol + "'>km/h</text>");
            }
            else o.Append("<text x='46' y='66' font-size='40' fill='#9aa7b8'>--</text>");
            string l1 = a.WindFirstT != null ? InLabel(a.WindFirstT.Value, now) : (a.WindPeakT != null ? "max " + HourLabel(a.WindPeakT.Value, d.Off, now) : "");
            o.Append("<text x='72' y='93' text-anchor='middle' font-size='27' font-weight='700' fill='" + wcol + "'>" + Esc(l1) + "</text>");
            o.Append("<line x1='8' y1='101' x2='136' y2='101' stroke='#2f3a4d' stroke-width='1'/>");
            if (a.StormAlert)
                o.Append(BoltSmall(5, 108, "#FF4D4D", 1.3) + "<text x='32' y='128' font-size='21' font-weight='700' fill='#FF4D4D'>Orage " + Esc(HourLabel(a.StormT.Value, d.Off, now)) + "</text>");
            else
            {
                bool ok = s.StormOn;
                o.Append(BoltSmall(5, 108, ok ? "#4ADE80" : "#5b6678", 1.3) + "<text x='32' y='128' font-size='" + (ok ? 18 : 16) + "' font-weight='" + (ok ? 700 : 400) + "' fill='" + (ok ? "#4ADE80" : "#9aa7b8") + "'>" + (ok ? "pas d’orage" : "orage : off") + "</text>");
            }
            o.Append(Dots(1));
            return Svg_(o.ToString());
        }

        string Gust()
        {
            var d = data; var T = d.T; double now = Weather.Now(); int lead = s.Lead > 0 ? s.Lead : 24; double thr = s.WindThreshold > 0 ? s.WindThreshold : 60; var w = WindArr(); var pts = new List<double[]>();
            for (int i = 0; i < T.Length; i++) if (T[i] >= now - 1800 && T[i] <= now + lead * 3600 && Nn(w, i) != null) pts.Add(new[] { T[i], w[i].Value });
            if (pts.Count < 2) return NoData("rafales", 2);
            double peak = -1, peakT = 0; foreach (var p in pts) if (p[1] > peak) { peak = p[1]; peakT = p[0]; }
            double ymax = Math.Max(40, Math.Max(peak, thr)) * 1.12, x0 = 10, x1 = 134, y0 = 92, y1 = 40, t0 = pts[0][0], t1 = pts[pts.Count - 1][0];
            Func<double, double> X = t => x0 + (t - t0) / (t1 - t0) * (x1 - x0), Y = v => y0 - v / ymax * (y0 - y1);
            string col = Gcol(peak), line = ChartPath(pts, X, Y);
            string mxt = "max " + R(peak) + " · " + HourLabel(peakT, d.Off, now); int mxf = mxt.Length <= 10 ? 25 : mxt.Length <= 12 ? 21 : 17;
            var o = new StringBuilder("<path d='" + line + " L" + S(x1) + " " + S(y0) + " L" + S(x0) + " " + S(y0) + "Z' fill='" + col + "' opacity='0.22'/><path d='" + line + "' fill='none' stroke='" + col + "' stroke-width='2.5' stroke-linejoin='round'/>");
            o.Append("<line x1='" + S(x0) + "' y1='" + F1(Y(thr)) + "' x2='" + S(x1) + "' y2='" + F1(Y(thr)) + "' stroke='#FFA500' stroke-width='1.5' stroke-dasharray='4 3'/><text x='" + S(x1) + "' y='" + F1(Y(thr) - 3) + "' text-anchor='end' font-size='10' fill='#FFA500'>" + S(thr) + "</text>");
            o.Append("<line x1='" + S(x0) + "' y1='" + S(y0) + "' x2='" + S(x1) + "' y2='" + S(y0) + "' stroke='#3d4960' stroke-width='1'/>");
            o.Append("<text x='" + S(x0) + "' y='103' font-size='10' fill='#7f8c9e'>maint.</text><text x='" + S(x1) + "' y='103' text-anchor='end' font-size='10' fill='#7f8c9e'>" + Esc(HourLabel(t1, d.Off, now)) + "</text>");
            o.Append("<text x='72' y='130' text-anchor='middle' font-size='" + mxf + "' font-weight='700' fill='" + col + "'>" + Esc(mxt) + "</text>");
            return Svg_("<rect width='144' height='144' fill='#1b2230'/><text x='72' y='26' text-anchor='middle' font-size='22' font-weight='700' fill='#e6edf5'>Rafales " + lead + "h</text>" + o + Dots(2));
        }

        string Hours()
        {
            var d = data; var T = d.T; double now = Weather.Now(); var w = WindArr();
            if (T.Length == 0) return NoData("prochaines heures", 3);
            var o = new StringBuilder(); int n = 0;
            foreach (int k in new[] { 3, 6, 9, 12 })
            {
                int i = Nearest(T, now + k * 3600); double cx = 24 + n * 32; n++;
                int code = (int)(Nn(d.A("weather_code"), i) ?? 3); bool day = d.A("is_day") != null ? Nn(d.A("is_day"), i) != 0 : true;
                double? tt = Nn(d.A("temperature_2m"), i), g = Nn(w, i), r = Nn(d.A("precipitation"), i);
                o.Append("<text x='" + S(cx) + "' y='36' text-anchor='middle' font-size='12' fill='#9aa7b8'>" + Loc(T[i], d.Off).Hour + "h</text>");
                o.Append(WIcon(code, day, cx - 14, 40, 28));
                o.Append("<text x='" + S(cx) + "' y='88' text-anchor='middle' font-size='18' font-weight='700' fill='#fff'>" + (tt != null ? R(tt.Value) + "°" : "--") + "</text>");
                o.Append("<text x='" + S(cx) + "' y='106' text-anchor='middle' font-size='14' font-weight='700' fill='" + (g != null ? Gcol(g.Value) : "#7f8c9e") + "'>" + Num(g) + "</text>");
                o.Append("<text x='" + S(cx) + "' y='122' text-anchor='middle' font-size='12' fill='" + (r > 0.05 ? "#6cb8ff" : "#4a566b") + "'>" + (r != null ? (r > 0.05 ? F1(r.Value) : "0") : "--") + "</text>");
            }
            o.Append("<text x='72' y='134' text-anchor='middle' font-size='9' fill='#7f8c9e'>°C · rafales km/h · pluie mm</text>");
            return Panel("prochaines heures", 3, o.ToString());
        }

        string Tomorrow()
        {
            var d = data; var T = d.T; double now = Weather.Now(); var w = WindArr();
            double t0 = Math.Floor((now + d.Off) / 86400) * 86400 - d.Off + 86400;
            double? tmin = null, tmax = null, pmax = null, gmax = null; int? code = null; double rain = 0; bool any = false;
            var tm = d.A("temperature_2m"); var wc = d.A("weather_code"); var pr = d.A("precipitation"); var pp = d.A("precipitation_probability");
            for (int i = 0; i < T.Length; i++)
            {
                if (T[i] < t0 || T[i] >= t0 + 86400) continue; any = true;
                double hr = (T[i] - t0) / 3600; var tt = Nn(tm, i);
                if (tt != null) { if (hr <= 10 && (tmin == null || tt < tmin)) tmin = tt; if (hr >= 8 && hr <= 20 && (tmax == null || tt > tmax)) tmax = tt; }
                var c = Nn(wc, i); if (hr >= 8 && hr <= 20 && c != null && (code == null || c > code)) code = (int)c.Value;
                if (Nn(pr, i) != null) rain += pr[i].Value;
                if (Nn(pp, i) != null && (pmax == null || pp[i] > pmax)) pmax = pp[i];
                if (Nn(w, i) != null && (gmax == null || w[i] > gmax)) gmax = w[i];
            }
            if (!any) return NoData("demain", 4);
            string dn = DN[(int)Loc(t0, d.Off).DayOfWeek];
            var o = new StringBuilder(WIcon(code ?? 3, true, 4, 32, 58));
            o.Append("<text x='138' y='42' text-anchor='end' font-size='12' fill='#9aa7b8'>maxi</text><text x='138' y='72' text-anchor='end' font-size='35' font-weight='700' fill='#fff'>" + (tmax != null ? R(tmax.Value) + "°" : "--") + "</text>");
            o.Append("<text x='138' y='85' text-anchor='end' font-size='12' fill='#9aa7b8'>mini</text><text x='138' y='104' text-anchor='end' font-size='26' font-weight='600' fill='" + (tmin != null && tmin < 4 ? "#FFE600" : "#9fd0ff") + "'>" + (tmin != null ? R(tmin.Value) + "°" : "--") + "</text>");
            o.Append("<text x='8' y='118' font-size='19' font-weight='700' fill='#6cb8ff'>" + (rain >= 0.1 ? F1(rain) : "0") + " mm</text>" + (pmax != null ? "<text x='136' y='121' text-anchor='end' font-size='20' fill='#6cb8ff'>" + R(pmax.Value) + " %</text>" : ""));
            o.Append("<text x='8' y='135' font-size='18' font-weight='700' fill='" + (gmax != null ? Gcol(gmax.Value) : "#7f8c9e") + "'>rafales " + Num(gmax) + "</text>");
            return Svg_("<rect width='144' height='144' fill='#1b2230'/><text x='72' y='26' text-anchor='middle' font-size='22' font-weight='700' fill='#e6edf5'>Demain " + dn + "</text>" + o + Dots(4));
        }

        string Pressure()
        {
            var d = data; var T = d.T; double now = Weather.Now(); var P = d.A("pressure_msl"); var pts = new List<double[]>();
            for (int i = 0; i < T.Length; i++) if (Nn(P, i) != null && T[i] >= now - 24 * 3600 && T[i] <= now + 24 * 3600) pts.Add(new[] { T[i], P[i].Value });
            if (pts.Count < 3) return NoData("pression", 5);
            double lo = 1e9, hi = -1e9; foreach (var p in pts) { if (p[1] < lo) lo = p[1]; if (p[1] > hi) hi = p[1]; }
            if (hi - lo < 6) { double m = (hi + lo) / 2; lo = m - 3; hi = m + 3; }
            double x0 = 10, x1 = 134, y0 = 92, y1 = 40, ta = pts[0][0], tb = pts[pts.Count - 1][0];
            Func<double, double> X = t => x0 + (t - ta) / (tb - ta) * (x1 - x0), Y = v => y0 - (v - lo) / (hi - lo) * (y0 - y1);
            double cur = d.C("pressure_msl") ?? pts.OrderBy(p => Math.Abs(p[0] - now)).First()[1];
            int tr = an != null ? an.Trend : 0; string tc = tr > 0 ? "#7CE08A" : tr < 0 ? "#FF9B7A" : "#cfd6df";
            double xn = Math.Min(x1, Math.Max(x0, X(now)));
            var o = new StringBuilder("<path d='" + ChartPath(pts, X, Y) + "' fill='none' stroke='#9fd0ff' stroke-width='2.5' stroke-linejoin='round'/>");
            o.Append("<line x1='" + F1(xn) + "' y1='" + (y1 - 2) + "' x2='" + F1(xn) + "' y2='" + S(y0) + "' stroke='#7f8c9e' stroke-width='1' stroke-dasharray='3 3'/><circle cx='" + F1(xn) + "' cy='" + F1(Y(cur)) + "' r='3.5' fill='#fff'/>");
            o.Append("<line x1='" + S(x0) + "' y1='" + S(y0) + "' x2='" + S(x1) + "' y2='" + S(y0) + "' stroke='#3d4960' stroke-width='1'/>");
            o.Append("<text x='" + S(x0) + "' y='103' font-size='10' fill='#7f8c9e'>-24 h</text><text x='" + F1(xn) + "' y='103' text-anchor='middle' font-size='10' fill='#9aa7b8'>maint.</text><text x='" + S(x1) + "' y='103' text-anchor='end' font-size='10' fill='#7f8c9e'>+24 h</text>");
            o.Append("<text x='58' y='130' text-anchor='middle' font-size='23' font-weight='700' fill='#fff'>" + R(cur) + " mbar</text>" + Arrow(128, 122, tr, tc));
            return Svg_("<rect width='144' height='144' fill='#1b2230'/><text x='72' y='26' text-anchor='middle' font-size='22' font-weight='700' fill='#e6edf5'>Pression 48h</text>" + o + Dots(5));
        }

        string Rain()
        {
            var d = data; var T = d.T; double now = Weather.Now(); var Rr = d.A("precipitation"); var PR = d.A("precipitation_probability");
            var pts = new List<double[]>(); double total = 0; double? pmax = null;
            for (int i = 0; i < T.Length; i++) if (T[i] >= now - 1800 && T[i] <= now + 24 * 3600 && Nn(Rr, i) != null)
                {
                    pts.Add(new[] { T[i], Rr[i].Value }); total += Rr[i].Value;
                    if (Nn(PR, i) != null && (pmax == null || PR[i] > pmax)) pmax = PR[i];
                }
            if (pts.Count < 2) return NoData("pluie", 6);
            double ymax = Math.Max(2, pts.Max(p => p[1])), x0 = 10, x1 = 134, y0 = 92, y1 = 40, bw = (x1 - x0) / pts.Count;
            var o = new StringBuilder();
            for (int i = 0; i < pts.Count; i++) if (pts[i][1] > 0.05) { double bh = Math.Max(2, pts[i][1] / ymax * (y0 - y1)); o.Append("<rect x='" + F1(x0 + i * bw + 0.5) + "' y='" + F1(y0 - bh) + "' width='" + F1(bw - 1) + "' height='" + F1(bh) + "' rx='1' fill='#4DA8F0'/>"); }
            o.Append("<line x1='" + S(x0) + "' y1='" + S(y0) + "' x2='" + S(x1) + "' y2='" + S(y0) + "' stroke='#3d4960' stroke-width='1'/>");
            o.Append("<text x='" + S(x0) + "' y='103' font-size='10' fill='#7f8c9e'>maint.</text><text x='72' y='103' text-anchor='middle' font-size='10' fill='#7f8c9e'>" + Esc(HourLabel(now + 12 * 3600, d.Off, now)) + "</text><text x='" + S(x1) + "' y='103' text-anchor='end' font-size='10' fill='#7f8c9e'>" + Esc(HourLabel(now + 24 * 3600, d.Off, now)) + "</text>");
            if (total < 0.1) o.Append("<text x='72' y='72' text-anchor='middle' font-size='20' font-weight='700' fill='#4ADE80'>pas de pluie</text>");
            o.Append("<text x='" + (pmax != null ? 8 : 72) + "' y='130' " + (pmax != null ? "" : "text-anchor='middle' ") + "font-size='" + (pmax != null ? 22 : 28) + "' font-weight='700' fill='" + (total < 0.1 ? "#9aa7b8" : "#6cb8ff") + "'>" + (total >= 0.1 ? F1(total) : "0") + " mm</text>");
            if (pmax != null) o.Append("<text x='136' y='128' text-anchor='end' font-size='12' fill='#6cb8ff'>max " + R(pmax.Value) + " %</text>");
            return Svg_("<rect width='144' height='144' fill='#1b2230'/><text x='72' y='26' text-anchor='middle' font-size='22' font-weight='700' fill='#e6edf5'>Pluie 24h</text>" + o + Dots(6));
        }
    }
}

