// ElgatoLink V1.00 - F5PBG 2026 - client obs-websocket 5.x (OBS Studio 28 et plus) : commandes et etat en direct
using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace ElgatoLink
{
    class ObsCfg
    {
        public string Host { get; set; } public int Port { get; set; }
        string plain = "";
        // mot de passe en clair, en memoire seulement
        [ScriptIgnore] public string Plain { get { return plain; } set { plain = value ?? ""; } }
        // forme ecrite dans config.json : chiffree par Windows (DPAPI, compte utilisateur courant) ; un ancien mot de passe en clair est relu puis rechiffre a la sauvegarde
        public string Password
        {
            get { return plain.Length == 0 ? "" : "dpapi:" + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser)); }
            set
            {
                value = value ?? "";
                if (value.StartsWith("dpapi:")) { try { plain = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value.Substring(6)), null, DataProtectionScope.CurrentUser)); } catch { plain = ""; Log.W("mot de passe OBS illisible (autre compte ou autre PC) : à ressaisir"); } }
                else plain = value;
            }
        }
        public ObsCfg() { Host = "localhost"; Port = 4455; }
    }

    static class ObsClient
    {
        public static volatile bool Connected;
        public static string Scene = "", LastError = "";
        public static bool Recording, RecPaused, Streaming, VCam, Replay;
        // cibles OBSLink (YouTube, Kick, Facebook...) : OBSLink ne renvoie pas leur etat, on retient ce que ce programme a demande
        public static readonly HashSet<string> TargetOn = new HashSet<string>();
        // etat reel publie par OBSLink >= 1.13 : %APPDATA%\obs-studio\plugin_config\OBSLink\status.json
        public static readonly Dictionary<string, string> TargetNames = new Dictionary<string, string>();
        public static bool TargetStatusReal;
        static Thread stTh;
        static void StartStatusReader()
        {
            if (stTh != null) return;
            stTh = new Thread(() => { while (!stop) { try { ReadTargetStatus(); } catch { } Thread.Sleep(1000); } }) { IsBackground = true, Name = "obsstatus" }; stTh.Start();
        }
        static void ReadTargetStatus()
        {
            string f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"obs-studio\plugin_config\OBSLink\status.json");
            if (!System.IO.File.Exists(f)) { TargetStatusReal = false; return; }
            var o = new JavaScriptSerializer().DeserializeObject(System.IO.File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
            if (o == null) return;
            int pid = Int(o, "obs_pid"); bool alive = false;
            try { alive = pid > 0 && !System.Diagnostics.Process.GetProcessById(pid).HasExited; } catch { }
            var live = new HashSet<string>(); var names = new Dictionary<string, string>(); object t;
            if (o.TryGetValue("targets", out t) && t is System.Collections.IEnumerable)
                foreach (var x in (System.Collections.IEnumerable)t)
                {
                    var d = x as Dictionary<string, object>; if (d == null) continue;
                    string id = Str(d, "id"), st = Str(d, "state"); names[id] = Str(d, "name");
                    if (st == "live" || st == "connecting") live.Add(id);
                }
            bool changed;
            lock (TargetOn)
            {
                TargetStatusReal = alive;
                changed = alive && !TargetOn.SetEquals(live);
                if (alive && changed) { TargetOn.Clear(); foreach (var id in live) TargetOn.Add(id); }
            }
            lock (TargetNames) { TargetNames.Clear(); foreach (var kv in names) TargetNames[kv.Key] = kv.Value; }
            if (changed) Raise();
        }

        public static void Target(string id, bool start)
        {
            if (string.IsNullOrEmpty(id)) return;
            Request("TriggerHotkeyByName", D("hotkeyName", "obs-multi-rtmp." + (start ? "start." : "stop.") + id), (ok, r) =>
            {
                Log.W("OBS cible " + id + (start ? " demarrer" : " arreter") + " -> " + (ok ? "ok" : "ECHEC"));
                if (ok) { lock (TargetOn) { if (start) TargetOn.Add(id); else TargetOn.Remove(id); } Raise(); }
            });
        }
        public static readonly Dictionary<string, bool> Muted = new Dictionary<string, bool>();
        public static event Action Changed; // appele dans le fil d'interface

        static SynchronizationContext ui; static Thread th; static volatile bool stop, wanted, restart;
        static ClientWebSocket ws; static readonly object sendLock = new object();
        static readonly Dictionary<string, Action<bool, Dictionary<string, object>>> pending = new Dictionary<string, Action<bool, Dictionary<string, object>>>();
        static readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        public static void Init(SynchronizationContext ctx) { ui = ctx; }

        public static void EnsureStarted()
        {
            wanted = true;
            if (th != null) return;
            th = new Thread(Loop) { IsBackground = true, Name = "obs" }; th.Start(); StartStatusReader();
        }
        public static void Reconfigure() { restart = true; try { var w = ws; if (w != null) w.Abort(); } catch { } }
        public static void Shutdown() { stop = true; try { var w = ws; if (w != null) w.Abort(); } catch { } }

        static void Raise() { var c = ui; if (c != null) c.Post(_ => { var h = Changed; if (h != null) h(); }, null); }

        public static ObsCfg TestCfg;
        static ObsCfg Cfg { get { if (TestCfg != null) return TestCfg; var c = Program.Ctl; return c != null && c.Cfg.Obs != null ? c.Cfg.Obs : new ObsCfg(); } }

        static void Loop()
        {
            while (!stop)
            {
                if (!wanted) { Thread.Sleep(1000); continue; }
                ClientWebSocket w = null; restart = false;
                try
                {
                    var cfg = Cfg; w = new ClientWebSocket(); ws = w;
                    var cts = new CancellationTokenSource(5000);
                    w.ConnectAsync(new Uri("ws://" + cfg.Host + ":" + cfg.Port), cts.Token).Wait();
                    var hello = Recv(w); var d = Sub(hello, "d"); var auth = Sub(d, "authentication");
                    var ident = new Dictionary<string, object> { { "rpcVersion", 1 }, { "eventSubscriptions", 4 | 8 | 64 | 128 } };
                    if (auth != null) ident["authentication"] = Auth(cfg.Plain ?? "", Str(auth, "salt"), Str(auth, "challenge"));
                    Send(w, new Dictionary<string, object> { { "op", 1 }, { "d", ident } });
                    var idd = Recv(w); if (Int(idd, "op") != 2) throw new Exception("authentification refusee");
                    Connected = true; LastError = ""; Raise();
                    Request("GetCurrentProgramScene", null, (ok, r) => { if (ok) { Scene = Str(r, "currentProgramSceneName"); Raise(); } });
                    Request("GetRecordStatus", null, (ok, r) => { if (ok) { Recording = Bool(r, "outputActive"); RecPaused = Bool(r, "outputPaused"); Raise(); } });
                    Request("GetStreamStatus", null, (ok, r) => { if (ok) { Streaming = Bool(r, "outputActive"); Raise(); } });
                    Request("GetVirtualCamStatus", null, (ok, r) => { if (ok) { VCam = Bool(r, "outputActive"); Raise(); } });
                    Request("GetReplayBufferStatus", null, (ok, r) => { if (ok) { Replay = Bool(r, "outputActive"); Raise(); } });
                    while (!stop && !restart && w.State == WebSocketState.Open) Handle(Recv(w));
                }
                catch (Exception e) { LastError = e.InnerException != null ? e.InnerException.Message : e.Message; }
                finally
                {
                    bool was = Connected; Connected = false; Recording = RecPaused = Streaming = VCam = Replay = false; Scene = ""; lock (TargetOn) { if (!TargetStatusReal) TargetOn.Clear(); }
                    lock (pending) pending.Clear();
                    try { if (w != null) w.Dispose(); } catch { }
                    ws = null; if (was) Raise();
                }
                for (int i = 0; i < 50 && !stop && !restart; i++) Thread.Sleep(100);
            }
        }

        static string Auth(string pw, string salt, string challenge)
        {
            using (var sha = SHA256.Create())
            {
                string secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(pw + salt)));
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
            }
        }

        static Dictionary<string, object> Recv(ClientWebSocket w)
        {
            var buf = new byte[16384]; var sb = new StringBuilder(); WebSocketReceiveResult r;
            do
            {
                r = w.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None).Result;
                if (r.MessageType == WebSocketMessageType.Close) throw new Exception("OBS a ferme la connexion");
                sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count));
            } while (!r.EndOfMessage);
            return js.DeserializeObject(sb.ToString()) as Dictionary<string, object>;
        }

        static void Send(ClientWebSocket w, object o)
        {
            var b = Encoding.UTF8.GetBytes(js.Serialize(o));
            lock (sendLock) { if (w.State == WebSocketState.Open) w.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, CancellationToken.None).Wait(3000); }
        }

        // requete asynchrone : la reponse est rendue dans le fil d'interface
        public static void Request(string type, Dictionary<string, object> data, Action<bool, Dictionary<string, object>> cb)
        {
            if (type != "GetInputMute" && type != "GetSceneItemId" && type != "GetSceneItemEnabled") { var c0 = cb; cb = (ok, r) => { Log.W("OBS " + type + " -> " + (ok ? "ok" : "ECHEC")); if (c0 != null) c0(ok, r); }; }
            var w = ws; if (w == null || w.State != WebSocketState.Open) { if (cb != null) Post(cb, false, null); return; }
            string id = Guid.NewGuid().ToString("N");
            if (cb != null) lock (pending) pending[id] = cb;
            var d = new Dictionary<string, object> { { "requestType", type }, { "requestId", id } };
            if (data != null) d["requestData"] = data;
            try { Send(w, new Dictionary<string, object> { { "op", 6 }, { "d", d } }); }
            catch { lock (pending) pending.Remove(id); if (cb != null) Post(cb, false, null); }
        }
        static void Post(Action<bool, Dictionary<string, object>> cb, bool ok, Dictionary<string, object> r) { var c = ui; if (c != null) c.Post(_ => cb(ok, r), null); else cb(ok, r); }

        static void Handle(Dictionary<string, object> m)
        {
            int op = Int(m, "op"); var d = Sub(m, "d");
            if (op == 7)
            {
                string id = Str(d, "requestId"); Action<bool, Dictionary<string, object>> cb;
                lock (pending) { if (!pending.TryGetValue(id, out cb)) return; pending.Remove(id); }
                var st = Sub(d, "requestStatus"); Post(cb, st != null && Bool(st, "result"), Sub(d, "responseData") ?? new Dictionary<string, object>());
            }
            else if (op == 5)
            {
                string t = Str(d, "eventType"); var e = Sub(d, "eventData") ?? new Dictionary<string, object>();
                switch (t)
                {
                    case "CurrentProgramSceneChanged": Scene = Str(e, "sceneName"); break;
                    case "RecordStateChanged": Recording = Bool(e, "outputActive"); RecPaused = Str(e, "outputState").IndexOf("PAUSED") >= 0; break;
                    case "StreamStateChanged": Streaming = Bool(e, "outputActive"); break;
                    case "VirtualcamStateChanged": VCam = Bool(e, "outputActive"); break;
                    case "ReplayBufferStateChanged": Replay = Bool(e, "outputActive"); break;
                    case "InputMuteStateChanged": lock (Muted) Muted[Str(e, "inputName")] = Bool(e, "inputMuted"); break;
                    case "SceneItemEnableStateChanged": break;
                    default: return;
                }
                Raise();
            }
        }

        static Dictionary<string, object> Sub(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }
        static string Str(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToString(o) : ""; }
        static int Int(Dictionary<string, object> d, string k) { object o; try { return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToInt32(o) : -1; } catch { return -1; } }
        static bool Bool(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is bool && (bool)o; }
        static Dictionary<string, object> D(string k, object v) { return new Dictionary<string, object> { { k, v } }; }

        // ------------- actions
        public static void Do(KeyCfg k)
        {
            EnsureStarted();
            string p = k.Args ?? "";
            switch (k.Path)
            {
                case "scene": Request("SetCurrentProgramScene", D("sceneName", p), null); break;
                case "record": Request("ToggleRecord", null, null); break;
                case "recordpause": Request("ToggleRecordPause", null, null); break;
                case "stream": Request("ToggleStream", null, null); break;
                case "vcam": Request("ToggleVirtualCam", null, null); break;
                case "replay": Request("ToggleReplayBuffer", null, null); break;
                case "savereplay": Request("SaveReplayBuffer", null, null); break;
                case "transition": Request("TriggerStudioModeTransition", null, null); break;
                case "hotkey": Request("TriggerHotkeyByName", D("hotkeyName", p), null); break;
                case "mute": Request("ToggleInputMute", D("inputName", p), null); break;
                case "sceneitem":
                    {
                        var sp = p.Split('|'); if (sp.Length < 2) return;
                        string scene = sp[0], src = sp[1];
                        Request("GetSceneItemId", new Dictionary<string, object> { { "sceneName", scene }, { "sourceName", src } }, (ok, r) =>
                        {
                            if (!ok) return; int id = Int(r, "sceneItemId");
                            Request("GetSceneItemEnabled", new Dictionary<string, object> { { "sceneName", scene }, { "sceneItemId", id } }, (ok2, r2) =>
                            {
                                if (!ok2) return;
                                Request("SetSceneItemEnabled", new Dictionary<string, object> { { "sceneName", scene }, { "sceneItemId", id }, { "sceneItemEnabled", !Bool(r2, "sceneItemEnabled") } }, (ok3, r3) => Raise());
                            });
                        });
                        break;
                    }
            }
        }

        // ------------- etat des sources (touches muet / source visible)
        public static void QueryMute(string input) { if (string.IsNullOrEmpty(input)) return; Request("GetInputMute", D("inputName", input), (ok, r) => { if (ok) { lock (Muted) Muted[input] = Bool(r, "inputMuted"); Raise(); } }); }
        public static readonly Dictionary<string, bool> ItemOn = new Dictionary<string, bool>();
        public static void QueryItem(string pair)
        {
            var sp = (pair ?? "").Split('|'); if (sp.Length < 2) return;
            Request("GetSceneItemId", new Dictionary<string, object> { { "sceneName", sp[0] }, { "sourceName", sp[1] } }, (ok, r) =>
            {
                if (!ok) return;
                Request("GetSceneItemEnabled", new Dictionary<string, object> { { "sceneName", sp[0] }, { "sceneItemId", Int(r, "sceneItemId") } }, (ok2, r2) => { if (ok2) { lock (ItemOn) ItemOn[pair] = Bool(r2, "sceneItemEnabled"); Raise(); } });
            });
        }

        // ------------- listes pour l'editeur
        public static void ListScenes(Action<List<string>> cb)
        {
            Request("GetSceneList", null, (ok, r) =>
            {
                var l = new List<string>(); object o;
                if (ok && r.TryGetValue("scenes", out o) && o is System.Collections.IEnumerable) foreach (var x in (System.Collections.IEnumerable)o) l.Add(Str((Dictionary<string, object>)x, "sceneName"));
                l.Reverse(); cb(l);
            });
        }
        public static void ListInputs(Action<List<string>> cb)
        {
            Request("GetInputList", null, (ok, r) =>
            {
                var l = new List<string>(); object o;
                if (ok && r.TryGetValue("inputs", out o) && o is System.Collections.IEnumerable) foreach (var x in (System.Collections.IEnumerable)o) l.Add(Str((Dictionary<string, object>)x, "inputName"));
                cb(l);
            });
        }
        public static void ListSceneItems(string scene, Action<List<string>> cb)
        {
            Request("GetSceneItemList", D("sceneName", scene), (ok, r) =>
            {
                var l = new List<string>(); object o;
                if (ok && r.TryGetValue("sceneItems", out o) && o is System.Collections.IEnumerable) foreach (var x in (System.Collections.IEnumerable)o) l.Add(Str((Dictionary<string, object>)x, "sourceName"));
                cb(l);
            });
        }
    }
}
