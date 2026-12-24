# Prueba del reporte por secciones en Excel, sin AutoCAD: crea un libro en una carpeta temporal, simula el conector en un puerto libre
# y recorre las herramientas vmt_secciones_*. Abre su propio Excel (no carga los complementos instalados ni toca los libros abiertos) y lo cierra al terminar.
#   .\Probar-Secciones.ps1 -Xll ..\build\bin\publish\VinculosMetradoExcel64-packed.xll
param([Parameter(Mandatory)][string]$Xll, [int]$Puerto = 7891, [int]$PuertoCad = 7794)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP ('vmx_secciones_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
New-Item -ItemType Directory -Path $dir | Out-Null
$xllCopia = Join-Path $dir 'VinculosMetradoExcel.xll'
Copy-Item (Resolve-Path $Xll) $xllCopia
# excel.json junto al .xll: preferencias propias de la prueba, sin traer ventanas al frente ni mover el cursor
@{ Puerto = $Puerto; ActivarCadAlIr = $false; CursorACad = $false; ActivarExcelDesdeCad = $false; CursorAExcel = $false; AnalizarAlAbrir = $false } | ConvertTo-Json | Set-Content (Join-Path $dir 'excel.json') -Encoding UTF8
if (Get-NetTCPConnection -LocalPort $PuertoCad -State Listen -ErrorAction SilentlyContinue) { throw "El puerto $PuertoCad esta en uso. Elige otro entre 7794 y 7797 con -PuertoCad." }

$registro = Join-Path $dir 'cad.log'
$cad = Start-Job -ArgumentList $PuertoCad, $registro -ScriptBlock {
    param($puerto, $registro)
    function M($s, $calc, $usu, $com, $lon) { @{ app = 'MPF'; seccion = $s; estado = $(if ($usu) { $usu } else { $calc }); calculado = $calc; usuario = $usu; comentario = $com; pendiente = [bool]$usu; fecha = $(if ($usu) { '2026-12-24 09:00:00.123' } else { '' }); respuesta = ''; longitud = $lon; aviso = '' } }
    $dwg = 'C:\prueba\CORR-1_MTR.dwg'
    $sec = @((M '1+000.00' 'CONFORME' '' '' 10.0), (M '1+010.00' 'REVISAR' 'CONFORME' '' 11.0), (M '1+020.00' 'REVISAR' 'ERROR' '=falta el borde' 12.0), (M '1+030.00' 'ERROR' 'CONFORME' '' 15.0), (M '1+040.00' 'CONFORME' '' '' 10.0))
    $l = [Net.HttpListener]::new(); $l.Prefixes.Add("http://localhost:$puerto/"); $l.Start()
    while ($true) {
        $e = $l.GetContextAsync(); while (-not $e.Wait(200)) { }   # espera corta: con GetContext, Stop-Job tarda un par de minutos
        $c = $e.Result; $ruta = $c.Request.Url.AbsolutePath
        $t = [IO.StreamReader]::new($c.Request.InputStream, [Text.Encoding]::UTF8).ReadToEnd()
        Add-Content $registro "$ruta $t" -Encoding UTF8
        $r = switch ($ruta) {
            '/api/estado' { @{ producto = 'Simulado'; version = '24.3'; dibujo = $dwg; conector = '0.4.0'; ocupado = 0; hwnd = 0 } }
            '/api/secciones/dibujos' { @{ conector = '0.4.0'; dibujos = @(@{ dibujo = $dwg; activo = $true }) } }
            '/api/secciones' { @{ dibujo = $dwg; secciones = $sec } }
            '/api/secciones/ir' { $q = $t | ConvertFrom-Json; @{ ok = $true; dibujo = $dwg; seccion = ($sec | Where-Object { $_.seccion -eq $q.seccion }); hwnd = 0 } }
            '/api/secciones/atender' {
                if ($t -match '1\+030\.00') { @{ error = 'AutoCAD no respondio (simulado)' }; break }
                $n = 0; foreach ($p in ($t | ConvertFrom-Json).secciones) { foreach ($s in $sec) { if ($s.seccion -eq $p.seccion -and $s.fecha -eq $p.fecha) { $s.pendiente = $false; $s.respuesta = $p.respuesta; $n++ } } }
                @{ atendidas = $n; noEncontradas = @(); marcadasDespues = @() }
            }
            default { @{ error = "Ruta desconocida: $ruta" } }
        }
        if ($r.ContainsKey('error')) { $c.Response.StatusCode = 404 }
        $b = [Text.Encoding]::UTF8.GetBytes(($r | ConvertTo-Json -Depth 6 -Compress)); $c.Response.ContentType = 'application/json; charset=utf-8'
        $c.Response.OutputStream.Write($b, 0, $b.Length); $c.Response.Close()
    }
}

$script:total = 0; $script:fallos = 0
function Ok($c, $n) { $script:total++; if ($c) { Write-Host "  ok     $n" } else { $script:fallos++; Write-Host "  FALLA  $n" -ForegroundColor Red } }
function Llamar($nombre, $arg = @{}) {
    $q = @{ jsonrpc = '2.0'; id = 1; method = 'tools/call'; params = @{ name = $nombre; arguments = $arg } } | ConvertTo-Json -Depth 8
    $w = Invoke-WebRequest "http://localhost:$Puerto/mcp" -Method Post -UseBasicParsing -TimeoutSec 60 -ContentType 'application/json' -Body ([Text.Encoding]::UTF8.GetBytes($q))
    $r = ([Text.Encoding]::UTF8.GetString($w.RawContentStream.ToArray()) | ConvertFrom-Json).result
    $d = $r.content[0].text; try { $d = $d | ConvertFrom-Json } catch { }
    [pscustomobject]@{ error = [bool]$r.isError; dato = $d; texto = $r.content[0].text }
}

Add-Type -Namespace Vmx -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);'
$xl = New-Object -ComObject Excel.Application
$pidExcel = [uint32]0
[void][Vmx.Win]::GetWindowThreadProcessId([IntPtr]$xl.Hwnd, [ref]$pidExcel)
try {
    $xl.Visible = $true
    $xl.DisplayAlerts = $false
    $wb = $xl.Workbooks.Add()
    $ws = $wb.Worksheets.Item(1); $ws.Name = 'Secciones'
    $i = 0; foreach ($t in 'Corredor', 'Progresiva', 'Estado', "Longitud 210.A`n(m)", 'Distancia', "Área del tramo (m²)", 'Motivo del estado') { $i++; $ws.Cells.Item(1, $i).Value2 = $t }
    $ws.Range('A1:G1').Font.Bold = $true
    $f = 1
    foreach ($x in @('CORR-1', '1+000.00', 'CONFORME', 10), @('CORR-1', '1+010.00', 'REVISAR', 11), @('CORR-1', '1+020.00', 'REVISAR', 12), @('CORR-1', '1+030.00', 'ERROR', 13), @('CORR-1', '1+040.00', 'CONFORME', 10), @('CORR-15', '1+010.00', 'REVISAR', 9)) {
        $f++; for ($k = 0; $k -lt 3; $k++) { $ws.Cells.Item($f, $k + 1).Value2 = $x[$k] }
        $ws.Cells.Item($f, 4).Value2 = [double]$x[3]   # aparte: PowerShell 5.1 fija el tipo COM en la primera asignacion
        if ($f -gt 2 -and $f -lt 7) { $ws.Cells.Item($f, 5).Value2 = 10; $ws.Cells.Item($f, 6).Formula = "=(D$($f-1)+D$f)/2*E$f" }
    }
    $libro = Join-Path $dir 'reporte.xlsx'
    $wb.SaveAs($libro, 51)
    if (-not $xl.RegisterXLL($xllCopia)) { throw 'Excel no cargo el complemento.' }
    for ($i = 0; $i -lt 40; $i++) { try { $null = Invoke-WebRequest "http://localhost:$Puerto/mcp" -Method Post -UseBasicParsing -TimeoutSec 2 -ContentType 'application/json' -Body '{"jsonrpc":"2.0","id":1,"method":"ping"}'; break } catch { Start-Sleep -Milliseconds 250 } }

    $p = Llamar 'vmt_secciones_cambios'
    if ($p.error) { throw $p.texto }
    $c = @($p.dato.cambios)
    Ok ($p.dato.secciones -eq 6 -and $c.Count -eq 3) 'tres cambios, los del corredor del dibujo'
    Ok ($c[0].tipo -eq 'Pasar' -and $c[1].tipo -eq 'Leer comentario' -and $c[2].tipo -eq 'Volver a medir') 'que hacer con cada uno'
    Ok ($p.dato.areaPorEstado.CONFORME.antes -eq 115 -and $p.dato.areaPorEstado.CONFORME.despues -eq 220) 'area por estado antes y despues'
    Ok (@($p.dato.corredoresSinDibujo) -contains 'CORR-15') 'CORR-15 no toma el dibujo de CORR-1'

    $lista = @(@{ corredor = 'CORR-1'; seccion = '1+010.00'; fecha = $c[0].fecha }, @{ corredor = 'CORR-1'; seccion = '1+020.00'; fecha = $c[1].fecha; atendida = $false }, @{ corredor = 'CORR-1'; seccion = '1+030.00'; fecha = 'otra' })
    Ok ((Llamar 'vmt_secciones_aplicar' @{ secciones = $lista }).error) 'sin confirmado no escribe'
    Ok ($ws.Range('C3').Value2 -eq 'REVISAR' -and $null -eq $ws.Range('H1').Value2) 'la hoja sigue igual'
    $a = Llamar 'vmt_secciones_aplicar' @{ confirmado = $true; secciones = $lista }
    if ($a.error) { throw $a.texto }
    Write-Host "  $($a.dato.resultado)"
    Ok ($ws.Range('C3').Value2 -eq 'CONFORME' -and $ws.Range('C4').Value2 -eq 'ERROR' -and $ws.Range('C5').Value2 -eq 'ERROR' -and $ws.Range('C7').Value2 -eq 'REVISAR') 'estados en su fila'
    Ok (@($a.dato.noPasadas).Count -eq 1) 'una marca con otra fecha no se pasa'
    Ok ($ws.Range('H1').Value2 -eq 'Estado calculado' -and $ws.Range('K1').Value2 -eq 'Atendido' -and $ws.Range('H1').Font.Bold) 'columnas nuevas al final'
    Ok ($ws.Range('H3').Value2 -eq 'REVISAR' -and $ws.Range('I4').Value2 -eq '=falta el borde' -and -not $ws.Range('I4').HasFormula) 'comentario como texto, no como formula'
    Ok ($ws.Range('J3').Text -eq '2026-12-24 09:00' -and "$($ws.Range('K3').Value2)" -like 'S*' -and $ws.Range('K4').Value2 -eq 'Por atender') 'fecha y atendido'
    Ok ($ws.Range('F3').Formula -eq '=(D2+D3)/2*E3' -and $ws.Range('D3').Value2 -eq 11) 'longitudes y formulas intactas'
    $copias = @(Get-ChildItem (Join-Path $dir '_RESPALDO_antes_vinculos_*') -Filter *.xlsx -Recurse)
    Ok ($copias.Count -eq 1 -and $copias[0].Length -gt 0) 'respaldo del libro'

    $p = Llamar 'vmt_secciones_cambios'; $c = @($p.dato.cambios)
    Ok ($c.Count -eq 2 -and $c[0].seccion -eq '1+020.00' -and $c[1].seccion -eq '1+030.00') 'la atendida ya no sale'
    $av = @($p.dato.avance) | Where-Object { $_.corredor -eq 'CORR-1' }
    Ok ($av.porRevisar -eq 3 -and $av.revisadas -eq 1 -and $av.porAtender -eq 1) 'avance del corredor'

    $a = Llamar 'vmt_secciones_aplicar' @{ confirmado = $true; secciones = @(@{ corredor = 'CORR-1'; seccion = '1+030.00'; fecha = $c[1].fecha }) }
    Ok ($ws.Range('C5').Value2 -eq 'CONFORME' -and $ws.Range('K5').Value2 -eq 'Por atender' -and "$($a.dato.resultado)" -match 'siguen pendientes') 'si AutoCAD no la registra, el Excel no dice atendida'

    $r = Llamar 'vmt_desde_cad' @{ accion = 'seccion'; dibujo = 'C:\prueba\CORR-1_MTR.dwg'; app = 'MPF'; seccion = '1+030.00' }
    Start-Sleep 1
    Ok (-not $r.error -and $xl.ActiveCell.Row -eq 5) 'de AutoCAD a la fila'
    Ok ((Llamar 'vmt_desde_cad' @{ accion = 'seccion'; dibujo = 'C:\prueba\CORR-1_MTR.dwg'; seccion = '9+000.00' }).error) 'seccion sin fila: avisa'
    $r = Llamar 'vmt_secciones_ir' @{ corredor = 'CORR-1'; seccion = '1+020' }
    Ok (-not $r.error -and $xl.ActiveCell.Row -eq 4 -and ((Get-Content $registro -Encoding UTF8) -match '/api/secciones/ir .*1\+020\.00|/api/secciones/ir .*1\\u002B020\.00')) 'de la fila a AutoCAD'
    $r = Llamar 'vmt_secciones_ir' @{ corredor = 'CORR-15'; seccion = '1+010.00' }
    Ok ("$($r.texto)" -match 'no est. abierto') 'dibujo sin abrir: lo dice, no va a otro'
}
finally {
    try { foreach ($w in @($xl.Workbooks)) { $w.Close($false) }; $xl.Quit() } catch { }
    # un Excel abierto por automatizacion queda vivo con el complemento cargado (abierto por el usuario, no): se detiene solo el de esta prueba
    if ($pidExcel) { try { Wait-Process -Id $pidExcel -Timeout 5 -ErrorAction Stop } catch { Stop-Process -Id $pidExcel -Force -ErrorAction SilentlyContinue } }
    Stop-Job $cad; Remove-Job $cad -Force
}
Write-Host "$($script:total - $script:fallos)/$($script:total) pruebas correctas · $dir"
exit $script:fallos
