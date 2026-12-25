# Lichtpult

**Ein Programm für das ganze Licht am PC**: Szenen, Farben, Helligkeit und Zeitplan, direkt über USB und ohne iCUE, Synapse oder SignalRGB.

*English: A lightweight RGB lighting controller for Windows that talks to devices directly over USB. It supports the three devices listed below and is meant to be adapted to yours. Interface and docs are in German.*

![Oberfläche von Lichtpult](bilder/lichtpult.png)

*Probelauf ohne angeschlossene Geräte, deshalb „nicht verbunden“.*

## Welche Geräte gehen

| Gerät | Kennung |
|---|---|
| 4 Corsair LL-Lüfter am Lighting Node Pro, Kanal 1 | 1B1C:0C0B |
| Razer Ornata V3 X | 1532:02A2 |
| Rapoo V100 | 24AE:4104 |

**Andere Geräte leuchten nicht von allein mit.** Dafür muss der Quelltext angepasst werden. Genau dafür liegt [FÜR CLAUDE.md](FÜR%20CLAUDE.md) bei, eine Anleitung für Claude mit festen Regeln, damit an fremder Hardware nichts kaputtgeht. Mit anderen Geräten als diesen drei ist Lichtpult noch nicht getestet.

## Einrichten mit Claude

Diesen Text in Claude Code oder in den Bereich „Code“ der Claude-App einfügen, den Rest macht Claude:

```text
Ich möchte das Programm „Lichtpult“ einrichten, damit lässt sich das ganze Licht am PC steuern. Es liegt hier: https://github.com/Ryker004/lichtpult
Lade die ZIP-Datei der neuesten Version unter „Releases“ in meine Downloads und entpack sie dort.

Richte es bitte komplett für mich ein und pass es an meine Geräte an:

1. Lies die Datei „FÜR CLAUDE.md“ in dem Ordner und halte dich an die Regeln darin. Schau in die Skripte, ob sie wirklich nur das tun, was dort steht, und sag mir in zwei, drei Sätzen, was auf meinem PC verändert wird.
2. Sieh nach, welche Geräte mit Licht mein PC hat. Das Programm wurde für andere Geräte gebaut. Frag mich, welche davon mitmachen sollen.
3. Sag mir ehrlich, was davon geht und welchen Weg du empfiehlst. Schick meinen Geräten keine geratenen Befehle.
4. Bau es um, installier es und geh die Farben mit mir durch, bis alles stimmt.

Ich kann nicht programmieren, also erklär es einfach und übernimm die Technik. Frag mich, bevor du etwas installierst, beendest oder überschreibst, das schon auf meinem PC ist.
```

## Einrichten ohne Claude

Nur sinnvoll mit Geräten aus der Tabelle: unter **Releases** die neueste `Lichtpult.zip` laden, **ganz entpacken** und `Installieren.cmd` doppelklicken. Das Programm ist nicht digital signiert, Windows warnt deshalb vielleicht. Bedienung und Schnittstelle stehen in der [Anleitung](LIESMICH.md).

## Selbst anpassen

Der Quelltext liegt in [programm/quellcode](programm/quellcode). `bauen.ps1` baut alles mit dem Compiler, der in Windows steckt, es muss nichts installiert werden.

**Vorsicht bei neuen Geräten:** Ein falscher USB-Befehl kann ein Gerät dauerhaft verstellen. Nur Befehle senden, die für genau dieses Modell belegt sind. Benutzung auf eigenes Risiko.

## Lizenz

Der eigene Code steht unter der [MIT-Lizenz](LICENSE): benutzen, ändern und weitergeben ist erlaubt. WebView2 stammt von Microsoft, der Lizenztext liegt in [lizenzen](lizenzen). Lichtpult gehört zu keinem der genannten Hersteller.
