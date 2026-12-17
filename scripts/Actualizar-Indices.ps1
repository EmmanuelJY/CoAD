<#
.SYNOPSIS
    Regenera INDEX.md y la tabla de herramientas de README.md a partir de herramientas.json.
.DESCRIPTION
    Mantiene herramientas.json como unica fuente de verdad del catalogo CoAD.
    Ejecutar despues de agregar, modificar o retirar una herramienta.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$jsonPath = Join-Path $repoRoot 'herramientas.json'
$indexPath = Join-Path $repoRoot 'INDEX.md'
$readmePath = Join-Path $repoRoot 'README.md'

if (-not (Test-Path $jsonPath)) {
    throw "No se encontro herramientas.json en $repoRoot"
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$jsonRaw = [System.IO.File]::ReadAllText($jsonPath, [System.Text.Encoding]::UTF8)
$manifest = $jsonRaw | ConvertFrom-Json

function Format-Tipo {
    param([string]$Tipo)
    switch ($Tipo) {
        'lisp'       { return 'LISP' }
        'lisp-pack'  { return 'Colección LISP' }
        'plugin-net' { return 'Plugin .NET' }
        'script'     { return 'Script LISP + PS' }
        'lisp+ps'    { return 'LISP + PS + VBA' }
        'complemento-excel' { return 'Complemento de Excel' }
        default      { return $Tipo }
    }
}

function Format-Comandos {
    param($Tool, [int]$Max = 4)
    $cmds = @($Tool.comandos)
    if ($cmds.Count -eq 0) {
        if ($Tool.id -eq 'MTR_DESPIECE') { return 'por script (`run_b.ps1`)' }
        return 'por script'
    }
    $mostrar = $cmds | Select-Object -First $Max | ForEach-Object { '`' + $_ + '`' }
    $texto = $mostrar -join ', '
    if ($cmds.Count -gt $Max) { $texto += '…' }
    return $texto
}

function Escape-MdCell {
    param([string]$Text)
    if ([string]::IsNullOrEmpty($Text)) { return '—' }
    return ($Text -replace '\|', '\|')
}

# --- 1. Construir INDEX.md ---
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# Índice de herramientas CoAD')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('Resumen generado automáticamente desde [herramientas.json](herramientas.json) mediante `scripts/Actualizar-Indices.ps1` (si no coinciden, manda el JSON). Estados: **estable** probado en AutoCAD · **beta** probado en parte · **sin-probar** · **legado** se conserva, no se mantiene.')
[void]$sb.AppendLine('')
[void]$sb.AppendLine("Actualizado: $($manifest._actualizado).")
[void]$sb.AppendLine('')

$areaProps = $manifest.areas.PSObject.Properties
foreach ($areaProp in $areaProps) {
    $areaKey = $areaProp.Name
    $areaDesc = $areaProp.Value
    $areaTitulo = $areaKey -replace '_', ' '
    $tools = @($manifest.herramientas | Where-Object { $_.area -eq $areaKey })
    if ($tools.Count -eq 0) { continue }

    [void]$sb.AppendLine("### ${areaTitulo}: ${areaDesc}")
    [void]$sb.AppendLine('')
    [void]$sb.AppendLine('| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |')
    [void]$sb.AppendLine('|---|---|---|---|---|---|---|')

    foreach ($t in $tools) {
        $ruta = ($t.ruta -replace '\\', '/')
        $tipo = Format-Tipo $t.tipo
        $ver = if ([string]::IsNullOrWhiteSpace($t.version)) { '—' } else { ($t.version -split '\s+')[0] }
        $est = if ([string]::IsNullOrWhiteSpace($t.estado)) { '—' } else { $t.estado }
        $pfx = if ([string]::IsNullOrWhiteSpace($t.prefijo)) { '—' } else { '`' + $t.prefijo + '`' }
        $cmds = Format-Comandos -Tool $t -Max 4
        $prop = Escape-MdCell $t.proposito

        [void]$sb.AppendLine("| [$($t.id)]($ruta) | $tipo | $ver | $est | $pfx | $cmds | $prop |")
    }
    [void]$sb.AppendLine('')
}

[void]$sb.AppendLine('Las versiones históricas anteriores de rutinas LISP se conservan en el tag de Git `archivo-versiones-lisp` (ver [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md)).')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Documentos generales')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| Documento | Contenido |')
[void]$sb.AppendLine('|---|---|')
[void]$sb.AppendLine('| [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md) | Guía de organización, mantenimiento y flujo de trabajo del repositorio. |')
[void]$sb.AppendLine('| [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md) | Reglas para crear y modificar herramientas. |')
[void]$sb.AppendLine('| [Documentation/PROPUESTAS_CONTEXTO.md](Documentation/PROPUESTAS_CONTEXTO.md) | Propuestas de mejora de organización y contexto. |')
[void]$sb.AppendLine('| [Documentation/metrados](Documentation/metrados) | Directivas generales y por partida para revisión y actualización de metrados. |')
[void]$sb.AppendLine('| [Documentation/normas/LeyendasGGCOD](Documentation/normas/LeyendasGGCOD) | Convención de leyendas geológicas GGCOD. |')
[void]$sb.AppendLine('| [Documentation/normas/NomenclaturaCapas](Documentation/normas/NomenclaturaCapas) | Norma de nomenclatura de capas (catálogo y equivalencias CSV en `DEV/01_Metrados/NomCapas`). |')
[void]$sb.AppendLine('| [Documentation/datos](Documentation/datos) | CSV de clasificación de unidades y códigos de geología. |')
[void]$sb.AppendLine('')
[void]$sb.AppendLine('## Prefijos ocupados')
[void]$sb.AppendLine('')

$prefijos = New-Object System.Collections.Generic.List[string]
foreach ($t in $manifest.herramientas) {
    if (-not [string]::IsNullOrWhiteSpace($t.prefijo)) {
        foreach ($p in ($t.prefijo -split '/')) {
            $limpio = $p.Trim()
            if ($limpio -and -not $prefijos.Contains($limpio)) {
                [void]$prefijos.Add($limpio)
            }
        }
    }
}
$prefijosFmt = ($prefijos | ForEach-Object { '`' + $_ + '`' }) -join ' '
[void]$sb.AppendLine("$prefijosFmt y los comandos de cada rutina LISP. Antes de crear un comando nuevo, buscarlo en ``herramientas.json``.")

[System.IO.File]::WriteAllText($indexPath, $sb.ToString().TrimEnd() + "`r`n", $utf8NoBom)
Write-Host "[OK] INDEX.md actualizado ($($manifest.herramientas.Count) herramientas, $($prefijos.Count) prefijos)." -ForegroundColor Green

# --- 2. Actualizar tabla en README.md si existen marcadores ---
if (Test-Path $readmePath) {
    $readmeRaw = [System.IO.File]::ReadAllText($readmePath, [System.Text.Encoding]::UTF8)
    $startMarker = '<!-- INICIO_TABLA_HERRAMIENTAS -->'
    $endMarker = '<!-- FIN_TABLA_HERRAMIENTAS -->'

    if ($readmeRaw.Contains($startMarker) -and $readmeRaw.Contains($endMarker)) {
        $tb = New-Object System.Text.StringBuilder
        [void]$tb.AppendLine($startMarker)
        [void]$tb.AppendLine('| Área | Herramienta | Comando(s) | Qué hace |')
        [void]$tb.AppendLine('|---|---|---|---|')

        foreach ($areaProp in $areaProps) {
            $areaKey = $areaProp.Name
            $tools = @($manifest.herramientas | Where-Object { $_.area -eq $areaKey })
            foreach ($t in $tools) {
                $ruta = ($t.ruta -replace '\\', '/')
                $cmds = Format-Comandos -Tool $t -Max 2
                $prop = Escape-MdCell $t.proposito
                [void]$tb.AppendLine("| $areaKey | [$($t.id)]($ruta) | $cmds | $prop |")
            }
        }
        [void]$tb.Append($endMarker)

        $pattern = '(?s)' + [regex]::Escape($startMarker) + '.*?' + [regex]::Escape($endMarker)
        $readmeNew = [regex]::Replace($readmeRaw, $pattern, $tb.ToString())
        [System.IO.File]::WriteAllText($readmePath, $readmeNew, $utf8NoBom)
        Write-Host "[OK] Tabla de herramientas actualizada en README.md." -ForegroundColor Green
    } else {
        Write-Host "[AVISO] README.md no contiene marcadores INICIO/FIN_TABLA_HERRAMIENTAS; no se modifico." -ForegroundColor Yellow
    }
}
