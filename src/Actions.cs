// ElgatoLink V1.00 - F5PBG 2026 - execution des actions
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace ElgatoLink
{
    static class Actions
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int size);
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; [FieldOffset(8)] public long pad1, pad2; }

        const int UP = 2, EXT = 1;
        static readonly int[] Ext = { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2D, 0x2E, 0x5B, 0x5C, 0xA3, 0xA5 };

        static void Key(int vk, bool up)
        {
            int f = (up ? UP : 0) | (Ext.Contains(vk) ? EXT : 0);
            keybd_event((byte)vk, 0, f, UIntPtr.Zero);
        }

        public static void SendHotkey(Hotkey h)
        {
            if (h.Win) Key(0x5B, false); if (h.Ctrl) Key(0x11, false); if (h.Alt) Key(0x12, false); if (h.Shift) Key(0x10, false);
            Key(h.Vk, false); Key(h.Vk, true);
            if (h.Shift) Key(0x10, true); if (h.Alt) Key(0x12, true); if (h.Ctrl) Key(0x11, true); if (h.Win) Key(0x5B, true);
        }

        public static void TypeText(string t, bool enter)
        {
            var list = new System.Collections.Generic.List<INPUT>();
            foreach (char c in t)
            {
                foreach (uint fl in new uint[] { 4, 4 | 2 })
                { var i = new INPUT { type = 1 }; i.ki = new KEYBDINPUT { vk = 0, scan = c, flags = fl }; list.Add(i); }
            }
            if (list.Count > 0) SendInput((uint)list.Count, list.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            if (enter) { Key(0x0D, false); Key(0x0D, true); }
        }

        static readonly int[] MediaVk = { 0xB1, 0xB3, 0xB0, 0xB2, 0xAD, 0xAF, 0xAE }; // prec, lecture, suiv, stop, muet, vol+, vol-

        public static void OpenApp(KeyCfg k)
        {
            try
            {
                string p = k.Path ?? "";
                if (p.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) { Process.Start("explorer.exe", p); return; }
                if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(k.Args) && File.Exists(p))
                {
                    string name = Path.GetFileNameWithoutExtension(p);
                    foreach (var pr in Process.GetProcessesByName(name))
                    {
                        try { if (pr.MainWindowHandle != IntPtr.Zero) { if (IsIconic(pr.MainWindowHandle)) ShowWindow(pr.MainWindowHandle, 9); SetForegroundWindow(pr.MainWindowHandle); return; } } catch { }
                    }
                }
                var psi = new ProcessStartInfo(p) { UseShellExecute = true };
                if (!string.IsNullOrWhiteSpace(k.Args)) psi.Arguments = k.Args;
                try { psi.WorkingDirectory = Path.GetDirectoryName(p); } catch { }
                Process.Start(psi);
            }
            catch (Exception e) { Log.W("ouverture impossible : " + k.Path + " : " + e.Message); }
        }

        // commande reseau : http (GET, ou POST si un contenu est fourni), udp ou tcp (texte, avec fin de ligne en option)
        static void NetSend(KeyCfg k)
        {
            string proto = k.Path ?? "http", addr = (k.Exec ?? "").Trim(), body = k.Text ?? "";
            try
            {
                if (proto == "http")
                {
                    System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)(3072 | 768);
                    var rq = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(addr); rq.Timeout = 8000; rq.UserAgent = "ElgatoLink";
                    if (body.Length > 0) { rq.Method = "POST"; rq.ContentType = body.TrimStart().StartsWith("{") ? "application/json" : "text/plain; charset=utf-8"; var d = System.Text.Encoding.UTF8.GetBytes(body); rq.ContentLength = d.Length; using (var s = rq.GetRequestStream()) s.Write(d, 0, d.Length); }
                    using (var rs = (System.Net.HttpWebResponse)rq.GetResponse()) Log.W("reseau http " + rq.Method + " " + addr + " -> " + (int)rs.StatusCode);
                    return;
                }
                int i = addr.LastIndexOf(':'); if (i <= 0) { Log.W("reseau : adresse hote:port attendue (" + addr + ")"); return; }
                string host = addr.Substring(0, i); int port = int.Parse(addr.Substring(i + 1));
                var data = System.Text.Encoding.UTF8.GetBytes(body + (k.Enter ? "\r\n" : ""));
                if (proto == "udp") using (var u = new System.Net.Sockets.UdpClient()) { u.Send(data, data.Length, host, port); }
                else using (var t = new System.Net.Sockets.TcpClient()) { var ar = t.BeginConnect(host, port, null, null); if (!ar.AsyncWaitHandle.WaitOne(5000)) throw new TimeoutException("connexion"); t.EndConnect(ar); t.GetStream().Write(data, 0, data.Length); }
                Log.W("reseau " + proto + " " + addr + " : " + data.Length + " octets");
            }
            catch (Exception e) { Log.W("reseau " + proto + " " + addr + " : " + e.Message); }
        }

        // renvoie false si l'action est geree par le controleur (pages, luminosite, veille)
        public static void Run(KeyCfg k)
        {
            switch (k.Type)
            {
                case "app": OpenApp(k); break;
                case "open": try { Process.Start(new ProcessStartInfo(k.Path) { UseShellExecute = true }); } catch (Exception e) { Log.W("open : " + e.Message); } break;
                case "website": try { Process.Start(new ProcessStartInfo(k.Path) { UseShellExecute = true }); } catch (Exception e) { Log.W("web : " + e.Message); } break;
                case "hotkey": foreach (var h in k.Hotkeys) { SendHotkey(h); Thread.Sleep(30); } break;
                case "text": TypeText(k.Text ?? "", k.Enter); break;
                case "media": if (k.Idx >= 0 && k.Idx < MediaVk.Length) { Key(MediaVk[k.Idx], false); Key(MediaVk[k.Idx], true); } break;
                case "delay": Thread.Sleep(Math.Max(0, k.Idx)); break;
                case "multi": foreach (var s in k.Steps) Run(s); break;
                case "net": var kk = k; ThreadPool.QueueUserWorkItem(_ => NetSend(kk)); break;
            }
        }
    }
}
