# Índice de herramientas CoAD

Resumen generado automáticamente desde [herramientas.json](herramientas.json) mediante `scripts/Actualizar-Indices.ps1` (si no coinciden, manda el JSON). Estados: **estable** probado en AutoCAD · **beta** probado en parte · **sin-probar** · **legado** se conserva, no se mantiene.

Actualizado: 2026-12-30.

### 01 Metrados: Metrados, plantillas y control de avance

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [SyncPlantilla](DEV/01_Metrados/SyncPlantilla) | LISP | v6 | sin-probar | `SP` | `SPL`, `SPLRECARGA`, `SPLMODO`, `SPLCAJA`… | Sincroniza capas, estilos y el contenido de un recuadro _LAYSINC desde un DWG plantilla, y avisa de cambios. |
| [MTR_DESPIECE](DEV/01_Metrados/MTR_DESPIECE) | Script LISP + PS | — | beta | `MTR` | por script (`run_b.ps1`) | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES, ejecutado por scripts a traves del MCP. |
| [NomCapas](DEV/01_Metrados/NomCapas) | LISP | v2 | sin-probar | `NC` | `NCAPA`, `NCCODIGO`, `NCLISTA`, `NCMETRAR`… | Crea, valida y migra capas segun la norma de nomenclatura de capas para metrados viales. |
| [VinculosMetradoExcel](DEV/01_Metrados/VinculosMetradoExcel) | Complemento de Excel | 0.9.4 | beta | `VMX` | `Pestana MLINK · Metrados (Excel)`, `VMX.PANEL`, `VMX.ANALIZAR`, `VMX.IR`… | MLINK Excel (VinculosMetradoExcel, Excel-DNA .NET 8) bilateral y Multi-DWG con AutoCAD / Civil 3D: panel lateral con pestanas Celda, Notas e Indice (cambio con un clic); objetos vinculados elegidos a mano con valor, comentario y aviso de objetos ocultos (sin sistema de reglas por criterio desde 0.8.1); revision por estados de celda (Pendiente, Por verificar, Observada, Corregida, Aprobada, No aplica) con un solo estado por celda y grupos que reunen otros grupos, en vista completa o compacta; notas opcionales con titulo, categoria, propiedades tipo Notion y editor de Markdown en vivo (los comentarios pasan a notas); ventana Rangos de partida y perfiles de planilla; formula con asistencia, copiar/pegar metadatos, Guia fila/col, Procesar objetos, Reporte por secciones, MCP en :7791 y CLI VmxLote. |
| [EstadosCAD](DEV/01_Metrados/EstadosCAD) | Plugin .NET | 1.0.0 | estable | `EST` | `ESTADOS`, `ESTTODO`, `ESTPROCESO`, `ESTCOMPLETO`… | Paleta acoplable para clasificar objetos en grupos con estados To Do / Process / Complete guardados en el DWG. |
| [VinculosMetrado](DEV/01_Metrados/VinculosMetrado) | Plugin .NET | 0.7.4 | beta | `VMT` | `MLINK`, `MLINKCELDAS`, `MLINKAGREGAR`, `MLINKLIMPIAR`… | MLINK CAD (VinculosMetrado): aplicacion independiente y conector Multi-DWG para AutoCAD / Civil 3D (2024-2027) que vincula celdas de Excel de metrados con objetos de uno o varios DWG, diagnostica elementos ocultos (HIDEOBJECTS, capas apagadas o inutilizadas, borrados) con opcion de mostrarlos, soporta reconocimiento personalizado de partidas (PartidaManual y PerfilMetrado), paletas MLINKSEC/VMTSEC y MLINKREV/VMTREV con doble clic, re-clic en misma fila y coloreado visual no destructivo (overrule), y modo headless VMTVOLCAR. |
| [MetradoPerfilado](DEV/01_Metrados/MetradoPerfilado) | LISP | 1.4 | beta | `MPF` | `MPF`, `MPFLOTE`, `MPFCAMBIA`, `MPFCONTROL`… | Dibuja el metrado de perfilado y compactado en zona de corte (210.A) en secciones transversales desde un archivo de datos: trazo de subrasante en corte y marco de estado por seccion (CONFORME, REVISAR, ERROR), en el dibujo abierto o por lote sobre copias, y control de longitudes. Con MPFMEJ, sombrea y anota el corte por mejoramiento bajo la subrasante. |

### 02 Geologia: Leyendas y codigos geologicos

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [LeyendaGGCOD](DEV/02_Geologia/LeyendaGGCOD) | LISP | 1.3 | estable | `LG` | `LEYGG` | Coloca el bloque LEYENDA y los bloques GGCOD-N de cada tramo en los layouts TTT-CC segun una tabla TRAMO \| LEYENDA. |

### 03 Layouts: Laminas, viewports y puntos de layout

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [LayoutPlotStyle](DEV/03_Layouts/LayoutPlotStyle) | LISP | 1.1 | sin-probar | `LPS` | `LPS`, `-LPS`, `LPSHELP` | Cambia la tabla de estilos de trazado (CTB/STB) de varios layouts a la vez y guarda perfiles reutilizables. |
| [LayoutsTramo](DEV/03_Layouts/LayoutsTramo) | LISP | — | sin-probar | — | `LPT` | Genera las laminas de perfil de un tramo alineando los viewports con los puntos COGO creados por PCT. |
| [PuntosLayouts](DEV/03_Layouts/PuntosLayouts) | LISP | — | sin-probar | — | `PCL` | Crea puntos COGO en las progresivas limite de los viewports de cada lamina sobre una polilinea del tramo. |
| [PuntosTramos](DEV/03_Layouts/PuntosTramos) | LISP | — | sin-probar | — | `PCT` | Lee la tabla TRAMO \| INICIO \| FINAL \| DESCRIPTION y crea los puntos COGO limite de viewports de todas las laminas. |
| [GraduarViewport](DEV/03_Layouts/GraduarViewport) | LISP | — | sin-probar | — | `GVP`, `GVPCFG` | Dibuja en papel marcas y textos de abscisas/ordenadas en los lados de los viewports, medidos en el modelo desde un punto base. |
| [GirarTextos](DEV/03_Layouts/GirarTextos) | LISP | — | sin-probar | — | `GIRTXT` | Gira 90 grados cada TEXT/MTEXT respecto a su centro, reduce la altura a 2.5 y lo sube 6 en Y. |
| [SelTextosCruce](DEV/03_Layouts/SelTextosCruce) | LISP | — | sin-probar | — | `SELTXTC` | Selecciona los TEXT/MTEXT que cruzan las lineas o polilineas indicadas y deja la seleccion activa. |
| [PuntosExcel](DEV/03_Layouts/PuntosExcel) | LISP | — | sin-probar | — | `PEX` | Coloca puntos COGO o bloques desde una lista N \| NOMBRE \| UBICACION de Excel, CSV o portapapeles. |

### 04 Obras de arte: Alcantarillas y secciones de perfil

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [PrepMetradoAlc](DEV/04_Obras_de_arte/PrepMetradoAlc) | LISP | 2.3 | beta | `PMA` | `PMA`, `PMACAPAS`, `PMADIBUJA`, `PMAMETRADO`… | Prepara y dibuja el metrado de corte y relleno en secciones de alcantarillas: capas de las 12 areas de tierras y las de emboquillado de piedra (613.B), lineas base, recintos con rotulo y hatch, cota de longitud, codigos de entrada y salida, limite superior del relleno con bloque dinamico, recuadro de estado por seccion y control de areas. |
| [Alcantarillas](DEV/04_Obras_de_arte/Alcantarillas) | coleccion | — | sin-probar | — | `RELLALC3`, `HTN`, `EXTTN`, `COMPEMBO`… | Juego de rutinas para secciones de alcantarillas: TN, emboquillado, cabezal, rellenos, guias y sombreados por tramos. |
| [SeccionesPerfil](DEV/04_Obras_de_arte/SeccionesPerfil) | LISP | — | sin-probar | — | `TRSP` | Recorta mallas de perfil (00-MTR-PERF) contra el terreno natural (00-TN) y lineas de corte (00-MTR-M). |
| [HatchMuros](DEV/04_Obras_de_arte/HatchMuros) | LISP | 1.6 | beta | `HMU` | `HMU`, `HMUPREP`, `HMUCAPAS`, `HMUEXT`… | Sombreado de corte y relleno de muros en secciones transversales: reconoce muro, corte, etiqueta y cotas, los pasa a capas de metrado, extiende el corte al pavimento, colorea marcos y reporta areas por muro. |

### 05 Geometria: Edicion de sombreados, polilineas y regiones

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [EditarHatch](DEV/05_Geometria/EditarHatch) | LISP | — | sin-probar | `EDH` | `EDH`, `EDHC`, `EDHU`, `EDHS` | Cortar, unir y separar sombreados (HATCH) conservando sus propiedades. |
| [Polilineas](DEV/05_Geometria/Polilineas) | coleccion | — | sin-probar | — | `EXTSEG`, `TPL`, `BORDEINF` | Edicion de polilineas: extender segmento, recortar por un punto y borde inferior de un conjunto de lineas. |
| [LoteRegiones](DEV/05_Geometria/LoteRegiones) | LISP | — | sin-probar | `LOTE` | `MARCOS`, `LOTE` | Ejecuta un comando LISP de seleccion por ventana en una serie de marcos de la capa LOTE_MARCOS. |

### 06 Exportar: Exportacion a imagen, CSV y Excel

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [ExportarSVG](DEV/06_Exportar/ExportarSVG) | LISP | — | beta | `ESV / EIM` | `SVGSEL`, `EXPSVG`, `SVGMARCO`, `SVGOPC`… | Exporta una seleccion o un marco a SVG, EMF, PNG o JPEG y la inserta en Excel (ExportarSVG.lsp antiguo y ExportarImagen.lsp nuevo). |
| [ExportarImagenPlugin](DEV/06_Exportar/ExportarImagenPlugin) | Plugin .NET | 1.0.2 | beta | `EXPIMG` | `EXPIMG`, `EXPIMGMARCO`, `EXPIMGCFG`, `-EXPIMGCFG`… | Version .NET de ExportarImagen.lsp: exporta seleccion o marco a imagen y la envia a Excel. Usa los mismos comandos que el LISP: no cargar ambos. |
| [EXPLI](DEV/06_Exportar/EXPLI) | LISP | — | sin-probar | — | `EXPLI` | Mide y etiqueta polilineas de perfil y exporta sus metrados a CSV (EXP-STC.xlsx de apoyo). |
| [ExportarTextosCSV](DEV/06_Exportar/ExportarTextosCSV) | LISP | — | sin-probar | — | `EXPTXT` | Exporta textos de las capas 00-PGR y 00-MTR a <dibujo>_TEXTOS.csv, una linea por seleccion. |
| [ExportarDatos](DEV/06_Exportar/ExportarDatos) | Plugin .NET | 1.3.0 | beta | `EXD` | `EXD`, `EXDLOTES`, `EXDCONJUNTO`, `EXDEXPORTAR`… | Exporta datos de objetos (AutoCAD y Civil 3D) a CSV, Excel, JSON o tabla, por conjunto o por lotes, con columnas filtradas, procesos por lote, acciones (colores, capa, multileader, LISP) y plantillas; ventana independiente WPF con vista previa en vivo y panel de ejecución rápida en la pestaña CoAD de la cinta. |

### 07 Productividad: Interfaz, seleccion, capas y grabacion

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [FiltroSel](DEV/07_Productividad/FiltroSel) | Plugin .NET | 1.1.0 | beta | `FSEL` | `FSEL`, `FSELR`, `FSELW`, `FSELON`… | Filtro de seleccion con casillas, pestanas por propiedad, busqueda y conteos en vivo, y ventana independiente que filtra lo que se selecciona (mejora de FILTER y QSELECT). |
| [RuedaCAD](DEV/07_Productividad/RuedaCAD) | Plugin .NET | 2.2.0 | estable | `WHEEL` | `WHEEL`, `WHEELOPEN`, `WHEELCFG`, `WHEELJSON`… | Rueda radial con la tecla Tab para lanzar comandos y rutinas LISP segun el contexto. |
| [CopyLayers](DEV/07_Productividad/CopyLayers) | LISP | — | sin-probar | — | `CPL` | Copia, transfiere o respalda objetos filtrados entre capas con seleccion continua. |
| [GRAB](DEV/07_Productividad/GRAB) | LISP | — | sin-probar | `GRAB` | `GRAB`, `GRABPASOS` | Grabador de pasos: registra comandos, capas y objetos para convertirlos luego en un LISP con Claude. |
| [Observacion](DEV/07_Productividad/Observacion) | LISP | — | sin-probar | `OBS` | `OBS` | Bloque de observacion con codigo, estado y nombre, vinculado a un objeto y senalado con flecha. |
| [LispManager](DEV/07_Productividad/LispManager) | Plugin .NET | 1.0.0 | sin-probar | `LSM` | `LSM`, `LSMSCAN`, `LSMNEWS`, `LSMSEEN`… | Panel acoplable y panel de cinta que listan las rutinas LISP y sus comandos, marcan las nuevas y actualizadas y permiten cargarlas y ejecutarlas. |
| [MediaRibbon](DEV/07_Productividad/MediaRibbon) | Plugin .NET | 1.0.0 | beta | `MEDIA` | `MEDIA`, `MEDIAOPEN`, `MEDIAPLAY`, `MEDIANEXT`… | Controla desde la cinta la musica que suena en Windows (YouTube Music en el navegador y otros programas). |
| [PanelSpotify](DEV/07_Productividad/PanelSpotify) | Plugin .NET | 1.1.0 | beta | `SPOTIFY` | `SPOTIFY`, `SPOTIFYPLAY`, `SPOTIFYSIG`, `SPOTIFYANT`… | Reproduce Spotify Premium dentro de AutoCAD: minirreproductor en una pestana de la cinta y panel acoplable con biblioteca, busqueda y cola. |

### 08 IA: Integracion con agentes de IA (MCP)

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [Civil3D-MCP](DEV/08_IA/Civil3D-MCP) | Plugin .NET | 1.0.0 | beta | `C3M` | `C3MSTART`, `C3MSTOP`, `C3MSTATUS`, `C3MLOG`… | Servidor MCP dentro de Civil 3D (localhost:7786/mcp en 2026) para que un agente de IA consulte, cree y edite puntos, superficies, ejes, perfiles, corredores, secciones, volumenes y redes, y llame al resto de la API. |
| [AutoCAD-MCP](DEV/08_IA/AutoCAD-MCP) | Plugin .NET | 1.2.0 | estable | `MCP` | `MCPSTART`, `MCPSTOP`, `MCPSTATUS`, `MCPLOG` | Servidor MCP dentro de AutoCAD (Streamable HTTP en localhost:7777/mcp y puente stdio) para que cualquier agente de IA (Antigravity, Claude, Cursor, VS Code, etc.) lea/modifique el dibujo y ejecute LISP. |

Las versiones históricas anteriores de rutinas LISP se conservan en el tag de Git `archivo-versiones-lisp` (ver [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md)).

## Documentos generales

| Documento | Contenido |
|---|---|
| [Documentation/GUIA_REPOSITORIO.md](Documentation/GUIA_REPOSITORIO.md) | Guía de organización, mantenimiento y flujo de trabajo del repositorio. |
| [Documentation/DIRECTIVAS.md](Documentation/DIRECTIVAS.md) | Reglas para crear y modificar herramientas. |
| [Documentation/PROPUESTAS_CONTEXTO.md](Documentation/PROPUESTAS_CONTEXTO.md) | Propuestas de mejora de organización y contexto. |
| [Documentation/metrados](Documentation/metrados) | Directivas generales y por partida para revisión y actualización de metrados. |
| [Documentation/normas/LeyendasGGCOD](Documentation/normas/LeyendasGGCOD) | Convención de leyendas geológicas GGCOD. |
| [Documentation/normas/NomenclaturaCapas](Documentation/normas/NomenclaturaCapas) | Norma de nomenclatura de capas (catálogo y equivalencias CSV en `DEV/01_Metrados/NomCapas`). |
| [Documentation/datos](Documentation/datos) | CSV de clasificación de unidades y códigos de geología. |

## Prefijos ocupados

`SP` `MTR` `NC` `VMX` `EST` `VMT` `MPF` `LG` `LPS` `PMA` `HMU` `EDH` `LOTE` `ESV` `EIM` `EXPIMG` `EXD` `FSEL` `WHEEL` `GRAB` `OBS` `LSM` `MEDIA` `SPOTIFY` `C3M` `MCP` y los comandos de cada rutina LISP. Antes de crear un comando nuevo, buscarlo en `herramientas.json`.
