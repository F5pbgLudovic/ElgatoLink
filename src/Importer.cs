// ElgatoLink V1.00 - F5PBG 2026 - import d'un profil Stream Deck (ProfilesV3)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ElgatoLink
{
    static class Importer
    {
        static JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };

        public static string ProfilesRoot { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Elgato\StreamDeck\ProfilesV3"); } }

        public static List<string> ListProfiles()
        {
            var r = new List<string>();
            try { foreach (var d in Directory.GetDirectories(ProfilesRoot, "*.sdProfile")) r.Add(d); } catch { }
            return r;
        }
        public static string ProfileName(string dir)
        {
            try { var m = Obj(Read(Path.Combine(dir, "manifest.json"))); return Str(m, "Name"); } catch { return Path.GetFileName(dir); }
        }

        static object Read(string f) { return js.DeserializeObject(File.ReadAllText(f, Encoding.UTF8)); }
        static IDictionary Obj(object o) { return o as IDictionary; }
        static string Str(IDictionary d, string k) { return d != null && d.Contains(k) && d[k] != null ? Convert.ToString(d[k]) : ""; }
        static int Int(IDictionary d, string k, int def) { try { return d != null && d.Contains(k) && d[k] != null ? Convert.ToInt32(d[k]) : def; } catch { return def; } }
        static bool Bool(IDictionary d, string k, bool def) { try { return d != null && d.Contains(k) && d[k] != null ? Convert.ToBoolean(d[k]) : def; } catch { return def; } }
        static IDictionary Sub(IDictionary d, string k) { return d != null && d.Contains(k) ? d[k] as IDictionary : null; }
        static IList List(IDictionary d, string k) { return d != null && d.Contains(k) ? d[k] as IList : null; }

        public static Config Import(string profileDir)
        {
            var cfg = new Config();
            var top = Obj(Read(Path.Combine(profileDir, "manifest.json")));
            var pg = Sub(top, "Pages");
            var order = new List<string>();
            foreach (var o in List(pg, "Pages")) order.Add(Convert.ToString(o).ToLowerInvariant());
            Directory.CreateDirectory(Config.ImgDir);
            var done = new HashSet<string>();
            foreach (var id in order) ImportPage(cfg, profileDir, id, false, done);
            return cfg;
        }

        static void ImportPage(Config cfg, string profileDir, string id, bool folder, HashSet<string> done)
        {
            if (!done.Add(id)) return;
            string dir = null;
            foreach (var d in Directory.GetDirectories(Path.Combine(profileDir, "Profiles"))) if (string.Equals(Path.GetFileName(d), id, StringComparison.OrdinalIgnoreCase)) dir = d;
            if (dir == null) return;
            var m = Obj(Read(Path.Combine(dir, "manifest.json")));
            var page = new PageCfg { Id = id, Folder = folder, Name = folder ? "Dossier" : "Page " + (cfg.Roots().Count + 1) };
            cfg.Pages.Add(page);
            var ctl = List(m, "Controllers");
            if (ctl == null || ctl.Count == 0) return;
            var acts = Sub(Obj(ctl[0]), "Actions"); if (acts == null) return;
            foreach (DictionaryEntry e in acts)
            {
                var xy = Convert.ToString(e.Key).Split(',');
                int col = int.Parse(xy[0]), row = int.Parse(xy[1]);
                if (col >= Deck.Cols || row >= Deck.Rows) continue;
                var k = ConvertAction(Obj(e.Value), dir);
                page.Keys[row * Deck.Cols + col] = k;
                if (k != null && k.Type == "folder")
                {
                    ImportPage(cfg, profileDir, k.Target, true, done);
                    var f = cfg.Find(k.Target); if (f != null && !string.IsNullOrEmpty(k.Title)) f.Name = k.Title.Replace("\n", " ").Trim();
                }
            }
        }

        static KeyCfg ConvertAction(IDictionary a, string dir)
        {
            if (a == null) return null;
            string u = Str(a, "UUID").Replace("com.elgato.streamdeck.", "");
            var st = Sub(a, "Settings");
            var states = List(a, "States"); var s0 = states != null && states.Count > 0 ? Obj(states[0]) : null;
            var k = new KeyCfg();
            if (s0 != null)
            {
                k.Title = Str(s0, "Title"); if (Str(s0, "TitleColor") != "") k.TitleColor = Str(s0, "TitleColor");
                k.FontSize = Int(s0, "FontSize", 12); k.ShowTitle = Bool(s0, "ShowTitle", true); if (Str(s0, "TitleAlignment") != "") k.Align = Str(s0, "TitleAlignment");
                var img = Str(s0, "Image");
                if (img != "")
                {
                    try
                    {
                        var src = Path.Combine(dir, img.Replace('/', '\\'));
                        if (File.Exists(src)) { var name = Path.GetFileName(src); File.Copy(src, Path.Combine(Config.ImgDir, name), true); k.Image = name; }
                    }
                    catch { }
                }
            }
            switch (u)
            {
                case "system.openapp":
                    k.Type = "app"; k.Title = k.Title; k.Args = Str(st, "args").Trim();
                    k.Path = Str(st, "bundle_id").Contains("!") ? "shell:AppsFolder\\" + Str(st, "bundle_id") : (Str(st, "exec") != "" ? Str(st, "exec") : Str(st, "bundle_path"));
                    if (Str(st, "bundle_id").Contains("!")) k.Exec = Str(st, "exec"); else k.Exec = Str(st, "bundle_path");
                    if (Str(st, "bundle_id") != "" && !Str(st, "bundle_id").Contains("!") && Str(st, "bundle_path") != "") k.Path = Str(st, "bundle_path");
                    if (string.IsNullOrEmpty(k.Title)) k.Title = Str(st, "app_name");
                    break;
                case "system.open": k.Type = "open"; k.Path = Str(st, "path").Trim('"'); break;
                case "system.website": k.Type = "website"; k.Path = Str(st, "path"); break;
                case "system.text": k.Type = "text"; k.Text = Str(st, "pastedText"); k.Enter = Bool(st, "isSendingEnter", false); break;
                case "system.hotkey":
                case "multiactions.hotkey":
                    k.Type = "hotkey";
                    var hk = List(st, "Hotkeys");
                    if (hk != null) foreach (var o in hk) { var h = Obj(o); int vk = Int(h, "VKeyCode", -1); if (vk <= 0) continue; k.Hotkeys.Add(new Hotkey { Vk = vk, Ctrl = Bool(h, "KeyCtrl", false), Shift = Bool(h, "KeyShift", false), Alt = Bool(h, "KeyOption", false), Win = Bool(h, "KeyCmd", false) }); }
                    break;
                case "system.multimedia": k.Type = "media"; k.Idx = Int(st, "actionIdx", 1); break;
                case "system.keybrightness": k.Type = "brightness"; k.Idx = Int(st, "actionIdx", 0); break;
                case "system.sleep": k.Type = "sleep"; break;
                case "page.next": k.Type = "next"; break;
                case "page.previous": k.Type = "prev"; break;
                case "profile.openchild": k.Type = "folder"; k.Target = Str(st, "ProfileUUID").ToLowerInvariant(); break;
                case "profile.backtoparent": k.Type = "back"; break;
                case "multiactions.delay": k.Type = "delay"; k.Idx = Int(st, "delay", 500); break;
                case "multiactions.routine":
                    k.Type = "multi";
                    var groups = List(a, "Actions");
                    if (groups != null && groups.Count > 0)
                    {
                        var g0 = Obj(groups[0]); var l = List(g0, "Actions");
                        if (l != null) foreach (var o in l) { var sk = ConvertAction(Obj(o), dir); if (sk != null) k.Steps.Add(sk); }
                    }
                    break;
                case "fr.f5pbg.meteoalert.meteo":
                    k.Type = "weather"; k.Weather = new WeatherCfg();
                    if (st != null)
                    {
                        var w = k.Weather;
                        try { w.Lat = System.Convert.ToDouble(st["lat"]); w.Lon = System.Convert.ToDouble(st["lon"]); w.Set = true; } catch { }
                        w.Place = Str(st, "place"); if (Str(st, "model") != "") w.Model = Str(st, "model");
                        w.WindOn = Bool(st, "windOn", true); if (Str(st, "windKind") != "") w.WindKind = Str(st, "windKind"); w.WindThreshold = Int(st, "windThreshold", 60);
                        w.StormOn = Bool(st, "stormOn", true); w.Lead = Int(st, "lead", 24); w.Refresh = Int(st, "refresh", 15); w.Blink = Bool(st, "blink", true);
                        w.ViewTime = Int(st, "viewTime", 30); w.AutoTime = Int(st, "autoTime", 30);
                    }
                    k.Title = ""; k.Image = null;
                    break;
                default: return null; // plugins Elgato (Spotify, meteo Elgato) non repris
            }
            return k;
        }
    }
}
