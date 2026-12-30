# AGENTS.md: guía rápida para trabajar en CoAD

Repositorio de rutinas AutoLISP, plugins .NET (C#) y herramientas para AutoCAD y Civil 3D, orientadas a la asistencia de ingenieros (metrados, leyendas, layouts, exportación, control de avance).

**Idioma:** los textos (documentos, reportes, mensajes y opciones de los comandos) se escriben en **español**. La **terminología nueva** (nombres de carpetas, archivos, herramientas, hojas, columnas, estados y secciones de plantillas) va en **inglés**, salvo que el usuario indique lo contrario. Lo que ya existe no se renombra, y los códigos y nombres de partida, las capas de la norma y los archivos del usuario no se traducen.

## Orden de lectura (para empezar rápido)

1. **[herramientas.json](herramientas.json)**: única fuente de verdad del catálogo (comandos, ruta, archivos, dependencias, estado, versión, datos que guarda en el DWG).
2. **[INDEX.md](INDEX.md)**: tabla generada automáticamente desde `herramientas.json`.
3. **[Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md)**: cómo está organizada la carpeta, flujo de trabajo, scripts y Git.
4. **[Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md)**: reglas obligatorias para crear o modificar herramientas.
5. El `README.md` de la herramienta que se va a tocar. Solo después, su código.

No leas carpetas enteras de código para orientarte: el manifiesto y los README existen para evitarlo.

## Reglas que no se negocian (resumen de DIRECTIVAS.md)

- **Una carpeta por herramienta**, con `README.md` obligatorio y cabecera estándar en cada `.lsp` / `.cs` principal.
- **Prefijo único por herramienta** para comandos, funciones y variables globales (`EDH`, `SPL`, `EST`, `FSEL`, `EXD`…). Antes de elegir uno, búscalo en `herramientas.json` para no repetirlo.
- **Un solo `U` deshace todo** el comando. `*error*` restaura variables de sistema, borra temporales y no muestra error al cancelar con Esc.
- **Nunca destruir datos del usuario**: el original solo se borra si el resultado se creó bien; en procesos masivos, primero se muestra el plan y se pide confirmación.
- **Compatibilidad**: AutoCAD 2026 y 2027, Civil 3D 2026 y 2027. Las propiedades de Civil 3D se leen por reflexión o con comprobación, para que la herramienta funcione también en AutoCAD sin Civil 3D.
- **Pruebas con el servidor AutoCAD-MCP en un dibujo NUEVO**, nunca en el DWG del usuario. Antes de usar herramientas riesgosas, comprobar que todos los dibujos abiertos estén guardados.
- **Cierre obligatorio tras cualquier cambio**: actualizar `herramientas.json` y el `README.md` de la herramienta, ejecutar `.\scripts\Actualizar-Indices.ps1` y luego `.\scripts\Verificar-Repo.ps1` antes de hacer commit.

## Estructura de carpetas

| Carpeta | Contenido |
|---|---|
| `DEV/` | Rutinas y plugins agrupados por área (`01_Metrados` a `08_IA`); una subcarpeta por herramienta. Las versiones históricas antiguas viven en el tag de Git `archivo-versiones-lisp`. |
| `Documentation/` | Documentos generales: `GUIA_REPOSITORIO.md`, `DIRECTIVAS.md`, `metrados/`, `normas/`, `datos/` y `plantillas/`. |
| `SKILL/` | Skills reutilizables para agentes (`SKILL/<nombre>/SKILL.md`). |
| `scripts/` | Scripts de mantenimiento (`Actualizar-Indices.ps1`, `Verificar-Repo.ps1`). |

## Plantillas y skills

- LISP: [Documentation/plantillas/LISP](Documentation/plantillas/LISP)
- Plugin .NET: [Documentation/plantillas/PLUGIN_NET](Documentation/plantillas/PLUGIN_NET)
- README de herramienta: [Documentation/plantillas/README_HERRAMIENTA.md](Documentation/plantillas/README_HERRAMIENTA.md)
- Skills: [SKILL/coad-nueva-herramienta/SKILL.md](SKILL/coad-nueva-herramienta/SKILL.md), [SKILL/desarrollar-metrado-partida/SKILL.md](SKILL/desarrollar-metrado-partida/SKILL.md), [SKILL/aprender-casos-de-dibujo/SKILL.md](SKILL/aprender-casos-de-dibujo/SKILL.md) y [SKILL/addproposal/SKILL.md](SKILL/addproposal/SKILL.md)

## Entorno del PC de trabajo y privacidad

- **Repositorio público** en `github.com/EmmanuelJY/CoAD`: **nada de rutas privadas de clientes, nombres de proyectos confidenciales, credenciales ni DWG de proyectos**.
- SDK de .NET 10 en `%LOCALAPPDATA%\Microsoft\dotnet` (agregarlo al `PATH` antes de `Compilar.ps1`).
- Servidor AutoCAD-MCP: AutoCAD 2027 en `http://localhost:7777/mcp`, Civil 3D 2026 en `:7776`. `GET /health` dice qué programa responde.
- `SECURELOAD=1` y sin rutas de confianza: para probar un `.lsp` por MCP, envíalo con `execute_lisp` en **una sola línea** y sin comentarios.
