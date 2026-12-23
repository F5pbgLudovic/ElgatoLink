// ElgatoLink V1.00 - F5PBG 2026 - fenetre de reglages meteo (meme disposition que le panneau de StreamDeckMeteo)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ElgatoLink
{
    static class UI
    {
        public static readonly Color Bg = Color.FromArgb(45, 45, 45), Fg = Color.FromArgb(216, 216, 216), Field = Color.FromArgb(61, 61, 61), Dim = Color.FromArgb(154, 154, 154), Accent = Color.FromArgb(125, 183, 255);
        public static void Dark(Control c)
        {
            c.BackColor = Bg; c.ForeColor = Fg;
            foreach (Control x in c.Controls)
            {
                if (x is TextBox || x is ComboBox || x is NumericUpDown || x is ListBox || x is TreeView) { x.BackColor = Field; x.ForeColor = Fg; }
                else if (x is Button) { var b = (Button)x; b.FlatStyle = FlatStyle.Flat; b.BackColor = Field; b.ForeColor = Fg; b.FlatAppearance.BorderColor = Color.FromArgb(26, 26, 26); }
                else x.BackColor = Bg;
                if (x is ComboBox) ((ComboBox)x).FlatStyle = FlatStyle.Flat;
                Dark2(x);
            }
        }
        static void Dark2(Control c) { foreach (Control x in c.Controls) { if (x is TextBox || x is ComboBox || x is NumericUpDown || x is ListBox || x is TreeView) { x.BackColor = Field; x.ForeColor = Fg; } else if (x is Button) { var b = (Button)x; b.FlatStyle = FlatStyle.Flat; b.BackColor = Field; b.ForeColor = Fg; b.FlatAppearance.BorderColor = Color.FromArgb(26, 26, 26); } else { x.BackColor = Bg; x.ForeColor = Fg; } Dark2(x); } }
        public static Label Lbl(string t, int x, int y, int w = 110) { return new Label { Text = t, Left = x, Top = y + 3, Width = w, ForeColor = Dim, AutoSize = false }; }
        public static Label Head(string t, int x, int y, int w) { return new Label { Text = t, Left = x, Top = y, Width = w, Height = 20, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.FromArgb(232, 232, 232) }; }
        public static Label Hint(string t, int x, int y, int w, int h) { return new Label { Text = t, Left = x, Top = y, Width = w, Height = h, ForeColor = Color.FromArgb(138, 138, 138), Font = new Font("Segoe UI", 8) }; }
    }

    class WeatherSettingsForm : Form
    {
        static readonly string[][] Sources = {
            new[]{"best_match","Automatique (meilleure source)","A"},
            new[]{"icon_seamless","ICON (DWD, Allemagne) – comme Ventusky","M"},new[]{"ecmwf_ifs025","ECMWF IFS (Europe) – comme Ventusky","M"},new[]{"gfs_seamless","GFS (NOAA, USA) – comme Ventusky","M"},
            new[]{"meteofrance_seamless","Météo-France AROME / ARPEGE","M"},new[]{"gem_seamless","GEM (Canada)","M"},new[]{"ukmo_seamless","UK Met Office (Royaume-Uni)","M"},
            new[]{"metno_seamless","MET Norway (Norvège)","M"},new[]{"dmi_seamless","DMI HARMONIE (Danemark)","M"},new[]{"knmi_seamless","KNMI HARMONIE (Pays-Bas)","M"},
            new[]{"meteoswiss_icon_seamless","MeteoSwiss ICON (Suisse)","M"},new[]{"cma_grapes_global","CMA GRAPES (Chine)","M"},
            new[]{"meteofrance_arome_france","AROME France (1,5 km) – région","R"},new[]{"meteofrance_arpege_europe","ARPEGE Europe (Météo-France) – région","R"},new[]{"meteofrance_arpege_world","ARPEGE Monde (Météo-France)","R"},
            new[]{"icon_d2","ICON-D2 (Allemagne, Europe centrale, 2 km) – région","R"},new[]{"icon_eu","ICON-EU (Europe, 7 km) – région","R"},new[]{"icon_global","ICON Monde (DWD)","R"},
            new[]{"ukmo_uk_deterministic_2km","UK Met Office 2 km (Royaume-Uni) – région","R"},new[]{"metno_nordic","MET Norway Nordic (pays nordiques) – région","R"},new[]{"dmi_harmonie_arome_europe","DMI HARMONIE Europe – région","R"},
            new[]{"meteoswiss_icon_ch1","MeteoSwiss ICON-CH1 (Suisse, 1 km) – région","R"},new[]{"meteoswiss_icon_ch2","MeteoSwiss ICON-CH2 (Suisse, 2 km) – région","R"},new[]{"gfs_hrrr","HRRR (NOAA, USA, 3 km) – région","R"},
            new[]{"gfs_global","GFS Monde (NOAA)","R"},new[]{"gem_hrdps_continental","HRDPS (Canada, 2,5 km) – région","R"},new[]{"gem_regional","GEM régional (Amérique du Nord) – région","R"},
            new[]{"gem_global","GEM Monde (Canada)","R"},new[]{"ukmo_global_deterministic_10km","UK Met Office Monde (10 km)","R"},new[]{"ecmwf_ifs","ECMWF IFS (résolution native)","R"} };

        readonly WeatherCfg w; readonly Action onChange;
        TextBox city, lat, lon; Button go; ComboBox res, model, lead, windKind, refresh, viewTime, autoTime; Label placeLbl;
        CheckBox windOn, stormOn, blink; NumericUpDown thr; List<Dictionary<string, object>> results = new List<Dictionary<string, object>>();
        bool loading = true; static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public WeatherSettingsForm(WeatherCfg cfg, Action changed)
        {
            w = cfg; onChange = changed;
            Text = "Météo Alertes – réglages"; Width = 520; Height = 720; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9);
            var p = new Panel { Dock = DockStyle.Fill, AutoScroll = true }; Controls.Add(p);
            int y = 8, L = 12, F = 130, W = 340;
            p.Controls.Add(UI.Head("Lieu", L, y, 480)); y += 24;
            p.Controls.Add(UI.Lbl("Ville", L, y)); city = new TextBox { Left = F, Top = y, Width = 250 }; go = new Button { Text = "Chercher", Left = F + 256, Top = y - 1, Width = 84 }; p.Controls.AddRange(new Control[] { city, go }); y += 30;
            p.Controls.Add(UI.Lbl("Résultats", L, y)); res = new ComboBox { Left = F, Top = y, Width = W, DropDownStyle = ComboBoxStyle.DropDownList }; p.Controls.Add(res); y += 30;
            p.Controls.Add(UI.Lbl("Lat / Lon", L, y)); lat = new TextBox { Left = F, Top = y, Width = 90 }; lon = new TextBox { Left = F + 100, Top = y, Width = 90 }; p.Controls.AddRange(new Control[] { lat, lon }); y += 28;
            placeLbl = new Label { Left = F, Top = y, Width = W, ForeColor = Color.FromArgb(143, 209, 143), Height = 18 }; p.Controls.Add(placeLbl); y += 26;

            p.Controls.Add(UI.Head("Source des prévisions", L, y, 480)); y += 24;
            p.Controls.Add(UI.Lbl("Source", L, y)); model = new ComboBox { Left = F, Top = y, Width = W, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var s in Sources) model.Items.Add(s[1]); p.Controls.Add(model); y += 28;
            p.Controls.Add(UI.Hint("Une source « région » ne donne rien hors de sa zone : la touche affiche alors « pas de données ». Données fournies gratuitement par Open-Meteo.com.", F, y, W, 44)); y += 50;

            p.Controls.Add(UI.Head("Alertes", L, y, 480)); y += 24;
            p.Controls.Add(UI.Lbl("Prévenir", L, y)); lead = Combo(p, F, y, W, "6 h avant", "12 h avant", "18 h avant", "24 h avant", "48 h avant"); y += 28;
            p.Controls.Add(UI.Lbl("Alerte vent", L, y)); windOn = new CheckBox { Text = "activée", Left = F, Top = y, Width = 120 }; p.Controls.Add(windOn); y += 28;
            p.Controls.Add(UI.Lbl("Mesure", L, y)); windKind = Combo(p, F, y, W, "Rafales", "Vent moyen"); y += 28;
            p.Controls.Add(UI.Lbl("Seuil vent", L, y)); thr = new NumericUpDown { Left = F, Top = y, Width = 70, Minimum = 10, Maximum = 250, Increment = 5 }; p.Controls.Add(thr); p.Controls.Add(new Label { Text = "km/h", Left = F + 76, Top = y + 3, Width = 50 }); y += 28;
            p.Controls.Add(UI.Lbl("Alerte orage", L, y)); stormOn = new CheckBox { Text = "activée", Left = F, Top = y, Width = 120 }; p.Controls.Add(stormOn); y += 28;
            p.Controls.Add(UI.Lbl("Clignotement", L, y)); blink = new CheckBox { Text = "cadre qui clignote en alerte", Left = F, Top = y, Width = 240 }; p.Controls.Add(blink); y += 34;

            p.Controls.Add(UI.Head("Mise à jour", L, y, 480)); y += 24;
            p.Controls.Add(UI.Lbl("Actualiser", L, y)); refresh = Combo(p, F, y, W, "toutes les 10 min", "toutes les 15 min", "toutes les 30 min", "toutes les 60 min"); y += 28;
            p.Controls.Add(UI.Lbl("Durée d'un écran", L, y)); viewTime = Combo(p, F, y, W, "10 secondes", "15 secondes", "20 secondes", "30 secondes", "45 secondes", "1 minute", "2 minutes"); y += 28;
            p.Controls.Add(UI.Lbl("Boucle auto", L, y)); autoTime = Combo(p, F, y, W, "change toutes les 10 s", "toutes les 15 s", "toutes les 20 s", "toutes les 30 s", "toutes les 45 s", "toutes les minutes", "toutes les 2 minutes"); y += 32;
            p.Controls.Add(UI.Hint("Appui long : lance la boucle automatique des écrans. Un appui court l'arrête. En cas d'alerte, un appui sur l'écran principal l'arrête pendant 1 h.", F, y, W, 44)); y += 46;
            p.Controls.Add(UI.Hint("Appui court : écran suivant (alertes, rafales, heures, demain, pression, pluie), retour automatique au principal après la durée choisie.", F, y, W, 44)); y += 50;
            p.Controls.Add(UI.Hint("ElgatoLink " + Program.Version + " · F5PBG © 2026\r\nDonnées : Open-Meteo.com (CC BY 4.0)", F, y, W, 34));
            UI.Dark(this);

            Fill();
            go.Click += (s, e) => Search();
            city.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Search(); } };
            res.SelectionChangeCommitted += (s, e) => Pick();
            lat.Leave += (s, e) => { double v; if (double.TryParse(lat.Text.Replace(',', '.'), NumberStyles.Float, IC, out v)) { w.Lat = v; w.Set = lat.Text != "" && lon.Text != ""; if (string.IsNullOrEmpty(w.Place)) w.Place = "position manuelle"; Fill(); Save(); } };
            lon.Leave += (s, e) => { double v; if (double.TryParse(lon.Text.Replace(',', '.'), NumberStyles.Float, IC, out v)) { w.Lon = v; w.Set = lat.Text != "" && lon.Text != ""; if (string.IsNullOrEmpty(w.Place)) w.Place = "position manuelle"; Fill(); Save(); } };
            model.SelectedIndexChanged += (s, e) => { if (!loading) { w.Model = Sources[model.SelectedIndex][0]; Save(); } };
            lead.SelectedIndexChanged += (s, e) => { if (!loading) { w.Lead = new[] { 6, 12, 18, 24, 48 }[lead.SelectedIndex]; Save(); } };
            windOn.CheckedChanged += (s, e) => { if (!loading) { w.WindOn = windOn.Checked; Save(); } };
            windKind.SelectedIndexChanged += (s, e) => { if (!loading) { w.WindKind = windKind.SelectedIndex == 0 ? "gust" : "mean"; Save(); } };
            thr.ValueChanged += (s, e) => { if (!loading) { w.WindThreshold = (int)thr.Value; Save(); } };
            stormOn.CheckedChanged += (s, e) => { if (!loading) { w.StormOn = stormOn.Checked; Save(); } };
            blink.CheckedChanged += (s, e) => { if (!loading) { w.Blink = blink.Checked; Save(); } };
            refresh.SelectedIndexChanged += (s, e) => { if (!loading) { w.Refresh = new[] { 10, 15, 30, 60 }[refresh.SelectedIndex]; Save(); } };
            viewTime.SelectedIndexChanged += (s, e) => { if (!loading) { w.ViewTime = new[] { 10, 15, 20, 30, 45, 60, 120 }[viewTime.SelectedIndex]; Save(); } };
            autoTime.SelectedIndexChanged += (s, e) => { if (!loading) { w.AutoTime = new[] { 10, 15, 20, 30, 45, 60, 120 }[autoTime.SelectedIndex]; Save(); } };
        }

        static ComboBox Combo(Panel p, int x, int y, int wd, params string[] items)
        { var c = new ComboBox { Left = x, Top = y, Width = wd, DropDownStyle = ComboBoxStyle.DropDownList }; c.Items.AddRange(items); p.Controls.Add(c); return c; }
        static int Idx(int[] a, int v, int def) { int i = Array.IndexOf(a, v); return i >= 0 ? i : def; }

        void Fill()
        {
            loading = true;
            lat.Text = w.Set ? w.Lat.ToString(IC) : ""; lon.Text = w.Set ? w.Lon.ToString(IC) : "";
            placeLbl.Text = !string.IsNullOrEmpty(w.Place) ? "✔ " + w.Place : "";
            int mi = Array.FindIndex(Sources, s => s[0] == w.Model); model.SelectedIndex = mi >= 0 ? mi : 0;
            lead.SelectedIndex = Idx(new[] { 6, 12, 18, 24, 48 }, w.Lead, 3);
            windOn.Checked = w.WindOn; windKind.SelectedIndex = w.WindKind == "mean" ? 1 : 0; thr.Value = Math.Max(10, Math.Min(250, w.WindThreshold));
            stormOn.Checked = w.StormOn; blink.Checked = w.Blink;
            refresh.SelectedIndex = Idx(new[] { 10, 15, 30, 60 }, w.Refresh, 1);
            viewTime.SelectedIndex = Idx(new[] { 10, 15, 20, 30, 45, 60, 120 }, w.ViewTime, 3);
            autoTime.SelectedIndex = Idx(new[] { 10, 15, 20, 30, 45, 60, 120 }, w.AutoTime, 3);
            loading = false;
        }
        void Save() { var h = onChange; if (h != null) h(); }

        void Search()
        {
            string q = city.Text.Trim(); if (q == "") return;
            go.Enabled = false; placeLbl.Text = "Recherche…";
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<Dictionary<string, object>> list = new List<Dictionary<string, object>>(); string err = null;
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768;
                    var rq = (HttpWebRequest)WebRequest.Create("https://geocoding-api.open-meteo.com/v1/search?count=8&language=fr&name=" + Uri.EscapeDataString(q)); rq.Timeout = 15000; rq.UserAgent = "ElgatoLink";
                    string body; using (var rs = rq.GetResponse()) using (var sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) body = sr.ReadToEnd();
                    var j = new JavaScriptSerializer().DeserializeObject(body) as Dictionary<string, object>;
                    object o; if (j.TryGetValue("results", out o) && o is System.Collections.IEnumerable) foreach (var x in (System.Collections.IEnumerable)o) list.Add((Dictionary<string, object>)x);
                }
                catch (Exception e) { err = e.Message; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        go.Enabled = true; results = list; res.Items.Clear();
                        if (err != null) { placeLbl.Text = "Recherche impossible (réseau)"; return; }
                        foreach (var x in list)
                        {
                            Func<string, string> g = k => x.ContainsKey(k) && x[k] != null ? Convert.ToString(x[k], IC) : null;
                            res.Items.Add(string.Join(", ", new[] { g("name"), g("admin1"), g("country") }.Where(s => !string.IsNullOrEmpty(s))) + "  (" + Convert.ToDouble(x["latitude"], IC).ToString("F2", IC) + ", " + Convert.ToDouble(x["longitude"], IC).ToString("F2", IC) + ")");
                        }
                        if (list.Count == 0) placeLbl.Text = "Aucun résultat"; else { res.SelectedIndex = 0; Pick(); }
                    }));
                }
                catch { }
            });
        }

        void Pick()
        {
            if (res.SelectedIndex < 0 || res.SelectedIndex >= results.Count) return;
            var x = results[res.SelectedIndex];
            w.Lat = Math.Round(Convert.ToDouble(x["latitude"], IC), 4); w.Lon = Math.Round(Convert.ToDouble(x["longitude"], IC), 4); w.Set = true;
            Func<string, string> g = k => x.ContainsKey(k) && x[k] != null ? Convert.ToString(x[k], IC) : null;
            w.Place = string.Join(", ", new[] { g("name"), g("admin1") }.Where(s => !string.IsNullOrEmpty(s)));
            Fill(); Save();
        }
    }
}
