# Norma de nomenclatura de capas para metrados viales

Versión 2.0 · 8 de diciembre de 2026 · Carreteras, drenaje, obras complementarias y puentes

Esta versión ordena las capas según el **resumen de metrados** del proyecto (archivo *000 RESUMEN DE METRADOS_VR.xlsx*, hoja *RESUMEN DE METRADOS*). Cada capa que se mide queda enlazada en el catálogo con su **partida**, su **unidad** y **cómo se mide en el dibujo**. Así, lo que se dibuja en una capa ya sabe a qué partida suma, y el comando `NCMETRAR` saca las cantidades por capa y por partida.

Archivos del sistema (todos en la misma carpeta):

| Archivo | Qué es |
|---|---|
| `NORMA_NOMENCLATURA_CAPAS.md` | Este documento |
| [`NomCapas_catalogo.csv`](../../DEV/01_Metrados/NomCapas/NomCapas_catalogo.csv) | Catálogo oficial: grupos, temas, subtemas, capas, propiedades y partida de cada uno |
| [`NomCapas_equivalencias.csv`](../../DEV/01_Metrados/NomCapas/NomCapas_equivalencias.csv) | Capas actuales → capas nuevas |
| [`NomCapas.lsp`](../../DEV/01_Metrados/NomCapas/NomCapas.lsp) | Comandos `NCAPA`, `NCMETRAR`, `NCVAL`, `NCMIGRAR`, `NCCODIGO`, `NCLISTA` |

## 1. Estructura del nombre

```
GG-TEMA[-SUB][-DETALLE]
```

| Campo | Qué indica en el metrado | Formato | Ejemplos |
|---|---|---|---|
| `GG` | **Capítulo** del resumen de metrados (100 → `01`, 500 → `05`, 1000 → `10`) | 2 caracteres | `02`, `05`, `10`, `3D` |
| `TEMA` | **Subcapítulo u obra** (alcantarilla TMC, cuneta, muro de concreto armado, subestructura) o partida directa | 2 a 4 caracteres registrados | `ATMC`, `CUN`, `MCA`, `MAC` |
| `SUB` | **Concepto de la partida** dentro de la obra (excavación, concreto, encofrado) o tipo de partida | 1 a 14 caracteres A-Z/0-9 | `EXC`, `CONC`, `ENCF`, `A` |
| `DETALLE` | Primero el **tipo de partida** si la lleva (1 a 3 caracteres: clase de concreto, tipo de encofrado), luego lo que identifica el elemento (alcantarilla, tramo, puente) | Letras, números, `_ + . -` | `C`, `C-ALC12`, `B-ROCA` |

Cómo se lee:

| Capa | Lectura | Partida |
|---|---|---|
| `02-EXC-RF` | Movimiento de tierras · excavación · roca fija | 202.A (m3) |
| `05-ATMC-EXC` | Drenaje · alcantarilla TMC · excavación para estructuras | 501.E (m3) |
| `05-AMC-CONC-C-ALC12` | Drenaje · alcantarilla MC · concreto clase C · alcantarilla 12 | 503.C (m3) |
| `05-MCA-ENCF-B` | Drenaje · muro de concreto armado · encofrado caravista | 515.B (m2) |
| `05-CUN-A` | Drenaje · cunetas · tipo A (triangular revestida tipo I) | 510.A (m) |
| `08-SPRE-E` | Señalización · señal preventiva · chevron | 801.E (u) |
| `10-SUBE-CONC-C-ROCA` | Puentes · subestructura · concreto clase C · puente Roca | 503.C (m3) |
| `3D-02-ZAPATA` | Modelo 3D · zapata (volumen del sólido) | 503.C (m3) |

## 2. Por qué la partida no va en el nombre

Los códigos de partida cambian entre versiones del metrado. En el mismo Excel, el emboquillado figura como `613.B` en el resumen y como `521.C2` en *RES-ARCH-BIM*, y la excavación en roca fija como `202.A` y `202.B1`. Si la partida fuera parte del nombre, cada cambio obligaría a renombrar capas en todos los planos. Por eso **el nombre dice el concepto** (`CONC`, `EXC`) y **el catálogo dice la partida**. Cuando cambie la codificación, se corrige una celda del catálogo y todos los dibujos siguen sirviendo.

La letra de la partida sí va en el DETALLE cuando la misma obra usa varias variantes del concepto (concreto C y H en una alcantarilla MC, encofrado normal y caravista en un muro). La partida del catálogo tiene la forma `503.<X>` y `<X>` se reemplaza por esa letra.

## 3. Reglas de escritura

1. Separador único: guion `-`. Sin espacios.
2. `GG`, `TEMA` y `SUB` en mayúsculas. El DETALLE conserva mayúsculas y minúsculas (lo necesitan los códigos geológicos).
3. Caracteres prohibidos: `< > / \ " : ; ? * | , = `` ` `` y el espacio. Sin tildes ni ñ.
4. Largo máximo 60 caracteres (recomendado menos de 30).
5. El tipo de partida va **primero** en el DETALLE y tiene 1 a 3 caracteres (`C`, `B`, `1A`). Si la partida lleva `<X>` y falta el tipo, la rutina avisa y el metrado sale como `515.?`.
6. Objetos en *PorCapa* (color, tipo de línea, grosor).
7. No se tocan `0`, `Defpoints` ni las capas de referencias externas.

## 4. Grupos

Los grupos `01` a `10` son los capítulos del resumen. `03` (Afirmados) y `07` (Transporte) quedan reservados: el resumen no tiene afirmados y el transporte se calcula a partir de los volúmenes, no se dibuja. Los grupos `2x` son disciplinas de apoyo que no se metran. `00`, `3D` y `90`–`99` se mantienen de la versión anterior.

| GG | Grupo | Estado |
|---|---|---|
| `00` | Base de perfiles y lineas de metrado por tramos | VIGENTE |
| `01` | Trabajos preliminares (100) | VIGENTE |
| `02` | Movimiento de tierras (200) | VIGENTE |
| `03` | Afirmados (300) - reservado, sin partidas en el resumen | RESERVADO |
| `04` | Pavimentos (400) | VIGENTE |
| `05` | Drenaje y muros (500) | VIGENTE |
| `06` | Obras complementarias (600) | VIGENTE |
| `07` | Transporte (700) - se calcula, no se dibuja | RESERVADO |
| `08` | Senalizacion y seguridad vial (800) | VIGENTE |
| `09` | Proteccion ambiental (900) | VIGENTE |
| `10` | Puentes (1000) - DETALLE = letra o nombre del puente | VIGENTE |
| `21` | Topografia (apoyo, no se metra) | VIGENTE |
| `22` | Trazo y diseno vial (apoyo, no se metra) | VIGENTE |
| `23` | Geologia y geotecnia (apoyo, no se metra) | VIGENTE |
| `24` | Hidrologia e hidraulica (apoyo, no se metra) | VIGENTE |
| `3D` | Modelo 3D de puentes (se metra por volumen de solidos) | VIGENTE |
| `90` | Anotacion | VIGENTE |
| `95` | Revision y observaciones | VIGENTE |
| `98` | Presentacion y rotulo | VIGENTE |
| `99` | Auxiliar (no se imprime) | VIGENTE |

## 5. Subtemas comunes

Muchas obras repiten los mismos conceptos (excavación, relleno, concreto, encofrado, geotextil). En lugar de registrarlos en cada obra, se definen una sola vez como **subtemas comunes** (código `*-*-SUB` en el catálogo) y valen en cualquier tema: `05-ATMC-EXC`, `05-MCA-EXC`, `10-SUBE-EXC` usan todos la fila `*-*-EXC` → 501.E. Si una obra necesita otra partida para el mismo concepto, se registra el subtema propio (`05-ATMC-CONC` → 503.E) y ese manda sobre el común.

| SUB | Concepto | Partida | Unidad | Se mide por | Color |
|---|---|---|---|---|---|
| `EXC` | Excavacion no clasificada para estructuras | 501.E | m3 | AREA | 30 |
| `RELL` | Relleno para estructuras | 502.A | m3 | AREA | 52 |
| `RPRO` | Relleno con material propio | 502.C | m3 | AREA | 42 |
| `CANT` | Material de cantera para rellenos | 205.B | m3 | AREA | 54 |
| `TERR` | Conformacion de terraplenes | 205.A | m3 | AREA | 62 |
| `MEJ` | Mejoramiento de suelos para estructuras | 207.B | m3 | AREA | 34 |
| `ENC` | Encauzamiento para alcantarillas | 208.C | m3 | AREA | 150 |
| `CONC` | Concreto clase <X> (A,C,D,E,F,G,H) | 503.<X> | m3 | AREA | 8 |
| `ACER` | Acero de refuerzo fy=4200 (se dibuja, se metra en planilla) | 504.A | kg | NA | 1 |
| `DOW` | Dowells barra lisa 3/4in | 504.B | u | CANT | 1 |
| `ENCF` | Encofrado y desencofrado (A normal, B caravista, C bajo agua) | 515.<X> | m2 | LONG | 6 |
| `TMC` | Tuberia metalica corrugada | 507.<X> | m | LONG | 4 |
| `HDPE` | Tuberia HDPE (A,B,D,E) | 508.<X> | m | LONG | 4 |
| `PVC` | Tubo PVC-SAP (A,C,D,E,F) | 540.<X> | m | LONG | 4 |
| `ACC` | Accesorios HDPE: codos, yee, reduccion | 541.<X> | u | CANT | 4 |
| `FILT` | Material filtrante | 509.B | m3 | AREA | 132 |
| `FDRN` | Filtro drenante | 514.A | m3 | AREA | 130 |
| `IMPE` | Material impermeable | 514.B | m3 | AREA | 160 |
| `GEOT` | Geotextil no tejido clase <X> (A=1, B=2) | 511.<X> | m2 | LONG | 210 |
| `GCOM` | Geocompuesto de drenaje tipo <X> | 518.<X> | m2 | LONG | 200 |
| `GMAL` | Geomalla tipo <X> | 610.<X> | m2 | LONG | 230 |
| `GCEL` | Geocelda H=300mm | 609.A | m2 | LONG | 220 |
| `EMBO` | Emboquillado de piedra (A,B,C) | 613.<X> | m3 | AREA | 140 |
| `CAMA` | Cama de arena | 520.A | m3 | AREA | 51 |
| `GRAV` | Grava 3/8 a 1in | 530.A | m3 | AREA | 41 |
| `JUNT` | Junta para muros | 527.A | m2 | LONG | 3 |
| `JNTP` | Juntas de losa: B long., C contraccion, D dilatacion, E aislamiento | 528.<X> | m | LONG | 3 |
| `BANC` | Barra de anclaje (A=5/8in, B=1in) | 1020.<X> | u | CANT | 1 |
| `OCU` | Lineas ocultas (no se metra) | - | - | NA | 8 |

## 6. Catálogo por capítulo

Partida y unidad según la hoja *RESUMEN DE METRADOS*. «Se mide por» indica qué toma `NCMETRAR`:

- **AREA**: área de polilíneas cerradas, sombreados y regiones. En secciones transversales es m² por sección; el volumen sale de multiplicar por la distancia entre secciones (áreas medias), que sigue haciéndose fuera de esta rutina.
- **LONG**: longitud de líneas, arcos y polilíneas. Se pasa a km o a ha cuando la partida lo pide.
- **CANT**: número de bloques y puntos (si la capa no tiene bloques, número de objetos).
- **VOL**: volumen de sólidos 3D.
- **NA**: se dibuja pero se metra en planilla (acero, estructura metálica).

Las partidas que no se dibujan (movilización, mantenimiento de tránsito, cemento asfáltico, asfalto diluido, filler, aditivo, transporte, pruebas de carga, monitoreo de programas) no tienen capa.

**00 · Base de perfiles y lineas de metrado por tramos**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `00-TN` | Terreno natural | - | - | - |
| `00-PGR` | Perfil de rasante (PGR) y sus textos | - | - | - |
| `00-MTR` | Lineas de corte y guia para metrado por tramos | - | - | - |
| &nbsp;&nbsp;↳ `00-MTR-M` | Metrado - marcas de tramo (supuesto) | - | - | - |
| &nbsp;&nbsp;↳ `00-MTR-PERF` | Metrado - lineas de perfil de destino de CPL y TRSP | - | - | - |
| `00-CORTE` | Sombreados entre bordes generados por HatchTramos | - | - | - |
| `00-BSUP` | Borde superior de la zona a sombrear | - | - | - |
| `00-BINF` | Borde inferior de la zona a sombrear | - | - | - |

**01 · Trabajos preliminares (100)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `01-TRZ` | Trazo y replanteo (eje) | 102.A | km | LONG |
| `01-ACC` | Accesos a canteras, DME, plantas y fuentes de agua | 107.A | km | LONG |

**02 · Movimiento de tierras (200)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `02-DESB` | Desbroce y limpieza en zonas no boscosas | 201.B | ha | AREA |
| `02-EXC` | Excavacion en explanaciones | 202.<X> | m3 | AREA |
| &nbsp;&nbsp;↳ `02-EXC-RF` | Excavacion en roca fija | 202.A | m3 | AREA |
| &nbsp;&nbsp;↳ `02-EXC-RS` | Excavacion en roca suelta | 202.B | m3 | AREA |
| &nbsp;&nbsp;↳ `02-EXC-MS` | Excavacion en material suelto | 202.C | m3 | AREA |
| `02-PERF` | Perfilado y compactado en zona de corte | 210.A | m2 | LONG |
| `02-TERR` | Conformacion de terraplenes | 205.A | m3 | AREA |
| `02-CANT` | Material de cantera para rellenos | 205.B | m3 | AREA |
| `02-MEJ` | Mejoramiento de suelos | 207.A | m3 | AREA |
| `02-DME` | Conformacion y acomodo de DME | 209.A | m3 | AREA |
| `02-MTRN` | Conformacion con material de transicion | 211.A | m3 | AREA |
| `02-CAU` | Limpieza y reconformacion de cauce | 208.A | m3 | AREA |

**04 · Pavimentos (400)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `04-SBG` | Subbase granular | 402.A | m3 | AREA |
| `04-BG` | Base granular | 403.A | m3 | AREA |
| `04-IMP` | Imprimacion asfaltica | 416.A | m2 | LONG |
| `04-RLIG` | Riego de liga | 417.A | m2 | LONG |
| `04-MAC` | Concreto asfaltico en caliente (MAC) | 423.A | m3 | AREA |

**05 · Drenaje y muros (500)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `05-ATMC` | Alcantarillas TMC (500.1) | - | - | - |
| &nbsp;&nbsp;↳ `05-ATMC-CONC` | Concreto clase E (cabezales TMC) | 503.E | m3 | AREA |
| &nbsp;&nbsp;↳ `05-ATMC-TMC` | Tuberia metalica corrugada D=1.20 m | 507.A | m | LONG |
| `05-AMC` | Alcantarillas marco de concreto (500.2) | - | - | - |
| `05-BAD` | Badenes (500.3) | - | - | - |
| `05-SDR` | Subdrenes (500.3) | - | - | - |
| `05-CUN` | Cunetas (500.4) - SUB = tipo de partida 510 | 510.<X> | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-A` | Cuneta triangular revestida tipo I | 510.A | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-B` | Cuneta triangular en banqueta | 510.B | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-C` | Cuneta trapezoidal tipo I | 510.C | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-D` | Cuneta trapezoidal tipo II | 510.D | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-E` | Cuneta trapezoidal tipo III | 510.E | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-F` | Cuneta triangular tipo IV con geocelda | 510.F | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-G` | Cuneta trapezoidal en rapida tipo I | 510.G | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-H` | Cuneta trapezoidal en rapida tipo II | 510.H | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-J` | Cuneta rectangular revestida tipo II | 510.J | m | LONG |
| &nbsp;&nbsp;↳ `05-CUN-CAJA` | Caja de paso (A=1A ... G=2C) | 542.<X> | u | CANT |
| &nbsp;&nbsp;↳ `05-CUN-TRAN` | Estructura de transicion tipo <X> (A=01 ... D=04) | 543.<X> | u | CANT |
| &nbsp;&nbsp;↳ `05-CUN-DESC` | Caja de descarga en cuneta | 544.A | u | CANT |
| &nbsp;&nbsp;↳ `05-CUN-REG` | Cajas de registro | 545.A | u | CANT |
| &nbsp;&nbsp;↳ `05-CUN-BORD` | Bordillo de drenaje (cuneta de coronacion) | 517.A | m3 | AREA |
| `05-MCA` | Muros de concreto armado (500.5A) | - | - | - |
| `05-MCC` | Muros de concreto ciclopeo (500.6B) | - | - | - |
| `05-MSR` | Muros de suelo reforzado (500.5B) | - | - | - |
| `05-MGR` | Muros de gravedad (500.6D) | - | - | - |
| `05-LVOL` | Losa en voladizo (500.6E) | - | - | - |

**06 · Obras complementarias (600)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `06-PEDR` | Pedraplen (603.A1) | - | - | - |
| &nbsp;&nbsp;↳ `06-PEDR-PIED` | Pedraplen piedra 3-12in | 206.B | m3 | AREA |
| &nbsp;&nbsp;↳ `06-PEDR-MTRN` | Material de transicion piedra 1-3in | 206.C | m3 | AREA |
| `06-ENRO` | Enrocado (603.A2) | - | - | - |
| &nbsp;&nbsp;↳ `06-ENRO-ROCA` | Enrocado roca D50 | 603.B | m3 | AREA |
| `06-DEM` | Demoliciones (604) | - | - | - |
| &nbsp;&nbsp;↳ `06-DEM-CONC` | Demolicion de estructuras de concreto y mamposteria | 604.B | m3 | AREA |
| &nbsp;&nbsp;↳ `06-DEM-ALC` | Eliminacion de alcantarillas TMC existentes | 521.A | m | LONG |
| &nbsp;&nbsp;↳ `06-DEM-GUAR` | Retiro de guardavias metalicos | 814.C | m | LONG |

**08 · Senalizacion y seguridad vial (800)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `08-SPRE` | Senal preventiva - SUB = tipo de partida 801 | 801.<X> | u | CANT |
| `08-SREG` | Senal reglamentaria - SUB = tipo de partida 802 | 802.<X> | u | CANT |
| `08-SINF` | Senal informativa (m2 del panel: contar y multiplicar por su area) | 803.A | m2 | CANT |
| `08-PLAC` | Placa informativa | 803.C | u | CANT |
| `08-SOP` | Soportes de senal: A poste concreto, B poste fierro, C estructura E-1 | 800.<X> | u | CANT |
| `08-DEL` | Postes delineadores | 804.A | u | CANT |
| `08-TACH` | Tacha retroreflectiva | 804.A.A | u | CANT |
| `08-MARC` | Marcas en el pavimento | 805.A | m2 | AREA |
| `08-BARR` | Barrera de seguridad: B H2W3, C pretil H2W2 | 806.<X> | m | LONG |
| `08-TERM` | Terminales de barrera | 806.D | u | CANT |
| `08-PKM` | Poste de kilometraje | 810.A | u | CANT |
| `08-PINT` | Pintado de parapetos de alcantarillas | 811.A | m2 | AREA |
| `08-RVEL` | Reductores de velocidad tipo resalto | 812.A | m | LONG |
| `08-ATEN` | Atenuador de impacto clase P4 | 830.A | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-A` | Senal preventiva 0.60 x 0.60 m | 801.A | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-B` | Senal preventiva 0.75 x 1.00 m | 801.B | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-C` | Senal preventiva P-49, P-49A | 801.C | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-D` | Senal preventiva P-49B | 801.D | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-E` | Senal preventiva chevron 0.40 x 0.60 m | 801.E | u | CANT |
| &nbsp;&nbsp;↳ `08-SPRE-F` | Senal preventiva P-48B | 801.F | u | CANT |
| &nbsp;&nbsp;↳ `08-SREG-A` | Senal reglamentaria 0.60 x 0.60 m | 802.A | u | CANT |
| &nbsp;&nbsp;↳ `08-SREG-B` | Senal reglamentaria 0.90 x 0.60 m | 802.B | u | CANT |
| &nbsp;&nbsp;↳ `08-SREG-C` | Senal reglamentaria triangular 0.60 m | 802.C | u | CANT |
| &nbsp;&nbsp;↳ `08-SREG-D` | Senal reglamentaria octogonal 0.60 m | 802.D | u | CANT |
| &nbsp;&nbsp;↳ `08-SOP-A` | Poste de soporte de concreto | 800.A | u | CANT |
| &nbsp;&nbsp;↳ `08-SOP-B` | Poste de soporte de fierro | 800.B | u | CANT |
| &nbsp;&nbsp;↳ `08-SOP-C` | Estructura de soporte tipo E-1 | 800.C | u | CANT |
| &nbsp;&nbsp;↳ `08-BARR-B` | Barrera de seguridad tipo H2W3 | 806.B | m | LONG |
| &nbsp;&nbsp;↳ `08-BARR-C` | Barrera tipo pretil metalico H2W2 | 806.C | m | LONG |

**09 · Proteccion ambiental (900)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `09-READ` | Readecuacion ambiental - SUB = tipo de partida 906 | 906.<X> | m2 | AREA |
| &nbsp;&nbsp;↳ `09-READ-B` | Readecuacion de canteras | 906.B | m2 | AREA |
| &nbsp;&nbsp;↳ `09-READ-C` | Readecuacion de plantas de chancado, concreto y asfalto | 906.C | m2 | AREA |
| &nbsp;&nbsp;↳ `09-READ-D` | Readecuacion del campamento | 906.D | m2 | AREA |
| &nbsp;&nbsp;↳ `09-READ-E` | Readecuacion del patio de maquinas y polvorin | 906.E | m2 | AREA |
| `09-TOPS` | Reposicion de top soil de instalaciones auxiliares | 906.K | m2 | AREA |
| `09-REVG` | Area a revegetar en DME | 906.L | m2 | AREA |
| `09-MON` | Puntos de monitoreo - SUB = tipo de partida 970 | 970.<X> | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-A` | Monitoreo de calidad de aire | 970.A | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-B` | Monitoreo de ruido | 970.B | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-C` | Monitoreo de calidad de agua | 970.C | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-D` | Monitoreo de suelos | 970.D | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-E` | Monitoreo de sedimentos | 970.E | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-F` | Monitoreo biologico | 970.F | pto | CANT |
| &nbsp;&nbsp;↳ `09-MON-G` | Monitoreo hidrobiologico | 970.G | pto | CANT |

**10 · Puentes (1000) - DETALLE = letra o nombre del puente**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `10-TRZ` | Trazo, topografia y replanteo de puentes | 1002.E | m2 | AREA |
| `10-SUBE` | Subestructura (1002): estribos, pilares, zapatas | - | - | - |
| `10-VMET` | Vigas metalicas (1003.01) | - | - | - |
| &nbsp;&nbsp;↳ `10-VMET-ACES` | Acero estructural ASTM A-709 G-50 (se metra en planilla) | 1003.A | t | NA |
| &nbsp;&nbsp;↳ `10-VMET-PINT` | Pintura de estructura metalica | 1215.A | m2 | NA |
| `10-LOSA` | Losa de concreto y veredas (1003.2) | - | - | - |
| &nbsp;&nbsp;↳ `10-LOSA-ACAB` | Acabado de vereda | 1070.A | m2 | AREA |
| `10-LAPR` | Losas de aproximacion (1003.3) | - | - | - |
| `10-NJ` | Muro New Jersey (1003.4) | - | - | - |
| `10-VAR` | Varios (1005) | - | - | - |
| &nbsp;&nbsp;↳ `10-VAR-JUNT` | Junta de dilatacion | 1005.A | m | LONG |
| &nbsp;&nbsp;↳ `10-VAR-APOY` | Dispositivos de apoyo (A,B,C) | 1004.<X> | u | CANT |
| &nbsp;&nbsp;↳ `10-VAR-CSIS` | Dispositivos de control sismico | 1007.A | u | CANT |
| &nbsp;&nbsp;↳ `10-VAR-SUM` | Sumidero para puente | 1018.A | u | CANT |
| &nbsp;&nbsp;↳ `10-VAR-BAR` | Baranda metalica | 1008.A | m | LONG |
| &nbsp;&nbsp;↳ `10-VAR-PERN` | Perno de anclaje D=1 3/8in | 1021.A | u | CANT |

**21 · Topografia (apoyo, no se metra)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `21-CMA` | Curvas de nivel maestras | - | - | - |
| `21-CMN` | Curvas de nivel menores | - | - | - |
| `21-PTO` | Puntos topograficos y COGO | - | - | - |
| `21-BM` | Bench marks y poligonal | - | - | - |
| `21-EDIF` | Edificaciones, cercos y elementos existentes | - | - | - |

**22 · Trazo y diseno vial (apoyo, no se metra)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `22-EJE` | Eje de trazo / alineamiento | - | - | - |
| `22-PK` | Progresivas y marcas de kilometraje | - | - | - |
| `22-BDE` | Bordes de calzada y berma | - | - | - |
| `22-DDV` | Derecho de via | - | - | - |
| `22-SUBR` | Subrasante | - | - | - |
| `22-TAL` | Taludes de corte y relleno | - | - | - |
| `22-SECC` | Plantilla de seccion tipica | - | - | - |

**24 · Hidrologia e hidraulica (apoyo, no se metra)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `24-CAU` | Cauce y quebradas | - | - | - |
| `24-NAM` | Nivel de aguas maximas y socavacion | - | - | - |
| `24-CUEN` | Cuencas y areas de aporte | - | - | - |

**3D · Modelo 3D de puentes (se metra por volumen de solidos)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `3D-01` | Solado | 503.G | m3 | VOL |
| `3D-02` | Zapata | 503.C | m3 | VOL |
| `3D-03` | Pantalla | 503.C | m3 | VOL |
| `3D-04` | Aleros | 503.C | m3 | VOL |
| `3D-05` | Contrafuertes | 503.C | m3 | VOL |
| `3D-06` | Cabezal | 503.C | m3 | VOL |
| `3D-07` | Parapeto | 503.C | m3 | VOL |
| `3D-08` | Apoyos (DETALLE = tipo A, B o C) | 1004.<X> | u | CANT |
| &nbsp;&nbsp;↳ `3D-01-SOLADO` | Solado | - | - | - |
| &nbsp;&nbsp;↳ `3D-02-ZAPATA` | Zapata | - | - | - |
| &nbsp;&nbsp;↳ `3D-03-PANTALLA` | Pantalla | - | - | - |
| &nbsp;&nbsp;↳ `3D-04-ALEROS` | Aleros | - | - | - |
| &nbsp;&nbsp;↳ `3D-05-CONTRAFUERTES` | Contrafuertes | - | - | - |
| &nbsp;&nbsp;↳ `3D-06-CABEZAL` | Cabezal | - | - | - |
| &nbsp;&nbsp;↳ `3D-07-PARAPETO` | Parapeto | - | - | - |
| &nbsp;&nbsp;↳ `3D-08-APOYOS` | Apoyos | - | - | - |

**90 · Anotacion**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `90-TXT` | Textos generales | - | - | - |
| `90-COT` | Cotas | - | - | - |
| `90-ETQ` | Etiquetas y directrices | - | - | - |
| `90-SIM` | Simbolos y bloques de anotacion | - | - | - |
| `90-GRAD` | Graduacion de viewports (GVP) | - | - | - |
| `90-CMET` | Cuadros y tablas de metrado | - | - | - |

**95 · Revision y observaciones**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `95-OBS` | Observaciones de revision | - | - | - |
| &nbsp;&nbsp;↳ `95-OBS-ABIERTA` | Observacion abierta | - | - | - |
| &nbsp;&nbsp;↳ `95-OBS-PROCESO` | Observacion en proceso | - | - | - |
| &nbsp;&nbsp;↳ `95-OBS-CERRADA` | Observacion cerrada | - | - | - |
| `95-EMET` | Estado del metrado por seccion (recuadros) | - | - | - |
| &nbsp;&nbsp;↳ `95-EMET-CONF` | Metrado conforme | - | - | - |
| &nbsp;&nbsp;↳ `95-EMET-REV` | Metrado por revisar | - | - | - |
| &nbsp;&nbsp;↳ `95-EMET-ERR` | Metrado con error | - | - | - |

**98 · Presentacion y rotulo**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `98-ROT` | Rotulo y marco de lamina | - | - | - |
| `98-VP` | Ventanas graficas (viewports) | - | - | - |

**99 · Auxiliar (no se imprime)**

| Código | Descripción | Partida | Unidad | Se mide por |
|---|---|---|---|---|
| `99-AUX` | Construccion y apoyo temporal | - | - | - |
| `99-MRC` | Marcos de recorte y de lote (SVG, imagen, regiones) | - | - | - |
| `99-PTO` | Puntos auxiliares de rutinas (layouts, Excel) | - | - | - |


## 7. Disciplinas de apoyo (no se metran)

`21` Topografía, `22` Trazo y diseño vial, `23` Geología y geotecnia y `24` Hidrología quedan para lo que se dibuja pero no es partida. En `23-UND` va una capa por unidad geológica; los códigos se escriben como en la leyenda con dos cambios reversibles: `/` → `_` y `,` → `+` (`Ks-bc/sr-tn,gd` → `23-UND-Ks-bc_sr-tn+gd`).

| Código | Descripción | Color |
|---|---|---|
| `23-UND` | Unidad geologica (sombreado por codigo de unidad) | 254 |
| `23-CONT` | Contactos geologicos (lineas) | 7 |
| `23-LEY` | Cuadro de leyenda geologica (marco y textos) | 7 |
| `23-SOND` | Sondeos, calicatas, MASW y ensayos | 1 |
| `23-FALL` | Fallas y estructuras geologicas | 1 |
| `23-NF` | Nivel freatico | 5 |
| `23-UND-JsKi-a` | Formacion Ancon [JsKi-a] | 254 (del tema) |
| `23-UND-JsKi-v` | Formacion Ventanilla [JsKi-v] | RGB:200,201,45 |
| `23-UND-K-bc_j-gd` | Batolito de la Costa - SU Jecuan - granodiorita [K-bc/j-gd] | 254 (del tema) |
| `23-UND-Ki-c` | Grupo Casma [Ki-c] | RGB:215,235,210 |
| `23-UND-Ki-mar` | Formacion Marcavilca [Ki-mar] | 254 (del tema) |
| `23-UND-Kis-c` | Grupo Casma - andesita, riolita, calizas, areniscas [Kis-c] | 254 (del tema) |
| `23-UND-Kis-chil` | Formacion Chilca [Kis-chil] | 254 (del tema) |
| `23-UND-Kis-qui` | Formacion Quilmana [Kis-qui] | 254 (del tema) |
| `23-UND-Ks-bc_pt-gbdi` | Batolito de la Costa - SU Patap - gabrodiorita [Ks-bc/pt-gbdi] | RGB:254,204,102 |
| `23-UND-Ks-bc_sr-tn+di` | Batolito de la Costa - SU Santa Rosa - tonalita, diorita [Ks-bc/sr-tn,di] | 254 (del tema) |
| `23-UND-Ks-bc_sr-tn+gd` | Batolito de la Costa - SU Santa Rosa - tonalita, granodiorita [Ks-bc/sr-tn,gd] | RGB:255,189,189 |
| `23-UND-Q-al` | Deposito aluvial [Q-al] | RGB:168,168,168 |
| `23-UND-Q-al1` | Deposito aluvial 1 [Q-al1] | RGB:254,234,185 |
| `23-UND-Q-al2` | Deposito aluvial 2 [Q-al2] | RGB:227,241,223 |
| `23-UND-Q-alfl` | Deposito aluvial fluvial [Q-alfl] | 254 (del tema) |
| `23-UND-Q-eo` | Deposito eolico [Q-eo] | RGB:147,149,152 |
| `23-UND-Q-eo1` | Deposito eolico 1 [Q-eo1] | RGB:147,149,152 |
| `23-UND-Q-eoal` | Deposito eolico aluvial [Q-eoal] | 254 (del tema) |
| `23-UND-Q-fl` | Deposito fluvial [Q-fl] | 254 (del tema) |
| `23-UND-Qh-al` | Deposito aluvial (Holoceno) [Qh-al] | RGB:147,149,152 |
| `23-UND-Qh-al1` | Deposito aluvial 1 (Holoceno) [Qh-al1] | RGB:254,234,185 |
| `23-UND-Qh-ant` | Deposito antropico [Qh-ant] | RGB:247,171,174 |
| `23-UND-Qh-cl` | Deposito coluvial [Qh-cl] | 254 (del tema) |
| `23-UND-Qh-fl` | Deposito fluvial (Holoceno) [Qh-fl] | RGB:199,200,202 |
| `23-UND-Qpl-al` | Deposito aluvial (Pleistoceno) [Qpl-al] | 254 (del tema) |
| `23-UND-Qpl-c` | Formacion Canete [Qpl-c] | RGB:175,217,170 |

## 8. Cómo nombrar una capa nueva

`NCAPA` hace estos pasos y no deja crear un nombre que no cumpla.

1. **Capítulo**: busque la partida en el resumen de metrados; su capítulo es el `GG` (503.C dentro de *500.2 Alcantarillas MC* → `05`).
2. **Obra o subcapítulo**: el `TEMA` (`AMC`). Si el resumen agrega un subcapítulo nuevo (por ejemplo *500.7 Aliviaderos*), regístrelo con `NCCODIGO` (`05-ALIV`).
3. **Concepto**: el `SUB`. Use primero un subtema común (`EXC`, `CONC`, `ENCF`...). Si el concepto no existe, regístrelo como común si se va a repetir en otras obras, o como propio del tema si es exclusivo.
4. **Tipo y elemento**: el `DETALLE`, empezando por la letra de la partida si la lleva.
5. **Al registrar** se pide la partida (con `<X>` si depende del tipo), la unidad y cómo se mide.

Reglas para que los códigos no choquen:

- Un código es único en todo el catálogo. La rutina rechaza uno repetido, aunque esté `RESERVADO` u `OBSOLETO`.
- Un código dado de baja no se reutiliza con otro significado: se marca `OBSOLETO` y se crea otro.
- Antes de crear un tema, revise que no exista un sinónimo (`05-MURO` frente a `05-MCA`).
- Los temas de capítulo son abreviaturas de la obra; los subtemas comunes son abreviaturas del concepto de la partida (3 o 4 letras).
- Se agregan filas al final del catálogo; nunca se borran. Si lo edita en Excel, guárdelo como *CSV delimitado por punto y coma* en UTF-8.

## 9. Metrado con NCMETRAR

1. Dibuje cada elemento medible en su capa (`05-ATMC-EXC`, `05-ATMC-CONC`, etc.). Para `HatchTramos`, configure `*HTN:CAPA-HATCH*` con la capa de la partida.
2. Ejecute `NCMETRAR` y seleccione lo que quiere metrar (por ejemplo, una sección o un tramo), o pulse Enter para todo el espacio actual.
3. La línea de comandos muestra la cantidad por capa y el **resumen por partida**, y se escribe `<dibujo>_metrado_capas.csv` junto al DWG con ambas tablas, listo para pegar en el Excel de metrados.

El reporte trae además longitud, área, volumen y bloques sin filtrar, por si una capa se mide de otra forma.

## 10. Migración

Se respeta lo que ya funciona: las capas `00-*` siguen igual y las de plantillas externas (`AIR.A3-TN`, `A01_CABE`, `A03_EMBO`, `_Subrasante`) no se renombran; la tabla solo dice a qué capa de la norma equivalen.

| Capa actual | Capa nueva | Acción | Dónde se usa | Nota |
|---|---|---|---|---|
| `00-TN` | `00-TN` | MANTENER | TRSP | Ya cumple la norma |
| `00-PGR` | `00-PGR` | MANTENER | ExportarTextosCSV, TextosPGRAzul | Ya cumple la norma |
| `00-MTR` | `00-MTR` | MANTENER | HatchTramos, UnirHatchTramos, GuiaLados, LineaGuia, ExportarTextosCSV | Ya cumple la norma |
| `00-MTR-M` | `00-MTR-M` | MANTENER | TRSP | Ya cumple la norma |
| `00-MTR-PERF` | `00-MTR-PERF` | MANTENER | CPL, TRSP | Ya cumple la norma |
| `00-CORTE` | `00-CORTE` | MANTENER | HatchTramos (PACK_AUTOLISP) | Ya cumple la norma |
| `3D-01 Solado` | `3D-01-SOLADO` | RENOMBRAR | Modelo 3D puente 4 | Solo cambia el espacio por guion (supuesto: el nombre real lleva espacio) |
| `3D-02 Zapata` | `3D-02-ZAPATA` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-03 Pantalla` | `3D-03-PANTALLA` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-04 Aleros` | `3D-04-ALEROS` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-05 Contrafuertes` | `3D-05-CONTRAFUERTES` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-06 Cabezal` | `3D-06-CABEZAL` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-07 Parapeto` | `3D-07-PARAPETO` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `3D-08 Apoyos` | `3D-08-APOYOS` | RENOMBRAR | Modelo 3D puente 4 | Idem |
| `BORDE_SUPERIOR` | `00-BSUP` | RENOMBRAR | BORDEINF2, HatchTramos (PACK_AUTOLISP) | Cambiar *bi-capa* y *HTN:CAPA-SUP* en esas rutinas |
| `BORDE_INFERIOR` | `00-BINF` | RENOMBRAR | HatchTramos, UnirHatchTramos | Cambiar *HTN:CAPA-INF* y *UHT:CAPA-INF* |
| `HATCH-AREAS` | `00-CORTE` | RENOMBRAR | HatchTramos (ejemplo en comentario) | Si existe. Para metrar directo, configure *HTN:CAPA-HATCH* con la capa de la partida (ej. 05-ATMC-EXC) |
| `MUROS` | `05-MCA` | REVISAR | HatchTramos | Si son lineas de corte del metrado usar 00-MTR-MURO |
| `GRAD-VIEWPORT` | `90-GRAD` | RENOMBRAR | GraduarViewport (GVP) | Cambiar el valor por defecto de la clave capa (o en la configuracion del comando) |
| `OBS-ABIERTA` | `95-OBS-ABIERTA` | RENOMBRAR | Observacion | Cambiar la lista de estados en Observacion.lsp |
| `OBS-PROCESO` | `95-OBS-PROCESO` | RENOMBRAR | Observacion | Idem |
| `OBS-CERRADA` | `95-OBS-CERRADA` | RENOMBRAR | Observacion | Idem |
| `SVG-MARCO` | `99-MRC-SVG` | RENOMBRAR | ExportarSVG | Cambiar *ESV:CAPA_MARCO* |
| `EXPIMG-MARCO` | `99-MRC-IMG` | RENOMBRAR | ExportarImagen | Cambiar *EIM:CAPA_MARCO* |
| `LOTE_MARCOS` | `99-MRC-LOTE` | RENOMBRAR | LoteRegiones | Cambiar *LOTE:CAPA* |
| `PT-LAYOUTS` | `99-PTO-LAYOUT` | RENOMBRAR | PuntosLayouts, PuntosTramos | Cambiar *PL:CAPA* y *PT:CAPA* |
| `PE-PUNTOS` | `99-PTO-EXCEL` | RENOMBRAR | PuntosExcel | Cambiar CAPA en la configuracion de PEX |
| `0_contactos` | `23-CONT` | REVISAR | Leyendas geologicas Viaductos | Contiene lineas de contacto y tambien hatches (Q-al, Qh-fl): los hatches van a 23-UND-<codigo> |
| `0_leyenda` | `23-LEY` | REVISAR | Leyendas geologicas Viaductos | Marco y textos a 03-LEY |
| `AIR.A3-TN` | `00-TN` | EXTERNA | ExtenderTN, HatchTramos, UnirHatchTramos | Capa de plantilla externa (cliente/Civil 3D). No renombrar |
| `A01_CABE` | `05-ATMC-CONC` | EXTERNA | RellenoAlcantarilla 1-3 | Cabezal de alcantarilla. Equivale a 05-ATMC-CONC o 05-AMC-CONC-<clase> segun el tipo. No renombrar |
| `A03_EMBO` | `05-ATMC-EMBO-B` | EXTERNA | ExtenderTN, Completar_Extension_Emboquillado | Capa de plantilla externa. No renombrar |
| `A3_EMBO` | `05-ATMC-EMBO-B` | EXTERNA | ExtenderTN | Variante de A03_EMBO |
| `_Subrasante` | `22-SUBR` | EXTERNA | RellenoAlcantarilla 1-3 | Capa de estilo Civil 3D. No renombrar |
| `-Tuberia-P1` | `05-ATMC-TMC` | EXTERNA | RellenoAlcantarilla | Capa de estilo Civil 3D. No renombrar |

**Cambios respecto de la versión 1.0** (propuesta de esta misma semana, sin uso en dibujos): `01` Topografía pasa a `21`; `02` Trazo pasa a `22`; `03` Geología pasa a `23`; los temas de drenaje de `04` se reparten entre `05` (obras) y `24` (hidrología); `05` Estructuras 2D pasa a `10` Puentes y a los muros de `05`; `06-SUB` y `06-TAL` pasan a `22-SUBR` y `22-TAL`; `07-MET` desaparece, porque ahora todo el sistema es de metrado.

## 11. Comandos de NomCapas.lsp

| Comando | Qué hace |
|---|---|
| `NCAPA` | Arma el nombre paso a paso, muestra la partida que le corresponde, crea la capa con sus propiedades y la deja como actual. Ofrece registrar temas o subtemas nuevos |
| `NCMETRAR` | Suma por capa y por partida y escribe `<dibujo>_metrado_capas.csv`. No cambia el dibujo |
| `NCVAL` | Valida un nombre o todas las capas del dibujo y escribe `<dibujo>_capas_revision.csv`. No cambia el dibujo |
| `NCMIGRAR` | Renombra las capas marcadas RENOMBRAR, con confirmación. Se deshace con `U` |
| `NCCODIGO` | Registra un grupo, tema, subtema o subtema común, con su partida |
| `NCLISTA` | Muestra el catálogo con las partidas |

Carga: `APPLOAD` o `acaddoc.lsp`, con los dos CSV en la misma carpeta que el `.lsp` (o defina `*NC:DIR*`). Con `SyncPlantilla`, el filtro `("CAPAS" . "0#-*,1#-*,2#-*,3D-*,9#-*")` sincroniza solo las capas de la norma.

## 12. Supuestos y pendientes

- La fuente de partidas es la hoja *RESUMEN DE METRADOS*. Las hojas *RES-ARCH-BIM* y *CHECKLIST ACTUAL* usan otros códigos para algunas partidas (202.B1/B2/B3, 521.C2, 211.A con otro significado). Si la codificación oficial es otra, basta con corregir la columna *Partida* del catálogo.
- En el resumen, los muros (500.5 y 500.6) están dentro de Drenaje; se respetó esa ubicación (`05-MCA`, `05-MSR`...).
- Badenes y subdrenes comparten el número 500.3 en el resumen; se separaron como `05-BAD` y `05-SDR`.
- En el modelo 3D se asumió concreto clase C (503.C) para zapata, pantalla, aleros, contrafuertes, cabezal y parapeto, y clase G (503.G) para el solado, como en la subestructura de los puentes del resumen.
- Las partidas en m² que en sección son una línea (perfilado 210.A, imprimación 416.A, riego 417.A, encofrado 515, geosintéticos) se miden por **LONG**: longitud por sección, que luego se multiplica por la distancia entre secciones.
- La señal informativa (803.A) se paga en m²; `NCMETRAR` cuenta los bloques y hay que multiplicar por el área de cada panel.
- No se leyó ningún DWG. Correr `NCVAL` en dos o tres dibujos reales completaría la tabla de equivalencias.
- La rutina no se probó dentro de AutoCAD: se revisó la sintaxis y el balance de paréntesis, y la asignación de partidas se comprobó contra el catálogo con 28 nombres de ejemplo. Pruébela primero en una copia de un dibujo.
