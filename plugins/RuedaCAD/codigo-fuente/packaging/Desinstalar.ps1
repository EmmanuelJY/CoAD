# Desinstala RuedaCAD. La configuracion (%APPDATA%\RuedaCAD) se conserva.
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}
$dest = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins\RuedaCAD.bundle'
if (Get-Process -Name acad -ErrorAction SilentlyContinue) { Read-Host "Cierra AutoCAD y pulsa Intro" }
if (Test-Path $dest) { Remove-Item -Recurse -Force $dest; Write-Host "RuedaCAD desinstalado." -ForegroundColor Green }
else { Write-Host "RuedaCAD no estaba instalado." }
Write-Host "Tu configuracion sigue en $env:APPDATA\RuedaCAD (borrala a mano si ya no la quieres)."
Read-Host "`nPulsa Intro para cerrar"
