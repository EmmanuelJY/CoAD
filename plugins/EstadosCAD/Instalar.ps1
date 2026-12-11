# Instala EstadosCAD.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD lo carga solo
# al iniciar y, si ya esta abierto, en cuanto aparece la carpeta (APPAUTOLOAD).
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'EstadosCAD.bundle'
    if (-not (Test-Path $src)) { throw 'No se encuentra EstadosCAD.bundle junto a este script.' }
    $dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\EstadosCAD.bundle'
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    if (Test-Path $dest) {
        try { Remove-Item -Recurse -Force $dest }
        catch { throw 'No se pudo reemplazar la version instalada: cierra AutoCAD y vuelve a ejecutar Instalar.bat.' }
    }
    Copy-Item -Recurse -Force $src $dest
    Get-ChildItem -Recurse -File $dest | Unblock-File
    Write-Host "Instalado en: $dest" -ForegroundColor Green
    Write-Host 'Abre AutoCAD o Civil 3D: debe aparecer "EstadosCAD 1.0.0 cargado". Escribe ESTADOS para abrir la paleta.'
    Write-Host 'Si AutoCAD ya estaba abierto y no aparece, usa NETLOAD con la DLL de Contents\<version>.'
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
