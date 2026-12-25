---
name: licht
description: Steuert die PC-Beleuchtung über das Programm Lichtpult: Helligkeit, Farben, Szenen, Zeitplan, auch wenn etwas falsch leuchtet oder nicht reagiert.
---

# Licht steuern mit Lichtpult

Programm: `%USERPROFILE%\Lichtpult\`. Alles Weitere (Adressen, Felder, Bauen) steht dort in `LIESMICH.md`.

```
& "$env:USERPROFILE\Lichtpult\licht.exe" status
```

Befehle: `status`, `liste`, `an`, `aus`, `hell 40`, `szene Ozean`, `farbe #FF8800`, `plan an`, `plan aus`, `timer 30`, `fenster`, `json`. Einzelne Geräte: `luefter 2 Kaminfeuer`, `tastatur Ozean`, `maus mit`, `gleich` (alle Ausnahmen weg), `mischung "Name"`.

## Regeln

- Änderungen von Hand gelten bis zum nächsten Zeitpunkt im Zeitplan. Beim Zeitplan immer die ganze Liste schicken: erst `json` lesen, ändern, zurückschicken.
- Flackert es oder stimmen Farben nicht: in `json` das Feld `stoerer` ansehen, dann `daten\lichtpult.log`.
- Nie geratene USB-Befehle an die Geräte schicken.
