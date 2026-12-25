// Alles, was gespeichert wird: Szenen, Zeitplan, Geräte, Einstellungen.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Lichtpult
{
    public class Szene
    {
        public string id = "", name = "", muster = "einfarbig", gruppe = "ruhig";
        public List<string> farben = new List<string>();
        public int tempo = 50;
        public bool eigene, favorit, rueck;                       // rueck = Laufrichtung umgekehrt
        public Dictionary<string, Kanal> kanaele;                 // nur Mischungen: eigenes Licht einzelner Geräte
        public Szene() { }
        public Szene(string i, string n, string g, string m, int t, params string[] f) { id = i; name = n; gruppe = g; muster = m; tempo = t; farben = f.ToList(); }
        public Szene Kopie() { return new Szene { id = id, name = name, muster = muster, gruppe = gruppe, farben = farben.ToList(), tempo = tempo, eigene = eigene, favorit = favorit, rueck = rueck, kanaele = Kanal.Kopie(kanaele) }; }

        // Alle Szenen ab Werk. Farbwelle und Abendrot entsprechen den beiden früheren iCUE-Profilen.
        public static List<Szene> Werk()
        {
            return new List<Szene>
            {
                new Szene("farbwelle","Farbwelle","ruhig","farbwelle",42),
                new Szene("dynamisch","Dynamisch","ruhig","fliessen",30),
                new Szene("abendrot","Abendrot","ruhig","fliessen",50,"#FF0091","#FF6B00"),
                new Szene("polarlicht","Polarlicht","ruhig","polarlicht",50,"#7A2BFF","#00B4FF","#00FFA2","#4DFF4D"),
                new Szene("ozean","Ozean","ruhig","polarlicht",44,"#0026FF","#0090FF","#00F0E0"),
                new Szene("kirschbluete","Kirschblüte","ruhig","fliessen",42,"#FF6FA5","#FFC2D6","#FF3D86"),
                new Szene("meine-farbe","Meine Farbe","ruhig","einfarbig",50,"#00A2FF"),
                new Szene("konzentration","Konzentration","ruhig","einfarbig",50,"#FFD2A1"),
                new Szene("atem","Atempause","ruhig","atmen",44,"#5CA8FF","#A77BFF"),
                new Szene("lavalampe","Lavalampe","ruhig","polarlicht",40,"#FF1E00","#FF7A00","#FF0055","#8A00FF"),
                new Szene("sonnenuntergang","Sonnenuntergang","ruhig","verlauf",48,"#FF3D00","#FFA000","#FF2E7E","#6A1BFF"),
                new Szene("neonnacht","Neonnacht","ruhig","verlauf",44,"#FF00A8","#7A00FF","#00E5FF"),
                new Szene("kaminfeuer","Kaminfeuer","lebendig","feuer",46,"#8A0A00","#FF4A00","#FFB02E"),
                new Szene("regenbogen","Regenbogen","lebendig","ring",50,"#FF0000","#FFC400","#00FF3C","#00E5FF","#1F3DFF","#FF00C8"),
                new Szene("kreisel","Kreisel","lebendig","kreisel",50,"#00D9FF","#FF2FA8"),
                new Szene("schlange","Schlange","lebendig","schlange",50,"#00FF9D","#00A2FF","#8A2BFF"),
                new Szene("vierklang","Vierklang","lebendig","vierklang",50,"#FF1048","#FFB400","#00E08A","#2E6BFF"),
                new Szene("echo","Echo","lebendig","echo",50,"#00D9FF","#7A3CFF","#FF2FA8"),
                new Szene("sternenhimmel","Sternenhimmel","lebendig","funkeln",46,"#0A1466","#FFFFFF","#9FD0FF","#FFE3B0"),
                new Szene("gewitter","Gewitter","lebendig","gewitter",50,"#141A6B","#3A2C9E","#EAF2FF"),
                new Szene("herzschlag","Herzschlag","lebendig","herzschlag",50,"#FF1030"),
                new Szene("musik","Musik","reagiert","musik",50,"#FF2FA8","#7A3CFF","#00D9FF"),
                new Szene("kino","Kino","reagiert","bildschirm",50),
                new Szene("tippen","Tippen","reagiert","tippen",50,"#0A5BFF","#B02BFF","#FF3D7F"),
                new Szene("uhr","Uhr","reagiert","uhr",50,"#FF5A1F","#FFFFFF","#2E8BFF"),
                new Szene("auslastung","Auslastung","reagiert","auslastung",50,"#00C8FF","#A033FF","#FF1E3C"),
                new Szene("tageslauf","Tageslauf","reagiert","tageslauf",50)
            };
        }
    }

    public class Zeitpunkt
    {
        public string id = "", zeit = "08:00", szene = "";      // szene leer = bisherige beibehalten
        public List<int> tage = new List<int> { 0, 1, 2, 3, 4, 5, 6 };  // 0 = Montag
        public int helligkeit = 100, dauer = 2;                  // dauer = Überblenden in Minuten
    }

    // Ein einzeln einstellbares Gerät: jeder Lüfter für sich, Tastatur, Maus
    public class Kanal
    {
        public string modus = "mit", szene = "", farbe = "#FFFFFF";   // mit | szene | eigen | aus
        public int hell = 100;                                        // Anteil an der Gesamthelligkeit
        public static readonly string[] Alle = { "l1", "l2", "l3", "l4", "tastatur", "maus" };
        public static readonly string[] Modi = { "mit", "szene", "eigen", "aus" };
        public Kanal Kopie() { return new Kanal { modus = modus, szene = szene, farbe = farbe, hell = hell }; }
        public static Dictionary<string, Kanal> Kopie(Dictionary<string, Kanal> d) { return d == null ? null : d.ToDictionary(x => x.Key, x => x.Value.Kopie()); }
        public static Dictionary<string, Kanal> Neu() { return Alle.ToDictionary(k => k, k => new Kanal()); }
        public static Dictionary<string, Kanal> Richten(Dictionary<string, Kanal> d, List<Szene> szenen)
        {
            var r = Neu(); if (d != null) foreach (string k in Alle) if (d.ContainsKey(k) && d[k] != null) r[k] = d[k];
            foreach (var k in r.Values)
            {
                if (!Modi.Contains(k.modus) || (k.modus == "szene" && !szenen.Any(s => s.id == k.szene))) k.modus = "mit";
                if (!F.HexGueltig(k.farbe)) k.farbe = "#FFFFFF"; k.hell = Math.Max(5, Math.Min(100, k.hell));
            }
            return r;
        }
    }

    public class GeraetEinstellung
    {
        public string modus = "mit", farbe = "#FFFFFF";          // stehen jetzt in Kanal, hier nur noch zum Übernehmen alter Einstellungen
        public int hell = 100, rot = 100, gruen = 80, blau = 90; // Farbabgleich in Prozent
        public bool umkehren, gegenlauf;                          // nur Lüfter
        public List<int> drehung = new List<int> { 0, 0, 0, 0 };  // nur Lüfter: Vierteldrehungen je Lüfter
        public string betrieb = "sparsam";                        // nur Maus: sparsam | live
    }

    public class Daten
    {
        public int version = 1;
        public bool an = true, zeitplanAn = false;
        public double helligkeit = 100;
        public string szene = "farbwelle";
        public List<Szene> szenen = Szene.Werk();
        public List<Zeitpunkt> zeitplan = new List<Zeitpunkt>
        {
            new Zeitpunkt { id = "tag", zeit = "08:00", szene = "farbwelle", helligkeit = 100 },
            new Zeitpunkt { id = "abend", zeit = "18:00", szene = "farbwelle", helligkeit = 50 },
            new Zeitpunkt { id = "nacht", zeit = "20:00", szene = "abendrot", helligkeit = 33 }
        };
        public string zuletztGeplant = "";                        // Zeitpunkt der letzten automatischen Umschaltung
        public Dictionary<string, GeraetEinstellung> geraete = new Dictionary<string, GeraetEinstellung>
        {
            { "luefter", new GeraetEinstellung() }, { "tastatur", new GeraetEinstellung() }, { "maus", new GeraetEinstellung() }
        };
        public Dictionary<string, Kanal> kanaele, kanaeleVorher;  // vorher = Stand, bevor eine Mischung gewählt wurde
        public string mischung = "", timerAus = "";              // Mischung, aus der die Kanäle stammen. Zeit, zu der der Timer ausgeschaltet hat
        public Dictionary<string, string> namen = new Dictionary<string, string>();
        public bool anzeige = true, sperreAus = false, farbtestFertig = false;
        public bool tastenAn = false; public List<string> tasten = Tasten.Werk();   // F1 bis F12 ohne Fn

        public Szene Finde(string id) { return szenen.FirstOrDefault(s => s.id == id); }
        public Szene Aktiv { get { return Finde(szene) ?? szenen[0]; } }
    }

    public static class Speicher
    {
        public static string Ordner = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "daten");
        static string Datei { get { return Path.Combine(Ordner, "einstellungen.json"); } }
        static readonly object sperre = new object();
        public static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = 4000000 }; }

        public static Daten Laden()
        {
            foreach (string f in new[] { Datei, Datei + ".sicherung" })
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    var d = Json().Deserialize<Daten>(File.ReadAllText(f, Encoding.UTF8));
                    if (d != null && d.szenen != null && d.szenen.Count > 0) return Richten(d);
                }
                catch (Exception e) { Log("Einstellungen nicht lesbar (" + Path.GetFileName(f) + "): " + e.Message); }
            }
            return Richten(new Daten());
        }

        static Daten Richten(Daten d)
        {
            // Neue Szenen ab Werk kommen an ihren Platz, nicht ans Ende
            int platz = 0;
            foreach (var w in Szene.Werk()) { int i = d.szenen.FindIndex(s => s.id == w.id); if (i < 0) { i = Math.Min(platz, d.szenen.Count); d.szenen.Insert(i, w); } platz = i + 1; }
            d.szenen.RemoveAll(s => string.IsNullOrEmpty(s.id) || MusterInfo.Finde(s.muster) == null);
            foreach (string g in new[] { "luefter", "tastatur", "maus" }) if (!d.geraete.ContainsKey(g) || d.geraete[g] == null) d.geraete[g] = new GeraetEinstellung();
            d.zeitplan = (d.zeitplan ?? new List<Zeitpunkt>()).Where(z => Zeitplan.ZeitGueltig(z.zeit)).ToList();
            if (d.kanaele == null)
            {
                // Erster Start mit einzeln steuerbaren Lüftern: bisherige Geräteeinstellungen übernehmen
                d.kanaele = Kanal.Neu();
                foreach (string k in Kanal.Alle) { var g = d.geraete[k[0] == 'l' ? "luefter" : k]; d.kanaele[k] = new Kanal { modus = g.modus, farbe = g.farbe, hell = g.hell }; }
                foreach (string f in new[] { "dynamisch", "abendrot", "farbwelle" }) d.Finde(f).favorit = true;
            }
            d.kanaele = Kanal.Richten(d.kanaele, d.szenen); foreach (var s in d.szenen) if (s.kanaele != null) s.kanaele = Kanal.Richten(s.kanaele, d.szenen);
            if (d.mischung == null || d.Finde(d.mischung) == null || d.Finde(d.mischung).kanaele == null) d.mischung = ""; if (d.kanaeleVorher != null) d.kanaeleVorher = Kanal.Richten(d.kanaeleVorher, d.szenen);
            if (d.namen == null) d.namen = new Dictionary<string, string>(); if (d.timerAus == null) d.timerAus = "";
            foreach (var g in d.geraete.Values) if (g.drehung == null || g.drehung.Count != 4) g.drehung = new List<int> { 0, 0, 0, 0 };
            if (d.tasten == null || d.tasten.Count != 12 || !d.tasten.All(Tasten.Gueltig)) d.tasten = Tasten.Werk();
            if (double.IsNaN(d.helligkeit)) d.helligkeit = 100;
            d.helligkeit = Math.Max(0, Math.Min(100, d.helligkeit));
            return d;
        }

        // Erst in eine neue Datei schreiben, dann tauschen: ein Absturz kann so nichts zerstören.
        public static void Sichern(string json)
        {
            lock (sperre)
            {
                try
                {
                    Directory.CreateDirectory(Ordner);
                    string neu = Datei + ".neu";
                    File.WriteAllText(neu, json, new UTF8Encoding(false));
                    if (File.Exists(Datei)) File.Replace(neu, Datei, Datei + ".sicherung"); else File.Move(neu, Datei);
                }
                catch (Exception e) { Log("Speichern fehlgeschlagen: " + e.Message); }
            }
        }

        public static void Log(string t)
        {
            lock (sperre)
            {
                try
                {
                    Directory.CreateDirectory(Ordner);
                    string f = Path.Combine(Ordner, "lichtpult.log");
                    var fi = new FileInfo(f);
                    if (fi.Exists && fi.Length > 400000) { File.Copy(f, f + ".alt", true); File.Delete(f); }
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + t + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }
    }

    public static class Zeitplan
    {
        public static bool ZeitGueltig(string z)
        {
            TimeSpan t; return z != null && TimeSpan.TryParseExact(z, "hh\\:mm", null, out t) && t.TotalHours < 24;
        }
        public static int Wochentag(DateTime d) { return ((int)d.DayOfWeek + 6) % 7; }

        // Der jüngste Punkt, der zum Zeitpunkt "jetzt" schon dran war.
        public static Zeitpunkt Letzter(List<Zeitpunkt> plan, DateTime jetzt, out DateTime wann)
        {
            Zeitpunkt best = null; wann = DateTime.MinValue;
            for (int t = 0; t <= 7; t++)
            {
                DateTime tag = jetzt.Date.AddDays(-t);
                foreach (var z in plan)
                {
                    if (!z.tage.Contains(Wochentag(tag))) continue;
                    DateTime w = tag + TimeSpan.ParseExact(z.zeit, "hh\\:mm", null);
                    if (w <= jetzt && w > wann) { best = z; wann = w; }
                }
                if (best != null) return best;
            }
            return best;
        }
        public static Zeitpunkt Naechster(List<Zeitpunkt> plan, DateTime jetzt, out DateTime wann)
        {
            Zeitpunkt best = null; wann = DateTime.MaxValue;
            for (int t = 0; t <= 7 && best == null; t++)
            {
                DateTime tag = jetzt.Date.AddDays(t);
                foreach (var z in plan)
                {
                    if (!z.tage.Contains(Wochentag(tag))) continue;
                    DateTime w = tag + TimeSpan.ParseExact(z.zeit, "hh\\:mm", null);
                    if (w > jetzt && w < wann) { best = z; wann = w; }
                }
            }
            return best;
        }
    }
}
