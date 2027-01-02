# Instala LispManager.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD lo carga solo al iniciar.
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'LispManager.bundle'
    if (-not (Test-Path $src)) { throw 'No se encuentra LispManager.bundle junto a este script. Ejecuta antes Compilar.ps1.' }
    $dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\LispManager.bundle'
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    if (Test-Path $dest) {
        try { Remove-Item -Recurse -Force $dest }
        catch { throw 'No se pudo reemplazar la version instalada: cierra AutoCAD y vuelve a ejecutar Instalar.bat.' }
    }
    Copy-Item -Recurse -Force $src $dest
    Get-ChildItem -Recurse -File $dest | Unblock-File
    # primera instalacion: si se ejecuta desde el repositorio, se agrega su carpeta DEV
    $cfg = Join-Path $env:APPDATA 'LispManager\config.json'
    $dev = Join-Path $PSScriptRoot '..\..'
    if (-not (Test-Path $cfg) -and (Split-Path -Leaf (Resolve-Path $dev)) -eq 'DEV') {
        New-Item -ItemType Directory -Force -Path (Split-Path $cfg) | Out-Null
        $json = @{ Folders = @((Resolve-Path $dev).Path) } | ConvertTo-Json
        [System.IO.File]::WriteAllText($cfg, $json)
        Write-Host "Carpeta de rutinas agregada: $((Resolve-Path $dev).Path)"
    }
    Write-Host "Instalado en: $dest" -ForegroundColor Green
    Write-Host 'Abre AutoCAD o Civil 3D: debe aparecer "LispManager 1.0.0 cargado". Escribe LSM para abrir el administrador.'
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
