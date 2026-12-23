// ElgatoLink V1.00 - F5PBG 2026 - touche meteo (reprise de StreamDeckMeteo V1.03) : logique, minuteries, appuis
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace ElgatoLink
{
    partial class WeatherKey : ILiveKey
    {
        static readonly string[] VIEWS = { "main", "alerts", "gust", "hours", "tomorrow", "pressure", "rain" };
        static readonly int[] BOLT_PATTERN = { 1, 1, 0, 1, 0, 0, 1, 0 };
        static readonly Dictionary<KeyCfg, KeyValuePair<DateTime, string>> snoozes = new Dictionary<KeyCfg, KeyValuePair<DateTime, string>>();
        static readonly DateTime Epoch = new DateTime(1970, 1, 1);

        readonly KeyCfg key; readonly Controller ctl; readonly SynchronizationContext ui;
        WeatherCfg s { get { return key.Weather; } }
        WData data; An an; string view = "main"; bool blinkOn = true, error, flash, auto, dead; long ftick;
        DateTime snoozeUntil = DateTime.MinValue; string snoozeSig = ""; DateTime lastTry = DateTime.MinValue;
        readonly System.Windows.Forms.Timer tRefresh = new System.Windows.Forms.Timer(), tBlink = new System.Windows.Forms.Timer(), tFlash = new System.Windows.Forms.Timer(), tView = new System.Windows.Forms.Timer(), tAuto = new System.Windows.Forms.Timer();

        public static ILiveKey Create(KeyCfg k, Controller c) { if (k.Weather == null) k.Weather = new WeatherCfg(); return new WeatherKey(k, c); }

        WeatherKey(KeyCfg k, Controller c)
        {
            key = k; ctl = c; ui = SynchronizationContext.Current;
            KeyValuePair<DateTime, string> sn; if (snoozes.TryGetValue(k, out sn)) { snoozeUntil = sn.Key; snoozeSig = sn.Value; }
            tRefresh.Interval = 60000;
            tRefresh.Tick += (o, e) =>
            {
                if (data != null && (DateTime.UtcNow - data.Ts).TotalMilliseconds < Math.Max(5, s.Refresh) * 60000 - 20000 && !error) Recompute();
                else if (!error || (DateTime.Now - lastTry).TotalMinutes > 5) Refresh(false);
            };
            tBlink.Interval = 1000;
            tBlink.Tick += (o, e) => { blinkOn = !blinkOn; if (view == "main" && AlertActive() && s.Blink) Redraw(); };
            tFlash.Interval = 150;
            tFlash.Tick += (o, e) =>
            {
                long ms = (long)(DateTime.UtcNow - Epoch).TotalMilliseconds;
                bool f = view == "main" && s.Blink && AlertActive() && ms % 10000 < 2000;
                if (f) { ftick = ms / 150; flash = true; Redraw(); }
                else if (flash) { flash = false; Redraw(); }
            };
            tView.Tick += (o, e) => { tView.Stop(); view = "main"; Redraw(); };
            tAuto.Tick += (o, e) => { view = VIEWS[(Array.IndexOf(VIEWS, view) + 1) % VIEWS.Length]; Redraw(); };
            tRefresh.Start();
            data = Configured() ? Weather.Cached(s) : null;
            if (data != null) { an = Weather.Analyse(data, s); UpdateTimers(); }
            Refresh(false);
        }

        public bool HasData { get { return data != null && an != null; } }
        public void ForceView(string v) { view = v; }
        public void SimAlert(bool w, bool st) { an.WindAlert = w; an.StormAlert = st; an.GustPeak = 112; an.WindPeak = 98; an.StormT = Weather.Now() + 5 * 3600; an.WindFirstT = Weather.Now() + 20 * 3600; snoozeUntil = DateTime.MinValue; }
        public void ForceFlash(bool f) { flash = f; ftick = 0; }

        public void Dispose() { dead = true; tRefresh.Dispose(); tBlink.Dispose(); tFlash.Dispose(); tView.Dispose(); tAuto.Dispose(); }

        bool Configured() { return s.Set; }
        void Redraw() { if (!dead) ctl.Invalidate(key); }

        void Refresh(bool force)
        {
            if (!Configured()) { Redraw(); return; }
            lastTry = DateTime.Now; var cfg = s;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                WData d = null; string err = null;
                try { d = Weather.Fetch(cfg, force); } catch (Exception e) { err = e.Message; }
                ui.Post(__ =>
                {
                    if (dead) return;
                    if (d != null) { data = d; error = false; }
                    else { error = true; Log.W("Erreur meteo : " + err); var c = Weather.Cached(cfg); if (c != null) data = c; }
                    Recompute();
                }, null);
            });
        }

        void Recompute()
        {
            if (data != null)
            {
                an = Weather.Analyse(data, s);
                string sig = (an.WindAlert ? "W" : "") + (an.StormAlert ? "S" : "");
                // l'arret d'1 h ne tombe que si un type d'alerte absent au moment de l'appui apparait
                if (snoozeUntil > DateTime.Now && ((an.WindAlert && snoozeSig.IndexOf('W') < 0) || (an.StormAlert && snoozeSig.IndexOf('S') < 0)))
                { snoozeUntil = DateTime.MinValue; snoozes.Remove(key); Log.W("arret alerte leve : nouvelle alerte " + sig); }
            }
            UpdateTimers(); Redraw();
        }

        void UpdateTimers()
        {
            bool on = AlertActive() && s.Blink;
            if (on != tFlash.Enabled) { tFlash.Enabled = on; tBlink.Enabled = on; if (!on) flash = false; }
        }

        bool AlertActive() { return an != null && (an.WindAlert || an.StormAlert) && DateTime.Now >= snoozeUntil; }

        public void KeyUp(long heldMs)
        {
            if (heldMs > 900)
            {
                if (auto) StopAuto(true); else { StartAuto(); Refresh(true); }
                return;
            }
            if (view == "main" && !auto && AlertActive())
            {
                // appui sur l'ecran principal en alerte : alerte arretee 1 h (reprend si toujours d'actualite)
                snoozeUntil = DateTime.Now.AddHours(1); snoozeSig = (an.WindAlert ? "W" : "") + (an.StormAlert ? "S" : "");
                snoozes[key] = new KeyValuePair<DateTime, string>(snoozeUntil, snoozeSig); flash = false;
                Log.W("alerte arretee 1 h (" + snoozeSig + ")"); UpdateTimers(); Redraw(); return;
            }
            tView.Stop();
            if (auto) { StopAuto(true); return; } // appui court : arrete la boucle, retour a l'ecran principal
            view = VIEWS[(Array.IndexOf(VIEWS, view) + 1) % VIEWS.Length];
            if (view != "main") { tView.Interval = Math.Max(5, s.ViewTime) * 1000; tView.Start(); }
            Redraw();
        }
        void StartAuto() { tView.Stop(); auto = true; tAuto.Interval = Math.Max(5, s.AutoTime) * 1000; tAuto.Stop(); tAuto.Start(); Redraw(); }
        void StopAuto(bool toMain) { tAuto.Stop(); auto = false; if (toMain) view = "main"; Redraw(); }

        public Bitmap Frame()
        {
            string svg;
            try
            {
                if (!Configured()) svg = Message("Choisir", "un lieu");
                else if (data == null) svg = Message(error ? "Hors" : "Météo", error ? "ligne" : "…");
                else if (an == null) svg = Message("Météo", "…");
                else switch (view)
                    {
                        case "alerts": svg = Detail(); break;
                        case "gust": svg = Gust(); break;
                        case "hours": svg = Hours(); break;
                        case "tomorrow": svg = Tomorrow(); break;
                        case "pressure": svg = Pressure(); break;
                        case "rain": svg = Rain(); break;
                        default: svg = Main(); break;
                    }
                return Svg.Render(svg, Deck.Px);
            }
            catch (Exception e) { Log.W("dessin meteo : " + e); return Svg.Render(Message("Erreur", "météo"), Deck.Px); }
        }
    }
}

