// Programmstart, Symbol neben der Uhr, Fenster und Helligkeitsanzeige.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Lichtpult
{
    public static class Autostart
    {
        const string Ort = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Befehl { get { return "\"" + Application.ExecutablePath + "\" --still"; } }
        public static bool An
        {
            get { try { using (var k = Registry.CurrentUser.OpenSubKey(Ort)) return k != null && (k.GetValue("Lichtpult") as string) == Befehl; } catch { return false; } }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Ort)) { if (value) k.SetValue("Lichtpult", Befehl); else k.DeleteValue("Lichtpult", false); } }
        }
    }

    public class HauptFenster : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int g);
        readonly WebView2 web = new WebView2();
        public HauptFenster()
        {
            Text = "Lichtpult"; Icon = Programm.Symbol; BackColor = Color.FromArgb(14, 15, 19); AutoScaleMode = AutoScaleMode.Dpi;
            float dpi; using (var g = CreateGraphics()) dpi = g.DpiX / 96f;
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility")) if (k != null) dpi *= Math.Max(100, Math.Min(225, Convert.ToInt32(k.GetValue("TextScaleFactor", 100)))) / 100f; } catch { }   // Windows-Einstellung "Text vergrößern"
            var flaeche = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min((int)(1240 * dpi), flaeche.Width - 40), Math.Min((int)(900 * dpi), flaeche.Height - 40)); MinimumSize = new Size((int)(420 * dpi), (int)(520 * dpi)); StartPosition = FormStartPosition.CenterScreen;
            web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; Controls.Add(web); Load += Laden;
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int an = 1, farbe = 0x130F0E; DwmSetWindowAttribute(Handle, 20, ref an, 4); DwmSetWindowAttribute(Handle, 35, ref farbe, 4); }
        async void Laden(object s, EventArgs e)
        {
            try
            {
                var u = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Speicher.Ordner, "fenster"), null); await web.EnsureCoreWebView2Async(u);
                var c = web.CoreWebView2; string start = "http://127.0.0.1:" + Server.Port + "/";
                c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false; c.Settings.IsZoomControlEnabled = true; c.Settings.IsPasswordAutosaveEnabled = false; c.Settings.IsGeneralAutofillEnabled = false;
                c.NavigationStarting += (a, b) => { if (!b.Uri.StartsWith(start)) b.Cancel = true; }; c.NewWindowRequested += (a, b) => { b.Handled = true; };
                c.Navigate(start);
            }
            catch (Exception x)
            {
                Speicher.Log("Fenster: " + x.Message); try { Process.Start("http://127.0.0.1:" + Server.Port + "/"); } catch { } Close();
            }
        }
    }

    // Kurze Einblendung bei Fn+F11 und Fn+F12. Nimmt keinen Tastaturfokus und lässt Mausklicks durch.
    public class Einblendung : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int g); [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        readonly System.Windows.Forms.Timer uhr = new System.Windows.Forms.Timer { Interval = 1300 }; double wert; string text; readonly float dpi;
        public Einblendung()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(25, 27, 31); DoubleBuffered = true; Opacity = 0.96;
            using (var g = CreateGraphics()) dpi = g.DpiX / 96f; Size = new Size((int)(250 * dpi), (int)(52 * dpi)); uhr.Tick += (s, e) => { uhr.Stop(); Hide(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int rund = 2; DwmSetWindowAttribute(Handle, 33, ref rund, 4); }
        public void Zeige(double w, string t)
        {
            int z; if (SHQueryUserNotificationState(out z) == 0 && z == 3) return;       // Spiel im Vollbild: nicht stören
            wert = w; text = t; var a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Left + (a.Width - Width) / 2, a.Bottom - Height - (int)(28 * dpi)); Invalidate(); if (!Visible) Show(); uhr.Stop(); uhr.Start();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float x = 48 * dpi, b = 132 * dpi, y = Height / 2f; float m = 24 * dpi;
            F licht = Kern.D.Aktiv.farben.Count > 0 ? F.Hex(Kern.D.Aktiv.farben[0]) : F.Hex("#FFC56B"); var farbe = ColorTranslator.FromHtml(licht.AlsHex());
            using (var stift = new Pen(farbe, 1.8f * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawEllipse(stift, m - 4.5f * dpi, y - 4.5f * dpi, 9 * dpi, 9 * dpi);
                for (int i = 0; i < 8; i++) { double w = i * Math.PI / 4; float c = (float)Math.Cos(w), s = (float)Math.Sin(w); g.DrawLine(stift, m + c * 8 * dpi, y + s * 8 * dpi, m + c * 10.5f * dpi, y + s * 10.5f * dpi); }
            }
            if (text != null)
            {
                using (var f = new Font("Segoe UI", 10.5f)) using (var p = new SolidBrush(Color.FromArgb(236, 235, 231))) using (var fm = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(text, f, p, new RectangleF(x - 4 * dpi, 0, Width - x - 8 * dpi, Height), fm);
                return;
            }
            using (var st = new Pen(Color.FromArgb(58, 61, 68), 5 * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(st, x, y, x + b, y);
            if (wert > 0.5) using (var st = new Pen(farbe, 5 * dpi) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(st, x, y, x + (float)(b * wert / 100) + 0.01f, y);
            using (var f = new Font("Segoe UI", 10.5f)) using (var p = new SolidBrush(Color.FromArgb(236, 235, 231))) using (var fm = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center }) g.DrawString(Math.Round(wert) + " %", f, p, new RectangleF(0, 0, Width - 14 * dpi, Height), fm);
        }
    }

    // Zählt Tastenanschläge für die Szene „Tippen“ über Raw Input. Welche Taste es war, wird nicht ausgewertet.
    public class Lauscher : NativeWindow
    {
        [StructLayout(LayoutKind.Sequential)] struct Roh { public ushort seite, nutzung; public uint flags; public IntPtr ziel; }
        [StructLayout(LayoutKind.Sequential)] struct RohKopf { public uint typ, groesse; public IntPtr geraet, w; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Roh[] r, uint n, uint g); [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint art, IntPtr d, ref uint g, uint k);
        readonly bool[] unten = new bool[256];
        public Lauscher() { CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); }
        public void Schalten(bool an) { RegisterRawInputDevices(new[] { new Roh { seite = 1, nutzung = 6, flags = an ? 0x100u : 1u, ziel = an ? Handle : IntPtr.Zero } }, 1, (uint)Marshal.SizeOf(typeof(Roh))); Array.Clear(unten, 0, 256); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xFF)
            {
                uint g = 128; IntPtr p = Marshal.AllocHGlobal(128); int k = Marshal.SizeOf(typeof(RohKopf));
                try { uint n = GetRawInputData(m.LParam, 0x10000003, p, ref g, (uint)k); if (n != uint.MaxValue && n > 0 && Marshal.ReadInt32(p) == 1) { bool los = (Marshal.ReadInt16(p, k + 2) & 1) != 0; int code = Marshal.ReadInt16(p, k) & 0xFF; if (!los && !unten[code]) Tippen.Anschlag(); unten[code] = !los; } }
                finally { Marshal.FreeHGlobal(p); }
            }
            base.WndProc(ref m);
        }
    }

    public static class Programm
    {
        public static Icon Symbol; static NotifyIcon leiste; static HauptFenster fenster; static Einblendung einblendung; static Control bruecke; static bool fertig;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);
        static string Nach(string[] a, string was) { int i = Array.IndexOf(a, was); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        // Lichtpult.exe --geraete <Datei>: schreibt alle USB-Eingabegeräte als JSON, ohne Befehle zu schicken. --abseits: Probelauf ohne Geräte, Tasten und Symbol, --daten <Ordner>: anderer Datenordner
        [STAThread]
        public static void Main(string[] args)
        {
            bool still = args.Contains("--still"), abseits = args.Contains("--abseits"), neu; Server.UiDatei = Nach(args, "--ui");
            try { SetCurrentProcessExplicitAppUserModelID(Application.ExecutablePath); } catch { }      // sonst verwechselt die Taskleiste angeheftete Verknüpfungen
            string liste = Nach(args, "--geraete"), d = Nach(args, "--daten"); if (d != null) Speicher.Ordner = Path.GetFullPath(d); Kern.OhneGeraete = abseits;
            if (liste != null) { File.WriteAllText(liste, Speicher.Json().Serialize(Hid.AlleGeraete()), new System.Text.UTF8Encoding(false)); return; }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Speicher.Log("Absturz: " + e.ExceptionObject);
            using (var m = new Mutex(true, abseits ? "Local\\Lichtpult-Probe" : "Local\\Lichtpult", out neu))
            {
                if (!neu) { if (!still) Rufen("/api/fenster"); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.ThreadException += (s, e) => Speicher.Log("Fehler: " + e.Exception);
                try { Symbol = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { Symbol = SystemIcons.Application; }
                bruecke = new Control(); bruecke.CreateControl(); var h = bruecke.Handle; einblendung = new Einblendung(); var lauscher = new Lauscher();
                Tippen.Umschalten = () => Im(() => lauscher.Schalten(Tippen.Gebraucht));
                Kern.HelligkeitAnzeigen += (w, an) => Im(() => einblendung.Zeige(w, null)); Kern.TextAnzeigen += t => Im(() => einblendung.Zeige(0, t));
                Kern.StoererGefunden += n => Im(() => { if (leiste != null) leiste.ShowBalloonTip(8000, "Lichtpult", n + " läuft auch und steuert dieselben Geräte. Klick auf das Lichtpult-Symbol, um es zu beenden.", ToolTipIcon.Info); });
                Server.FensterZeigen = () => Im(Zeigen); Server.ProgrammBeenden = () => Im(Beenden);
                Speicher.Log("Start"); Kern.Start(); if (!abseits) Tasten.Start(); Server.Start(); if (!abseits) Leiste();
                SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Suspend) foreach (var g in Kern.Alle) g.Pause(true); if (e.Mode == PowerModes.Resume) new Thread(() => { Thread.Sleep(2500); foreach (var g in Kern.Alle) { g.NeuVerbinden(); g.Pause(false); } }) { IsBackground = true }.Start(); };
                SystemEvents.SessionSwitch += (s, e) => { if (e.Reason == SessionSwitchReason.SessionLock) Kern.Gesperrt(true); if (e.Reason == SessionSwitchReason.SessionUnlock) Kern.Gesperrt(false); };
                SystemEvents.SessionEnded += (s, e) => Schluss();
                if (!still) Zeigen();
                Application.Run(); Schluss(); GC.KeepAlive(lauscher);
            }
        }
        static void Im(Action a) { try { bruecke.BeginInvoke(a); } catch { } }
        static void Zeigen()
        {
            if (fenster == null || fenster.IsDisposed) { fenster = new HauptFenster(); fenster.FormClosed += (s, e) => { fenster.Dispose(); fenster = null; }; fenster.Show(); }
            if (fenster.WindowState == FormWindowState.Minimized) fenster.WindowState = FormWindowState.Normal; fenster.Activate();
        }
        static void Beenden() { if (leiste != null) leiste.Visible = false; if (fenster != null) fenster.Close(); Application.Exit(); }
        static void Schluss() { if (fertig) return; fertig = true; Server.Stop(); Tasten.Stop(); Kern.Beenden(); Speicher.Log("Ende"); }

        static void Leiste()
        {
            var menue = new ContextMenuStrip { ShowImageMargin = false };
            leiste = new NotifyIcon { Icon = Symbol, Text = "Lichtpult", Visible = true, ContextMenuStrip = menue }; leiste.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Zeigen(); };
            menue.Opening += (s, e) =>
            {
                menue.Items.Clear(); menue.Items.Add("Lichtpult öffnen", null, (a, b) => Zeigen()).Font = new Font(menue.Font, FontStyle.Bold); menue.Items.Add(Kern.D.an ? "Licht aus" : "Licht an", null, (a, b) => Kern.Schalten(!Kern.D.an));
                var hell = new ToolStripMenuItem("Helligkeit"); foreach (int w in new[] { 100, 75, 50, 33, 15 }) { int x = w; hell.DropDownItems.Add(w + " %", null, (a, b) => { Kern.Schalten(true); Kern.HelligkeitSetzen(x, 0.4); }); } menue.Items.Add(hell);
                var sz = new ToolStripMenuItem("Szene"); lock (Kern.Schloss) foreach (var t in Kern.D.szenen) { string id = t.id; sz.DropDownItems.Add(new ToolStripMenuItem(t.name, null, (a, b) => Kern.SzeneWaehlen(id, 0.9)) { Checked = Kern.D.szene == id }); } menue.Items.Add(sz);
                menue.Items.Add(new ToolStripSeparator()); menue.Items.Add("Beenden", null, (a, b) => Beenden()); e.Cancel = false;
            };
        }
        static void Rufen(string pfad)
        {
            try
            {
                string port = File.ReadAllText(Path.Combine(Speicher.Ordner, "port.txt")).Trim(); var r = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://127.0.0.1:" + port + pfad); r.Method = "POST"; r.ContentType = "application/json"; r.Timeout = 3000; r.Proxy = null;
                using (var s = r.GetRequestStream()) s.Write(new byte[] { 123, 125 }, 0, 2); r.GetResponse().Close();
            }
            catch { }
        }
    }
}
