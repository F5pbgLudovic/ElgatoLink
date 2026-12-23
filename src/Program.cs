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
                Ctl = new Controller(cfg, ctx);
                Ctl.LiveFactory = Live.Create; ObsClient.Init(ctx);
                tray = new NotifyIcon { Icon = MakeIcon(), Text = "ElgatoLink " + Version, Visible = true };
                var menu = new ContextMenuStrip();
                menu.Items.Add("Ouvrir l'éditeur", null, (s, e) => OpenEditor());
                menu.Items.Add("Quitter", null, (s, e) => { tray.Visible = false; Application.Exit(); });
                tray.ContextMenuStrip = menu; tray.DoubleClick += (s, e) => OpenEditor();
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

