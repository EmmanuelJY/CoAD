# Compila VinculosMetrado: conector para AutoCAD / Civil 3D 2024, 2025, 2026 y 2027, la aplicacion (.exe) y las pruebas, y arma VinculosMetrado.bundle
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$bundle = Join-Path $raiz 'VinculosMetrado.bundle'
if (Test-Path $bundle) { Remove-Item -Recurse -Force $bundle }
foreach ($v in '2024', '2025', '2026', '2027') {
    dotnet build (Join-Path $raiz 'src\Conector\Conector.csproj') -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del conector para $v" }
    $dst = Join-Path $bundle "Contents\$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build\bin\$v\VinculosMetrado.Conector.dll") $dst -Force
    # 2024 (.NET Framework 4.8): System.Text.Json y sus dependencias van junto al conector
    if ($v -eq '2024') { Get-ChildItem (Join-Path $raiz "build\bin\$v") -Filter '*.dll' | Copy-Item -Destination $dst -Force }
}
dotnet build (Join-Path $raiz 'src\App\App.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion de la aplicacion' }
$app = Join-Path $bundle 'Contents\App'
New-Item -ItemType Directory -Force -Path $app | Out-Null
Get-ChildItem (Join-Path $raiz 'build\bin\app') -File | Where-Object { $_.Extension -in '.exe', '.dll', '.json' } | Copy-Item -Destination $app -Force
# catalogo de capas (NomCapas) para proponer reglas por codigo de partida
$cat = Join-Path $raiz '..\NomCapas\NomCapas_catalogo.csv'
if (Test-Path $cat) { Copy-Item $cat $app -Force }
Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
dotnet run --project (Join-Path $raiz 'tests\Pruebas')
if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas' }
Write-Host "Bundle listo: $bundle"
