# Instala VinculosMetrado.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD carga el conector al iniciar
# y, si ya esta abierto, en cuanto aparece la carpeta (APPAUTOLOAD).
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'VinculosMetrado.bundle'
    if (-not (Test-Path $src)) { throw 'No se encuentra VinculosMetrado.bundle junto a este script (ejecuta antes Compilar.ps1).' }
    $dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\VinculosMetrado.bundle'
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    if (Test-Path $dest) {
        try { Remove-Item -Recurse -Force $dest }
        catch { throw 'No se pudo reemplazar la version instalada: cierra AutoCAD y la aplicacion VinculosMetrado y vuelve a ejecutar Instalar.bat.' }
    }
    Copy-Item -Recurse -Force $src $dest
    Get-ChildItem -Recurse -File $dest | Unblock-File
    Write-Host "Instalado en: $dest" -ForegroundColor Green
    # la version se lee del paquete recien instalado (no queda fija en este script)
    $version = '?'
    try { $version = ([xml](Get-Content -Raw (Join-Path $dest 'PackageContents.xml'))).ApplicationPackage.AppVersion } catch { }
    Write-Host "Abre AutoCAD o Civil 3D: debe aparecer `"VinculosMetrado conector $version listo`". Escribe VMT para abrir la aplicacion."
    Write-Host 'Para Claude: claude mcp add --transport http vinculos-metrado http://localhost:7790/mcp'
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
