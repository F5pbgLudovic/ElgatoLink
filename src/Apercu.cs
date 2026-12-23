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
            ObsClient.TestCfg = new ObsCfg { Host = "127.0.0.1", Port = 14455, Password = "secret123" };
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





