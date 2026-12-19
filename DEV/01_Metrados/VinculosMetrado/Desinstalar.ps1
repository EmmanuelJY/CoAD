# Quita VinculosMetrado.bundle. Las reglas (<excel>.vmt.json) y las preferencias (%APPDATA%\VinculosMetrado) no se tocan.
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\VinculosMetrado.bundle'
if (Test-Path $dest) {
    try { Remove-Item -Recurse -Force $dest -ErrorAction Stop; Write-Host "Desinstalado: $dest" -ForegroundColor Green }
    catch { Write-Host 'No se pudo borrar: cierra AutoCAD y la aplicacion y vuelve a intentarlo.' -ForegroundColor Red }
} else { Write-Host 'VinculosMetrado no estaba instalado.' }
Read-Host "`nPulsa Intro para cerrar"
