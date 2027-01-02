# Quita PanelSpotify.bundle. La sesion y los ajustes quedan en %LOCALAPPDATA%\PanelSpotify.
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\PanelSpotify.bundle'
if (Test-Path $dest) {
    try { Remove-Item -Recurse -Force $dest -ErrorAction Stop; Write-Host "Desinstalado: $dest" -ForegroundColor Green }
    catch { Write-Host 'No se pudo borrar: cierra AutoCAD y vuelve a intentarlo.' -ForegroundColor Red }
} else { Write-Host 'PanelSpotify no estaba instalado.' }
Read-Host "`nPulsa Intro para cerrar"
