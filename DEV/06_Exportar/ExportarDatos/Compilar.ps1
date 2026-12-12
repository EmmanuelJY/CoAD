# Compila ExportarDatos para AutoCAD/Civil 3D 2025, 2026 y 2027, arma ExportarDatos.bundle (con LISP de ejemplo y guia) y pasa las pruebas
$ErrorActionPreference = 'Stop'
try {
    $sdk = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
    if (Test-Path $sdk) { $env:PATH = "$sdk;$env:PATH" }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'No se encuentra el SDK de .NET (dotnet). Instale .NET 8 y .NET 10 SDK.' }
    $raiz = $PSScriptRoot
    $proj = Join-Path $raiz 'src\ExportarDatos\ExportarDatos.csproj'
    $bundle = Join-Path $raiz 'ExportarDatos.bundle'
    foreach ($v in '2025', '2026', '2027') {
        dotnet build $proj -c Release -p:AcadVersion=$v --nologo -v minimal
        if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para $v" }
        $dst = Join-Path $bundle "Contents\$v"
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        try { Copy-Item (Join-Path $raiz "build\bin\$v\ExportarDatos.dll") $dst -Force }
        catch { throw "No se pudo copiar la DLL de $v al bundle (¿AutoCAD la tiene cargada desde $dst?). Cierre AutoCAD o compile en otra carpeta." }
    }
    Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle -Force
    $lisp = Join-Path $bundle 'Contents\LISP'
    New-Item -ItemType Directory -Force -Path $lisp | Out-Null
    Copy-Item (Join-Path $raiz 'LISP\*.lsp') $lisp -Force
    Copy-Item (Join-Path $raiz 'GUIA_LISP.md') (Join-Path $bundle 'Contents') -Force
    dotnet run --project (Join-Path $raiz 'tests\Pruebas') -- $raiz
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas' }
    Write-Host "Bundle listo: $bundle" -ForegroundColor Green
}
catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
