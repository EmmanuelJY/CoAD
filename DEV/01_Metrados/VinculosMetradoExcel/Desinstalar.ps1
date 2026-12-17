# Quita el complemento de Excel del usuario actual. Las reglas, avances y notas guardadas en los libros no se tocan.
$ErrorActionPreference = 'Stop'
try {
    if (Get-Process EXCEL -ErrorAction SilentlyContinue) { throw 'Cierra Excel y vuelve a ejecutar Desinstalar.bat.' }
    $clave = 'HKCU:\Software\Microsoft\Office\16.0\Excel\Options'
    if (Test-Path $clave) {
        (Get-ItemProperty $clave).PSObject.Properties | Where-Object { $_.Name -match '^OPEN\d*$' -and "$($_.Value)" -like '*VinculosMetradoExcel.xll*' } |
            ForEach-Object { Remove-ItemProperty -Path $clave -Name $_.Name }
    }
    $dest = Join-Path $env:APPDATA 'Microsoft\AddIns\VinculosMetradoExcel.xll'
    if (Test-Path $dest) { Remove-Item $dest -Force }
    Write-Host 'Complemento quitado.' -ForegroundColor Green
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "`nPulsa Intro para cerrar"
