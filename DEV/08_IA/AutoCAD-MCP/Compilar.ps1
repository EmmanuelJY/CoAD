# Compila AutoCAD-MCP 1.2.0 para AutoCAD 2024-2027, publica el puente stdio y arma AcadMcp.bundle
param(
    [string[]]$Versiones = @('2024', '2025', '2026', '2027'),
    [switch]$SinPruebas
)
$ErrorActionPreference = 'Stop'

try {
    if (Test-Path "$env:LOCALAPPDATA\Microsoft\dotnet") {
        $env:PATH = "$env:LOCALAPPDATA\Microsoft\dotnet;$env:PATH"
    }

    $raiz = $PSScriptRoot
    $srcRoot = Join-Path $raiz 'codigo-fuente'
    $pluginProj = Join-Path $srcRoot 'src\AcadMcp.Plugin\AcadMcp.Plugin.csproj'
    $bridgeProj = Join-Path $srcRoot 'src\AcadMcp.Bridge\AcadMcp.Bridge.csproj'
    $testsProj = Join-Path $srcRoot 'tests\ProtocolTests\ProtocolTests.csproj'
    $bundle = Join-Path $raiz 'AcadMcp.bundle'

    if (Test-Path $bundle) { Remove-Item -Recurse -Force $bundle }
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle 'Contents') | Out-Null

    foreach ($v in $Versiones) {
        Write-Host ">> Compilando AcadMcp.Plugin para AutoCAD $v..." -ForegroundColor Cyan
        dotnet build $pluginProj -c Release -p:AcadVersion=$v --nologo -v minimal
        if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion del plugin para AutoCAD $v" }

        $dst = Join-Path $bundle "Contents\$v"
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item (Join-Path $srcRoot "build\bin\$v\AcadMcp.dll") $dst -Force
    }

    Write-Host ">> Publicando AcadMcpBridge.exe (win-x64 autonomo)..." -ForegroundColor Cyan
    $bridgePub = Join-Path $srcRoot 'build\publish\bridge'
    dotnet publish $bridgeProj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -o $bridgePub --nologo -v minimal
    if ($LASTEXITCODE -ne 0) { throw "Fallo la publicacion de AcadMcpBridge.exe" }
    Copy-Item (Join-Path $bridgePub 'AcadMcpBridge.exe') (Join-Path $bundle 'Contents\AcadMcpBridge.exe') -Force

    Copy-Item (Join-Path $srcRoot 'packaging\PackageContents.xml') $bundle -Force

    if (-not $SinPruebas -and (Test-Path $testsProj)) {
        Write-Host ">> Ejecutando pruebas de protocolo..." -ForegroundColor Cyan
        dotnet build $bridgeProj -c Release --nologo -v minimal
        if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion de AcadMcpBridge para pruebas" }
        $bridgeDll = Join-Path $srcRoot 'build\bin\bridge\net8.0\AcadMcpBridge.dll'
        if (-not (Test-Path $bridgeDll)) {
            $bridgeDll = (Get-ChildItem (Join-Path $srcRoot 'build\bin\bridge') -Recurse -Filter 'AcadMcpBridge.dll' | Select-Object -First 1).FullName
        }
        dotnet run --project $testsProj -c Release -- $bridgeDll
        if ($LASTEXITCODE -ne 0) { throw "Fallaron las pruebas de protocolo" }
    }

    Write-Host "`n[OK] Bundle listo: $bundle" -ForegroundColor Green
    Write-Host "Ahora puedes ejecutar Instalar.bat (con AutoCAD cerrado)." -ForegroundColor Green
}
catch {
    Write-Host "`n[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
