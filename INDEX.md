# Índice de herramientas CoAD

Resumen generado automáticamente desde [herramientas.json](herramientas.json) mediante `scripts/Actualizar-Indices.ps1` (si no coinciden, manda el JSON). Estados: **estable** probado en AutoCAD · **beta** probado en parte · **sin-probar** · **legado** se conserva, no se mantiene.

Actualizado: 2026-12-29.

### 01 Metrados: Metrados, plantillas y control de avance

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [SyncPlantilla](DEV/01_Metrados/SyncPlantilla) | LISP | v6 | sin-probar | `SP` | `SPL`, `SPLRECARGA`, `SPLMODO`, `SPLCAJA`… | Sincroniza capas, estilos y el contenido de un recuadro _LAYSINC desde un DWG plantilla, y avisa de cambios. |
| [MTR_DESPIECE](DEV/01_Metrados/MTR_DESPIECE) | Script LISP + PS | — | beta | `MTR` | por script (`run_b.ps1`) | Despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES, ejecutado por scripts a traves del MCP. |
| [NomCapas](DEV/01_Metrados/NomCapas) | LISP | v2 | sin-probar | `NC` | `NCAPA`, `NCCODIGO`, `NCLISTA`, `NCMETRAR`… | Crea, valida y migra capas segun la norma de nomenclatura de capas para metrados viales. |
| [VinculosMetradoExcel](DEV/01_Metrados/VinculosMetradoExcel) | Complemento de Excel | 0.5.2 | beta | `VMX` | `Pestana Metrados (Excel)`, `VMX.PANEL`, `VMX.ANALIZAR`, `VMX.IR`… | Complemento de Excel (Excel-DNA, .NET 8) bilateral con AutoCAD / Civil 3D: panel lateral con la celda, su partida y avance, los objetos vinculados (doble clic los selecciona en AutoCAD), la regla por criterio, la formula con asistencia, historial de notas por celda con markdown (una entrada por revision) e indice de partidas con avance, diferencias y notas (doble clic para ir); guarda reglas, avance y notas dentro del libro. Ventana Procesar objetos: unidad comun, concatenar con + u otro signo, formato e insertar en la formula. Anclas (nombres ocultos) para que reglas, notas y avance sigan a su celda; analisis automatico; espejo .vmx.json; servidor MCP en :7791 para que Claude proponga vinculos sin escribir celdas. Reporte por secciones: une cada fila (corredor + progresiva) con su recuadro de estado en AutoCAD, salta en los dos sentidos y pasa al Excel las marcas de revision con respaldo. |
| [EstadosCAD](DEV/01_Metrados/EstadosCAD) | Plugin .NET | 1.0.0 | estable | `EST` | `ESTADOS`, `ESTTODO`, `ESTPROCESO`, `ESTCOMPLETO`… | Paleta acoplable para clasificar objetos en grupos con estados To Do / Process / Complete guardados en el DWG. |
| [VinculosMetrado](DEV/01_Metrados/VinculosMetrado) | Plugin .NET | 0.4.2 | beta | `VMT` | `VMT`, `VMTCELDAS`, `VMTAGREGAR`, `VMTLIMPIAR`… | Aplicacion independiente (con conector para AutoCAD / Civil 3D y servidor MCP para Claude) que vincula cada celda de un Excel de metrados con los objetos fuente mediante reglas por criterio, mide, compara y escribe en el Excel con respaldo. Paleta VMTSEC para marcar secciones y cambiar su recuadro de estado. |
| [MetradoPerfilado](DEV/01_Metrados/MetradoPerfilado) | LISP | 1.2 | beta | `MPF` | `MPF`, `MPFLOTE`, `MPFCAMBIA`, `MPFCONTROL`… | Dibuja el metrado de perfilado y compactado en zona de corte (210.A) en secciones transversales desde un archivo de datos: trazo de subrasante en corte y marco de estado por seccion (CONFORME, REVISAR, ERROR), en el dibujo abierto o por lote sobre copias, y control de longitudes. |

### 02 Geologia: Leyendas y codigos geologicos

| Herramienta | Tipo | Versión | Estado | Prefijo | Comandos principales | Qué hace |
|---|---|---|---|---|---|---|
| [LeyendaGGCOD](DEV/02_Geologia/LeyendaGGCOD) | LISP | 1.3 | estable | `LG` | `LEYGG` | Coloca el bloque LEYENDA y los bloques GGCOD-N de cada tramo en los layouts TTT-CC segun una tabla TRAMO \| LEYENDA. |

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
| [ExportarImagenPlugin](DEV/06_Exportar/ExportarImagenPlugin) | Plugin .NET | 1.0.0 | beta | `EXPIMG` | `EXPIMG`, `EXPIMGMARCO`, `EXPIMGCFG`, `-EXPIMGCFG`… | Version .NET de ExportarImagen.lsp: exporta seleccion o marco a imagen y la envia a Excel. Usa los mismos comandos que el LISP: no cargar ambos. |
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

`SP` `MTR` `NC` `VMX` `EST` `VMT` `MPF` `LG` `PMA` `HMU` `EDH` `LOTE` `ESV` `EIM` `EXPIMG` `EXD` `FSEL` `WHEEL` `GRAB` `OBS` `SPOTIFY` `C3M` `MCP` y los comandos de cada rutina LISP. Antes de crear un comando nuevo, buscarlo en `herramientas.json`.
