# Quita MediaRibbon.bundle. El plugin no guarda datos en otro sitio.
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\MediaRibbon.bundle'
if (Test-Path $dest) {
    try { Remove-Item -Recurse -Force $dest -ErrorAction Stop; Write-Host "Desinstalado: $dest" -ForegroundColor Green }
    catch { Write-Host 'No se pudo borrar: cierra AutoCAD y vuelve a intentarlo.' -ForegroundColor Red }
} else { Write-Host 'MediaRibbon no estaba instalado.' }
Read-Host "`nPulsa Intro para cerrar"
