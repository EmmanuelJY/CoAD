# CLAUDE.md: guía rápida para trabajar en CoAD

Repositorio de rutinas AutoLISP, plugins .NET (C#) y herramientas para AutoCAD y Civil 3D, orientadas a la asistencia de ingenieros (metrados, leyendas, layouts, exportación, control de avance). Todo se escribe en **español**.

## Orden de lectura (para empezar rápido)

1. **[herramientas.json](herramientas.json)**: manifiesto con una entrada por herramienta (comandos, ruta, archivos, dependencias, estado, versión, datos que guarda en el DWG). Es la fuente para saber qué existe antes de crear algo nuevo.
2. **[INDEX.md](INDEX.md)**: la misma información en tabla, para leer de un vistazo.
3. **[Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md)**: reglas obligatorias para crear o modificar herramientas.
4. El `README.md` de la herramienta que se va a tocar. Solo después, su código.

No leas carpetas enteras de código para orientarte: el manifiesto y los README existen para evitarlo.

## Reglas que no se negocian (resumen de DIRECTIVAS.md)

- **Una carpeta por herramienta**, con `README.md` obligatorio y cabecera estándar en cada `.lsp` / `.cs` principal.
- **Prefijo único por herramienta** para comandos, funciones y variables globales (`EDH`, `SPL`, `EST`, `FSEL`…). Antes de elegir uno, búscalo en `herramientas.json` para no repetirlo.
- **Un solo `U` deshace todo** el comando. `*error*` restaura variables de sistema, borra temporales y no muestra error al cancelar con Esc.
- **Nunca destruir datos del usuario**: el original solo se borra si el resultado se creó bien; en procesos masivos, primero se muestra el plan y se pide confirmación.
- **Compatibilidad**: AutoCAD 2026 y 2027, Civil 3D 2026 y 2027. Las propiedades de Civil 3D se leen por reflexión o con comprobación, para que la herramienta funcione también en AutoCAD sin Civil 3D.
- **Pruebas con el servidor AutoCAD-MCP en un dibujo NUEVO**, nunca en el DWG del usuario. Antes de usar herramientas riesgosas, comprobar que todos los dibujos abiertos estén guardados.
- Al terminar: actualizar `herramientas.json`, `INDEX.md` y el README (sección *Pruebas*), y revisar si la experiencia aporta una regla nueva a `Documentation/DIRECTIVAS.md`.

## Estructura de carpetas

Estructura del repositorio (igual a las carpetas de trabajo del PC):

| Carpeta | Contenido |
|---|---|
| `DEV/` | Rutinas y plugins agrupados por área (`01_Metrados`, `02_Geologia`, `03_Layouts`, `04_Obras_de_arte`, `05_Geometria`, `06_Exportar`, `07_Productividad`, `08_IA`); una subcarpeta por herramienta. `DEV/_versiones/` guarda versiones antiguas: no leerlas ni cargarlas salvo que se pida. |
| `Documentation/` | Documentos generales que no pertenecen a una sola herramienta: directivas, normas, convenciones, tablas de datos, plantillas. |
| `SKILL/` | Skills para Claude (`SKILL/<nombre>/SKILL.md`). |

Migrada el 2026-12-11: todas las herramientas están en `DEV/<área>/<Herramienta>` (reorganizado por área el mismo día) y los documentos generales en `Documentation/` (tablas en `Documentation/datos/`). Las rutas exactas de cada herramienta están en `herramientas.json`.

## Plantillas

- LISP: [Documentation/plantillas/LISP](Documentation/plantillas/LISP)
- Plugin .NET: [Documentation/plantillas/PLUGIN_NET](Documentation/plantillas/PLUGIN_NET)
- README de herramienta: [Documentation/plantillas/README_HERRAMIENTA.md](Documentation/plantillas/README_HERRAMIENTA.md)
- Skill de creación de herramientas: [SKILL/coad-nueva-herramienta](SKILL/coad-nueva-herramienta/SKILL.md)

## Entorno del PC de trabajo

- Carpeta de trabajo: `C:\USUARIO\00_PROJECTS\AUTOCAD\DEV` (allí se desarrolla). Este repositorio es la copia publicada en `github.com/EmmanuelJY/CoAD` (**público**: nada de rutas privadas de clientes, credenciales ni DWG de proyectos).
- SDK de .NET 10 en `%LOCALAPPDATA%\Microsoft\dotnet` (agregarlo al `PATH` antes de `Compilar.ps1`).
- Servidor AutoCAD-MCP: AutoCAD 2027 en `http://localhost:7777/mcp`, Civil 3D 2026 en `:7776`. `GET /health` dice qué programa responde.
- `SECURELOAD=1` y sin rutas de confianza: para probar un `.lsp` por MCP, envíalo con `execute_lisp` en **una sola línea** y sin comentarios.
