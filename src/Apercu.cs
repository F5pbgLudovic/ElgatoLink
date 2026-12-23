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
        public static void Editor(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var cfg = Config.Load() ?? new Config();
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var ctl = new Controller(cfg, ctx); ctl.LiveFactory = (k, c) => WeatherKey.Create(k, c);
            var f = new EditorForm(ctl); f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-3000, 0); f.Show();
            var end = DateTime.Now.AddSeconds(8); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(50); }
            var w = (WeatherKey)null;
            using (var bm = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bm, new Rectangle(0, 0, f.Width, f.Height)); bm.Save(Path.Combine(outDir, "editeur.png")); }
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
            Directory.CreateDirectory(outDir);
            var cfg = Config.Load() ?? new Config();
            var ctx = new WindowsFormsSynchronizationContext(); SynchronizationContext.SetSynchronizationContext(ctx);
            var ctl = new Controller(cfg, ctx); ctl.LiveFactory = (k, c) => WeatherKey.Create(k, c);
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



