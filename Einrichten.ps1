<#
Richtet Lichtpult ein. Jeder Schritt lässt sich einzeln aufrufen:

  powershell -NoProfile -ExecutionPolicy Bypass -File Einrichten.ps1 -Schritt pruefen
  ... -Schritt geraete                zeigt die Geräte und welche Lichtpult schon kennt, ändert nichts
  ... -Schritt installieren           kopiert das Programm und startet es, -Autostart startet es künftig mit Windows
  ... -Schritt status                 zeigt, was läuft und was verbunden ist
  ... -Schritt entfernen -Ja          löscht Lichtpult mit allen eigenen Szenen

Ohne Angabe wird installiert. -Ziel legt einen anderen Ordner fest. -Probe testet, ohne Geräte anzusprechen und ohne Verknüpfung.
#>
param([ValidateSet('pruefen','geraete','installieren','status','entfernen')][string]$Schritt = 'installieren', [string]$Ziel = "$env:USERPROFILE\Lichtpult", [switch]$Autostart, [switch]$Ja, [switch]$Probe)
$ErrorActionPreference = 'Stop'; try { [Console]::OutputEncoding = [Text.Encoding]::UTF8 } catch { }
$paket = Join-Path $PSScriptRoot 'programm'; $Ziel = [IO.Path]::GetFullPath($Ziel).TrimEnd('\'); $daten = "$Ziel\daten"
# Aus dem Quelltext gibt es noch kein fertiges Programm: mit dem Compiler bauen, der in Windows steckt
if (-not (Test-Path -LiteralPath "$paket\Lichtpult.exe") -and (Test-Path -LiteralPath "$paket\quellcode\bauen.ps1")) { [void](& powershell -NoProfile -ExecutionPolicy Bypass -File "$paket\quellcode\bauen.ps1") }
$quelle = if (Test-Path -LiteralPath "$paket\Lichtpult.exe") { $paket } elseif (Test-Path -LiteralPath "$Ziel\Lichtpult.exe") { $Ziel } else { $null }
if (-not $quelle) { 'FEHLT Der Ordner "programm" ist nicht vollständig. Die ZIP-Datei bitte zuerst ganz entpacken.'; exit 1 }
$bekannt = @{ '1B1C:0C0B' = 'Corsair Lighting Node Pro (vier LL-Lüfter an Kanal 1)'; '1532:02A2' = 'Razer Ornata V3 X'; '24AE:4104' = 'Rapoo V100' }
$marken = @{ '1B1C' = 'Corsair'; '1532' = 'Razer'; '24AE' = 'Rapoo'; '046D' = 'Logitech'; '1038' = 'SteelSeries'; '0951' = 'Kingston, HyperX'; '03F0' = 'HP, HyperX'; '0B05' = 'ASUS'; '1462' = 'MSI'; '0DB0' = 'MSI'; '048D' = 'ITE, oft Gigabyte-Mainboard'; '26CE' = 'ASRock'; '1E71' = 'NZXT'; '0CF2' = 'Lian Li, ENE'; '264A' = 'Thermaltake'; '2516' = 'Cooler Master'; '1E7D' = 'Roccat'; '258A' = 'Sinowealth, viele günstige Tastaturen und Mäuse'; '3633' = 'DeepCool' }
$rgb = 'iCUE', 'RazerAppEngine', 'Razer Synapse 3', 'SignalRgb', 'OpenRGB', 'LightingService', 'lghub', 'SteelSeriesGG', 'L-Connect 3', 'NZXT CAM', 'RGBFusion', 'MysticLight'
function Laufend { @(Get-Process Lichtpult -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$Ziel\Lichtpult.exe" }) }
function Rufe([string]$exe, [string[]]$werte) { $i = New-Object Diagnostics.ProcessStartInfo $exe, (($werte | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' '); $i.UseShellExecute = $false; $i.WorkingDirectory = Split-Path $exe; [Diagnostics.Process]::Start($i) }
function Sende([string]$pfad, [string]$json) { $port = (Get-Content -LiteralPath "$daten\port.txt" -Raw).Trim(); $a = @{ Uri = "http://127.0.0.1:$port$pfad"; UseBasicParsing = $true; TimeoutSec = 5 }; if ($json) { $a.Method = 'Post'; $a.ContentType = 'application/json'; $a.Body = $json }; $r = Invoke-WebRequest @a; [Text.Encoding]::UTF8.GetString($r.RawContentStream.ToArray()) | ConvertFrom-Json }
function Starten {
  if (Laufend) { return $true }; Remove-Item -LiteralPath "$daten\port.txt" -ErrorAction SilentlyContinue
  # Über den Explorer, damit Lichtpult unabhängig von dem Programm läuft, das dieses Skript aufgerufen hat
  if ($Probe) { [void](Rufe "$Ziel\Lichtpult.exe" @('--abseits', '--still', '--daten', $daten)) } else { Start-Process explorer.exe -ArgumentList ('"' + "$Ziel\Lichtpult.lnk" + '"') }
  for ($i = 0; $i -lt 60; $i++) { Start-Sleep -Milliseconds 250; if ((Laufend) -and (Test-Path -LiteralPath "$daten\port.txt")) { Start-Sleep 2; return $true } }; return $false
}
function Beenden { if (-not (Laufend)) { return $true }; try { [void](Sende '/api/beenden' '{}') } catch { }; for ($i = 0; $i -lt 60; $i++) { if (-not (Laufend)) { return $true }; Start-Sleep -Milliseconds 250 }; return $false }

switch ($Schritt) {
  'pruefen' {
    $s = Join-Path $PSScriptRoot 'Prüfsummen.txt'
    if (Test-Path -LiteralPath $s) { $falsch = @(); $n = 0; foreach ($z in Get-Content -LiteralPath $s -Encoding UTF8) { if ($z -notmatch '^([0-9A-F]{64})  (.+)$') { continue }; $n++; $soll = $Matches[1]; $p = Join-Path $PSScriptRoot $Matches[2]; if (-not (Test-Path -LiteralPath $p) -or (Get-FileHash -LiteralPath $p).Hash -ne $soll) { $falsch += $p } }; if ($falsch) { 'HINWEIS Verändert oder unvollständig (nach eigenen Anpassungen normal): ' + ($falsch -join ', ') } else { "OK $n Dateien vollständig" } }
    $b = [Environment]::OSVersion.Version.Build; $arch = (Get-CimInstance Win32_Processor | Select-Object -First 1).Architecture
    if ($arch -ne 9) { 'FEHLT Lichtpult braucht einen PC mit Intel- oder AMD-Prozessor (x64).' } elseif ($b -lt 19041) { "FEHLT Windows ist zu alt (Build $b, nötig 19041)." } else { "OK Windows, Build $b" }
    $net = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full' -ErrorAction SilentlyContinue).Release; if ($net -ge 528040) { 'OK .NET Framework 4.8 oder neuer' } else { 'FEHLT .NET Framework 4.8, von Microsoft oder über Windows Update' }
    if (Test-Path "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe") { 'OK Compiler zum Anpassen ist da' } else { 'HINWEIS Der Compiler von Windows fehlt, Anpassungen am Quelltext lassen sich hier nicht bauen' }
    $k = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}'; $w = foreach ($o in "HKLM:\SOFTWARE\WOW6432Node\$k", "HKLM:\SOFTWARE\$k", "HKCU:\Software\$k") { (Get-ItemProperty $o -ErrorAction SilentlyContinue).pv }; $w = $w | Where-Object { $_ -and $_ -ne '0.0.0.0' } | Select-Object -First 1
    if ($w) { "OK WebView2 $w" } else { 'HINWEIS WebView2-Laufzeit von Microsoft fehlt, dann öffnet sich die Oberfläche im Browser: https://developer.microsoft.com/microsoft-edge/webview2/' }
    $sac = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState; if ($sac -eq 1) { 'FEHLT Die intelligente App-Steuerung von Windows ist an. Sie blockiert Programme ohne Signatur, also auch Lichtpult. Ob sie aus soll, entscheidet nur der Besitzer des PCs.' } elseif ($sac -eq 2) { 'HINWEIS Die intelligente App-Steuerung prüft gerade noch. Schaltet Windows sie später ein, kann sie Lichtpult blockieren.' }
  }
  'geraete' {
    $t = [IO.Path]::GetTempFileName(); try { $p = Rufe "$quelle\Lichtpult.exe" @('--geraete', $t); if (-not $p.WaitForExit(15000)) { $p.Kill(); throw 'Die Geräteliste kam nicht.' }; $l = Get-Content -LiteralPath $t -Raw -Encoding UTF8 | ConvertFrom-Json } finally { Remove-Item -LiteralPath $t -ErrorAction SilentlyContinue }
    'USB-Eingabegeräte (nur angesehen, keine Befehle geschickt):'
    foreach ($g in $l | Group-Object { $_.vid + ':' + $_.pid } | Sort-Object Name) {
      $e = $g.Group[0]; $name = ($g.Group | Where-Object { $_.name } | Select-Object -First 1).name; $marke = $marken[$e.vid]; $art = if ($bekannt[$g.Name]) { 'KENNT LICHTPULT' } elseif ($marke) { 'MÖGLICH' } else { 'UNBEKANNT' }
      '{0,-16} {1}  {2}{3}' -f $art, $g.Name, $(if ($name) { $name } else { '(ohne Namen)' }), $(if ($bekannt[$g.Name]) { ', ' + $bekannt[$g.Name] } elseif ($marke) { ", Marke $marke" })
      if ($art -ne 'UNBEKANNT') { foreach ($x in $g.Group | Sort-Object anschluss, seite, nutzung) { '                   Anschluss {0}, Seite {1}, Nutzung {2}, Bytes ein {3}, aus {4}, Feature {5}' -f $x.anschluss, $x.seite, $x.nutzung, $x.ein, $x.aus, $x.feature } }
    }
    ''; 'Nicht über USB sichtbar, kann aber auch leuchten:'
    $m = Get-CimInstance Win32_BaseBoard; "Mainboard: $($m.Manufacturer) $($m.Product)"; foreach ($v in Get-CimInstance Win32_VideoController) { "Grafikkarte: $($v.Name)" }; foreach ($r in Get-CimInstance Win32_PhysicalMemory | Group-Object { "$($_.Manufacturer) $("$($_.PartNumber)".Trim())" }) { "Arbeitsspeicher: $($r.Count) x $($r.Name)" }
    $an = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $rgb -contains $_.ProcessName } | Select-Object -ExpandProperty ProcessName -Unique); ''; if ($an) { 'HINWEIS Diese Lichtprogramme laufen gerade: ' + ($an -join ', ') } else { 'OK Kein bekanntes anderes Lichtprogramm läuft' }
  }
  'installieren' {
    if ($quelle -ne $paket) { 'FEHLT Bitte aus dem entpackten Paket aufrufen.'; exit 1 }
    $fremd = @(Get-Process Lichtpult -ErrorAction SilentlyContinue | Where-Object { $_.Path -ne "$Ziel\Lichtpult.exe" }); if ($fremd -and -not $Probe) { 'FEHLER Es läuft schon ein Lichtpult aus einem anderen Ordner: ' + $fremd[0].Path; exit 1 }
    if (-not (Beenden)) { 'FEHLER Das laufende Lichtpult ließ sich nicht beenden. Bitte neben der Uhr mit Rechtsklick beenden.'; exit 1 }
    [void](New-Item -ItemType Directory -Force -Path $Ziel); Get-ChildItem -LiteralPath $paket -Force | Where-Object { $_.Name -ne 'daten' } | Copy-Item -Destination $Ziel -Recurse -Force; foreach ($d in 'Einrichten.ps1', 'LIESMICH.md') { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $d) -Destination $Ziel -Force }; Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'lizenzen') -Destination $Ziel -Recurse -Force
    # Nimmt den Vermerk „aus dem Internet“ von diesen Dateien. Sonst fragt Windows bei jedem Start nach, auch beim Anmelden
    Get-ChildItem -LiteralPath $Ziel -Recurse -File | Where-Object { $_.FullName -notlike "$daten\*" } | Unblock-File
    $w = New-Object -ComObject WScript.Shell; $orte = @($Ziel); if (-not $Probe) { $orte += [Environment]::GetFolderPath('Desktop') }; foreach ($o in $orte) { $v = $w.CreateShortcut((Join-Path $o 'Lichtpult.lnk')); $v.TargetPath = "$Ziel\Lichtpult.exe"; $v.WorkingDirectory = $Ziel; $v.Description = 'Licht am PC steuern'; $v.Save() }
    "OK Installiert in $Ziel"; if (Starten) { 'OK Lichtpult läuft' } else { 'FEHLER Lichtpult ist nicht gestartet. Hinweise stehen in ' + "$daten\lichtpult.log"; exit 1 }
    if ($Autostart -and -not $Probe) { [void](Sende '/api/setzen' '{"autostart":true}'); 'OK Startet künftig mit Windows' }
  }
  'status' {
    if (Laufend) { 'OK Lichtpult läuft'; $z = Sende '/api/zustand'; foreach ($g in $z.verbindung.PSObject.Properties) { $(if ($g.Value.da) { 'OK verbunden: ' } else { 'HINWEIS nicht gefunden: ' }) + $g.Value.name }; if ($z.stoerer) { 'HINWEIS Steuert dieselben Geräte: ' + ($z.stoerer -join ', ') } } elseif (Test-Path -LiteralPath "$Ziel\Lichtpult.exe") { 'HINWEIS Lichtpult ist installiert, läuft aber nicht' } else { 'FEHLT Lichtpult ist nicht installiert' }
    if (Test-Path -LiteralPath "$daten\lichtpult.log") { 'Letzte Einträge im Protokoll:'; Get-Content -LiteralPath "$daten\lichtpult.log" -Tail 6 -Encoding UTF8 }
  }
  'entfernen' {
    if (-not $Ja) { 'Das löscht Lichtpult mit allen eigenen Szenen. Zum Ausführen -Ja anhängen.'; exit 1 }; if (-not (Test-Path -LiteralPath "$Ziel\Lichtpult.exe")) { 'FEHLT In diesem Ordner liegt kein Lichtpult: ' + $Ziel; exit 1 }
    if (-not (Beenden)) { 'FEHLER Lichtpult ließ sich nicht beenden. Bitte neben der Uhr mit Rechtsklick beenden und erneut versuchen.'; exit 1 }
    if (-not $Probe) {
      $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; if ((Get-ItemProperty $run -ErrorAction SilentlyContinue).Lichtpult -like "*$Ziel\Lichtpult.exe*") { Remove-ItemProperty $run -Name Lichtpult }
      $v = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Lichtpult.lnk'; if ((Test-Path -LiteralPath $v) -and (New-Object -ComObject WScript.Shell).CreateShortcut($v).TargetPath -eq "$Ziel\Lichtpult.exe") { Remove-Item -LiteralPath $v }
    }
    Set-Location $env:TEMP; foreach ($d in 'Lichtpult.exe', 'Lichtpult.exe.config', 'licht.exe', 'Lichtpult.lnk', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll', 'quellcode', 'lizenzen', 'daten', 'LIESMICH.md', 'Einrichten.ps1') { $p = Join-Path $Ziel $d; for ($i = 0; (Test-Path -LiteralPath $p) -and $i -lt 20; $i++) { try { Remove-Item -LiteralPath $p -Recurse -Force } catch { Start-Sleep -Milliseconds 300 } }; if (Test-Path -LiteralPath $p) { "HINWEIS Blieb liegen: $p" } }
    if (-not (Get-ChildItem -LiteralPath $Ziel -Force)) { try { Remove-Item -LiteralPath $Ziel } catch { "HINWEIS Der leere Ordner $Ziel ist noch geöffnet und kann von Hand weg" } }; 'OK Lichtpult ist entfernt'
  }
}
