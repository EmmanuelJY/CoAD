# Compila EstadosCAD para AutoCAD 2025, 2026 y 2027 (y sus verticales, como Civil 3D) y arma EstadosCAD.bundle
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$proj = Join-Path $raiz 'src\EstadosCAD\EstadosCAD.csproj'
$bundle = Join-Path $raiz 'EstadosCAD.bundle'
foreach ($v in '2025', '2026', '2027') {
    dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $dst = Join-Path $bundle "Contents\$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build\bin\$v\EstadosCAD.dll") $dst -Force
}
Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
dotnet run --project (Join-Path $raiz 'tests\Pruebas') -- $raiz
Write-Host "Bundle listo: $bundle"
