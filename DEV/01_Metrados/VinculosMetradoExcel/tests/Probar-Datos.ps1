# Prueba de los datos guardados en el libro: que las celdas en revisión sigan a su fila, y que cerrar guardando y «Guardar como» no pierdan nada.
# Trabaja sobre una copia del libro en una carpeta temporal. Abre su propio Excel (no toca los libros abiertos) y lo cierra al terminar.
#   .\Probar-Datos.ps1 -Xll ..\dist\VinculosMetradoExcel.xll -Libro libro_con_grupos_de_revision.xlsx -Hoja "M. PTE 04"
param([Parameter(Mandatory)][string]$Xll, [Parameter(Mandatory)][string]$Libro, [Parameter(Mandatory)][string]$Hoja, [int]$Puerto = 7892)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP ('vmx_datos_' + $Puerto + '_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
New-Item -ItemType Directory -Path $dir | Out-Null
$xllCopia = Join-Path $dir 'VinculosMetradoExcel.xll'
Copy-Item (Resolve-Path $Xll) $xllCopia
$copia = Join-Path $dir 'prueba.xlsx'
Copy-Item (Resolve-Path $Libro) $copia
@{ Puerto = $Puerto; ActivarCadAlIr = $false; CursorACad = $false; ActivarExcelDesdeCad = $false; CursorAExcel = $false } | ConvertTo-Json | Set-Content (Join-Path $dir 'excel.json') -Encoding UTF8

$script:total = 0; $script:fallos = 0
function Ok($c, $n) { $script:total++; if ($c) { Write-Host "  ok     $n" } else { $script:fallos++; Write-Host "  FALLA  $n" } }
function Llamar($nombre, $arg = @{}) {
    $q = @{ jsonrpc = '2.0'; id = 1; method = 'tools/call'; params = @{ name = $nombre; arguments = $arg } } | ConvertTo-Json -Depth 8
    $w = Invoke-WebRequest "http://localhost:$Puerto/mcp" -Method Post -UseBasicParsing -TimeoutSec 30 -ContentType 'application/json' -Body ([Text.Encoding]::UTF8.GetBytes($q))
    ([Text.Encoding]::UTF8.GetString($w.RawContentStream.ToArray()) | ConvertFrom-Json).result.content[0].text
}
function Ids { $g = (Llamar 'vmt_revision_grupos' @{ conItems = $true }) | ConvertFrom-Json; @($g | ForEach-Object { $_.items } | Where-Object { $_ } | ForEach-Object { $_.id }) }
function Fila($id) { if ($id -match '![A-Z]+(\d+)$') { [int]$Matches[1] } else { 0 } }
function Lecturas($wb) { $n = 0; foreach ($p in $wb.CustomXMLParts) { if ($p.XML -match 'vinculosmetrado') { $n += [regex]::Matches($p.XML, '"Lectura"').Count } }; $n }

Add-Type -Namespace Vmx -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);'
$xl = New-Object -ComObject Excel.Application
$pidExcel = [uint32]0
[void][Vmx.Win]::GetWindowThreadProcessId([IntPtr]$xl.Hwnd, [ref]$pidExcel)
try {
    $xl.Visible = $true
    $xl.DisplayAlerts = $false
    if (-not $xl.RegisterXLL($xllCopia)) { throw 'No cargó el complemento.' }
    $o = [Net.HttpWebRequest]::Create("http://localhost:$Puerto/mcp"); $o.Headers.Add('Origin', 'http://localhost.ejemplo.test')
    try { $codigo = [int]$o.GetResponse().StatusCode } catch { $codigo = [int]$_.Exception.InnerException.Response.StatusCode }
    Ok ($codigo -eq 403) "una página ajena no entra (HTTP $codigo)"

    $wb = $xl.Workbooks.Open($copia, 0); [void]$xl.Run('VMX.PANEL'); Start-Sleep 4
    $ws = $wb.Worksheets.Item($Hoja); $ws.Activate()
    $antes = Ids
    $filas = @($antes | ForEach-Object { Fila $_ } | Where-Object { $_ -gt 0 } | Sort-Object -Unique)
    $f1 = $filas[[int]($filas.Count / 3)]; $f2 = $filas[[int]($filas.Count * 2 / 3)]
    $i1 = [array]::IndexOf($antes, @($antes | Where-Object { (Fila $_) -eq $f1 })[0]); $i2 = [array]::IndexOf($antes, @($antes | Where-Object { (Fila $_) -eq $f2 })[0])
    Write-Host "  $($antes.Count) celdas en revisión; se siguen $($antes[$i1]) y $($antes[$i2])"
    [void]$ws.Rows.Item($f1 - 1).Insert(); Start-Sleep 4
    $b = Ids
    Ok ((Fila $b[$i1]) -eq $f1 + 1 -and (Fila $b[$i2]) -eq $f2 + 1) "al insertar una fila la siguen ($($b[$i1]), $($b[$i2]))"
    [void]$ws.Rows.Item($f1 + 1).Delete(); Start-Sleep 4
    $c = Ids
    Ok ($c[$i1] -match 'BORRADA' -and (Fila $c[$i2]) -eq $f2) "al borrar su fila no pasa a otra celda ($($c[$i1]), $($c[$i2]))"
    $wb.Close($false); Start-Sleep 1

    $wb = $xl.Workbooks.Open($copia, 0); Start-Sleep 3
    $ws = $wb.Worksheets.Item($Hoja); $ws.Activate()
    $n0 = Lecturas $wb; $k0 = @($antes).Count
    $ws.Range('XF1').Value2 = 1
    [void](Llamar 'vmt_nota' @{ celda = "F$f1"; texto = 'prueba de cierre' })
    $wb.Close($true); Start-Sleep 1
    $wb = $xl.Workbooks.Open($copia, 0); Start-Sleep 3
    $xml = ''; foreach ($p in $wb.CustomXMLParts) { if ($p.XML -match 'vinculosmetrado') { $xml += $p.XML } }
    Ok ($xml -match 'prueba de cierre' -and (Ids).Count -eq $k0) "cerrar guardando conserva los datos (lecturas $n0 -> $(Lecturas $wb))"

    $wb.SaveAs((Join-Path $dir 'otro_nombre.xlsx')); Start-Sleep 1
    $ws = $wb.Worksheets.Item($Hoja); $ws.Activate()
    [void](Llamar 'vmt_nota' @{ celda = "F$f2"; texto = 'prueba con otro nombre' }); $wb.Save()
    $xml = ''; $partes = 0; foreach ($p in $wb.CustomXMLParts) { if ($p.XML -match 'vinculosmetrado:1') { $xml += $p.XML; $partes++ } }
    Ok ($partes -eq 1 -and $xml -match 'prueba de cierre' -and $xml -match 'prueba con otro nombre') 'Guardar como sigue con los mismos datos'
    $wb.Close($false)
}
finally {
    try { foreach ($w in @($xl.Workbooks)) { $w.Close($false) }; $xl.Quit() } catch { }
    if ($pidExcel) { try { Wait-Process -Id $pidExcel -Timeout 5 -ErrorAction Stop } catch { Stop-Process -Id $pidExcel -Force -ErrorAction SilentlyContinue } }
}
Write-Host "$($script:total - $script:fallos)/$($script:total) pruebas correctas · $dir"
exit $script:fallos
