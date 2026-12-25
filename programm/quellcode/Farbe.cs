// Farben in linearem Licht. So sehen Mischungen auf LEDs aus wie auf dem Bildschirm.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lichtpult
{
    public struct F
    {
        public double R, G, B;
        public F(double r, double g, double b) { R = r; G = g; B = b; }
        public static F operator +(F a, F b) { return new F(a.R + b.R, a.G + b.G, a.B + b.B); }
        public static F operator *(F a, double k) { return new F(a.R * k, a.G * k, a.B * k); }
        public static F Mix(F a, F b, double k)
        {
            if (k <= 0) return a; if (k >= 1) return b;
            return new F(a.R + (b.R - a.R) * k, a.G + (b.G - a.G) * k, a.B + (b.B - a.B) * k);
        }
        public double Max { get { return Math.Max(R, Math.Max(G, B)); } }

        public static double Lin(double s) { return Math.Pow(s < 0 ? 0 : s > 1 ? 1 : s, 2.2); }
        public static double Srgb(double l) { return Math.Pow(l < 0 ? 0 : l > 1 ? 1 : l, 1 / 2.2); }

        public static bool HexGueltig(string h)
        {
            int v;
            return h != null && h.Length == 7 && h[0] == '#' &&
                   int.TryParse(h.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v);
        }
        public static F Hex(string h)
        {
            if (!HexGueltig(h)) return new F(0, 0, 0);
            int v = int.Parse(h.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new F(Lin(((v >> 16) & 255) / 255.0), Lin(((v >> 8) & 255) / 255.0), Lin((v & 255) / 255.0));
        }
        public string AlsHex()
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", (int)Math.Round(Srgb(R) * 255), (int)Math.Round(Srgb(G) * 255), (int)Math.Round(Srgb(B) * 255));
        }
        public static F Hsv(double h, double s, double v)
        {
            h = (h - Math.Floor(h)) * 6; int i = (int)h; double f = h - i;
            double p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f)), r, g, b;
            switch (i)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            return new F(Lin(r), Lin(g), Lin(b));
        }
    }

    public static class Mathe
    {
        public static double Frac(double x) { return x - Math.Floor(x); }
        public static double Klemm(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        public static double Weich(double x) { x = Klemm(x); return x * x * (3 - 2 * x); }
        public static double Sin(double umdrehungen) { return Math.Sin(umdrehungen * 2 * Math.PI); }
        static double Streu(long n)
        {
            unchecked
            {
                ulong z = (ulong)n * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; z ^= z >> 31;
                return (z >> 11) / 9007199254740992.0;
            }
        }
        // Weiches Zufallsrauschen, 0 bis 1
        public static double Rauschen(double x)
        {
            double b = Math.Floor(x), f = x - b;
            double a = Streu((long)b), c = Streu((long)b + 1);
            return a + (c - a) * (f * f * (3 - 2 * f));
        }
    }
}
