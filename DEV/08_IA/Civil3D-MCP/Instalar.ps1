# Instala Civil3D-MCP 1.0.0 para el usuario actual (sin administrador) y registra el servidor en Claude Desktop y Antigravity
param(
    [switch]$SoloPlugin,
    [switch]$SinPausa,
    [string]$ClaudeConfigDir = (Join-Path $env:APPDATA 'Claude'),
    [string]$AntigravityConfigDir = (Join-Path $env:USERPROFILE '.gemini\config')
)
$ErrorActionPreference = 'Stop'
$codigo = 0

function Set-McpEntry([string]$Path, [array]$Versiones, [string]$Puente) {
    $cfg = $null
    if (Test-Path $Path) {
        $raw = Get-Content -Raw -Encoding UTF8 $Path
        if ($raw -and $raw.Trim()) { $cfg = $raw | ConvertFrom-Json }
        Copy-Item $Path "$Path.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
    }
    if (-not $cfg) { $cfg = New-Object PSObject }
    if (-not $cfg.PSObject.Properties['mcpServers']) { $cfg | Add-Member -NotePropertyName mcpServers -NotePropertyValue (New-Object PSObject) }
    foreach ($v in $Versiones) {
        $url = "http://localhost:$($v.Puerto)/mcp"
        if ($Puente) { $e = [pscustomobject]@{ command = $Puente; args = @('--url', $url) } } else { $e = [pscustomobject]@{ url = $url } }
        $cfg.mcpServers | Add-Member -NotePropertyName "civil3d-$($v.Anio)" -NotePropertyValue $e -Force
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path) | Out-Null
    [IO.File]::WriteAllText($Path, ($cfg | ConvertTo-Json -Depth 32), (New-Object Text.UTF8Encoding $false))
    Write-Host "   Registrado en $Path"
}

try {
    $src = Join-Path $PSScriptRoot 'Civil3DMcp.bundle'
    if (-not (Test-Path (Join-Path $src 'PackageContents.xml'))) { throw 'Falta Civil3DMcp.bundle. Ejecuta antes Compilar.ps1.' }
    $dst = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\Civil3DMcp.bundle'

    if (Test-Path $dst) {
        try { Remove-Item -Recurse -Force $dst }
        catch { throw 'No se pudo reemplazar la version anterior. Cierra Civil 3D y los programas que usen el puente (Claude Desktop) y repite.' }
    }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
    Copy-Item -Recurse $src $dst
    Get-ChildItem -Recurse -File $dst | Unblock-File
    Write-Host ">> Plugin instalado en $dst" -ForegroundColor Cyan

    # Solo las versiones que tienen Civil 3D (carpeta C3D dentro de AutoCAD)
    $versiones = @(@{ Anio = 2026; Puerto = 7786 }, @{ Anio = 2027; Puerto = 7787 } |
        Where-Object { Test-Path (Join-Path $env:ProgramFiles "Autodesk\AutoCAD $($_.Anio)\C3D") } | ForEach-Object { [pscustomobject]$_ })
    if ($versiones.Count -eq 0) { Write-Host '   No se encontro Civil 3D 2026 ni 2027 en Archivos de programa.' -ForegroundColor Yellow }

    if (-not $SoloPlugin -and $versiones.Count -gt 0) {
        $puente = Join-Path $dst 'Contents\Civil3DMcpBridge.exe'
        if (Test-Path $puente) {
            $dirs = @()
            if (Test-Path $ClaudeConfigDir) { $dirs += $ClaudeConfigDir }
            Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue |
                ForEach-Object { $dirs += (Join-Path $_.FullName 'LocalCache\Roaming\Claude') }
            foreach ($d in ($dirs | Select-Object -Unique)) { Set-McpEntry (Join-Path $d 'claude_desktop_config.json') $versiones $puente }
        }
        if (Test-Path (Split-Path -Parent $AntigravityConfigDir)) { Set-McpEntry (Join-Path $AntigravityConfigDir 'mcp_config.json') $versiones '' }
    }

    Write-Host "`nListo. Abre Civil 3D (o cierralo y vuelve a abrirlo). Para Claude Code ejecuta una vez:"
    foreach ($v in $versiones) { Write-Host "   claude mcp add --transport http civil3d-$($v.Anio) http://localhost:$($v.Puerto)/mcp" -ForegroundColor Green }
}
catch { Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red; $codigo = 1 }
if (-not $SinPausa) { Read-Host "`nPulsa Intro para cerrar" }
exit $codigo
