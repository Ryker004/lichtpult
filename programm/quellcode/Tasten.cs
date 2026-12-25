// F-Tasten ohne Fn: F1 schaltet stumm, Fn+F1 ist die normale Taste F1. Die Tastatur kann das nicht selbst (sie lehnt den
// Fn-Befehl 02/06 ab, geprüft am 22.12.2026), Synapse hat es ebenfalls in Windows gelöst.
// Angefasst werden nur F1 bis F12 und die Medientasten. Alles andere läuft unberührt durch, nichts wird aufgezeichnet.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Lichtpult
{
    public static class Tasten
    {
        public const string Normal = "normal";
        public static readonly string[][] Aktionen =
        {
            new[] { Normal, "Normale F-Taste" }, new[] { "stumm", "Ton stumm" }, new[] { "leiser", "Leiser" }, new[] { "lauter", "Lauter" }, new[] { "zurueck", "Lied zurück" },
            new[] { "pause", "Pause und weiter" }, new[] { "vor", "Nächstes Lied" }, new[] { "dunkler", "Licht dunkler" }, new[] { "heller", "Licht heller" },
            new[] { "szene", "Nächste Szene" }, new[] { "licht", "Licht an und aus" }
        };
        public static List<string> Werk() { return new List<string> { "stumm", "leiser", "lauter", Normal, "zurueck", "pause", "vor", Normal, Normal, Normal, "dunkler", "heller" }; }
        public static bool Gueltig(string a) { return Aktionen.Any(x => x[0] == a); }

        static ushort Code(string a) { switch (a) { case "stumm": return 0xAD; case "leiser": return 0xAE; case "lauter": return 0xAF; case "vor": return 0xB0; case "zurueck": return 0xB1; case "pause": return 0xB3; default: return 0; } }
        // Was die Ornata V3 X bei Fn+F... schickt: Nummer der F-Taste (ab 0) oder -1
        static int FnTaste(uint vk) { switch (vk) { case 0xAD: return 0; case 0xAE: return 1; case 0xAF: return 2; case 0xB1: return 4; case 0xB3: return 5; case 0xB0: return 6; default: return -1; } }

        static volatile bool an; static volatile string[] belegung = Werk().ToArray();
        static readonly IntPtr marke = new IntPtr(0x4C504654);             // kennzeichnet, was Lichtpult selbst schickt
        internal static IntPtr Pruefmarke = IntPtr.Zero; internal static Func<bool> VonTastatur = RohPruefen;      // nur für die Tests austauschbar
        public static Action<int, bool> Licht;                              // Richtung, wiederholt
        public static Action<string> Befehl;                                // szene oder licht
        public static int FnErkannt;                                        // reine Anzahl, für die Fehlersuche

        public static bool Getauscht(int nr) { return an && belegung[nr] != Normal; }
        public static void Uebernehmen(bool neuAn, List<string> neu) { belegung = neu.ToArray(); an = neuAn; if (haken != null) haken.Anstossen(); if (roh != null) roh.Anstossen(); }
        public static void NormaleTaste(int nr) { Interlocked.Increment(ref FnErkannt); Senden((ushort)(0x70 + nr), false); Senden((ushort)(0x70 + nr), true); }

        // ---------- Entscheidung je Tastendruck (nur im Hakenfaden) ----------
        static readonly string[] unten = new string[12]; static readonly bool[] fnUnten = new bool[12];
        static bool Schlucken(uint vk, bool los, bool vonProgramm, IntPtr zusatz)
        {
            if (zusatz == marke) return false;
            int f = (int)vk - 0x70;
            if (f >= 0 && f < 12)
            {
                if (vonProgramm && (Pruefmarke == IntPtr.Zero || zusatz != Pruefmarke)) return false;   // von einem anderen Programm geschickt
                string a = unten[f];
                if (los) { unten[f] = null; if (a == null || a == Normal) return false; Ausloesen(a, true, false); return true; }
                bool wieder = a != null; if (!wieder) unten[f] = a = an && !Zusatztaste() ? belegung[f] : Normal;
                if (a == Normal) return false;
                Ausloesen(a, false, wieder); return true;
            }
            int m = FnTaste(vk); if (m < 0) return false;
            if (los) { if (!fnUnten[m]) return false; fnUnten[m] = false; Senden((ushort)(0x70 + m), true); return true; }
            if (!fnUnten[m]) { if (!an || belegung[m] == Normal || !VonTastatur()) return false; fnUnten[m] = true; Interlocked.Increment(ref FnErkannt); }
            Senden((ushort)(0x70 + m), false); return true;
        }
        // Mit Strg, Alt, Umschalt oder Windows bleibt die F-Taste normal: Alt+F4 und Strg+F5 gehen weiter
        static bool Zusatztaste() { foreach (int v in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) if ((GetAsyncKeyState(v) & 0x8000) != 0) return true; return false; }
        static void Ausloesen(string a, bool los, bool wieder)
        {
            if (a == "dunkler" || a == "heller") { if (!los) { int r = a == "heller" ? 1 : -1; auftraege.Add(() => { var l = Licht; if (l != null) l(r, wieder); }); } return; }
            if (a == "szene" || a == "licht") { if (!los && !wieder) auftraege.Add(() => { var b = Befehl; if (b != null) b(a); }); return; }
            Senden(Code(a), los);
        }
        static bool Frei() { return unten.All(x => x == null) && !fnUnten.Any(x => x); }

        // Medientasten kommen auch von Headsets. Nur was gerade von der Razer-Tastatur kam, wird zur F-Taste.
        static long rohZuletzt = -100000; static readonly AutoResetEvent rohDa = new AutoResetEvent(false); static readonly Stopwatch uhr = Stopwatch.StartNew();
        static bool RohPruefen()
        {
            if (uhr.ElapsedMilliseconds - Interlocked.Read(ref rohZuletzt) < 250) return true;
            rohDa.Reset(); rohDa.WaitOne(30);
            return uhr.ElapsedMilliseconds - Interlocked.Read(ref rohZuletzt) < 250;
        }

        // ---------- Senden in eigenem Faden, damit der Haken nie wartet ----------
        static readonly BlockingCollection<Action> auftraege = new BlockingCollection<Action>();
        static void Senden(ushort vk, bool los)
        {
            auftraege.Add(() =>
            {
                bool medien = vk >= 0xA6; var e = new Eingabe[1]; e[0].typ = 1; e[0].vk = vk; e[0].scan = medien ? (ushort)0 : (ushort)MapVirtualKey(vk, 0);
                e[0].flags = (los ? 2u : 0u) | (medien ? 1u : 0u); e[0].zusatz = marke; SendInput(1, e, Marshal.SizeOf(typeof(Eingabe)));
            });
        }

        // ---------- Fäden ----------
        static HakenFenster haken; static RohFenster roh;
        public static void Start()
        {
            new Thread(() => { foreach (var a in auftraege.GetConsumingEnumerable()) try { a(); } catch (Exception e) { Speicher.Log("Tasten: " + e.Message); } }) { IsBackground = true, Name = "Tasten senden" }.Start();
            var da = new CountdownEvent(2);
            Faden("Tasten Haken", () => { haken = new HakenFenster(); da.Signal(); }, ThreadPriority.Highest);
            Faden("Tasten Quelle", () => { roh = new RohFenster(); da.Signal(); }, ThreadPriority.Highest);
            da.Wait(3000);
        }
        static void Faden(string name, Action vorher, ThreadPriority p) { var t = new Thread(() => { vorher(); Application.Run(); }) { IsBackground = true, Name = name, Priority = p }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
        public static void Stop() { an = false; if (haken != null) haken.Anstossen(); Thread.Sleep(30); }

        class HakenFenster : NativeWindow
        {
            IntPtr h; readonly HakenRuf ruf; readonly System.Windows.Forms.Timer frisch = new System.Windows.Forms.Timer { Interval = 60000 };
            public HakenFenster() { ruf = Ruf; CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); frisch.Tick += (s, e) => { if (h != IntPtr.Zero && Frei()) Setzen(); }; frisch.Start(); Abgleichen(); }
            public void Anstossen() { PostMessage(Handle, 0x8001, IntPtr.Zero, IntPtr.Zero); }
            // Windows wirft einen Haken still hinaus, wenn er einmal zu langsam war. Deshalb jede Minute neu setzen.
            void Setzen() { var alt = h; h = SetWindowsHookEx(13, ruf, GetModuleHandle(null), 0); if (h == IntPtr.Zero) Speicher.Log("Tasten: Haken nicht gesetzt, Fehler " + Marshal.GetLastWin32Error()); if (alt != IntPtr.Zero) UnhookWindowsHookEx(alt); }
            void Abgleichen() { if (an && h == IntPtr.Zero) Setzen(); else if (!an && h != IntPtr.Zero && Frei()) { UnhookWindowsHookEx(h); h = IntPtr.Zero; } }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x8001) Abgleichen(); else base.WndProc(ref m); }
            IntPtr Ruf(int code, IntPtr w, IntPtr l)
            {
                if (code == 0)
                {
                    int flags = Marshal.ReadInt32(l, 8); bool weg = false;
                    try { weg = Schlucken((uint)Marshal.ReadInt32(l), (flags & 0x80) != 0, (flags & 0x10) != 0, Marshal.ReadIntPtr(l, 16)); } catch { }
                    if (!an && Frei()) Anstossen();
                    if (weg) return new IntPtr(1);
                }
                return CallNextHookEx(IntPtr.Zero, code, w, l);
            }
        }

        class RohFenster : NativeWindow
        {
            readonly Dictionary<IntPtr, bool> razer = new Dictionary<IntPtr, bool>(); bool aktiv;
            public RohFenster() { CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); Abgleichen(); }
            public void Anstossen() { PostMessage(Handle, 0x8001, IntPtr.Zero, IntPtr.Zero); }
            void Abgleichen() { if (an == aktiv) return; aktiv = an; RegisterRawInputDevices(new[] { new Roh { seite = 12, nutzung = 1, flags = aktiv ? 0x100u : 1u, ziel = aktiv ? Handle : IntPtr.Zero } }, 1, (uint)Marshal.SizeOf(typeof(Roh))); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x8001) { Abgleichen(); return; }
                if (m.Msg == 0xFF)
                {
                    var k = new RohKopf(); uint g = (uint)Marshal.SizeOf(typeof(RohKopf));
                    if (GetRawInputData(m.LParam, 0x10000005, ref k, ref g, g) != uint.MaxValue && Razer(k.geraet)) { Interlocked.Exchange(ref rohZuletzt, uhr.ElapsedMilliseconds); rohDa.Set(); }
                }
                base.WndProc(ref m);
            }
            bool Razer(IntPtr g)
            {
                bool r; if (razer.TryGetValue(g, out r)) return r;
                uint n = 512; var s = new StringBuilder(512); GetRawInputDeviceInfo(g, 0x20000007, s, ref n);
                return razer[g] = s.ToString().IndexOf("VID_1532", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        // ---------- Windows ----------
        delegate IntPtr HakenRuf(int code, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Explicit, Size = 40)] struct Eingabe { [FieldOffset(0)] public uint typ; [FieldOffset(8)] public ushort vk; [FieldOffset(10)] public ushort scan; [FieldOffset(12)] public uint flags; [FieldOffset(16)] public uint zeit; [FieldOffset(24)] public IntPtr zusatz; }
        [StructLayout(LayoutKind.Sequential)] struct Roh { public ushort seite, nutzung; public uint flags; public IntPtr ziel; }
        [StructLayout(LayoutKind.Sequential)] struct RohKopf { public uint typ, groesse; public IntPtr geraet, w; }
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int art, HakenRuf ruf, IntPtr modul, uint faden);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint c, uint art);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, Eingabe[] e, int g);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Roh[] r, uint n, uint g);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint art, ref RohKopf d, ref uint g, uint k);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint GetRawInputDeviceInfo(IntPtr h, uint art, StringBuilder s, ref uint g);
    }
}
