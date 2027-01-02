# Compila LispManager para AutoCAD 2025, 2026 y 2027 (y verticales como Civil 3D), arma LispManager.bundle y pasa las pruebas
$ErrorActionPreference = 'Stop'
$sdk = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
if (Test-Path $sdk) { $env:PATH = "$sdk;$env:PATH" }
$raiz = $PSScriptRoot
$proj = Join-Path $raiz 'src\LispManager\LispManager.csproj'
$bundle = Join-Path $raiz 'LispManager.bundle'
foreach ($v in '2025', '2026', '2027') {
    dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $dst = Join-Path $bundle "Contents\$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build\bin\$v\LispManager.dll") $dst -Force
}
Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
dotnet run --project (Join-Path $raiz 'tests\Pruebas') -- $raiz
if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas' }
Write-Host "Bundle listo: $bundle" -ForegroundColor Green
