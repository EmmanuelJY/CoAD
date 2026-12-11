# Índice de herramientas CoAD

Resumen de [herramientas.json](herramientas.json) (la fuente es el JSON: si no coinciden, manda el JSON). Estados: **estable** probado en AutoCAD · **beta** probado en parte · **sin-probar** · **legado** se conserva, no se mantiene.

Actualizado: 2026-12-11.

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [EditarHatch](DEV/EditarHatch) | LISP | — | sin-probar | `EDH` | `EDH`, `EDHC`, `EDHU`, `EDHS` | Corta, une y separa sombreados conservando sus propiedades. |
| [LeyendaGGCOD](DEV/LeyendaGGCOD) | LISP | 1.3 | estable | `LG` | `LEYGG` | Leyenda y bloques GGCOD por tramo en los layouts TTT-CC. |
| [SyncPlantilla](DEV/SyncPlantilla) | LISP | v6 | sin-probar | `SP` | `SPL`, `SPLCAJA`, `SPLINFO`, `SPLLOTE` | Sincroniza capas, estilos y un recuadro con un DWG plantilla. |
| [MTR_DESPIECE](DEV/MTR_DESPIECE) | Script LISP + PS | — | beta | `MTR` | por script (`run_b.ps1`) | Despiece de concreto y encofrado de estribos (MTR-PUENTES). |
| [PACK_AUTOLISP](DEV/PACK_AUTOLISP) | Colección | — | legado | varios | `CPL`, `TRSP`, `LPT`, `RELLALC`… | Rutinas sueltas por tema; ver su README. |
| [NomCapas](DEV/NomCapas) | LISP | v2 | sin-probar | `NC` | `NCAPA`, `NCVAL`, `NCMIGRAR`, `NCMETRAR` | Capas según la norma de nomenclatura para metrados viales. |
| [ExportarSVG](DEV/ExportarSVG) | LISP + PS + VBA | — | beta | `ESV` / `EIM` | `SVGSEL`, `EXPIMG`, `EXPIMGCFG` | Exporta selección o marco a SVG/EMF/PNG/JPEG y a Excel. |
| [EstadosCAD](DEV/EstadosCAD) | Plugin .NET | 1.0.0 | estable | `EST` | `ESTADOS`, `ESTTODO`, `ESTCOMPLETO`, `ESTAYUDA` | Paleta de grupos y estados To Do / Process / Complete en el DWG. |
| [ExportarImagenPlugin](DEV/ExportarImagenPlugin) | Plugin .NET | 1.0.0 | beta | `EXPIMG` | `EXPIMG`, `EXPIMGCFG` | Versión .NET de ExportarImagen (mismos comandos: no cargar ambos). |
| [FiltroSel](DEV/FiltroSel) | Plugin .NET | 1.0.0 | beta | `FSEL` | `FSEL`, `FSELR` | Filtro de selección con casillas, búsqueda y conteos en vivo. |
| [RuedaCAD](DEV/RuedaCAD) | Plugin .NET | 2.2.0 | estable | `WHEEL` | `WHEEL`, `WHEELCFG`, `WHEELHELP` | Rueda radial con Tab para lanzar comandos y LISP. |
| [AutoCAD-MCP](DEV/AutoCAD-MCP) | Plugin .NET | 1.1.1 | estable | `MCP` | `MCPSTATUS`, `MCPLOG` | Servidor MCP dentro de AutoCAD para que Claude trabaje en el dibujo. |

## Documentos generales

| Documento | Contenido |
|---|---|
| [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md) | Reglas para crear y modificar herramientas. |
| [Documentation/PROPUESTAS_CONTEXTO.md](Documentation/PROPUESTAS_CONTEXTO.md) | Propuestas para organizar mejor el repositorio y el contexto. |
| [Documentation/LeyendasGGCOD](Documentation/LeyendasGGCOD) | Convención de leyendas geológicas GGCOD. |
| [Documentation/NomenclaturaCapas](Documentation/NomenclaturaCapas) | Norma de nomenclatura de capas (el catálogo y las equivalencias CSV están junto a la rutina en `DEV/NomCapas`). |
| [Documentation/datos](Documentation/datos) | CSV de clasificación de unidades y códigos de geología. |

## Prefijos ocupados

`EDH` `LG` `SP` `MTR` `NC` `ESV` `EIM` `EST` `EXPIMG` `FSEL` `WHEEL` `MCP` y los comandos de PACK_AUTOLISP. Antes de crear un comando nuevo, buscarlo en `herramientas.json`.
