// Kleine Schnittstelle nur für diesen PC (127.0.0.1). Oberfläche, Kommandozeile und Claude benutzen dieselben Adressen.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Lichtpult
{
    public static class Server
    {
        public static int Port; static TcpListener horcher; static volatile bool ende;
        public static Action FensterZeigen, ProgrammBeenden; public static string UiDatei;    // UiDatei nur zum Entwickeln
        static byte[] seite;

        public static void Start()
        {
            for (int p = 48620; p < 48630; p++)
            {
                try { horcher = new TcpListener(IPAddress.Loopback, p); horcher.ExclusiveAddressUse = true; horcher.Start(); Port = p; break; } catch (SocketException) { horcher = null; }
            }
            if (horcher == null) throw new Exception("Kein freier Port zwischen 48620 und 48629");
            Directory.CreateDirectory(Speicher.Ordner); File.WriteAllText(Path.Combine(Speicher.Ordner, "port.txt"), Port.ToString());
            using (var s = typeof(Server).Assembly.GetManifestResourceStream("ui.html")) { if (s != null) { var m = new MemoryStream(); s.CopyTo(m); seite = m.ToArray(); } }
            new Thread(() => { while (!ende) { try { var c = horcher.AcceptTcpClient(); new Thread(() => Bedienen(c)) { IsBackground = true }.Start(); } catch { if (!ende) Thread.Sleep(200); } } }) { IsBackground = true, Name = "Server" }.Start();
        }
        public static void Stop() { ende = true; try { horcher.Stop(); } catch { } }

        static void Antwort(Stream s, int code, string typ, byte[] d)
        {
            string grund = code == 200 ? "OK" : code == 400 ? "Bad Request" : code == 403 ? "Forbidden" : code == 404 ? "Not Found" : "Error";
            var k = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + " " + grund + "\r\nContent-Type: " + typ + "; charset=utf-8\r\nContent-Length: " + d.Length + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nCross-Origin-Resource-Policy: same-origin\r\nContent-Security-Policy: default-src 'self' 'unsafe-inline' data:; frame-ancestors 'none'\r\nConnection: close\r\n\r\n");
            s.Write(k, 0, k.Length); s.Write(d, 0, d.Length); s.Flush();
        }
        static void Json(Stream s, int code, object o) { Antwort(s, code, "application/json", Encoding.UTF8.GetBytes(Speicher.Json().Serialize(o))); }
        static void Fehler(Stream s, int code, string t) { Json(s, code, new Dictionary<string, object> { { "ok", false }, { "fehler", t } }); }

        static string Zeile(Stream s, ref int budget)
        {
            var b = new List<byte>(); int c;
            while ((c = s.ReadByte()) >= 0) { if (--budget < 0) throw new IOException("Kopf zu lang"); if (c == '\n') break; if (c != '\r') b.Add((byte)c); }
            return Encoding.ASCII.GetString(b.ToArray());
        }

        static void Bedienen(TcpClient c)
        {
            using (c)
            {
                try
                {
                    c.ReceiveTimeout = 5000; c.SendTimeout = 5000; c.NoDelay = true; var s = c.GetStream(); int budget = 16000;
                    var erste = Zeile(s, ref budget).Split(' '); if (erste.Length < 3) return;
                    var kopf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); string z;
                    while ((z = Zeile(s, ref budget)) != "") { int i = z.IndexOf(':'); if (i > 0) kopf[z.Substring(0, i).Trim()] = z.Substring(i + 1).Trim(); }
                    string host, origin, typ, pfad = erste[1].Split('?')[0]; kopf.TryGetValue("Host", out host); kopf.TryGetValue("Origin", out origin); kopf.TryGetValue("Content-Type", out typ);

                    int len = 0; string cl; if (kopf.TryGetValue("Content-Length", out cl)) int.TryParse(cl, out len);
                    if (len < 0 || len > 500000) { Fehler(s, 400, "Zu groß"); return; }
                    var koerper = new byte[len]; int da = 0; while (da < len) { int n = s.Read(koerper, da, len - da); if (n <= 0) return; da += n; }

                    // Fremde Webseiten dürfen nicht ans Licht: Host und Herkunft müssen dieser PC sein, Befehle nur als JSON
                    string a = "127.0.0.1:" + Port, l = "localhost:" + Port;
                    if (host != a && host != l) { Fehler(s, 403, "Falscher Host"); return; }
                    if (origin != null && origin != "http://" + a && origin != "http://" + l) { Fehler(s, 403, "Fremde Herkunft"); return; }

                    if (erste[0] == "GET")
                    {
                        if (pfad == "/" || pfad == "/index.html") Antwort(s, 200, "text/html", UiDatei != null ? File.ReadAllBytes(UiDatei) : seite);
                        else if (pfad == "/api/zustand") Antwort(s, 200, "application/json", Encoding.UTF8.GetBytes(Zustand()));
                        else if (pfad == "/api/strom") Strom(s);
                        else Fehler(s, 404, "Unbekannte Adresse");
                        return;
                    }
                    if (erste[0] != "POST") { Fehler(s, 400, "Nur GET und POST"); return; }
                    if (typ == null || !typ.StartsWith("application/json", StringComparison.OrdinalIgnoreCase)) { Fehler(s, 400, "Content-Type muss application/json sein"); return; }
                    Dictionary<string, object> e;
                    try { e = (len == 0 ? null : Speicher.Json().DeserializeObject(Encoding.UTF8.GetString(koerper)) as Dictionary<string, object>) ?? new Dictionary<string, object>(); }
                    catch (Exception) { Fehler(s, 400, "Kein gültiges JSON"); return; }
                    try { Befehl(pfad, e); } catch (ArgumentException x) { Fehler(s, 400, x.Message); return; }
                    catch (Exception x) { Speicher.Log("Befehl " + pfad + ": " + x.Message); Fehler(s, 400, "Eingabe hat das falsche Format"); return; }
                    Antwort(s, 200, "application/json", Encoding.UTF8.GetBytes(Zustand()));
                }
                catch (IOException) { }
                catch (Exception x) { Speicher.Log("Server: " + x.Message); }
            }
        }

        static void Strom(Stream s)
        {
            Interlocked.Increment(ref Kern.Zuschauer);
            try
            {
                var k = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream; charset=utf-8\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"); s.Write(k, 0, k.Length);
                int f = -1; string bild = "", kacheln = ""; int ruhe = 0;
                while (!ende)
                {
                    var sb = new StringBuilder();
                    if (f != Kern.Fassung) { f = Kern.Fassung; sb.Append("event: zustand\ndata: ").Append(Zustand()).Append("\n\n"); }
                    if (bild != Kern.Bild) { bild = Kern.Bild; sb.Append("event: bild\ndata: ").Append(bild).Append("\n\n"); }
                    if (kacheln != Kern.Kacheln) { kacheln = Kern.Kacheln; sb.Append("event: kacheln\ndata: ").Append(kacheln).Append("\n\n"); }
                    if (sb.Length == 0 && ++ruhe > 100) { sb.Append(": da\n\n"); }
                    if (sb.Length > 0) { ruhe = 0; var d = Encoding.UTF8.GetBytes(sb.ToString()); s.Write(d, 0, d.Length); s.Flush(); }
                    Thread.Sleep(40);
                }
            }
            finally { Interlocked.Decrement(ref Kern.Zuschauer); }
        }

        public static string Zustand()
        {
            lock (Kern.Schloss)
            {
                DateTime wann; var n = Zeitplan.Naechster(Kern.D.zeitplan, DateTime.Now, out wann); DateTime w2; var l = Zeitplan.Letzter(Kern.D.zeitplan, DateTime.Now, out w2);
                return Speicher.Json().Serialize(new Dictionary<string, object>
                {
                    { "ok", true }, { "an", Kern.D.an }, { "helligkeit", Math.Round(Kern.D.helligkeit, 1) }, { "szene", Kern.D.szene }, { "zeitplanAn", Kern.D.zeitplanAn }, { "zeitplan", Kern.D.zeitplan },
                    { "naechster", n == null ? null : new Dictionary<string, object> { { "id", n.id }, { "wann", wann.ToString("yyyy-MM-ddTHH:mm") } } }, { "laeuft", l == null ? null : l.id },
                    { "kanaele", Kern.D.kanaele }, { "namen", Kern.D.namen }, { "mischung", Kern.D.mischung }, { "timer", Kern.TimerBis == null ? null : Kern.TimerBis.Value.ToString("yyyy-MM-ddTHH:mm:ssZ") },
                    { "szenen", Kern.D.szenen }, { "muster", MusterInfo.Alle }, { "geraete", Kern.D.geraete },
                    { "verbindung", Kern.Alle.ToDictionary(g => g.Id, g => (object)new Dictionary<string, object> { { "name", g.Name }, { "da", g.Verbunden }, { "hinweis", g.Hinweis } }) },
                    { "tasten", new Dictionary<string, object> { { "an", Kern.D.tastenAn }, { "belegung", Kern.D.tasten }, { "aktionen", Tasten.Aktionen }, { "fnErkannt", Tasten.FnErkannt } } },
                    { "stoerer", Kern.Stoerer }, { "meldung", Kern.Meldung }, { "anzeige", Kern.D.anzeige }, { "sperreAus", Kern.D.sperreAus }, { "autostart", Autostart.An },
                    { "maustest", new Dictionary<string, object> { { "laeuft", Kern.Maus.Stecktest }, { "neuEingesteckt", Kern.Maus.NeuEingesteckt }, { "fertig", Kern.D.farbtestFertig } } }, { "mausSchreibvorgaenge", Kern.Maus.Schreibvorgaenge }
                });
            }
        }

        // ---------- Eingaben prüfen ----------
        static bool Hat(Dictionary<string, object> e, string k) { return e.ContainsKey(k) && e[k] != null; }
        static string Text(Dictionary<string, object> e, string k, int max)
        {
            if (!Hat(e, k)) return null; var s = e[k] as string; if (s == null) throw new ArgumentException(k + " muss Text sein"); s = s.Trim(); return s.Length > max ? s.Substring(0, max) : s;
        }
        static double Zahl(Dictionary<string, object> e, string k, double min, double max)
        {
            double v; try { v = Convert.ToDouble(e[k], System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { throw new ArgumentException(k + " muss eine Zahl sein"); }
            if (double.IsNaN(v)) throw new ArgumentException(k + " muss eine Zahl sein"); return Math.Max(min, Math.Min(max, v));
        }
        static bool Ja(Dictionary<string, object> e, string k) { if (!(e[k] is bool)) throw new ArgumentException(k + " muss true oder false sein"); return (bool)e[k]; }
        static string Farbe(object o) { var s = o as string; if (s != null && !s.StartsWith("#")) s = "#" + s; if (!F.HexGueltig(s)) throw new ArgumentException("Farbe muss wie #FF8800 aussehen"); return s.ToUpperInvariant(); }
        static List<string> Farben(object o) { var l = o as IEnumerable; if (l == null || o is string) throw new ArgumentException("farben muss eine Liste sein"); return l.Cast<object>().Take(6).Select(Farbe).ToList(); }

        // "l2", ["l1","l3"], "luefter" (alle vier) oder "alle"
        static List<string> KanalListe(object o)
        {
            var l = o is string ? new List<string> { (string)o } : o is IEnumerable ? ((IEnumerable)o).Cast<object>().Select(x => x as string).ToList() : new List<string>();
            var r = l.SelectMany(k => k == "alle" ? Kanal.Alle : k == "luefter" ? Kanal.Alle.Take(4) : new[] { k }).Distinct().ToList();
            if (r.Count == 0 || r.Any(k => !Kanal.Alle.Contains(k))) throw new ArgumentException("kanal muss l1, l2, l3, l4, luefter, tastatur, maus oder alle sein"); return r;
        }

        static Szene SucheSzene(string t)
        {
            if (string.IsNullOrEmpty(t)) return null; string k = t.ToLowerInvariant();
            return Kern.D.szenen.FirstOrDefault(s => s.id == k) ?? Kern.D.szenen.FirstOrDefault(s => s.name.ToLowerInvariant() == k) ?? Kern.D.szenen.FirstOrDefault(s => s.name.ToLowerInvariant().StartsWith(k));
        }

        static void Befehl(string pfad, Dictionary<string, object> e)
        {
            if (pfad == "/api/fenster") { if (FensterZeigen != null) FensterZeigen(); return; }
            if (pfad == "/api/beenden") { if (ProgrammBeenden != null) new Thread(() => { Thread.Sleep(200); ProgrammBeenden(); }) { IsBackground = true }.Start(); return; }
            if (pfad == "/api/stoerer") { Kern.StoererBeenden(); return; }
            lock (Kern.Schloss)
            {
                var D = Kern.D; double uebergang = Hat(e, "dauer") ? Zahl(e, "dauer", 0, 3600) : -1;
                switch (pfad)
                {
                    case "/api/setzen":
                        {
                            // Erst alles prüfen, dann erst ändern
                            Szene s = null; if (Hat(e, "szene")) { s = SucheSzene(Text(e, "szene", 60)); if (s == null) throw new ArgumentException("Diese Szene gibt es nicht"); }
                            double h = Hat(e, "helligkeit") ? Zahl(e, "helligkeit", 0, 100) : -1; string farbe = Hat(e, "farbe") ? Farbe(e["farbe"]) : null;
                            foreach (string f in new[] { "an", "zeitplanAn", "anzeige", "sperreAus", "autostart" }) if (Hat(e, f)) Ja(e, f);
                            if (farbe != null) { var f = D.Finde("meine-farbe").Kopie(); f.farben = new List<string> { farbe }; f.muster = "einfarbig"; D.szenen[D.szenen.FindIndex(x => x.id == f.id)] = f; Kern.SzeneGeaendert(f); s = f; }
                            if (s != null) { Kern.SzeneWaehlen(s.id, uebergang >= 0 ? uebergang : 0.9); if (!Hat(e, "an") && !D.an) D.an = true; }
                            if (h >= 0) { Kern.HelligkeitSetzen(h, uebergang >= 0 ? uebergang : 0.12); if (!Hat(e, "an") && !D.an && h > 0) D.an = true; }
                            if (Hat(e, "an")) Kern.Schalten(Ja(e, "an"));
                            if (Hat(e, "zeitplanAn")) D.zeitplanAn = Ja(e, "zeitplanAn");
                            if (Hat(e, "anzeige")) D.anzeige = Ja(e, "anzeige");
                            if (Hat(e, "sperreAus")) D.sperreAus = Ja(e, "sperreAus");
                            if (Hat(e, "autostart")) Autostart.An = Ja(e, "autostart");
                            break;
                        }
                    case "/api/szene":
                        {
                            foreach (string f in new[] { "rueck", "favorit", "zeigen" }) if (Hat(e, f)) Ja(e, f);
                            Szene alt = Hat(e, "id") ? D.Finde(Text(e, "id", 60)) : null; if (Hat(e, "id") && alt == null) throw new ArgumentException("Diese Szene gibt es nicht");
                            var n = alt != null ? alt.Kopie() : new Szene { eigene = true, gruppe = "eigene", id = "eigen-" + Guid.NewGuid().ToString("N").Substring(0, 8), name = "Neue Szene", farben = new List<string> { "#00A2FF", "#FF2FA8" } };
                            if (Hat(e, "name")) { n.name = Text(e, "name", 32); if (n.name == "") throw new ArgumentException("Name fehlt"); }
                            if (Hat(e, "muster")) { n.muster = Text(e, "muster", 30); if (MusterInfo.Finde(n.muster) == null) throw new ArgumentException("Dieses Muster gibt es nicht"); }
                            if (Hat(e, "farben")) n.farben = Farben(e["farben"]);
                            if (Hat(e, "tempo")) n.tempo = (int)Zahl(e, "tempo", 0, 100); if (Hat(e, "rueck")) n.rueck = Ja(e, "rueck"); if (Hat(e, "favorit")) n.favorit = Ja(e, "favorit");
                            var m = MusterInfo.Finde(n.muster); string[] vorrat = { "#00A2FF", "#FF2FA8", "#FFB02E" };
                            while (n.farben.Count < m.minFarben) n.farben.Add(vorrat[n.farben.Count % 3]);
                            if (n.farben.Count > m.maxFarben) n.farben = n.farben.Take(m.maxFarben).ToList();
                            if (alt == null) { if (D.szenen.Count >= 80) throw new ArgumentException("Es sind schon 80 Szenen"); D.szenen.Add(n); } else D.szenen[D.szenen.IndexOf(alt)] = n;
                            Kern.SzeneGeaendert(n); if (alt == null || (Hat(e, "zeigen") && Ja(e, "zeigen"))) Kern.SzeneWaehlen(n.id, 0.6);
                            break;
                        }
                    case "/api/szene/zuruecksetzen":
                        {
                            string id = Text(e, "id", 60); var w = Szene.Werk().FirstOrDefault(x => x.id == id); var alt = D.Finde(id); if (w == null || alt == null) throw new ArgumentException("Nur Szenen ab Werk lassen sich zurücksetzen"); w.favorit = alt.favorit;
                            D.szenen[D.szenen.IndexOf(alt)] = w; Kern.SzeneGeaendert(w); break;
                        }
                    case "/api/szene/loeschen":
                        {
                            var s = D.Finde(Text(e, "id", 60)); if (s == null || !s.eigene) throw new ArgumentException("Nur eigene Szenen lassen sich löschen");
                            D.szenen.Remove(s); Kern.SzeneEntfernt(s.id); foreach (var z in D.zeitplan) if (z.szene == s.id) z.szene = ""; if (D.szene == s.id) Kern.SzeneWaehlen(D.szenen[0].id, 0.8); break;
                        }
                    case "/api/zeitplan":
                        {
                            var l = e.ContainsKey("zeitplan") ? e["zeitplan"] as IEnumerable : null; if (l == null) throw new ArgumentException("zeitplan fehlt"); var neu = new List<Zeitpunkt>();
                            foreach (var o in l)
                            {
                                var p = o as Dictionary<string, object>; if (p == null) throw new ArgumentException("Zeitpunkt unlesbar"); var z = new Zeitpunkt { id = Text(p, "id", 40) ?? "" };
                                if (z.id == "") z.id = "z" + Guid.NewGuid().ToString("N").Substring(0, 6);
                                z.zeit = Text(p, "zeit", 5); if (!Zeitplan.ZeitGueltig(z.zeit)) throw new ArgumentException("Uhrzeit muss wie 18:00 aussehen");
                                string sz = Text(p, "szene", 60) ?? ""; if (sz != "") { var s = SucheSzene(sz); if (s == null) throw new ArgumentException("Szene im Zeitplan gibt es nicht: " + sz); sz = s.id; } z.szene = sz;
                                if (Hat(p, "helligkeit")) z.helligkeit = (int)Zahl(p, "helligkeit", 0, 100); if (Hat(p, "dauer")) z.dauer = (int)Zahl(p, "dauer", 0, 60);
                                if (Hat(p, "tage")) z.tage = ((IEnumerable)p["tage"]).Cast<object>().Select(t => Convert.ToInt32(t)).Where(t => t >= 0 && t <= 6).Distinct().OrderBy(t => t).ToList();
                                neu.Add(z);
                            }
                            if (neu.Count > 40) throw new ArgumentException("Höchstens 40 Zeitpunkte"); if (Hat(e, "zeitplanAn")) Ja(e, "zeitplanAn"); var vorher = D.zeitplan; D.zeitplan = neu.OrderBy(z => z.zeit).ToList(); if (Hat(e, "zeitplanAn")) D.zeitplanAn = Ja(e, "zeitplanAn"); Kern.PlanGeaendert(vorher); break;
                        }
                    case "/api/geraet":
                        {
                            string id = Text(e, "id", 20); if (id == null || !D.geraete.ContainsKey(id)) throw new ArgumentException("id muss luefter, tastatur oder maus sein"); var g = D.geraete[id];
                            if (Hat(e, "modus")) { string m = Text(e, "modus", 10); if (m != "mit" && m != "eigen" && m != "aus") throw new ArgumentException("modus muss mit, eigen oder aus sein"); }
                            if (Hat(e, "modus") || Hat(e, "farbe") || Hat(e, "hell"))
                            {
                                string fa = Hat(e, "farbe") ? Farbe(e["farbe"]) : null; int he = Hat(e, "hell") ? (int)Zahl(e, "hell", 5, 100) : 0;
                                foreach (var k in KanalListe(id)) { var x = D.kanaele[k]; if (Hat(e, "modus")) x.modus = Text(e, "modus", 10); if (fa != null) x.farbe = fa; if (he > 0) x.hell = he; } Kern.KanaeleGeaendert();
                            }
                            if (Hat(e, "rot")) g.rot = (int)Zahl(e, "rot", 20, 100); if (Hat(e, "gruen")) g.gruen = (int)Zahl(e, "gruen", 20, 100); if (Hat(e, "blau")) g.blau = (int)Zahl(e, "blau", 20, 100);
                            if (Hat(e, "umkehren")) g.umkehren = Ja(e, "umkehren"); if (Hat(e, "gegenlauf")) g.gegenlauf = Ja(e, "gegenlauf");
                            if (Hat(e, "drehen")) { int nr = (int)Zahl(e, "drehen", 0, 3); var d = g.drehung.ToList(); d[nr] = (d[nr] + 1) % 4; g.drehung = d; Kern.LuefterZeigen(nr); }
                            if (Hat(e, "zeigen")) Kern.LuefterZeigen((int)Zahl(e, "zeigen", 0, 3));
                            if (Hat(e, "betrieb")) { string b = Text(e, "betrieb", 10); if (b != "live" && b != "sparsam") throw new ArgumentException("betrieb muss live oder sparsam sein"); g.betrieb = b; }
                            break;
                        }
                    case "/api/kanal":
                        {
                            // Einzelne Geräte: erst alles prüfen, dann ändern
                            var ks = KanalListe(e.ContainsKey("kanal") ? e["kanal"] : null); string mo = Text(e, "modus", 10), fa = Hat(e, "farbe") ? Farbe(e["farbe"]) : null; Szene s = null;
                            if (Hat(e, "szene")) { s = SucheSzene(Text(e, "szene", 60)); if (s == null) throw new ArgumentException("Diese Szene gibt es nicht"); if (mo == null) mo = "szene"; }
                            if (mo == null && fa != null) mo = "eigen"; if (mo != null && !Kanal.Modi.Contains(mo)) throw new ArgumentException("modus muss mit, szene, eigen oder aus sein");
                            int he = Hat(e, "hell") ? (int)Zahl(e, "hell", 5, 100) : 0; string na = Text(e, "name", 24); if (na != null && ks.Count != 1) throw new ArgumentException("Ein Name gilt nur für ein Gerät");
                            foreach (string k in ks)
                            {
                                var x = D.kanaele[k]; if (s != null) x.szene = s.id; if (fa != null) x.farbe = fa; if (he > 0) x.hell = he;
                                if (mo != null) { x.modus = mo; if (mo == "szene" && D.Finde(x.szene) == null) x.szene = D.szene; }
                                if (na == "") D.namen.Remove(k); else if (na != null) D.namen[k] = na;
                            }
                            Kern.KanaeleGeaendert(); break;
                        }
                    case "/api/angleichen": foreach (var x in D.kanaele.Values) { x.modus = "mit"; x.hell = 100; } Kern.KanaeleGeaendert(); break;
                    case "/api/mischung":
                        {
                            if (D.szenen.Count >= 80) throw new ArgumentException("Es sind schon 80 Szenen"); string na = Text(e, "name", 32); if (string.IsNullOrEmpty(na)) na = "Meine Mischung";
                            var n = D.Aktiv.Kopie(); n.id = "eigen-" + Guid.NewGuid().ToString("N").Substring(0, 8); n.name = na; n.eigene = true; n.favorit = false; n.gruppe = "eigene"; Kern.MischungSichern(n); break;
                        }
                    case "/api/zeigen": { var ks = KanalListe(e.ContainsKey("kanal") ? e["kanal"] : null); if (ks[0][0] == 'l') Kern.KanalZeigen(ks[0][1] - '1'); return; }
                    case "/api/timer": Kern.TimerStellen(Zahl(e, "minuten", 0, 720)); if (Kern.TimerBis != null && !D.an) { var bis = Kern.TimerBis; Kern.Schalten(true); Kern.TimerBis = bis; } break;
                    case "/api/tasten":
                        {
                            var neu = D.tasten.ToList(); bool ta = Hat(e, "an") ? Ja(e, "an") : D.tastenAn; if (Hat(e, "werk") && Ja(e, "werk")) neu = Tasten.Werk();
                            if (Hat(e, "taste") || Hat(e, "aktion")) { int nr = (int)Zahl(e, "taste", 0, 99); if (nr < 1 || nr > 12) throw new ArgumentException("taste muss 1 bis 12 sein"); string a = Text(e, "aktion", 20); if (!Tasten.Gueltig(a)) throw new ArgumentException("Diese Aktion gibt es nicht"); neu[nr - 1] = a; }
                            D.tastenAn = ta; D.tasten = neu; Tasten.Uebernehmen(ta, neu); break;
                        }
                    case "/api/maustest":
                        {
                            string a = Text(e, "schritt", 20);
                            if (a == "start") { if (!Kern.Maus.Verbunden) throw new ArgumentException("Die Maus ist nicht verbunden"); Kern.Maus.TestStarten(); }
                            else if (a == "gespeichert" || a == "vergessen") { D.geraete["maus"].betrieb = a == "vergessen" ? "live" : "sparsam"; D.farbtestFertig = true; Kern.Maus.TestEnde(); Speicher.Log("Maustest: Farbbefehl " + a); }
                            else if (a == "abbruch") Kern.Maus.TestEnde();
                            else throw new ArgumentException("schritt unbekannt"); break;
                        }
                    default: throw new ArgumentException("Unbekannte Adresse " + pfad);
                }
                Kern.Geaendert();
            }
        }
    }
}
