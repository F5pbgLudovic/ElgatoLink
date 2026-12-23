// ElgatoLink V1.00 - F5PBG 2026 - touche OBS Studio : symbole + etat en direct (REC, LIVE, scene active, muet...)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ElgatoLink
{
    static class Live
    {
        public static ILiveKey Create(KeyCfg k, Controller c) { return k.Type == "obs" ? ObsKey.Create(k, c) : WeatherKey.Create(k, c); }
    }

    class ObsKey : ILiveKey
    {
        public static readonly string[][] Commands = {
            new[]{"scene","Changer de scène","Scène"}, new[]{"record","Enregistrement : démarrer / arrêter","REC"}, new[]{"recordpause","Enregistrement : pause / reprise","Pause"},
            new[]{"stream","Direct : démarrer / arrêter","Direct"}, new[]{"vcam","Caméra virtuelle : marche / arrêt","Caméra\nvirtuelle"}, new[]{"replay","Tampon de relecture : marche / arrêt","Replay"},
            new[]{"savereplay","Sauver la relecture","Sauver\nreplay"}, new[]{"mute","Couper / rétablir une source audio","Muet"}, new[]{"sceneitem","Afficher / masquer une source d'une scène","Source"},
            new[]{"transition","Mode studio : lancer la transition","Transition"}, new[]{"hotkey","Raccourci OBS (par son nom)","Raccourci\nOBS"}, new[]{"target","Cible OBSLink (YouTube, Kick, Facebook…) : démarrer / arrêter","Direct"} };

        readonly KeyCfg key; readonly Controller ctl; bool dead;
        public static ILiveKey Create(KeyCfg k, Controller c) { return new ObsKey(k, c); }

        ObsKey(KeyCfg k, Controller c) { key = k; ctl = c; ObsClient.EnsureStarted(); ObsClient.Changed += OnChanged; Query();
            if (k.Path == "record") blinkTimer = new System.Threading.Timer(_ => { if (!dead && ObsClient.Recording && !ObsClient.RecPaused && ctl != null) ctl.Invalidate(key); }, null, 500, 500); }
        System.Threading.Timer blinkTimer;
        public void Dispose() { dead = true; if (blinkTimer != null) blinkTimer.Dispose(); ObsClient.Changed -= OnChanged; }

        bool queried;
        void OnChanged() { if (dead) return; if (!ObsClient.Connected) queried = false; else if (!queried) { queried = true; Query(); } ctl.Invalidate(key); }
        void Query()
        {
            if (!ObsClient.Connected) return;
            if (key.Path == "mute") ObsClient.QueryMute(key.Args);
            else if (key.Path == "sceneitem") ObsClient.QueryItem(key.Args);
        }
        public void KeyUp(long heldMs)
        {
            if (key.Path == "target") { bool on; lock (ObsClient.TargetOn) on = ObsClient.TargetOn.Contains(key.Args ?? ""); ObsClient.Target(key.Args, heldMs > 800 ? false : !on); return; }   // appui long = arreter dans tous les cas
            Log.W("OBS touche : " + key.Path + " " + key.Args + " connecte=" + ObsClient.Connected);
            ObsClient.Do(key);
            if (key.Path == "mute" || key.Path == "sceneitem") System.Threading.ThreadPool.QueueUserWorkItem(_ => { System.Threading.Thread.Sleep(300); ctl.Post(Query); });
        }

        static readonly Color Green = Color.FromArgb(74, 222, 128), Red = Color.FromArgb(255, 59, 48), Orange = Color.FromArgb(255, 165, 0);

        public Bitmap Frame()
        {
            return KeyRender.Hd(g =>
            {
                g.Clear(Color.FromArgb(24, 26, 32)); Plate(g, Tint(key.Path, Kind(key.Path, key.Args + " " + key.Title)));
                var im = KeyRender.UserImage(key.Image);
                if (im != null) g.DrawImage(im, 0, 0, Deck.Px, Deck.Px);
                bool on = false, alert = false, dim = false, warn = false, muted = false; string tag = null;
                switch (key.Path)
                {
                    case "scene": on = ObsClient.Connected && ObsClient.Scene == key.Args; break;
                    case "record": alert = ObsClient.Recording && !ObsClient.RecPaused; warn = ObsClient.Recording && ObsClient.RecPaused; tag = warn ? "PAUSE" : null; break;
                    case "recordpause": warn = ObsClient.RecPaused; break;
                    case "target": { lock (ObsClient.TargetOn) alert = ObsClient.TargetOn.Contains(key.Args ?? ""); tag = alert ? "LIVE" : null; break; }
                    case "stream": alert = ObsClient.Streaming; tag = alert ? "LIVE" : null; break;
                    case "vcam": on = ObsClient.VCam; break;
                    case "replay": on = ObsClient.Replay; break;
                    case "mute": { bool m; lock (ObsClient.Muted) muted = ObsClient.Muted.TryGetValue(key.Args ?? "", out m) && m; alert = muted; break; }
                    case "sceneitem": { bool v; lock (ObsClient.ItemOn) dim = ObsClient.ItemOn.TryGetValue(key.Args ?? "", out v) && !v; on = !dim && ObsClient.Connected; break; }
                }
                bool direct = key.Path == "stream" || key.Path == "target", rec = key.Path == "record";
                if (rec && im == null) g.Clear(Color.Black);   // REC : fond noir, bouton gris au repos, rouge clignotant en enregistrement
                if (direct && im == null) g.Clear(alert ? Color.FromArgb(238, 16, 16) : Color.Black);   // direct en cours : fond rouge vif, sinon noir
                if (im == null)
                {
                    var sv = g.Save();
                    if ((key.Title ?? "").Contains("\n") && key.ShowTitle) { g.TranslateTransform(48, 27); g.ScaleTransform(0.7f, 0.7f); g.TranslateTransform(-48, -36); }   // titre sur 2 lignes : dessin plus petit
                    Symbol(g, key.Path, (key.Args ?? "") + " " + (key.Title ?? ""), alert || warn || on, muted, dim);
                    g.Restore(sv);
                }
                if (!string.IsNullOrEmpty(key.Title) && key.ShowTitle) KeyRender.DrawTitle(g, key);
                if (dim) using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, 0, 0, Deck.Px, Deck.Px);
                Color? border = direct || rec ? (Color?)null : alert ? Red : warn ? Orange : on ? Green : (Color?)null;
                if (border != null) using (var p = new Pen(border.Value, 5)) g.DrawRectangle(p, 2, 2, Deck.Px - 5, Deck.Px - 5);
                if (tag != null) using (var f = new Font("Segoe UI", direct ? 10 : 12, FontStyle.Bold, GraphicsUnit.Pixel)) { g.FillRectangle(direct ? Brushes.White : new SolidBrush(alert ? Red : Orange), direct ? 4 : 8, direct ? 4 : 8, direct ? 32 : 44, direct ? 14 : 17); g.DrawString(tag, f, direct ? new SolidBrush(Color.FromArgb(200, 0, 0)) : Brushes.White, direct ? 6 : 11, direct ? 5 : 9); }
                if (!ObsClient.Connected) using (var b = new SolidBrush(Color.FromArgb(150, 150, 150))) g.FillEllipse(b, Deck.Px - 14, 6, 8, 8);
            });
        }

        // categorie d'icone d'apres la commande et le nom (scene / source)
        static string Kind(string cmd, string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (cmd == "mute") return (n.Contains("micro") || n.Contains("mic")) ? "mic" : (n.Contains("bureau") || n.Contains("vlc") || n.Contains("son") || n.Contains("ft2000") || n.Contains("ic7000")) ? "speaker" : "radio";
            if (cmd == "stream" || cmd == "target") { if (n.Contains("twitch")) return "twitch"; if (n.Contains("youtube")) return "yt"; if (n.Contains("kick")) return "kick"; if (n.Contains("facebook")) return "fb"; return cmd == "target" ? "stream" : cmd; }
            if (cmd != "scene") return cmd;
            if (n.Contains("cam") || n.Contains("akaso") || n.Contains("video ftdx")) return "camera";
            if (n.Contains("montage") || n.Contains("tiktok") || n.Contains("9/16")) return "film";
            if (n.Contains("ecran") || n.Contains("écran")) return "monitor";
            if (n.Contains("firefox") || n.Contains("web")) return "globe";
            if (n.Contains("tablette")) return "tablet";
            if (n.Contains("ft8") || n.Contains("sstv") || n.Contains("dmr") || n.Contains("dv") || n.Contains("sdr")) return "radio";
            if (n.Contains("exam") || n.Contains("cours")) return "book";
            return "scene";
        }

        static Color Tint(string cmd, string kind)
        {
            switch (cmd)
            {
                case "record": case "recordpause": return Color.FromArgb(120, 28, 34);
                case "stream": return Color.FromArgb(88, 50, 140);
                case "vcam": return Color.FromArgb(18, 96, 112);
                case "replay": case "savereplay": return Color.FromArgb(128, 84, 12);
                case "mute": return Color.FromArgb(24, 70, 130);
                case "transition": return Color.FromArgb(24, 100, 62);
                case "sceneitem": return Color.FromArgb(70, 70, 80);
            }
            switch (kind) { case "twitch": return Color.FromArgb(100, 65, 165); case "yt": return Color.FromArgb(170, 24, 24); case "kick": return Color.FromArgb(40, 120, 30); case "fb": return Color.FromArgb(24, 100, 210); case "camera": return Color.FromArgb(110, 50, 70); case "film": return Color.FromArgb(120, 70, 30); case "monitor": return Color.FromArgb(30, 78, 120); case "globe": return Color.FromArgb(24, 100, 100); case "radio": return Color.FromArgb(70, 60, 130); case "book": case "tablet": return Color.FromArgb(60, 90, 50); }
            return Color.FromArgb(50, 58, 80);
        }

        static void Plate(Graphics g, Color c)
        {
            var r = new Rectangle(0, 0, Deck.Px, Deck.Px);
            using (var br = new LinearGradientBrush(r, Color.FromArgb(Math.Min(255, c.R + 40), Math.Min(255, c.G + 40), Math.Min(255, c.B + 40)), Color.FromArgb(c.R / 2, c.G / 2, c.B / 2), 90f)) g.FillRectangle(br, r);
        }

        static void Symbol(Graphics g, string cmd, string name, bool active, bool muted, bool dim)
        {
            string kind = Kind(cmd, name);
            var white = Color.FromArgb(245, 245, 245);
            var pen = new Pen(white, 4.5f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            var wb = new SolidBrush(white);
            float cx = 48, cy = 36;
            string icon = null;
            switch (kind)
            {
                case "recordpause": icon = "pause"; break; case "stream": icon = "radio"; break; case "vcam": icon = "webcam"; break; case "replay": icon = "history"; break;
                case "savereplay": icon = "download"; break; case "transition": icon = "blend"; break; case "mic": icon = muted ? "mic-off-r" : "mic"; break;
                case "speaker": icon = muted ? "volume-x-r" : "volume-2"; break; case "radio": icon = muted ? "volume-x-r" : "radio-tower"; break; case "camera": icon = "video"; break; case "film": icon = "clapperboard"; break;
                case "monitor": icon = "monitor"; break; case "globe": icon = "globe"; break; case "tablet": icon = "tablet"; break; case "book": icon = "book-open"; break;
                case "sceneitem": icon = dim ? "eye-off" : "eye"; break; case "scene": icon = "layout-dashboard"; break; case "hotkey": icon = "keyboard"; break;
            }
            if (icon != null && KeyRender.Pic(g, "ic-" + icon + (icon.EndsWith("-r") ? "" : "-w") + ".png", cx, cy, 58)) { pen.Dispose(); return; }
            switch (kind)
            {
                case "record":
                    {
                        Color fill = !active ? Color.FromArgb(128, 128, 134) : ObsClient.RecPaused ? Color.FromArgb(255, 165, 0) : ((Environment.TickCount / 500) % 2 == 0 ? Color.FromArgb(255, 30, 30) : Color.FromArgb(110, 8, 8));
                        g.FillEllipse(new SolidBrush(fill), cx - 22, cy - 22, 44, 44); g.DrawEllipse(pen, cx - 26, cy - 26, 52, 52); break;
                    }
                case "recordpause": g.FillRectangle(wb, cx - 17, cy - 21, 12, 42); g.FillRectangle(wb, cx + 5, cy - 21, 12, 42); break;
                case "twitch": case "yt": case "kick": case "fb": Logo(g, kind, active); break;
                case "stream": g.DrawArc(pen, cx - 28, cy - 28, 56, 56, -50, 100); g.DrawArc(pen, cx - 28, cy - 28, 56, 56, 130, 100); g.DrawArc(pen, cx - 16, cy - 16, 32, 32, -50, 100); g.DrawArc(pen, cx - 16, cy - 16, 32, 32, 130, 100); g.FillEllipse(wb, cx - 6, cy - 6, 12, 12); break;
                case "vcam": g.DrawRectangle(pen, cx - 26, cy - 15, 38, 30); g.FillPolygon(wb, new[] { new PointF(cx + 15, cy), new PointF(cx + 28, cy - 11), new PointF(cx + 28, cy + 11) }); g.DrawLine(pen, cx - 8, cy + 22, cx + 6, cy + 22); break;
                case "replay": g.DrawArc(pen, cx - 22, cy - 22, 44, 44, -60, 290); g.FillPolygon(wb, new[] { new PointF(cx + 10, cy - 31), new PointF(cx + 25, cy - 15), new PointF(cx + 4, cy - 13) }); g.FillPolygon(wb, new[] { new PointF(cx - 6, cy - 9), new PointF(cx - 6, cy + 9), new PointF(cx + 9, cy) }); break;
                case "savereplay": g.DrawLine(pen, cx, cy - 24, cx, cy + 6); g.DrawLine(pen, cx - 13, cy - 7, cx, cy + 6); g.DrawLine(pen, cx + 13, cy - 7, cx, cy + 6); g.DrawLine(pen, cx - 24, cy + 18, cx - 24, cy + 24); g.DrawLine(pen, cx - 24, cy + 24, cx + 24, cy + 24); g.DrawLine(pen, cx + 24, cy + 24, cx + 24, cy + 18); break;
                case "transition": g.DrawRectangle(pen, cx - 28, cy - 20, 30, 30); g.FillRectangle(new SolidBrush(Color.FromArgb(200, 255, 255, 255)), cx - 6, cy - 8, 30, 30); g.DrawRectangle(pen, cx - 6, cy - 8, 30, 30); break;
                case "mic":
                    using (var gp = new GraphicsPath()) { gp.AddArc(cx - 10, cy - 26, 20, 20, 180, 180); gp.AddLine(cx + 10, cy - 16, cx + 10, cy + 2); gp.AddArc(cx - 10, cy - 8, 20, 20, 0, 180); gp.CloseFigure(); g.FillPath(muted ? new SolidBrush(Color.FromArgb(255, 90, 80)) : wb, gp); }
                    g.DrawArc(pen, cx - 18, cy - 14, 36, 34, 0, 180); g.DrawLine(pen, cx, cy + 20, cx, cy + 28); g.DrawLine(pen, cx - 9, cy + 28, cx + 9, cy + 28); Cross(g, muted); break;
                case "speaker":
                    g.FillPolygon(muted ? new SolidBrush(Color.FromArgb(255, 90, 80)) : wb, new[] { new PointF(cx - 26, cy - 9), new PointF(cx - 12, cy - 9), new PointF(cx + 5, cy - 24), new PointF(cx + 5, cy + 24), new PointF(cx - 12, cy + 9), new PointF(cx - 26, cy + 9) });
                    if (!muted) { g.DrawArc(pen, cx - 6, cy - 12, 24, 24, -50, 100); g.DrawArc(pen, cx - 6, cy - 22, 44, 44, -50, 100); } Cross(g, muted); break;
                case "radio":
                    g.DrawLine(pen, cx - 6, cy + 24, cx, cy - 10); g.DrawLine(pen, cx + 6, cy + 24, cx, cy - 10); g.DrawLine(pen, cx - 4, cy + 12, cx + 4, cy + 12); g.FillEllipse(wb, cx - 5, cy - 16, 10, 10);
                    g.DrawArc(pen, cx - 16, cy - 27, 32, 32, 215, 110); g.DrawArc(pen, cx - 26, cy - 37, 52, 52, 215, 110); if (cmd == "mute") Cross(g, muted); break;
                case "camera": g.DrawRectangle(pen, cx - 26, cy - 12, 52, 34); g.DrawRectangle(pen, cx - 10, cy - 20, 20, 8); g.DrawEllipse(pen, cx - 11, cy - 3, 22, 22); g.FillEllipse(wb, cx - 4, cy + 4, 8, 8); break;
                case "film": g.DrawRectangle(pen, cx - 26, cy - 16, 52, 38); for (int i = 0; i < 4; i++) { g.FillRectangle(wb, cx - 26 + i * 14, cy - 16, 8, 8); g.FillRectangle(wb, cx - 26 + i * 14, cy + 14, 8, 8); } g.FillPolygon(wb, new[] { new PointF(cx - 6, cy - 4), new PointF(cx - 6, cy + 12), new PointF(cx + 9, cy + 4) }); break;
                case "monitor": g.DrawRectangle(pen, cx - 28, cy - 22, 56, 36); g.DrawLine(pen, cx, cy + 14, cx, cy + 24); g.DrawLine(pen, cx - 14, cy + 24, cx + 14, cy + 24); break;
                case "globe": g.DrawEllipse(pen, cx - 24, cy - 24, 48, 48); g.DrawEllipse(pen, cx - 10, cy - 24, 20, 48); g.DrawLine(pen, cx - 24, cy, cx + 24, cy); g.DrawArc(pen, cx - 24, cy - 14, 48, 28, 0, 180); break;
                case "tablet": g.DrawRectangle(pen, cx - 18, cy - 26, 36, 52); g.FillEllipse(wb, cx - 3, cy + 17, 6, 6); break;
                case "book": g.DrawRectangle(pen, cx - 24, cy - 20, 24, 40); g.DrawRectangle(pen, cx, cy - 20, 24, 40); g.DrawLine(pen, cx - 17, cy - 8, cx - 7, cy - 8); g.DrawLine(pen, cx + 7, cy - 8, cx + 17, cy - 8); g.DrawLine(pen, cx - 17, cy + 2, cx - 7, cy + 2); g.DrawLine(pen, cx + 7, cy + 2, cx + 17, cy + 2); break;
                case "sceneitem": g.DrawEllipse(pen, cx - 28, cy - 16, 56, 32); g.FillEllipse(wb, cx - 8, cy - 8, 16, 16); if (dim) g.DrawLine(new Pen(Color.FromArgb(255, 90, 80), 6), cx - 26, cy + 20, cx + 26, cy - 20); break;
                case "scene": g.DrawRectangle(pen, cx - 28, cy - 22, 56, 42); g.FillRectangle(wb, cx - 20, cy - 14, 18, 12); g.FillRectangle(wb, cx + 2, cy - 14, 18, 12); g.FillRectangle(wb, cx - 20, cy + 3, 40, 10); break;
                default: using (var f = new Font("Segoe UI", 28, FontStyle.Bold, GraphicsUnit.Pixel)) g.DrawString("OBS", f, wb, cx - 32, cy - 20); break;
            }
            pen.Dispose();
        }

        // vrais logos (Simple Icons, CC0) aux vraies couleurs ; en blanc quand le fond est rouge (direct en cours)
        static void Logo(Graphics g, string kind, bool live)
        {
            string name = (kind == "yt" ? "youtube" : kind == "fb" ? "facebook" : kind) + (live ? "-w" : "-c") + ".png";
            var b = KeyRender.Res(name); if (b == null) return;
            float box = 58, w = box, h = box * b.Height / b.Width; if (b.Width < b.Height) { h = box; w = box * b.Width / b.Height; }
            float cyL = live ? 41 : 36; g.DrawImage(b, 48 - w / 2 + (live ? 4 : 0), cyL - h / 2, w, h);
        }

        static void Cross(Graphics g, bool muted)
        {
            if (!muted) return;
            using (var rp = new Pen(Color.FromArgb(255, 70, 60), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(rp, 18, 62, 78, 6);
        }
    }
}
