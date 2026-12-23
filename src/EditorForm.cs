// ElgatoLink V1.00 - F5PBG 2026 - editeur des touches (grille 8x4, pages, liste d'actions, proprietes)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ElgatoLink
{
    class KeyBox : Control
    {
        public Bitmap Img; public bool Selected; public int Index;
        public KeyBox() { SetStyle(ControlStyles.Selectable, true); TabStop = true; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); Width = 92; Height = 92; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.Clear(Color.FromArgb(30, 30, 30));
            if (Img != null) g.DrawImage(Img, 2, 2, Width - 4, Height - 4);
            using (var p = new Pen(Selected ? Color.FromArgb(125, 183, 255) : Color.FromArgb(70, 70, 70), Selected ? 3 : 1)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
        }
    }

    class EditorForm : Form
    {
        readonly Controller ctl; Config cfg { get { return ctl.Cfg; } }
        PageCfg page; int sel = -1; List<PageCfg> shown = new List<PageCfg>();
        ComboBox pageBox; KeyBox[] boxes = new KeyBox[Deck.Keys]; Panel props; TreeView tree; TrackBar bright; CheckBox auto;
        KeyCfg clip; Point dragStart; bool building;

        static readonly string[] MediaNames = { "Précédent", "Lecture / Pause", "Suivant", "Arrêt", "Muet", "Volume +", "Volume −" };

        public EditorForm(Controller c)
        {
            ctl = c; Text = "ElgatoLink " + Program.Version + " – F5PBG © 2026"; Width = 1210; Height = 840; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9);
            MinimumSize = new Size(1100, 700);
            var top = new Panel { Dock = DockStyle.Top, Height = 82 }; Controls.Add(top);
            pageBox = new ComboBox { Left = 12, Top = 11, Width = 230, DropDownStyle = ComboBoxStyle.DropDownList }; top.Controls.Add(pageBox);
            int x = 252;
            foreach (var t in new[] { "+ Page", "+ Dossier", "Renommer", "Supprimer", "◀", "▶", "Monter", "Descendre", "Importer Elgato…", "Version du Stream Deck…" })
            {
                var b = new Button { Text = t, Left = x, Top = 9, Width = t.Length <= 2 ? 32 : t == "Importer Elgato…" ? 122 : t == "Version du Stream Deck…" ? 170 : t.Length >= 8 ? 88 : 66, Height = 28 }; var tt = t; b.Click += (s, e) => TopCmd(tt); top.Controls.Add(b); x += b.Width + 6;
            }
            var tip = new ToolTip();
            foreach (Control b in top.Controls) if (b is Button) tip.SetToolTip(b, TipFor(b.Text));
            top.Controls.Add(new Label { Text = "Luminosité", Left = 12, Top = 52, Width = 70, ForeColor = UI.Dim });
            bright = new TrackBar { Left = 84, Top = 46, Width = 130, Minimum = 5, Maximum = 100, TickStyle = TickStyle.None, Value = Math.Max(5, Math.Min(100, cfg.Brightness)) };
            bright.Scroll += (s, e) => ctl.SetBrightness(bright.Value); top.Controls.Add(bright);
            auto = new CheckBox { Text = "Démarrer avec Windows", Left = 240, Top = 52, Width = 170, Checked = Autostart.Get() }; auto.CheckedChanged += (s, e) => { Autostart.Set(auto.Checked); cfg.Autostart = auto.Checked; cfg.Save(); }; top.Controls.Add(auto);

            tree = new TreeView { Dock = DockStyle.Right, Width = 270, BorderStyle = BorderStyle.None, ItemHeight = 24, ShowLines = false, HideSelection = false }; Controls.Add(tree);
            var grid = new Panel { Left = 12, Top = 92, Width = Deck.Cols * 96 + 8, Height = Deck.Rows * 96 + 8 }; Controls.Add(grid);
            for (int i = 0; i < Deck.Keys; i++)
            {
                var kb = new KeyBox { Index = i, Left = (i % Deck.Cols) * 96 + 2, Top = (i / Deck.Cols) * 96 + 2, AllowDrop = true }; boxes[i] = kb; grid.Controls.Add(kb);
                kb.MouseDown += (s, e) => { var b = (KeyBox)s; b.Focus(); Select(b.Index); dragStart = e.Location; };
                kb.MouseMove += (s, e) => { var b = (KeyBox)s; if (e.Button == MouseButtons.Left && page.Keys[b.Index] != null && (Math.Abs(e.X - dragStart.X) > 6 || Math.Abs(e.Y - dragStart.Y) > 6)) b.DoDragDrop("key:" + b.Index, DragDropEffects.Move); };
                kb.DragEnter += (s, e) => { e.Effect = e.Data.GetDataPresent(DataFormats.StringFormat) ? DragDropEffects.Move : DragDropEffects.None; };
                kb.DragDrop += (s, e) => KeyDrop(((KeyBox)s).Index, (string)e.Data.GetData(DataFormats.StringFormat));
                kb.DoubleClick += (s, e) => { };
                var cm = new ContextMenuStrip(); cm.Items.Add("Copier", null, (s, e) => { if (page.Keys[kb.Index] != null) clip = page.Keys[kb.Index].Clone(); });
                cm.Items.Add("Coller", null, (s, e) => { if (clip != null) { page.Keys[kb.Index] = clip.Clone(); Changed(); Select(kb.Index); } });
                cm.Items.Add("Effacer", null, (s, e) => { page.Keys[kb.Index] = null; Changed(); Select(kb.Index); });
                kb.ContextMenuStrip = cm;
            }
            props = new Panel { Left = 12, Top = 92 + Deck.Rows * 96 + 18, AutoScroll = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            props.Width = ClientSize.Width - 270 - 24; props.Height = ClientSize.Height - props.Top - 8; Controls.Add(props);
            Resize += (s, e) => { props.Width = ClientSize.Width - 270 - 24; props.Height = Math.Max(100, ClientSize.Height - props.Top - 8); };

            Controls.SetChildIndex(top, Controls.Count - 1);
            BuildTree(); UI.Dark(this); tree.BackColor = Color.FromArgb(37, 37, 37); top.BackColor = Color.FromArgb(37, 37, 37);
            tree.ItemDrag += (s, e) => { var n = e.Item as TreeNode; if (n != null && n.Tag != null) DoDragDrop("act:" + n.Tag, DragDropEffects.Copy); };
            tree.NodeMouseDoubleClick += (s, e) => { if (e.Node.Tag != null && sel >= 0) Assign(sel, (string)e.Node.Tag); };
            pageBox.SelectedIndexChanged += (s, e) => { if (!building) ChoosePage(pageBox.SelectedIndex); };
            ctl.Changed += OnCtlChanged;
            FormClosed += (s, e) => ctl.Changed -= OnCtlChanged;
            FillPages(ctl.Current); lastSnap = Snap();
        }

        static string TipFor(string t)
        {
            switch (t)
            {
                case "+ Page": return "Ajoute une nouvelle page de touches";
                case "+ Dossier": return "Ajoute un dossier (sous-page) ouvert par une touche « Dossier »";
                case "Renommer": return "Renomme la page affichée";
                case "Supprimer": return "Supprime la page affichée";
                case "◀": return "Affiche la page précédente dans l'éditeur";
                case "▶": return "Affiche la page suivante dans l'éditeur";
                case "Monter": return "Déplace la page vers le début de la liste";
                case "Descendre": return "Déplace la page vers la fin de la liste";
                case "Importer Elgato…": return "Remplace la configuration par un profil de l'application Elgato";
                case "Version du Stream Deck…": return "Affiche le modèle, le numéro de série et la version du micrologiciel de la touche";
            }
            return null;
        }

        // ---------------- annuler / refaire (Ctrl+Z, Ctrl+Y), Suppr, Ctrl+C / Ctrl+V
        readonly List<string> undo = new List<string>(), redo = new List<string>(); string lastSnap; DateTime lastCommit = DateTime.MinValue; int lastCommitSel = -2;
        string Snap() { return new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(cfg.Pages); }
        void Commit()
        {
            var now = DateTime.Now; var s = Snap();
            if (lastSnap != null && s != lastSnap)
            {
                // les frappes successives dans un meme champ ne forment qu'une seule etape
                if (!((now - lastCommit).TotalMilliseconds < 900 && sel == lastCommitSel && undo.Count > 0)) { undo.Add(lastSnap); if (undo.Count > 100) undo.RemoveAt(0); }
                redo.Clear();
            }
            lastSnap = s; lastCommit = now; lastCommitSel = sel; cfg.Save();
        }
        void Restore(string json)
        {
            var list = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<List<PageCfg>>(json);
            foreach (var p in list) Config.FixKeys(p);
            string id = page != null ? page.Id : null; int keep = sel;
            cfg.Pages.Clear(); cfg.Pages.AddRange(list); cfg.Save(); ctl.Refresh();
            FillPages(cfg.Pages.FirstOrDefault(p => p.Id == id)); if (keep >= 0) Select(keep);
            lastSnap = json; lastCommit = DateTime.MinValue;
        }
        void Undo() { if (undo.Count == 0) return; redo.Add(Snap()); var s = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); Restore(s); }
        void Redo() { if (redo.Count == 0) return; undo.Add(Snap()); var s = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1); Restore(s); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var ac = ActiveControl; bool text = ac is TextBoxBase || ac is ComboBox || ac is NumericUpDown;
            if (!text && page != null)
            {
                if (keyData == Keys.Delete && sel >= 0) { if (page.Keys[sel] != null) { page.Keys[sel] = null; Changed(); Select(sel); } return true; }
                if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
                if (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z)) { Redo(); return true; }
                if (keyData == (Keys.Control | Keys.C) && sel >= 0 && page.Keys[sel] != null) { clip = page.Keys[sel].Clone(); return true; }
                if (keyData == (Keys.Control | Keys.V) && sel >= 0 && clip != null) { page.Keys[sel] = clip.Clone(); Changed(); Select(sel); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OnCtlChanged()
        {
            // la page affichee sur le Stream Deck a change (touche page suivante, dossier...) : l'editeur la suit
            var cur = ctl.Current;
            if (cur != null && cur != page && shown.Contains(cur))
            {
                building = true; pageBox.SelectedIndex = shown.IndexOf(cur); building = false;
                page = cur; sel = -1; RefreshPreviews(); Select(0); return;
            }
            RefreshPreviews();
        }

        // ---------------- pages
        void FillPages(PageCfg select)
        {
            building = true; pageBox.Items.Clear();
            shown = cfg.Pages.Where(p => !p.Folder).Concat(cfg.Pages.Where(p => p.Folder)).ToList();
            int n = 0; foreach (var p in shown) { if (!p.Folder) n++; pageBox.Items.Add(p.Folder ? "📁 Dossier : " + p.Name : "Page " + n + (string.IsNullOrWhiteSpace(p.Name) || p.Name == "Page " + n ? "" : " – " + p.Name)); }
            building = false;
            var idx = shown.IndexOf(select ?? shown[0]); pageBox.SelectedIndex = idx < 0 ? 0 : idx;
        }
        void ChoosePage(int i)
        {
            if (i < 0 || i >= shown.Count) return;
            page = shown[i]; sel = -1;
            if (page.Folder) { ctl.Stack.Clear(); ctl.Stack.Add(page.Id); } else { ctl.Stack.Clear(); ctl.RootIdx = cfg.Roots().IndexOf(page); }
            ctl.Redraw(); RefreshPreviews(); Select(0);
        }
        void TopCmd(string t)
        {
            switch (t)
            {
                case "+ Page": case "+ Dossier":
                    {
                        bool f = t == "+ Dossier";
                        var p = new PageCfg { Id = Guid.NewGuid().ToString(), Folder = f, Name = Ask(f ? "Nom du dossier" : "Nom de la page", f ? "Dossier " + (cfg.Pages.Count(x => x.Folder) + 1) : "Page " + (cfg.Roots().Count + 1)) };
                        if (p.Name == null) return;
                        if (f) { p.Keys[0] = new KeyCfg { Type = "back", Title = "Retour" }; cfg.Pages.Add(p); }
                        else { int at = cfg.Pages.IndexOf(cfg.Roots().Last()) + 1; cfg.Pages.Insert(at, p); }
                        Commit(); FillPages(p); break;
                    }
                case "Renommer": { var n = Ask("Nouveau nom", page.Name); if (n != null) { page.Name = n; Commit(); FillPages(page); } break; }
                case "Supprimer":
                    if (cfg.Roots().Count <= 1 && !page.Folder) { MessageBox.Show("Il faut garder au moins une page."); return; }
                    if (MessageBox.Show("Supprimer « " + page.Name + " » ?", "ElgatoLink", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                    cfg.Pages.Remove(page); Commit(); ctl.Stack.Clear(); ctl.RootIdx = 0; FillPages(null); break;
                case "◀": case "▶":
                    { int j = pageBox.SelectedIndex + (t == "◀" ? -1 : 1); if (j >= 0 && j < pageBox.Items.Count) pageBox.SelectedIndex = j; break; }
                case "Monter": case "Descendre":
                    {
                        var same = cfg.Pages.Where(p => p.Folder == page.Folder).ToList(); int ri = same.IndexOf(page), nj = ri + (t == "Monter" ? -1 : 1);
                        if (nj < 0 || nj >= same.Count) return;
                        int a = cfg.Pages.IndexOf(page), b = cfg.Pages.IndexOf(same[nj]); cfg.Pages[a] = same[nj]; cfg.Pages[b] = page; Commit(); FillPages(page); ctl.RootIdx = Math.Max(0, cfg.Roots().IndexOf(page)); break;
                    }
                case "Importer Elgato…": ImportElgato(); break;
                case "Version du Stream Deck…": using (var f = new DeviceForm(ctl)) f.ShowDialog(this); break;
            }
        }
        void ImportElgato()
        {
            var l = Importer.ListProfiles(); if (l.Count == 0) { MessageBox.Show("Aucun profil Elgato trouvé."); return; }
            var names = l.Select(d => Importer.ProfileName(d)).ToList();
            var n = Choose("Profil Elgato à importer (remplace la configuration actuelle)", names); if (n < 0) return;
            if (MessageBox.Show("Remplacer toute la configuration d'ElgatoLink par le profil « " + names[n] + " » ?", "ElgatoLink", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            try { var c = Importer.Import(l[n]); c.Brightness = cfg.Brightness; c.Save(); ctl.SetConfig(c); ctl.Stack.Clear(); FillPages(null); undo.Clear(); redo.Clear(); lastSnap = Snap(); }
            catch (Exception e) { MessageBox.Show("Import impossible : " + e.Message); }
        }
        string Ask(string prompt, string def)
        {
            using (var f = new Form { Text = prompt, Width = 360, Height = 130, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var tb = new TextBox { Left = 12, Top = 14, Width = 320, Text = def }; var ok = new Button { Text = "OK", Left = 176, Top = 48, Width = 75, DialogResult = DialogResult.OK }; var ca = new Button { Text = "Annuler", Left = 257, Top = 48, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { tb, ok, ca }); f.AcceptButton = ok; f.CancelButton = ca; UI.Dark(f);
                return f.ShowDialog(this) == DialogResult.OK && tb.Text.Trim() != "" ? tb.Text.Trim() : null;
            }
        }
        int Choose(string prompt, List<string> items)
        {
            using (var f = new Form { Text = prompt, Width = 420, Height = 150, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var cb = new ComboBox { Left = 12, Top = 14, Width = 380, DropDownStyle = ComboBoxStyle.DropDownList }; cb.Items.AddRange(items.ToArray()); cb.SelectedIndex = 0;
                var ok = new Button { Text = "OK", Left = 236, Top = 58, Width = 75, DialogResult = DialogResult.OK }; var ca = new Button { Text = "Annuler", Left = 317, Top = 58, Width = 75, DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { cb, ok, ca }); f.AcceptButton = ok; f.CancelButton = ca; UI.Dark(f);
                return f.ShowDialog(this) == DialogResult.OK ? cb.SelectedIndex : -1;
            }
        }

        // ---------------- liste d'actions
        void BuildTree()
        {
            Action<TreeNode, string, string> add = (parent, text, tag) => parent.Nodes.Add(new TreeNode(text) { Tag = tag });
            var sys = new TreeNode("Système");
            add(sys, "Ouvrir une application", "app"); add(sys, "Ouvrir (fichier / dossier)", "open"); add(sys, "Site web", "website"); add(sys, "Commande réseau (HTTP / UDP / TCP)", "net"); add(sys, "Raccourci clavier", "hotkey"); add(sys, "Texte", "text");
            var mm = new TreeNode("Multimédia"); for (int i = 0; i < MediaNames.Length; i++) add(mm, MediaNames[i], "media:" + i); sys.Nodes.Add(mm);
            add(sys, "Luminosité +", "brightness:0"); add(sys, "Luminosité −", "brightness:1"); add(sys, "Veille", "sleep");
            var nav = new TreeNode("Navigation"); add(nav, "Page suivante", "next"); add(nav, "Page précédente", "prev"); add(nav, "Dossier", "folder"); add(nav, "Retour au dossier parent", "back");
            var ob = new TreeNode("OBS Studio"); foreach (var oc in ObsKey.Commands) add(ob, oc[1], "obs:" + oc[0]);
            var ma = new TreeNode("Multi-action"); add(ma, "Multi-action", "multi");
            var wt = new TreeNode("Météo F5PBG"); add(wt, "Météo Alertes", "weather");
            tree.Nodes.AddRange(new[] { sys, nav, ob, ma, wt }); tree.ExpandAll();
        }

        void KeyDrop(int to, string data)
        {
            if (data.StartsWith("act:")) Assign(to, data.Substring(4));
            else if (data.StartsWith("key:"))
            {
                int from = int.Parse(data.Substring(4)); if (from == to) return;
                var t = page.Keys[to]; page.Keys[to] = page.Keys[from]; page.Keys[from] = t; Changed(); Select(to);
            }
        }

        void Assign(int i, string tag)
        {
            var parts = tag.Split(':'); var k = new KeyCfg { Type = parts[0] };
            if (parts.Length > 1) { if (k.Type == "obs") { k.Path = parts[1]; k.Title = ObsKey.Commands.First(c => c[0] == parts[1])[2]; k.Args = ""; } else k.Idx = int.Parse(parts[1]); }
            switch (k.Type)
            {
                case "app": k.Title = "Application"; break;
                case "open": k.Title = "Ouvrir"; break;
                case "website": k.Title = "Site web"; break;
                case "net": k.Title = "Réseau"; k.Path = "http"; k.Exec = ""; break;
                case "hotkey": k.Title = "Raccourci"; break;
                case "text": k.Title = "Texte"; break;
                case "media": k.Title = MediaNames[Math.Max(0, Math.Min(6, k.Idx))]; break;
                case "brightness": k.Title = k.Idx == 0 ? "Plus clair" : "Plus sombre"; break;
                case "sleep": k.Title = "Veille"; break;
                case "next": k.Title = "Suivant"; break;
                case "prev": k.Title = "Précédent"; break;
                case "folder": k.Title = "Dossier"; var f = cfg.Pages.FirstOrDefault(p => p.Folder); if (f != null) k.Target = f.Id; break;
                case "back": k.Title = "Retour"; break;
                case "multi": k.Title = "Multi-action"; break;
                case "weather": k.Title = ""; k.Weather = new WeatherCfg(); break;
            }
            page.Keys[i] = k; Changed(); Select(i);
        }

        // ---------------- grille
        void Changed() { Commit(); ctl.Refresh(); RefreshPreviews(); }

        void RefreshPreviews()
        {
            if (page == null) return;
            for (int i = 0; i < Deck.Keys; i++) { var old = boxes[i].Img; boxes[i].Img = ctl.Preview(page.Keys[i]); boxes[i].Selected = i == sel; boxes[i].Invalidate(); if (old != null) old.Dispose(); }
        }

        void Select(int i)
        {
            sel = i; for (int j = 0; j < Deck.Keys; j++) { boxes[j].Selected = j == i; boxes[j].Invalidate(); }
            BuildProps();
        }

        // ---------------- proprietes
        void BuildProps()
        {
            props.SuspendLayout();
            foreach (Control c in props.Controls.Cast<Control>().ToList()) { props.Controls.Remove(c); c.Dispose(); }
            if (sel < 0 || page == null) { props.ResumeLayout(); return; }
            var k = page.Keys[sel]; int y = 4, L = 4, F = 120, W = 560;
            props.Controls.Add(UI.Head("Touche " + (sel / Deck.Cols + 1) + "," + (sel % Deck.Cols + 1) + "  –  " + (k == null ? "vide (double-cliquez une action à droite, ou glissez-la ici)" : TypeName(k.Type)), L, y, 800)); y += 28;
            if (k != null)
            {
                switch (k.Type)
                {
                    case "app":
                        y = PathRow(k, "Application", L, F, y, W, true); y = TextRow("Arguments", L, F, y, W, k.Args, v => { k.Args = v; Changed2(); }); break;
                    case "open": y = PathRow(k, "Fichier / dossier", L, F, y, W, false); break;
                    case "net":
                        {
                            props.Controls.Add(UI.Lbl("Protocole", L, y)); var pc = new ComboBox { Left = F, Top = y, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList }; pc.Items.AddRange(new[] { "http", "udp", "tcp" });
                            pc.SelectedIndex = Math.Max(0, pc.Items.IndexOf(k.Path ?? "http")); pc.SelectedIndexChanged += (s, ev) => { k.Path = (string)pc.SelectedItem; Changed2(); BuildProps(); }; props.Controls.Add(pc); y += 30;
                            bool http = (k.Path ?? "http") == "http";
                            y = TextRow(http ? "Adresse (URL)" : "Hôte:port", L, F, y, W, k.Exec, v => { k.Exec = v; Changed2(); });
                            props.Controls.Add(UI.Lbl(http ? "Contenu (POST)" : "Message", L, y, 110)); var nb = new TextBox { Left = F, Top = y, Width = W, Height = 60, Multiline = true, Text = k.Text }; nb.TextChanged += (s, ev) => { k.Text = nb.Text; Changed2(); }; props.Controls.Add(nb); y += 68;
                            if (!http) { var en = new CheckBox { Text = "ajouter une fin de ligne (CR LF)", Left = F, Top = y, Width = 260, Checked = k.Enter }; en.CheckedChanged += (s, ev) => { k.Enter = en.Checked; Changed2(); }; props.Controls.Add(en); y += 30; }
                            else { props.Controls.Add(UI.Hint("Sans contenu : requête GET. Avec contenu : requête POST (JSON si le texte commence par {).", F, y, 480, 30)); y += 34; }
                            break;
                        }
                    case "website": y = TextRow("Adresse (URL)", L, F, y, W, k.Path, v => { k.Path = v; Changed2(); }); break;
                    case "text":
                        {
                            props.Controls.Add(UI.Lbl("Texte à saisir", L, y, 110)); var tb = new TextBox { Left = F, Top = y, Width = W, Height = 60, Multiline = true, Text = k.Text }; tb.TextChanged += (s, e) => { k.Text = tb.Text; Changed2(); }; props.Controls.Add(tb); y += 68;
                            var en = new CheckBox { Text = "puis appuyer sur Entrée", Left = F, Top = y, Width = 220, Checked = k.Enter }; en.CheckedChanged += (s, e) => { k.Enter = en.Checked; Changed2(); }; props.Controls.Add(en); y += 30; break;
                        }
                    case "media":
                        { props.Controls.Add(UI.Lbl("Commande", L, y)); var cb = new ComboBox { Left = F, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList }; cb.Items.AddRange(MediaNames); cb.SelectedIndex = Math.Max(0, Math.Min(6, k.Idx)); cb.SelectedIndexChanged += (s, e) => { k.Idx = cb.SelectedIndex; Changed2(); }; props.Controls.Add(cb); y += 30; break; }
                    case "brightness":
                        { props.Controls.Add(UI.Lbl("Sens", L, y)); var cb = new ComboBox { Left = F, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList }; cb.Items.AddRange(new[] { "Plus lumineux", "Moins lumineux" }); cb.SelectedIndex = k.Idx == 0 ? 0 : 1; cb.SelectedIndexChanged += (s, e) => { k.Idx = cb.SelectedIndex; Changed2(); }; props.Controls.Add(cb); y += 30; break; }
                    case "folder":
                        {
                            props.Controls.Add(UI.Lbl("Dossier", L, y)); var cb = new ComboBox { Left = F, Top = y, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
                            var fl = cfg.Pages.Where(p => p.Folder).ToList(); foreach (var p in fl) cb.Items.Add(p.Name); cb.SelectedIndex = Math.Max(0, fl.FindIndex(p => p.Id == k.Target));
                            cb.SelectedIndexChanged += (s, e) => { if (cb.SelectedIndex >= 0) { k.Target = fl[cb.SelectedIndex].Id; Changed2(); } }; props.Controls.Add(cb);
                            props.Controls.Add(UI.Hint("Créez un dossier avec « + Dossier » en haut, puis choisissez-le ici.", F + 270, y + 3, 280, 30)); y += 32; break;
                        }
                    case "hotkey": y = HotkeyRows(k, L, F, y, W); break;
                    case "obs": y = ObsRows(k, L, F, y, W); break;
                    case "multi": y = MultiRows(k, L, F, y, W); break;
                    case "weather":
                        {
                            var w = k.Weather ?? (k.Weather = new WeatherCfg());
                            props.Controls.Add(UI.Lbl("Lieu", L, y)); props.Controls.Add(new Label { Left = F, Top = y + 3, Width = 400, Text = w.Set ? w.Place : "non choisi", ForeColor = UI.Accent });
                            var bt = new Button { Text = "Réglages météo…", Left = F + 410, Top = y - 2, Width = 130, Height = 26 };
                            bt.Click += (s, e) => { using (var f = new WeatherSettingsForm(w, () => { Commit(); ctl.Refresh(); })) f.ShowDialog(this); BuildProps(); RefreshPreviews(); };
                            props.Controls.Add(bt); y += 34;
                            props.Controls.Add(UI.Hint("Appui court : écran suivant. Appui long : boucle automatique. En alerte, un appui sur l'écran principal arrête l'alerte 1 h.", F, y, 560, 30)); y += 34; break;
                        }
                }
                if (k.Type != "weather" && k.Type != "next" && k.Type != "prev" && k.Type != "back" || true) y = AppearanceRows(k, L, F, y, W);
            }
            props.ResumeLayout(); UI.Dark(props);
        }

        void Changed2() { Commit(); ctl.Refresh(); RefreshPreviews(); }

        static string TypeName(string t)
        {
            switch (t)
            {
                case "app": return "Ouvrir une application"; case "open": return "Ouvrir"; case "website": return "Site web"; case "net": return "Commande réseau"; case "hotkey": return "Raccourci clavier"; case "text": return "Texte";
                case "media": return "Multimédia"; case "brightness": return "Luminosité"; case "sleep": return "Veille"; case "next": return "Page suivante"; case "prev": return "Page précédente";
                case "folder": return "Dossier"; case "back": return "Retour au dossier parent"; case "multi": return "Multi-action"; case "weather": return "Météo Alertes"; case "obs": return "OBS Studio"; case "delay": return "Délai";
            }
            return t;
        }

        int TextRow(string label, int L, int F, int y, int W, string val, Action<string> set)
        {
            props.Controls.Add(UI.Lbl(label, L, y)); var tb = new TextBox { Left = F, Top = y, Width = W, Text = val ?? "" }; tb.TextChanged += (s, e) => set(tb.Text); props.Controls.Add(tb); return y + 30;
        }
        int PathRow(KeyCfg k, string label, int L, int F, int y, int W, bool exe)
        {
            props.Controls.Add(UI.Lbl(label, L, y)); var tb = new TextBox { Left = F, Top = y, Width = W - 90, Text = k.Path ?? "" };
            tb.TextChanged += (s, e) => { k.Path = tb.Text; k.Exec = null; Changed2(); }; props.Controls.Add(tb);
            var b = new Button { Text = "Parcourir…", Left = F + W - 84, Top = y - 1, Width = 84, Height = 26 };
            b.Click += (s, e) =>
            {
                if (exe) { using (var d = new OpenFileDialog { Filter = "Applications (*.exe)|*.exe|Tous les fichiers|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) { tb.Text = d.FileName; if (string.IsNullOrEmpty(k.Title) || k.Title == "Application") { k.Title = Path.GetFileNameWithoutExtension(d.FileName); } } }
                else { using (var d = new OpenFileDialog { CheckFileExists = false, Filter = "Tous les fichiers|*.*" }) if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.FileName; }
            };
            props.Controls.Add(b); return y + 30;
        }

        string HkText(Hotkey h) { return (h.Win ? "Win+" : "") + (h.Ctrl ? "Ctrl+" : "") + (h.Alt ? "Alt+" : "") + (h.Shift ? "Maj+" : "") + ((Keys)h.Vk).ToString(); }

        int HotkeyRows(KeyCfg k, int L, int F, int y, int W)
        {
            props.Controls.Add(UI.Lbl("Raccourcis", L, y)); var lb = new ListBox { Left = F, Top = y, Width = 260, Height = 70 };
            Action fill = () => { lb.Items.Clear(); foreach (var h in k.Hotkeys) lb.Items.Add(HkText(h)); }; fill(); props.Controls.Add(lb);
            var cap = new TextBox { Left = F + 272, Top = y, Width = 200, ReadOnly = true, Text = "Cliquez ici puis tapez…" }; Hotkey cur = null; var win = new CheckBox { Text = "+ Windows", Left = F + 272, Top = y + 28, Width = 100 };
            cap.KeyDown += (s, e) =>
            {
                e.SuppressKeyPress = true; e.Handled = true;
                if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) return;
                cur = new Hotkey { Vk = (int)e.KeyCode, Ctrl = e.Control, Shift = e.Shift, Alt = e.Alt, Win = win.Checked }; cap.Text = HkText(cur);
            };
            var add = new Button { Text = "Ajouter", Left = F + 272, Top = y + 54, Width = 90, Height = 26 }; add.Click += (s, e) => { if (cur != null) { cur.Win = win.Checked; k.Hotkeys.Add(cur); cur = null; cap.Text = "Cliquez ici puis tapez…"; fill(); Changed2(); } };
            var del = new Button { Text = "Retirer", Left = F + 370, Top = y + 54, Width = 90, Height = 26 }; del.Click += (s, e) => { if (lb.SelectedIndex >= 0) { k.Hotkeys.RemoveAt(lb.SelectedIndex); fill(); Changed2(); } };
            props.Controls.AddRange(new Control[] { cap, win, add, del }); return y + 88;
        }

        int ObsRows(KeyCfg k, int L, int F, int y, int W)
        {
            ObsClient.EnsureStarted();
            props.Controls.Add(UI.Lbl("Commande", L, y)); var cmd = new ComboBox { Left = F, Top = y, Width = 340, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (var c in ObsKey.Commands) cmd.Items.Add(c[1]); cmd.SelectedIndex = Math.Max(0, Array.FindIndex(ObsKey.Commands, c => c[0] == k.Path));
            cmd.SelectedIndexChanged += (s, e) => { var c = ObsKey.Commands[cmd.SelectedIndex]; bool wasDefault = ObsKey.Commands.Any(x => x[2] == k.Title); k.Path = c[0]; k.Args = ""; if (wasDefault || string.IsNullOrEmpty(k.Title)) k.Title = c[2]; Changed2(); BuildProps(); };
            props.Controls.Add(cmd);
            var st = new Label { Left = F + 350, Top = y + 3, Width = 220, ForeColor = ObsClient.Connected ? Color.FromArgb(143, 209, 143) : Color.FromArgb(245, 158, 11), Text = ObsClient.Connected ? "● OBS connecté" : "● OBS non connecté" }; props.Controls.Add(st);
            var rb = new Button { Text = "Réglages OBS…", Left = F + 350, Top = y + 26, Width = 130, Height = 26 }; rb.Click += (s, e) => { using (var f = new ObsSettingsForm(cfg)) f.ShowDialog(this); BuildProps(); }; props.Controls.Add(rb);
            y += 34;
            Func<string, int, ComboBox> combo = (label, yy) => { props.Controls.Add(UI.Lbl(label, L, yy)); var cb = new ComboBox { Left = F, Top = yy, Width = 340, DropDownStyle = ComboBoxStyle.DropDown }; props.Controls.Add(cb); return cb; };
            if (k.Path == "scene" || k.Path == "mute")
            {
                var cb = combo(k.Path == "scene" ? "Scène" : "Source audio", y); cb.Text = k.Args ?? "";
                cb.TextChanged += (s, e) => { k.Args = cb.Text; Changed2(); };
                Action<List<string>> fill = l => { var t = cb.Text; cb.Items.Clear(); foreach (var x in l) cb.Items.Add(x); cb.Text = t; };
                var rf = new Button { Text = "Actualiser", Left = F + 350, Top = y - 1, Width = 100, Height = 26 };
                rf.Click += (s, e) => { if (!ObsClient.Connected) { MessageBox.Show("OBS n'est pas connecté : lancez OBS et vérifiez les réglages OBS."); return; } if (k.Path == "scene") ObsClient.ListScenes(fill); else ObsClient.ListInputs(fill); };
                props.Controls.Add(rf); if (ObsClient.Connected) { if (k.Path == "scene") ObsClient.ListScenes(fill); else ObsClient.ListInputs(fill); }
                y += 32;
            }
            else if (k.Path == "sceneitem")
            {
                var sp = (k.Args ?? "").Split('|'); var sc = combo("Scène", y); sc.Text = sp[0]; y += 30; var so = combo("Source", y); so.Text = sp.Length > 1 ? sp[1] : ""; y += 30;
                Action upd = () => { k.Args = sc.Text + "|" + so.Text; Changed2(); }; sc.TextChanged += (s, e) => upd(); so.TextChanged += (s, e) => upd();
                if (ObsClient.Connected)
                {
                    ObsClient.ListScenes(l => { var t = sc.Text; sc.Items.Clear(); foreach (var x in l) sc.Items.Add(x); sc.Text = t; });
                    sc.SelectedIndexChanged += (s, e) => ObsClient.ListSceneItems(sc.Text, l => { var t = so.Text; so.Items.Clear(); foreach (var x in l) so.Items.Add(x); });
                    if (sc.Text != "") ObsClient.ListSceneItems(sc.Text, l => { var t = so.Text; so.Items.Clear(); foreach (var x in l) so.Items.Add(x); so.Text = t; });
                }
            }
            else if (k.Path == "target")
            {
                props.Controls.Add(UI.Lbl("Cible OBSLink", L, y)); var tc = new ComboBox { Left = F, Top = y, Width = 340, DropDownStyle = ComboBoxStyle.DropDown };
                var ids = new List<string>(); lock (ObsClient.TargetNames) foreach (var kv in ObsClient.TargetNames) { ids.Add(kv.Key); tc.Items.Add(kv.Value + "  (" + kv.Key + ")"); }
                tc.Text = k.Args ?? ""; int cur = ids.IndexOf(k.Args ?? ""); if (cur >= 0) tc.SelectedIndex = cur;
                tc.SelectedIndexChanged += (s, ev) => { if (tc.SelectedIndex >= 0) { k.Args = ids[tc.SelectedIndex]; Changed2(); } };
                tc.TextChanged += (s, ev) => { if (tc.SelectedIndex < 0) { k.Args = tc.Text.Trim(); Changed2(); } };
                props.Controls.Add(tc); y += 32;
                props.Controls.Add(UI.Hint(ids.Count > 0 ? "Appui court = démarrer / arrêter, appui long = arrêter. L'état affiché est l'état réel d'OBSLink." : "La liste vient d'OBSLink 1.13 ou plus récent (lancé dans OBS). Sinon saisissez l'identifiant de la cible ; l'état affiché sera alors celui demandé par ElgatoLink.", F, y - 6, 560, 44)); y += 40;
            }
            else if (k.Path == "hotkey")
            {
                y = TextRow("Nom du raccourci", L, F, y, 340, k.Args, v => { k.Args = v; Changed2(); });
                props.Controls.Add(UI.Hint("Exemples : OBSBasic.StartRecording, OBSBasic.SelectScene, libobs.mute… (voir OBS > Paramètres > Raccourcis).", F, y - 6, 560, 30)); y += 26;
            }
            props.Controls.Add(UI.Hint("Dans OBS : Outils > Réglages du serveur WebSocket > Activer. Le mot de passe se saisit dans « Réglages OBS… ».", F, y, 560, 30)); y += 32;
            return y;
        }

        int MultiRows(KeyCfg k, int L, int F, int y, int W)
        {
            props.Controls.Add(UI.Lbl("Étapes", L, y)); var lb = new ListBox { Left = F, Top = y, Width = 330, Height = 110 };
            Action fill = () => { int s0 = lb.SelectedIndex; lb.Items.Clear(); foreach (var s in k.Steps) lb.Items.Add(StepText(s)); if (s0 >= 0 && s0 < lb.Items.Count) lb.SelectedIndex = s0; }; fill(); props.Controls.Add(lb);
            int bx = F + 342, by = y;
            Func<string, int, Button> mk = (t, w) => { var b = new Button { Text = t, Left = bx, Top = by, Width = w, Height = 26 }; props.Controls.Add(b); by += 28; return b; };
            mk("+ Raccourci", 130).Click += (s, e) => { using (var f = new HotkeyDialog()) if (f.ShowDialog(this) == DialogResult.OK) { k.Steps.Add(new KeyCfg { Type = "hotkey", Hotkeys = { f.Result } }); fill(); Changed2(); } };
            mk("+ Délai (ms)", 130).Click += (s, e) => { var v = Ask("Délai en millisecondes", "500"); int n; if (v != null && int.TryParse(v, out n)) { k.Steps.Add(new KeyCfg { Type = "delay", Idx = n }); fill(); Changed2(); } };
            mk("+ Application", 130).Click += (s, e) => { using (var d = new OpenFileDialog { Filter = "Applications (*.exe)|*.exe" }) if (d.ShowDialog(this) == DialogResult.OK) { k.Steps.Add(new KeyCfg { Type = "app", Path = d.FileName }); fill(); Changed2(); } };
            mk("+ Texte", 130).Click += (s, e) => { var v = Ask("Texte à saisir", ""); if (v != null) { k.Steps.Add(new KeyCfg { Type = "text", Text = v }); fill(); Changed2(); } };
            var bx2 = F + 482; by = y;
            Func<string, Button> mk2 = t => { var b = new Button { Text = t, Left = bx2, Top = by, Width = 90, Height = 26 }; props.Controls.Add(b); by += 28; return b; };
            mk2("Monter").Click += (s, e) => { int i = lb.SelectedIndex; if (i > 0) { var t = k.Steps[i]; k.Steps[i] = k.Steps[i - 1]; k.Steps[i - 1] = t; fill(); lb.SelectedIndex = i - 1; Changed2(); } };
            mk2("Descendre").Click += (s, e) => { int i = lb.SelectedIndex; if (i >= 0 && i < k.Steps.Count - 1) { var t = k.Steps[i]; k.Steps[i] = k.Steps[i + 1]; k.Steps[i + 1] = t; fill(); lb.SelectedIndex = i + 1; Changed2(); } };
            mk2("Supprimer").Click += (s, e) => { int i = lb.SelectedIndex; if (i >= 0) { k.Steps.RemoveAt(i); fill(); Changed2(); } };
            return y + 120;
        }
        string StepText(KeyCfg s)
        {
            switch (s.Type)
            {
                case "hotkey": return "Raccourci : " + string.Join(", ", s.Hotkeys.Select(HkText));
                case "delay": return "Délai : " + s.Idx + " ms";
                case "app": return "Ouvrir : " + Path.GetFileName(s.Path ?? "");
                case "text": return "Texte : " + s.Text;
                case "website": return "Site : " + s.Path;
                case "net": return "Réseau " + s.Path + " : " + s.Exec;
                case "media": return "Multimédia : " + MediaNames[Math.Max(0, Math.Min(6, s.Idx))];
            }
            return TypeName(s.Type);
        }

        int AppearanceRows(KeyCfg k, int L, int F, int y, int W)
        {
            y += 6; props.Controls.Add(UI.Head("Apparence", L, y, 300)); y += 24;
            if (k.Type != "weather")
            {
                props.Controls.Add(UI.Lbl("Titre", L, y)); var tb = new TextBox { Left = F, Top = y, Width = 200, Height = 52, Multiline = true, Text = (k.Title ?? "").Replace("\n", "\r\n") }; tb.TextChanged += (s, e) => { k.Title = tb.Text.Replace("\r\n", "\n"); Changed2(); }; props.Controls.Add(tb);
                var sh = new CheckBox { Text = "afficher le titre", Left = F + 212, Top = y, Width = 130, Checked = k.ShowTitle }; sh.CheckedChanged += (s, e) => { k.ShowTitle = sh.Checked; Changed2(); }; props.Controls.Add(sh);
                var al = new ComboBox { Left = F + 212, Top = y + 28, Width = 100, DropDownStyle = ComboBoxStyle.DropDownList }; al.Items.AddRange(new[] { "haut", "milieu", "bas" }); al.SelectedIndex = k.Align == "top" ? 0 : k.Align == "middle" ? 1 : 2; al.SelectedIndexChanged += (s, e) => { k.Align = new[] { "top", "middle", "bottom" }[al.SelectedIndex]; Changed2(); }; props.Controls.Add(al);
                var fs = new NumericUpDown { Left = F + 322, Top = y + 28, Width = 56, Minimum = 6, Maximum = 40, Value = Math.Max(6, Math.Min(40, k.FontSize)) }; fs.ValueChanged += (s, e) => { k.FontSize = (int)fs.Value; Changed2(); }; props.Controls.Add(fs);
                var cb = new Button { Text = "Couleur", Left = F + 388, Top = y + 27, Width = 70, Height = 26 }; cb.Click += (s, e) => { using (var d = new ColorDialog { Color = KeyRender.Col(k.TitleColor, Color.White) }) if (d.ShowDialog(this) == DialogResult.OK) { k.TitleColor = ColorTranslator.ToHtml(d.Color); Changed2(); } }; props.Controls.Add(cb);
                y += 62;
                props.Controls.Add(UI.Lbl("Image", L, y)); var bi = new Button { Text = "Choisir une image…", Left = F, Top = y - 1, Width = 150, Height = 26 };
                bi.Click += (s, e) =>
                {
                    using (var d = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|Tous|*.*" })
                        if (d.ShowDialog(this) == DialogResult.OK)
                        {
                            try { Directory.CreateDirectory(Config.ImgDir); var name = Guid.NewGuid().ToString("N").Substring(0, 12) + ".png"; using (var im = Image.FromFile(d.FileName)) using (var bm = new Bitmap(im, 144, 144)) bm.Save(Path.Combine(Config.ImgDir, name), System.Drawing.Imaging.ImageFormat.Png); k.Image = name; Changed2(); BuildProps(); }
                            catch (Exception ex) { MessageBox.Show("Image illisible : " + ex.Message); }
                        }
                };
                var br = new Button { Text = "Retirer l'image", Left = F + 158, Top = y - 1, Width = 110, Height = 26, Enabled = !string.IsNullOrEmpty(k.Image) }; br.Click += (s, e) => { k.Image = null; Changed2(); BuildProps(); };
                props.Controls.AddRange(new Control[] { bi, br }); y += 30;
            }
            return y;
        }
    }

    class ObsSettingsForm : Form
    {
        public ObsSettingsForm(Config cfg)
        {
            Text = "OBS Studio : réglages de la liaison"; Width = 440; Height = 260; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; Font = new Font("Segoe UI", 9);
            var o = cfg.Obs ?? new ObsCfg();
            Controls.Add(UI.Lbl("Adresse", 14, 16, 90)); var host = new TextBox { Left = 110, Top = 14, Width = 160, Text = o.Host }; Controls.Add(host);
            Controls.Add(UI.Lbl("Port", 14, 46, 90)); var port = new NumericUpDown { Left = 110, Top = 44, Width = 80, Minimum = 1, Maximum = 65535, Value = Math.Max(1, Math.Min(65535, o.Port)) }; Controls.Add(port);
            Controls.Add(UI.Lbl("Mot de passe", 14, 76, 90)); var pw = new TextBox { Left = 110, Top = 74, Width = 160, UseSystemPasswordChar = true, Text = o.Plain }; Controls.Add(pw);
            var info = new Label { Left = 14, Top = 108, Width = 400, Height = 44, ForeColor = UI.Dim, Text = "OBS 28 ou plus : Outils > Réglages du serveur WebSocket > Activer le serveur (port 4455 par défaut). Le mot de passe est enregistré en clair dans la configuration d'ElgatoLink (sur votre compte Windows)." }; Controls.Add(info);
            var st = new Label { Left = 14, Top = 158, Width = 400, ForeColor = Color.FromArgb(232, 232, 232), Text = ObsClient.Connected ? "● OBS connecté" : "● OBS non connecté" }; Controls.Add(st);
            var test = new Button { Text = "Enregistrer et tester", Left = 14, Top = 184, Width = 150, Height = 28 }; var close = new Button { Text = "Fermer", Left = 330, Top = 184, Width = 80, Height = 28, DialogResult = DialogResult.OK };
            var tm = new Timer { Interval = 400 }; int n = 0;
            tm.Tick += (s, e) => { n++; if (ObsClient.Connected) { st.Text = "● OBS connecté"; tm.Stop(); } else if (n > 12) { st.Text = "● Non connecté" + (string.IsNullOrEmpty(ObsClient.LastError) ? "" : " : " + ObsClient.LastError); tm.Stop(); } };
            test.Click += (s, e) => { cfg.Obs = new ObsCfg { Host = host.Text.Trim(), Port = (int)port.Value, Plain = pw.Text }; cfg.Save(); ObsClient.EnsureStarted(); ObsClient.Reconfigure(); st.Text = "Connexion…"; n = 0; tm.Start(); };
            Controls.AddRange(new Control[] { test, close }); AcceptButton = close; UI.Dark(this); FormClosed += (s, e) => tm.Dispose();
        }
    }

    class HotkeyDialog : Form
    {
        public Hotkey Result;
        public HotkeyDialog()
        {
            Text = "Raccourci clavier"; Width = 360; Height = 150; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            var tb = new TextBox { Left = 12, Top = 14, Width = 320, ReadOnly = true, Text = "Cliquez ici puis tapez la combinaison…" }; var win = new CheckBox { Text = "+ touche Windows", Left = 12, Top = 44, Width = 160 };
            var ok = new Button { Text = "OK", Left = 176, Top = 72, Width = 75, DialogResult = DialogResult.OK, Enabled = false }; var ca = new Button { Text = "Annuler", Left = 257, Top = 72, Width = 75, DialogResult = DialogResult.Cancel };
            tb.KeyDown += (s, e) =>
            {
                e.SuppressKeyPress = true; if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu) return;
                Result = new Hotkey { Vk = (int)e.KeyCode, Ctrl = e.Control, Shift = e.Shift, Alt = e.Alt, Win = win.Checked };
                tb.Text = (win.Checked ? "Win+" : "") + (e.Control ? "Ctrl+" : "") + (e.Alt ? "Alt+" : "") + (e.Shift ? "Maj+" : "") + e.KeyCode; ok.Enabled = true;
            };
            win.CheckedChanged += (s, e) => { if (Result != null) { Result.Win = win.Checked; } };
            Controls.AddRange(new Control[] { tb, win, ok, ca }); AcceptButton = ok; CancelButton = ca; UI.Dark(this);
        }
    }

    static class Autostart
    {
        const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool Get() { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("ElgatoLink") != null; }
        public static void Set(bool on)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run, true))
            {
                if (k == null) return;
                if (on) k.SetValue("ElgatoLink", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("ElgatoLink", false);
            }
        }
    }
}

