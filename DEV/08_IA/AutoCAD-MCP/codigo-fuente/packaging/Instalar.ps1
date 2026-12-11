# Instalador de AutoCAD MCP (plugin .NET + puente para Claude Desktop)
# Uso: doble clic en Instalar.bat (pide permisos de administrador).
param(
    [string]$ClaudeConfigDir = "",
    [switch]$SinClaudeDesktop
)
$ErrorActionPreference = 'Stop'

if (-not $ClaudeConfigDir) { $ClaudeConfigDir = Join-Path $env:APPDATA 'Claude' }

# --- Elevar a administrador (la carpeta de plugins de confianza esta en Program Files)
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $argList = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -ClaudeConfigDir `"$ClaudeConfigDir`""
    if ($SinClaudeDesktop) { $argList += ' -SinClaudeDesktop' }
    Start-Process powershell.exe -Verb RunAs -ArgumentList $argList
    exit
}

function Paso($t) { Write-Host "`n>> $t" -ForegroundColor Cyan }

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

    # --- 2. Registrar el servidor en Claude Desktop
    if (-not $SinClaudeDesktop) {
        Paso "Configurando Claude Desktop"
        $dirs = @($ClaudeConfigDir)
        # Version de Claude Desktop instalada desde Microsoft Store (MSIX)
        Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Packages') -Directory -Filter 'Claude_*' -ErrorAction SilentlyContinue | ForEach-Object {
            $dirs += (Join-Path $_.FullName 'LocalCache\Roaming\Claude')
        }
        foreach ($dir in ($dirs | Select-Object -Unique)) {
            New-Item -ItemType Directory -Force -Path $dir | Out-Null
            $cfgPath = Join-Path $dir 'claude_desktop_config.json'
            $cfg = $null
            if (Test-Path $cfgPath) {
                Copy-Item $cfgPath "$cfgPath.bak-$(Get-Date -Format yyyyMMdd-HHmmss)"
                $raw = Get-Content -Raw -Encoding UTF8 $cfgPath
                if ($raw.Trim()) { $cfg = $raw | ConvertFrom-Json }
            }
            if (-not $cfg) { $cfg = New-Object PSObject }
            if (-not $cfg.PSObject.Properties['mcpServers']) {
                $cfg | Add-Member -NotePropertyName mcpServers -NotePropertyValue (New-Object PSObject)
            }
            # Quitar entradas anteriores (version 1.0.x usaba una sola entrada 'autocad')
            foreach ($old in @($cfg.mcpServers.PSObject.Properties | Where-Object { $_.Name -like 'autocad*' })) {
                $cfg.mcpServers.PSObject.Properties.Remove($old.Name)
            }
            # Una entrada por cada version de AutoCAD instalada, cada una con su puerto
            foreach ($v in $versiones) {
                $entry = New-Object PSObject -Property @{ command = $bridge; args = @('--url', "http://localhost:$($v.Puerto)/mcp") }
                $cfg.mcpServers | Add-Member -NotePropertyName "autocad-$($v.Anio)" -NotePropertyValue $entry -Force
            }
            $json = $cfg | ConvertTo-Json -Depth 32
            [IO.File]::WriteAllText($cfgPath, $json, (New-Object Text.UTF8Encoding $false))
            Write-Host "   $cfgPath"
        }
    }

    Paso "Listo"
    Write-Host "1. Abre AutoCAD. Al cargar un dibujo aparece: 'AutoCAD MCP listo en http://localhost:PUERTO/mcp'."
    Write-Host "   Cada version usa su puerto, asi que puedes tener varias abiertas a la vez."
    Write-Host "2. Reinicia Claude Desktop (cerrarlo tambien desde la bandeja del sistema)."
    Write-Host "   Veras una herramienta por version: autocad-2026, autocad-2027..."
    Write-Host "3. Para Claude Code, ejecuta una vez:"
    foreach ($v in $versiones) {
        Write-Host "   claude mcp add --transport http autocad-$($v.Anio) http://localhost:$($v.Puerto)/mcp" -ForegroundColor Green
    }
}
catch {
    Write-Host "`nERROR: $($_.Exception.Message)" -ForegroundColor Red
}
Read-Host "`nPulsa Intro para cerrar"
