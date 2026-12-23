// ElgatoLink V1.00 - F5PBG 2026 - mode --apercu : dessine les touches dans des PNG (essais sans le Stream Deck)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ElgatoLink
{
    static class Apercu
    {
        // essai de la liaison OBS contre un faux serveur obs-websocket 5 (aucun OBS reel touche)
        public static void TestObs(string outDir)
        {
            Directory.CreateDirectory(outDir); var log = new System.Text.StringBuilder();
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx); ObsClient.Init(ctx);
            ObsClient.TestCfg = new ObsCfg { Host = "127.0.0.1", Port = 14455, Plain = "secret123" };
            var hl = new System.Net.HttpListener(); hl.Prefixes.Add("http://127.0.0.1:14455/"); hl.Start();
            var js = new System.Web.Script.Serialization.JavaScriptSerializer();
            var th = new Thread(() =>
            {
                try
                {
                    var wc = hl.GetContext().AcceptWebSocketAsync(null).Result; var ws = wc.WebSocket; var buf = new byte[16384];
                    Func<string> rd = () => { var r = ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None).Result; return System.Text.Encoding.UTF8.GetString(buf, 0, r.Count); };
                    Action<string> wr = s => ws.SendAsync(new ArraySegment<byte>(System.Text.Encoding.UTF8.GetBytes(s)), System.Net.WebSockets.WebSocketMessageType.Text, true, CancellationToken.None).Wait();
                    string salt = "salty", chal = "chal";
                    wr("{\"op\":0,\"d\":{\"obsWebSocketVersion\":\"5.5.0\",\"rpcVersion\":1,\"authentication\":{\"challenge\":\"" + chal + "\",\"salt\":\"" + salt + "\"}}}");
                    var id = (Dictionary<string, object>)js.DeserializeObject(rd()); var d = (Dictionary<string, object>)id["d"];
                    var sha = System.Security.Cryptography.SHA256.Create();
                    string secret = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("secret123" + salt))); string exp = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(secret + chal)));
                    log.AppendLine("auth ok=" + ((string)d["authentication"] == exp) + " op=" + id["op"]);
                    wr("{\"op\":2,\"d\":{\"negotiatedRpcVersion\":1}}");
                    for (int i = 0; i < 12; i++)
                    {
                        var m = (Dictionary<string, object>)js.DeserializeObject(rd()); var dd = (Dictionary<string, object>)m["d"]; string t = (string)dd["requestType"], rid = (string)dd["requestId"]; log.AppendLine("req " + t);
                        string data = "{}";
                        if (t == "GetCurrentProgramScene") data = "{\"currentProgramSceneName\":\"Jeu\"}";
                        if (t == "GetRecordStatus") data = "{\"outputActive\":true,\"outputPaused\":false}";
                        wr("{\"op\":7,\"d\":{\"requestType\":\"" + t + "\",\"requestId\":\"" + rid + "\",\"requestStatus\":{\"result\":true,\"code\":100},\"responseData\":" + data + "}}");
                        if (t == "SetCurrentProgramScene") wr("{\"op\":5,\"d\":{\"eventType\":\"CurrentProgramSceneChanged\",\"eventIntent\":4,\"eventData\":{\"sceneName\":\"Camera\"}}}");
                    }
                }
                catch (Exception e) { log.AppendLine("serveur : " + e.Message); }
            }) { IsBackground = true }; th.Start();
            ObsClient.EnsureStarted();
            var end = DateTime.Now.AddSeconds(6); while (DateTime.Now < end && !ObsClient.Connected) { Application.DoEvents(); Thread.Sleep(50); }
            log.AppendLine("connecte=" + ObsClient.Connected + " erreur=" + ObsClient.LastError);
            end = DateTime.Now.AddSeconds(2); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
            log.AppendLine("scene=" + ObsClient.Scene + " rec=" + ObsClient.Recording);
            ObsClient.Do(new KeyCfg { Type = "obs", Path = "scene", Args = "Camera" });
            end = DateTime.Now.AddSeconds(2); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
            log.AppendLine("apres commande scene=" + ObsClient.Scene);
            File.WriteAllText(Path.Combine(outDir, "obs.txt"), log.ToString());
            ObsClient.Shutdown(); hl.Stop();
        }


        // page d'exemple fictive pour les captures du README : docs\demo-*.png (jamais la vraie config)
        public static void Demo(string outDir)
        {
            Config.NoSave = true; Directory.CreateDirectory(outDir);
            Func<string, string, string, KeyCfg> obs = (cmd, arg, title) => new KeyCfg { Type = "obs", Path = cmd, Args = arg, Title = title };
            var cfg = new Config(); cfg.Obs = new ObsCfg();
            var pg = new PageCfg { Id = "demo1", Name = "Direct" }; var K = pg.Keys; int n = 0;
            foreach (var m in new[] { "Micro", "Bureau", "Musique", "Jeu", "Invités" }) K[n++] = obs("mute", m, m);
            K[5] = obs("savereplay", "", "Sauver\nreplay"); K[6] = obs("transition", "", "Transition"); K[7] = obs("replay", "", "Replay");
            K[8] = obs("record", "", "REC"); K[9] = obs("stream", "", "Direct\nTwitch"); K[10] = obs("target", "yt", "Direct\nYouTube"); K[11] = obs("target", "kick", "Direct\nKick"); K[12] = obs("target", "fb", "Direct\nFacebook"); K[13] = obs("vcam", "", "Caméra\nvirtuelle");
            int j = 14; foreach (var sc in new[] { "Caméra", "Jeu", "Écran", "Tablette", "Web", "Pause", "Intro", "Fin", "Écran + cam", "Cinéma" }) K[j++] = obs("scene", sc, sc);
            K[26] = new KeyCfg { Type = "weather", Title = "", Weather = new WeatherCfg { Set = true, Lat = 48.85, Lon = 2.35, Place = "Exemple" } };
            K[24] = new KeyCfg { Type = "prev", Title = "" }; K[31] = new KeyCfg { Type = "next", Title = "" };
            K[25] = new KeyCfg { Type = "hotkey", Title = "Emotes", Hotkeys = new List<Hotkey> { new Hotkey { Ctrl = true, Vk = 0x45 } } };
            var p2 = new PageCfg { Id = "demo2", Name = "Bureau" }; var L = p2.Keys;
            L[0] = new KeyCfg { Type = "app", Title = "Explorateur", Exec = @"C:\Windows\explorer.exe" }; L[1] = new KeyCfg { Type = "app", Title = "Paint", Exec = @"C:\Windows\System32\mspaint.exe" }; L[2] = new KeyCfg { Type = "app", Title = "Registre", Exec = @"C:\Windows\regedit.exe" };
            L[3] = new KeyCfg { Type = "open", Title = "Documents", Path = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
            L[4] = new KeyCfg { Type = "website", Title = "GitHub", Path = "https://github.com" };
            L[5] = new KeyCfg { Type = "text", Title = "Texte", Text = "Bonjour !" }; L[6] = new KeyCfg { Type = "net", Title = "Réseau", Path = "http", Exec = "http://192.168.1.10/on" };
            L[8] = new KeyCfg { Type = "media", Title = "", Idx = 0 }; L[9] = new KeyCfg { Type = "media", Title = "", Idx = 1 }; L[10] = new KeyCfg { Type = "media", Title = "", Idx = 2 }; L[11] = new KeyCfg { Type = "media", Title = "", Idx = 4 }; L[12] = new KeyCfg { Type = "media", Title = "", Idx = 6 }; L[13] = new KeyCfg { Type = "media", Title = "", Idx = 5 };
            L[16] = new KeyCfg { Type = "brightness", Title = "Luminosité +", Idx = 0 }; L[17] = new KeyCfg { Type = "brightness", Title = "Luminosité -", Idx = 1 }; L[18] = new KeyCfg { Type = "sleep", Title = "Veille" }; L[19] = new KeyCfg { Type = "folder", Title = "Dossier", Target = "" };
            L[24] = new KeyCfg { Type = "prev", Title = "" }; L[31] = new KeyCfg { Type = "next", Title = "" };
            cfg.Pages.Add(pg); cfg.Pages.Add(p2);
            ObsClient.TestCfg = new ObsCfg { Host = "127.0.0.1", Port = 1 };
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var ctl = new Controller(cfg, ctx); ctl.LiveFactory = Live.Create;
            Thread.Sleep(1500); Application.DoEvents();
            ObsClient.Streaming = true; ObsClient.Recording = true; ObsClient.Scene = "Jeu"; lock (ObsClient.TargetOn) ObsClient.TargetOn.Add("yt");
            int q = 0;
            var wl = (WeatherKey)ctl.Preview2(pg.Keys[26]); var wend = DateTime.Now.AddSeconds(20);
            while (DateTime.Now < wend && !wl.HasData) { Application.DoEvents(); Thread.Sleep(100); }
            foreach (var p in cfg.Pages)
            {
                q++;
                using (var m = new Bitmap(Deck.Cols * 100, Deck.Rows * 100)) using (var g = Graphics.FromImage(m))
                {
                    g.Clear(Color.FromArgb(40, 40, 40));
                    for (int i = 0; i < Deck.Keys; i++)
                    {
                        var k = p.Keys[i]; if (k == null) { using (var br = new SolidBrush(Color.Black)) g.FillRectangle(br, (i % Deck.Cols) * 100 + 2, (i / Deck.Cols) * 100 + 2, 96, 96); continue; }
                        using (var b = ctl.Preview(k)) g.DrawImage(b, (i % Deck.Cols) * 100 + 2, (i / Deck.Cols) * 100 + 2, 96, 96);
                    }
                    m.Save(Path.Combine(outDir, "demo-page" + q + ".png"));
                }
            }
            var f = new EditorForm(ctl); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-3000, 0); f.Show();
            var end = DateTime.Now.AddSeconds(3); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
            using (var bm = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bm, new Rectangle(0, 0, f.Width, f.Height)); bm.Save(Path.Combine(outDir, "demo-editeur.png")); }
            f.Close(); ctl.Dispose();
        }

        public static void Editor(string outDir)
        {
            Config.NoSave = true;
            Directory.CreateDirectory(outDir);
            var cfg = Config.Load() ?? new Config();
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var ctl = new Controller(cfg, ctx); ctl.LiveFactory = Live.Create;
            var f = new EditorForm(ctl); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-3000, 0); f.Show();
            var end = DateTime.Now.AddSeconds(8); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
            var w = (WeatherKey)null;
            using (var bm = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bm, new Rectangle(0, 0, f.Width, f.Height)); bm.Save(Path.Combine(outDir, "editeur.png")); }
            try
            {
                var T = typeof(EditorForm); var fl = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                Func<string> snap = () => js.Serialize(cfg.Pages); string before = snap();
                T.GetMethod("Assign", fl).Invoke(f, new object[] { 11, "text" }); string after = snap();
                T.GetMethod("Undo", fl).Invoke(f, null); string undone = snap();
                T.GetMethod("Redo", fl).Invoke(f, null); string redone = snap();
                File.WriteAllText(Path.Combine(outDir, "undo.txt"), "assign modifie=" + (before != after) + " undo restaure=" + (undone == before) + " redo refait=" + (redone == after));
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(outDir, "undo.txt"), "ERREUR " + (ex.InnerException ?? ex)); }
            f.Close();
            KeyCfg wk = null; foreach (var p in cfg.Pages) foreach (var k in p.Keys) if (k != null && k.Type == "weather" && wk == null) wk = k;
            if (wk != null)
            {
                var wf = new WeatherSettingsForm(wk.Weather, () => { }); wf.StartPosition = FormStartPosition.Manual; wf.Location = new Point(-3000, 0); wf.Show();
                end = DateTime.Now.AddSeconds(2); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
                using (var bm = new Bitmap(wf.Width, wf.Height)) { wf.DrawToBitmap(bm, new Rectangle(0, 0, wf.Width, wf.Height)); bm.Save(Path.Combine(outDir, "reglages-meteo.png")); }
                wf.Close();
            }
            ctl.Dispose();
        }

        public static void Run(string outDir)
        {
            Config.NoSave = true;
            Directory.CreateDirectory(outDir);
            var cfg = Config.Load() ?? new Config();
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var ctl = new Controller(cfg, ctx); ctl.LiveFactory = Live.Create;
            int n = 0;
            foreach (var p in cfg.Pages)
            {
                n++;
                using (var m = new Bitmap(Deck.Cols * 100, Deck.Rows * 100))
                using (var g = Graphics.FromImage(m))
                {
                    g.Clear(Color.FromArgb(40, 40, 40));
                    for (int i = 0; i < Deck.Keys; i++)
                    {
                        var k = p.Keys[i];
                        using (var b = ctl.Preview(k)) g.DrawImage(b, (i % Deck.Cols) * 100 + 2, (i / Deck.Cols) * 100 + 2, 96, 96);
                    }
                    m.Save(Path.Combine(outDir, "page" + n + (p.Folder ? "-dossier" : "") + ".png"));
                }
            }
            // ecrans meteo
            KeyCfg wk = null; foreach (var p in cfg.Pages) foreach (var k in p.Keys) if (k != null && k.Type == "weather" && wk == null) wk = k;
            if (wk != null)
            {
                var live = (WeatherKey)ctl.Preview2(wk);
                var end = DateTime.Now.AddSeconds(15);
                while (DateTime.Now < end && !live.HasData) { Application.DoEvents(); Thread.Sleep(100); }
                using (var m = new Bitmap(7 * 148, 148 * 2))
                using (var g = Graphics.FromImage(m))
                {
                    g.Clear(Color.FromArgb(40, 40, 40));
                    int x = 0;
                    foreach (var v in new[] { "main", "alerts", "gust", "hours", "tomorrow", "pressure", "rain" })
                    {
                        live.ForceView(v); using (var b = live.Frame()) g.DrawImage(b, x * 148 + 2, 2, 144, 144); x++;
                    }
                    int y = 0;
                    foreach (var c in new[] { new[] { true, false }, new[] { false, true }, new[] { true, true } })
                    {
                        live.SimAlert(c[0], c[1]);
                        live.ForceView("main"); live.ForceFlash(true);
                        using (var b = live.Frame()) g.DrawImage(b, 2 + y * 148, 150, 144, 144);
                        live.ForceFlash(false);
                        using (var b = live.Frame()) g.DrawImage(b, 2 + y * 148 + 3 * 148, 150, 144, 144);
                        y++;
                    }
                    live.ForceView("alerts"); using (var b = live.Frame()) g.DrawImage(b, 2 + 6 * 148, 150, 144, 144);
                    m.Save(Path.Combine(outDir, "meteo.png"));
                }
            }
            ctl.Dispose();
        }
    }
}





