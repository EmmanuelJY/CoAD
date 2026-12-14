# Compila ExportarImagen para AutoCAD / Civil 3D 2024, 2025, 2026 y 2027 y arma ExportarImagen.bundle
# 2024 usa .NET Framework 4.8; 2025 y 2026 usan .NET 8; 2027 usa .NET 10 (requiere el SDK de .NET 10).
# Uso: Compilar.ps1                  -> las cuatro versiones
#      Compilar.ps1 -Versiones 2024,2025  -> solo las indicadas
param([string[]]$Versiones = @('2024', '2025', '2026', '2027'))
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$proj = Join-Path $raiz 'src\ExportarImagen\ExportarImagen.csproj'
$bundle = Join-Path $raiz 'ExportarImagen.bundle'
foreach ($v in $Versiones) {
    dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $dst = Join-Path $bundle "Contents\$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build\bin\$v\ExportarImagen.dll") $dst -Force
}
Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
Write-Host "Bundle listo: $bundle (versiones: $($Versiones -join ', '))"
