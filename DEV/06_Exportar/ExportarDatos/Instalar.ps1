# Instala ExportarDatos.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD lo carga solo al iniciar.
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'ExportarDatos.bundle'
    if (-not (Test-Path $src)) { throw 'No se encuentra ExportarDatos.bundle junto a este script. Ejecuta antes Compilar.ps1.' }
    $dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\ExportarDatos.bundle'
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    if (Test-Path $dest) {
        try { Remove-Item -Recurse -Force $dest }
        catch { throw 'No se pudo reemplazar la version instalada: cierra AutoCAD y vuelve a ejecutar Instalar.bat.' }
    }
    Copy-Item -Recurse -Force $src $dest
    Get-ChildItem -Recurse -File $dest | Unblock-File
    Write-Host "Instalado en: $dest" -ForegroundColor Green
    Write-Host 'Abre AutoCAD o Civil 3D: debe aparecer "ExportarDatos ... cargado" y la pestaña CoAD.'
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
