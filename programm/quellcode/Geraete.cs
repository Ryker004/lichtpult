// Die drei Geräte. Jedes läuft in einem eigenen Faden, damit ein hängendes Gerät die anderen nicht bremst.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Lichtpult
{
    public abstract class LichtGeraet
    {
        public readonly string Id, Name;
        public volatile bool Verbunden;
        public string Hinweis = "";
        protected HidGeraet hid;
        readonly Thread faden;
        protected readonly AutoResetEvent wecker = new AutoResetEvent(false);
        volatile bool ende, neuVerbinden;
        protected volatile bool pause;
        protected int fehlerInFolge;

        protected LichtGeraet(string id, string name)
        {
            Id = id; Name = name;
            faden = new Thread(Schleife) { IsBackground = true, Name = "Gerät " + id };
        }
        public void Start() { faden.Start(); }
        public void Wecken() { wecker.Set(); }
        public void Pause(bool an) { pause = an; wecker.Set(); }

        void Schleife()
        {
            DateTime naechsterVersuch = DateTime.MinValue;
            while (!ende)
            {
                try
                {
                    if (hid == null)
                    {
                        if (!pause && DateTime.UtcNow >= naechsterVersuch)
                        {
                            naechsterVersuch = DateTime.UtcNow.AddSeconds(2.5);
                            hid = Oeffnen();
                            if (hid != null)
                            {
                                fehlerInFolge = 0;
                                if (Einrichten()) { Verbunden = true; Speicher.Log(Name + " verbunden"); Kern.Geaendert(); }
                                else { hid.Dispose(); hid = null; }
                            }
                        }
                        if (hid == null) { wecker.WaitOne(300); continue; }
                    }
                    if (neuVerbinden) { neuVerbinden = false; naechsterVersuch = DateTime.MinValue; Trennen("neu verbinden"); continue; }
                    if (pause) { wecker.WaitOne(300); continue; }
                    Arbeiten();
                    if (fehlerInFolge > 5) Trennen("antwortet nicht mehr");
                }
                catch (Exception e) { Trennen(e.Message); }
            }
            try { if (hid != null) Abschied(); } catch { }
            if (hid != null) { hid.Dispose(); hid = null; }
            Verbunden = false;
        }

        protected void Trennen(string grund)
        {
            if (hid != null) { hid.Dispose(); hid = null; }
            if (Verbunden) { Verbunden = false; Speicher.Log(Name + " getrennt: " + grund); Kern.Geaendert(); }
        }
        public void NeuVerbinden() { neuVerbinden = true; wecker.Set(); }
        public void Beenden() { ende = true; wecker.Set(); faden.Join(1500); }

        protected abstract HidGeraet Oeffnen();
        protected abstract bool Einrichten();
        protected abstract void Arbeiten();
        protected abstract void Abschied();
    }

    // ---------- 4 Corsair LL-Lüfter am Lighting Node Pro ----------
    public class LuefterGeraet : LichtGeraet
    {
        // Nur diese Befehle dürfen raus. 0x04, 0x05 und 0x07 verändern Kennung oder Firmware und sind gesperrt.
        const byte Direkt = 0x32, Uebernehmen = 0x33, Anschluss = 0x38, Firmware = 0x02;
        readonly byte[] soll = new byte[Geometrie.Anzahl * 3], ist = new byte[Geometrie.Anzahl * 3];
        readonly byte[] raus = new byte[65], rein = new byte[17], arbeit = new byte[Geometrie.Anzahl * 3];
        readonly Stopwatch seitSenden = Stopwatch.StartNew(), seitSoftware = Stopwatch.StartNew();
        bool allesNeu;
        public LuefterGeraet() : base("luefter", "Corsair LL-Lüfter") { }

        public void Setzen(byte[] rgb)       // weckt den Gerätefaden nur, wenn sich wirklich etwas geändert hat
        {
            bool neu = false; lock (soll) for (int i = 0; i < soll.Length; i++) if (soll[i] != rgb[i]) { soll[i] = rgb[i]; neu = true; }
            if (neu) wecker.Set();
        }

        protected override HidGeraet Oeffnen()
        {
            var i = Hid.Auflisten(0x1b1c, 0x0c0b).FirstOrDefault(x => x.OutLen == 65 && x.InLen == 17);
            return i == null ? null : HidGeraet.Oeffnen(i, false);
        }
        bool Senden(int laenge)
        {
            byte b = raus[1];
            if (b != Direkt && b != Uebernehmen && b != Anschluss && b != Firmware) throw new InvalidOperationException("Befehl gesperrt");
            Array.Clear(raus, laenge, raus.Length - laenge);
            bool ok = hid.Schreiben(raus, 250);
            if (ok) { int n = hid.Lesen(rein, 60); if (n > 1 && rein[1] != 0 && b != Firmware) ok = false; }
            fehlerInFolge = ok ? 0 : fehlerInFolge + 1;
            return ok;
        }
        bool SoftwareModus() { raus[0] = 0; raus[1] = Anschluss; raus[2] = 0; raus[3] = 2; seitSoftware.Restart(); return Senden(4); }
        protected override bool Einrichten()
        {
            raus[0] = 0; raus[1] = Firmware;
            if (!Senden(2)) return false;
            Hinweis = "Firmware " + rein[2] + "." + rein[3] + "." + rein[4];
            allesNeu = true;
            return SoftwareModus();
        }
        protected override void Arbeiten()
        {
            wecker.WaitOne(250);
            if (hid == null) return;
            lock (soll) Buffer.BlockCopy(soll, 0, arbeit, 0, arbeit.Length);
            bool gleich = !allesNeu; if (gleich) for (int i = 0; i < arbeit.Length; i++) if (arbeit[i] != ist[i]) { gleich = false; break; }
            if (gleich && seitSenden.ElapsedMilliseconds < 4000) return;      // sonst alle 4 s auffrischen, damit der Controller im Software-Modus bleibt
            if (seitSoftware.ElapsedMilliseconds > 15000) SoftwareModus();
            for (int o = 0; o < Geometrie.Anzahl; o += 50)
            {
                int n = Math.Min(50, Geometrie.Anzahl - o);
                for (int k = 0; k < 3; k++)
                {
                    raus[0] = 0; raus[1] = Direkt; raus[2] = 0; raus[3] = (byte)o; raus[4] = (byte)n; raus[5] = (byte)k;
                    for (int i = 0; i < n; i++) raus[6 + i] = arbeit[(o + i) * 3 + k];
                    if (!Senden(6 + n)) return;
                }
            }
            raus[0] = 0; raus[1] = Uebernehmen; raus[2] = 0xFF;
            if (!Senden(3)) return;
            Buffer.BlockCopy(arbeit, 0, ist, 0, ist.Length); allesNeu = false; seitSenden.Restart();
        }
        protected override void Abschied()
        {
            raus[0] = 0; raus[1] = Anschluss; raus[2] = 0; raus[3] = 1; Senden(4);
            raus[0] = 0; raus[1] = Uebernehmen; raus[2] = 0xFF; Senden(3);
        }
    }

    // ---------- Razer Ornata V3 X: eine Zone, Helligkeit im Gerät ----------
    public class TastaturGeraet : LichtGeraet
    {
        int sollFarbe, istFarbe = -1; volatile int sollHell = 255; volatile bool amZiel; int istHell = -1, gespeichertHell = -1;
        readonly Stopwatch seitAbfrage = Stopwatch.StartNew(), seitAuffrischen = Stopwatch.StartNew(), seitHell = Stopwatch.StartNew();
        bool abwechseln;
        public Action<int, int, int> HelligkeitstasteGedrueckt;  // neuer Wert, bisher aktiver Wert, bisheriger Wert desselben Registers, 0 bis 255
        public TastaturGeraet() : base("tastatur", "Razer Ornata V3 X") { }

        public void Setzen(byte r, byte g, byte b, int hell, bool ziel) { int f = r << 16 | g << 8 | b; bool neu = Interlocked.Exchange(ref sollFarbe, f) != f || sollHell != hell; sollHell = hell; amZiel = ziel; if (neu) wecker.Set(); }

        protected override HidGeraet Oeffnen()
        {
            var i = Hid.Auflisten(0x1532, 0x02a2).FirstOrDefault(x => x.FeatLen == 91);
            return i == null ? null : HidGeraet.Oeffnen(i, true);
        }

        // Liefert die 80 Antwort-Argumente oder null
        byte[] Frage(byte klasse, byte id, byte groesse, params byte[] args)
        {
            var b = new byte[91]; b[2] = 0x1F; b[6] = groesse; b[7] = klasse; b[8] = id;
            Array.Copy(args, 0, b, 9, args.Length);
            byte c = 0; for (int i = 3; i < 89; i++) c ^= b[i]; b[89] = c;
            if (!hid.SetFeature(b)) { fehlerInFolge++; return null; }
            for (int v = 0; v < 12; v++)
            {
                Thread.Sleep(v < 2 ? 1 : 3);
                var r = new byte[91];
                if (!hid.GetFeature(r)) continue;
                if (r[7] != klasse || r[8] != id || r[1] == 0 || r[1] == 1) continue;
                if (r[1] != 2) break;
                fehlerInFolge = 0;
                var a = new byte[80]; Array.Copy(r, 9, a, 0, 80); return a;
            }
            fehlerInFolge++; return null;
        }
        int HellLesen(byte speicher) { var a = Frage(0x0F, 0x84, 3, speicher, 5, 0); return a == null ? -1 : a[2]; }

        protected override bool Einrichten()
        {
            var fw = Frage(0x00, 0x81, 2, 0, 0); if (fw == null) return false;
            Hinweis = "Firmware " + fw[0] + "." + fw[1];
            var m = Frage(0x00, 0x84, 2, 0, 0);
            // Im normalen Modus regelt die Tastatur Fn+F11 und Fn+F12 selbst, und wir lesen das Ergebnis mit.
            if (m != null && m[0] != 0) Frage(0x00, 0x04, 2, 0, 0);
            istFarbe = -1; istHell = -1; gespeichertHell = HellLesen(1);
            return true;
        }

        protected override void Arbeiten()
        {
            wecker.WaitOne(95);
            if (hid == null) return;

            // 1. Hat jemand Fn+F11 oder Fn+F12 gedrückt? Beide Register abwechselnd ansehen.
            if (istHell >= 0 && seitAbfrage.ElapsedMilliseconds > 90)
            {
                seitAbfrage.Restart(); abwechseln = !abwechseln;
                int jetzt = HellLesen((byte)(abwechseln ? 0 : 1)), bisher = abwechseln ? istHell : gespeichertHell;
                if (jetzt >= 0 && bisher >= 0 && jetzt != bisher)
                {
                    Speicher.Log("Helligkeitstaste: " + bisher + " -> " + jetzt + (abwechseln ? " (aktiv)" : " (gespeichert)"));
                    var h = HelligkeitstasteGedrueckt; if (h != null) h(jetzt, istHell, bisher);
                    istHell = jetzt; sollHell = jetzt; gespeichertHell = HellLesen(1); seitHell.Restart();
                }
            }
            // 2. Helligkeit setzen (flüchtig), nach kurzer Ruhe einmal im Gerät ablegen
            int hell = sollHell;
            if (hell != istHell && Frage(0x0F, 0x04, 3, 0, 5, (byte)hell) != null) { istHell = hell; seitHell.Restart(); }
            if (amZiel && gespeichertHell != istHell && istHell > 0 && seitHell.ElapsedMilliseconds > 5000)
            {
                if (Frage(0x0F, 0x04, 3, 1, 5, (byte)istHell) != null) gespeichertHell = istHell; else seitHell.Restart();
            }
            // 3. Farbe (immer flüchtig, der Speicher der Tastatur wird nicht belastet)
            int f = Thread.VolatileRead(ref sollFarbe);
            bool frisch = seitAuffrischen.ElapsedMilliseconds > 4000;
            if (f != istFarbe || frisch)
            {
                if (Frage(0x0F, 0x03, 8, 0, 0, 0, 0, 0, (byte)(f >> 16), (byte)(f >> 8), (byte)f) == null) return;
                if (istFarbe < 0 || frisch) { if (Frage(0x0F, 0x02, 0x0C, 0, 0, 8) == null) return; seitAuffrischen.Restart(); }
                istFarbe = f;
            }
        }
        protected override void Abschied() { Frage(0x0F, 0x02, 6, 0, 5, 3); }
    }

    // ---------- Rapoo V100 Maus ----------
    // Die Maus legt Farbe und Modus dauerhaft ab (Stecktest vom 22.12.2026). „sparsam“ schreibt deshalb nur nach einer
    // Änderung. „live“ schickt laufend nur den Farbbefehl und wird erst frei, wenn der Farbtest zeigt, dass der nichts ablegt.
    // Modus 2 und 3 reagieren auf Klicks und Mausrad (gesehen am 22.12.2026), deshalb wird nur Modus 1 (fest) benutzt.
    public class MausGeraet : LichtGeraet
    {
        public struct Ziel { public byte R, G, B, Modus, Wert; }
        Ziel soll, ist; bool istGueltig; readonly object sperre = new object();
        volatile bool live; readonly Stopwatch seitWunsch = Stopwatch.StartNew(), seitSchreiben = Stopwatch.StartNew();
        public volatile bool Stecktest; public volatile bool NeuEingesteckt;
        public int Schreibvorgaenge; int heute; DateTime tag = DateTime.Today; readonly Stopwatch seitPruefen = Stopwatch.StartNew();
        public MausGeraet() : base("maus", "Rapoo V100") { }

        static bool Gleich(Ziel a, Ziel b) { return a.R == b.R && a.G == b.G && a.B == b.B && a.Modus == b.Modus && a.Wert == b.Wert; }
        public void Setzen(Ziel z, bool l)
        {
            lock (sperre) { if (!Gleich(z, soll)) { soll = z; seitWunsch.Restart(); } live = l; }
        }
        protected override HidGeraet Oeffnen()
        {
            var i = Hid.Auflisten(0x24ae, 0x4104).FirstOrDefault(x => x.FeatLen == 9);
            return i == null ? null : HidGeraet.Oeffnen(i, false);
        }
        protected override bool Einrichten()
        {
            var r = new byte[9]; if (!hid.GetFeature(r)) return false;
            if (Stecktest && testGeschrieben) { NeuEingesteckt = true; Kern.Geaendert(); }
            if (live) istGueltig = false;                       // „sparsam“: Die Maus hat sich den Stand gemerkt, also nicht neu schreiben
            Hinweis = ""; return true;
        }
        void Sende(byte a, byte b, byte c, byte d)
        {
            if (a != 0x0C && a != 0x0D) throw new InvalidOperationException("Befehl gesperrt");
            bool ok = hid.SetFeature(new byte[] { 0, a, 1, b, c, d, 0, 0, 0 });
            fehlerInFolge = ok ? 0 : fehlerInFolge + 1; if (ok) Schreibvorgaenge++;
        }
        // Test: Pink samt Modus fest ablegen, danach nur den Farbbefehl mit Grün schicken. Zeigt sie nach dem Umstecken
        // wieder Pink, legt der Farbbefehl allein nichts ab, und die Maus darf gefahrlos mitlaufen.
        volatile bool testStarten, testGeschrieben; public DateTime TestSeit;
        public void TestStarten() { NeuEingesteckt = false; testGeschrieben = false; TestSeit = DateTime.UtcNow; testStarten = true; Stecktest = true; wecker.Set(); }
        public void TestEnde() { Stecktest = false; NeuEingesteckt = false; lock (sperre) istGueltig = false; }

        protected override void Arbeiten()
        {
            wecker.WaitOne(live ? 100 : 250);
            if (hid == null) return;
            if (seitPruefen.ElapsedMilliseconds > 1000) { seitPruefen.Restart(); if (!hid.GetFeature(new byte[9])) { fehlerInFolge += 3; return; } }
            if (Stecktest)
            {
                if (testStarten) { testStarten = false; Sende(0x0C, 0, 255, 255); Sende(0x0D, 1, 10, 1); Thread.Sleep(1500); Sende(0x0C, 255, 0, 0); testGeschrieben = fehlerInFolge == 0; seitSchreiben.Restart(); }
                return;                                              // danach nichts mehr schreiben, der Nutzer schaut auf die Maus
            }
            Ziel z; bool l;
            lock (sperre) { z = soll; l = live; }
            if (istGueltig && Gleich(z, ist)) return;
            // Sparsam: kurz warten, bis Ruhe ist. Nach vielen Änderungen am Tag seltener, An und Aus wirkt immer schnell
            int abstand = z.Modus == 0 || ist.Modus == 0 ? 1000 : heute > 80 ? 60000 : 2500;
            if (!l && istGueltig && (seitWunsch.ElapsedMilliseconds < 800 || seitSchreiben.ElapsedMilliseconds < abstand)) return;
            if (l && istGueltig && seitSchreiben.ElapsedMilliseconds < 200) return;
            if (!istGueltig || z.R != ist.R || z.G != ist.G || z.B != ist.B) Sende(0x0C, z.G, z.R, z.B);
            if (!istGueltig || z.Modus != ist.Modus || z.Wert != ist.Wert) Sende(0x0D, z.Modus, z.Wert, z.Modus);
            if (tag != DateTime.Today) { tag = DateTime.Today; heute = 0; }
            heute++;
            if (fehlerInFolge == 0) { ist = z; istGueltig = true; }
            seitSchreiben.Restart();
        }
        protected override void Abschied() { }
    }
}
