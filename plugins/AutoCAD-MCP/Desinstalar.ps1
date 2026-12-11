# Desinstalador de AutoCAD MCP
param([string]$ClaudeConfigDir = "")
$ErrorActionPreference = 'Stop'
if (-not $ClaudeConfigDir) { $ClaudeConfigDir = Join-Path $env:APPDATA 'Claude' }

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -ClaudeConfigDir `"$ClaudeConfigDir`""
    exit
}
try {
    $dest = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins\AcadMcp.bundle'
    if (Test-Path $dest) { Remove-Item -Recurse -Force $dest; Write-Host "Plugin eliminado: $dest" }

    $dirs = @($ClaudeConfigDir)
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue | ForEach-Object {
        $dirs += (Join-Path $_.FullName 'LocalCache\Roaming\Claude')
    }
    foreach ($dir in ($dirs | Select-Object -Unique)) {
        $cfgPath = Join-Path $dir 'claude_desktop_config.json'
        if (-not (Test-Path $cfgPath)) { continue }
        $cfg = Get-Content -Raw -Encoding UTF8 $cfgPath | ConvertFrom-Json
        $entradas = @()
        if ($cfg.mcpServers) { $entradas = @($cfg.mcpServers.PSObject.Properties | Where-Object { $_.Name -like 'autocad*' }) }
        if ($entradas.Count -gt 0) {
            Copy-Item $cfgPath "$cfgPath.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
            foreach ($e in $entradas) { $cfg.mcpServers.PSObject.Properties.Remove($e.Name) }
            [IO.File]::WriteAllText($cfgPath, ($cfg | ConvertTo-Json -Depth 32), (New-Object Text.UTF8Encoding $false))
            Write-Host "Quitado de $cfgPath"
        }
    }
    Write-Host "Para Claude Code: claude mcp remove autocad-2027 (y las demas versiones que hayas agregado)"
}
catch { Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red }
Read-Host "Pulsa Intro para cerrar"
