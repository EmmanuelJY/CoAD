# Instala el complemento de Excel para el usuario actual (sin permisos de administrador).
# Copia el .xll a %APPDATA%\Microsoft\AddIns y lo registra para que Excel lo abra al iniciar.
$ErrorActionPreference = 'Stop'
try {
    $src = Join-Path $PSScriptRoot 'dist\VinculosMetradoExcel.xll'
    if (-not (Test-Path $src)) { throw 'No se encuentra dist\VinculosMetradoExcel.xll (ejecuta antes Compilar.ps1).' }
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { throw 'Cierra Excel y vuelve a ejecutar Instalar.bat.' }
    $dirAddIns = Join-Path $env:APPDATA 'Microsoft\AddIns'
    New-Item -ItemType Directory -Force -Path $dirAddIns | Out-Null
    $dest = Join-Path $dirAddIns 'VinculosMetradoExcel.xll'
    Copy-Item $src $dest -Force
    Unblock-File $dest

    # Registro: HKCU\Software\Microsoft\Office\16.0\Excel\Options -> OPEN, OPEN1, OPEN2...
    $clave = 'HKCU:\Software\Microsoft\Office\16.0\Excel\Options'
    # con -Force sobre una clave que ya existe se borrarian las opciones de Excel del usuario
    if (-not (Test-Path $clave)) { New-Item -Force -Path $clave | Out-Null }
    $props = (Get-ItemProperty $clave).PSObject.Properties | Where-Object { $_.Name -match '^OPEN\d*$' }
    $ya = $props | Where-Object { "$($_.Value)" -like '*VinculosMetradoExcel.xll*' }
    if (-not $ya) {
        $i = 0
        while ($props.Name -contains ($(if ($i -eq 0) { 'OPEN' } else { "OPEN$i" }))) { $i++ }
        $nombre = if ($i -eq 0) { 'OPEN' } else { "OPEN$i" }
        New-ItemProperty -Path $clave -Name $nombre -Value "/R `"$dest`"" -PropertyType String -Force | Out-Null
    }
    Write-Host "Instalado en: $dest" -ForegroundColor Green
    Write-Host 'Abre Excel: aparece la pestana "MLINK". Necesita el runtime de escritorio de .NET 8 (x64) y Excel de 64 bits.'
    Write-Host 'Para medir en el dibujo instala tambien el conector de VinculosMetrado en AutoCAD / Civil 3D.'
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
