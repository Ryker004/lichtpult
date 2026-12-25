# Baut Lichtpult.exe und licht.exe mit dem Compiler, der in Windows steckt. Aufruf: powershell -ExecutionPolicy Bypass -File bauen.ps1
$ErrorActionPreference = 'Stop'
$q = $PSScriptRoot; $z = Split-Path $q -Parent; $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Set-Location $q
if (-not (Test-Path "$q\lichtpult.ico")) {
    & $csc /nologo /target:exe /out:"$env:TEMP\SymbolBauen.exe" /r:System.Drawing.dll SymbolBauen.cs; if ($LASTEXITCODE) { exit 1 }
    & "$env:TEMP\SymbolBauen.exe" "$q\lichtpult.ico"
}
& $csc /nologo /target:winexe /platform:x64 /unsafe /optimize+ /codepage:65001 /warn:3 /out:"$z\Lichtpult.exe" /win32icon:lichtpult.ico /win32manifest:app.manifest /resource:"ui.html,ui.html" `
    /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:webview2\Microsoft.Web.WebView2.Core.dll /r:webview2\Microsoft.Web.WebView2.WinForms.dll `
    Hid.cs Farbe.cs Muster.cs Zustand.cs Geraete.cs Fuehler.cs Tasten.cs Kern.cs Server.cs Fenster.cs
if ($LASTEXITCODE) { exit 1 }
& $csc /nologo /target:exe /codepage:65001 /out:"$z\licht.exe" /win32icon:lichtpult.ico /r:System.Web.Extensions.dll Kommando.cs
if ($LASTEXITCODE) { exit 1 }
Copy-Item "$q\webview2\*.dll" $z -Force; Copy-Item "$q\Lichtpult.exe.config" $z -Force
Write-Output 'Fertig.'
