# Compila PanelSpotify para AutoCAD / Civil 3D 2026 y 2027, arma PanelSpotify.bundle, pasa las pruebas
# y genera el instalador PanelSpotify-Setup.exe
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$proj = Join-Path $raiz 'src/PanelSpotify/PanelSpotify.csproj'
$bundle = Join-Path $raiz 'PanelSpotify.bundle'
if (Test-Path $bundle) { Remove-Item -Recurse -Force $bundle }
foreach ($v in '2026', '2027') {
    dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
    $bin = Join-Path $raiz "build/bin/$v"
    $dst = Join-Path $bundle "Contents/$v"
    New-Item -ItemType Directory -Force -Path $dst | Out-Null
    foreach ($f in 'PanelSpotify.dll', 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll') {
        Copy-Item (Join-Path $bin $f) $dst -Force
    }
    # El cargador nativo queda en runtimes/win-x64/native o junto a la DLL, segun el SDK.
    $loader = @((Join-Path $bin 'runtimes/win-x64/native/WebView2Loader.dll'), (Join-Path $bin 'WebView2Loader.dll')) |
        Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $loader) { throw "No se encontro WebView2Loader.dll (x64) para $v" }
    Copy-Item $loader $dst -Force
    Copy-Item -Recurse -Force (Join-Path $bin 'web') $dst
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
Copy-Item (Join-Path $raiz 'build/bin/setup/PanelSpotify-Setup.exe') $raiz -Force
Write-Host "Instalador listo: $(Join-Path $raiz 'PanelSpotify-Setup.exe')"
