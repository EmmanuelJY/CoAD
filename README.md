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
├─ DEV/             herramientas agrupadas por área: DEV/<área>/<herramienta>/ con su README
│  ├─ 01_Metrados  02_Geologia  03_Layouts  04_Obras_de_arte
│  ├─ 05_Geometria  06_Exportar  07_Productividad  08_IA
│  └─ _versiones   versiones anteriores (no cargar junto a la vigente)
├─ Documentation/   normas, convenciones, directivas, plantillas y tablas de datos (datos/)
├─ SKILL/           skills para Claude
├─ INDEX.md         índice de herramientas en tabla
├─ herramientas.json  manifiesto: comandos, rutas, estado y versión de cada herramienta
└─ CLAUDE.md        guía de entrada para trabajar con Claude
```

`DEV/` y `Documentation/` reflejan las carpetas de trabajo `C:\USUARIO\00_PROJECTS\AUTOCAD\DEV` y `...\DOCUMENTATION`.

## Herramientas

| Área | Herramienta | Comando(s) | Qué hace |
|---|---|---|---|
| 01_Metrados | [SyncPlantilla](DEV/01_Metrados/SyncPlantilla) | `SPL`, `SPLRECARGA` | Sincroniza capas, estilos y el contenido de un recuadro _LAYSINC desde un DWG plantilla, y avisa de cambios. |
| 01_Metrados | [MTR_DESPIECE](DEV/01_Metrados/MTR_DESPIECE) | por script | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES, ejecutado por scripts a traves del MCP. |
| 01_Metrados | [NomCapas](DEV/01_Metrados/NomCapas) | `NCAPA`, `NCCODIGO` | Crea, valida y migra capas segun la norma de nomenclatura de capas para metrados viales. |
| 01_Metrados | [EstadosCAD](DEV/01_Metrados/EstadosCAD) | `ESTADOS`, `ESTTODO` | Paleta acoplable para clasificar objetos en grupos con estados To Do / Process / Complete guardados en el DWG. |
| 02_Geologia | [LeyendaGGCOD](DEV/02_Geologia/LeyendaGGCOD) | `LEYGG` | Coloca el bloque LEYENDA y los bloques GGCOD-N de cada tramo en los layouts TTT-CC segun una tabla TRAMO \| LEYENDA. |
| 03_Layouts | [LayoutsTramo](DEV/03_Layouts/LayoutsTramo) | `LPT` | Genera las laminas de perfil de un tramo alineando los viewports con los puntos COGO creados por PCT. |
| 03_Layouts | [PuntosLayouts](DEV/03_Layouts/PuntosLayouts) | `PCL` | Crea puntos COGO en las progresivas limite de los viewports de cada lamina sobre una polilinea del tramo. |
| 03_Layouts | [PuntosTramos](DEV/03_Layouts/PuntosTramos) | `PCT` | Lee la tabla TRAMO \| INICIO \| FINAL \| DESCRIPTION y crea los puntos COGO limite de viewports de todas las laminas. |
| 03_Layouts | [GraduarViewport](DEV/03_Layouts/GraduarViewport) | `GVP`, `GVPCFG` | Dibuja en papel marcas y textos de abscisas/ordenadas en los lados de los viewports, medidos en el modelo desde un punto base. |
| 03_Layouts | [GirarTextos](DEV/03_Layouts/GirarTextos) | `GIRTXT` | Gira 90 grados cada TEXT/MTEXT respecto a su centro, reduce la altura a 2.5 y lo sube 6 en Y. |
| 03_Layouts | [SelTextosCruce](DEV/03_Layouts/SelTextosCruce) | `SELTXTC` | Selecciona los TEXT/MTEXT que cruzan las lineas o polilineas indicadas y deja la seleccion activa. |
| 03_Layouts | [PuntosExcel](DEV/03_Layouts/PuntosExcel) | `PEX` | Coloca puntos COGO o bloques desde una lista N \| NOMBRE \| UBICACION de Excel, CSV o portapapeles. |
| 04_Obras_de_arte | [Alcantarillas](DEV/04_Obras_de_arte/Alcantarillas) | `RELLALC3`, `HTN` | Juego de rutinas para secciones de alcantarillas: TN, emboquillado, cabezal, rellenos, guias y sombreados por tramos. |
| 04_Obras_de_arte | [SeccionesPerfil](DEV/04_Obras_de_arte/SeccionesPerfil) | `TRSP` | Recorta mallas de perfil (00-MTR-PERF) contra el terreno natural (00-TN) y lineas de corte (00-MTR-M). |
| 05_Geometria | [EditarHatch](DEV/05_Geometria/EditarHatch) | `EDH`, `EDHC` | Cortar, unir y separar sombreados (HATCH) conservando sus propiedades. |
| 05_Geometria | [Polilineas](DEV/05_Geometria/Polilineas) | `EXTSEG`, `TPL` | Edicion de polilineas: extender segmento, recortar por un punto y borde inferior de un conjunto de lineas. |
| 05_Geometria | [LoteRegiones](DEV/05_Geometria/LoteRegiones) | `MARCOS`, `LOTE` | Ejecuta un comando LISP de seleccion por ventana en una serie de marcos de la capa LOTE_MARCOS. |
| 06_Exportar | [ExportarSVG](DEV/06_Exportar/ExportarSVG) | `SVGSEL`, `EXPSVG` | Exporta una seleccion o un marco a SVG, EMF, PNG o JPEG y la inserta en Excel (ExportarSVG.lsp antiguo y ExportarImagen.lsp nuevo). |
| 06_Exportar | [ExportarImagenPlugin](DEV/06_Exportar/ExportarImagenPlugin) | `EXPIMG`, `EXPIMGMARCO` | Version .NET de ExportarImagen.lsp: exporta seleccion o marco a imagen y la envia a Excel. Usa los mismos comandos que el LISP: no cargar ambos. |
| 06_Exportar | [EXPLI](DEV/06_Exportar/EXPLI) | `EXPLI` | Mide y etiqueta polilineas de perfil y exporta sus metrados a CSV (EXP-STC.xlsx de apoyo). |
| 06_Exportar | [ExportarTextosCSV](DEV/06_Exportar/ExportarTextosCSV) | `EXPTXT` | Exporta textos de las capas 00-PGR y 00-MTR a `<dibujo>_TEXTOS.csv`, una linea por seleccion. |
| 07_Productividad | [FiltroSel](DEV/07_Productividad/FiltroSel) | `FSEL`, `FSELR` | Filtro de seleccion con casillas, pestanas por propiedad, busqueda y conteos en vivo (mejora de FILTER y QSELECT). |
| 07_Productividad | [RuedaCAD](DEV/07_Productividad/RuedaCAD) | `WHEEL`, `WHEELOPEN` | Rueda radial con la tecla Tab para lanzar comandos y rutinas LISP segun el contexto. |
| 07_Productividad | [CopyLayers](DEV/07_Productividad/CopyLayers) | `CPL` | Copia, transfiere o respalda objetos filtrados entre capas con seleccion continua. |
| 07_Productividad | [GRAB](DEV/07_Productividad/GRAB) | `GRAB`, `GRABPASOS` | Grabador de pasos: registra comandos, capas y objetos para convertirlos luego en un LISP con Claude. |
| 07_Productividad | [Observacion](DEV/07_Productividad/Observacion) | `OBS` | Bloque de observacion con codigo, estado y nombre, vinculado a un objeto y senalado con flecha. |
| 08_IA | [AutoCAD-MCP](DEV/08_IA/AutoCAD-MCP) | `MCPSTART`, `MCPSTOP` | Servidor MCP dentro de AutoCAD (http://localhost:7777/mcp) para que Claude lea y modifique el dibujo y ejecute LISP. |

Detalle de versiones, estado y prefijos en [INDEX.md](INDEX.md).

## Documentos

- [Documentation/LeyendasGGCOD](Documentation/LeyendasGGCOD): convención de leyendas GGCOD.
- [Documentation/NomenclaturaCapas](Documentation/NomenclaturaCapas): norma de nomenclatura de capas.
- [Documentation/datos](Documentation/datos): CSV de clasificación de unidades y códigos de geología.

## Uso rápido

- **LISP:** `APPLOAD` y carga el `.lsp`, o agrégalo al *Contenido de inicio*.
- **Plugins:** cada uno trae `Compilar.ps1` (requiere el SDK de .NET), que arma el `.bundle`, y `Instalar.bat`, que lo copia a la carpeta `ApplicationPlugins` de Autodesk. Los `.bundle` ya compilados no se guardan en el repositorio.

Compatibilidad general: AutoCAD 2026/2027 y Civil 3D 2026.
