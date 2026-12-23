// ElgatoLink V1.00 - F5PBG 2026 - pilotage : pages, dossiers, touches, veille, luminosite
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace ElgatoLink
{
    interface ILiveKey : IDisposable { Bitmap Frame(); void KeyUp(long heldMs); }

    class Controller : IDisposable
    {
        public Config Cfg; public Deck Deck = new Deck();
        public int RootIdx; public List<string> Stack = new List<string>();
        readonly SynchronizationContext ui;
        readonly byte[][] sent = new byte[Deck.Keys][];
        readonly long[] downAt = new long[Deck.Keys];
        readonly Dictionary<KeyCfg, ILiveKey> live = new Dictionary<KeyCfg, ILiveKey>();
        bool asleep;
        public Func<KeyCfg, Controller, ILiveKey> LiveFactory;
        public event Action Changed; // page courante modifiee (pour l'editeur)

        public Controller(Config c, SynchronizationContext ctx)
        {
            Cfg = c; ui = ctx; RestoreLast();
            Deck.KeyChanged += (k, d) => ui.Post(_ => OnKey(k, d), null);
            Deck.Connection += ok => ui.Post(_ => { if (ok) { Log.W("Stream Deck connecte : " + Deck.Model + " micrologiciel " + Deck.Firmware + " serie " + Deck.Serial); Deck.SetBrightness(Cfg.Brightness); asleep = false; Array.Clear(sent, 0, sent.Length); Redraw(); } else Log.W("Stream Deck deconnecte"); }, null);
        }

        public void Start() { Favicon.Ready = () => ui.Post(_ => Redraw(), null); Deck.Start(); }

        // retrouve la page affichee a la fermeture precedente
        void RestoreLast()
        {
            Stack.Clear(); RootIdx = 0;
            var p = string.IsNullOrEmpty(Cfg.LastPage) ? null : Cfg.Find(Cfg.LastPage);
            if (p == null) return;
            if (p.Folder) Stack.Add(p.Id); else RootIdx = Math.Max(0, Cfg.Roots().IndexOf(p));
        }
        void RememberPage()
        {
            var p = Current; if (p == null || Cfg.LastPage == p.Id) return;
            Cfg.LastPage = p.Id; try { Cfg.Save(); } catch { }
        }

        public PageCfg Current
        {
            get
            {
                if (Stack.Count > 0) { var p = Cfg.Find(Stack[Stack.Count - 1]); if (p != null) return p; Stack.Clear(); }
                var r = Cfg.Roots(); if (r.Count == 0) return null;
                if (RootIdx >= r.Count) RootIdx = r.Count - 1;
                return r[RootIdx];
            }
        }

        public void SetConfig(Config c)
        {
            DisposeLive(); Cfg = c; RestoreLast(); Array.Clear(sent, 0, sent.Length); KeyRender.ForgetImages(); Redraw();
        }

        void DisposeLive() { foreach (var l in live.Values) l.Dispose(); live.Clear(); }

        ILiveKey Live(KeyCfg k)
        {
            ILiveKey l;
            if (!live.TryGetValue(k, out l)) { l = LiveFactory != null ? LiveFactory(k, this) : null; live[k] = l; }
            return l;
        }

        public void Redraw() { RememberPage(); Array.Clear(sent, 0, sent.Length); for (int i = 0; i < Deck.Keys; i++) DrawKey(i); var h = Changed; if (h != null) h(); }
        public void Refresh() { DisposeLive(); KeyRender.ForgetImages(); Redraw(); }

        public void Post(Action a) { ui.Post(_ => a(), null); }
        public static bool IsLive(KeyCfg k) { return k != null && (k.Type == "weather" || k.Type == "obs"); }

        public Bitmap Preview(KeyCfg k)
        {
            if (IsLive(k)) { var l = Live(k); if (l != null) return l.Frame(); }
            return KeyRender.Render(k, false);
        }

        public ILiveKey Preview2(KeyCfg k) { return Live(k); }

        public void DrawKey(int i)
        {
            var p = Current; if (p == null || !Deck.Connected) return;
            KeyCfg k = p.Keys[i];
            Bitmap bmp = null;
            try
            {
                bmp = IsLive(k) ? Live(k) != null ? Live(k).Frame() : KeyRender.Render(k, false) : KeyRender.Render(k, false);
                var j = Deck.Jpeg(bmp);
                var old = sent[i];
                if (old != null && old.Length == j.Length && Same(old, j)) return;
                sent[i] = j; Deck.SetKey(i, j);
            }
            catch (Exception e) { Log.W("DrawKey " + i + " : " + e.Message); }
            finally { if (bmp != null) bmp.Dispose(); }
        }
        static bool Same(byte[] a, byte[] b) { for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        public void Invalidate(KeyCfg k)
        {
            ui.Post(_ => { var p = Current; if (p == null) return; for (int i = 0; i < Deck.Keys; i++) if (p.Keys[i] == k) DrawKey(i); }, null);
        }

        void OnKey(int i, bool down)
        {
            var p = Current; if (p == null) return;
            if (asleep) { if (down) { asleep = false; Deck.SetBrightness(Cfg.Brightness); Redraw(); } return; }
            var k = p.Keys[i]; if (k == null) return;
            if (IsLive(k))
            {
                if (down) downAt[i] = Environment.TickCount; else { var l = Live(k); if (l != null) l.KeyUp(Environment.TickCount - downAt[i]); }
                return;
            }
            if (!down) return;
            Execute(k);
        }

        public void Execute(KeyCfg k)
        {
            var roots = Cfg.Roots();
            switch (k.Type)
            {
                case "next": if (Stack.Count == 0 && RootIdx < roots.Count - 1) { RootIdx++; Redraw(); } break;
                case "prev": if (Stack.Count == 0 && RootIdx > 0) { RootIdx--; Redraw(); } break;
                case "folder": if (!string.IsNullOrEmpty(k.Target) && Cfg.Find(k.Target) != null) { Stack.Add(k.Target); Redraw(); } break;
                case "back": if (Stack.Count > 0) { Stack.RemoveAt(Stack.Count - 1); Redraw(); } break;
                case "brightness": SetBrightness(Cfg.Brightness + (k.Idx == 0 ? 10 : -10)); break;
                case "sleep": asleep = true; Deck.SetBrightness(0); break;
                case "multi": var steps = k; ThreadPool.QueueUserWorkItem(_ => Actions.Run(steps)); break;
                default: var kk = k; ThreadPool.QueueUserWorkItem(_ => Actions.Run(kk)); break;
            }
        }

        public void SetBrightness(int pct) { Cfg.Brightness = Math.Max(5, Math.Min(100, pct)); Deck.SetBrightness(Cfg.Brightness); try { Cfg.Save(); } catch { } }

        public void Dispose() { DisposeLive(); Deck.Dispose(); }
    }
}

