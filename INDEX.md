# Índice de herramientas CoAD

Resumen de [herramientas.json](herramientas.json) (la fuente es el JSON: si no coinciden, manda el JSON). Estados: **estable** probado en AutoCAD · **beta** probado en parte · **sin-probar** · **legado** se conserva, no se mantiene.

Actualizado: 2026-12-11.

### 01 Metrados: Metrados, plantillas y control de avance

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [SyncPlantilla](DEV/01_Metrados/SyncPlantilla) | LISP | v6 | sin-probar | `SP` | `SPL`, `SPLCAJA`, `SPLINFO`, `SPLLOTE` | Sincroniza capas, estilos y un recuadro con un DWG plantilla. |
| [MTR_DESPIECE](DEV/01_Metrados/MTR_DESPIECE) | Script LISP + PS | — | beta | `MTR` | por script (`run_b.ps1`) | Despiece de concreto y encofrado de estribos (MTR-PUENTES). |
| [NomCapas](DEV/01_Metrados/NomCapas) | LISP | v2 | sin-probar | `NC` | `NCAPA`, `NCVAL`, `NCMIGRAR`, `NCMETRAR` | Capas según la norma de nomenclatura para metrados viales. |
| [EstadosCAD](DEV/01_Metrados/EstadosCAD) | Plugin .NET | 1.0.0 | estable | `EST` | `ESTADOS`, `ESTTODO`, `ESTCOMPLETO`, `ESTAYUDA` | Paleta de grupos y estados To Do / Process / Complete en el DWG. |

### 02 Geologia: Leyendas y codigos geologicos

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [LeyendaGGCOD](DEV/02_Geologia/LeyendaGGCOD) | LISP | 1.3 | estable | `LG` | `LEYGG` | Leyenda y bloques GGCOD por tramo en los layouts TTT-CC. |

### 03 Layouts: Laminas, viewports y puntos de layout

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [LayoutsTramo](DEV/03_Layouts/LayoutsTramo) | LISP | — | sin-probar | — | `LPT` | Genera las laminas de perfil de un tramo alineando los viewports con los puntos COGO creados por PCT. |
| [PuntosLayouts](DEV/03_Layouts/PuntosLayouts) | LISP | — | sin-probar | — | `PCL` | Crea puntos COGO en las progresivas limite de los viewports de cada lamina sobre una polilinea del tramo. |
| [PuntosTramos](DEV/03_Layouts/PuntosTramos) | LISP | — | sin-probar | — | `PCT` | Lee la tabla TRAMO \| INICIO \| FINAL \| DESCRIPTION y crea los puntos COGO limite de viewports de todas las laminas. |
| [GraduarViewport](DEV/03_Layouts/GraduarViewport) | LISP | — | sin-probar | — | `GVP`, `GVPCFG` | Dibuja en papel marcas y textos de abscisas/ordenadas en los lados de los viewports, medidos en el modelo desde un punto base. |
| [GirarTextos](DEV/03_Layouts/GirarTextos) | LISP | — | sin-probar | — | `GIRTXT` | Gira 90 grados cada TEXT/MTEXT respecto a su centro, reduce la altura a 2.5 y lo sube 6 en Y. |
| [SelTextosCruce](DEV/03_Layouts/SelTextosCruce) | LISP | — | sin-probar | — | `SELTXTC` | Selecciona los TEXT/MTEXT que cruzan las lineas o polilineas indicadas y deja la seleccion activa. |
| [PuntosExcel](DEV/03_Layouts/PuntosExcel) | LISP | — | sin-probar | — | `PEX` | Coloca puntos COGO o bloques desde una lista N \| NOMBRE \| UBICACION de Excel, CSV o portapapeles. |

### 04 Obras_de_arte: Alcantarillas y secciones de perfil

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [Alcantarillas](DEV/04_Obras_de_arte/Alcantarillas) | Colección LISP | — | sin-probar | — | `RELLALC3`, `HTN`, `EXTTN`, `COMPEMBO`… | Juego de rutinas para secciones de alcantarillas: TN, emboquillado, cabezal, rellenos, guias y sombreados por tramos. |
| [SeccionesPerfil](DEV/04_Obras_de_arte/SeccionesPerfil) | LISP | — | sin-probar | — | `TRSP` | Recorta mallas de perfil (00-MTR-PERF) contra el terreno natural (00-TN) y lineas de corte (00-MTR-M). |

### 05 Geometria: Edicion de sombreados, polilineas y regiones

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [EditarHatch](DEV/05_Geometria/EditarHatch) | LISP | — | sin-probar | `EDH` | `EDH`, `EDHC`, `EDHU`, `EDHS` | Corta, une y separa sombreados conservando sus propiedades. |
| [Polilineas](DEV/05_Geometria/Polilineas) | Colección LISP | — | sin-probar | — | `EXTSEG`, `TPL`, `BORDEINF` | Edicion de polilineas: extender segmento, recortar por un punto y borde inferior de un conjunto de lineas. |
| [LoteRegiones](DEV/05_Geometria/LoteRegiones) | LISP | — | sin-probar | `LOTE` | `MARCOS`, `LOTE` | Ejecuta un comando LISP de seleccion por ventana en una serie de marcos de la capa LOTE_MARCOS. |

### 06 Exportar: Exportacion a imagen, CSV y Excel

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [ExportarSVG](DEV/06_Exportar/ExportarSVG) | LISP + PS + VBA | — | beta | `ESV` / `EIM` | `SVGSEL`, `EXPIMG`, `EXPIMGCFG` | Exporta selección o marco a SVG/EMF/PNG/JPEG y a Excel. |
| [ExportarImagenPlugin](DEV/06_Exportar/ExportarImagenPlugin) | Plugin .NET | 1.0.0 | beta | `EXPIMG` | `EXPIMG`, `EXPIMGCFG` | Versión .NET de ExportarImagen (mismos comandos: no cargar ambos). |
| [EXPLI](DEV/06_Exportar/EXPLI) | LISP | — | sin-probar | — | `EXPLI` | Mide y etiqueta polilineas de perfil y exporta sus metrados a CSV (EXP-STC.xlsx de apoyo). |
| [ExportarTextosCSV](DEV/06_Exportar/ExportarTextosCSV) | LISP | — | sin-probar | — | `EXPTXT` | Exporta textos de las capas 00-PGR y 00-MTR a `<dibujo>_TEXTOS.csv`, una linea por seleccion. |
| [ExportarDatos](DEV/06_Exportar/ExportarDatos) | Plugin .NET | 1.2.0 | beta | `EXD` | `EXD`, `EXDLOTES`, `EXDCONJUNTO`, `EXDPROBAR`, `EXDAYUDA` | Exporta datos de objetos a CSV/Excel/JSON/tabla por conjunto o lotes, con plantillas, acciones y LISP; paleta y panel de ejecución rápida en la pestaña CoAD. |

### 07 Productividad: Interfaz, seleccion, capas y grabacion

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [FiltroSel](DEV/07_Productividad/FiltroSel) | Plugin .NET | 1.0.0 | beta | `FSEL` | `FSEL`, `FSELR` | Filtro de selección con casillas, búsqueda y conteos en vivo. |
| [RuedaCAD](DEV/07_Productividad/RuedaCAD) | Plugin .NET | 2.2.0 | estable | `WHEEL` | `WHEEL`, `WHEELCFG`, `WHEELHELP` | Rueda radial con Tab para lanzar comandos y LISP. |
| [CopyLayers](DEV/07_Productividad/CopyLayers) | LISP | — | sin-probar | — | `CPL` | Copia, transfiere o respalda objetos filtrados entre capas con seleccion continua. |
| [GRAB](DEV/07_Productividad/GRAB) | LISP | — | sin-probar | `GRAB` | `GRAB`, `GRABPASOS` | Grabador de pasos: registra comandos, capas y objetos para convertirlos luego en un LISP con Claude. |
| [Observacion](DEV/07_Productividad/Observacion) | LISP | — | sin-probar | `OBS` | `OBS` | Bloque de observacion con codigo, estado y nombre, vinculado a un objeto y senalado con flecha. |

### 08 IA: Integracion con Claude (MCP)

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [AutoCAD-MCP](DEV/08_IA/AutoCAD-MCP) | Plugin .NET | 1.1.1 | estable | `MCP` | `MCPSTATUS`, `MCPLOG` | Servidor MCP dentro de AutoCAD para que Claude trabaje en el dibujo. |

Las versiones anteriores están en [DEV/_versiones](DEV/_versiones); no se cargan junto a la vigente.

## Documentos generales

| Documento | Contenido |
|---|---|
| [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md) | Reglas para crear y modificar herramientas. |
| [Documentation/PROPUESTAS_CONTEXTO.md](Documentation/PROPUESTAS_CONTEXTO.md) | Propuestas para organizar mejor el repositorio y el contexto. |
| [Documentation/LeyendasGGCOD](Documentation/LeyendasGGCOD) | Convención de leyendas geológicas GGCOD. |
| [Documentation/NomenclaturaCapas](Documentation/NomenclaturaCapas) | Norma de nomenclatura de capas (el catálogo y las equivalencias CSV están junto a la rutina en `DEV/01_Metrados/NomCapas`). |
| [Documentation/datos](Documentation/datos) | CSV de clasificación de unidades y códigos de geología. |

## Prefijos ocupados

`EDH` `LG` `SP` `MTR` `NC` `ESV` `EIM` `EST` `EXPIMG` `FSEL` `WHEEL` `MCP` `LOTE` `GRAB` `OBS` y los comandos de cada rutina LISP. Antes de crear un comando nuevo, buscarlo en `herramientas.json`.
