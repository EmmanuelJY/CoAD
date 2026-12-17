# Compila el complemento de Excel VinculosMetradoExcel (64 bits) y deja el .xll empaquetado en dist\
# Requiere el SDK de .NET 8. El nucleo se comparte con ..\VinculosMetrado (no se copia codigo).
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
dotnet build (Join-Path $raiz 'src\VinculosMetradoExcel.csproj') -c Release --nologo -v minimal
if ($LASTEXITCODE -ne 0) { throw 'Fallo la compilacion del complemento' }
$dist = Join-Path $raiz 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
Copy-Item (Join-Path $raiz 'build\bin\publish\VinculosMetradoExcel64-packed.xll') (Join-Path $dist 'VinculosMetradoExcel.xll') -Force
Write-Host "Listo: $(Join-Path $dist 'VinculosMetradoExcel.xll')" -ForegroundColor Green
