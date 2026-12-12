# Desinstalador de AutoCAD MCP 1.2.0
param(
    [string]$ClaudeConfigDir = "",
    [string]$AntigravityConfigDir = ""
)
$ErrorActionPreference = 'Stop'

if (-not $ClaudeConfigDir) { $ClaudeConfigDir = Join-Path $env:APPDATA 'Claude' }
if (-not $AntigravityConfigDir) { $AntigravityConfigDir = Join-Path $env:USERPROFILE '.gemini\config' }

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -ClaudeConfigDir `"$ClaudeConfigDir`" -AntigravityConfigDir `"$AntigravityConfigDir`""
    exit
}

function Remove-AutocadFromMcpJson {
    param([string]$CfgPath)
    if (-not (Test-Path $CfgPath)) { return }
    $raw = Get-Content -Raw -Encoding UTF8 $CfgPath
    if (-not $raw -or -not $raw.Trim()) { return }
    $cfg = $raw | ConvertFrom-Json
    $entradas = @()
    if ($cfg.mcpServers) { $entradas = @($cfg.mcpServers.PSObject.Properties | Where-Object { $_.Name -like 'autocad*' }) }
    if ($entradas.Count -gt 0) {
        Copy-Item $CfgPath "$CfgPath.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
        foreach ($e in $entradas) { $cfg.mcpServers.PSObject.Properties.Remove($e.Name) }
        [IO.File]::WriteAllText($CfgPath, ($cfg | ConvertTo-Json -Depth 32), (New-Object Text.UTF8Encoding $false))
        Write-Host "Quitado de $CfgPath"
    }
}

try {
    $dest = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins\AcadMcp.bundle'
    if (Test-Path $dest) { Remove-Item -Recurse -Force $dest; Write-Host "Plugin eliminado: $dest" }

    # Antigravity
    Remove-AutocadFromMcpJson -CfgPath (Join-Path $AntigravityConfigDir 'mcp_config.json')

    # Claude Desktop (clasico y Microsoft Store MSIX)
    $dirs = @($ClaudeConfigDir)
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue | ForEach-Object {
        $dirs += (Join-Path $_.FullName 'LocalCache\Roaming\Claude')
    }
    foreach ($dir in ($dirs | Select-Object -Unique)) {
        Remove-AutocadFromMcpJson -CfgPath (Join-Path $dir 'claude_desktop_config.json')
    }

    Write-Host "Para Claude Code: claude mcp remove autocad-2027 (y las demas versiones que hayas agregado)"
}
catch { Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "Pulsa Intro para cerrar"
