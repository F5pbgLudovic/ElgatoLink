// ElgatoLink V1.00 - F5PBG 2026 - meteo : donnees Open-Meteo (CC BY 4.0) et analyse des alertes
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

namespace ElgatoLink
{
    class WData
    {
        public Dictionary<string, double?> Cur = new Dictionary<string, double?>();
        public Dictionary<string, double?[]> H = new Dictionary<string, double?[]>();
        public double[] T = new double[0];
        public double Off; public DateTime Ts;
        public double? C(string k) { double? v; return Cur.TryGetValue(k, out v) ? v : null; }
        public double?[] A(string k) { double?[] a; return H.TryGetValue(k, out a) ? a : null; }
    }

    class An
    {
        public double? Tmin, WindPeak, GustPeak, WindPeakT, WindFirstT, StormT; public bool WindAlert, StormAlert; public int Trend;
    }

    static class Weather
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static readonly Dictionary<string, WData> cache = new Dictionary<string, WData>();
        static readonly Dictionary<string, object> inflight = new Dictionary<string, object>();

        public static double Now() { return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }
        public static string Key(WeatherCfg s) { return s.Lat.ToString("0.000", IC) + "|" + s.Lon.ToString("0.000", IC) + "|" + s.Model; }
        public static bool Has(double?[] a) { return a != null && a.Any(v => v != null); }

        public static WData Cached(WeatherCfg s) { WData d; lock (cache) { return cache.TryGetValue(Key(s), out d) ? d : null; } }

        // appel bloquant (a lancer hors du fil d'interface)
        public static WData Fetch(WeatherCfg s, bool force)
        {
            string key = Key(s); WData c;
            int maxAgeMs = Math.Max(5, s.Refresh) * 60000 - 20000;
            lock (cache) { if (!force && cache.TryGetValue(key, out c) && (DateTime.UtcNow - c.Ts).TotalMilliseconds < maxAgeMs) return c; }
            object gate; lock (inflight) { if (!inflight.TryGetValue(key, out gate)) { gate = new object(); inflight[key] = gate; } }
            lock (gate)
            {
                lock (cache) { if (!force && cache.TryGetValue(key, out c) && (DateTime.UtcNow - c.Ts).TotalMilliseconds < maxAgeMs) return c; }
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768;
                string url = "https://api.open-meteo.com/v1/forecast?latitude=" + s.Lat.ToString(IC) + "&longitude=" + s.Lon.ToString(IC)
                    + "&current=temperature_2m,weather_code,pressure_msl,wind_speed_10m,wind_gusts_10m,is_day"
                    + "&hourly=temperature_2m,pressure_msl,wind_speed_10m,wind_gusts_10m,weather_code,is_day,precipitation,precipitation_probability"
                    + "&past_hours=24&forecast_hours=52&wind_speed_unit=kmh&timeformat=unixtime&timezone=auto"
                    + (!string.IsNullOrEmpty(s.Model) && s.Model != "best_match" ? "&models=" + s.Model : "");
                var rq = (HttpWebRequest)WebRequest.Create(url); rq.Timeout = 20000; rq.UserAgent = "ElgatoLink";
                string body;
                using (var rs = (HttpWebResponse)rq.GetResponse()) using (var sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) body = sr.ReadToEnd();
                var j = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(body) as Dictionary<string, object>;
                var d = new WData { Ts = DateTime.UtcNow };
                object o;
                if (j.TryGetValue("utc_offset_seconds", out o) && o != null) d.Off = Convert.ToDouble(o, IC);
                if (j.TryGetValue("current", out o) && o is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)o) d.Cur[kv.Key] = kv.Value == null ? (double?)null : Convert.ToDouble(kv.Value, IC);
                if (j.TryGetValue("hourly", out o) && o is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)o)
                    {
                        var l = kv.Value as System.Collections.IEnumerable; if (l == null || kv.Value is string) continue;
                        var arr = l.Cast<object>().Select(v => v == null ? (double?)null : Convert.ToDouble(v, IC)).ToArray();
                        if (kv.Key == "time") d.T = arr.Select(v => v ?? 0).ToArray(); else d.H[kv.Key] = arr;
                    }
                lock (cache) cache[key] = d;
                return d;
            }
        }

        // --------- analyse des alertes
        public static An Analyse(WData d, WeatherCfg s)
        {
            double now = Now(); var T = d.T; int lead = s.Lead > 0 ? s.Lead : 24; double end = now + lead * 3600;
            bool mean = s.WindKind == "mean";
            var primary = mean ? d.A("wind_speed_10m") : d.A("wind_gusts_10m");
            var second = mean ? d.A("wind_gusts_10m") : d.A("wind_speed_10m");
            var wind = Has(primary) ? primary : (second ?? new double?[0]);
            double thr = s.WindThreshold > 0 ? s.WindThreshold : 60;
            double peak = -1, gpeak = -1; double? peakT = null, firstT = null, stormT = null;
            var g0 = d.A("wind_gusts_10m"); var gus = Has(g0) ? g0 : wind; var wc = d.A("weather_code");
            for (int i = 0; i < T.Length; i++)
            {
                if (T[i] < now - 3600 || T[i] > end) continue;
                double? v = i < wind.Length ? wind[i] : null;
                if (v != null) { if (v > peak) { peak = v.Value; peakT = T[i]; } if (firstT == null && v >= thr) firstT = T[i]; }
                if (i < gus.Length && gus[i] != null && gus[i] > gpeak) gpeak = gus[i].Value;
                double? c = wc != null && i < wc.Length ? wc[i] : null;
                if (stormT == null && c != null && c >= 95) stormT = T[i];
            }
            double? cc = d.C("weather_code"); if (stormT == null && cc != null && cc >= 95) stormT = now;
            int trend = 0; double? pNow = d.C("pressure_msl"); var pm = d.A("pressure_msl");
            if (pNow != null && pm != null)
            {
                int bi = -1; double bd = 1e9;
                for (int i = 0; i < T.Length; i++) { double dd = Math.Abs(T[i] - (now - 3 * 3600)); if (dd < bd && pm[i] != null) { bd = dd; bi = i; } }
                if (bi >= 0 && bd < 5400) { double diff = pNow.Value - pm[bi].Value; trend = diff >= 1.5 ? 1 : diff <= -1.5 ? -1 : 0; }
            }
            double? tmin = null; var tt = d.A("temperature_2m");
            if (tt != null)
            {
                double dayStart = Math.Floor((now + d.Off) / 86400) * 86400 - d.Off, t0 = dayStart + 86400, t1 = t0 + 10 * 3600;
                for (int i = 0; i < T.Length; i++) { var v = tt[i]; if (v != null && T[i] >= t0 && T[i] <= t1 && (tmin == null || v < tmin)) tmin = v; }
            }
            return new An { Tmin = tmin, WindAlert = s.WindOn && firstT != null, WindPeak = peak >= 0 ? peak : (double?)null, GustPeak = gpeak >= 0 ? gpeak : (double?)null, WindPeakT = peakT, WindFirstT = firstT, StormAlert = s.StormOn && stormT != null, StormT = stormT, Trend = trend };
        }
    }
}


