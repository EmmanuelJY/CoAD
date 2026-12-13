# AutoCAD MCP: servidor .NET para conectar AutoCAD con agentes de IA

Este servidor **Model Context Protocol (MCP)** vive **dentro de AutoCAD** como plugin .NET. Permite que cualquier agente o cliente compatible con MCP (**Antigravity**, **Claude Code**, **Claude Desktop**, **Cursor**, **VS Code**, **Gemini CLI**, **Codex**, etc.) lea y modifique el dibujo abierto directamente con la API de AutoCAD —sin pasar por COM ni scripts externos— y ejecute tus rutinas LISP.

```text
Agentes con Streamable HTTP (Antigravity, Claude Code, Cursor, VS Code, etc.)
  ───────────────────── HTTP localhost:7777/mcp ─────────────────────► AcadMcp.dll (dentro de AutoCAD)

Agentes que usan stdio (Claude Desktop, clientes stdio)
  ──stdio──► AcadMcpBridge.exe ──HTTP localhost:7777/mcp─────────────► AcadMcp.dll (dentro de AutoCAD)
```

- **Protocolo:** MCP **Streamable HTTP** sin estado (JSON-RPC sobre HTTP en `/mcp`), compatible con las versiones de especificación `2025-11-25`, `2025-06-18`, `2025-03-26` y `2024-11-05`.
- **Puente stdio opcional:** incluye `AcadMcpBridge.exe` (ejecutable autónomo sin dependencias externas) para clientes que solo admiten transporte `stdio`.
- **Endpoint de estado:** `GET http://localhost:<puerto>/health` devuelve la versión del plugin y del producto de Autodesk que está respondiendo.

---

## Requisitos

- Windows de 64 bits.
- **AutoCAD 2024, 2025, 2026 o 2027**, o un vertical basado en AutoCAD (**Civil 3D**, Map 3D, etc.). AutoCAD LT **no** sirve porque no carga plugins .NET.
- Cualquier cliente o agente de IA compatible con MCP (Streamable HTTP o stdio). No necesitas instalar .NET ni Python para usar el paquete compilado.

---

## Instalación del plugin en AutoCAD

1. Si descargaste un Release, descomprime `AutoCAD-MCP.zip`. Si estás en el repositorio (donde `*.bundle/` no se sube a Git), compila primero el paquete ejecutando:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Compilar.ps1
   ```
   Esto genera `AcadMcp.bundle` junto a `Instalar.bat` y ejecuta las pruebas de protocolo.
2. **Cierra AutoCAD.**
3. Ejecuta el instalador con permisos de administrador:
   - **Instalación automática (recomendada):** doble clic en **`Instalar.bat`**. Instala `AcadMcp.bundle` en `C:\Program Files\Autodesk\ApplicationPlugins\` y configura automáticamente los clientes detectados en el PC (**Antigravity** vía Streamable HTTP en `~/.gemini/config/mcp_config.json` y **Claude Desktop** vía puente `stdio`, siempre guardando un respaldo `.bak`).
   - **Parámetros opcionales de `Instalar.ps1`:**
     ```powershell
     # Instalar solo el plugin (sin tocar configuraciones de agentes)
     powershell -ExecutionPolicy Bypass -File .\Instalar.ps1 -SoloPlugin

     # Omitir un cliente concreto o forzar la creación de su archivo de configuración
     powershell -ExecutionPolicy Bypass -File .\Instalar.ps1 -SinClaudeDesktop
     powershell -ExecutionPolicy Bypass -File .\Instalar.ps1 -SinAntigravity
     powershell -ExecutionPolicy Bypass -File .\Instalar.ps1 -ForzarAntigravity
     ```
4. Abre AutoCAD o Civil 3D. En la línea de comandos debe aparecer:
   `AutoCAD MCP listo en http://localhost:7777/mcp (17 herramientas).`

> **Instalación manual (sin instalador):** en AutoCAD escribe `NETLOAD` y selecciona `AcadMcp.bundle\Contents\<versión>\AcadMcp.dll`.

### Puertos por versión

Cada versión usa su propio puerto, así que puedes tener abiertas a la vez, por ejemplo, Civil 3D 2026 y AutoCAD 2027:

| Versión | Puerto | Endpoint HTTP | Nombre sugerido |
|---|---|---|---|
| 2027 | `7777` | `http://localhost:7777/mcp` | `autocad-2027` |
| 2026 | `7776` | `http://localhost:7776/mcp` | `autocad-2026` |
| 2025 | `7775` | `http://localhost:7775/mcp` | `autocad-2025` |
| 2024 | `7774` | `http://localhost:7774/mcp` | `autocad-2024` |

---

## Conectar con tu agente de IA

Elige el transporte según tu cliente: **Streamable HTTP** es la opción más simple y directa (no requiere el `.exe` puente); usa **stdio** únicamente si tu cliente no soporta HTTP nativo.

### 1. Antigravity

Agrega el servidor en la configuración global `~/.gemini/config/mcp_config.json` (o dentro de un plugin en `plugins/<nombre>/mcp_config.json`).

**Opción recomendada (Streamable HTTP directo):**

```json
{
  "mcpServers": {
    "autocad-2027": {
      "url": "http://localhost:7777/mcp"
    },
    "autocad-2026": {
      "url": "http://localhost:7776/mcp"
    }
  }
}
```

**Opción alternativa (Stdio con puente):**

```json
{
  "mcpServers": {
    "autocad-2027": {
      "command": "C:\\Program Files\\Autodesk\\ApplicationPlugins\\AcadMcp.bundle\\Contents\\AcadMcpBridge.exe",
      "args": ["--url", "http://localhost:7777/mcp"]
    }
  }
}
```

Para comprobar que Antigravity detectó el servidor y sus 17 herramientas, abre **Additional Options (`...`) > MCP Servers** en la interfaz.

### 2. Claude Code

Ejecuta una sola vez por versión:

```powershell
claude mcp add --transport http autocad-2027 http://localhost:7777/mcp
claude mcp add --transport http autocad-2026 http://localhost:7776/mcp
```

### 3. Claude Desktop

`Instalar.bat` lo configura automáticamente (creando un respaldo `.bak`). Para configurarlo a mano, edita `%APPDATA%\Claude\claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "autocad-2027": {
      "command": "C:\\Program Files\\Autodesk\\ApplicationPlugins\\AcadMcp.bundle\\Contents\\AcadMcpBridge.exe",
      "args": ["--url", "http://localhost:7777/mcp"]
    }
  }
}
```

Reinicia Claude Desktop cerrándolo también desde la bandeja del sistema.

### 4. Otros clientes MCP (Cursor, VS Code, Windsurf, Gemini CLI, Codex)

- **Clientes con Streamable HTTP:** registra el endpoint `http://localhost:7777/mcp` (o el puerto de tu versión) en el archivo de configuración MCP del cliente (`mcp.json`, `.vscode/mcp.json`, `~/.gemini/settings.json`, etc.).
- **Clientes solo stdio:** apunta `command` a `C:\Program Files\Autodesk\ApplicationPlugins\AcadMcp.bundle\Contents\AcadMcpBridge.exe` con `args: ["--url", "http://localhost:7777/mcp"]`.

---

## Comandos en AutoCAD

| Comando | Qué hace |
|---|---|
| `MCPSTATUS` | Indica si el servidor está activo y en qué puerto |
| `MCPSTART` | Inicia o reinicia el servidor (pregunta el puerto) |
| `MCPSTOP` | Detiene el servidor |
| `MCPLOG` | Abre el registro (`%TEMP%\AcadMcp.log`) con cada llamada y cada error |

---

## Herramientas expuestas al agente (17)

### Lectura (no cambian el dibujo)

| Herramienta | Para qué |
|---|---|
| `drawing_info` | Archivo, unidades, capa y presentación actuales, extensión, conteo por tipo y presentaciones |
| `list_layers` | Capas con color, tipo de línea, estado y, si se pide, número de entidades |
| `query_entities` | Búsqueda con filtros: tipo DXF, capa con comodines, ventana, texto o regex, bloque, cerrada/abierta, color y longitud. Devuelve totales por tipo y por capa, y suma de longitudes y áreas. Admite paginación |
| `get_entities` | Detalle completo por handle: vértices con bulge, atributos, propiedades dinámicas, bucles de sombreado, celdas de tablas y XData |
| `list_blocks` | Definiciones de bloque con número de inserciones y atributos |
| `list_layouts` | Presentaciones con plotter, papel y ventanas gráficas (escala 1:X, centro, altura de vista, giro, bloqueo y capas inutilizadas) |
| `zoom_to` | Encuadra entidades, una ventana o la extensión, y las deja seleccionadas |
| `capture_view` | Captura PNG (en base64) de la vista para que agentes multimodales inspeccionen el resultado visualmente |
| `pick_entities` / `pick_point` | Pide al usuario que seleccione objetos o designe un punto en pantalla |

### Escritura (se deshacen con `U`)

| Herramienta | Para qué |
|---|---|
| `create_entities` | Crea en lote líneas, polilíneas con bulge, círculos, arcos, textos con justificación, MText, puntos, bloques con atributos y propiedades dinámicas, y sombreados asociativos sobre contornos, incluso los recién creados (`"$0"`) |
| `modify_entities` | Cambia propiedades (capa, color, texto, altura, vértices, atributos, patrón...), mueve, gira, escala, hace simetría, copia, borra y cambia el orden de visualización |
| `manage_layers` | Crea, renombra o borra capas y cambia color, tipo de línea, estado o capa actual |
| `execute_lisp` | Evalúa AutoLISP por la línea de comandos y devuelve el resultado en JSON, así que `(command ...)` también funciona. Permite llamar funciones LISP existentes |
| `load_lisp` | Carga archivos `.lsp`, `.fas` o `.vlx`. Si la carpeta no es de confianza, avisa en lugar de dejar AutoCAD bloqueado con el aviso de seguridad |
| `run_command` | Lanza comandos, incluidos los personalizados (`HATCHTRAMOS`, `LAYOUTSTRAMO`...). En modo asíncrono funciona con comandos interactivos; en modo síncrono, con argumentos ya incluidos |
| `system_variables` | Lee y cambia variables de sistema |

---

## Buenas prácticas para agentes de IA que usen este MCP

- **Verificar qué programa responde:** antes de operar cuando hay varias versiones abiertas, consultar `GET /health` o `drawing_info`.
- **Nunca probar en el DWG de producción del usuario:** abrir o pedir un dibujo nuevo/copia y confirmar que los dibujos abiertos estén guardados antes de cambios masivos.
- **Evaluar LISP con `SECURELOAD=1`:** si la carpeta no está en ubicaciones de confianza, enviar el código por `execute_lisp` en **una sola línea** y sin comentarios `;`.
- **Verificación visual y geométrica:** tras crear o editar geometría, comprobar coordenadas con `query_entities` / `get_entities` y, si el agente soporta imágenes, usar `capture_view`.

## Ejemplos de solicitudes

- "¿Cuántos textos hay en la capa `PGR` y cuáles están fuera del eje?"
- "Dime el área de cada polilínea cerrada de la capa `TRAMO-03` y la suma total."
- "Carga mi `HatchTramos.lsp` y ejecútalo; luego haz una captura para ver cómo quedó."
- "Revisa las presentaciones: ¿todas las ventanas están bloqueadas y a escala 1:1000?"
- "Pon en rojo todos los textos que digan `PROVISIONAL` y llévalos al frente."

---

## Cargar tus LISP sin el aviso de seguridad

Con `SECURELOAD=1`, AutoCAD muestra un cuadro modal cada vez que se carga un LISP desde una carpeta que no es de confianza, lo que bloquea al agente. Para evitarlo, agrega tu carpeta de rutinas a las ubicaciones de confianza **una sola vez**:

1. `OPCIONES` > pestaña **Archivos** > **Ubicaciones de confianza** > **Añadir**.
2. Elige la carpeta donde guardas tus rutinas (por ejemplo, `<ruta_local>\CoAD\DEV\...`). Agregar `\...` al final incluye sus subcarpetas.

El plugin **no** modifica esta configuración automáticamente por seguridad. Si la carpeta no es de confianza, `load_lisp` te avisará sin bloquear AutoCAD.

---

## Seguridad y variables de entorno

- El servidor solo escucha en `localhost`: ningún otro equipo de la red puede conectarse.
- Rechaza peticiones provenientes de páginas web (valida el encabezado `Origin`).
- Todo cambio de escritura queda agrupado para deshacerse con `U`. Trabaja siempre sobre copias o guarda antes de pedir cambios grandes.

| Variable de entorno | Efecto |
|---|---|
| `ACAD_MCP_PORT` | Fuerza un puerto fijo para todas las versiones (normalmente no hace falta) |
| `ACAD_MCP_AUTOSTART=0` | No iniciar el servidor al abrir AutoCAD (iniciar a mano con `MCPSTART`) |
| `ACAD_MCP_TOKEN` | Activa autenticación: el cliente HTTP debe enviar `Authorization: Bearer <token>` (el puente `AcadMcpBridge.exe` lo lee automáticamente de la variable) |

Si abres dos sesiones de la **misma** versión, solo la primera toma el puerto por defecto. En la segunda, usa `MCPSTART` con otro puerto.

---

## Solución de problemas

| Síntoma | Solución |
|---|---|
| No aparece "AutoCAD MCP listo" | Escribe `MCPSTATUS`. Si el comando no existe, el plugin no cargó: comprueba que `APPAUTOLOAD` no sea `0`, o cárgalo con `NETLOAD` |
| "No se pudo usar el puerto" | Hay otra sesión de la misma versión abierta u otro programa usa ese puerto. Usa `MCPSTART` con otro puerto |
| El agente dice "No hay conexión con AutoCAD" | Abre AutoCAD **antes** de conectar el cliente MCP, o recarga los servidores MCP del agente después de abrir AutoCAD |
| "AutoCAD no respondió" o "está ejecutando el comando…" | Hay un comando o un cuadro de diálogo abierto en AutoCAD: pulsa `ESC` |
| Comprobar qué versión responde | Abre `http://localhost:7777/health` (o `7776`…) en el navegador: muestra versión del plugin y de AutoCAD/Civil 3D |
| Error al cargar la DLL ("operation is not supported") | Windows marcó el archivo como descargado. Clic derecho > Propiedades > Desbloquear, o reinstala con `Instalar.bat` |

---

## Compilar desde el código fuente

Requiere el SDK de .NET 10 (que compila tanto .NET Framework 4.8 como .NET 8). El SDK de AutoCAD se descarga automáticamente desde NuGet.

```powershell
cd codigo-fuente
dotnet build src/AcadMcp.Plugin -c Release -p:AcadVersion=2026      # 2024 | 2025 | 2026 | 2027
dotnet publish src/AcadMcp.Bridge -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true
dotnet run --project tests/ProtocolTests -- <ruta a AcadMcpBridge.dll>   # pruebas del protocolo sin AutoCAD
```

Estructura de `codigo-fuente/`:

- `src/AcadMcp.Plugin/Core`: servidor MCP (Streamable HTTP JSON-RPC) y serializador JSON. No depende de AutoCAD.
- `src/AcadMcp.Plugin/Tools`: las 17 herramientas (lectura, escritura, LISP, comandos y vista).
- `src/AcadMcp.Plugin/AcadThread.cs`: ejecuta cada llamada en el hilo principal de AutoCAD en contexto de comando.
- `src/AcadMcp.Bridge`: puente `stdio` a HTTP para clientes sin soporte HTTP directo.
- `packaging`: `PackageContents.xml` del bundle e instaladores.

Para añadir una herramienta nueva, crea un método que devuelva un `ToolDef` (ver `Tools/*.cs`) y regístralo en `ToolCatalog.Build()`.

---

## Pruebas

- **v1.2.0 (2026-12-12):** instalador y desinstalador actualizados con detección y configuración automática de Antigravity (Streamable HTTP) y Claude Desktop, parámetros `-SoloPlugin`, `-SinAntigravity`, `-SinClaudeDesktop`, `-ForzarAntigravity`, `-ForzarClaudeDesktop`, y versiones alineadas en `Plugin.cs`, `.csproj` y `PackageContents.xml`.
- **v1.1.1 (2026-12-04):** probado en **AutoCAD 2027** (`:7777`) y **Civil 3D 2026** (`:7776`).
- Pruebas automáticas de protocolo JSON-RPC disponibles en `codigo-fuente/tests/ProtocolTests` (se ejecutan sin abrir AutoCAD).
