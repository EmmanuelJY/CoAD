# Compila MediaRibbon para AutoCAD / Civil 3D 2026 y 2027 y el puente con Windows, pasa las pruebas, arma MediaRibbon.bundle
# y genera el instalador MediaRibbon-Setup.exe
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$bundle = Join-Path $raiz 'MediaRibbon.bundle'
if (Test-Path $bundle) { Remove-Item -Recurse -Force $bundle }

dotnet build (Join-Path $raiz 'src/MediaBridge/MediaBridge.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion del puente' }
$dst = Join-Path $bundle 'Contents/bridge'
New-Item -ItemType Directory -Force -Path $dst | Out-Null
Copy-Item (Join-Path $raiz 'build/bin/bridge/MediaBridge.exe') $dst -Force

foreach ($v in '2026', '2027') {
    dotnet build (Join-Path $raiz 'src/MediaRibbon/MediaRibbon.csproj') -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $dst = Join-Path $bundle "Contents/$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    Copy-Item (Join-Path $raiz "build/bin/$v/MediaRibbon.dll") $dst -Force
}
Copy-Item (Join-Path $raiz 'packaging/PackageContents.xml') $bundle -Force
dotnet run --project (Join-Path $raiz 'tests/Pruebas')
if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas' }
Write-Host "Bundle listo: $bundle"

# Instalador: un solo .exe con el bundle dentro
$zip = Join-Path $raiz 'build/bundle.zip'
if (Test-Path $zip) { Remove-Item -Force $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($bundle, $zip)
dotnet build (Join-Path $raiz 'installer/Setup.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion del instalador' }
Copy-Item (Join-Path $raiz 'build/bin/setup/MediaRibbon-Setup.exe') $raiz -Force
Write-Host "Instalador listo: $(Join-Path $raiz 'MediaRibbon-Setup.exe')"
