using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace ElgatoLink
{
    // Icone des touches "site web" : telechargee une fois directement depuis le site (aucun service tiers), gardee dans %APPDATA%\ElgatoLink\favicons
    static class Favicon
    {
        public static Action Ready;
        static readonly Dictionary<string, Bitmap> mem = new Dictionary<string, Bitmap>();
        static readonly HashSet<string> busy = new HashSet<string>();
        static string DirPath { get { return Path.Combine(Config.Dir, "favicons"); } }

        static string Host(string url)
        {
            Uri u; if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return null;
            return u.Host.ToLowerInvariant();
        }

        public static void Forget() { lock (mem) mem.Clear(); }

        public static Bitmap Get(string url)
        {
            string h = Host(url); if (h == null) return null;
            lock (mem)
            {
                Bitmap b; if (mem.TryGetValue(h, out b)) return b;
                string f = Path.Combine(DirPath, h + ".png");
                if (File.Exists(f)) { try { using (var fs = File.OpenRead(f)) using (var im = Image.FromStream(fs)) b = new Bitmap(im); } catch { b = null; } mem[h] = b; return b; }
                if (busy.Contains(h) || File.Exists(f + ".none")) return null;
                busy.Add(h);
            }
            var u0 = url; ThreadPool.QueueUserWorkItem(_ => Download(u0, h));
            return null;
        }

        static void Download(string url, string h)
        {
            Bitmap res = null;
            try
            {
                var uri = new Uri(url); var cand = new List<string>();
                try
                {
                    string html = Fetch(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/")) as string;
                    if (html != null)
                        foreach (Match m in Regex.Matches(html, "<link[^>]+>", RegexOptions.IgnoreCase))
                        {
                            string tag = m.Value; var rel = Regex.Match(tag, "rel\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.IgnoreCase); var hr = Regex.Match(tag, "href\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.IgnoreCase);
                            if (!rel.Success || !hr.Success || !rel.Groups[1].Value.ToLowerInvariant().Contains("icon")) continue;
                            Uri full; if (!Uri.TryCreate(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/"), hr.Groups[1].Value, out full)) continue;
                            if (rel.Groups[1].Value.ToLowerInvariant().Contains("apple")) cand.Insert(0, full.ToString()); else cand.Add(full.ToString());
                        }
                }
                catch { }
                cand.Add(uri.GetLeftPart(UriPartial.Authority) + "/favicon.ico");
                foreach (var c in cand)
                {
                    try { var data = Fetch(new Uri(c)) as byte[]; if (data == null) { Log.W("favicon " + h + " " + c + " : pas une image"); continue; } res = Decode(data); if (res != null) break; Log.W("favicon " + h + " " + c + " : format illisible"); } catch (Exception e2) { Log.W("favicon " + h + " " + c + " : " + e2.Message); }
                }
            }
            catch (Exception e) { Log.W("favicon " + h + " : " + e.Message); }
            try
            {
                Directory.CreateDirectory(DirPath); string f = Path.Combine(DirPath, h + ".png");
                if (res != null) res.Save(f, System.Drawing.Imaging.ImageFormat.Png); else File.WriteAllText(f + ".none", DateTime.Now.ToString("s"));
            }
            catch { }
            lock (mem) { busy.Remove(h); if (res != null) mem[h] = res; }
            var r = Ready; if (r != null && res != null) r();
        }

        static Bitmap Decode(byte[] d)
        {
            try { using (var ms = new MemoryStream(d)) using (var im = Image.FromStream(ms)) { if (im.Width >= 16) return new Bitmap(im); } } catch { }
            try { using (var ms = new MemoryStream(d)) using (var ic = new Icon(ms, 256, 256)) return ic.ToBitmap(); } catch { }
            return null;
        }

        // renvoie du texte (page HTML) ou des octets (image) selon le type
        static object Fetch(Uri u)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)(3072 | 768);
            var rq = (HttpWebRequest)WebRequest.Create(u); rq.UserAgent = "Mozilla/5.0 ElgatoLink"; rq.Timeout = 10000; rq.AllowAutoRedirect = true;
            using (var rs = (HttpWebResponse)rq.GetResponse())
            using (var st = rs.GetResponseStream())
            {
                var ms = new MemoryStream(); var buf = new byte[8192]; int n; while ((n = st.Read(buf, 0, buf.Length)) > 0 && ms.Length < 2000000) ms.Write(buf, 0, n);
                if ((rs.ContentType ?? "").ToLowerInvariant().Contains("html")) return System.Text.Encoding.UTF8.GetString(ms.ToArray());
                return ms.ToArray();
            }
        }
    }
}
