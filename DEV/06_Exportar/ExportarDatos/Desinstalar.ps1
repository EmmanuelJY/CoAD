# Quita ExportarDatos.bundle. Los datos guardados en los DWG no se tocan.
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\ExportarDatos.bundle'
if (Test-Path $dest) {
    try { Remove-Item -Recurse -Force $dest -ErrorAction Stop; Write-Host "Desinstalado: $dest" -ForegroundColor Green }
    catch { Write-Host 'No se pudo borrar: cierra AutoCAD y vuelve a intentarlo.' -ForegroundColor Red }
} else { Write-Host 'ExportarDatos no estaba instalado.' }
Read-Host "`nPulsa Intro para cerrar"
