# Crea un plugin nuevo a partir de esta plantilla, con su nombre y prefijo de comandos.
#   powershell -ExecutionPolicy Bypass -File Nuevo-Plugin.ps1 -Nombre MedirAreas -Prefijo MAR -Destino C:\USUARIO\00_PROJECTS\AUTOCAD\DEV\07_Productividad
param(
    [Parameter(Mandatory)] [string] $Nombre,
    [Parameter(Mandatory)] [string] $Prefijo,
    [Parameter(Mandatory)] [string] $Destino
)
$ErrorActionPreference = 'Stop'
$dst = Join-Path $Destino $Nombre
if (Test-Path $dst) { throw "Ya existe: $dst" }
Copy-Item -Recurse $PSScriptRoot $dst
Remove-Item (Join-Path $dst 'Nuevo-Plugin.ps1')
# Renombrar carpetas y archivos
Get-ChildItem -Recurse $dst | Sort-Object { $_.FullName.Length } -Descending |
    Where-Object { $_.Name -like '*MiPlugin*' } |
    ForEach-Object { Rename-Item $_.FullName ($_.Name -replace 'MiPlugin', $Nombre) }
# Reemplazar textos y generar GUID nuevos
$g1 = [guid]::NewGuid().ToString().ToUpper(); $g2 = [guid]::NewGuid().ToString().ToUpper()
Get-ChildItem -Recurse -File $dst -Include *.cs,*.csproj,*.props,*.xml,*.ps1,*.md |
    ForEach-Object {
        $t = [IO.File]::ReadAllText($_.FullName)
        $t = $t -creplace 'MiPlugin', $Nombre -creplace '\bMIP', $Prefijo.ToUpper()
        $t = $t -replace '00000000-0000-0000-0000-000000000001', $g1 -replace '00000000-0000-0000-0000-000000000002', $g2
        [IO.File]::WriteAllText($_.FullName, $t, (New-Object Text.UTF8Encoding $true))
    }
Write-Host "Plugin creado en $dst. Registralo en herramientas.json e INDEX.md." -ForegroundColor Green
