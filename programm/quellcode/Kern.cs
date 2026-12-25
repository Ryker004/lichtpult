// Der Kern: rechnet 30-mal pro Sekunde alle Farben aus, regelt Helligkeit und Zeitplan und verteilt an die Geräte.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;

namespace Lichtpult
{
    public static class Kern
    {
        public static readonly object Schloss = new object();
        public static Daten D;
        public static readonly LuefterGeraet Luefter = new LuefterGeraet();
        public static readonly TastaturGeraet Tastatur = new TastaturGeraet();
        public static readonly MausGeraet Maus = new MausGeraet();
        public static LichtGeraet[] Alle { get { return new LichtGeraet[] { Luefter, Tastatur, Maus }; } }

        public static int Fassung;                     // zählt jede Änderung am Zustand
        public static int Zuschauer;                   // offene Oberflächen
        public static volatile string Bild = "";       // aktuelle Farben für die Vorschau
        public static volatile string Kacheln = "";
        public static string Meldung = "";             // was zuletzt automatisch geschah
        public static List<string> Stoerer = new List<string>();
        public static event Action<double, bool> HelligkeitAnzeigen; public static event Action<string> StoererGefunden;
        public static readonly Sinne Sinne = new Sinne();

        static Lauf lauf, alt; static double blende = 1, blendeDauer = 1; static F[] standbild; static F standPunkt, punktIst;
        static double hIst, hRate = 400, hSanft, anIst;
        static bool gesperrt, ende; static Thread faden;
        static string gespeichert = ""; static int gesehen; static DateTime ruheSeit = DateTime.UtcNow;
        static int zeigen = -1; static DateTime zeigenBis;
        internal static bool OhneGeraete;               // nur für Tests: rechnet, spricht aber kein Gerät an
        public static event Action<string> TextAnzeigen;
        static readonly Dictionary<string, Lauf> kachelLaeufe = new Dictionary<string, Lauf>();

        static readonly AutoResetEvent wach = new AutoResetEvent(false);      // holt die Schleife aus dem Ruhetakt
        public static void Geaendert() { Interlocked.Increment(ref Fassung); wach.Set(); }

        public static void Start()
        {
            D = Speicher.Laden();
            gespeichert = Speicher.Json().Serialize(D);
            lauf = new Lauf(D.Aktiv); hIst = hSanft = D.helligkeit;
            Tastatur.HelligkeitstasteGedrueckt = Taste; Tasten.Licht = Schritt; Tasten.Befehl = TastenBefehl; Tasten.Uebernehmen(D.tastenAn, D.tasten);
            Maus.Setzen(new MausGeraet.Ziel(), false);
            faden = new Thread(Schleife) { IsBackground = true, Name = "Lichtkern", Priority = ThreadPriority.AboveNormal };
            faden.Start();
            Thread.Sleep(120);                          // erstes Bild steht, bevor die Geräte es abholen
            if (!OhneGeraete) foreach (var g in Alle) g.Start();
        }

        public static void Beenden()
        {
            ende = true; if (faden != null) faden.Join(500);
            Musik.Aus(); BildschirmFarben.Aus();
            var w = Alle.Where(g => !OhneGeraete).Select(g => { var t = new Thread(g.Beenden); t.Start(); return t; }).ToList();
            foreach (var t in w) t.Join(2000);
            lock (Schloss) Speicher.Sichern(Speicher.Json().Serialize(D));
        }

        // ---------- Bedienung (alles unter Schloss) ----------
        // Läuft schon eine Überblendung, startet die neue beim gerade sichtbaren Bild, sonst gäbe es einen Sprung
        static void Ueberblenden(Szene s, double dauer)
        {
            if (blende < 1) { standbild = (F[])licht.Clone(); standPunkt = punktIst; alt = null; } else { standbild = null; alt = lauf; }
            lauf = new Lauf(s); blende = 0; blendeDauer = dauer;
        }
        public static void SzeneWaehlen(string id, double dauer)
        {
            lock (Schloss)
            {
                var s = D.Finde(id); if (s == null) return;
                if (D.szene != id || lauf.S != s) Ueberblenden(s, Math.Max(0.05, dauer));
                Mischen(s); D.szene = id; Geaendert();
            }
        }
        public static void SzeneGeaendert(Szene neu)
        {
            lock (Schloss)
            {
                if (D.szene != neu.id) return;
                if (lauf.S.muster != neu.muster || lauf.S.rueck != neu.rueck) Ueberblenden(neu, 0.5); else lauf.S = neu;
            }
        }
        public static void HelligkeitSetzen(double h, double dauer)
        {
            lock (Schloss)
            {
                h = Math.Max(0, Math.Min(100, h));
                D.helligkeit = h; hRate = Math.Max(Math.Abs(h - hIst), 0.01) / Math.Max(0.05, dauer); Geaendert();
            }
        }
        public static void Schalten(bool an) { lock (Schloss) { if (D.an != an) { TimerBis = null; D.timerAus = ""; } D.an = an; Geaendert(); } }
        public static void Gesperrt(bool g) { lock (Schloss) gesperrt = g; }

        // ---------- Einzelne Geräte ----------
        // Eine Mischung bringt eigenes Licht für einzelne Geräte mit. Danach gilt wieder, was vorher eingestellt war.
        static void Mischen(Szene s)
        {
            if (s.kanaele != null)
            {
                if (D.mischung == "") D.kanaeleVorher = Kanal.Kopie(D.kanaele);
                if (D.mischung != s.id) { D.kanaele = Kanal.Kopie(s.kanaele); D.mischung = s.id; }
            }
            else if (D.mischung != "") { D.kanaele = D.kanaeleVorher ?? Kanal.Neu(); D.kanaeleVorher = null; D.mischung = ""; }
        }
        public static void KanaeleGeaendert() { var m = D.mischung == "" ? null : D.Finde(D.mischung); if (m != null) m.kanaele = Kanal.Kopie(D.kanaele); }
        public static void SzeneEntfernt(string id)
        {
            foreach (var d in new[] { D.kanaele, D.kanaeleVorher }.Concat(D.szenen.Select(s => s.kanaele))) if (d != null) foreach (var k in d.Values) if (k.modus == "szene" && k.szene == id) { k.modus = "mit"; k.szene = ""; }
        }
        public static void MischungSichern(Szene neu)
        {
            neu.kanaele = Kanal.Kopie(D.kanaele); if (D.mischung == "") D.kanaeleVorher = Kanal.Neu(); D.szenen.Add(neu); D.mischung = neu.id; D.szene = neu.id; lauf.S = neu;
        }
        // Kurz zeigen, welcher Lüfter gemeint ist: Er blitzt auf, die anderen treten zurück
        public static void KanalZeigen(int nr) { lock (Schloss) { blitzKanal = nr; blitzBis = DateTime.UtcNow.AddSeconds(1.1); } }

        // ---------- Timer ----------
        public static DateTime? TimerBis; static double timerDauer, timerFaktor = 1; static bool timerHalt;
        public static void TimerStellen(double minuten) { if (minuten <= 0) TimerBis = null; else { TimerBis = DateTime.UtcNow.AddMinutes(minuten); timerDauer = minuten * 60; } Geaendert(); }
        static void TimerRechnen(double dt)
        {
            if (TimerBis != null && D.an)
            {
                double rest = (TimerBis.Value - DateTime.UtcNow).TotalSeconds; timerFaktor = Mathe.Weich(rest / Math.Min(120, timerDauer * 0.25));     // die letzten zwei Minuten sanft ausblenden
                if (rest <= 0) { TimerBis = null; D.an = false; D.timerAus = DateTime.Now.ToString("yyyy-MM-dd HH:mm"); timerHalt = true; Geaendert(); Speicher.Log("Timer: Licht aus"); }
            }
            else if (timerHalt && anIst > 0 && !D.an) timerFaktor = 0;
            else { timerHalt = false; timerFaktor = Math.Min(1, timerFaktor + dt / 0.5); }
        }

        // F-Tasten „Nächste Szene“ und „Licht an und aus“
        static void TastenBefehl(string was)
        {
            string text;
            lock (Schloss)
            {
                if (was == "licht") { Schalten(!D.an); text = D.an ? "Licht an" : "Licht aus"; }
                else
                {
                    var l = D.szenen.Where(s => s.favorit).ToList(); if (l.Count < 2) l = D.szenen;
                    var n = l[(l.FindIndex(s => s.id == D.szene) + 1) % l.Count]; if (!D.an) Schalten(true); SzeneWaehlen(n.id, 0.6); text = n.name;
                }
            }
            var a = TextAnzeigen; if (a != null && D.anzeige) a(text);
        }

        public static void LuefterZeigen(int nr) { lock (Schloss) { zeigen = nr; zeigenBis = DateTime.UtcNow.AddSeconds(6); } }

        // F11 / F12 ohne Fn
        static readonly Stopwatch seitSchritt = Stopwatch.StartNew();
        static void Schritt(int richtung, bool wiederholt)
        {
            if (wiederholt && seitSchritt.ElapsedMilliseconds < 60) return; seitSchritt.Restart();
            double wert;
            lock (Schloss)
            {
                if (!D.an) { if (richtung < 0) return; D.an = true; if (D.helligkeit < 5) HelligkeitSetzen(5, 0.12); Geaendert(); }
                else HelligkeitSetzen(Math.Round(D.helligkeit) + richtung * (wiederholt ? 3 : 5), 0.12);
                wert = D.helligkeit;
            }
            var a = HelligkeitAnzeigen; if (a != null && D.anzeige) a(wert, true);
        }

        // Fn+F11 / Fn+F12: Die Tastatur hat ihre Helligkeit selbst geändert, alle anderen ziehen mit.
        static void Taste(int neu, int bisher, int bisherRegister)
        {
            // Sind F11 und F12 getauscht, ist Fn+F11 die normale Taste F11. Das nächste Bild stellt die Helligkeit der Tastatur zurück.
            int nr = neu > bisherRegister ? 11 : 10; if (Tasten.Getauscht(nr)) { Tasten.NormaleTaste(nr); return; }
            double wert; bool an;
            lock (Schloss)
            {
                if (!D.an) { if (neu <= bisher) return; D.an = true; }
                else { D.helligkeit = neu / 2.55; hIst = D.helligkeit; hRate = 400; }
                wert = D.helligkeit; an = D.an; Geaendert();
            }
            var a = HelligkeitAnzeigen; if (a != null && D.anzeige) a(wert, an);
        }

        // ---------- Zeitplan ----------
        static void PlanPruefen()
        {
            if (!D.zeitplanAn) return;
            DateTime wann, jetzt = DateTime.Now; var z = Zeitplan.Letzter(D.zeitplan, jetzt, out wann);
            if (z == null) return;
            string key = Marke(z, wann); if (key == D.zuletztGeplant.Split('|')[0]) return;
            if (string.CompareOrdinal(Stempel(D.zuletztGeplant), Stempel(key)) > 0) return;      // Uhr zurückgestellt (Winterzeit): nichts wiederholen
            Anwenden(z, key, (jetzt - wann).TotalSeconds < 90 ? Math.Max(2, z.dauer * 60) : 1.5);
        }
        static string Marke(Zeitpunkt z, DateTime wann) { return z.id + "@" + wann.ToString("yyyy-MM-dd HH:mm"); }
        static string Stempel(string marke) { int i = marke.IndexOf('@'); return i < 0 ? "" : marke.Substring(i + 1).Split('|')[0]; }
        public static void PlanGeaendert(List<Zeitpunkt> vorher)
        {
            if (!D.zeitplanAn) return;
            DateTime wann; var z = Zeitplan.Letzter(D.zeitplan, DateTime.Now, out wann); if (z == null) return;
            var alt = vorher.FirstOrDefault(x => x.id == z.id); string key = Marke(z, wann);
            if (alt != null && D.zuletztGeplant.StartsWith(z.id + "@") && (alt.helligkeit != z.helligkeit || alt.szene != z.szene)) Anwenden(z, key, 1.0);
            else D.zuletztGeplant = key;
        }
        static void Anwenden(Zeitpunkt z, string key, double dauer)
        {
            D.zuletztGeplant = key; DateTime aus;
            // Hat der Timer das Licht ausgemacht, schaltet der nächste Zeitpunkt es wieder ein, aber nicht gleich danach
            if (!D.an && DateTime.TryParse(D.timerAus, out aus) && (DateTime.Now - aus).TotalHours >= 3) { D.an = true; D.timerAus = ""; }
            HelligkeitSetzen(z.helligkeit, dauer);
            if (z.szene != "" && z.szene != D.szene && D.Finde(z.szene) != null) SzeneWaehlen(z.szene, dauer);
            Meldung = "Zeitplan " + z.zeit; Speicher.Log("Zeitplan " + z.zeit + ": " + z.helligkeit + " %, Szene " + (z.szene == "" ? "unverändert" : z.szene));
        }

        // ---------- Schleife ----------
        static void Schleife()
        {
            var uhr = Stopwatch.StartNew(); double zuletzt = 0, sekunde = -10, stoererZeit = -20; int nr = 0;
            while (!ende)
            {
                double t = uhr.Elapsed.TotalSeconds, dt = Math.Min(0.25, t - zuletzt); zuletzt = t;
                try
                {
                    lock (Schloss)
                    {
                        if (t - sekunde >= 1) { sekunde = t; PlanPruefen(); }
                        Rechnen(dt, nr++);
                    }
                    if (t - stoererZeit > 10) { stoererZeit = t; StoererSuchen(); }
                    Sichern();
                }
                catch (Exception e) { Speicher.Log("Kern: " + e); Thread.Sleep(500); }
                // Bewegt sich seit einer Sekunde nichts (feste Farbe, Licht aus), reichen 10 Bilder pro Sekunde. Jede Änderung weckt sofort.
                bool ruhe = gleicheBilder > 30; int rest = (int)((ruhe ? 100 : 33) - (uhr.Elapsed.TotalSeconds - t) * 1000);
                if (rest > 0) { if (ruhe) wach.WaitOne(rest); else Thread.Sleep(rest); }
            }
        }

        static void Sichern()
        {
            int f = Fassung; if (f != gesehen) { gesehen = f; ruheSeit = DateTime.UtcNow; return; }
            if (ruheSeit == DateTime.MaxValue || (DateTime.UtcNow - ruheSeit).TotalSeconds < 1.2) return;
            ruheSeit = DateTime.MaxValue; string j; lock (Schloss) j = Speicher.Json().Serialize(D);
            if (j != gespeichert) { gespeichert = j; Speicher.Sichern(j); }
        }

        static readonly string[] stoererNamen = { "iCUE", "RazerAppEngine", "Razer Synapse 3", "SignalRgb", "OpenRGB" };
        static void StoererSuchen()
        {
            var l = Prozesse.Laufende(stoererNamen);
            if (!l.SequenceEqual(Stoerer)) { bool neu = l.Except(Stoerer).Any(); Stoerer = l; Geaendert(); var a = StoererGefunden; if (neu && a != null) a(string.Join(", ", l)); }
        }
        public static void StoererBeenden()
        {
            foreach (var n in Stoerer.ToList()) foreach (var p in Process.GetProcessesByName(n)) { try { p.Kill(); } catch (Exception e) { Speicher.Log(n + " ließ sich nicht beenden: " + e.Message); } p.Dispose(); }
        }

        static readonly F[] licht = new F[Geometrie.Anzahl]; static readonly byte[] raus = new byte[Geometrie.Anzahl * 3];

        // Welche gedachte LED zeigt die LED k im Lüfter l? Berücksichtigt Einbaurichtung und Reihenfolge.
        public static int Platz(int nr, GeraetEinstellung g)
        {
            int l = nr / 16, k = nr % 16, q = ((g.drehung[l] % 4) + 4) % 4;
            if (k < 4) { if (g.gegenlauf) k = (4 - k) % 4; k = (k - q + 4) % 4; }
            else { int j = k - 4; if (g.gegenlauf) j = (8 - j + 12) % 12; k = 4 + (j - 3 * q + 24) % 12; }
            return (g.umkehren ? 3 - l : l) * 16 + k;
        }

        static byte B(double v) { return (byte)(v <= 0 ? 0 : v >= 1 ? 255 : (int)Math.Round(v * 255)); }
        static F Kalibriert(F c, GeraetEinstellung g) { return new F(c.R * g.rot / 100.0, c.G * g.gruen / 100.0, c.B * g.blau / 100.0); }

        // ---------- Kanäle: vier Lüfter, Tastatur, Maus ----------
        static readonly Dictionary<string, Lauf> eigene = new Dictionary<string, Lauf>();                              // Szenen, die nur auf einzelnen Geräten laufen
        static readonly string[] kanalKey = new string[6]; static readonly double[] kanalBlende = { 1, 1, 1, 1, 1, 1 }, kanalHell = { 1, 1, 1, 1, 1, 1 };
        static readonly F[][] kanalNeu = Enumerable.Range(0, 4).Select(i => new F[16]).ToArray();
        static readonly F[][] kanalIst = Enumerable.Range(0, 6).Select(i => new F[16]).ToArray(), kanalAlt = Enumerable.Range(0, 6).Select(i => new F[16]).ToArray();
        static int blitzKanal = -1; static DateTime blitzBis; static double blitzStaerke;
        static Kanal K(int nr) { return D.kanaele[Kanal.Alle[nr]]; }
        static bool Haupt(Kanal k) { return k.modus == "mit" || (k.modus == "szene" && k.szene == D.szene); }

        static readonly HashSet<string> gebraucht = new HashSet<string>();
        static void KanaeleSchritt(double dt)
        {
            gebraucht.Clear(); for (int i = 0; i < 6; i++) if (K(i).modus == "szene" && !Haupt(K(i))) gebraucht.Add(K(i).szene);
            if (eigene.Count > 0) foreach (string id in eigene.Keys.Where(x => !gebraucht.Contains(x)).ToList()) eigene.Remove(id);
            foreach (string id in gebraucht) { Lauf l; var s = D.Finde(id); if (s == null) continue; if (!eigene.TryGetValue(id, out l)) eigene[id] = l = new Lauf(s); l.S = s; l.Schritt(dt, Sinne); }
            for (int i = 0; i < 6; i++)
            {
                var k = K(i); string key = Haupt(k) ? "" : k.modus + "|" + (k.modus == "szene" ? k.szene : "");
                if (kanalKey[i] == null) { kanalKey[i] = key; kanalHell[i] = k.hell / 100.0; }
                if (kanalKey[i] != key) { kanalKey[i] = key; Array.Copy(kanalIst[i], kanalAlt[i], 16); kanalBlende[i] = 0; }
                kanalBlende[i] = Math.Min(1, kanalBlende[i] + dt / 0.5);
                double hz = k.hell / 100.0; kanalHell[i] += (hz - kanalHell[i]) * (1 - Math.Exp(-dt / 0.07)); if (Math.Abs(hz - kanalHell[i]) < 0.001) kanalHell[i] = hz;
            }
            blitzStaerke += ((blitzKanal >= 0 && DateTime.UtcNow < blitzBis ? 1 : 0) - blitzStaerke) * (1 - Math.Exp(-dt / 0.09)); if (blitzStaerke < 0.004) blitzStaerke = 0;
        }
        // platz = gedachte LED 0 bis 63 bei Lüftern, -1 bei Tastatur und Maus
        static F KanalFarbe(int nr, int platz, F punkt)
        {
            var k = K(nr); F c; Lauf l;
            if (Haupt(k)) c = platz < 0 ? punkt : licht[platz];
            else if (k.modus == "eigen") c = F.Hex(k.farbe);
            else if (k.modus == "szene" && eigene.TryGetValue(k.szene, out l)) c = platz < 0 ? l.Punkt() : l.Luefter(platz);
            else c = new F();
            return kanalBlende[nr] >= 1 ? c : F.Mix(kanalAlt[nr][platz < 0 ? 0 : platz % 16], c, Mathe.Weich(kanalBlende[nr]));
        }
        static F Geblitzt(int nr, F c, double h) { return blitzStaerke == 0 ? c * h : nr == blitzKanal ? F.Mix(c * h, new F(1, 1, 1) * Math.Max(0.25, h), 0.6 * blitzStaerke) : c * h * (1 - 0.88 * blitzStaerke); }

        static bool Laeuft(string m)
        {
            if (lauf.S.muster == m || (alt != null && alt.S.muster == m)) return true;
            if (eigene.Count > 0) foreach (var l in eigene.Values) if (l.S.muster == m) return true;
            return false;
        }
        static readonly byte[] rausVorher = new byte[Geometrie.Anzahl * 3]; static int gleicheBilder;      // für den Ruhetakt
        static int tastaturVorher; static void RuheZaehlen(bool sinne, int tastatur)
        {
            bool gleich = !sinne && tastatur == tastaturVorher; tastaturVorher = tastatur; for (int i = 0; i < raus.Length; i++) if (raus[i] != rausVorher[i]) { gleich = false; rausVorher[i] = raus[i]; }
            gleicheBilder = gleich && Thread.VolatileRead(ref Zuschauer) == 0 ? gleicheBilder + 1 : 0;
        }

        static void Rechnen(double dt, int nr)
        {
            // Sinne nur einschalten, wenn eine Szene sie braucht
            bool musik = Laeuft("musik"), bild = Laeuft("bildschirm"), tipp = Laeuft("tippen"); Auslastung.Uebertragen(Sinne, dt, Laeuft("auslastung"));
            if (musik) Musik.An(); else Musik.Aus();
            if (bild) BildschirmFarben.An(); else BildschirmFarben.Aus();
            Musik.Uebertragen(Sinne); BildschirmFarben.Uebertragen(Sinne, dt); Tippen.Uebertragen(Sinne, dt, tipp);

            // Helligkeit
            double hz = D.helligkeit, schritt = hRate * dt; hIst = Math.Abs(hz - hIst) <= schritt ? hz : hIst + Math.Sign(hz - hIst) * schritt;
            bool an = D.an && !(gesperrt && D.sperreAus);
            anIst = an ? Math.Min(1, anIst + dt / 0.5) : Math.Max(0, anIst - dt / 0.5);
            TimerRechnen(dt);
            double h = hIst * Mathe.Weich(anIst) * timerFaktor / 100; hSanft += (h * 100 - hSanft) * (1 - Math.Exp(-dt / 0.07)); if (Math.Abs(h * 100 - hSanft) < 0.05) hSanft = h * 100;
            double hs = hSanft / 100;

            // Farben
            lauf.Schritt(dt, Sinne);
            if (alt != null) alt.Schritt(dt, Sinne);
            if (blende < 1) { blende += dt / blendeDauer; if (blende >= 1) { alt = null; standbild = null; blende = 1; } }
            double bl = Mathe.Weich(blende);
            for (int i = 0; i < licht.Length; i++) { F c = lauf.Luefter(i); licht[i] = blende >= 1 ? c : F.Mix(standbild != null ? standbild[i] : alt.Luefter(i), c, bl); }
            F punkt = lauf.Punkt(); if (blende < 1) punkt = F.Mix(standbild != null ? standPunkt : alt.Punkt(), punkt, bl); punktIst = punkt;
            KanaeleSchritt(dt);

            // Lüfter
            var gl = D.geraete["luefter"]; bool zeigt = zeigen >= 0 && DateTime.UtcNow < zeigenBis;
            for (int i = 0; i < licht.Length; i++)
            {
                int p = Platz(i, gl); F c;
                if (zeigt)
                {
                    var led = Geometrie.Leds[p]; double lauft = Mathe.Frac((zeigenBis - DateTime.UtcNow).TotalSeconds * -0.4);
                    c = (i / 16) != zeigen || led.Innen ? new F() : led.Winkel < 0.01 ? new F(1, 1, 1) : new F(0, 0.05, 1) * Math.Pow(1 - Mathe.Frac(lauft - led.Winkel), 6);
                    c = Kalibriert(c, gl);
                }
                else { int l = i / 16; F roh = KanalFarbe(l, p, punkt); kanalNeu[l][p % 16] = roh; c = Kalibriert(Geblitzt(l, roh, hs * kanalHell[l]), gl); }
                raus[i * 3] = B(c.R); raus[i * 3 + 1] = B(c.G); raus[i * 3 + 2] = B(c.B);
            }
            if (!zeigt) { zeigen = -1; for (int l = 0; l < 4; l++) Array.Copy(kanalNeu[l], kanalIst[l], 16); }
            Luefter.Setzen(raus);

            // Tastatur: Die Helligkeit läuft über das Gerät selbst, damit Fn+F11 und Fn+F12 mitspielen
            var gt = D.geraete["tastatur"]; F rt = kanalIst[4][0] = KanalFarbe(4, -1, punkt), ct = Kalibriert(rt * kanalHell[4], gt);
            int th = (int)Math.Round(h * 255);
            // Am Anschlag ändert Fn+F11 oder Fn+F12 nichts mehr und wäre nicht zu erkennen: einen Schritt Platz lassen, „aus“ kommt dann über Schwarz
            if (Tasten.Getauscht(10) || Tasten.Getauscht(11)) { if (th < 1) ct = new F(); th = Math.Max(1, Math.Min(254, th)); }
            Tastatur.Setzen(B(ct.R), B(ct.G), B(ct.B), th, hIst == hz && (anIst == 0 || anIst == 1) && (timerFaktor == 1 || anIst == 0));

            RuheZaehlen(musik || bild || tipp, B(ct.R) << 16 | B(ct.G) << 8 | B(ct.B));

            // Maus
            var gm = D.geraete["maus"]; kanalIst[5][0] = KanalFarbe(5, -1, punkt);
            if (Maus.Stecktest && (DateTime.UtcNow - Maus.TestSeit).TotalMinutes > 5) { Maus.TestEnde(); Geaendert(); }
            if (!Maus.Stecktest) { bool live = gm.betrieb == "live"; Maus.Setzen(live ? MausLive(gm, kanalIst[5][0], hs * kanalHell[5]) : MausSparsam(gm, an), live); }

            if (Thread.VolatileRead(ref Zuschauer) > 0) Vorschau(gt, gm, punkt, hs, nr, dt);
        }

        static MausGeraet.Ziel MausLive(GeraetEinstellung g, F c, double h)
        {
            F k = Kalibriert(c * h, g); var z = new MausGeraet.Ziel { R = B(k.R), G = B(k.G), B = B(k.B), Modus = 1, Wert = 10 };
            return z;
        }
        static string mausAnlass = ""; static bool mausOffen; static DateTime mausAb; static F mausFarbe = new F(1, 1, 1);
        static MausGeraet.Ziel MausSparsam(GeraetEinstellung g, bool an)
        {
            int stufe = (int)Math.Ceiling(D.helligkeit / 10.0);
            var k = K(5); if (!an || k.modus == "aus" || stufe == 0) return new MausGeraet.Ziel();
            var s = Haupt(k) ? lauf.S : D.Finde(k.szene) ?? lauf.S; F c;
            if (k.modus == "eigen") c = F.Hex(k.farbe);
            else if (s.muster == "tageslauf") c = Lauf.Tag(Math.Floor(DateTime.Now.TimeOfDay.TotalHours));
            else if (s.farben.Count == 0)
            {
                // Freie Farben: Die Maus übernimmt die Farbe, die beim Umschalten gerade leuchtet
                string key = s.id + "|" + stufe; bool neueSzene = !mausAnlass.StartsWith(s.id + "|");
                if (key != mausAnlass) { mausAnlass = key; mausAb = DateTime.UtcNow.AddSeconds(neueSzene ? 1.2 : 0); mausOffen = true; }
                if (mausOffen && DateTime.UtcNow >= mausAb) { mausFarbe = kanalIst[5][0]; mausOffen = false; }
                c = mausFarbe;
            }
            else if (s.farben.Count >= 2 && (s.muster == "fliessen" || s.muster == "verlauf")) c = F.Mix(F.Hex(s.farben[0]), F.Hex(s.farben[1]), 0.5);
            else c = F.Hex(s.farben[Math.Min(s.muster == "feuer" || s.muster == "polarlicht" ? 1 : 0, s.farben.Count - 1)]);
            c = Kalibriert(c * (k.hell / 100.0), g);
            return new MausGeraet.Ziel { R = B(c.R), G = B(c.G), B = B(c.B), Modus = 1, Wert = (byte)stufe };
        }

        static void Hex(StringBuilder sb, F c) { sb.Append(((int)Math.Round(F.Srgb(c.R) * 255)).ToString("X2")).Append(((int)Math.Round(F.Srgb(c.G) * 255)).ToString("X2")).Append(((int)Math.Round(F.Srgb(c.B) * 255)).ToString("X2")); }
        static void Vorschau(GeraetEinstellung gt, GeraetEinstellung gm, F punkt, double h, int nr, double dt)
        {
            var gl = D.geraete["luefter"]; var sb = new StringBuilder(400);
            for (int i = 0; i < licht.Length; i++)
            {
                // Vorschau zeigt, was wirklich an der Stelle leuchtet (Reihenfolge und Drehsinn eingerechnet)
                int l = i / 16; Hex(sb, Geblitzt(l, KanalFarbe(l, (gl.umkehren ? 3 - l : l) * 16 + Spiegel(i % 16, gl.gegenlauf), punkt), h * kanalHell[l]));
            }
            Hex(sb, kanalIst[4][0] * (h * kanalHell[4]));
            F mc;
            if (gm.betrieb == "live") mc = kanalIst[5][0] * (h * kanalHell[5]);
            else { var z = MausSparsam(gm, D.an); mc = z.Modus == 0 ? new F() : new F(z.R / 255.0 * 100 / Math.Max(1, gm.rot), z.G / 255.0 * 100 / Math.Max(1, gm.gruen), z.B / 255.0 * 100 / Math.Max(1, gm.blau)) * h; }
            Hex(sb, mc);
            Bild = sb.Append(((int)Math.Round(Mathe.Klemm(h) * 255)).ToString("X2")).ToString();        // am Ende die Gesamthelligkeit

            if (nr % 3 != 0) return;
            var k = new StringBuilder("{"); bool erste = true;
            foreach (var s in D.szenen)
            {
                Lauf la; if (!kachelLaeufe.TryGetValue(s.id, out la)) kachelLaeufe[s.id] = la = new Lauf(s);
                la.S = s; la.Schritt(dt * 3, ruheSinne);
                if (!erste) k.Append(','); erste = false; k.Append('"').Append(s.id).Append("\":\"");
                for (int i = 0; i < 16; i++) Hex(k, la.Kachel(i));
                k.Append('"');
            }
            Kacheln = k.Append('}').ToString();
        }
        static int Spiegel(int k, bool g) { return !g ? k : k < 4 ? (4 - k) % 4 : 4 + (8 - (k - 4) + 12) % 12; }
        static readonly Sinne ruheSinne = new Sinne { Tipp = 0.5, Last = 0.62, Bild = new[] { F.Hex("#1B3A66"), F.Hex("#2F7FA8"), F.Hex("#D98A4A"), F.Hex("#6B2440") } };
    }
}
