// ElgatoLink V1.00 - F5PBG 2026 - configuration (touches, pages, meteo)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ElgatoLink
{
    class Hotkey { public bool Ctrl { get; set; } public bool Shift { get; set; } public bool Alt { get; set; } public bool Win { get; set; } public int Vk { get; set; } }

    class WeatherCfg
    {
        public double Lat { get; set; } public double Lon { get; set; } public bool Set { get; set; }
        public string Place { get; set; }
        public string Model { get; set; }
        public bool WindOn { get; set; } public string WindKind { get; set; } public int WindThreshold { get; set; }
        public bool StormOn { get; set; }
        public int Lead { get; set; } public int Refresh { get; set; }
        public bool Blink { get; set; } public int ViewTime { get; set; } public int AutoTime { get; set; }
        public WeatherCfg() { Place = ""; Model = "best_match"; WindOn = true; WindKind = "gust"; WindThreshold = 60; StormOn = true; Lead = 24; Refresh = 15; Blink = true; ViewTime = 30; AutoTime = 30; }
    }

    class KeyCfg
    {
        // app open website hotkey text media brightness sleep next prev folder back multi delay weather
        public string Type { get; set; }
        public string Title { get; set; }
        public string TitleColor { get; set; }
        public int FontSize { get; set; }
        public bool ShowTitle { get; set; }
        public string Align { get; set; }
        public string Image { get; set; }
        public string Path { get; set; }
        public string Exec { get; set; }
        public string Args { get; set; }
        public string Text { get; set; }
        public bool Enter { get; set; }
        public List<Hotkey> Hotkeys { get; set; }
        public int Idx { get; set; }
        public string Target { get; set; }
        public List<KeyCfg> Steps { get; set; }
        public WeatherCfg Weather { get; set; }
        public KeyCfg() { Title = ""; TitleColor = "#ffffff"; FontSize = 12; ShowTitle = true; Align = "bottom"; Hotkeys = new List<Hotkey>(); Steps = new List<KeyCfg>(); }
        public KeyCfg Clone() { var s = new JavaScriptSerializer(); return s.Deserialize<KeyCfg>(s.Serialize(this)); }
    }

    class PageCfg
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool Folder { get; set; }
        public KeyCfg[] Keys { get; set; }
        public PageCfg() { Keys = new KeyCfg[Deck.Keys]; }
    }

    class Config
    {
        public List<PageCfg> Pages { get; set; }
        public int Brightness { get; set; }
        public bool Autostart { get; set; }
        public string Lang { get; set; }
        public string LastPage { get; set; }
        public string FwAppSeen { get; set; }
        public ObsCfg Obs { get; set; }
        public Config() { Pages = new List<PageCfg>(); Brightness = 60; Lang = "fr"; }

        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ElgatoLink"); } }
        public static string ImgDir { get { return Path.Combine(Dir, "images"); } }
        static string File_ { get { return Path.Combine(Dir, "config.json"); } }

        public static Config Load()
        {
            try
            {
                if (File.Exists(File_))
                {
                    var s = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var c = s.Deserialize<Config>(File.ReadAllText(File_, Encoding.UTF8));
                    foreach (var p in c.Pages) { if (p.Keys == null || p.Keys.Length != Deck.Keys) { var k = new KeyCfg[Deck.Keys]; if (p.Keys != null) Array.Copy(p.Keys, k, Math.Min(k.Length, p.Keys.Length)); p.Keys = k; } }
                    if (c.Pages.Count > 0) return c;
                }
            }
            catch (Exception e) { Log.W("config illisible : " + e.Message); }
            return null;
        }
        public static bool NoSave;
        public void Save()
        {
            if (NoSave) return;
            Directory.CreateDirectory(Dir);
            var s = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var tmp = File_ + ".tmp";
            File.WriteAllText(tmp, s.Serialize(this), new UTF8Encoding(false));
            if (File.Exists(File_)) File.Replace(tmp, File_, File_ + ".bak"); else File.Move(tmp, File_);
        }
        public static void FixKeys(PageCfg p) { if (p.Keys == null || p.Keys.Length != Deck.Keys) { var k = new KeyCfg[Deck.Keys]; if (p.Keys != null) Array.Copy(p.Keys, k, Math.Min(k.Length, p.Keys.Length)); p.Keys = k; } }
        public PageCfg Find(string id) { return Pages.Find(p => p.Id == id); }
        public List<PageCfg> Roots() { return Pages.FindAll(p => !p.Folder); }
    }

    static class Log
    {
        static readonly object l = new object();
        public static void W(string m)
        {
            try
            {
                lock (l)
                {
                    Directory.CreateDirectory(Config.Dir);
                    var f = Path.Combine(Config.Dir, "elgatolink.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 300000) File.Delete(f);
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + m + "\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }
    }
}

