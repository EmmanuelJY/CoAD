# Instala MediaRibbon.bundle para el usuario actual (sin permisos de administrador).
# %APPDATA%\Autodesk\ApplicationPlugins es una carpeta de confianza: AutoCAD lo carga solo
# al iniciar y, si ya esta abierto, en cuanto aparece la carpeta (APPAUTOLOAD).
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'MediaRibbon.bundle'
if (-not (Test-Path $src)) { throw 'No se encuentra MediaRibbon.bundle junto a este script.' }
$dest = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\MediaRibbon.bundle'
New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
$enUso = $false
if (Test-Path $dest) {
    # Una DLL cargada no se puede borrar, pero si renombrar: AutoCAD abierto sigue con la anterior
    # y toma la nueva al reiniciar. Los .viejo se borran en la siguiente instalacion.
    Get-ChildItem -Recurse -File $dest -Filter '*.viejo' | Remove-Item -Force -ErrorAction SilentlyContinue
    foreach ($dll in Get-ChildItem -Recurse -File $dest -Include '*.dll', '*.exe') {
        try { Remove-Item -Force $dll.FullName -ErrorAction Stop }
        catch {
            Rename-Item $dll.FullName ($dll.Name + '.' + (Get-Date -Format 'yyyyMMddHHmmss') + '.viejo')
            $enUso = $true
        }
    }
}
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -Recurse -Force (Join-Path $src '*') $dest
Get-ChildItem -Recurse -File $dest | Unblock-File
Write-Host "Instalado en: $dest" -ForegroundColor Green
if ($enUso) { Write-Host 'La version anterior esta cargada en AutoCAD: reinicielo para usar la nueva.' -ForegroundColor Yellow }
else { Write-Host 'Si AutoCAD ya estaba abierto y no aparece "MediaRibbon ... cargado", use NETLOAD con la DLL de Contents\<version>.' }
