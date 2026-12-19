# Instala ExportarImagen.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD lo carga solo
# al iniciar y, si ya esta abierto, en cuanto aparece la carpeta (APPAUTOLOAD).
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'ExportarImagen.bundle'
if (-not (Test-Path $src)) { throw 'No se encuentra ExportarImagen.bundle junto a este script.' }
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\ExportarImagen.bundle'
New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
if (Test-Path $dest) {
    try { Remove-Item -Recurse -Force $dest }
    catch { throw 'No se pudo reemplazar la version instalada: cierre AutoCAD y vuelva a ejecutar Instalar.bat.' }
}
Copy-Item -Recurse -Force $src $dest
Get-ChildItem -Recurse -File $dest | Unblock-File
$versiones = Get-ChildItem -Directory (Join-Path $dest 'Contents') -ErrorAction SilentlyContinue |
    Where-Object { Test-Path (Join-Path $_.FullName 'ExportarImagen.dll') } | ForEach-Object Name
$faltan = @('2024', '2025', '2026', '2027') | Where-Object { $versiones -notcontains $_ }
Write-Host "Instalado en: $dest" -ForegroundColor Green
Write-Host "Versiones incluidas (AutoCAD / Civil 3D): $($versiones -join ', ')"
if ($faltan) { Write-Host "Sin DLL para: $($faltan -join ', '). Compile con Compilar.ps1 para incluirlas." -ForegroundColor Yellow }
Write-Host 'Si AutoCAD ya estaba abierto y no aparece "ExportarImagen ... cargado", use NETLOAD con la DLL de Contents\<version>.'
