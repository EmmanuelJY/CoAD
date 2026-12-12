# Instalador de AutoCAD MCP 1.2.0 (plugin .NET + configuracion para Antigravity y Claude Desktop)
# Uso: doble clic en Instalar.bat (pide permisos de administrador) o ejecutar con parametros.
param(
    [string]$ClaudeConfigDir = "",
    [string]$AntigravityConfigDir = "",
    [switch]$SinClaudeDesktop,
    [switch]$SinAntigravity,
    [switch]$SoloPlugin,
    [switch]$ForzarAntigravity,
    [switch]$ForzarClaudeDesktop
)
$ErrorActionPreference = 'Stop'

if (-not $ClaudeConfigDir) { $ClaudeConfigDir = Join-Path $env:APPDATA 'Claude' }
if (-not $AntigravityConfigDir) { $AntigravityConfigDir = Join-Path $env:USERPROFILE '.gemini\config' }

# --- Elevar a administrador (la carpeta de plugins de confianza esta en Program Files)
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $argList = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -ClaudeConfigDir `"$ClaudeConfigDir`" -AntigravityConfigDir `"$AntigravityConfigDir`""
    if ($SinClaudeDesktop)    { $argList += ' -SinClaudeDesktop' }
    if ($SinAntigravity)      { $argList += ' -SinAntigravity' }
    if ($SoloPlugin)          { $argList += ' -SoloPlugin' }
    if ($ForzarAntigravity)   { $argList += ' -ForzarAntigravity' }
    if ($ForzarClaudeDesktop) { $argList += ' -ForzarClaudeDesktop' }
    Start-Process powershell.exe -Verb RunAs -ArgumentList $argList
    exit
}

function Paso($t) { Write-Host "`n>> $t" -ForegroundColor Cyan }

function Update-McpJson {
    param(
        [string]$CfgPath,
        [array]$Versiones,
        [string]$Modo,
        [string]$BridgePath = ""
    )
    $parentDir = Split-Path -Parent $CfgPath
    New-Item -ItemType Directory -Force -Path $parentDir | Out-Null

    $cfg = $null
    if (Test-Path $CfgPath) {
        Copy-Item $CfgPath "$CfgPath.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
        $raw = Get-Content -Raw -Encoding UTF8 $CfgPath
        if ($raw -and $raw.Trim()) { $cfg = $raw | ConvertFrom-Json }
    }
    if (-not $cfg) { $cfg = New-Object PSObject }
    if (-not $cfg.PSObject.Properties['mcpServers']) {
        $cfg | Add-Member -NotePropertyName mcpServers -NotePropertyValue (New-Object PSObject)
    }
    foreach ($old in @($cfg.mcpServers.PSObject.Properties | Where-Object { $_.Name -like 'autocad*' })) {
        $cfg.mcpServers.PSObject.Properties.Remove($old.Name)
    }
    foreach ($v in $Versiones) {
        if ($Modo -eq 'http') {
            $entry = New-Object PSObject -Property @{ url = "http://localhost:$($v.Puerto)/mcp" }
        } else {
            $entry = New-Object PSObject -Property @{ command = $BridgePath; args = @('--url', "http://localhost:$($v.Puerto)/mcp") }
        }
        $cfg.mcpServers | Add-Member -NotePropertyName "autocad-$($v.Anio)" -NotePropertyValue $entry -Force
    }
    $json = $cfg | ConvertTo-Json -Depth 32
    [IO.File]::WriteAllText($CfgPath, $json, (New-Object Text.UTF8Encoding $false))
    Write-Host "   $CfgPath"
}

try {
    $src = Join-Path $PSScriptRoot 'AcadMcp.bundle'
    if (-not (Test-Path $src)) { throw "No se encuentra la carpeta AcadMcp.bundle junto a este script." }

    if (Get-Process -Name acad -ErrorAction SilentlyContinue) {
        Write-Host "AutoCAD esta abierto. Cierralo para completar la instalacion." -ForegroundColor Yellow
        Read-Host "Pulsa Intro cuando lo hayas cerrado"
    }

    # --- 1. Copiar el plugin a la carpeta de confianza de AutoCAD
    Paso "Instalando el plugin en ApplicationPlugins"
    $pluginsDir = Join-Path $env:ProgramFiles 'Autodesk\ApplicationPlugins'
    $dest = Join-Path $pluginsDir 'AcadMcp.bundle'
    New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null
    if (Test-Path $dest) { Remove-Item -Recurse -Force $dest }
    Copy-Item -Recurse -Force $src $dest
    # Quitar la marca de "descargado de Internet" (si no, .NET se niega a cargar la DLL)
    Get-ChildItem -Recurse -File $dest | Unblock-File
    Write-Host "   $dest"

    $bridge = Join-Path $dest 'Contents\AcadMcpBridge.exe'

    # Versiones de AutoCAD instaladas (Civil 3D y demas verticales usan la misma carpeta) y su puerto
    $puertos = @{ 2024 = 7774; 2025 = 7775; 2026 = 7776; 2027 = 7777 }
    $versiones = @()
    foreach ($anio in 2024..2027) {
        if (Test-Path (Join-Path $env:ProgramFiles "Autodesk\AutoCAD $anio")) {
            $versiones += [pscustomobject]@{ Anio = $anio; Puerto = $puertos[$anio] }
        }
    }
    if ($versiones.Count -eq 0) { $versiones = @([pscustomobject]@{ Anio = 2027; Puerto = 7777 }) }
    Write-Host ("   Versiones detectadas: " + (($versiones | ForEach-Object { "$($_.Anio) (puerto $($_.Puerto))" }) -join ', '))

    # --- 2. Registrar el servidor en Antigravity (Streamable HTTP)
    if (-not $SoloPlugin -and -not $SinAntigravity) {
        $geminiRoot = Split-Path -Parent $AntigravityConfigDir
        if ($ForzarAntigravity -or (Test-Path $geminiRoot) -or (Test-Path $AntigravityConfigDir)) {
            Paso "Configurando Antigravity (Streamable HTTP)"
            $agyCfg = Join-Path $AntigravityConfigDir 'mcp_config.json'
            Update-McpJson -CfgPath $agyCfg -Versiones $versiones -Modo 'http'
        } else {
            Write-Host "`n[Info] No se detecto Antigravity ($geminiRoot). Usa -ForzarAntigravity si deseas crear mcp_config.json." -ForegroundColor DarkGray
        }
    }

    # --- 3. Registrar el servidor en Claude Desktop (stdio puente)
    if (-not $SoloPlugin -and -not $SinClaudeDesktop) {
        $dirs = @()
        if ($ForzarClaudeDesktop -or (Test-Path $ClaudeConfigDir)) {
            $dirs += $ClaudeConfigDir
        }
        # Version de Claude Desktop instalada desde Microsoft Store (MSIX)
        Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue | ForEach-Object {
            $dirs += (Join-Path $_.FullName 'LocalCache\Roaming\Claude')
        }
        $dirs = @($dirs | Select-Object -Unique)
        if ($dirs.Count -gt 0) {
            Paso "Configurando Claude Desktop (puente stdio)"
            foreach ($dir in $dirs) {
                $cfgPath = Join-Path $dir 'claude_desktop_config.json'
                Update-McpJson -CfgPath $cfgPath -Versiones $versiones -Modo 'stdio' -BridgePath $bridge
            }
        } else {
            Write-Host "`n[Info] No se detecto Claude Desktop. Usa -ForzarClaudeDesktop si deseas crear su configuracion." -ForegroundColor DarkGray
        }
    }

    Paso "Listo"
    Write-Host "1. Abre AutoCAD o Civil 3D. Al cargar un dibujo aparece: 'AutoCAD MCP listo en http://localhost:PUERTO/mcp'."
    Write-Host "   Cada version usa su puerto, asi que puedes tener varias abiertas a la vez."
    Write-Host "2. En Antigravity: abre 'Additional Options (...) > MCP Servers' para verificar autocad-2026 / autocad-2027."
    Write-Host "3. En Claude Desktop: reinicialo (cerrandolo tambien desde la bandeja del sistema)."
    Write-Host "4. Para Claude Code, ejecuta una vez:"
    foreach ($v in $versiones) {
        Write-Host "   claude mcp add --transport http autocad-$($v.Anio) http://localhost:$($v.Puerto)/mcp" -ForegroundColor Green
    }
    Write-Host "5. Para otros clientes MCP (Cursor, VS Code, Gemini CLI, Codex): usa la URL http://localhost:PUERTO/mcp"
}
catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
}
Read-Host "`nPulsa Intro para cerrar"
