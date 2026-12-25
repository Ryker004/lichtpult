// Dünne Schicht über die HID-Funktionen von Windows. Keine Fremdbibliotheken nötig.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Lichtpult
{
    // Welche von wenigen Programmen laufen gerade? Eine einzige schlanke Momentaufnahme statt je Name alle Programme samt Fäden einzulesen.
    public static class Prozesse
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Eintrag { public int groesse, nutzung, id; public IntPtr heap; public int modul, faeden, eltern, prio, flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string datei; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(int was, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, IntPtr e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, IntPtr e);
        static readonly int laenge = Marshal.SizeOf(typeof(Eintrag)), ab = Marshal.OffsetOf(typeof(Eintrag), "datei").ToInt32();

        static unsafe bool Passt(char* d, string name)          // Vergleich ohne Zwischentexte: name + ".exe", groß und klein egal
        {
            for (int i = 0; i < name.Length; i++) if (char.ToLowerInvariant(d[i]) != char.ToLowerInvariant(name[i])) return false;
            d += name.Length; return d[0] == '.' && (d[1] | 32) == 'e' && (d[2] | 32) == 'x' && (d[3] | 32) == 'e' && d[4] == 0;
        }
        public static unsafe List<string> Laufende(string[] namen)
        {
            var da = new bool[namen.Length]; IntPtr h = CreateToolhelp32Snapshot(2, 0), e = Marshal.AllocHGlobal(laenge);
            try
            {
                if (h.ToInt64() == -1) throw new System.ComponentModel.Win32Exception(); Marshal.WriteInt32(e, laenge);
                for (bool ok = Process32FirstW(h, e); ok; ok = Process32NextW(h, e)) for (int i = 0; i < namen.Length; i++) if (!da[i]) da[i] = Passt((char*)((byte*)e + ab), namen[i]);
            }
            finally { Marshal.FreeHGlobal(e); if (h.ToInt64() != -1) CloseHandle(h); }
            var l = new List<string>(); for (int i = 0; i < namen.Length; i++) if (da[i]) l.Add(namen[i]); return l;
        }
    }

    public class HidInfo
    {
        public string Pfad;
        public ushort Vid, Pid, UsagePage, Usage;
        public int InLen, OutLen, FeatLen;
        public int Interface
        {
            get
            {
                int i = Pfad.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
                if (i < 0) return -1;
                int v;
                return int.TryParse(Pfad.Substring(i + 4, 2), System.Globalization.NumberStyles.HexNumber, null, out v) ? v : -1;
            }
        }
    }

    public static class Hid
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public int cbSize; public Guid g; public int flags; public IntPtr res; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDD_ATTRIBUTES { public int Size; public ushort Vid, Pid, Ver; }
        [StructLayout(LayoutKind.Sequential)]
        struct HIDP_CAPS
        {
            public ushort Usage, UsagePage, InLen, OutLen, FeatLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
            public ushort N0, N1, N2, N3, N4, N5, N6, N7, N8, N9;
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, out HIDP_CAPS c);
        [DllImport("hid.dll", SetLastError = true)] internal static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("hid.dll", SetLastError = true)] internal static extern bool HidD_GetFeature(SafeFileHandle h, byte[] b, int len);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g, IntPtr e, IntPtr h, int f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SP_DEVICE_INTERFACE_DATA o);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s, ref SP_DEVICE_INTERFACE_DATA d, IntPtr det, int sz, out int req, IntPtr inf);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern SafeFileHandle CreateFileW(string n, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h, System.Text.StringBuilder b, int len);
        // Für „Welche Geräte gibt es hier?“. Öffnet ohne Lese- und Schreibrecht und schickt keine Befehle
        public static List<Dictionary<string, object>> AlleGeraete()
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var i in Auflisten(0, 0))
            {
                var name = new System.Text.StringBuilder(128); using (SafeFileHandle h = CreateFileW(i.Pfad, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) if (!h.IsInvalid) HidD_GetProductString(h, name, 254);
                r.Add(new Dictionary<string, object> { { "vid", i.Vid.ToString("X4") }, { "pid", i.Pid.ToString("X4") }, { "name", name.ToString() }, { "anschluss", i.Interface }, { "seite", i.UsagePage.ToString("X4") }, { "nutzung", i.Usage.ToString("X4") }, { "ein", i.InLen }, { "aus", i.OutLen }, { "feature", i.FeatLen } });
            }
            return r;
        }
        static ushort Kennung(string pfad, string was) { int i = pfad.IndexOf(was, StringComparison.OrdinalIgnoreCase); ushort v; return i >= 0 && i + was.Length + 4 <= pfad.Length && ushort.TryParse(pfad.Substring(i + was.Length, 4), System.Globalization.NumberStyles.HexNumber, null, out v) ? v : (ushort)0; }

        // vid 0 = alle Geräte
        public static List<HidInfo> Auflisten(ushort vid, ushort pid)
        {
            var r = new List<HidInfo>();
            Guid g; HidD_GetHidGuid(out g);
            IntPtr set = SetupDiGetClassDevsW(ref g, IntPtr.Zero, IntPtr.Zero, 0x12);
            if (set.ToInt64() == -1) return r;
            string filter = string.Format("vid_{0:x4}&pid_{1:x4}", vid, pid);
            try
            {
                for (int i = 0; ; i++)
                {
                    var d = new SP_DEVICE_INTERFACE_DATA(); d.cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, i, ref d)) break;
                    int req; SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out req, IntPtr.Zero);
                    if (req <= 0) continue;
                    IntPtr buf = Marshal.AllocHGlobal(req);
                    string pfad;
                    try
                    {
                        Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, req, out req, IntPtr.Zero)) continue;
                        pfad = Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                    if (vid != 0 && pfad.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    using (SafeFileHandle h = CreateFileW(pfad, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                    {
                        if (h.IsInvalid) continue;
                        var info = new HidInfo { Pfad = pfad, Vid = vid != 0 ? vid : Kennung(pfad, "vid_"), Pid = vid != 0 ? pid : Kennung(pfad, "pid_") };
                        IntPtr pp;
                        if (HidD_GetPreparsedData(h, out pp))
                        {
                            HIDP_CAPS c; HidP_GetCaps(pp, out c); HidD_FreePreparsedData(pp);
                            info.UsagePage = c.UsagePage; info.Usage = c.Usage;
                            info.InLen = c.InLen; info.OutLen = c.OutLen; info.FeatLen = c.FeatLen;
                        }
                        r.Add(info);
                    }
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return r;
        }
    }

    // Ein geöffnetes HID-Gerät. Lesen und Schreiben immer mit Zeitlimit, damit nie etwas hängen bleibt.
    public class HidGeraet : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool WriteFile(SafeFileHandle h, byte* b, int n, IntPtr w, NativeOverlapped* o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool ReadFile(SafeFileHandle h, byte* b, int n, IntPtr r, NativeOverlapped* o);
        [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool GetOverlappedResult(SafeFileHandle h, NativeOverlapped* o, out int n, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)] static extern unsafe bool CancelIoEx(SafeFileHandle h, NativeOverlapped* o);

        SafeFileHandle griff;
        readonly ManualResetEvent evW = new ManualResetEvent(false), evR = new ManualResetEvent(false);
        public readonly HidInfo Info;

        HidGeraet(HidInfo i, SafeFileHandle h) { Info = i; griff = h; }

        // nurFeature: Tastaturen und Mäuse sperrt Windows zum Lesen, Feature-Befehle gehen trotzdem.
        public static HidGeraet Oeffnen(HidInfo i, bool nurFeature)
        {
            SafeFileHandle h = Hid.CreateFileW(i.Pfad, nurFeature ? 0u : 0xC0000000u, 3, IntPtr.Zero, 3, nurFeature ? 0u : 0x40000000u, IntPtr.Zero);
            if (h.IsInvalid) { h.Dispose(); return null; }
            return new HidGeraet(i, h);
        }

        public bool SetFeature(byte[] b) { return griff != null && Hid.HidD_SetFeature(griff, b, b.Length); }
        public bool GetFeature(byte[] b) { return griff != null && Hid.HidD_GetFeature(griff, b, b.Length); }

        public unsafe bool Schreiben(byte[] b, int ms)
        {
            if (griff == null) return false;
            fixed (byte* p = b) return Io(true, p, b.Length, ms) == b.Length;
        }

        // Liefert die Zahl gelesener Bytes, 0 bei Zeitlimit, -1 bei Fehler.
        public unsafe int Lesen(byte[] b, int ms)
        {
            if (griff == null) return -1;
            fixed (byte* p = b) return Io(false, p, b.Length, ms);
        }

        unsafe int Io(bool schreiben, byte* p, int len, int ms)
        {
            ManualResetEvent ev = schreiben ? evW : evR;
            ev.Reset();
            var o = new NativeOverlapped();
            o.EventHandle = ev.SafeWaitHandle.DangerousGetHandle();
            bool ok = schreiben ? WriteFile(griff, p, len, IntPtr.Zero, &o) : ReadFile(griff, p, len, IntPtr.Zero, &o);
            int n;
            if (!ok)
            {
                if (Marshal.GetLastWin32Error() != 997) return -1;
                if (!ev.WaitOne(ms))
                {
                    CancelIoEx(griff, &o);
                    GetOverlappedResult(griff, &o, out n, true);
                    return schreiben ? -1 : (n > 0 ? n : 0);
                }
            }
            return GetOverlappedResult(griff, &o, out n, true) ? n : -1;
        }

        public void Dispose()
        {
            var g = griff; griff = null;
            if (g != null) g.Dispose();
        }
    }
}
