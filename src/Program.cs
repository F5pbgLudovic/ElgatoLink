// ElgatoLink V1.00 - F5PBG 2026 - application de bureau legere pour Stream Deck XL
// Licence GNU GPL v3. Sans aucune garantie / without any warranty.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ElgatoLink
{
    static class Program
    {
        public const string Version = "V1.00";
        public static Controller Ctl; static NotifyIcon tray; static Form editor;

        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--apercu") { Application.EnableVisualStyles(); Apercu.Run(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--apercu-demo") { Application.EnableVisualStyles(); Apercu.Demo(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--apercu-editeur") { Application.EnableVisualStyles(); Apercu.Editor(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--test-obs") { Application.EnableVisualStyles(); Apercu.TestObs(args[1]); return; }
            if (args.Length >= 2 && args[0] == "--test-favicon")
            {
                string[] us = { "https://github.com", "https://www.qrz.com", "https://www.wikipedia.org", "https://f5pbg.invalid" }; var bm = new System.Drawing.Bitmap(96 * us.Length, 96);
                var end = DateTime.Now.AddSeconds(15); int got = 0;
                while (DateTime.Now < end && got < 3) { got = 0; foreach (var u in us) if (Favicon.Get(u) != null) got++; System.Threading.Thread.Sleep(300); }
                using (var g = System.Drawing.Graphics.FromImage(bm)) { g.Clear(System.Drawing.Color.Black); for (int i = 0; i < us.Length; i++) { var f = Favicon.Get(us[i]); if (f != null) g.DrawImage(f, i * 96 + 8, 8, 80, 80); } }
                bm.Save(args[1]); return;
            }
            if (args.Length >= 2 && args[0] == "--test-net")
            {
                var res = new System.Text.StringBuilder();
                var udp = new System.Net.Sockets.UdpClient(14999); var tcp = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 15000); tcp.Start();
                var hl = new System.Net.HttpListener(); hl.Prefixes.Add("http://127.0.0.1:15001/"); hl.Start();
                Actions.Run(new KeyCfg { Type = "net", Path = "udp", Exec = "127.0.0.1:14999", Text = "bonjour" });
                Actions.Run(new KeyCfg { Type = "net", Path = "tcp", Exec = "127.0.0.1:15000", Text = "ping", Enter = true });
                Actions.Run(new KeyCfg { Type = "net", Path = "http", Exec = "http://127.0.0.1:15001/x", Text = "{\"a\":1}" });
                var ep = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0); udp.Client.ReceiveTimeout = 4000;
                try { res.AppendLine("udp=" + System.Text.Encoding.UTF8.GetString(udp.Receive(ref ep))); } catch (Exception e) { res.AppendLine("udp ECHEC " + e.Message); }
                try { var c = tcp.AcceptTcpClient(); c.ReceiveTimeout = 3000; var b = new byte[100]; int n = c.GetStream().Read(b, 0, 100); res.AppendLine("tcp=" + System.Text.Encoding.UTF8.GetString(b, 0, n).Replace("\r", "<CR>").Replace("\n", "<LF>")); } catch (Exception e) { res.AppendLine("tcp ECHEC " + e.Message); }
                try { var cx = hl.GetContext(); string body = new System.IO.StreamReader(cx.Request.InputStream).ReadToEnd(); res.AppendLine("http=" + cx.Request.HttpMethod + " " + cx.Request.ContentType + " " + body); cx.Response.StatusCode = 200; cx.Response.Close(); } catch (Exception e) { res.AppendLine("http ECHEC " + e.Message); }
                System.IO.File.WriteAllText(args[1], res.ToString()); return;
            }
            if (args.Length >= 2 && args[0] == "--test-direct")
            {
                lock (ObsClient.TargetOn) ObsClient.TargetOn.Add("42");
                ObsClient.Recording = args.Length > 2; var kr = new KeyCfg { Type = "obs", Path = "record", Title = "REC", ShowTitle = true, Align = "bottom", TitleColor = "#ffffff", FontSize = 12 };
                using (var f = (ObsKey)ObsKey.Create(kr, null)) f.Frame().Save(args[1].Replace(".png", args.Length > 2 ? "-rec.png" : "-idle.png"));
                var kk = new KeyCfg { Type = "obs", Path = "target", Args = "42", Title = "Direct\nKick", ShowTitle = true, Align = "bottom", TitleColor = "#ffffff", FontSize = 12 };
                using (var f = (ObsKey)ObsKey.Create(kk, null)) f.Frame().Save(args[1]); return;
            }
            bool created;
            using (var mx = new Mutex(true, "ElgatoLink-F5PBG-single", out created))
            {
                if (!created) { MessageBox.Show("ElgatoLink est déjà lancé (icône près de l'horloge).", "ElgatoLink", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Log.W("erreur : " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.W("fatal : " + e.ExceptionObject);
                var cfg = Config.Load();
                if (cfg == null)
                {
                    cfg = TryImport();
                    if (cfg == null) { cfg = new Config(); var p = new PageCfg { Id = Guid.NewGuid().ToString(), Name = "Page 1" }; cfg.Pages.Add(p); }
                    cfg.Save();
                }
                bool wantEditor = args.Contains("--editeur") || args.Contains("--editor");
                var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
                if (cfg.Obs != null && !string.IsNullOrEmpty(cfg.Obs.Plain)) { try { cfg.Save(); } catch { } }   // chiffre un ancien mot de passe en clair
                Ctl = new Controller(cfg, ctx);
                Ctl.LiveFactory = Live.Create; ObsClient.Init(ctx);
                tray = new NotifyIcon { Icon = MakeIcon(), Text = "ElgatoLink " + Version, Visible = true };
                var menu = new ContextMenuStrip();
                menu.Items.Add("Ouvrir l'éditeur", null, (s, e) => OpenEditor());
                menu.Items.Add("Quitter", null, (s, e) => { tray.Visible = false; Application.Exit(); });
                tray.ContextMenuStrip = menu; tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenEditor(); };
                if (Process.GetProcessesByName("StreamDeck").Length > 0)
                    tray.ShowBalloonTip(8000, "ElgatoLink", "L'application Stream Deck d'Elgato est ouverte : fermez-la pour qu'ElgatoLink pilote la touche.", ToolTipIcon.Warning);
                Ctl.Start();
                FwCheck.Start(Ctl, tray, ctx);
                if (wantEditor) OpenEditor();
                Application.Run();
                ObsClient.Shutdown(); Ctl.Dispose(); tray.Dispose();
            }
        }

        static Config TryImport()
        {
            try
            {
                var l = Importer.ListProfiles(); if (l.Count == 0) return null;
                var best = l.FirstOrDefault(d => Importer.ProfileName(d) == "F5PBG") ?? l.OrderByDescending(d => Directory.GetLastWriteTime(d)).First();
                return Importer.Import(best);
            }
            catch (Exception e) { Log.W("import : " + e); return null; }
        }

        public static void OpenEditor()
        {
            if (editor != null && !editor.IsDisposed) { editor.WindowState = FormWindowState.Normal; editor.Activate(); return; }
            editor = new EditorForm(Ctl); editor.FormClosed += (s, e) => { editor = null; GC.Collect(); GC.WaitForPendingFinalizers(); };
            editor.Show();
        }

        static Icon MakeIcon()
        {
            using (var b = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(30, 60, 110)), 1, 4, 30, 24);
                    for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) g.FillRectangle(Brushes.White, 4 + c * 7, 7 + r * 7, 5, 5);
                }
                return Icon.FromHandle(b.GetHicon());
            }
        }
    }
}

