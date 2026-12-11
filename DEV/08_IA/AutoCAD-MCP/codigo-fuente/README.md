# AutoCAD MCP: plugin .NET para controlar AutoCAD desde Claude

Este servidor MCP vive **dentro de AutoCAD** como plugin .NET. Claude lee y modifica el dibujo abierto directamente con la API de AutoCAD, sin pasar por COM ni por scripts, y puede ejecutar tus rutinas LISP.

```
Claude Desktop ──stdio──► AcadMcpBridge.exe ──HTTP localhost:7777──► AcadMcp.dll (dentro de AutoCAD)
Claude Code    ─────────────── HTTP localhost:7777 ──────────────────► AcadMcp.dll
```

## Requisitos

- Windows de 64 bits.
- **AutoCAD 2024, 2025, 2026 o 2027**, o un vertical basado en AutoCAD (Civil 3D, Map 3D, etc.). AutoCAD LT **no** sirve, porque no carga plugins .NET.
- Claude Desktop o Claude Code. El puente es un .exe autónomo, así que no hay que instalar .NET ni Python.

## Instalación

1. Descomprime `AutoCAD-MCP.zip` en cualquier carpeta.
2. **Cierra AutoCAD.**
3. Haz doble clic en **`Instalar.bat`** y acepta el permiso de administrador. El instalador:
   - copia `AcadMcp.bundle` a `C:\Program Files\Autodesk\ApplicationPlugins\`. Es la carpeta de confianza de AutoCAD, así que no salta el aviso de SECURELOAD, y AutoCAD carga el plugin solo en cada inicio;
   - añade el servidor `autocad` a la configuración de Claude Desktop, después de guardar una copia `.bak` del archivo.
4. Abre AutoCAD. En la línea de comandos debe aparecer:
   `AutoCAD MCP listo en http://localhost:7777/mcp (17 herramientas).` (el puerto depende de la versión: ver abajo)
5. Reinicia Claude Desktop. Ciérralo también desde la bandeja del sistema. En el menú de herramientas debería aparecer **autocad**.

**Puertos:** cada versión usa el suyo, así que puedes tener abiertos a la vez, por ejemplo, Civil 3D 2026 y AutoCAD 2027.

| Versión | Puerto | Nombre en Claude |
|---|---|---|
| 2027 | 7777 | autocad-2027 |
| 2026 | 7776 | autocad-2026 |
| 2025 | 7775 | autocad-2025 |
| 2024 | 7774 | autocad-2024 |

**Claude Code:** ejecuta una sola vez por versión, por ejemplo

```
claude mcp add --transport http autocad-2027 http://localhost:7777/mcp
claude mcp add --transport http autocad-2026 http://localhost:7776/mcp
```

**Instalación manual (sin el script):** en AutoCAD escribe `NETLOAD` y elige `AcadMcp.bundle\Contents\<tu versión>\AcadMcp.dll`. Luego añade esto a `%APPDATA%\Claude\claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "autocad-2027": { "command": "C:\\ruta\\a\\AcadMcp.bundle\\Contents\\AcadMcpBridge.exe", "args": ["--url", "http://localhost:7777/mcp"] }
  }
}
```

## Comandos en AutoCAD

| Comando | Qué hace |
|---|---|
| `MCPSTATUS` | Indica si el servidor está activo y en qué puerto |
| `MCPSTART` | Inicia o reinicia el servidor (pregunta el puerto) |
| `MCPSTOP` | Detiene el servidor |
| `MCPLOG` | Abre el registro (`%TEMP%\AcadMcp.log`) con cada llamada y cada error |

## Herramientas que recibe Claude

**Lectura** (no cambian el dibujo)

| Herramienta | Para qué |
|---|---|
| `drawing_info` | Archivo, unidades, capa y presentación actuales, extensión, conteo por tipo y presentaciones |
| `list_layers` | Capas con color, tipo de línea, estado y, si se pide, número de entidades |
| `query_entities` | Búsqueda con filtros: tipo DXF, capa con comodines, ventana, texto o regex, bloque, cerrada/abierta, color y longitud. Devuelve totales por tipo y por capa, y suma de longitudes y áreas. Admite paginación |
| `get_entities` | Detalle completo por handle: vértices con bulge, atributos, propiedades dinámicas, bucles de sombreado, celdas de tablas y XData |
| `list_blocks` | Definiciones de bloque con número de inserciones y atributos |
| `list_layouts` | Presentaciones con plotter, papel y ventanas gráficas (escala 1:X, centro, altura de vista, giro, bloqueo y capas inutilizadas) |
| `zoom_to` | Encuadra entidades, una ventana o la extensión, y las deja seleccionadas |
| `capture_view` | Captura PNG de la vista para que Claude **vea** el resultado |
| `pick_entities` / `pick_point` | Claude te pide que selecciones objetos o designes un punto en pantalla |

**Escritura** (se deshacen con `U`)

| Herramienta | Para qué |
|---|---|
| `create_entities` | Crea en lote líneas, polilíneas con bulge, círculos, arcos, textos con justificación, MText, puntos, bloques con atributos y propiedades dinámicas, y sombreados asociativos sobre contornos, incluso los recién creados (`"$0"`) |
| `modify_entities` | Cambia propiedades (capa, color, texto, altura, vértices, atributos, patrón...), mueve, gira, escala, hace simetría, copia, borra y cambia el orden de visualización |
| `manage_layers` | Crea, renombra o borra capas y cambia color, tipo de línea, estado o capa actual |
| `execute_lisp` | Evalúa AutoLISP por la línea de comandos y devuelve el resultado en JSON, así que `(command ...)` también funciona. **Así Claude llama a tus funciones LISP** |
| `load_lisp` | Carga archivos .lsp, .fas o .vlx. Si la carpeta no es de confianza, avisa en lugar de dejar AutoCAD bloqueado con el aviso de seguridad |
| `run_command` | Lanza comandos, incluidos los tuyos (`HATCHTRAMOS`, `LAYOUTSTRAMO`...). En modo asíncrono funciona con comandos interactivos; en modo síncrono, con argumentos ya incluidos |
| `system_variables` | Lee y cambia variables de sistema |

## Ejemplos de lo que puedes pedirle a Claude

- "¿Cuántos textos hay en la capa PGR y cuáles están fuera del eje?"
- "Dime el área de cada polilínea cerrada de la capa TRAMO-03 y la suma total."
- "Carga mi HatchTramos.lsp y ejecútalo; luego haz una captura para ver cómo quedó."
- "Revisa las presentaciones: ¿todas las ventanas están bloqueadas y a escala 1:1000?"
- "Pon en rojo todos los textos que digan 'PROVISIONAL' y llévalos al frente."


## Cargar tus LISP sin el aviso de seguridad

Con `SECURELOAD=1`, AutoCAD muestra un aviso cada vez que se carga un LISP desde una carpeta que no es de confianza. Ese aviso es modal y bloquea a Claude. Para que no aparezca, agrega tu carpeta de rutinas a las ubicaciones de confianza **una sola vez**:

1. `OPCIONES` > pestaña **Archivos** > **Ubicaciones de confianza** > **Añadir**.
2. Elige la carpeta, por ejemplo `C:\USUARIO\00_PROJECTS\AUTOCAD`. Si escribes `\...` al final de la ruta, también se incluyen sus subcarpetas.

El plugin **no** cambia esta configuración por su cuenta, porque es una opción de seguridad. Si la carpeta no es de confianza, `load_lisp` te lo avisa.

## Usar el MCP desde los hilos del proyecto (en la nube)

El servidor solo escucha en tu PC (`localhost`), por seguridad. Los hilos del proyecto corren en la nube, así que llegan a tu AutoCAD a través de una sesión de control remoto en tu PC, que tú apruebas. Claude Desktop y Claude Code en tu PC se conectan directamente.

## Seguridad

- El servidor solo escucha en `localhost`: ningún otro equipo de la red puede conectarse.
- Rechaza peticiones que vengan de páginas web (comprueba el encabezado `Origin`).
- Opcional: si defines la variable de entorno `ACAD_MCP_TOKEN` en Windows, el plugin y el puente exigen ese token.
- Claude puede modificar el dibujo. Trabaja sobre copias o guarda antes de pedir cambios grandes. Todo se deshace con `U`.

## Configuración opcional (variables de entorno de Windows)

| Variable | Efecto |
|---|---|
| `ACAD_MCP_PORT` | Fuerza un puerto para todas las versiones (normalmente no hace falta) |
| `ACAD_MCP_AUTOSTART=0` | No iniciar el servidor al abrir AutoCAD (usar `MCPSTART`) |
| `ACAD_MCP_TOKEN` | Token compartido entre plugin y puente |

Si abres dos sesiones de la **misma** versión, solo la primera toma el puerto. En la segunda, usa `MCPSTART` con otro puerto.

## Solución de problemas

| Síntoma | Solución |
|---|---|
| No aparece "AutoCAD MCP listo" | Escribe `MCPSTATUS`. Si el comando no existe, el plugin no cargó: comprueba que `APPAUTOLOAD` no sea 0, o cárgalo con `NETLOAD` |
| "No se pudo usar el puerto" | Hay otra sesión de la misma versión abierta u otro programa usa ese puerto. Usa `MCPSTART` con otro puerto |
| Claude dice "No hay conexión con AutoCAD" | Abre AutoCAD **antes** que Claude Desktop, o reinicia Claude Desktop después |
| "AutoCAD no respondió" o "está ejecutando el comando…" | Hay un comando o un cuadro de diálogo abierto en AutoCAD: pulsa ESC |
| Comprobar qué versión responde | Abre `http://localhost:7777/health` (o 7776…) en el navegador: muestra versión del plugin y de AutoCAD |
| Error al cargar la DLL ("operation is not supported") | Windows marcó el archivo como descargado. Clic derecho > Propiedades > Desbloquear, o reinstala con `Instalar.bat` |

## Compilar desde el código fuente

Requiere el SDK de .NET 10, que también compila los destinos .NET Framework 4.8 y .NET 8. El SDK de AutoCAD se descarga solo desde NuGet.

```
dotnet build src/AcadMcp.Plugin -c Release -p:AcadVersion=2025      # 2024 | 2025 | 2026 | 2027
dotnet publish src/AcadMcp.Bridge -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true
dotnet run --project tests/ProtocolTests -- <ruta a AcadMcpBridge.dll>   # pruebas del protocolo sin AutoCAD
```

Estructura:

- `src/AcadMcp.Plugin/Core`: servidor MCP (JSON-RPC sobre HTTP) y JSON. No depende de AutoCAD.
- `src/AcadMcp.Plugin/Tools`: las 17 herramientas (lectura, escritura, LISP, comandos y vista).
- `src/AcadMcp.Plugin/AcadThread.cs`: lleva cada llamada al hilo principal de AutoCAD en contexto de comando.
- `src/AcadMcp.Bridge`: puente stdio a HTTP para Claude Desktop.
- `packaging`: `PackageContents.xml` del bundle e instaladores.

Para añadir una herramienta, crea un método que devuelva un `ToolDef` (mira cualquiera de `Tools/*.cs`) y agrégalo a `ToolCatalog.Build()`.
