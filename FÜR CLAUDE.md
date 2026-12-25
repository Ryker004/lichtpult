# Lichtpult einrichten, Anleitung für Claude

Lichtpult steuert das RGB-Licht eines Windows-PCs direkt über USB. Der Nutzer hat es von GitHub, gebaut wurde es für die Geräte des Autors. Der Nutzer kann vermutlich nicht programmieren: Technik übernehmen, kurz und ohne Fachsprache erklären, eine Sache nach der anderen fragen.

**Das Wichtigste zuerst:** Sehr wahrscheinlich hat der Nutzer andere Geräte. Dann ist die Aufgabe nicht nur installieren, sondern umbauen. Oberfläche, Szenen, Zeitplan und Schnittstelle sind fertig, nur die Ansteuerung der Geräte fehlt.

**Voraussetzung:** Du kannst auf diesem PC Befehle ausführen, zum Beispiel in Claude Code oder im Bereich „Code“ der Claude-App. Sonst sag es dem Nutzer.

## Harte Regeln für die Geräte

Ein falscher USB-Befehl kann ein Gerät dauerhaft verstellen oder unbrauchbar machen.

1. **Nie Befehle raten oder durchprobieren.** Nur senden, was für genau diese Kennung (VID:PID) in einer nachlesbaren Quelle steht, zum Beispiel im Quelltext von OpenRGB, OpenRazer oder liquidctl. Ein ähnliches Modell reicht nicht als Beleg. Übernimmst du dort Code, gilt dessen Lizenz.
2. **Nichts senden, was Firmware, Kennung, DPI, Tasten oder Makros ändert.** Erlaubte Befehle im Code als feste Liste hinterlegen und alles andere sperren, wie in `Geraete.cs`.
3. **Erst klären, ob ein Befehl flüchtig ist oder im Gerät speichert.** Speichert er, nur bei einem Szenenwechsel schreiben, nie 30-mal pro Sekunde. Das verschleißt den Speicher.
4. **Mainboard, Arbeitsspeicher und Grafikkarte nicht selbst ansteuern.** Sie hängen meist am SMBus, falsche Zugriffe sind dort riskant. Dafür nur Weg B.
5. **Vor dem ersten echten Senden** dem Nutzer sagen, welches Gerät jetzt was tun soll, und auf sein Ja warten.

## Was auf dem PC verändert wird

- **Programm** in `%USERPROFILE%\Lichtpult` und eine Verknüpfung auf dem Desktop. Auf Wunsch Start mit Windows (Eintrag „Lichtpult“ unter HKCU, Run).
- **Licht der Geräte.** Die Rapoo V100 speichert jede Farbe dauerhaft.
- Keine Administratorrechte, kein Treiber. Die Programme sind nicht digital signiert, der Quelltext liegt in `programm\quellcode`, `bauen.ps1` baut beide neu. Liegt nur der Quelltext vor, macht das `Einrichten.ps1` beim ersten Aufruf von selbst.

## Ablauf

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<Paketordner>\Einrichten.ps1" -Schritt pruefen
```

1. **Lesen.** `Einrichten.ps1` und den Quelltext überfliegen. Passt etwas nicht zu dieser Anleitung, aufhören und dem Nutzer sagen, was.
2. **`-Schritt pruefen`** ändert nichts. Bei FEHLT erst klären. Schutzfunktionen von Windows nicht selbst abschalten.
3. **`-Schritt geraete`** listet alles auf, ändert nichts und schickt keine Befehle. `KENNT LICHTPULT` läuft sofort, `MÖGLICH` ist eine Marke, die oft Licht hat. Das ist nur ein Hinweis: Auch unter `UNBEKANNT` kann etwas leuchten.
4. **Fragen,** was davon wirklich leuchtet, was mitmachen soll und womit er es bisher steuert. Lüfter am Mainboard oder an einem Hub erkennt die Liste nicht einzeln.
5. **Weg wählen** (unten), dem Nutzer in zwei, drei Sätzen empfehlen und sein Ja abwarten.
6. **Umbauen** direkt in `programm\quellcode`, bauen, mit `--abseits --daten <Ordner>` ohne Geräte prüfen. Nach dem Umbau meldet `pruefen` veränderte Dateien, das ist dann richtig.
7. **Andere Lichtprogramme beenden,** nach Rückfrage. Regelt iCUE, L-Connect oder NZXT CAM auch Lüfter oder Pumpe, **nicht einfach beenden**: erst klären, wer danach kühlt.
8. **`-Schritt installieren`**, auf Wunsch mit `-Autostart`. Danach `-Schritt status`: Jedes gewünschte Gerät muss „verbunden“ sein.
9. **Den Nutzer hinschauen lassen.** Rot, Grün, Blau, Weiß, aus, dann eine bewegte Szene. Nur er sieht, ob Farben und Reihenfolge stimmen.
10. **Abschluss:** Zeitplan ist ab Werk aus, nach Wunschzeiten fragen. Auf Wunsch `skill\licht` nach `%USERPROFILE%\.claude\skills\licht` kopieren, vorher an die echten Geräte anpassen. Dann kann er dir einfach sagen: „Mach das Licht dunkler“.

## Welcher Weg passt

| Lage | Weg |
|---|---|
| Alle Geräte stehen als `KENNT LICHTPULT` in der Liste | Direkt installieren |
| Ein oder zwei USB-Geräte mit gut belegtem Protokoll | **A: Eigene Ansteuerung.** Neue Klasse in `Geraete.cs`. Sparsam, kein weiteres Programm nötig |
| Viele Geräte, Mainboard, Arbeitsspeicher oder Grafikkarte | **B: OpenRGB als Brücke.** OpenRGB erkennt die Geräte, Lichtpult schickt die Farben an dessen SDK-Server auf diesem PC (normal Port 6742) |
| Protokoll nirgends belegt, OpenRGB kennt es nicht | Ehrlich sagen, dass das Gerät nicht mitmachen kann |

Zu Weg B: OpenRGB ist ein fremdes Programm. Nur von der offiziellen Seite laden, vorher fragen und in der Geräteliste von OpenRGB nachsehen, ob es für genau diese Geräte Warnungen gibt. Lichtpult führt OpenRGB als Störer, dann aus `stoererNamen` in `Kern.cs` herausnehmen. Diese Brücke ist **noch nicht gebaut**, sie wäre deine Arbeit.

## Wo was im Quelltext steht

| Datei | Was dort anzupassen ist |
|---|---|
| `Geraete.cs` | Eine Klasse je Gerät, abgeleitet von `LichtGeraet`: `Oeffnen`, `Einrichten`, `Arbeiten`, `Abschied`. Jedes läuft im eigenen Faden, ein hängendes Gerät bremst die anderen nicht |
| `Hid.cs` | USB-Zugriff, fertig. `Auflisten(vid, pid)` und `HidGeraet` mit Zeitlimits |
| `Kern.cs` | `Alle` (Liste der Geräte), das Verteilen der Farben je Bild, `stoererNamen` |
| `Muster.cs` | `Geometrie`: 4 Lüfter mit je 16 LEDs und deren Lage. Bei anderer Zahl oder Bauart hier ändern |
| `Zustand.cs` | `Kanal.Alle`: l1 bis l4, tastatur, maus. Dazu Szenen, Zeitplan und Geräteeinstellungen ab Werk |
| `Server.cs`, `Kommando.cs` | Prüfen Kanalnamen und Lüfternummern |
| `ui.html` | `KANAELE`, `WERKNAME` und das gezeichnete Bild der Geräte. Fehlende Geräte ausblenden statt „nicht verbunden“ stehen zu lassen |
| `Tasten.cs` | F-Tasten ohne Fn, nur für die Razer Ornata V3 X. Bei anderer Tastatur in der Oberfläche ausblenden |

Zuerst **ein** Gerät ganz fertig machen und ansehen lassen, dann das nächste.

## Bekannte Eigenheiten der drei eingebauten Geräte

- **Corsair Lighting Node Pro:** nur die Befehle 02, 32, 33 und 38. Nie 04 bis 07, das ändert Kennung oder Firmware.
- **Rapoo V100:** nur 0C (Farbe) und 0D (Modus 0 oder 1). 11, 12 und 13 ändern DPI, Tasten und Makros. Nicht auf „live“ stellen.
- **Razer Ornata V3 X:** eine Zone. Farbe flüchtig, die Helligkeit wird nach fünf Sekunden Ruhe einmal gespeichert.

## Worauf es ankommt

- **Lichtpult nicht direkt starten,** das Skript macht es über den Explorer. Nur so läuft es unabhängig von dir weiter.
- **Zielordner so lassen.** Unter `%APPDATA%` oder `%LOCALAPPDATA%` sieht je nach Claude-App nur Claude den Ordner.
- **Fehler** stehen in `%USERPROFILE%\Lichtpult\daten\lichtpult.log`.
- **Entfernen:** `-Schritt entfernen -Ja` löscht auch eigene Szenen. Vorher ausdrücklich fragen.
