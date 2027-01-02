# CoAD

Rutinas LISP, plugins .NET y herramientas para AutoCAD y Civil 3D, pensadas para agilizar el trabajo de ingeniería (metrados, leyendas, layouts, exportación de imágenes y control de avance).

## Para empezar y desarrollar herramientas nuevas

- [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md): guía de funcionamiento, estructura, scripts y flujo con Git.
- [INDEX.md](INDEX.md) y [herramientas.json](herramientas.json): qué existe, comandos y prefijos ocupados.
- [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md): reglas para crear rutinas LISP, plugins .NET y otras herramientas.
- [Documentation/plantillas](Documentation/plantillas): plantillas de rutina LISP, plugin .NET y README.
- [AGENTS.md](AGENTS.md) (referenciado desde [CLAUDE.md](CLAUDE.md)) y [SKILL](SKILL): contexto para trabajar con agentes de IA.

## Estructura

```
CoAD/
├─ DEV/               herramientas agrupadas por área: DEV/<área>/<herramienta>/ con su README
│  ├─ 01_Metrados  02_Geologia  03_Layouts  04_Obras_de_arte
│  └─ 05_Geometria  06_Exportar  07_Productividad  08_IA
├─ Documentation/     guía del repo, directivas, metrados/, normas/, datos/ y plantillas/
├─ SKILL/             skills reutilizables para agentes de IA
├─ scripts/           automatización: Actualizar-Indices.ps1 y Verificar-Repo.ps1
├─ herramientas.json  fuente única de verdad: comandos, rutas, estado y versión
├─ INDEX.md           índice en tabla (generado desde herramientas.json)
└─ AGENTS.md          guía de entrada para agentes de IA (CLAUDE.md apunta aquí)
```

Las versiones históricas antiguas de rutinas LISP se conservan en el tag de Git `archivo-versiones-lisp`.

## Herramientas

<!-- INICIO_TABLA_HERRAMIENTAS -->
| Área | Herramienta | Comando(s) | Qué hace |
|---|---|---|---|
| 01_Metrados | [SyncPlantilla](DEV/01_Metrados/SyncPlantilla) | `SPL`, `SPLRECARGA`… | Sincroniza capas, estilos y el contenido de un recuadro _LAYSINC desde un DWG plantilla, y avisa de cambios. |
| 01_Metrados | [MTR_DESPIECE](DEV/01_Metrados/MTR_DESPIECE) | por script (`run_b.ps1`) | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES, ejecutado por scripts a traves del MCP. |
| 01_Metrados | [NomCapas](DEV/01_Metrados/NomCapas) | `NCAPA`, `NCCODIGO`… | Crea, valida y migra capas segun la norma de nomenclatura de capas para metrados viales. |
| 01_Metrados | [VinculosMetradoExcel](DEV/01_Metrados/VinculosMetradoExcel) | `Pestana MLINK · Metrados (Excel)`, `VMX.PANEL`… | MLINK Excel (VinculosMetradoExcel, Excel-DNA .NET 8) bilateral y Multi-DWG con AutoCAD / Civil 3D: panel lateral con pestanas Celda, Notas e Indice (cambio con un clic); objetos vinculados elegidos a mano con valor, comentario y aviso de objetos ocultos (sin sistema de reglas por criterio desde 0.8.1); revision por estados de celda (Pendiente, Por verificar, Observada, Corregida, Aprobada, No aplica) con un solo estado por celda y grupos que reunen otros grupos, en vista completa o compacta; notas opcionales con titulo, categoria, propiedades tipo Notion y editor de Markdown en vivo (los comentarios pasan a notas); ventana Rangos de partida y perfiles de planilla; formula con asistencia, copiar/pegar metadatos, Guia fila/col, Procesar objetos, Reporte por secciones, MCP en :7791 y CLI VmxLote. |
| 01_Metrados | [EstadosCAD](DEV/01_Metrados/EstadosCAD) | `ESTADOS`, `ESTTODO`… | Paleta acoplable para clasificar objetos en grupos con estados To Do / Process / Complete guardados en el DWG. |
| 01_Metrados | [VinculosMetrado](DEV/01_Metrados/VinculosMetrado) | `MLINK`, `MLINKCELDAS`… | MLINK CAD (VinculosMetrado): aplicacion independiente y conector Multi-DWG para AutoCAD / Civil 3D (2024-2027) que vincula celdas de Excel de metrados con objetos de uno o varios DWG, diagnostica elementos ocultos (HIDEOBJECTS, capas apagadas o inutilizadas, borrados) con opcion de mostrarlos, soporta reconocimiento personalizado de partidas (PartidaManual y PerfilMetrado), paletas MLINKSEC/VMTSEC y MLINKREV/VMTREV con doble clic, re-clic en misma fila y coloreado visual no destructivo (overrule), y modo headless VMTVOLCAR. |
| 01_Metrados | [MetradoPerfilado](DEV/01_Metrados/MetradoPerfilado) | `MPF`, `MPFLOTE`… | Dibuja el metrado de perfilado y compactado en zona de corte (210.A) en secciones transversales desde un archivo de datos: trazo de subrasante en corte y marco de estado por seccion (CONFORME, REVISAR, ERROR), en el dibujo abierto o por lote sobre copias, y control de longitudes. Con MPFMEJ, sombrea y anota el corte por mejoramiento bajo la subrasante. |
| 02_Geologia | [LeyendaGGCOD](DEV/02_Geologia/LeyendaGGCOD) | `LEYGG` | Coloca el bloque LEYENDA y los bloques GGCOD-N de cada tramo en los layouts TTT-CC segun una tabla TRAMO \| LEYENDA. |
| 03_Layouts | [LayoutPlotStyle](DEV/03_Layouts/LayoutPlotStyle) | `LPS`, `-LPS`… | Cambia la tabla de estilos de trazado (CTB/STB) de varios layouts a la vez y guarda perfiles reutilizables. |
| 03_Layouts | [LayoutsTramo](DEV/03_Layouts/LayoutsTramo) | `LPT` | Genera las laminas de perfil de un tramo alineando los viewports con los puntos COGO creados por PCT. |
| 03_Layouts | [PuntosLayouts](DEV/03_Layouts/PuntosLayouts) | `PCL` | Crea puntos COGO en las progresivas limite de los viewports de cada lamina sobre una polilinea del tramo. |
| 03_Layouts | [PuntosTramos](DEV/03_Layouts/PuntosTramos) | `PCT` | Lee la tabla TRAMO \| INICIO \| FINAL \| DESCRIPTION y crea los puntos COGO limite de viewports de todas las laminas. |
| 03_Layouts | [GraduarViewport](DEV/03_Layouts/GraduarViewport) | `GVP`, `GVPCFG` | Dibuja en papel marcas y textos de abscisas/ordenadas en los lados de los viewports, medidos en el modelo desde un punto base. |
| 03_Layouts | [GirarTextos](DEV/03_Layouts/GirarTextos) | `GIRTXT` | Gira 90 grados cada TEXT/MTEXT respecto a su centro, reduce la altura a 2.5 y lo sube 6 en Y. |
| 03_Layouts | [SelTextosCruce](DEV/03_Layouts/SelTextosCruce) | `SELTXTC` | Selecciona los TEXT/MTEXT que cruzan las lineas o polilineas indicadas y deja la seleccion activa. |
| 03_Layouts | [PuntosExcel](DEV/03_Layouts/PuntosExcel) | `PEX` | Coloca puntos COGO o bloques desde una lista N \| NOMBRE \| UBICACION de Excel, CSV o portapapeles. |
| 04_Obras_de_arte | [PrepMetradoAlc](DEV/04_Obras_de_arte/PrepMetradoAlc) | `PMA`, `PMACAPAS`… | Prepara y dibuja el metrado de corte y relleno en secciones de alcantarillas: capas de las 12 areas de tierras y las de emboquillado de piedra (613.B), lineas base, recintos con rotulo y hatch, cota de longitud, codigos de entrada y salida, limite superior del relleno con bloque dinamico, recuadro de estado por seccion y control de areas. |
| 04_Obras_de_arte | [Alcantarillas](DEV/04_Obras_de_arte/Alcantarillas) | `RELLALC3`, `HTN`… | Juego de rutinas para secciones de alcantarillas: TN, emboquillado, cabezal, rellenos, guias y sombreados por tramos. |
| 04_Obras_de_arte | [SeccionesPerfil](DEV/04_Obras_de_arte/SeccionesPerfil) | `TRSP` | Recorta mallas de perfil (00-MTR-PERF) contra el terreno natural (00-TN) y lineas de corte (00-MTR-M). |
| 04_Obras_de_arte | [HatchMuros](DEV/04_Obras_de_arte/HatchMuros) | `HMU`, `HMUPREP`… | Sombreado de corte y relleno de muros en secciones transversales: reconoce muro, corte, etiqueta y cotas, los pasa a capas de metrado, extiende el corte al pavimento, colorea marcos y reporta areas por muro. |
| 05_Geometria | [EditarHatch](DEV/05_Geometria/EditarHatch) | `EDH`, `EDHC`… | Cortar, unir y separar sombreados (HATCH) conservando sus propiedades. |
| 05_Geometria | [Polilineas](DEV/05_Geometria/Polilineas) | `EXTSEG`, `TPL`… | Edicion de polilineas: extender segmento, recortar por un punto y borde inferior de un conjunto de lineas. |
| 05_Geometria | [LoteRegiones](DEV/05_Geometria/LoteRegiones) | `MARCOS`, `LOTE` | Ejecuta un comando LISP de seleccion por ventana en una serie de marcos de la capa LOTE_MARCOS. |
| 06_Exportar | [ExportarSVG](DEV/06_Exportar/ExportarSVG) | `SVGSEL`, `EXPSVG`… | Exporta una seleccion o un marco a SVG, EMF, PNG o JPEG y la inserta en Excel (ExportarSVG.lsp antiguo y ExportarImagen.lsp nuevo). |
| 06_Exportar | [ExportarImagenPlugin](DEV/06_Exportar/ExportarImagenPlugin) | `EXPIMG`, `EXPIMGMARCO`… | Version .NET de ExportarImagen.lsp: exporta seleccion o marco a imagen y la envia a Excel. Usa los mismos comandos que el LISP: no cargar ambos. |
| 06_Exportar | [EXPLI](DEV/06_Exportar/EXPLI) | `EXPLI` | Mide y etiqueta polilineas de perfil y exporta sus metrados a CSV (EXP-STC.xlsx de apoyo). |
| 06_Exportar | [ExportarTextosCSV](DEV/06_Exportar/ExportarTextosCSV) | `EXPTXT` | Exporta textos de las capas 00-PGR y 00-MTR a <dibujo>_TEXTOS.csv, una linea por seleccion. |
| 06_Exportar | [ExportarDatos](DEV/06_Exportar/ExportarDatos) | `EXD`, `EXDLOTES`… | Exporta datos de objetos (AutoCAD y Civil 3D) a CSV, Excel, JSON o tabla, por conjunto o por lotes, con columnas filtradas, procesos por lote, acciones (colores, capa, multileader, LISP) y plantillas; ventana independiente WPF con vista previa en vivo y panel de ejecución rápida en la pestaña CoAD de la cinta. |
| 07_Productividad | [FiltroSel](DEV/07_Productividad/FiltroSel) | `FSEL`, `FSELR`… | Filtro de seleccion con casillas, pestanas por propiedad, busqueda y conteos en vivo, y ventana independiente que filtra lo que se selecciona (mejora de FILTER y QSELECT). |
| 07_Productividad | [RuedaCAD](DEV/07_Productividad/RuedaCAD) | `WHEEL`, `WHEELOPEN`… | Rueda radial con la tecla Tab para lanzar comandos y rutinas LISP segun el contexto. |
| 07_Productividad | [CopyLayers](DEV/07_Productividad/CopyLayers) | `CPL` | Copia, transfiere o respalda objetos filtrados entre capas con seleccion continua. |
| 07_Productividad | [GRAB](DEV/07_Productividad/GRAB) | `GRAB`, `GRABPASOS` | Grabador de pasos: registra comandos, capas y objetos para convertirlos luego en un LISP con Claude. |
| 07_Productividad | [Observacion](DEV/07_Productividad/Observacion) | `OBS` | Bloque de observacion con codigo, estado y nombre, vinculado a un objeto y senalado con flecha. |
| 07_Productividad | [LispManager](DEV/07_Productividad/LispManager) | `LSM`, `LSMSCAN`… | Panel acoplable y panel de cinta que listan las rutinas LISP y sus comandos, marcan las nuevas y actualizadas y permiten cargarlas y ejecutarlas. |
| 07_Productividad | [MediaRibbon](DEV/07_Productividad/MediaRibbon) | `MEDIA`, `MEDIAOPEN`… | Controla desde la cinta la musica que suena en Windows (YouTube Music en el navegador y otros programas). |
| 07_Productividad | [PanelSpotify](DEV/07_Productividad/PanelSpotify) | `SPOTIFY`, `SPOTIFYPLAY`… | Reproduce Spotify Premium dentro de AutoCAD: minirreproductor en una pestana de la cinta y panel acoplable con biblioteca, busqueda y cola. |
| 08_IA | [Civil3D-MCP](DEV/08_IA/Civil3D-MCP) | `C3MSTART`, `C3MSTOP`… | Servidor MCP dentro de Civil 3D (localhost:7786/mcp en 2026) para que un agente de IA consulte, cree y edite puntos, superficies, ejes, perfiles, corredores, secciones, volumenes y redes, y llame al resto de la API. |
| 08_IA | [AutoCAD-MCP](DEV/08_IA/AutoCAD-MCP) | `MCPSTART`, `MCPSTOP`… | Servidor MCP dentro de AutoCAD (Streamable HTTP en localhost:7777/mcp y puente stdio) para que cualquier agente de IA (Antigravity, Claude, Cursor, VS Code, etc.) lea/modifique el dibujo y ejecute LISP. |
<!-- FIN_TABLA_HERRAMIENTAS -->

Detalle de versiones, estado y prefijos en [INDEX.md](INDEX.md).

## Documentos

- [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md): guía de funcionamiento y administración del repositorio.
- [Documentation/metrados](Documentation/metrados): directivas generales y por partida para metrados.
- [Documentation/normas/LeyendasGGCOD](Documentation/normas/LeyendasGGCOD): convención de leyendas GGCOD.
- [Documentation/normas/NomenclaturaCapas](Documentation/normas/NomenclaturaCapas): norma de nomenclatura de capas.
- [Documentation/datos](Documentation/datos): CSV de clasificación de unidades y códigos de geología.

## Uso rápido

- **LISP:** `APPLOAD` y carga el `.lsp`, o agrégalo al *Contenido de inicio*.
- **Plugins:** cada uno trae `Compilar.ps1` (requiere el SDK de .NET), que arma el `.bundle`, y `Instalar.bat`, que lo copia a la carpeta `ApplicationPlugins` de Autodesk. Los `.bundle` ya compilados no se guardan en el repositorio.

Compatibilidad general: AutoCAD 2026/2027 y Civil 3D 2026.
