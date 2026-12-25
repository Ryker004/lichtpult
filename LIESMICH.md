# Lichtpult

Ein Programm für das ganze Licht am PC: Szenen, Farben, Helligkeit, Zeitplan. Es spricht die Geräte direkt über USB an, ohne iCUE, Synapse oder SignalRGB. Stand 25.12.2026.

## Welche Geräte es ab Werk kennt

| Gerät | Kennung | Was das Programm tut |
|---|---|---|
| 4 Corsair LL-Lüfter am Lighting Node Pro, Kanal 1 | 1B1C:0C0B | 64 LEDs einzeln, bis zu 30 Bilder pro Sekunde |
| Razer Ornata V3 X | 1532:02A2 | eine gemeinsame Farbe, Helligkeit über die Tastatur selbst |
| Rapoo V100 (Maus) | 24AE:4104 | eine Farbe, wechselt nur mit Szene oder Helligkeit |

**Andere Geräte leuchten nicht von allein mit.** Das Programm startet trotzdem und zeigt sie als „nicht verbunden“. Claude kann den Quelltext auf deine Geräte umbauen, die Anleitung dafür steht in `FÜR CLAUDE.md`.

## Einrichten

**Mit Claude (empfohlen):** Den Text aus `MASTER-PROMPT.txt` in Claude Code oder in den Bereich „Code“ der Claude-App einfügen.

**Ohne Claude:** Nur sinnvoll, wenn du Geräte aus der Tabelle hast. ZIP-Datei ganz entpacken, `Installieren.cmd` doppelklicken. Lichtpult ist nicht digital signiert, deshalb warnt Windows vielleicht.

## Bedienen

- **Fenster:** Verknüpfung „Lichtpult“ oder das Symbol neben der Uhr. Das Kreuz schließt nur das Fenster, das Licht läuft weiter.
- **Alles auf einmal:** Szene anklicken, Helligkeit oben ziehen.
- **Einzelne Geräte:** Im Bild auf einen Lüfter, die Tastatur oder die Maus tippen (mit Strg mehrere), dann Szene, Farbe oder Helligkeit wählen. „Zurück zu allem“ oder Escape hebt die Auswahl auf, „Alles angleichen“ entfernt alle Ausnahmen.
- **Mischungen:** „Als Szene sichern“ merkt sich den ganzen Stand als eigene Szene.
- **Zeitplan:** Ab Werk aus. Jeder Zeitpunkt setzt Helligkeit und Szene. Änderungen von Hand gelten bis zum nächsten Zeitpunkt.
- **Timer:** Licht nach 15 bis 90 Minuten aus, die letzten zwei Minuten blenden sanft ab.
- **F-Tasten ohne Fn:** Ab Werk aus. Nur für die Razer Ornata V3 X gebaut.

## Gut zu wissen

- iCUE, Synapse, SignalRGB und OpenRGB steuern dieselben Geräte. Läuft eines davon mit, flackert es.
- Lüfterdrehzahlen regelt Lichtpult nicht. Wer sie bisher über iCUE oder Ähnliches regelt, braucht dafür weiter ein Programm.
- Alles bleibt auf dem PC. Lichtpult selbst lädt nichts aus dem Netz. Das Fenster zeichnet die WebView2-Laufzeit von Microsoft, deren Netzverkehr ist nicht geprüft.
- Die Szene „Tippen“ zählt nur Anschläge, es wird nicht gespeichert, welche Taste es war.
- Entfernen: `Einrichten.ps1 -Schritt entfernen -Ja`.

## Für Claude

```
licht.exe status | liste | an | aus | hell 40 | szene Ozean | farbe #FF8800 | plan an | plan aus | fenster | beenden | json
licht.exe luefter 2 Kaminfeuer | luefter 1,3 #FF0000 | luefter 4 40 | luefter aus | tastatur Ozean | maus mit | gleich
licht.exe mischung "Mein Abend" | timer 30 | timer aus
licht.exe api /api/setzen "{\"szene\":\"ozean\",\"helligkeit\":40,\"dauer\":10}"
```

In Git Bash vorher `export MSYS2_ARG_CONV_EXCL='*'`, sonst wird aus `/api/...` ein Dateipfad.

Schnittstelle unter `http://127.0.0.1:<Port aus daten/port.txt>`, nur von diesem PC erreichbar. Befehle als POST mit `Content-Type: application/json`, die Antwort ist der ganze Zustand.

| Adresse | Felder |
|---|---|
| GET `/api/zustand` | alles: Szenen, Muster, Zeitplan, Geräte, Verbindung |
| `/api/setzen` | `an`, `helligkeit` 0 bis 100, `szene` (id oder Name), `farbe`, `dauer` (Sekunden), `zeitplanAn`, `anzeige`, `sperreAus`, `autostart` |
| `/api/szene` | ohne `id` neu, mit `id` ändern: `name`, `muster`, `farben` (bis 6), `tempo` 0 bis 100, `rueck` (andersherum), `favorit`, `zeigen` |
| `/api/kanal` | `kanal` (l1 bis l4, tastatur, maus, luefter, alle oder Liste), `modus` (mit, szene, eigen, aus), `szene`, `farbe`, `hell` 5 bis 100 (Anteil an der Gesamthelligkeit), `name` (nur ein Gerät) |
| `/api/angleichen`, `/api/mischung`, `/api/zeigen`, `/api/timer` | nichts, `name`, `kanal`, `minuten` (0 = aus) |
| `/api/szene/zuruecksetzen`, `/api/szene/loeschen` | `id` |
| `/api/zeitplan` | `zeitplan`: ganze Liste aus `zeit`, `helligkeit`, `szene`, `tage` (0 = Montag), `dauer` (Minuten) |
| `/api/geraet` | `id` (luefter, tastatur, maus), `rot`, `gruen`, `blau`, nur Lüfter: `umkehren`, `gegenlauf`, `drehen` 0 bis 3, `zeigen` 0 bis 3, nur Maus: `betrieb` |
| `/api/tasten` | F-Tasten ohne Fn: `an`, `taste` (1 bis 12) zusammen mit `aktion` (normal, stumm, leiser, lauter, zurueck, pause, vor, dunkler, heller, szene, licht), `werk` (true = Werksbelegung) |

Dateien: `daten/einstellungen.json` (mit `.sicherung`), `daten/lichtpult.log`.

**Bauen:** `licht.exe beenden`, dann `powershell -ExecutionPolicy Bypass -File quellcode\bauen.ps1`. Der Compiler steckt in Windows, es ist C# 5. Danach über den Explorer starten, nie über eine Verknüpfung mit `--still`. `Lichtpult.exe --ui <Pfad zu ui.html>` lädt die Oberfläche beim Entwickeln direkt aus der Datei, `--abseits --daten <Ordner>` startet einen Probelauf ohne Geräte.
