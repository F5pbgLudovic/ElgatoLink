// ElgatoLink V1.00 - F5PBG 2026 - informations sur la touche (micrologiciel) et acces aux mises a jour d'Elgato
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ElgatoLink
{
    class DeviceForm : Form
    {
        const string ElgatoExe = @"C:\Program Files\Elgato\StreamDeck\StreamDeck.exe";
        public DeviceForm(Controller c)
        {
            Text = "Stream Deck : version du micrologiciel"; Width = 520; Height = 360; StartPosition = FormStartPosition.CenterParent; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; Font = new Font("Segoe UI", 9);
            var d = c.Deck; int y = 14;
            Action<string, string> row = (a, b) => { Controls.Add(UI.Lbl(a, 14, y, 130)); Controls.Add(new Label { Left = 150, Top = y + 3, Width = 340, Text = b, ForeColor = Color.FromArgb(232, 232, 232) }); y += 26; };
            row("État", d.Connected ? "connectée" : "non détectée");
            row("Modèle", d.Connected ? "Stream Deck XL (USB " + d.Model.Replace("XL ", "") + ")" : "–");
            row("Micrologiciel", d.Connected ? (string.IsNullOrEmpty(d.Firmware) ? "illisible" : d.Firmware) : "–");
            row("Numéro de série", d.Connected ? (string.IsNullOrEmpty(d.Serial) ? "illisible" : d.Serial) : "–");
            row("App Elgato la plus récente", string.IsNullOrEmpty(FwCheck.Latest) ? "pas encore vérifiée" : FwCheck.Latest + (string.IsNullOrEmpty(FwCheck.Known) ? "" : "  (référence : " + FwCheck.Known + ")"));
            y += 6;
            Controls.Add(UI.Hint("La mise à jour du micrologiciel ne se fait que par l'application d'Elgato : son protocole n'est pas public et une erreur pourrait rendre la touche inutilisable. ElgatoLink ne le fait donc pas. Il est rarement nécessaire de le mettre à jour : ElgatoLink vérifie chaque jour si Elgato a publié une nouvelle application (qui embarque les micrologiciels) et vous prévient.", 14, y, 480, 66)); y += 74;
            var b1 = new Button { Text = "Voir les nouveautés d'Elgato (site web)", Left = 14, Top = y, Width = 250, Height = 28 };
            b1.Click += (s, e) => { try { Process.Start(new ProcessStartInfo("https://www.elgato.com/fr/fr/s/downloads") { UseShellExecute = true }); } catch { } };
            var b2 = new Button { Text = "Mettre à jour avec l'application Elgato…", Left = 14, Top = y + 34, Width = 250, Height = 28, Enabled = File.Exists(ElgatoExe) };
            b2.Click += (s, e) =>
            {
                if (MessageBox.Show("ElgatoLink va se fermer et l'application Elgato va s'ouvrir pour la mise à jour (une seule application peut piloter la touche à la fois).\r\n\r\nUne fois la mise à jour faite, fermez l'application Elgato puis relancez ElgatoLink.\r\n\r\nContinuer ?", "ElgatoLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                try { Process.Start(new ProcessStartInfo(ElgatoExe) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show("Impossible de lancer l'application Elgato : " + ex.Message); return; }
                Application.Exit();
            };
            Controls.AddRange(new Control[] { b1, b2 });
            var ok = new Button { Text = "Fermer", Left = 410, Top = y + 34, Width = 80, Height = 28, DialogResult = DialogResult.OK }; Controls.Add(ok); AcceptButton = ok;
            Height = y + 34 + 28 + 56; UI.Dark(this);
        }
    }
}
