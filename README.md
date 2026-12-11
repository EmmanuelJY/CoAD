# CoAD

Rutinas LISP, plugins .NET y herramientas para AutoCAD y Civil 3D, pensadas para agilizar el trabajo de ingeniería (metrados, leyendas, layouts, exportación de imágenes y control de avance).

## Para desarrollar herramientas nuevas

- [INDEX.md](INDEX.md) y [herramientas.json](herramientas.json): qué existe, comandos y prefijos ocupados.
- [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md): reglas para crear rutinas LISP, plugins .NET y otras herramientas.
- [Documentation/plantillas](Documentation/plantillas): plantillas de rutina LISP, plugin .NET y README.
- [CLAUDE.md](CLAUDE.md) y [SKILL](SKILL): contexto para trabajar con Claude.

## Estructura

```
CoAD/
├─ DEV/             una carpeta por herramienta (LISP, plugin .NET o scripts), cada una con su README
├─ Documentation/   normas, convenciones, directivas, plantillas y tablas de datos (datos/)
├─ SKILL/           skills para Claude
├─ INDEX.md         índice de herramientas en tabla
├─ herramientas.json  manifiesto: comandos, rutas, estado y versión de cada herramienta
└─ CLAUDE.md        guía de entrada para trabajar con Claude
```

`DEV/` y `Documentation/` reflejan las carpetas de trabajo `C:\USUARIO\00_PROJECTS\AUTOCAD\DEV` y `...\DOCUMENTATION`.

## Herramientas

| Herramienta | Tipo | Comando(s) | Qué hace |
|---|---|---|---|
| [EditarHatch](DEV/EditarHatch) | LISP | `EDH` | Corta, une y separa sombreados conservando sus propiedades. |
| [LeyendaGGCOD](DEV/LeyendaGGCOD) | LISP | `LEYGG` | Genera la leyenda y los códigos GGCOD por tramo en los layouts. |
| [SyncPlantilla](DEV/SyncPlantilla) | LISP | `SPL` | Vincula cada DWG de metrado con su DWG plantilla. |
| [NomCapas](DEV/NomCapas) | LISP | `NCAPA` | Capas según la norma de nomenclatura para metrados viales. |
| [MTR_DESPIECE](DEV/MTR_DESPIECE) | LISP + PowerShell | por script | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES. |
| [PACK_AUTOLISP](DEV/PACK_AUTOLISP) | Colección LISP | varios | Rutinas sueltas: alcantarillas, layouts, polilíneas, exportación, capas. |
| [ExportarSVG](DEV/ExportarSVG) | LISP + PowerShell + VBA | `SVGSEL`, `EXPIMG` | Exporta vistas a SVG/PNG y las inserta en Excel. |
| [EstadosCAD](DEV/EstadosCAD) | Plugin .NET | `ESTADOS` | Paleta de grupos y estados To Do / Process / Complete guardados en el DWG. |
| [ExportarImagenPlugin](DEV/ExportarImagenPlugin) | Plugin .NET | `EXPIMG` | Versión .NET de ExportarImagen. |
| [FiltroSel](DEV/FiltroSel) | Plugin .NET | `FSEL` | Versión mejorada de FILTER y QSELECT con casillas, pestañas y búsqueda. |
| [RuedaCAD](DEV/RuedaCAD) | Plugin .NET | `WHEEL` | Rueda radial con Tab para lanzar comandos y rutinas LISP. |
| [AutoCAD-MCP](DEV/AutoCAD-MCP) | Plugin .NET | `MCPSTATUS` | Servidor MCP dentro de AutoCAD para que Claude lea y modifique el dibujo abierto. |

Detalle de versiones, estado y prefijos en [INDEX.md](INDEX.md).

## Documentos

- [Documentation/LeyendasGGCOD](Documentation/LeyendasGGCOD): convención de leyendas GGCOD.
- [Documentation/NomenclaturaCapas](Documentation/NomenclaturaCapas): norma de nomenclatura de capas.
- [Documentation/datos](Documentation/datos): CSV de clasificación de unidades y códigos de geología.

## Uso rápido

- **LISP:** `APPLOAD` y carga el `.lsp`, o agrégalo al *Contenido de inicio*.
- **Plugins:** cada uno trae `Compilar.ps1` (requiere el SDK de .NET), que arma el `.bundle`, y `Instalar.bat`, que lo copia a la carpeta `ApplicationPlugins` de Autodesk. Los `.bundle` ya compilados no se guardan en el repositorio.

Compatibilidad general: AutoCAD 2026/2027 y Civil 3D 2026.
