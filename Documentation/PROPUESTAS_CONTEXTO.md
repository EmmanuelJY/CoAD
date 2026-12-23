# Propuestas para organizar mejor el repositorio y el contexto

Estado: **propuesta** (2026-12-11). Lo marcado como *hecho* ya está en el repositorio; el resto espera la aprobación de Emmanuel.

## Hecho en esta versión

| Qué | Dónde | Para qué |
|---|---|---|
| Guía de entrada para Claude | `CLAUDE.md` | Claude Code la lee sola al abrir el repositorio: orden de lectura, reglas clave y entorno del PC. |
| Directivas | `Documentation/DIRECTIVAS.md` | Reglas de nombres, estructura, deshacer, errores, interfaz, versiones, README y pruebas. |
| Manifiesto | `herramientas.json` | Una entrada por herramienta: se sabe qué existe y qué prefijos están ocupados sin abrir código. |
| Índice | `INDEX.md` | El manifiesto en tabla, para leer de un vistazo en GitHub. |
| Plantilla LISP | `Documentation/plantillas/LISP/PLANTILLA.lsp` | Ya trae deshacer, `*error*`, temporales, avisos, plan + confirmación, configuración en el dibujo y ayuda. |
| Plantilla de plugin | `Documentation/plantillas/PLUGIN_NET` | Compila para 2025/2026/2027; `Nuevo-Plugin.ps1` la copia con otro nombre y prefijo. Probado: compila sin avisos para 2026 y 2027 y pasa las pruebas. |
| Plantilla de README | `Documentation/plantillas/README_HERRAMIENTA.md` | Mismas secciones en todas las herramientas. |
| Skill | `SKILL/coad-nueva-herramienta/SKILL.md` | Flujo resumido de creación, utilizable desde cualquier sesión de Claude. |

## Propuestas pendientes

### P1. Migrar a la estructura DEV / Documentation / SKILL: **hecho** (2026-12-11)

El repositorio usa hoy `lisp/`, `plugins/`, `herramientas/`, `docs/` y `datos/`. Las instrucciones del proyecto piden `DEV/`, `Documentation/` y `SKILL/`. Propuesta con `git mv` (conserva el historial):

| Actual | Nuevo |
|---|---|
| `lisp/*`, `plugins/*`, `herramientas/*` | `DEV/<Herramienta>` (una carpeta por herramienta, sin separar por lenguaje: el tipo ya está en el manifiesto) |
| `docs/*` | `Documentation/<Tema>` |
| `datos/*` | `Documentation/datos` |
| `docs/NomenclaturaCapas/NomCapas.lsp` y sus dos CSV | `DEV/NomCapas` (es una rutina y lee los CSV junto al `.lsp`; la norma se queda en Documentation) |

Además coincidiría con `C:\USUARIO\00_PROJECTS\AUTOCAD\DEV`, así que copiar del área de trabajo al repositorio sería directo. Hay que actualizar los enlaces de README, `INDEX.md` y `herramientas.json` (lo haría en el mismo cambio). Conviene hacerlo **antes** del primer push a GitHub, para no publicar dos estructuras.

### P2. Cabeceras `@` en las herramientas existentes

Agregar el bloque `@herramienta / @version / @comandos / @probado` a los `.lsp` y `Plugin.cs` actuales, sin cambiar el código. Así un `grep "@comandos"` da el mapa completo. Detectado al revisar: AutoCAD-MCP dice 1.1.1 en `Plugin.cs` y 1.0.0 en el `.csproj`; EditarHatch y ExportarSVG no tienen versión.

### P3. Resolver choques de comandos: **hecho en parte** (2026-12-11)

- `ExportarImagen.lsp` y `ExportarImagenPlugin` registran los mismos comandos (`EXPIMG`, `EXPIMGCFG`…). Propuesta: declarar el plugin como versión vigente y el LISP como *legado*, o renombrar uno.
- `PACK_AUTOLISP` tiene varias versiones del mismo comando (`CPL4.3`…`CPL5.2`, `RellenoAlcantarilla`, `GirarTextos`…) y una copia de `ExportarSVG.lsp`. Hecho: PACK_AUTOLISP se repartió por áreas, cada rutina con su carpeta y su README; la versión más reciente quedó vigente y las anteriores están en `DEV/_versiones/`.

### P4. Biblioteca común de funciones LISP

Muchas rutinas repiten las mismas utilidades: lectura de .xlsx sin Excel, CSV y portapapeles; `*error*` con deshacer; temporales; avisos; configuración en ldata. Propuesta: `DEV/CoadLib/CoadLib.lsp` con prefijo `COAD:` y funciones probadas una vez. Las rutinas nuevas la cargan; las existentes se migran solo cuando se toquen. Ventaja: menos código por rutina y menos contexto que leer. Costo: una dependencia más al cargar (se resuelve con un `acaddoc.lsp` que la cargue primero).

### P5. Biblioteca común C# (opcional)

Igual que P4 para plugins: `Tema.cs` (claro/oscuro), caja de búsqueda con la sintaxis `* ? , ! =`, lectura de listas CSV/UTF-8/ANSI, helpers de selección y transacción. Se copiaría como archivos enlazados (`<Compile Include="..\..\..\CoadLib.Net\*.cs">`), sin DLL aparte, para no complicar la instalación.

### P6. Cargador único `acaddoc.lsp` de CoAD

Un `DEV/CoAD_acaddoc.lsp` con `autoload` de cada rutina (comando → archivo), generado desde `herramientas.json`. Así el usuario no carga rutinas a mano y los comandos no chocan. Se puede generar con un script `Generar-Cargador.ps1`.

### P7. Validación automática del manifiesto

Script `Documentation/Verificar-Repositorio.ps1` que compruebe: toda carpeta de herramienta tiene README y entrada en el manifiesto; no hay comandos duplicados entre herramientas; la versión del manifiesto coincide con la cabecera; no hay archivos de prueba ni rutas personales. Se ejecutaría antes de cada push.

### P8. Registro de decisiones y preferencias

`Documentation/PREFERENCIAS.md` con lo que el usuario decide en cada conversación y vale para todo el proyecto (por ejemplo: separador de listas = coma, colores de estados, trabajar siempre en copias). Hoy esas decisiones quedan dispersas en READMEs y en la memoria de Claude; reunirlas evita volver a preguntar. La sección 5 de DIRECTIVAS.md ya recoge las actuales.

### P9. Más skills

- `SKILL/coad-probar-mcp`: cómo probar con el servidor AutoCAD-MCP sin riesgo (documento nuevo, una línea, guardar antes, verificar por coordenadas).
- `SKILL/coad-publicar`: copiar de `AUTOCAD\DEV` al repositorio, excluir archivos, actualizar manifiesto, commit y push con confirmación.

### P10. Pestaña «CoAD» compartida en la cinta (surgida con ExportarDatos, 2026-12-11)

ExportarDatos crea la pestaña **CoAD** con Id fijo `COAD_TAB` y agrega su panel. Propuesta de regla (DIRECTIVAS 5.3): todo plugin con interfaz agrega **un panel** a esa misma pestaña (busca la pestaña por Id y, si no existe, la crea), con botones que envían comandos y se recrea al cambiar `WSCURRENT`. El código está en `DEV/06_Exportar/ExportarDatos/src/ExportarDatos/Cinta.cs` y es candidato a la biblioteca común de P5 (iconos dibujados en código, sin archivos de imagen).

### P11. Conexión LISP ↔ plugin y LISP maestro (surgida con ExportarDatos)

Propuesta de regla (DIRECTIVAS 5.1): un plugin que procesa objetos por lotes publica funciones LISP `<pfx>-*` (`[LispFunction]`) que hacen lo mismo que sus comandos sin preguntar nada (sin diálogos, sin vista previa), para que un LISP maestro o un script lo usen. Y si el plugin acepta funciones LISP del usuario, las llama con `Application.Invoke` (acedInvoke): la función se registra con `(vl-acad-defun 'NOMBRE)` y recibe **una lista de asociación** con claves en mayúsculas. La guía de referencia es `DEV/06_Exportar/ExportarDatos/GUIA_LISP.md`.

### P12. Mejoras a la plantilla PLUGIN_NET

- `Nuevo-Plugin.ps1` copia el README **de la plantilla** (que describe la plantilla) en el plugin nuevo: debería copiar `README_HERRAMIENTA.md` con el nombre ya puesto.
- `Compilar.ps1` de la plantilla debería traer `try/catch` con mensaje en rojo y `exit 1` (como pide 7.3), avisar si la DLL del bundle está bloqueada por AutoCAD, y un bloque opcional para copiar contenido extra al bundle (`Contents\LISP`, guías `.md`).
- `PackageContents.xml` de la plantilla trae el comentario «Generar GUID nuevos» aunque el script ya los genera.

### P13. Carpeta común de configuración personal

DIRECTIVAS 4.4 dice `%APPDATA%\<Herramienta>`. ExportarDatos usa `%APPDATA%\CoAD\<Herramienta>` (plantillas JSON). Propuesta: fijar `%APPDATA%\CoAD\<Herramienta>` para todas, así se respalda o se copia a otro PC una sola carpeta.

### P14. Probar plugins sin bloquear la compilación (para la skill de pruebas de P9)

`NETLOAD` bloquea la DLL hasta cerrar AutoCAD y .NET no vuelve a cargar una DLL con el mismo nombre en la misma sesión. Para probar: copiar la DLL a una carpeta temporal con la estructura del bundle (`…\Contents\2026\X.dll`, `…\Contents\LISP`) y hacer `NETLOAD` de esa copia; para probar un cambio hace falta reiniciar AutoCAD. Antes de `NETLOAD`, comprobar que todos los dibujos estén guardados y, si no, pedir al usuario que guarde.

### P15. Regla para bloques dinámicos que se ajustan y se explotan

Propuesta de regla (DIRECTIVAS 4.2), usada en `DEV/04_Obras_de_arte/PrepMetradoAlc` 1.6: las propiedades se fijan por nombre con `getdynamicblockproperties`, se explota con `vla-explode` y se comprueban los vértices contra la geometría real antes de dejar el objeto. Si el dibujo no tiene el bloque, se copia de otro dibujo abierto con `CopyObjects` antes de crear las capas, para que traiga las suyas. Si no está en ninguno, se dibuja la misma línea sin bloque. Un objeto nuevo en una capa del plano lleva XDATA y no reemplaza al original.

### P16. Contar por capa antes de leer un dibujo grande

Propuesta de regla (DIRECTIVAS, rendimiento): antes de recorrer un dibujo con `ssget "_X"`, contar los objetos por capa y tipo y filtrar solo las capas que hacen falta. En un plano con decenas de miles de curvas de nivel, volcar los vértices de todas las polilíneas ocupa AutoCAD por horas y solo se corta con ESC. Las lecturas largas se parten en tramos de menos de 30 s, así AutoCAD responde entre uno y otro.
