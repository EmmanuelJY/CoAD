# Quita Civil3D-MCP y sus entradas civil3d-* de Claude Desktop y Antigravity
param(
    [switch]$SoloPlugin,
    [switch]$SinPausa,
    [string]$ClaudeConfigDir = (Join-Path $env:APPDATA 'Claude'),
    [string]$AntigravityConfigDir = (Join-Path $env:USERPROFILE '.gemini\config')
)
$ErrorActionPreference = 'Stop'
$codigo = 0
try {
    $dst = Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins\Civil3DMcp.bundle'
    if (Test-Path $dst) { Remove-Item -Recurse -Force $dst; Write-Host "Plugin eliminado: $dst" }
    if (-not $SoloPlugin) {
        $files = @((Join-Path $ClaudeConfigDir 'claude_desktop_config.json'), (Join-Path $AntigravityConfigDir 'mcp_config.json'))
        Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue |
            ForEach-Object { $files += (Join-Path $_.FullName 'LocalCache\Roaming\Claude\claude_desktop_config.json') }
        foreach ($f in ($files | Select-Object -Unique)) {
            if (-not (Test-Path $f)) { continue }
            $cfg = Get-Content -Raw -Encoding UTF8 $f | ConvertFrom-Json
            if (-not $cfg -or -not $cfg.mcpServers) { continue }
            $mias = @('civil3d-2026', 'civil3d-2027' | Where-Object { $cfg.mcpServers.PSObject.Properties[$_] })
            if ($mias.Count -eq 0) { continue }
            Copy-Item $f "$f.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
            foreach ($m in $mias) { $cfg.mcpServers.PSObject.Properties.Remove($m) }
            [IO.File]::WriteAllText($f, ($cfg | ConvertTo-Json -Depth 32), (New-Object Text.UTF8Encoding $false))
            Write-Host "Quitado de $f"
        }
        Write-Host 'En Claude Code: claude mcp remove civil3d-2026'
    }
}
catch { Write-Host "ERROR: $($_.Exception.Message). Cierra Civil 3D y repite." -ForegroundColor Red; $codigo = 1 }
if (-not $SinPausa) { Read-Host 'Pulsa Intro para cerrar' }
exit $codigo
