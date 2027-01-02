# Prueba de los estados de celda (MLINK 0.8.0) sin AutoCAD: crea un libro de metrado ficticio en una carpeta temporal con grupos de
# revisión guardados a la antigua (Revisar, Alerta, Directo y un comentario), abre su propio Excel con el complemento y comprueba:
# el paso a los estados nuevos, el comentario convertido en nota, el color en Excel, Observada → Corregida al cambiar el valor,
# Aprobada → Por verificar al cambiar el valor, el estado único de una celda en dos grupos, que el sistema de reglas ya no se ofrece
# y que una partida con el código repetido lleva su propio avance (0.8.6).
#   .\Probar-Revision.ps1 -Xll ..\dist\VinculosMetradoExcel.xll            (-Mantener deja Excel abierto para mirar las ventanas)
param([Parameter(Mandatory)][string]$Xll, [int]$Puerto = 7893, [switch]$Mantener)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:TEMP ('vmx_revision_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
New-Item -ItemType Directory -Path $dir | Out-Null
$xllCopia = Join-Path $dir 'VinculosMetradoExcel.xll'
Copy-Item (Resolve-Path $Xll) $xllCopia
@{ Puerto = $Puerto; ActivarCadAlIr = $false; CursorACad = $false; ActivarExcelDesdeCad = $false; CursorAExcel = $false; AnalizarAlAbrir = $true } | ConvertTo-Json | Set-Content (Join-Path $dir 'excel.json') -Encoding UTF8

$script:total = 0; $script:fallos = 0
function Ok($c, $n) { $script:total++; if ($c) { Write-Host "  ok     $n" } else { $script:fallos++; Write-Host "  FALLA  $n" } }
function Llamar($nombre, $arg = @{}) {
    $q = @{ jsonrpc = '2.0'; id = 1; method = 'tools/call'; params = @{ name = $nombre; arguments = $arg } } | ConvertTo-Json -Depth 8
    $w = Invoke-WebRequest "http://localhost:$Puerto/mcp" -Method Post -UseBasicParsing -TimeoutSec 60 -ContentType 'application/json' -Body ([Text.Encoding]::UTF8.GetBytes($q))
    $r = [Text.Encoding]::UTF8.GetString($w.RawContentStream.ToArray()) | ConvertFrom-Json
    if ($r.result.isError) { return 'ERROR: ' + $r.result.content[0].text }
    $r.result.content[0].text
}
function Celdas($grupo) { ((Llamar 'vmt_revision_grupos' @{ grupo = $grupo; conItems = $true }) | ConvertFrom-Json)[0].items }
function Celda($grupo, $ref) { Celdas $grupo | Where-Object { $_.Etiqueta -eq $ref } | Select-Object -First 1 }
$H = 'M. PRUEBA'
$AMARILLO = 10284031; $ROJO = 13551615; $AZUL = 16247773; $VERDE = 14348258; $LILA = 16111588; $NARANJA = 11389944

Add-Type -Namespace Vmx -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);'
$xl = New-Object -ComObject Excel.Application
$pidExcel = [uint32]0
[void][Vmx.Win]::GetWindowThreadProcessId([IntPtr]$xl.Hwnd, [ref]$pidExcel)
try {
    $xl.Visible = $true
    $xl.DisplayAlerts = $false

    # ---- libro ficticio: dos partidas con encabezados, unidades y TOTAL
    $wb = $xl.Workbooks.Add()
    $ws = $wb.Worksheets.Item(1); $ws.Name = $H
    $ws.Cells.Item(1, 1).Value2 = 'METRADO DE PRUEBA (datos ficticios)'
    $fila = 3
    # la tercera repite el código 501.A (otra estructura): lleva su propio avance (filas 23 a 25)
    foreach ($p in @(@('501.A', 'CONCRETO EN ZAPATAS', 4), @('501.B', 'CONCRETO EN MUROS', 3), @('501.A', 'CONCRETO EN ZAPATAS', 3))) {
        $ws.Cells.Item($fila, 1).Value2 = $p[0]; $ws.Cells.Item($fila, 2).Value2 = $p[1]
        $e = $fila + 1
        $i = 1; foreach ($t in 'ELEMENTO', 'N° VECES', 'LONGITUD', 'ANCHO', 'ALTO', 'PARCIAL') { $ws.Cells.Item($e, $i).Value2 = $t; $i++ }
        $i = 2; foreach ($t in 'und', 'm', 'm', 'm', 'm3') { $ws.Cells.Item($e + 1, $i).Value2 = $t; $i++ }
        for ($k = 0; $k -lt $p[2]; $k++) {
            $r = $e + 2 + $k
            $ws.Cells.Item($r, 1).Value2 = "Elemento $($k + 1)"
            $ws.Cells.Item($r, 2).Value2 = [double](1 + $k); $ws.Cells.Item($r, 3).Value2 = [double](2.5 + $k); $ws.Cells.Item($r, 4).Value2 = 1.2; $ws.Cells.Item($r, 5).Value2 = 0.6
            $ws.Cells.Item($r, 6).Formula = "=B$r*C$r*D$r*E$r"
        }
        $t = $e + 2 + $p[2]
        $ws.Cells.Item($t, 1).Value2 = 'TOTAL'; $ws.Cells.Item($t, 6).Formula = "=SUM(F$($e + 2):F$($t - 1))"
        $fila = $t + 2
    }
    # 501.A: filas 6 a 9 · 501.B: filas 15 a 17. Colores de la paleta antigua en C6 (Revisar), D6 (Alerta) y E6 (Directo)
    $ws.Range('C6').Interior.Color = $AMARILLO; $ws.Range('D6').Interior.Color = $ROJO; $ws.Range('E6').Interior.Color = $AZUL
    function It($ref, $col, $val, $est, $com, $fecha) { [ordered]@{ Id = "$H!$ref"; Etiqueta = $ref; Partida = '501.A'; Columna = $col; ValorTexto = $val; Estado = $est; EstadoInicial = $est; Comentario = $com; Autor = 'usuario'; Fecha = $fecha } }
    $datos = [ordered]@{
        Version = 1
        GruposRevision = @(
            [ordered]@{ Id = 'g501a'; Nombre = '501.A'; Partida = '501.A'; Hoja = $H; Items = @(
                (It 'C6' 'LONGITUD' '2.5' 'Revisar' 'Falta la cota en el plano' '2026-12-01T10:00:00'),
                (It 'D6' 'ANCHO' '1.2' 'Alerta' '' '2026-12-01T10:05:00'),
                (It 'E6' 'ALTO' '0.6' 'Directo' '' '2026-12-01T10:06:00'),
                (It 'C7' 'LONGITUD' '3.5' '' '' $null),
                (It 'C8' 'LONGITUD' '4.5' '' '' $null)) },
            [ordered]@{ Id = 'gtodo'; Nombre = 'Todo'; Partida = ''; Hoja = $H; Items = @(
                (It 'C7' 'LONGITUD' '3.5' 'Aprobada' '' '2026-12-02T09:00:00')) }
        )
    }
    $json = $datos | ConvertTo-Json -Depth 8 -Compress
    [void]$wb.CustomXMLParts.Add('<vmt xmlns="urn:coad:vinculosmetrado:1" version="1">' + [Security.SecurityElement]::Escape($json) + '</vmt>')
    $libro = Join-Path $dir 'prueba_revision.xlsx'
    $wb.SaveAs($libro, 51); $wb.Close($false)

    if (-not $xl.RegisterXLL($xllCopia)) { throw 'No cargó el complemento.' }
    $wb = $xl.Workbooks.Open($libro, 0); $ws = $wb.Worksheets.Item($H); $ws.Activate()
    [void]$xl.Run('VMX.PANEL'); Start-Sleep 5

    # ---- migración al abrir
    $c6 = Celda '501.A' 'C6'; $d6 = Celda '501.A' 'D6'; $e6 = Celda '501.A' 'E6'
    Ok ($c6.estado -eq 'Observada') "Revisar pasa a Observada ($($c6.estado))"
    Ok ($d6.estado -eq 'Observada (error)') "Alerta pasa a Observada (error) ($($d6.estado))"
    Ok ($e6.estado -in 'Por verificar', 'Pendiente' -and -not $e6.sustento) "Directo deja de ser estado y no queda como sustento ($($e6.estado))"
    Ok ($c6.ultimaNota -eq 'Falta la cota en el plano') "el comentario pasa a ser una nota ($($c6.ultimaNota))"
    $c7a = Celda '501.A' 'C7'; $c7t = Celda 'Todo' 'C7'
    Ok ($c7a.estado -eq 'Aprobada' -and $c7t.estado -eq 'Aprobada') "una celda en dos grupos tiene un solo estado, el más reciente ($($c7a.estado) / $($c7t.estado))"
    Ok ((Llamar 'vmt_proponer' @{}) -like 'ERROR*') 'el sistema de reglas ya no se ofrece (vmt_proponer)'

    # ---- la ventana de revisión lee los valores y vuelve a pintar
    [void]$xl.Run('VMX.REVISION'); Start-Sleep 6
    Ok ($ws.Range('E6').Interior.Color -eq $LILA) "el azul antiguo de Directo se quita y queda en lila, Por verificar ($($ws.Range('E6').Interior.Color))"
    Ok ($ws.Range('C6').Interior.Color -eq $AMARILLO -and $ws.Range('D6').Interior.Color -eq $ROJO) 'Observada queda en amarillo y el error en rojo'

    # ---- marcar y cambiar valores
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('C8'); estado = 'Observada'; nota = "Longitud dudosa`nEl plano dice 4.40"; }
    Ok ($r -like '1 celda*') "marcar Observada con nota ($r)"
    $c8 = Celda '501.A' 'C8'
    Ok ($c8.estado -eq 'Observada' -and $c8.ultimaNota -eq 'Longitud dudosa' -and $ws.Range('C8').Interior.Color -eq $AMARILLO) "Observada con su nota y en amarillo ($($c8.estado) · $($c8.ultimaNota))"
    $ws.Range('C8').Value2 = 4.4
    $ws.Range('C7').Value2 = 3.6
    [void]$xl.Run('VMX.REVISION'); Start-Sleep 5     # al volver a la ventana se releen los valores
    $c8 = Celda '501.A' 'C8'; $c7 = Celda 'Todo' 'C7'
    Ok ($c8.estado -eq 'Corregida' -and $ws.Range('C8').Interior.Color -eq $AZUL) "al cambiar el valor, la observada pasa a Corregida en azul ($($c8.estado))"
    Ok ($c7.estado -eq 'Por verificar' -and $ws.Range('C7').Interior.Color -eq $LILA) "al cambiar el valor, la aprobada vuelve a Por verificar en lila ($($c7.estado))"
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('C8'); estado = 'Aprobada' }
    Ok ((Celda 'Todo' 'C8') -eq $null -and (Celda '501.A' 'C8').estado -eq 'Aprobada' -and $ws.Range('C8').Interior.Color -eq $VERDE) 'aprobar la corregida la deja en verde'
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('D6'); estado = 'Quitar' }
    Ok ((Celda '501.A' 'D6').estado -in 'Por verificar', 'Pendiente' -and $ws.Range('D6').Interior.Color -in $LILA, $NARANJA) 'volver a Por verificar la pinta de lila'
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('E7'); estado = 'Corregida' }
    Ok ((Celda '501.A' 'E7').estado -eq 'Corregida' -and $ws.Range('E7').Interior.Color -eq $AZUL) 'Corregida también se marca a mano'
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('E8'); estado = 'Error' }
    $e8 = Celda '501.A' 'E8'
    Ok ($e8.estado -eq 'Observada (error)' -and -not $e8.ultimaNota) "una observada no necesita nota ($($e8.estado) · $($e8.ultimaNota) · $r)"

    # ---- partida repetida: cada aparición de 501.A cuenta solo las celdas de su rango, aunque el grupo 501.A reúna las dos
    $r = Llamar 'vmt_revision_marcar' @{ grupo = '501.A'; celdas = @('C23', 'C24'); estado = 'Aprobada' }
    $ps = @(@((Llamar 'vmt_partidas') | ConvertFrom-Json) | ForEach-Object { $_ } | Where-Object { $_.codigo -eq '501.A' })
    Ok ($ps.Count -eq 2 -and $ps[0].etiqueta -eq '501.A (1)' -and $ps[1].etiqueta -eq '501.A (2)') "el código repetido sale dos veces, numerado ($($ps.etiqueta -join ', '))"
    Ok ($ps[1].revision.celdas -eq 2 -and $ps[1].revision.aprobada -eq 2 -and $ps[0].revision.celdas -ge 5 -and $ps[0].revision.aprobada -lt $ps[0].revision.celdas) "cada 501.A cuenta sus propias celdas ($($ps[0].revision.celdas) y $($ps[1].revision.celdas))"
    Ok ($ps[1].avance -eq 'Completa' -and $ps[0].avance -ne 'Completa') "la segunda 501.A queda Completa sola ($($ps[0].avance) / $($ps[1].avance))"
    Ok ((Celdas '501.A').Count -ge 7) 'el grupo 501.A sigue reuniendo las celdas de las dos'

    # ---- se guarda en el libro
    $wb.Save()
    $xml = ''; foreach ($p in $wb.CustomXMLParts) { if ($p.XML -match 'vinculosmetrado:1') { $xml += $p.XML } }
    Ok ($xml -match '"Esquema":3' -and $xml -notmatch '"Esquema":[012][,}]' -and $xml -notmatch '"Comentario":"Falta' -and $xml -match 'Longitud dudosa') 'el libro guarda los estados nuevos y las notas, sin comentarios'
    if ($Mantener) { Write-Host "Excel queda abierto con $libro"; $xl = $null; $pidExcel = 0 }
}
finally {
    if ($xl) {
        try { foreach ($w in @($xl.Workbooks)) { $w.Close($false) }; $xl.Quit() } catch { }
        if ($pidExcel) { try { Wait-Process -Id $pidExcel -Timeout 5 -ErrorAction Stop } catch { Stop-Process -Id $pidExcel -Force -ErrorAction SilentlyContinue } }
    }
}
Write-Host "$($script:total - $script:fallos)/$($script:total) pruebas correctas · $dir"
exit $script:fallos
