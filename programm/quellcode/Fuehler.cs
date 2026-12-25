// Musik (nur Lautstärke der Tonbereiche), Bildschirmfarben und Tippen (nur Anzahl der Anschläge).
// Alle drei laufen nur, solange eine Szene sie braucht. Nichts davon wird gespeichert.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Lichtpult
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int share, int flags, long dauer, long periode, IntPtr format, IntPtr sitzung);
        [PreserveSig] int GetBufferSize(out uint n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out uint n);
        [PreserveSig] int IsFormatSupported(int share, IntPtr f, IntPtr n); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long a, out long b);
        [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient { [PreserveSig] int GetBuffer(out IntPtr d, out uint n, out uint flags, out ulong p, out ulong q); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int GetNextPacketSize(out uint n); }

    public static class Musik
    {
        const int N = 2048;
        static Thread faden; static volatile bool an;
        static readonly double[] band = new double[4], spitze = { 2e-4, 2e-4, 1e-4, 5e-5 }; static double stilleSeit = 9;
        public static void An() { if (an) return; an = true; faden = new Thread(Laufen) { IsBackground = true, Name = "Musik" }; faden.SetApartmentState(ApartmentState.MTA); faden.Start(); }
        public static void Aus() { an = false; }
        public static void Uebertragen(Sinne s)
        {
            if (!an) { s.Stille = 1; for (int i = 0; i < 4; i++) s.Band[i] = 0; s.Bass = 0; return; }
            lock (band) { for (int i = 0; i < 4; i++) s.Band[i] = band[i]; s.Bass = band[0]; s.Stille = Mathe.Weich((stilleSeit - 1.2) / 1.5); }
        }
        static void Laufen()
        {
            while (an)
            {
                try { Horchen(); } catch (Exception e) { Speicher.Log("Musik: " + e.Message); }
                for (int i = 0; i < 20 && an; i++) Thread.Sleep(100);
            }
        }
        static void Pruefe(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
        static void Horchen()
        {
            IMMDevice geraet; Pruefe(((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out geraet));
            Guid ga = typeof(IAudioClient).GUID, gc = typeof(IAudioCaptureClient).GUID; object o;
            Pruefe(geraet.Activate(ref ga, 23, IntPtr.Zero, out o)); var klient = (IAudioClient)o;
            IntPtr fmt; Pruefe(klient.GetMixFormat(out fmt));
            int kanaele = Marshal.ReadInt16(fmt, 2), rate = Marshal.ReadInt32(fmt, 4), bits = Marshal.ReadInt16(fmt, 14);
            int hr = klient.Initialize(0, 0x00020000, 2000000, 0, fmt, IntPtr.Zero); Marshal.FreeCoTaskMem(fmt); Pruefe(hr);
            if (bits != 32) throw new Exception("Tonformat " + bits + " Bit wird nicht unterstützt");
            Pruefe(klient.GetService(ref gc, out o)); var fang = (IAudioCaptureClient)o; Pruefe(klient.Start());
            var ring = new float[N]; int pos = 0; var puffer = new float[0]; var uhr = System.Diagnostics.Stopwatch.StartNew(); double zuletzt = 0, wechsel = 0, letztes = 0;
            try
            {
                while (an)
                {
                    uint n; Pruefe(fang.GetNextPacketSize(out n));
                    while (n > 0)
                    {
                        IntPtr d; uint f, fl; ulong a, b; Pruefe(fang.GetBuffer(out d, out f, out fl, out a, out b));
                        int m = (int)f * kanaele; if (puffer.Length < m) puffer = new float[m];
                        bool leer = (fl & 2) != 0; if (!leer) Marshal.Copy(d, puffer, 0, m);
                        for (int i = 0; i < f; i++) { float s = 0; if (!leer) for (int c = 0; c < kanaele; c++) s += puffer[i * kanaele + c]; ring[pos] = s / kanaele; pos = (pos + 1) % N; }
                        letztes = uhr.Elapsed.TotalSeconds; fang.ReleaseBuffer(f); Pruefe(fang.GetNextPacketSize(out n));
                    }
                    double t = uhr.Elapsed.TotalSeconds;
                    if (t - letztes > 0.06) for (int i = (int)((t - zuletzt) * rate); i > 0; i--) { ring[pos] = 0; pos = (pos + 1) % N; }    // Ohne Ton kommen keine Daten: Stille einspeisen
                    Auswerten(ring, pos, rate, t - zuletzt); zuletzt = t;
                    if (stilleSeit > 6) { if (t - wechsel > 6 && t > 6) return; } else wechsel = t;     // evtl. anderes Ausgabegerät: neu suchen
                    Thread.Sleep(15);
                }
            }
            finally { klient.Stop(); Marshal.ReleaseComObject(fang); Marshal.ReleaseComObject(klient); }
        }
        static readonly double[] grenzen = { 30, 130, 520, 2600, 12000 };
        static void Auswerten(float[] ring, int pos, int rate, double dt)
        {
            var re = new double[N]; var im = new double[N]; double e = 0;
            for (int i = 0; i < N; i++) { double v = ring[(pos + i) % N]; e += v * v; re[i] = v * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1))); }
            Fft(re, im);
            lock (band)
            {
                stilleSeit = Math.Sqrt(e / N) > 0.0006 ? 0 : stilleSeit + dt;
                for (int b = 0; b < 4; b++)
                {
                    int von = Math.Max(1, (int)(grenzen[b] * N / rate)), bis = Math.Max(von + 1, (int)(grenzen[b + 1] * N / rate)); double s = 0;
                    for (int i = von; i < bis && i < N / 2; i++) s += re[i] * re[i] + im[i] * im[i];
                    double a = Math.Sqrt(s / (bis - von)) / N;
                    spitze[b] = Math.Max(a, Math.Max(2e-5, spitze[b] * Math.Exp(-dt / 7)));
                    double ziel = Math.Pow(Mathe.Klemm(a / spitze[b]), 0.8);
                    band[b] = ziel > band[b] ? band[b] + (ziel - band[b]) * (1 - Math.Exp(-dt / 0.012)) : ziel + (band[b] - ziel) * Math.Exp(-dt / 0.16);
                }
            }
        }
        static void Fft(double[] re, double[] im)
        {
            for (int i = 1, j = 0; i < N; i++) { int bit = N >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; } }
            for (int len = 2; len <= N; len <<= 1)
            {
                double w = -2 * Math.PI / len; double cr = Math.Cos(w), ci = Math.Sin(w);
                for (int i = 0; i < N; i += len)
                {
                    double ur = 1, ui = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2; double xr = re[b] * ur - im[b] * ui, xi = re[b] * ui + im[b] * ur;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi; double n = ur * cr - ui * ci; ui = ur * ci + ui * cr; ur = n;
                    }
                }
            }
        }
    }

    public static class BildschirmFarben
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr z, int x, int y, int b, int h, IntPtr q, int qx, int qy, int qb, int qh, uint op);
        [StructLayout(LayoutKind.Sequential)] struct Kopf { public int groesse, breite, hoehe; public short ebenen, bits; public int komp, bild, xp, yp, farben, wichtig; public int frei; }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Kopf k, uint art, out IntPtr bits, IntPtr s, uint o);
        const int W = 64, H = 24;
        static Thread faden; static volatile bool an; static readonly F[] ziel = new F[4];
        public static void An() { if (an) return; an = true; faden = new Thread(Laufen) { IsBackground = true, Name = "Bildschirm" }; faden.Start(); }
        public static void Aus() { an = false; }
        public static void Uebertragen(Sinne s, double dt)
        {
            if (!an) return; double k = 1 - Math.Exp(-dt / 0.18); lock (ziel) for (int i = 0; i < 4; i++) s.Bild[i] = F.Mix(s.Bild[i], ziel[i], k);
        }
        static void Laufen()
        {
            IntPtr sch = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(sch), bits;
            var kopf = new Kopf { groesse = 40, breite = W, hoehe = -H, ebenen = 1, bits = 32 };
            IntPtr bmp = CreateDIBSection(sch, ref kopf, 0, out bits, IntPtr.Zero, 0), alt = SelectObject(mem, bmp); SetStretchBltMode(mem, 3); var px = new byte[W * H * 4];
            try
            {
                while (an)
                {
                    if (StretchBlt(mem, 0, 0, W, H, sch, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1), 0x00CC0020))
                    {
                        Marshal.Copy(bits, px, 0, px.Length);
                        lock (ziel) for (int s = 0; s < 4; s++)
                        {
                            F sum = new F(); double g = 0;
                            for (int y = 0; y < H; y++) for (int x = s * W / 4; x < (s + 1) * W / 4; x++)
                            {
                                int i = (y * W + x) * 4; double r = F.Lin(px[i + 2] / 255.0), gr = F.Lin(px[i + 1] / 255.0), b = F.Lin(px[i] / 255.0), mx = Math.Max(r, Math.Max(gr, b)), mn = Math.Min(r, Math.Min(gr, b));
                                double w = 0.08 + (mx - mn) * 3 + mx * 0.2; sum += new F(r, gr, b) * w; g += w;
                            }
                            sum = sum * (1 / g); double mitte = (sum.R + sum.G + sum.B) / 3;      // Sättigung etwas anheben
                            Func<double, double> f = v => Mathe.Klemm((mitte + (v - mitte) * 1.5) * 1.35); ziel[s] = new F(f(sum.R), f(sum.G), f(sum.B));
                        }
                    }
                    Thread.Sleep(100);
                }
            }
            finally { SelectObject(mem, alt); DeleteObject(bmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, sch); }
        }
    }

    public static class Tippen
    {
        static int anschlaege; static double energie; public static volatile bool Gebraucht; public static Action Umschalten;
        public static void Anschlag() { Interlocked.Increment(ref anschlaege); }
        public static void Uebertragen(Sinne s, double dt, bool aktiv)
        {
            if (aktiv != Gebraucht) { Gebraucht = aktiv; var u = Umschalten; if (u != null) u(); }
            int n = Interlocked.Exchange(ref anschlaege, 0);
            energie = Mathe.Klemm(energie * Math.Exp(-dt / 2.2) + n * 0.085); s.Tipp = energie;
            for (int i = s.Wellen.Count - 1; i >= 0; i--) { s.Wellen[i] += dt; if (s.Wellen[i] > 1.6) s.Wellen.RemoveAt(i); }
            for (int i = 0; i < n && s.Wellen.Count < 12; i++) s.Wellen.Insert(0, 0);
        }
    }
}

namespace Lichtpult
{
    // Auslastung des Prozessors für die Szene „Auslastung“, alle halbe Sekunde
    public static class Auslastung
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long leerlauf, out long kern, out long nutzer);
        static long l0, g0; static double ziel, warte;
        public static void Uebertragen(Sinne s, double dt, bool aktiv)
        {
            if (!aktiv) { g0 = 0; warte = 0; return; }
            warte -= dt;
            if (warte <= 0)
            {
                warte = 0.5; long l, k, n; if (!GetSystemTimes(out l, out k, out n)) return; long g = k + n;      // Kernzeit enthält den Leerlauf
                if (g0 != 0 && g > g0) ziel = 1 - (l - l0) / (double)(g - g0); l0 = l; g0 = g;
            }
            s.Last += (System.Math.Max(0, System.Math.Min(1, ziel)) - s.Last) * (1 - System.Math.Exp(-dt / 0.5));
        }
    }
}
