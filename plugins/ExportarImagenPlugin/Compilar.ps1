# Compila ExportarImagen para AutoCAD 2026 (Civil 3D 2026) y 2027 y arma ExportarImagen.bundle
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$proj = Join-Path $raiz 'src\ExportarImagen\ExportarImagen.csproj'
$bundle = Join-Path $raiz 'ExportarImagen.bundle'
foreach ($v in '2026', '2027') {
    dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $dst = Join-Path $bundle "Contents\$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build\bin\$v\ExportarImagen.dll") $dst -Force
}
Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
Write-Host "Bundle listo: $bundle"
