# CoAD

Rutinas LISP, plugins .NET y herramientas para AutoCAD y Civil 3D, pensadas para agilizar el trabajo de ingeniería (metrados, leyendas, layouts, exportación de imágenes y control de avance).

## Para desarrollar herramientas nuevas

- [INDEX.md](INDEX.md) y [herramientas.json](herramientas.json): qué existe, comandos y prefijos ocupados.
- [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md): reglas para crear rutinas LISP, plugins .NET y otras herramientas.
- [Documentation/plantillas](Documentation/plantillas): plantillas de rutina LISP, plugin .NET y README.
- [CLAUDE.md](CLAUDE.md) y [SKILL](SKILL): contexto para trabajar con Claude.

## Contenido

### `lisp/`: rutinas AutoLISP

| Rutina | Comando(s) | Qué hace |
|---|---|---|
| [EditarHatch](lisp/EditarHatch) | ver README | Edita sombreados (HATCH) con un solo comando y tres modos. |
| [LeyendaGGCOD](lisp/LeyendaGGCOD) | `LEYGG` | Genera la leyenda y los códigos GGCOD por tramo en los layouts. |
| [SyncPlantilla](lisp/SyncPlantilla) | ver README | Vincula cada DWG de metrado con su DWG plantilla. |
| [MTR_DESPIECE](lisp/MTR_DESPIECE) | por script | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES. |
| [PACK_AUTOLISP](lisp/PACK_AUTOLISP) | varios | Colección de rutinas: alcantarillas, layouts, polilíneas, exportación, capas. |

### `plugins/`: plugins .NET (C#)

| Plugin | Qué hace |
|---|---|
| [EstadosCAD](plugins/EstadosCAD) | Paleta para clasificar objetos en grupos y estados To Do / Process / Complete, guardados en el DWG. |
| [ExportarImagenPlugin](plugins/ExportarImagenPlugin) | Exporta la selección o un marco a imagen (`EXPIMG`). |
| [FiltroSel](plugins/FiltroSel) | Versión mejorada de FILTER y QSELECT con casillas, pestañas y búsqueda. |
| [RuedaCAD](plugins/RuedaCAD) | Rueda radial con Tab para lanzar comandos y rutinas LISP. |
| [AutoCAD-MCP](plugins/AutoCAD-MCP) | Servidor MCP dentro de AutoCAD para que Claude lea y modifique el dibujo abierto. |

### `herramientas/`

| Herramienta | Qué hace |
|---|---|
| [ExportarSVG](herramientas/ExportarSVG) | LISP, PowerShell y macros VBA para exportar vistas a SVG/PNG e insertarlas en Excel. |

### `docs/` y `datos/`

- [docs/LeyendasGGCOD](docs/LeyendasGGCOD): convención de leyendas GGCOD.
- [docs/NomenclaturaCapas](docs/NomenclaturaCapas): norma de nomenclatura de capas, catálogo y la rutina `NomCapas.lsp`.
- [datos](datos): tablas CSV de clasificación de unidades y códigos de geología.

## Uso rápido

- **LISP:** `APPLOAD` y carga el `.lsp`, o agrégalo al *Contenido de inicio*.
- **Plugins:** cada uno trae `Compilar.ps1` (requiere el SDK de .NET), que arma el `.bundle`, y `Instalar.bat`, que lo copia a la carpeta `ApplicationPlugins` de Autodesk. Los `.bundle` ya compilados no se guardan en el repositorio.

Compatibilidad general: AutoCAD 2026/2027 y Civil 3D 2026.
