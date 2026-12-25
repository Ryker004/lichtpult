// licht.exe: Bedienung aus der Kommandozeile, für Claude und für Verknüpfungen.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

static class Kommando
{
    static readonly string ordner = AppDomain.CurrentDomain.BaseDirectory;
    static string Rufen(string pfad, object daten)
    {
        for (int versuch = 0; ; versuch++)
        {
            try
            {
                string port = File.ReadAllText(Path.Combine(ordner, "daten", "port.txt")).Trim(); var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + pfad); r.Proxy = null; r.Timeout = 4000;
                if (daten != null) { r.Method = "POST"; r.ContentType = "application/json"; var b = Encoding.UTF8.GetBytes(daten as string ?? new JavaScriptSerializer().Serialize(daten)); using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
                using (var a = r.GetResponse()) using (var l = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return l.ReadToEnd();
            }
            catch (WebException e) { if (e.Response != null) using (var l = new StreamReader(e.Response.GetResponseStream(), Encoding.UTF8)) throw new Exception(l.ReadToEnd()); if (versuch > 20) throw; }
            catch (IOException) { if (versuch > 20) throw; }
            if (versuch == 0) { if (pfad == "/api/beenden") return "{}"; Process.Start(new ProcessStartInfo(Path.Combine(ordner, "Lichtpult.exe"), "--still") { UseShellExecute = true }); }
            Thread.Sleep(300);
        }
    }
    static object O(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
    // luefter 2 Kaminfeuer, luefter 1,3 #FF0000, luefter aus, tastatur 40, maus mit
    static object Einzeln(string b, List<string> r)
    {
        object kanal = b;
        if (b == "luefter" && r.Count > 1 && r[0].Split(',').All(x => x.Length == 1 && "1234".Contains(x))) { kanal = r[0].Split(',').Select(x => "l" + x).ToArray(); r.RemoveAt(0); }
        string w = string.Join(" ", r); int zahl; if (w == "") throw new Exception("Was soll leuchten? Zum Beispiel: licht luefter 2 Kaminfeuer");
        if (w == "aus" || w == "mit") return O("kanal", kanal, "modus", w);
        if (w[0] == '#') return O("kanal", kanal, "farbe", w);
        if (int.TryParse(w.Replace("%", "").Trim(), out zahl)) return O("kanal", kanal, "hell", zahl);
        return O("kanal", kanal, "szene", w);
    }
    static int Main(string[] a)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            string b = a.Length > 0 ? a[0].ToLowerInvariant() : "status", w = string.Join(" ", a.Skip(1)), json;
            switch (b)
            {
                case "an": json = Rufen("/api/setzen", O("an", true)); break;
                case "aus": json = Rufen("/api/setzen", O("an", false)); break;
                case "hell": json = Rufen("/api/setzen", O("helligkeit", int.Parse(w.Replace("%", "").Trim()))); break;
                case "szene": json = Rufen("/api/setzen", O("szene", w)); break;
                case "farbe": json = Rufen("/api/setzen", O("farbe", w)); break;
                case "plan": json = Rufen("/api/setzen", O("zeitplanAn", w == "an")); break;
                case "luefter": case "tastatur": case "maus": json = Rufen("/api/kanal", Einzeln(b, a.Skip(1).ToList())); break;
                case "gleich": json = Rufen("/api/angleichen", O()); break;
                case "mischung": json = Rufen("/api/mischung", O("name", w)); break;
                case "timer": json = Rufen("/api/timer", O("minuten", w == "aus" ? 0 : int.Parse(w))); break;
                case "fenster": json = Rufen("/api/fenster", O()); break;
                case "beenden": Rufen("/api/beenden", O()); Console.WriteLine("Lichtpult beendet"); return 0;
                case "json": Console.WriteLine(Rufen("/api/zustand", null)); return 0;
                case "api": Console.WriteLine(Rufen(a[1], a.Length > 2 ? a[2] : "{}")); return 0;
                case "liste": case "status": json = Rufen("/api/zustand", null); break;
                default: Console.WriteLine("licht status | liste | an | aus | hell 40 | szene Ozean | farbe #FF8800 | plan an/aus | luefter 2 Kaminfeuer | luefter 1,3 #FF0000 | tastatur 40 | maus aus | luefter mit | gleich | mischung Name | timer 30 | timer aus | fenster | beenden | json | api /api/... \"{json}\""); return 1;
            }
            var z = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(json); var szenen = ((object[])z["szenen"]).Cast<Dictionary<string, object>>().ToList();
            if (b == "liste") { foreach (var s in szenen) Console.WriteLine("{0,-18} {1,-18} {2}", s["id"], s["name"], s["muster"]); return 0; }
            var v = (Dictionary<string, object>)z["verbindung"]; Console.WriteLine("Licht {0}, {1} %, Szene {2}, Zeitplan {3}", (bool)z["an"] ? "an" : "aus", z["helligkeit"], szenen.First(s => (string)s["id"] == (string)z["szene"])["name"], (bool)z["zeitplanAn"] ? "an" : "aus");
            Console.WriteLine(string.Join(", ", v.Values.Cast<Dictionary<string, object>>().Select(g => g["name"] + ((bool)g["da"] ? " verbunden" : " fehlt")))); return 0;
        }
        catch (Exception e) { Console.Error.WriteLine("Fehler: " + e.Message); return 2; }
    }
}
