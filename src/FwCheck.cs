using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace ElgatoLink
{
    // Verification du micrologiciel : Elgato livre les micrologiciels DANS son application (aucun point d'acces public pour la version du micrologiciel).
    // Une nouvelle version de l'application Elgato signifie donc souvent un nouveau micrologiciel : on previent l'utilisateur.
    static class FwCheck
    {
        const string Url = "https://gc-updates.elgato.com/windows/sd-update/final/app-version-check.json.php";
        const string ElgatoExe = @"C:\Program Files\Elgato\StreamDeck\StreamDeck.exe";
        public static string Latest = "", Known = "";
        static NotifyIcon tray; static Controller ctl; static SynchronizationContext ui;

        public static void Start(Controller c, NotifyIcon ni, SynchronizationContext ctx)
        {
            ctl = c; tray = ni; ui = ctx;
            var t = new Thread(Loop) { IsBackground = true, Name = "FwCheck" }; t.Start();
        }

        static void Loop()
        {
            Thread.Sleep(30000);   // laisser le poste finir de demarrer (reseau, USB)
            while (true)
            {
                int wait = 24 * 3600 * 1000;
                try { if (!Check()) wait = 5 * 60 * 1000; } catch (Exception e) { Log.W("Verification micrologiciel : " + e.Message); wait = 5 * 60 * 1000; }
                Thread.Sleep(wait);
            }
        }

        static Version Parse(string s) { Version v; return Version.TryParse(s ?? "", out v) ? v : null; }

        static bool Check()
        {
            var rq = (HttpWebRequest)WebRequest.Create(Url); rq.UserAgent = "ElgatoLink"; rq.Timeout = 15000;
            string json; using (var rs = rq.GetResponse()) using (var sr = new StreamReader(rs.GetResponseStream())) json = sr.ReadToEnd();
            var o = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(json) as System.Collections.Generic.Dictionary<string, object>;
            var man = o != null && o.ContainsKey("Manual") ? o["Manual"] as System.Collections.Generic.Dictionary<string, object> : null;
            string lat = man != null && man.ContainsKey("Version") ? man["Version"] as string : null;
            var vl = Parse(lat); if (vl == null) return false;
            Latest = lat;
            // version connue = la plus haute entre l'application Elgato installee et la derniere version deja signalee
            Version known = null;
            try { if (File.Exists(ElgatoExe)) known = Parse(FileVersionInfo.GetVersionInfo(ElgatoExe).FileVersion); } catch { }
            var seen = Parse(ctl.Cfg.FwAppSeen); if (seen != null && (known == null || seen > known)) known = seen;
            Known = known == null ? "" : known.ToString();
            if (known == null) { ctl.Cfg.FwAppSeen = lat; try { ctl.Cfg.Save(); } catch { } Log.W("Verification micrologiciel : version de reference " + lat); return true; }
            if (vl > known)
            {
                string fw = ctl.Deck.Connected && !string.IsNullOrEmpty(ctl.Deck.Firmware) ? ctl.Deck.Firmware : "inconnu";
                Log.W("Nouvelle application Elgato " + lat + " (reference " + known + "), micrologiciel du Stream Deck : " + fw);
                ctl.Cfg.FwAppSeen = lat; try { ctl.Cfg.Save(); } catch { }
                string msg = "Elgato a publié la version " + lat + " de son application (vous aviez " + known + "). Elle embarque les mises à jour du micrologiciel : le vôtre est " + fw + ". Vérifiez dans ElgatoLink > Version du Stream Deck.";
                ui.Post(_ => { tray.BalloonTipClicked += Open; tray.ShowBalloonTip(15000, "Stream Deck : mise à jour possible", msg, ToolTipIcon.Info); }, null);
            }
            else Log.W("Verification micrologiciel : a jour (application Elgato " + lat + ", micrologiciel " + ctl.Deck.Firmware + ")");
            return true;
        }

        static void Open(object s, EventArgs e)
        {
            tray.BalloonTipClicked -= Open;
            try { Process.Start(new ProcessStartInfo("https://www.elgato.com/fr/fr/s/downloads") { UseShellExecute = true }); } catch { }
        }
    }
}
