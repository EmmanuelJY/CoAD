<#
.SYNOPSIS
    Valida la integridad, sincronizacion y privacidad del repositorio CoAD antes de hacer commit o push.
.DESCRIPTION
    Comprueba:
      1. Que herramientas.json sea JSON valido.
      2. Correspondencia 1 a 1 entre carpetas en DEV/<area>/<Herramienta> y herramientas.json.
      3. Presencia de README.md en cada herramienta.
      4. Existencia de los documentos referenciados en herramientas.json.
      5. Comandos duplicados entre herramientas activas.
      6. Sincronizacion basica de INDEX.md y README.md con herramientas.json.
      7. Ausencia de rutas o nombres privados de proyectos en archivos publicos.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$jsonPath = Join-Path $repoRoot 'herramientas.json'
$indexPath = Join-Path $repoRoot 'INDEX.md'
$readmePath = Join-Path $repoRoot 'README.md'

$errores = 0
$avisos = 0

function Write-Ok([string]$Msg)    { Write-Host "[OK]    $Msg" -ForegroundColor Green }
function Write-Warn([string]$Msg)  { $script:avisos++;  Write-Host "[AVISO] $Msg" -ForegroundColor Yellow }
function Write-Err([string]$Msg)   { $script:errores++; Write-Host "[ERROR] $Msg" -ForegroundColor Red }

Write-Host "=== Verificacion del repositorio CoAD ===" -ForegroundColor Cyan

# 1. Validar JSON
try {
    $jsonRaw = [System.IO.File]::ReadAllText($jsonPath, [System.Text.Encoding]::UTF8)
    $manifest = $jsonRaw | ConvertFrom-Json
    Write-Ok "herramientas.json es JSON valido ($($manifest.herramientas.Count) herramientas)."
} catch {
    Write-Err "herramientas.json tiene errores de sintaxis: $_"
    exit 1
}

# 2. Correspondencia disco <-> manifiesto
$areas = Get-ChildItem (Join-Path $repoRoot 'DEV') -Directory | Where-Object { $_.Name -notlike '_*' }
$diskTools = New-Object System.Collections.Generic.List[string]
foreach ($a in $areas) {
    foreach ($t in (Get-ChildItem $a.FullName -Directory)) {
        [void]$diskTools.Add("DEV/$($a.Name)/$($t.Name)")
    }
}
$jsonTools = @($manifest.herramientas | ForEach-Object { $_.ruta -replace '\\', '/' })

$faltanEnJson = @($diskTools | Where-Object { $_ -notin $jsonTools })
$faltanEnDisco = @($jsonTools | Where-Object { $_ -notin $diskTools })

foreach ($f in $faltanEnJson)  { Write-Err "En disco pero falta en herramientas.json: $f" }
foreach ($f in $faltanEnDisco) { Write-Err "En herramientas.json pero no existe en disco: $f" }
if ($faltanEnJson.Count -eq 0 -and $faltanEnDisco.Count -eq 0) {
    Write-Ok "Correspondencia 1 a 1 entre DEV/ y herramientas.json ($($diskTools.Count) herramientas)."
}

# 3. README obligatorio por herramienta
$sinReadme = @($diskTools | Where-Object { -not (Test-Path (Join-Path $repoRoot "$_\README.md")) })
foreach ($s in $sinReadme) { Write-Err "Falta README.md en: $s" }
if ($sinReadme.Count -eq 0) {
    Write-Ok "Todas las herramientas tienen README.md."
}

# 4. Documentos referenciados en herramientas.json
$docsFaltantes = 0
foreach ($t in $manifest.herramientas) {
    foreach ($d in @($t.docs)) {
        if (-not [string]::IsNullOrWhiteSpace($d)) {
            $fullDoc = Join-Path $repoRoot $d
            if (-not (Test-Path $fullDoc)) {
                Write-Err "Documento faltante en $($t.id): $d"
                $docsFaltantes++
            }
        }
    }
}
if ($docsFaltantes -eq 0) {
    Write-Ok "Todas las rutas de 'docs' en herramientas.json existen."
}

# 5. Comandos duplicados
$cmdMap = @{}
$conflictosConocidos = @('EXPIMG', 'EXPIMGCFG', '-EXPIMGCFG', 'EXPIMGMARCO', 'EXPIMGMARCOCFG', 'EXPIMGEXCEL', 'EXPIMGDIAG')
foreach ($t in $manifest.herramientas) {
    if ($t.estado -eq 'legado') { continue }
    foreach ($c in @($t.comandos)) {
        $key = $c.ToUpperInvariant()
        if ($cmdMap.ContainsKey($key)) {
            if ($key -in $conflictosConocidos) {
                Write-Warn "Conflicto conocido de comando '$key': $($cmdMap[$key]) y $($t.id) (no cargar ambos)."
            } else {
                Write-Err "Comando duplicado '$key': $($cmdMap[$key]) y $($t.id)."
            }
        } else {
            $cmdMap[$key] = $t.id
        }
    }
}
Write-Ok "Revision de comandos completada ($($cmdMap.Count) comandos unicos)."

# 6. Sincronizacion de INDEX.md y README.md
$indexRaw = [System.IO.File]::ReadAllText($indexPath, [System.Text.Encoding]::UTF8)
$readmeRaw = [System.IO.File]::ReadAllText($readmePath, [System.Text.Encoding]::UTF8)
$desfase = 0
foreach ($t in $manifest.herramientas) {
    if ($indexRaw -notmatch [regex]::Escape("[$($t.id)]")) {
        Write-Err "$($t.id) falta en INDEX.md (ejecutar scripts/Actualizar-Indices.ps1)."
        $desfase++
    }
    if ($readmeRaw -notmatch [regex]::Escape("[$($t.id)]")) {
        Write-Err "$($t.id) falta en README.md (ejecutar scripts/Actualizar-Indices.ps1)."
        $desfase++
    }
}
if ($desfase -eq 0) {
    Write-Ok "INDEX.md y README.md listan todas las herramientas del manifiesto."
}

# 7. Revision basica de privacidad para repositorio publico
$patronesPrivados = @(
    @{ Nombre = 'Proyecto privado (KITENI)'; Regex = '\bKITENI\b' },
    @{ Nombre = 'Ruta local D:\Drive';       Regex = 'D:\\Drive\\' }
)
$extensiones = @('*.md', '*.json', '*.ps1', '*.lsp', '*.cs')
$archivos = Get-ChildItem $repoRoot -Recurse -File -Include $extensiones | Where-Object {
    $_.FullName -notmatch '\\(\.git|bin|obj|build|\.vs)\\' -and
    $_.Name -ne 'Verificar-Repo.ps1'
}

$hallazgosPrivados = 0
foreach ($archivo in $archivos) {
    $contenido = [System.IO.File]::ReadAllText($archivo.FullName, [System.Text.Encoding]::UTF8)
    foreach ($p in $patronesPrivados) {
        if ($contenido -match $p.Regex) {
            $rel = $archivo.FullName.Substring($repoRoot.Length + 1)
            Write-Err "Posible dato privado ($($p.Nombre)) en: $rel"
            $hallazgosPrivados++
        }
    }
}
if ($hallazgosPrivados -eq 0) {
    Write-Ok "Sin rutas ni nombres privados detectados en archivos revisados."
}

Write-Host ''
if ($errores -gt 0) {
    Write-Host "Resultado: FALLO ($errores errores, $avisos avisos)." -ForegroundColor Red
    exit 1
} else {
    Write-Host "Resultado: CORRECTO (0 errores, $avisos avisos)." -ForegroundColor Green
    exit 0
}
