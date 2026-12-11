# Instalador de RuedaCAD (plugin .NET para AutoCAD 2024-2027 y verticales como Civil 3D)
# Uso: doble clic en Instalar.bat (pide permisos de administrador).
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`""
    exit
}

try {
    $src = Join-Path $PSScriptRoot 'RuedaCAD.bundle'
    if (-not (Test-Path $src)) { throw "No se encuentra la carpeta RuedaCAD.bundle junto a este script." }

    while (Get-Process -Name acad -ErrorAction SilentlyContinue) {
        Write-Host "AutoCAD esta abierto. Cierralo para completar la instalacion." -ForegroundColor Yellow
        Read-Host "Pulsa Intro cuando lo hayas cerrado"
    }

    $dest = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins\RuedaCAD.bundle'
    New-Item -ItemType Directory -Force -Path (Split-Path $dest) | Out-Null
    if (Test-Path $dest) { Remove-Item -Recurse -Force $dest }
    Copy-Item -Recurse -Force $src $dest
    # quitar la marca de "descargado de Internet" (si no, .NET se niega a cargar la DLL)
    Get-ChildItem -Recurse -File $dest | Unblock-File
    Write-Host "`nInstalado en: $dest" -ForegroundColor Green

    if (Get-Process -Name AutoHotkey*, RuedaTab* -ErrorAction SilentlyContinue) {
        Write-Host "`nAVISO: AutoHotkey esta en ejecucion. Si es RuedaTab.ahk (la version anterior), cierralo:" -ForegroundColor Yellow
        Write-Host "  clic derecho en la H verde de la bandeja > Exit, y borra su acceso directo de shell:startup." -ForegroundColor Yellow
    }
    Write-Host "`n1. Abre AutoCAD. En la linea de comandos debe aparecer 'RuedaCAD 2.2.0 cargado'."
    Write-Host "2. Si cargabas RuedaComandos.lsp en el Conjunto de inicio, quitalo (usa los mismos nombres de comando)."
    Write-Host "3. Pulsa Tab con AutoCAD en reposo. Para tu configuracion anterior: comando RUEDAIMPORTAR."
}
catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
}
Read-Host "`nPulsa Intro para cerrar"
