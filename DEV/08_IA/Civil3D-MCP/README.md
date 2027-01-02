# Civil3D-MCP: servidor MCP para Civil 3D

## Qué hace

Servidor **Model Context Protocol** que vive dentro de Civil 3D como plugin .NET. Un agente de IA (Claude, Antigravity, Cursor, VS Code…) puede consultar, crear y editar los objetos de Civil 3D del dibujo activo con la API oficial.

Toma como base [AutoCAD-MCP](../AutoCAD-MCP): usa su mismo protocolo y su mismo puente `stdio`, compilados desde esa carpeta. No lo reemplaza ni lo modifica: AutoCAD-MCP sigue atendiendo líneas, textos, capas y LISP, y este atiende superficies, ejes, corredores, etc. Los dos pueden estar cargados a la vez, en puertos distintos.

## Requisitos

- Civil 3D 2026 o 2027 (en AutoCAD sin Civil 3D no se carga).
- Un cliente MCP con Streamable HTTP o `stdio`.
- Para compilar: SDK de .NET 10 y la carpeta `AutoCAD-MCP` al lado.

## Instalación

1. Compilar (si no hay `Civil3DMcp.bundle`): `powershell -ExecutionPolicy Bypass -File .\Compilar.ps1`
2. Cerrar Civil 3D y hacer doble clic en `Instalar.bat`. No pide administrador. Copia el plugin a `%APPDATA%\Autodesk\ApplicationPlugins` y registra `civil3d-2026` o `civil3d-2027` en Claude Desktop y Antigravity, con respaldo `.bak` de cada configuración. Con `-SoloPlugin` no toca los clientes.
3. Abrir Civil 3D. La primera vez avisa que `Civil3DMcp.dll` no tiene firma digital: **Always Load** la acepta para siempre y **Load Once** solo por esa vez. El aviso vuelve a salir al instalar una versión nueva.
4. En Claude Code, una sola vez: `claude mcp add --transport http civil3d-2026 http://localhost:7786/mcp`

| Civil 3D | Dirección | Nombre |
|---|---|---|
| 2026 | `http://localhost:7786/mcp` | `civil3d-2026` |
| 2027 | `http://localhost:7787/mcp` | `civil3d-2027` |

`GET /health` en el mismo puerto dice qué programa responde. Para quitarlo: `Desinstalar.bat`.

## Uso

Pídele al agente lo que necesitas, por ejemplo: "crea el perfil del terreno del eje principal con la superficie TN y dame las diferencias con la rasante cada 20 m". Son 39 herramientas:

| Grupo | Herramientas |
|---|---|
| General | `civil_info`, `list_objects`, `get_object`, `set_properties`, `delete_objects`, `list_styles`, `rebuild_objects` |
| Puntos | `create_points`, `query_points`, `create_point_group`, `import_export_points` |
| Superficies | `create_surface`, `edit_surface`, `query_surface`, `extract_surface` |
| Alineamientos y perfiles | `create_alignment`, `edit_alignment`, `query_alignment`, `create_profile`, `edit_profile`, `query_profile`, `create_profile_view` |
| Ensamblajes y corredores | `create_assembly`, `create_corridor`, `edit_corridor`, `query_corridor` |
| Secciones y volúmenes | `create_sample_lines`, `query_sections`, `section_volumes`, `create_section_views` |
| Redes, líneas y etiquetas | `create_pipe_network`, `query_pipe_network`, `create_feature_line`, `edit_feature_line`, `create_labels`, `data_shortcuts` |
| Resto de Civil 3D | `api_search`, `api_call`, `run_civil_command` |

Los objetos se nombran por nombre, por `tipo:nombre` (`alignment:EJE`) o por `handle:XXXX`. Las progresivas aceptan `1250.5` o `"1+250.50"`.

**Lo que no tiene herramienta propia** (peraltes, intersecciones, cuencas, redes a presión, estilos…) se cubre con `api_search`, que da las firmas exactas de la API instalada, y `api_call`, que ejecuta varios pasos en una sola transacción. Con `dry_run` los prueba sin cambiar el dibujo.

**Lo que Civil 3D no ofrece en su API** (crear parcelas, explanaciones, exportar LandXML, generar planos) se abre con `run_civil_command` y el usuario completa el cuadro de diálogo.

## Comandos

| Comando | Qué hace |
|---|---|
| `C3MSTART` / `C3MSTOP` | Inicia o detiene el servidor |
| `C3MSTATUS` | Dirección y estado |
| `C3MLOG` | Abre el registro (`%TEMP%\Civil3DMcp.log`) |
| `C3MHELP` | Lista los comandos |

## Configuración

Variables de entorno, leídas al abrir Civil 3D:

| Variable | Uso |
|---|---|
| `C3D_MCP_PORT` | Otro puerto |
| `C3D_MCP_AUTOSTART=0` | No iniciar solo; se inicia con `C3MSTART` |
| `C3D_MCP_TOKEN` | Exige `Authorization: Bearer <token>` |
| `C3D_MCP_TRACE=1` | Anota en el registro cada propiedad antes de leerla, para diagnosticar cierres |

## Casos especiales

- **Comando o cuadro de diálogo abierto:** la herramienta espera hasta 30 s a que termine. Si no termina, avisa y no ejecuta nada después.
- **Error a mitad de una herramienta:** no queda ningún cambio de ese paso. La excepción es `section_volumes`, que crea la lista de materiales en un paso y la lee en otro.
- **Deshacer:** cada herramienta se deshace con una `U`. `create_corridor`, `edit_corridor` y `section_volumes` trabajan en más de un paso y pueden necesitar dos.
- **`delete_objects`** solo muestra lo que borraría, hasta recibir `confirm=true`.
- **`get_object`** da las propiedades simples y nombra las colecciones en `_more`; se piden con `properties`.
- **Contorno exterior de superficie:** sin `non_destructive`, Civil 3D quita los triángulos que cruzan el contorno; con pocos puntos puede quedar vacía.
- **Cotas de tuberías:** `create_pipe_network` recibe y `query_pipe_network` devuelve cotas de fondo interior, no del eje.
- **`shape_volumes`** de `query_corridor` usa áreas medias sobre la línea base, sin corrección por curva. Para metrados usa `section_volumes`, que da el área de cada material y los totales propios de Civil 3D.

## Datos en el DWG

El plugin no guarda datos propios. Solo quedan los objetos de Civil 3D que se pidan.

## Pruebas

- `dotnet run --project tests\Tests`: progresivas e intervalos, sin Civil 3D.
- `python tests\live_test.py`: recorrido completo en Civil 3D, en un dibujo **nuevo y vacío**. Se niega a correr si el dibujo está guardado o ya tiene objetos.

Resultado en Civil 3D 2026 (2026-12-30): 31 de 31 comprobaciones correctas, con cotas, áreas y volúmenes comparados contra valores calculados a mano o contra los totales de Civil 3D.

## Limitaciones

- Civil 3D 2027: compilado contra su API, **sin probar** en el programa.
- Sin probar: importación de LandXML, archivos `.tin` y DEM, redes a presión, referencias a datos, ensamblajes desde otro DWG o `.pkt`, y `run_civil_command`.
- `create_alignment` por PI admite curva simple o espiral-curva-espiral; curvas compuestas o inversas, con `api_call`.
- `create_profile` admite parábolas simétricas; las asimétricas, con `api_call`.

## Archivos

| Ruta | Contenido |
|---|---|
| `src/Civil3DMcp/Plugin.cs` | Arranque, puertos y comandos |
| `src/Civil3DMcp/Civ.cs` | Transacción, búsqueda de objetos y lectura de propiedades |
| `src/Civil3DMcp/MainThread.cs` | Ejecución en el hilo de Civil 3D |
| `src/Civil3DMcp/Reflect.cs` | Conversión y llamadas a la API para `api_call` |
| `src/Civil3DMcp/Stations.cs` | Lectura de progresivas |
| `src/Civil3DMcp/Tools/` | Las herramientas, por grupo |
| `packaging/`, `*.ps1`, `*.bat` | Paquete, compilación e instalación |

## Historial

- **1.0.0** (2026-12-30): primera versión.
