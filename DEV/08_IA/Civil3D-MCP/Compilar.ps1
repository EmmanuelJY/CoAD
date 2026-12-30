# Compila Civil3D-MCP 1.0.0 para Civil 3D 2026 y 2027, publica el puente stdio y arma Civil3DMcp.bundle
param(
    [string[]]$Versiones = @('2026', '2027'),
    [switch]$SinPuente,
    [switch]$SinPruebas
)
$ErrorActionPreference = 'Stop'
try {
    $raiz = $PSScriptRoot
    $bundle = Join-Path $raiz 'Civil3DMcp.bundle'
    $puenteProj = Join-Path $raiz '..\AutoCAD-MCP\codigo-fuente\src\AcadMcp.Bridge\AcadMcp.Bridge.csproj'

    if (-not $SinPruebas) {
        Write-Host '>> Pruebas sin Civil 3D...' -ForegroundColor Cyan
        dotnet run --project (Join-Path $raiz 'tests\Tests\Tests.csproj') -c Release
        if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas.' }
    }

    if (Test-Path $bundle) { Remove-Item -Recurse -Force $bundle }
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle 'Contents') | Out-Null
    foreach ($v in $Versiones) {
        Write-Host ">> Compilando para Civil 3D $v..." -ForegroundColor Cyan
        dotnet build (Join-Path $raiz 'src\Civil3DMcp\Civil3DMcp.csproj') -c Release -p:AcadVersion=$v --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw "Fallo la compilacion para Civil 3D $v." }
        $dst = Join-Path $bundle "Contents\$v"
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item (Join-Path $raiz "build\bin\$v\Civil3DMcp.dll") $dst
    }

    if (-not $SinPuente) {
        # El puente es el mismo de AutoCAD-MCP: solo cambia la direccion que recibe en --url
        Write-Host '>> Publicando el puente stdio...' -ForegroundColor Cyan
        $pub = Join-Path $raiz 'build\bridge'
        dotnet publish $puenteProj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true -o $pub --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw 'Fallo la publicacion del puente.' }
        Copy-Item (Join-Path $pub 'AcadMcpBridge.exe') (Join-Path $bundle 'Contents\Civil3DMcpBridge.exe')
    }
    Copy-Item (Join-Path $raiz 'packaging\PackageContents.xml') $bundle
    Write-Host "`n[OK] Listo: $bundle. Ahora ejecuta Instalar.bat." -ForegroundColor Green
}
catch {
    Write-Host "`n[ERROR] $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
