// Alle Lichtmuster. Jede LED hat einen Platz (Lüfter, Ring, Winkel), Tastatur und Maus haben je eine Zone.
using System;
using System.Collections.Generic;

namespace Lichtpult
{
    public class Led { public int Luefter, Nr; public bool Innen; public double Winkel, X, Y; }

    public static class Geometrie
    {
        public const int Luefter = 4, JeLuefter = 16, Anzahl = 64;
        public static readonly Led[] Leds = Bauen();
        static Led[] Bauen()
        {
            var r = new Led[Anzahl];
            for (int i = 0; i < Anzahl; i++)
            {
                int l = i / JeLuefter, k = i % JeLuefter;
                bool innen = k < 4;
                // Corsair LL: 0..3 innen (oben, links, unten, rechts), 4..15 außen, beides gegen den Uhrzeigersinn
                double w = innen ? Mathe.Frac(1 - k * 0.25) : Mathe.Frac((300 - 30 * (k - 4)) / 360.0);
                double rad = innen ? 0.35 : 0.9;
                r[i] = new Led { Luefter = l, Nr = i, Innen = innen, Winkel = w, X = (l + 0.5 + rad * 0.5 * Mathe.Sin(w)) / Luefter, Y = 0.5 - rad * 0.5 * Mathe.Sin(w + 0.25) };
            }
            return r;
        }
    }

    // Was das Programm „spürt“: Musik, Bildschirm, Tastendrücke
    public class Sinne
    {
        public double[] Band = new double[4];
        public double Bass, Stille = 1;
        public F[] Bild = new F[4];
        public double Tipp, Last;                                   // Last = Auslastung des Prozessors, 0 bis 1
        public readonly List<double> Wellen = new List<double>();   // Alter der letzten Anschläge in Sekunden
    }

    public class MusterInfo
    {
        public string id, name, beschreibung;
        public int minFarben, maxFarben;
        public bool tempo, richtung;                                // richtung = lässt sich umkehren
        public MusterInfo(string i, string n, string b, int min, int max, bool t, bool r = false) { id = i; name = n; beschreibung = b; minFarben = min; maxFarben = max; tempo = t; richtung = r; }

        public static readonly MusterInfo[] Alle =
        {
            new MusterInfo("farbwelle","Farbwelle","Eine neue Farbe zieht langsam über alles hinweg. Ohne eigene Farben wählt sie frei.",0,6,true,true),
            new MusterInfo("fliessen","Fließen","Alle Geräte zeigen gleichzeitig dieselbe Farbe und gleiten langsam weiter. Ohne eigene Farben geht es durch alle Farben.",0,6,true),
            new MusterInfo("einfarbig","Einfarbig","Eine ruhige, feste Farbe.",1,1,false),
            new MusterInfo("atmen","Atmen","Das Licht hebt und senkt sich wie ein Atemzug.",1,6,true),
            new MusterInfo("verlauf","Verlauf","Ein Farbverlauf wandert über die Lüfter.",2,6,true,true),
            new MusterInfo("ring","Farbring","Die Farben drehen sich als Ring in jedem Lüfter.",2,6,true,true),
            new MusterInfo("kreisel","Kreisel","Lichtpunkte mit Schweif kreisen, innen und außen gegenläufig.",1,4,true,true),
            new MusterInfo("schlange","Schlange","Ein Lichtpunkt schlängelt sich durch alle vier Lüfter und wieder zurück.",1,5,true,true),
            new MusterInfo("vierklang","Vierklang","Jeder Lüfter hat seine eigene Farbe. Nach einer Weile rücken alle eins weiter.",2,6,true,true),
            new MusterInfo("echo","Echo","Wellen laufen von innen nach außen, ein Lüfter nach dem anderen.",1,5,true,true),
            new MusterInfo("polarlicht","Polarlicht","Weiche Schleier, die ineinanderlaufen.",2,5,true),
            new MusterInfo("feuer","Feuer","Glut und Flammen, unten heißer als oben.",2,4,true),
            new MusterInfo("funkeln","Funkeln","Ruhiger Grund, auf dem einzelne Punkte aufleuchten.",2,5,true),
            new MusterInfo("gewitter","Gewitter","Dunkle Wolken, ab und zu ein Blitz.",2,4,true),
            new MusterInfo("herzschlag","Herzschlag","Zwei kurze Schläge, dann Pause.",1,4,true),
            new MusterInfo("musik","Musik","Jeder Lüfter zeigt einen Tonbereich, der Bass bewegt den Rest.",2,5,true),
            new MusterInfo("bildschirm","Bildschirm","Übernimmt die Farben, die gerade auf dem Monitor zu sehen sind.",0,0,false),
            new MusterInfo("tippen","Tippen","Jeder Tastendruck schickt eine Welle los.",2,4,false),
            new MusterInfo("uhr","Uhr","Der Ring wird zum Zifferblatt. Die drei Farben sind Stunde, Minute und Sekunde.",3,3,false),
            new MusterInfo("auslastung","Auslastung","Der Ring füllt sich, je mehr dein Prozessor arbeitet. Die Farben gehen von ruhig nach heiß.",2,4,false),
            new MusterInfo("tageslauf","Tageslauf","Morgens warm, mittags klar, abends golden, nachts rot.",0,0,false)
        };
        public static MusterInfo Finde(string id) { foreach (var m in Alle) if (m.id == id) return m; return null; }
    }

    // Eine laufende Szene mit eigenem Zeitgefühl
    public class Lauf
    {
        public Szene S;
        public double P;                       // Zeit im Muster, vom Tempo gestreckt
        readonly Random zufall = new Random();
        readonly double startton;
        readonly double[] funken = new double[Geometrie.Anzahl];
        readonly int[] funkenFarbe = new int[Geometrie.Anzahl];
        double blitz, blitzNach = -1, naechsterBlitz = 2.5; readonly double[] blitzOrt = new double[4];
        F[] pal = new F[0]; string palKey = "";
        Sinne sinne = new Sinne(); bool inKachel;
        internal static Func<DateTime> Jetzt = () => DateTime.Now;     // nur für Tests austauschbar

        public Lauf(Szene s) { S = s; startton = zufall.NextDouble(); }

        public static double TempoFaktor(int tempo) { return Math.Pow(2, (tempo - 50) / 15.0); }

        public void Schritt(double dt, Sinne sn)
        {
            sinne = sn;
            string key = string.Join(",", S.farben);
            if (key != palKey) { palKey = key; pal = new F[S.farben.Count]; for (int i = 0; i < pal.Length; i++) pal[i] = F.Hex(S.farben[i]); }
            double d = dt * TempoFaktor(S.tempo);
            P += d;
            if (S.muster == "funkeln")
            {
                double ab = Math.Exp(-d * 1.5);
                for (int i = 0; i < funken.Length; i++)
                {
                    funken[i] *= ab;
                    if (zufall.NextDouble() < d * 0.14) { funken[i] = 0.6 + 0.4 * zufall.NextDouble(); funkenFarbe[i] = zufall.Next(1, Math.Max(2, pal.Length)); }
                }
            }
            if (S.muster == "gewitter")
            {
                blitz *= Math.Exp(-dt * 7);
                if (P >= naechsterBlitz)
                {
                    blitz = 1; blitzNach = P + 0.22;
                    int m = zufall.Next(4); for (int i = 0; i < 4; i++) blitzOrt[i] = Math.Max(0.15, 1 - 0.45 * Math.Abs(i - m));
                    naechsterBlitz = P + 4 + 9 * zufall.NextDouble();
                }
                if (blitzNach > 0 && P >= blitzNach) { blitz = Math.Max(blitz, 0.6); blitzNach = -1; }
            }
        }

        F Pal(double u)                         // Verlauf im Kreis
        {
            int n = pal.Length; if (n == 0) return F.Hsv(u, 0.92, 1); if (n == 1) return pal[0];
            u = Mathe.Frac(u) * n; int i = (int)u % n; return F.Mix(pal[i], pal[(i + 1) % n], Mathe.Weich(u - Math.Floor(u)));
        }
        F PalGerade(double u)                   // Verlauf von der ersten zur letzten Farbe
        {
            int n = pal.Length; if (n == 0) return F.Hsv(u, 0.92, 1); if (n == 1) return pal[0];
            u = Mathe.Klemm(u) * (n - 1); int i = Math.Min((int)u, n - 2); return F.Mix(pal[i], pal[i + 1], u - i);
        }

        public F Luefter(int nr)
        {
            var l = Geometrie.Leds[nr];
            if (S.rueck) return Farbe(1 - l.X, Mathe.Frac(1 - l.Winkel), l.Y, l.Innen, 3 - l.Luefter, nr);
            return Farbe(l.X, l.Winkel, l.Y, l.Innen, l.Luefter, nr);
        }
        // Vorschaubild einer Szene: ein Lichtbogen von links nach rechts, 0 bis 3 innen, 4 bis 15 außen
        public F Kachel(int k)
        {
            bool innen = k < 4; double a = innen ? (k + 0.5) / 4 : (k - 3.5) / 12; if (S.rueck) a = 1 - a;
            inKachel = true; F c = Farbe(a, Mathe.Frac(a + 0.5), 0.95 - 0.9 * Math.Sin(Math.PI * a), innen, Math.Min(3, (int)(a * 4)), k); inKachel = false; return c;
        }
        public F Punkt() { return Farbe(0.5, 0, 0.5, false, -1, -1); }

        F Farbe(double x, double w, double y, bool innen, int lue, int nr)
        {
            bool einzeln = nr < 0; int l = einzeln ? 1 : lue;
            switch (S.muster)
            {
                case "fliessen":
                    if (pal.Length == 0) return F.Hsv(startton + P / 54.0, 1, 1);          // frei: überall gleichzeitig einmal durch alle Farben
                    return Pal(P / (9.0 * pal.Length));
                case "einfarbig": return pal.Length > 0 ? pal[0] : new F(1, 1, 1);
                case "atmen":
                    {
                        double z = P / 5.2; long n = (long)z; double f = z - n;
                        double v = Math.Pow(0.5 - 0.5 * Math.Cos(2 * Math.PI * f), 1.7);
                        return (pal.Length > 0 ? pal[(int)(n % pal.Length)] : new F(1, 1, 1)) * (0.03 + 0.97 * v);
                    }
                case "verlauf": return Pal(x * 0.7 - P * 0.045);
                case "ring": return Pal((einzeln ? 0 : w + l * 0.12) - P * 0.12);
                case "kreisel":
                    {
                        if (einzeln) return Pal(P * 0.05) * (0.8 + 0.2 * Mathe.Sin(P * 0.45));
                        double kopf = innen ? Mathe.Frac(-P * 0.38 + l * 0.25) : Mathe.Frac(P * 0.45 + l * 0.25);
                        double d = innen ? Mathe.Frac(w - kopf) : Mathe.Frac(kopf - w);
                        double v = Math.Max(Math.Pow(1 - d, 3.0), Mathe.Weich((d - 0.94) / 0.06));      // vorn weich, sonst springt jede LED an
                        return Pal(P * 0.05 + (innen ? 0.5 : 0)) * (0.035 + 0.965 * v);
                    }
                case "polarlicht":
                    {
                        double n = Mathe.Sin(x * 1.1 + P * 0.041) + Mathe.Sin(x * 1.9 - P * 0.063 + 0.3 * Math.Sin(P * 0.11));
                        if (!einzeln) n += 0.7 * Mathe.Sin(w + P * 0.05 + l * 0.37);
                        double v = 0.5 + 0.5 * Mathe.Sin(x * 0.8 - P * 0.07 + (einzeln ? 0 : 0.2 * Mathe.Sin(w)));
                        return PalGerade(0.5 + n / 4.6) * (0.28 + 0.72 * Math.Pow(v, 1.3));
                    }
                case "feuer":
                    {
                        double h = 0.45 * Mathe.Rauschen(P * 1.5 + l * 17.3) + 0.55 * Mathe.Rauschen(P * 3.4 + (einzeln ? 0 : nr * 31.7));
                        if (!einzeln) h += 0.38 * (y - 0.5);
                        h = Mathe.Klemm(h);
                        return PalGerade(h) * (0.22 + 0.78 * h);
                    }
                case "funkeln":
                    {
                        F g = (pal.Length > 0 ? pal[0] : new F(0, 0, 0.1)) * (0.75 + 0.25 * Mathe.Sin(P * 0.06 + x));
                        if (einzeln) return F.Mix(g, pal.Length > 1 ? pal[1] : g, 0.25 * Math.Pow(Mathe.Rauschen(P * 0.5), 2));
                        double e = funken[nr]; return F.Mix(g, pal[Math.Min(funkenFarbe[nr] == 0 ? 1 : funkenFarbe[nr], pal.Length - 1)], e);
                    }
                case "gewitter":
                    {
                        F g = PalGerade(0.6 * Mathe.Rauschen(P * 0.35 + x * 3)) * (0.35 + 0.65 * Mathe.Rauschen(P * 0.5 + x * 4 + 50));
                        double b = blitz * (einzeln ? 0.8 : blitzOrt[l]);
                        return F.Mix(g, pal[pal.Length - 1], b);
                    }
                case "herzschlag":
                    {
                        double z = P / 1.05; long n = (long)z; double f = z - n;
                        double a = Math.Exp(-Math.Pow((f - 0.14) / 0.065, 2)) + 0.6 * Math.Exp(-Math.Pow((f - 0.40) / 0.08, 2));
                        double v = Mathe.Klemm(a); if (!einzeln && !innen) v *= 0.85;
                        return Pal(n / 16.0) * (0.07 + 0.93 * v);
                    }
                case "musik":
                    {
                        F ruhe = Pal(x * 0.35 + P * 0.03) * (0.22 + 0.08 * Mathe.Sin(P * 0.1 + x));
                        F laut;
                        if (einzeln) laut = Pal(P * 0.03) * (0.10 + 0.90 * sinne.Bass);
                        else if (innen) laut = Pal(P * 0.03 + 0.5) * (0.06 + 0.94 * sinne.Bass);
                        else
                        {
                            double hoch = Math.Abs(w - 0.5) * 2;                            // unten 0, oben 1
                            double an = Mathe.Weich((sinne.Band[l] * 1.12 - hoch) / 0.16 + 0.5);
                            laut = Pal(P * 0.03 + hoch * 0.4) * (0.05 + 0.95 * an);
                        }
                        return F.Mix(laut, ruhe, sinne.Stille);
                    }
                case "bildschirm":
                    if (einzeln) return (sinne.Bild[0] + sinne.Bild[1] + sinne.Bild[2] + sinne.Bild[3]) * 0.25;
                    return sinne.Bild[l];
                case "tippen":
                    {
                        double e = sinne.Tipp, v = 0.10 + 0.45 * e;
                        double mitte = Math.Abs(x - 0.5) * 2;
                        foreach (double alt in sinne.Wellen)
                            v += Math.Exp(-alt * 2.4) * (einzeln ? Math.Exp(-alt * 5) : Math.Exp(-Math.Pow((mitte - alt * 1.5) / 0.22, 2)));
                        return PalGerade(0.15 + 0.85 * e) * Mathe.Klemm(v);
                    }
                case "schlange":
                    {
                        F c = Pal(P * 0.03 + (einzeln ? 0 : x * 0.5)); if (einzeln) return c * (0.75 + 0.25 * Mathe.Sin(P * 0.1));
                        if (inKachel) { double h = Mathe.Frac(P * 0.16 - x); return c * (0.05 + 0.95 * Math.Max(Math.Pow(1 - h, 4), Mathe.Weich((h - 0.93) / 0.07))); }
                        double kopf = Mathe.Frac(P * 0.055) * 8;                            // vier Lüfter hin, vier zurück
                        if (innen) { double kx = kopf < 4 ? kopf : 8 - kopf; return c * (0.03 + 0.55 * Math.Exp(-Math.Pow((kx - l - 0.5) / 0.55, 2))); }
                        bool oben = w >= 0.75 || w < 0.25; double t = oben ? Mathe.Frac(w - 0.75) / 0.5 : (0.75 - w) / 0.5;
                        double ort = oben == (l % 2 == 0) ? l + t : 8 - l - t;
                        double hinten = Mathe.Frac((kopf - ort) / 8); return c * (0.03 + 0.97 * Math.Max(Math.Pow(1 - hinten, 7), Mathe.Weich((hinten - 0.975) / 0.025)));
                    }
                case "vierklang":
                    {
                        double q = P / 14; double n = Math.Floor(q), k = Mathe.Weich((q - n - 0.7) / 0.3); int an = Math.Max(1, pal.Length);
                        return Pal(((einzeln ? 0 : l + (innen ? 1 : 0)) + n + k) / an);
                    }
                case "echo":
                    {
                        double z = P / 4.2 - (einzeln ? 0 : l * 0.16), f = Mathe.Frac(z - (innen || einzeln ? 0 : 0.17));
                        double v = f < 0.07 ? Mathe.Weich(f / 0.07) : Math.Exp(-(f - 0.07) * 4.2);
                        return Pal(z / Math.Max(1, pal.Length)) * (0.05 + (einzeln ? 0.55 : 0.95) * v);
                    }
                case "uhr":
                    {
                        if (einzeln) return pal[0];
                        DateTime t = Jetzt(); double sek = t.Second + t.Millisecond / 1000.0, min = t.Minute + sek / 60, std = t.Hour % 12 + min / 60;
                        if (innen) return pal[2] * (0.10 + 0.30 * Math.Pow(0.5 + 0.5 * Math.Cos(2 * Math.PI * sek), 3));      // schlägt im Sekundentakt
                        F c = pal[2] * 0.02; c = F.Mix(c, pal[2], 0.35 * Zeiger(w, sek / 60)); c = F.Mix(c, pal[1], Zeiger(w, min / 60)); return F.Mix(c, pal[0], Zeiger(w, std / 12));
                    }
                case "auslastung":
                    {
                        double v = Mathe.Klemm(sinne.Last); if (einzeln) return PalGerade(v) * (0.45 + 0.55 * v); if (innen) return PalGerade(v) * (0.25 + 0.75 * v);
                        double p = inKachel ? x : Mathe.Frac(w - 0.5);                      // beginnt unten, läuft im Uhrzeigersinn
                        return PalGerade(p) * (0.07 + 0.93 * Mathe.Weich((v * 1.08 - p) * 12 + 0.5));
                    }
                case "tageslauf": return Tag(Jetzt().TimeOfDay.TotalHours);
                default:                                                                    // farbwelle
                    {
                        double z = P / 7.0; long n = (long)z; double front = -0.4 + (z - n) * 1.8;
                        double k = Mathe.Weich((front - x) / 0.4 + 0.5);
                        if (pal.Length == 0) return F.Hsv(startton + (n + k) * 0.29, 1, 1);     // frei: über die Nachbarfarben, nie durch Grau
                        return F.Mix(pal[(int)(n % pal.Length)], pal[(int)((n + 1) % pal.Length)], k);
                    }
            }
        }

        // Zeiger auf zwölf LEDs: zwischen zwei Punkten teilen sich beide das Licht
        static double Zeiger(double w, double z) { double d = Math.Abs(w - z); d = Math.Min(d, 1 - d) * 12; return d >= 1 ? 0 : 1 - d; }

        static readonly double[] tagZeit = { 0, 5.5, 7, 9, 13, 17, 19, 21, 22.5, 24 };
        static readonly string[] tagFarbe = { "#8A0010", "#8A0010", "#FF7A45", "#FFD9A8", "#E9F1FF", "#FFD08A", "#FF8A2B", "#FF3D4F", "#A80018", "#8A0010" };
        public static F Tag(double h)
        {
            for (int i = 1; i < tagZeit.Length; i++)
                if (h <= tagZeit[i]) return F.Mix(F.Hex(tagFarbe[i - 1]), F.Hex(tagFarbe[i]), (h - tagZeit[i - 1]) / (tagZeit[i] - tagZeit[i - 1]));
            return F.Hex(tagFarbe[0]);
        }
    }
}
