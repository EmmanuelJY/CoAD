# Directivas generales para procesar metrados contra planos

Documento base de todas las directivas por partida. Cada partida tiene su propio documento con las reglas de su elemento:

- `DIRECTIVAS_REVISION_METRADOS_504A_ACERO_DE_REFUERZO_FY4200.md`
- `DIRECTIVAS_REVISION_METRADOS_1018A_SUMIDERO_PARA_PUENTE.md`
- `DIRECTIVAS_REVISION_METRADOS_BLOQUE1_APOYOS_BARANDA_JUNTA_ANCLAJE_PLACA.md`
- `DIRECTIVAS_REVISION_METRADOS_BLOQUE2_VEREDA_ASFALTO_NEWJERSEY_SOLADO.md`
- `DIRECTIVAS_REVISION_METRADOS_1002E_TRAZO_TOPOGRAFIA_REPLANTEO.md`
- `DIRECTIVAS_REVISION_METRADOS_503C_503H_CONCRETO_ESTRIBOS_SOLADO.md`
- `DIRECTIVAS_REVISION_METRADOS_515A_515B_515C_ENCOFRADO_ESTRIBOS.md`
- `DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md`
- `DIRECTIVAS_REVISION_METRADOS_613B_EMBOQUILLADO_ALCANTARILLAS.md`
- `DIRECTIVAS_REVISION_METRADOS_210A_PERFILADO_COMPACTADO_ZONA_CORTE.md`
- `DIRECTIVAS_REVISION_METRADOS_201B_DESBROCE_LIMPIEZA_ZONAS_NO_BOSCOSAS.md`
- `DIRECTIVAS_REVISION_METRADOS_1003A_1215A_VIGAS_METALICAS.md`
- `DIRECTIVAS_METRADO_MOVIMIENTO_TIERRAS_MUROS.md`

Antes de medir se prepara el DWG según `DIRECTIVA_PREPARACION_PRELIMINAR_METRADO.md`: orden, encabezado de cada recuadro, códigos de plano y sustentos.

El orden de carpetas, las versiones y el registro de cambios están en `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`, que también vale para cualquier partida.

Aquí van las reglas que valen para cualquier partida y la lista de parámetros que hay que tener definidos antes de procesar. Documento vivo. Historial al final.

## 1. Tipo de proceso (parámetro obligatorio)

Antes de empezar se define cuál de los dos modos se usa. Si no se dijo, se pregunta.

| | Revisión | Actualización |
|---|---|---|
| Idea | Se revisa la información del metrado y luego se compara con el DWG | Se corrige el metrado tomando como base lo que ya tiene, y se pasa directo al plano |
| Paso de comparar | Sí. Se compara fila por fila y se decide qué cambiar | **Se omite.** Todo dato que el plano da reemplaza al del Excel |
| Qué se hace con un dato que el plano no da | Se marca para revisar | Se deja como estaba y se pinta de amarillo (sin verificar) |
| Colores | Rojo, amarillo y azul claro (ver directiva de la partida) | **Azul claro** en dato directo del plano, **naranja tenue** en calculado/supuesto, **verde tenue** en filas insertadas, **amarillo** en sin verificar, y **rojo tenue** en alertas/sobrantes |

Reglas del modo actualización:

1. Primero se completan y actualizan todos los datos que el plano permite. Una cantidad dibujada, una longitud acotada o un Ø/@ anotado reemplazan al valor anterior aunque cambien mucho. No se usa el umbral del 25%.
2. **Azul claro** `RGB(221,235,247)` solo en datos reemplazados con **evidencia directa del plano** (cota, nota o cantidad explícita). Lo que ya estaba y se confirmó sin cambiar queda sin color.
3. **Naranja tenue** `RGB(252,228,214)` en datos reemplazados mediante **cálculo con lo disponible, referencia de metrados similares (pasos 2 y 3) o conflicto resuelto por criterio**.
4. **Verde tenue** `RGB(226,239,218)` en **filas nuevas insertadas** porque el plano trae un elemento que faltaba en el Excel.
5. Los colores de actualización (azul y naranja) van solo en celdas de cálculo directo, con poca o ninguna dependencia de otras celdas.
6. Cada celda cambiada lleva un comentario con el valor anterior y la fuente del plano.
7. Lo que el plano no cubre se completa con el criterio de la sección 1.1. Solo si la información es insuficiente se deja como estaba y se pinta de **amarillo** `RGB(255,235,156)` (sin verificar), con un comentario con la razón.
8. **Rojo tenue** `RGB(255,199,206)` se reserva para **alertas críticas**: códigos del Excel que no existen en el plano (posible doble conteo) o contradicciones fuertes.

### 1.1 Criterio de completado: usar lo disponible y metrados similares

En modo actualización, un metrado se completa siempre que se pueda. El orden para decidir un dato es este:

1. **Dato directo del plano.** Lo que el plano da (cantidad dibujada, cota, nota) reemplaza al valor del Excel.
2. **Cálculo con la información disponible.** Si falta el dato directo, se calcula con lo que sí hay: la separación de una nota y un largo de distribución, un largo de otro elemento del mismo plano, una fórmula de la propia partida. Ejemplo: sin bloques de sumidero, `INT(largo de distribución / @)`.
3. **Referencia de metrados similares.** Si aún falta información, se toma como referencia otro metrado parecido: el mismo elemento en otro puente de la misma serie, o una fila vecina del mismo Excel. Se compara con los que tienen datos completos y se usa el criterio que ellos usan (por ejemplo, N° de filas, forma de la fórmula, regla de redondeo). Una plantilla copiada de otro puente no cuenta como referencia: es un valor sin verificar.
4. **Solo si la información es insuficiente** para los tres pasos, el valor del Excel se deja sin cambios y se pinta de amarillo (sin verificar), con un comentario que diga qué faltó.

Todo valor puesto por el paso 1 (dato directo del plano) va en **azul claro** `RGB(221,235,247)`. Todo valor puesto por los pasos 2 o 3 (cálculo con lo disponible, referencia de metrados similares o conflicto resuelto por criterio) va en **naranja tenue** `RGB(252,228,214)`, con un comentario que indica el paso, los datos usados y el supuesto para confirmar.

### 1.2 Cómo se reconoce un elemento: no siempre es un bloque

Un elemento que se cuenta (sumidero, tubo, apoyo, etc.) puede estar dibujado de varias formas. Se busca en este orden y se usa la primera que dé resultado:

1. **Bloque** con nombre afín, o bloque anónimo (`*U`) de un arreglo. Los arreglos se expanden, incluso los anidados.
2. **Objetos sueltos**: círculos, polilíneas cerradas, arcos, líneas o hatch pequeños, en una capa de nombre afín (por ejemplo `Tubos`, `1-Tuberias`, `G-PROYECCIONES`) y de un tamaño que cuadre con la nota o el detalle del elemento.
3. **Cálculo** con la información que sí hay (criterio 1.1): separación de la nota y largo de distribución.

Reglas para contar objetos sueltos:
- Un elemento puede estar dibujado con varios objetos superpuestos (un círculo y una polilínea, o dos polilíneas iguales). Se cuenta **una vez por posición distinta**.
- Solo cuentan los que se ven en un layout y que están en la vista de conteo, no en el detalle ni en las secciones.
- El tamaño de los objetos se compara con el detalle del elemento. Si no se conoce, se toma el de la nota (por ejemplo L=40 cm).
- **El largo del puente se toma del plano**, no de otro metrado: el Excel puede usar para otra partida un largo con criterio propio. En el plano se busca, en este orden: la diferencia de progresivas de los textos EJE ESTRIBO IZQUIERDO y EJE ESTRIBO DERECHO (por ejemplo km 243+350.00 y 243+340.00 dan 10.00 m), la cota LUZ DEL PUENTE y una cota lineal paralela al eje en la vista en planta. Si el plano muestra solo un tramo del tablero, se confirma con las progresivas.
- Un largo se mide con cotas lineales paralelas al eje del puente. Una cota perpendicular da el ancho, y una cota radial da el radio de un tablero curvo; ninguna de las dos es el largo de distribución.
- **Una fila o dos lados:** si el Excel tiene una sola fila, esa fila resume el total, sea de ambos lados o de uno solo. Se comprueba en la planta, que dibuja el ancho completo del tablero: si los objetos están en un solo borde, es un lado; si hay una fila en cada borde, son dos y se suman.
- El resultado se contrasta con el cálculo: la separación entre posiciones debe cuadrar con la `@` de la nota.

El proceso de los sumideros 1018.A es de actualización. La revisión de la partida 504.A se hizo en modo revisión.

### 1.3 Modalidad de metrado (parámetro obligatorio)

Además del **tipo de proceso** (`Revisión` o `Actualización`), antes de empezar se define la **modalidad de metrado**. Ambos parámetros son independientes y se combinan (por ejemplo: `Revisión + Complementos VM` o `Actualización + Complementos VM`). Si no se indicó, se pregunta.

| | Tradicional | Complementos VM (`VM`) |
|---|---|---|
| Herramientas | Scripts sobre copias del DWG (`accoreconsole`) y edición directa en Excel por COM | Ecosistema **Vínculos de Metrado**: conector de AutoCAD/Civil 3D (`VinculosMetrado`, prefijo `VMT`) + complemento de Excel (`VinculosMetradoExcel`, prefijo `VMX`) o aplicación independiente (`VinculosMetrado.exe`) |
| Trazabilidad | Comentario y color en la celda, más resumen e informe externo | **Vínculo vivo y bidireccional** celda ↔ objetos del DWG mediante **reglas por criterio**, notas internas y avance por partida |
| Dónde viven los vínculos | No genera vínculos | Parte XML del libro (`urn:coad:vinculosmetrado:1`) con anclas ocultas (`_VMT_…`) y espejo `<libro>.vmx.json`, o archivo `<excel>.vmt.json` junto al Excel |
| Escritura en Excel | Directa por COM con respaldo previo | Reglas creadas por IA/motor quedan como **`Propuesta`**; solo las reglas **`Confirmada`** se escriben (con respaldo `_RESPALDO_antes_vinculos_AAAAMMDD`) |

Reglas obligatorias de la modalidad **Complementos VM (`VM`)**:

1. **Vínculo por criterio o por handles explícitos (confinado al recuadro):** cada regla identifica los objetos fuente mediante criterios reales del dibujo (`capas`, `objetos`/clases DXF como `DIMENSION`/`MULTILEADER`/`INSERT`/`AECC_*`, `tipos`, `filtro` por propiedad, `bloques`, `espacio`, `zona`, `textoCerca`, `soloVisibles`) o mediante `handles` explícitos cuando se eligen objetos exactos del recuadro.
   - **Regla técnica anti-barrido global:** cuando una regla vincula `handles` explícitos (sin criterio de capa/clase/zona), debe llevar obligatoriamente **`PorCriterio = false` y `Espacio = ""`** (nunca `PorCriterio = true` con `Espacio = "Model"` sin otros filtros, ya que `Motor.Evaluar` interpretaría `Espacio` como criterio activo y arrastraría todos los objetos visibles del espacio Modelo, mostrando 200+ objetos en el panel). Además, toda regla de sub-celda (`Sub = N`) debe verificarse contra los literales numéricos de la fórmula de Excel para garantizar que el índice `N` apunta exactamente al número correspondiente.
   - **Confinamiento estricto (Excel y AutoCAD):** solo se vinculan celdas dentro del rango de la partida en curso y exclusivamente objetos situados dentro del recuadro `MTR-FILA-*` correspondiente a esa partida en `_SUSTENTOS` (sección 1.4).
   - **Solo celdas de dato directo — cobertura completa con objetos de apoyo:** únicamente se vinculan celdas (o sub-celdas dentro de una fórmula) que **almacenan directamente un dato geométrico o cuantitativo del plano** (longitud acotada, ancho/largo de distribución, área, volumen, conteo directo). **No** se vinculan constantes (recubrimientos, divisores, factores fijos), referencias a otras celdas (`=+J873`) ni columnas derivadas/calculadas (empalme, longitud total, cantidad por fórmula, peso kg o subtotales). Si una celda necesita un dato del DWG que aún no cuenta con cota u objeto directo dentro del recuadro `_SUSTENTOS` (incluso cuando se trate de un supuesto o pendiente de criterio), **se trae una copia del elemento al recuadro o se crea el objeto de apoyo correspondiente** (`DIMENSION`, `LWPOLYLINE`, `LINE`, `MULTILEADER`, etc., en `00-MTR` / `00-MTR-AUX` con los estilos diferenciados de `MTR-PUENTES.dwg` / `_LAYSINC`, sobre `*_MTR.dwg`) y **se vincula directamente a esa celda exacta**, de modo que al revisar con **Ir a objetos** el usuario vea en AutoCAD exactamente qué se midió o supuso y pueda corregir el objeto o aportar su criterio para actualizar el metrado.
   - **Cotas con texto sobreescrito (`H/2`, `var.`…):** cuando una `DIMENSION` tiene texto reemplazado que contiene números no métricos, usar `medida = Propiedad` con `propiedad = Medicion` para leer la medida geométrica real en lugar de `Valor`.
2. **Propuesta antes de escribir e historial de notas independiente por celda (`VMX 0.4.0`):** toda regla creada por un agente o por el motor queda en estado **`Propuesta`** (nunca sobrescribe una regla `Confirmada` sin autorización expresa). En modalidad **Complementos VM**, los motivos de cambio y observaciones se registran en el **historial de notas VMT (`vmt_nota`)** dentro del libro (invisibles en la hoja) y se **retiran los comentarios incrustados clásicos de Excel** dentro del rango de la partida procesada, conservando intactos los colores de sombreado de la sección 3.4:
   - **Revisión y notas estrictamente celda por celda:** cada celda de entrada que el metrado necesita para calcular el resto —tenga cambio, supuesto o pendiente— lleva **su propia nota `vmt_nota` independiente** y **su propio vínculo exacto** al objeto del DWG que sustenta el dato o evidencia el problema. **Nunca** se agrupan varias celdas bajo la nota de una sola fila representativa, incluso cuando compartan el mismo tipo de observación.
   - Cada llamada a `vmt_nota` **agrega una entrada nueva** (sin pisar las anteriores) con `titulo`, `tipo` (`Revisión`, `Observación`, `Supuesto`, `Pendiente`, `Referencia` o `Medición`) y `texto` en **Markdown** (listas, tablas, negritas, casillas `- [ ]`). Solo si el usuario pide un reinicio en limpio se borra el historial pasando `texto` vacío.
   - **Sin códigos ni números de `handle` en las notas:** al redactar notas (`vmt_nota`) o comentarios de revisión **no se incluyen ni listan nombres/números de `handles` del DWG**, puesto que la vinculación directa de MLINK con los objetos del plano ya provee esa trazabilidad; el texto de la nota debe enfocarse en el dato medido, la vista/lámina de sustento y el criterio o supuesto aplicado.
   - **Correspondencia tipo de nota ↔ color de observación:** usar **`Revisión`** (o **`Medición`** al escribir desde VMX) en datos directos actualizados (**azul claro**) y filas insertadas (**verde tenue**); **`Supuesto`** en datos calculados/estimados o conflictos resueltos por criterio (**naranja tenue**); **`Pendiente`** en celdas sin verificar (**amarillo**) y alertas críticas/sobrantes por resolver (**rojo tenue**, para que aparezcan con `⚑` en los filtros **solo pendientes** y **Con alertas** hasta marcar **✓ Resuelta**); y **`Referencia`** u **`Observación`** en notas informativas o confirmaciones sin cambio.
   - **Grupo de revisión obligatorio (actualizado a MLINK `0.8.4` / `Esquema 2–3`):** si la partida queda con observaciones, cambios o datos por revisar, se crea o actualiza su grupo en `GruposRevision` (ventana **Revisión celdas**) antes de darla por terminada. Sin el grupo, la partida no está terminada.
     - Nombre: `<código> - <sección>`. Entra cada celda vinculada, cambiada u observada, con su elemento, columna, valor, objetos, `Sustento` (p. ej. `"Directo del plano"`), `ValorMarcado`, `Grave`, `Repintar` y anclas de revisión (`AnclasRevision`) / propiedades de notas (`PropiedadesNotas` como `Etiquetas` y `Prioridad`).
     - **Estados vigentes en MLINK `0.8.4`:** `""` (vacío, sin marca ni color — sustituye a los antiguos `Directo` y `Supuesto` del esquema 1), `"Aprobada"` (verde, uso exclusivo del revisor humano), `"Observada"` con `Grave = false` (amarillo / revisar) o `Grave = true` (rojo / alerta crítica), y `"No aplica"` (gris). Los comentarios de revisión van unificados en `Notas` (`vmt_nota`), manteniendo `Item.Comentario` vacío.
     - El agente nunca pone `"Aprobada"` ni modifica una aprobación existente (`Respetar aprobados = Sí`). Al editar `.vmx.json` o `urn:coad:vinculosmetrado:1` en lote, siempre se carga el JSON existente y se mutan solo los campos objetivo in-place para preservar intactos `Esquema`, `AnclasRevision`, `PropiedadesNotas`, `Grave`, `Sustento`, `ValorMarcado` y `Repintar`.
     - Una celda va en un solo grupo, porque los estados no se sincronizan entre grupos.
     - Al cerrar se comprueba que toda celda con nota o color de observación esté en un grupo.
3. **Dos formas de operación:**
   - **En vivo (conector + MCP):** con AutoCAD/Civil 3D abierto (`VMTCONECTOR` en `:7797` 2027, `:7796` 2026, `:7795` 2025 o `:7794` 2024) y Excel con `VMX 0.4.3` (`http://localhost:7791/mcp`, opción principal recomendada) o la app `VMT` (`http://localhost:7790/mcp`, mantener cerrada cuando se trabaja con `VMX`). En `VMT 0.2.2` / `VMX 0.4.3`, **Ir a objetos** y doble clic pasan el foco a AutoCAD con **Seleccionar al ir** (pinzamientos activos); `VMTCELDAS` / `VMTAGREGAR` devuelven el foco a Excel (envío prioritario a Excel y solo a la app si Excel no responde). El panel lateral organiza la revisión en **3 pestañas** (**`Celda`** con vista consolidada **Toda la celda** y **ficha persistente por objeto** —`Objeto`, `Capa`, `Medida`, `Texto`, `Valor extraído` y columna editable **`Comentario`** visibles incluso sin AutoCAD abierto—, **`Notas`** con historial desplegable/filtros y **`Índice`** con resumen de partidas, diferencias, pendientes `⚑`, avance y salto por doble clic). Flujo: `vmt_estado` → `vmt_partidas` → `vmt_celdas` → `vmt_capas` / `vmt_clases` / `vmt_objetos` → `vmt_regla_poner` (con `objetos: [{handle, valor, comentario}]`) / `vmt_objeto` / `vmt_proponer` → `vmt_probar(detalle=true)` → `vmt_nota`. El usuario revisa en el panel y en AutoCAD, confirma y pulsa **Escribir confirmadas** (que agrega automáticamente una entrada de tipo `Medición`).
   - **En lote / sin sesión abierta:** cuando se procesan varios libros sin abrir cada par Excel–DWG en pantalla, se extrae la geometría/propiedades sobre copias del DWG con `accoreconsole` (sin tocar originales) y se generan o actualizan las reglas por criterio en `<excel>.vmt.json` (importado automáticamente por `VMX` al abrir el libro) con estado `Propuesta`. La escritura en el Excel sigue el tipo de proceso definido (`Revisión` o `Actualización`) y las reglas de respaldo de la sección 3.1.
4. **Fórmulas, fichas por objeto (`Valor` recortado + `Comentario` completo) y modo Solo referencia (`VMX 0.6.0`):** si una celda contiene varios números dentro de una fórmula —incluso combinados con referencias de celda (`=PROMEDIO(7.36;6.94)`, `=15-2*0.075`, `=18.89-0.05*2+2*C405` o `=ROUNDUP((18.89-2*0.05)/K408,0)-1`)—, el vínculo puede apuntar a la sub-celda del dato geométrico (`J366.1`, `I408.1`) para reemplazar ese número sin romper la fórmula, y el panel abre en **Toda la celda** mostrando el listado único de todos los objetos de la celda. En **fórmulas complejas** se usa **`referencia = true` ("Solo referencia")** sobre la celda entera, o bien `HandlesRestar` / `Offset` y `PromedioVariable` (`VMT 0.5.0`) para cotas de rango variable (`VAR 0.65-0.80`, `VAR 4.55-<>`). En **objetos textuales o compuestos** (`MULTILEADER`, `MTEXT`, `TEXT`, `INSERT` o cotas con texto sobreescrito como `"Acero Z1: 1/2\" @ 0.15"`), la columna **`Valor`** guarda y muestra el **valor recortado** que se lleva a la celda (p. ej. `0.15` para espaciamiento o `1/2"` para diámetro) y la columna **`Comentario`** guarda la **versión completa del texto original** (`"Acero Z1: 1/2\" @ 0.15"`). En cotas geométricas puras sin texto sobreescrito no se pisa `ValorExtraido` (manda siempre la medida en vivo). Si el DWG abierto en AutoCAD no coincide con `Proyecto.Dwg`, el panel muestra un aviso y protege las fichas guardadas.
5. **Seguimiento de revisión por grupos en Excel y AutoCAD (`VMX 0.6.0` / `VMT 0.5.0`):** cada entorno cuenta con su herramienta independiente para revisar sin interferir con el otro:
   - En **Excel (`VMX` → botón `Revisión celdas`, macro `VMX.REVISION`)**: agrupa celdas por partida (p. ej. `504.A - Subestructura`) dentro de `DatosInternos.GruposRevision`, permite filtrar por estado o búsqueda, recorrer celda a celda, comentar y marcar estados con la paleta oficial (`Aprobada` verde, `Directo` azul, `Supuesto` naranja, `Revisar` amarillo, `Alerta` rojo, `No aplica` gris, `Quitar marca` restaurando el color previo), reflejando el color en la celda de Excel.
   - En **AutoCAD (`VMT` → paleta `VMTREV`)**: agrupa elementos de metrado (cotas, directrices, detalles, recuadros) en el diccionario `VMT_REVISION_GRUPOS` del DWG con la misma paleta de estados y **coloreado visual no destructivo (*overrule*)** activable/desactivable que no altera las capas ni colores reales del plano.
6. **Protección del DWG, del libro y compatibilidad:** el DWG de diseño nunca se modifica (el resaltado y el coloreado de `VMTREV` usan *overrule* temporal; los grupos de `VMTREV` se guardan en diccionario `VMT_REVISION_GRUPOS` deshacibles con `U`). En Excel, las reglas, el historial de notas (con editor Markdown mejorado, barra de formato, vista previa en vivo y casillas clicables), los grupos de revisión y el avance viajan con el `.xlsx`/`.xlsm` y en su espejo `.vmx.json` (validable e inyectable en lote con `VmxLote`).

### 1.4 Zona de sustentos (`_SUSTENTOS`) y estilos de anotación (`_LAYSINC`)

Para ordenar el trabajo de metrado y evitar re-evaluar vistas repetidas del espacio Modelo, los dibujos vigentes de cada partida se concentran en el área delimitada por la capa **`_SUSTENTOS`**:

1. **Estructura de recuadros (orden y contenido en 1.4.1):** dentro de `_SUSTENTOS` existen recuadros (`00-RECUADROS`) agrupados por capítulo (`TRABAJOS PRELIMINARES`, `SUBESTRUCTURA`, `SUPERESTRUCTURA`, `VARIOS`…). Cada recuadro lleva un objeto `TEXT` o `MTEXT` que indica la partida o partidas que contiene (un mismo recuadro puede agrupar más de una partida, p. ej. `EXCAVACION Y RELLENO PARA ESTRUCTURAS` o `DISPOSITIVOS DE APOYO` con su grouting).
2. **Paso 1 obligatorio (verificar existencia en `_SUSTENTOS`):** antes de iniciar el metrado o su revisión, se comprueba si los elementos de la partida actual ya están en alguno de los recuadros de `_SUSTENTOS`:
   - **Si ya están en el recuadro:** el metrado y la revisión se trabajan **directamente** sobre los dibujos contenidos en ese recuadro. No se vuelve a verificar vigencia ni similitud contra los layouts hasta nuevo aviso.
   - **Si todavía no están:** se identifica el dibujo vigente en los layouts según la sección 3.2 y se copia al recuadro correspondiente de `_SUSTENTOS` con su rótulo `TEXT`/`MTEXT`. Una vez ubicado allí, se trabaja directo sobre ese recuadro sin repetir la verificación contra layouts.
3. **Depuración controlada de carga visual innecesaria:** dentro de cada recuadro deben conservarse únicamente los objetos útiles para sustentar y revisar el metrado. Se permite **retirar o eliminar elementos que solo generan carga visual** y dificultan la lectura humana sin aportar al metrado de la partida —por ejemplo, detalles de **estratigrafía, sondajes geológicos (`S-I-01`, `S-I-02`, bloques `Sondajes` y columnas de profundidad)** en los recuadros de corte y relleno (`501.E` / `502.A`), sombreados decorativos redundantes o simbología ajena a la medición— bajo cuatro salvaguardas obligatorias:
   - Solo se depura dentro de los recuadros de `_SUSTENTOS` en el DWG de trabajo (`01_WORKING\*_MTR*.dwg`), **nunca** en `00_SOURCE` ni en las láminas/layouts originales.
   - Siempre con respaldo previo verificado por hash en `90_ARCHIVE\`.
   - Comprobar previamente que ningún objeto a retirar esté vinculado por handle en MLINK ni forme parte de la geometría medible de la partida (ej. línea de terreno, ejes, grillas de referencia o contornos de excavación/relleno).
   - Registrar los elementos depurados (capa, tipo y conteo) en el resumen y en `CHANGELOG.xlsx`. Cuando exista duda sobre si un bloque o capa saturada es necesario, se emite primero un **reporte de saturación** antes de borrarlo.
4. **Confinamiento espacial estricto (Excel y AutoCAD) y uso con Complementos VM:**
   - **En Excel:** solo se edita y vincula dentro del **rango de celdas de la partida** en curso (sección 3.1.1).
   - **En AutoCAD:** solo se vinculan objetos contenidos **estrictamente dentro del recuadro `MTR-FILA-*` correspondiente a la partida** en `_SUSTENTOS`. Si para metrar la partida hace falta un elemento o vista que existe en otro recuadro o lámina del plano, **no se vincula fuera del recuadro**: se trae una **copia dentro del espacio del recuadro** de la partida o se **crean elementos auxiliares** dentro de ese mismo recuadro.
   - Cada recuadro cerrado de `00-RECUADROS` dentro de `_SUSTENTOS` delimita así el espacio de trabajo y validación de la partida, garantizando mediciones aisladas, trazables y sin ruido del resto del plano. Desde el 27 de diciembre de 2026 el recuadro es un bloque `MTR-REC-A*`; si la regla necesita una polilínea cerrada como zona, se dibuja una sobre su marco.
5. **Catálogo cerrado de estilos oficiales (`MTR-PUENTES.dwg` / `_LAYSINC`), acotación explícita obligatoria y redistribución con baja carga visual:** todo elemento adicional creado dentro del recuadro de la partida (`DIMENSION`, `MULTILEADER`, `TEXT`/`MTEXT`, `LWPOLYLINE`/`LINE`, `HATCH`, bloques de conteo `INSERT`, sobre `01_WORKING\*_MTR*.dwg`) debe distinguirse **de inmediato y sin ambigüedad** de los dibujos originales del plano, usando **exclusivamente** el catálogo oficial definido y clasificado por **Tipo × Propósito × Estilo** en **`MTR-PUENTES.dwg`** (sincronizado en cada plano de puente mediante `SPL` / `SyncPlantilla.lsp` o `SYNCMTRSTYLES`):
   - **Capas oficiales (12 capas):**
     - `00-MTR` (`ACI 4` Cian, `Continuous`, `0.25 mm`): cotas, textos y trazos medibles directos.
     - `00-MTR-AUX` (`ACI 92` Verde menta, `DASHED2`, `0.20 mm`): marcos de detalles copiados y proyecciones auxiliares.
     - `00-MTR-EJE` (`ACI 140` Azul, `CENTER2`, `0.18 mm`): ejes de puente, estribo y dirección de esviaje.
     - `00-MTR-HAT` (`ACI 4` Cian, `0.15 mm`, **transparencia 65 %**): `HATCH` de área/superficie general (losas, veredas, asfalto, riego de liga, encofrado).
     - `00-MTR-HAT-CRT` (`ACI 10` Coral, `0.15 mm`, **transparencia 65 %**): `HATCH` de corte / excavación (`501.E`, `210.A`).
     - `00-MTR-HAT-REL` (`ACI 82` Verde, `0.15 mm`, **transparencia 65 %**): `HATCH` de relleno estructural / terraplén (`502.A`).
     - `00-MTR-HAT-CON` (`ACI 40` Oro, `0.15 mm`, **transparencia 65 %**): `HATCH` de concreto / sección estructural (`503.x`, estribos, vigas, New Jersey, solado).
     - `00-MTR-HAT-OBS` (`ACI 240` Magenta, `0.15 mm`, **transparencia 70 %**): `HATCH` de zonas descontadas (huecos/traslapes excluidos) o áreas observadas.
     - `00-OBS` (`ACI 1` Rojo, `Continuous`, `0.30 mm`): observaciones, discrepancias, alertas y títulos de copias 1:1.
     - `00-RECUADROS` (`ACI 6` Magenta, `Continuous`, `0.35 mm`): marcos `MTR-FILA-*` de sustentos.
     - `_LAYSINC` y `_SUSTENTOS` (`ACI 7`, `Continuous`, `0.25 mm`): límites de sincronización y de zona de sustentos.
     - **Regla técnica obligatoria (`DIMLAYER`):** antes de acotar, fijar siempre `DIMLAYER = "00-MTR"` (o `"00-OBS"` al usar `DIM-STL-MTR-OBS`) para que ninguna cota nueva caiga en capas ajenas del plano original.
   - **Estilos oficiales por tipo de objeto:**
     - **Dimensiones (`DIMENSION`, 4 estilos):**
       1. `DIM-STL-MTR` (`00-MTR`, Cian `4`, ticks `_Oblique`, ext. `DASHED2`, texto `MTR-TXT` `h=0.28 m`, `DIMTFILL=1`): medida geométrica directa creada cuando falta cota explícita visible (longitudes, anchos, alturas, `DIMARC`, esviaje).
       2. `DIM-STL-MTR-HL` (`00-MTR`, Naranja `30`, remate `_Dot`, texto Amarillo `2` recuadrado `DIMGAP=-0.08`, `h=0.32 m`, `DIMTFILL=1`): medida clave, criterio, supuesto o tramo destacado para validación rápida.
       3. `DIM-STL-MTR-DET` (`00-MTR`, Cian `4`, compacto `h=0.16 m`, `DIMASZ=0.10`, `MTR-TXT-DET`, `DIMTFILL=1`): detalles pequeños (`< 1.50 m`: estribos de diafragma, refuerzo bajo apoyos `1/10`, ganchos, juntas) donde `h=0.28` saturaría el dibujo.
       4. `DIM-STL-MTR-OBS` (`00-OBS`, Rojo `1`, texto recuadrado `DIMGAP=-0.08`, `h=0.28 m`, `DIMTFILL=1`): cota de observación o contradicción geométrica en el plano pendiente de definir.
     - **Directrices (`MULTILEADER`, 3 estilos, todas con marco y `MTR-TXT` `h=0.35 m`):** `MLE-STL-MTR` (Cian `4`, sustento), `MLE-STL-MTR-HL` (Naranja `30`, criterio/supuesto) y `MLE-STL-MTR-OBS` (Rojo `1`, alerta/conflicto).
     - **Textos (`TEXT`/`MTEXT`, 4 estilos):** `MTR-TXT` (`Arial Bold`, ancho `0.90`, general `h=0.30–0.45 m`), `MTR-TXT-TIT` (`Arial Bold`, ancho `0.95`, títulos de copias 1:1 `h=0.45–0.75 m`), `MTR-TXT-DET` (`Arial Bold`, ancho `0.85`, detalles pequeños `h=0.16–0.22 m`) y `Standard` (`Arial`, encabezados `MTR-FILA-*`).
     - **Sombreados (`HATCH`, 5 patrones normalizados con transparencia 65–70 % para no tapar geometría ni cotas):** `00-MTR-HAT` (`ANSI31`, `0°` / 45°, esc. `0.50`), `00-MTR-HAT-CRT` (`ANSI31`, `0°` / 45°, esc. `0.60`), `00-MTR-HAT-REL` (`ANSI31`, `90°` / 135°, esc. `0.60`), `00-MTR-HAT-CON` (`ANSI37`, `0°`, esc. `0.40`) y `00-MTR-HAT-OBS` (`ANSI32`, `0°` / 45°, esc. `0.50`).
     - **Marcadores de conteo unitario (`BLOCK`/`INSERT`, 2 bloques `R=0.25 m`):** `MTR-CNT` (`00-MTR`, círculo con cruz, conteo verificado: sumideros, apoyos, anclajes) y `MTR-CNT-OBS` (`00-OBS`, círculo con equis, conteo observado/dudoso).
   - **Regla de acotación explícita obligatoria (cero medidas implícitas ocultas):** siempre que el metrado utilice una longitud, ancho, altura o desarrollo **que no muestre una cota explícita y visible para el revisor dentro del plano** —aunque exista una línea, polilínea o arco cuya geometría interna cubra esa dimensión—, **se debe crear obligatoriamente la acotación correspondiente (`DIMENSION` / `DIMARC` en `00-MTR`)** y vincularla en MLINK, de modo que quien revise los planos pueda leer y validar la medida a simple vista sin inspeccionar propiedades ocultas de objetos.
   - **Regla de baja carga visual, cercanía al elemento, dibujo real y redistribución del recuadro:**
     - Toda acotación nueva debe trazarse **directamente sobre la geometría del dibujo estructural medido** (nunca como cota flotante aislada en espacio vacío; si falta la vista geométrica necesaria —p. ej. planta del tablero en `MURO NEW JERSEY`—, se trae una copia 1:1 dentro del mismo recuadro y se acota sobre ella).
     - Debe disponerse con **baja carga visual** y **lo suficientemente apegada al objeto que mide** (desfase compacto y claro, evitando líneas de extensión excesivas y usando `DIM-STL-MTR-DET` en tramos `< 1.50 m`).
     - **Redistribución controlada dentro del recuadro:** si falta espacio alrededor de un dibujo porque la nueva cota se superpondría con otras cotas, barras o etiquetas empeorando la visibilidad, **se redistribuyen ligeramente las vistas o trazos colocados dentro del recuadro** mediante desplazamiento limpio (`MOVE`, conservando intactos los `handles` vinculados en MLINK y respetando siempre el marco `MTR-FILA-*` y su franja de encabezado) antes de colocar las acotaciones.

### 1.5 Tratamiento de celdas ya aprobadas (`Respetar aprobados` — parámetro obligatorio)

Antes de procesar una partida en cualquier modalidad o tipo de proceso se debe confirmar explícitamente el parámetro **`Respetar aprobados`**, según la necesidad de la ocasión:

| Valor | Cuándo se usa | Comportamiento obligatorio |
|---|---|---|
| **`Sí` (por defecto seguro)** | Revisiones incrementales o continuación de trabajo sobre archivos donde el revisor ya dio visto bueno a parte de las celdas | **Se respetan intactas** todas las celdas/ítems ya aprobados por el revisor (`Regla.Estado = Confirmada`, ítem en `GruposRevision` con `Estado = "Aprobada"` registrado por el usuario, objeto con `EstadoRevision = Aprobado`, o celda marcada como aprobada en Excel/control): **no se modifica su valor, su fórmula ni su estado/color de aprobación**. Solo las celdas aún no revisadas o pendientes (`Regla.Estado = Propuesta`, ítem en `GruposRevision` con `Estado = ""` [sin marca] o `"Observada"` [`Grave = false/true`], o celda sin revisar) pasan a actualización. Si se detecta una discrepancia importante contra el plano en una celda ya aprobada, no se sobrescribe: se registra una nota `Observación` / `Pendiente` para decisión del revisor. *(Los ajustes puramente técnicos de reparación de vínculos rotos en MLINK —como fijar `PorCriterio = false`, `Espacio = ""`, completar `Partida` vacía o migrar estados heredados— sin alterar valor, fórmula ni estado `"Aprobada"` sí pueden aplicarse avisando al usuario.)* |
| **`No` (rehacer completo)** | Cambio de versión de planos, cambio integral de criterio o solicitud expresa de rehacer la partida desde cero | Se rehace y actualiza el **100 % del rango de la partida** contra el plano, incluyendo celdas previamente aprobadas, siempre tras confirmación explícita del usuario y respaldo verificado por hash. |

#### 1.4.1 Estructura y orden de los recuadros

Todo lo que sustenta un metrado va dentro del marco de la capa `_SUSTENTOS`, en cuatro grupos de izquierda a derecha con los títulos **TRABAJOS PRELIMINARES**, **SUBESTRUCTURA**, **SUPERESTRUCTURA** y **VARIOS**. Dentro de cada grupo los recuadros van de izquierda a derecha y luego hacia abajo, en el orden de las partidas de la hoja de metrados (`RES` / `M. PTE`). Para la serie de puentes el orden es:

| Título | N.º | Recuadro | Partidas | Vistas que debe contener |
| --- | --- | --- | --- | --- |
| TRABAJOS PRELIMINARES | 1 | Trazo, topografía y replanteo | 1002.E | Planta general con el contorno, las medidas y el área |
| SUBESTRUCTURA | 1 | Excavación y relleno para estructuras | 501.E, 502.A, 205.B | Perfil con el área de excavación y perfil con el área de relleno, por estribo |
| | 2 | Concreto de estribos y solado | 503.C, 503.H | Planta, elevación, sección y aleros, sombreados por elemento |
| | 3 | Acero de refuerzo de estribos | 504.A | Armaduras y despiece |
| | 4 | Encofrado de estribos | 515.A, 515.B, 515.C | Planta, elevación, sección y aleros, sombreados por cara interior o exterior y por el NAME |
| SUPERESTRUCTURA | 1 | Vigas metálicas (solo puentes con viga metálica) | 1003.A, 1015.A, 1016.A, 1215.A | Distribución, elevación y alas de viga, diafragmas, rigidizadores, arriostre y contraflecha |
| | 2 | Concreto de losa y vigas | 503.A o 503.C (y 515.B si comparte vistas) | Planta de losa, sección transversal, secciones en diafragmas |
| | 3 | Acero de refuerzo y postensado | 504.A, 1010.A | Armadura de losa, vigas y diafragmas, despiece y cables |
| | 4 | Encofrado de losa y vigas (solo si tiene vistas propias) | 515.B | Secciones con el perímetro encofrado |
| | 5 | Losas de aproximación | 503.C, 503.H, 504.A, 515.A | Planta y secciones de encofrado y armadura |
| | 6 | Muro New Jersey | 503.D, 504.A, 515.A | Encofrado y armadura |
| VARIOS | 1 | Placa informativa | 803.C | Detalle y corte |
| | 2 | Sumidero | 1018.A (540.C) | Detalle de sumidero |
| | 3 | Pavimento y vereda | 417.A, 423.A, 1070.A | Planta de losa y sección transversal |
| | 4 | Junta de dilatación | 1005.A | Detalle de junta |
| | 5 | Dispositivos de apoyo | 1004.x, 1017.A | Apoyos por estribo, neopreno y sus cortes, refuerzo en zona de apoyos |
| | 6 | Dispositivos de control sísmico (si el puente los tiene) | 1007.A | Detalle y secciones |
| | 7 | Barra y perno de anclaje | 1020.x, 1021.A | Detalle de perno de anclaje |
| | 8 | Baranda metálica | 1008.A | Módulo típico, extremos, detalle y secciones |

Los códigos del rótulo son los que usa la hoja de ese puente: si difieren de la tabla, manda la hoja. Un recuadro sin partida en el puente se omite y los siguientes suben. Las partidas que no se miden en un dibujo (transporte 700.x, ensayos, mitigación) no llevan recuadro.

#### 1.4.2 Reglas para ordenar la zona

1. **Medidas (en unidades del dibujo).** Cada recuadro es un bloque `MTR-REC-A3` a `MTR-REC-A10` de la plantilla `MTR-PUENTES.dwg`, a escala 1 y del menor tamaño donde caben sus vistas. La primera fila empieza 20 por debajo del borde superior de `_SUSTENTOS`, y los cuatro grupos empiezan cada 230 desde la derecha del marco de `_LAYSINC`.
2. **Encabezado.** Va en los atributos del bloque: `GRUPO`, `PARTIDAS` (formato `códigos  NOMBRE`, por ejemplo `503.C / 503.H  CONCRETO DE ESTRIBOS Y SOLADO`) y `PLANOS`. Ningún dibujo entra en la franja. Los tamaños, usos y reglas están en `DIRECTIVA_PREPARACION_PRELIMINAR_METRADO.md`, sección 3.
3. **Una vista, un recuadro.** Cada vista va en el recuadro de la partida que mide. Si dos recuadros necesitan la misma vista (por ejemplo la planta de losa para concreto y para pavimento), se copia en ambos.
4. **Mover, no rehacer.** Lo que ya está en la zona se **mueve** para conservar su identificador (handle). Copiarlo y borrar el original, o volver a dibujarlo, rompe los vínculos VM del Excel. Solo se **copia** lo que viene del área de láminas, que no se toca.
5. **Antes de mover** se comprueba que ninguna ventana de presentación mire la zona.
6. **Material sin partida.** Lo que no corresponde a ninguna partida no se borra: queda dentro de `_SUSTENTOS` en un recuadro `SIN CLASIFICAR (POR DEPURAR)`, a la derecha de Varios, y se informa para su limpieza aprobada.
7. **Verificación.** Al terminar se compara con el archivo anterior: ningún objeto perdido, mismas medidas de cotas, mismas ventanas de presentación y ningún objeto de sustento fuera de su recuadro. Luego se revisa la zona a la vista.

#### 1.4.3 Color de las capas: blanco/negro, no negro fijo

En los `*_MTR.dwg` ninguna capa lleva negro fijo, porque no se lee sobre fondo oscuro. Las capas en color **250** o en negro RGB **0,0,0** pasan a color **7** (blanco/negro), que se adapta al fondo.

1. **Incluye** las capas de referencia externa (`XREF|capa`): con `VISRETAIN = 1` el color queda guardado en el `_MTR` y no se toca el DWG referenciado.
2. **Objetos con negro propio.** Los objetos en color 250 o RGB 0,0,0 no siguen a la capa: pasan a **por capa**, igual que los estilos de cota con color 250. Las cotas y los hatch asociativos no se modifican en lote, porque AutoCAD los recalcula y puede cambiar su geometría; se informan.
3. **No incluye** los grises (251 a 254 y RGB 64,64,64 del asfalto).
4. **Ploteo.** La tabla `.ctb` asigna la pluma por número de color: antes de plotear se comprueba que las plumas 7 y 250 tengan el mismo grosor y color.
5. **Verificación.** Se exporta a DXF el archivo corregido y una copia guardada sin cambios, y se comparan: solo deben diferir esas capas y esos objetos.

Rutina: comandos `CAPAS7` (capas) y `OBJ7` (objetos) en `DEV/01_Metrados/MTR_DESPIECE/capas7.lsp`.

## 2. Parámetros del metrado

Qué hay que definir para procesar un metrado. Si se pide procesar, siempre hacen falta los obligatorios y los necesarios de la partida. Los opcionales se usan si están definidos y, si no, se aplica el valor por defecto.

### 2.1 Obligatorios (sin ellos no se empieza)

| Parámetro | Qué es | Valor por defecto |
|---|---|---|
| Partida | Código, nombre y unidad, por ejemplo P1018-01, 1018.A SUMIDERO PARA PUENTE, u | Ninguno |
| Archivo y hoja | Excel de cada puente y la hoja de metrados (`M. PTE xx`) | Ninguno |
| DWG fuente | Plano de cada puente (el `_MTR`) | Ninguno |
| Tipo de proceso | Revisión o actualización (sección 1) | Se pregunta |
| Modalidad de metrado | Tradicional o Complementos VM (sección 1.3) | Se pregunta |
| Respetar aprobados | `Sí` (respetar celdas ya aprobadas y actualizar solo lo pendiente) o `No` (rehacer todo el rango de la partida) (sección 1.5) | Se pregunta (por defecto seguro: `Sí`) |
| Carpeta de respaldos | Dónde queda la versión anterior (ver `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`) | `90_ARCHIVE\YYYY-MM-DD_reason\` |
| Fuente de verdad | Qué manda cuando el Excel y el plano difieren | El plano |
| Regla de visibilidad | Qué cuenta del plano | Si existe en `_SUSTENTOS`, manda el recuadro (sección 1.4); si no, solo lo visible en un layout |

### 2.2 Necesarios (según la partida; sin ellos el resultado es dudoso)

| Parámetro | Qué es | Valor por defecto |
|---|---|---|
| Elemento y vista | Dónde se mide: título de la vista y lámina | Se lee del plano |
| Dato que se verifica | Cantidad, longitud, Ø, @, etc. | Lo que defina la partida |
| Qué manda al medir | Acotación o dibujo | Acotación |
| Anotaciones que señalan un elemento | Texto, MULTILEADER o LEADER con flecha | Texto junto al elemento, más MULTILEADER con flecha |
| Convención de lados | Qué lámina o vista es izquierda o derecha | Según el membrete; confirmar en cada puente |
| Tolerancia de asociación | Diferencia aceptada entre una cota y el dibujo | 0.05 (hasta 0.15 en tramos cortos) |
| Estructura del Excel | Filas y fórmulas de la partida, y dónde están los subtotales | Se lee del Excel |

### 2.3 Opcionales

| Parámetro | Qué es | Valor por defecto |
|---|---|---|
| Umbral de cambio fuerte | Cambio que se aplica pero queda en amarillo, solo en revisión | 25% |
| Orden de partidas | Qué partida va primero en cada puente | Orden del Excel |
| Una copia de la directiva | Dónde guardar | `Documentation/metrados/` |
| Registro externo | Página de Notion para los resultados | Ninguno |
| Fecha en comentarios | Texto que antepone el comentario | `Revisión AAAA-MM-DD` |

### 2.4 Ejemplo de valores definidos para un proyecto de serie de puentes

- Manda siempre la acotación sobre el dibujo.
- Un MULTILEADER con flecha puede señalar un elemento; uno con varias líneas de guía señala todo lo que toque.
- Láminas 04 = estribo izquierdo y 06 = derecho.
- Respaldos: `<carpeta de trabajo>\90_ARCHIVE\YYYY-MM-DD_reason\`.
- Resultados de los sumideros: base de seguimiento externa (p. ej. Notion).

## 3. Reglas comunes

### 3.1 Forma de trabajo

- Se trabaja sobre el mismo Excel del puente. Antes de editarlo se copia, con su mismo nombre, a `90_ARCHIVE\YYYY-MM-DD_reason\` y se verifica por hash (`DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`, sección 3). Nunca se sobrescribe un respaldo.
- El Excel se edita con Excel (COM), no con openpyxl. Los scripts de PowerShell se guardan en UTF-8 con BOM.
- Los DWG no se abren ni se modifican. En modalidad **Tradicional** (o en lote sin sesión abierta) se trabaja sobre copias con AutoCAD Core Console (`accoreconsole`), sin automatizar AutoCAD por COM. En modalidad **Complementos VM** en vivo se consulta el dibujo abierto en solo lectura a través del conector de `VinculosMetrado` (`:7794`–`:7797`) y los servidores MCP (`:7791` Excel / `:7790` app VMT), sin modificar el DWG original.
- Se comprueba que el respaldo no quede duplicado: si es idéntico al archivo actual, se borra.

### 3.1.1 Rango de la partida y resumen de metrados

- **Solo se trabaja dentro del rango de celdas de la partida**: desde la fila del título de la partida (la que enlaza con la hoja RES) hasta su fila `TOTAL`. No se editan, ni se mueven, ni se pintan celdas de otras partidas, aunque se parezcan, y las filas insertadas quedan dentro del rango. Antes de escribir se comprueba que cada celda a modificar esté en ese rango, y al terminar se comprueba que las celdas fuera de él no cambiaron.
- La hoja RES (el resumen) solo se modifica en lo que la tarea pide, como el código de la partida o el **sombreado de estado de la fila de la partida revisada** (`A:E`), y no en sus cantidades, que son fórmulas. El mismo sombreado de estado se aplica en la fila de código y nombre de la partida en la hoja `M. PTE xx`.
- **El resumen de metrados del archivo es contexto complementario**: sirve para orientarse, no para decidir un valor. Se usa para ubicar la partida, ver qué otras partidas hay y qué código usan, ver las unidades y el total que ya recoge cada puente, y comparar el total con los puentes similares. Un dato del resumen no reemplaza lo que dice el plano.

### 3.2 Qué cuenta del plano

- **Prioridad `_SUSTENTOS` (sección 1.4):** si la partida ya tiene sus elementos dentro de un recuadro de `_SUSTENTOS`, se trabaja directamente sobre ese recuadro sin volver a contrastar vigencia con los layouts hasta nuevo aviso.
- **Identificación inicial (cuando aún no está en `_SUSTENTOS`):** solo cuenta lo que se ve en un layout —dentro de una ventana y de su recorte, con la capa encendida y no congelada ni en general ni en esa ventana—. Una vez identificado el dibujo vigente, se copia a su recuadro en `_SUSTENTOS`.
- La vista se identifica por el título más cercano dentro del mismo recuadro o ventana.

### 3.3 Códigos y filas

- Primero se comprueba que la partida y sus elementos estén completos. Los que falten se insertan como filas pintadas completas de **verde tenue** `RGB(226,239,218)`, en el grupo más probable o al final de la sección más general.
- Si los planos muestran un elemento con otro código de partida, se avisa. El código se cambia solo con el visto bueno del usuario.

### 3.4 Colores y comentarios

- **Sin color:** confirmado sin cambios.
- **Azul claro `RGB(221,235,247)`:** en modo actualización, valor reemplazado con **dato directo del plano** (cota, nota o cantidad explícita). En modo revisión, valor sin verificar o supuesto. Siempre en celdas de cálculo directo.
- **Verde tenue `RGB(226,239,218)`:** fila nueva insertada desde el plano (elemento que faltaba en el Excel).
- **Naranja tenue `RGB(252,228,214)`:** en modo actualización, valor calculado con lo disponible, estimado por referencia de metrados similares (pasos 2 y 3) o conflicto resuelto por criterio (requiere confirmar criterio).
- **Amarillo `RGB(255,235,156)`:** revisar (modo revisión), o sin verificar (modo actualización: el plano no lo cubre y quedó el valor previo).
- **Rojo tenue `RGB(255,199,206)`:** alerta / posible doble conteo (código del Excel que no está en el plano) o contradicción fuerte.
- Cada celda cambiada o marcada lleva un comentario con el motivo (en modalidad **Tradicional**, como comentario incrustado de Excel; en modalidad **Complementos VM**, como entrada tipificada con `titulo`, `tipo` y Markdown en el **historial de notas VMT `vmt_nota`** —`Revisión`/`Medición` para azul y verde, `Supuesto` para naranja, `Pendiente` para amarillo y rojo por resolver, `Referencia`/`Observación` para confirmaciones—, retirando comentarios incrustados clásicos dentro de la partida y manteniendo siempre los colores de sombreado).
- **Sombreado a nivel de partida (fila en `RES` `A:E` y fila de código/nombre en `M. PTE xx`):** solo se sombrean las partidas ya revisadas o actualizadas (las no procesadas quedan sin color), según la prioridad más alta presente dentro de su rango:
  1. **Rojo tenue `RGB(255,199,206)`:** contiene alertas críticas / códigos sobrantes o contradicción fuerte.
  2. **Amarillo `RGB(255,235,156)`:** sin rojo, pero contiene celdas sin verificar.
  3. **Naranja tenue `RGB(252,228,214)`:** sin rojo ni amarillo, pero contiene datos calculados/supuestos o conflictos resueltos por criterio.
  4. **Azul claro `RGB(221,235,247)`:** actualizada al 100% con datos directos del plano (sin pendientes).
  5. **Verde tenue `RGB(226,239,218)`:** revisada y confirmada conforme al 100% (sin cambios ni observaciones).

### 3.5 Entregables

1. El Excel con los cambios, las marcas y los comentarios.
2. Un resumen con cambios, celdas marcadas y motivo.
3. Actualización de `CHANGELOG.xlsx` (hojas `CHANGES`, `FILES` y `PENDING`) y, si el proyecto lo usa, de la hoja `AVANCE` de `CONTROL_METRADOS.xlsx`. En una carpeta que aún no adoptó la estructura, el historial sigue en la hoja `LOG`.
4. En modalidad **Complementos VM**: vínculos guardados en el libro (`urn:coad:vinculosmetrado:1` + espejo `<libro>.vmx.json`) y/o `<excel>.vmt.json`, e informe CSV por celda (`vmt_informe` / **Informe CSV**).
5. Opcional: la página de resultados en Notion.

### 3.6 Control por secciones con recuadros de estado

Se aplica cuando el metrado sale de muchas secciones (por defecto, **20 o más**) o cuando algunas son complejas. Cada sección se controla por separado y su resultado se ve en el plano y en el Excel.

**Estados**

| Estado | Significado | Capa |
|---|---|---|
| `CONFORME` | Todos los controles pasan | `95-EMET-CONF` (verde) |
| `REVISAR` | El valor está calculado, pero falta confirmar un dato | `95-EMET-REV` (naranja) |
| `ERROR` | Falta información o hay una contradicción: el valor no es confiable | `95-EMET-ERR` (rojo) |
| `NO APLICA` | La sección no lleva la partida. No suma ni entra en el promedio | `95-EMET-NA` (gris) |

**Recuadro en el plano**

1. Un recuadro de línea gruesa alrededor de cada sección, por fuera del marco que ya tenga, con el nombre de la sección y el estado **escrito**. El color solo no basta: el plano puede tener marcos verdes o rojos con otro significado.
2. Junto al nombre, una línea por partida con su cantidad y su propio estado. El recuadro toma el más desfavorable.
3. El motivo de cada `REVISAR` y `ERROR` se escribe en la sección (`95-OBS-ABIERTA`) y en el Excel.
4. Los textos del recuadro no superan la altura del título de la sección (en secciones de 40 × 25 m: rótulo 0.50 m, motivo y nota 0.40 m) y cada uno empieza donde termina el anterior, según su alto real. Con posiciones fijas, un motivo de tres líneas tapa la nota.
5. Si en una copia hay varias partidas, el rótulo lleva el código de la partida. Un recuadro se compara solo con el Excel de esa partida.
6. Las capas de estado no se imprimen.
7. Una sección que sí mide algo pero cuyo alcance puede estar en otro plano no es `ERROR`: se respeta lo dibujado, queda en `REVISAR` y el usuario confirma.
6. Los elementos que recortan una medida (muros, alcantarillas) se buscan en todas las capas del dibujo, no solo en las previstas.
7. Una instrucción que el usuario deja en una sección se busca en todas las demás antes de aplicarla. Se informa cuántas cambian y cuánto cambia la cantidad.
8. Las áreas rotuladas junto a cada sección se contrastan con el dibujo antes de exportarlas. Un rótulo puede estar en 0.00, repetir el de otra partida o sumar dos capas en todo un corredor. La hoja guarda el rótulo tal como está, el valor usado y el motivo cuando no coinciden.
9. Antes de sumar un área nueva se comprueba qué incluye ya el rótulo vecino, para no contarla dos veces.

**Controles mínimos por sección**

| Control | Si falla |
|---|---|
| La sección del plano es la misma que se calculó (posición y vértices) | Se omite y se informa |
| Los datos cubren todo el recinto que se mide | `ERROR`, salvo que la directiva de la partida acepte cerrarlo con una línea vertical: entonces es solo una nota |
| Rótulos, progresiva y cotas coinciden con el dibujo | `REVISAR`; `ERROR` si la diferencia es grande |
| No hay áreas ni volúmenes negativos | `ERROR` |
| La sección coincide con la planta (largo, piezas en cada extremo) | `REVISAR` |
| La cantidad por metro no es atípica para su tipo | `REVISAR` |
| El área medida en AutoCAD coincide con el rótulo (0.02 m²) | `ERROR` |

**Secciones complejas:** se marcan cuando reúnen dos o más condiciones especiales (muros, líneas incompletas, varios recintos en una zona, estructuras fuera de lo común). Se revisan una por una, aunque salgan `CONFORME`.

**Orden de trabajo:** calcular → controlar → probar en una copia → dibujar recintos, rótulos y recuadros → volver a medir en AutoCAD → comparar. Las tolerancias se escriben en el Excel. Al corregir una sección se repite el control y se actualiza su recuadro. Un total que incluye secciones en `REVISAR` o `ERROR` se entrega con el desglose por estado.

**Observaciones pospuestas:** si el usuario pide emitir antes el reporte, los tipos de observación que indique pasan a `95-OBS-POSPUESTA`. No cuentan en el estado y quedan en una lista aparte del Excel. No se borran.

**Archivo guía:** si existe el mismo dibujo resuelto a mano, el resultado final se compara con él extremo por extremo o sección por sección, no solo por el total. Lo que se repite se escribe como regla en la directiva de la partida; lo demás se guarda como caso. Ver la skill `aprender-casos-de-dibujo`.

**Longitudes por sección:** valen los mismos estados cuando la sección da una longitud y no un área. Antes de medir se identifica qué línea recibe la partida y después se recorta por terreno y por muros. Un trazo mucho más largo que la plataforma suele ser un contorno de trabajo, no el metrado.

**Secciones en `ERROR` en un promedio:** no valen cero. Con medida parcial suman esa medida; sin medida se saltan y se promedia entre las vecinas. En los dos casos se informa aparte cuánto del total sale así.

**Usar la geometría que ya existe:** antes de dibujar un trazo se busca en el plano la línea que ya lo define, también en capas apagadas o congeladas. Se comprueba que cubre todo lo que pide la partida y se recorta. Si no lo cubre, la sección es `ERROR`: no se completa por suposición.

**Datos de otra partida:** si al controlar una partida aparece un dato dudoso de otra, se deja como nota y en el reporte. No cambia el estado de la sección.

Para alcantarillas lo hace `PrepMetradoAlc` (`PMAMETRADO` y `PMACONTROL`). Para perfilado en corte, `MetradoPerfilado` (`MPFLOTE` y `MPFCONTROL`).

### 3.7 Varias partidas en la misma copia

- Cada partida dibuja en **capas propias**: su capa de trazo y sus capas de estado, motivos y notas con el código al final (por ejemplo, `95-EMET-CONF-201B`).
- Sus objetos llevan un XDATA propio, para que ninguna rutina mida o borre los de otra partida.
- La copia guarda **un estado de capas por partida** (por ejemplo, `201.B_DESBROCE`), que deja visible solo lo necesario para revisarla.
- Un trazo recortado nunca reemplaza a la línea del proyecto. La línea completa se conserva: otra partida puede necesitarla.
- Al agregar una partida se vuelve a medir la anterior, para comprobar que no cambió.

## Historial

- 2027-01-02 (rev. 6): se armoniza §1.5 (`Respetar aprobados`) retirando los antiguos estados del esquema 1 (`Directo`, `Supuesto`, `Revisar`, `Alerta`) y alineando la tabla a los estados vigentes de **MLINK `0.8.4`** (`""` sin marca, `"Aprobada"`, `"Observada"` + `Grave`, `"No aplica"`), detallando los ajustes técnicos permitidos sin alterar aprobaciones (`PorCriterio = false`, `Espacio = ""`, completar `Partida` vacía).
- 2027-01-02 (rev. 5): se actualiza §1.3 al nuevo esquema **MLINK `0.8.4`** (`Esquema 2–3`, estados `""` / `"Aprobada"` / `"Observada"` + `Grave` / `"No aplica"`, campos `Sustento`, `ValorMarcado`, `Repintar`, `AnclasRevision`, `PropiedadesNotas`, comentarios unificados en `Notas` y preservación in-place al editar en lote); y se consolida en §1.4 punto 5 el **catálogo cerrado de estilos oficiales de `MTR-PUENTES.dwg` (`_LAYSINC`)** clasificado por Tipo × Propósito × Estilo (12 capas con `DIMLAYER = "00-MTR"`, 4 `DimStyle` incluyendo `DIM-STL-MTR-DET` `< 1.50 m` y `DIM-STL-MTR-OBS`, 3 `MLeaderStyle`, 4 `TextStyle`, 5 `HATCH` con transparencia 65–70 % y 2 bloques `MTR-CNT` / `MTR-CNT-OBS`), incorporando además la **regla de acotación explícita obligatoria** (crear siempre `DIMENSION` visible cuando una medida solo exista implícitamente en líneas/polilíneas) y la **regla de baja carga visual, cercanía al elemento y redistribución controlada de vistas dentro del recuadro** (`MOVE` preservando handles) cuando falte espacio.
- 2026-12-31 (rev. 4): se precisa en §1.3 punto 2 que al redactar notas (`vmt_nota`) **no es necesario ni requerido incluir nombres o números de `handles` del DWG**, dado que la vinculación directa de MLINK con los objetos ya cubre esa trazabilidad.
- 2026-12-31 (rev. 3): se refuerza §1.4 punto 5 estableciendo que toda acotación auxiliar creada (`00-MTR`, `DIM-STL-MTR` / `DIM-STL-MTR-HL`) debe dibujarse **directamente sobre el dibujo estructural correspondiente** (prohibiendo cotas flotantes aisladas sobre líneas sintéticas en espacio vacío); si la vista geométrica necesaria no existe en el recuadro (p. ej. planta de tablero en `MURO NEW JERSEY`), se trae una copia 1:1 de esa vista dentro del mismo recuadro y se acota directamente sobre ella.
- 2026-12-31: el grupo de revisión de MLINK pasa a ser obligatorio cuando la partida tiene observaciones o datos por revisar (§1.3).
- 2026-12-31: se agrega a la lista la directiva de vigas metálicas (`1003.A`, `1015.A`, `1016.A` y `1215.A`), con su criterio de metrado y las mejoras propuestas para la planilla.
- 2026-12-30 (rev. 2): se actualizan §§1.3, 1.4, 1.5 y 2.1 con cuatro mejoras estructurales: (1) confinamiento espacial estricto en Excel (rango de partida) y AutoCAD (objetos estrictamente dentro del recuadro `MTR-FILA-*` de la partida, trayendo copias o creando elementos auxiliares dentro del mismo recuadro) más la regla técnica MLINK `PorCriterio = false` y `Espacio = ""` en vínculos por handles explícitos (evitando barridos de 200+ objetos del espacio Modelo) y verificación exacta de índice `Sub = N`; (2) estándar visual mejorado en `MTR-PUENTES.dwg` (`00-MTR` Cian `4`, `00-MTR-AUX` Verde menta `92` `DASHED2`, `MTR-TXT` Arial Bold, `DIM-STL-MTR` con ticks 45° + ext. discontinuas + máscara `DIMTFILL=1`, `DIM-STL-MTR-HL` Naranja con puntos + texto amarillo recuadrado `DIMGAP=-0.08`, `MLE-STL-MTR` con marco) y regla de no superposición; (3) autorización controlada para depurar carga visual innecesaria dentro de `_SUSTENTOS` (ej. estratigrafía/sondajes en corte y relleno); y (4) parámetro obligatorio `Respetar aprobados` (`Sí` / `No`, §1.5 y §2.1).
- 2026-12-30: se refuerza §1.4 punto 5 precisando que toda cota (`DIMENSION`) o elemento anotativo auxiliar debe dibujarse estrictamente dentro del recuadro exacto (`MTR-FILA-*`) de la partida en curso dentro de `_SUSTENTOS`, prohibiendo vincular o acotar una partida en recuadros de otras partidas o fuera de `_SUSTENTOS`.
- 2026-12-31: el grupo de revisión de MLINK pasa a ser obligatorio cuando la partida tiene observaciones o datos por revisar (§1.3).
- 2026-12-31: se agrega a la lista la directiva de vigas metálicas (`1003.A`, `1015.A`, `1016.A` y `1215.A`), con su criterio de metrado y las mejoras propuestas para la planilla.
- 2026-12-29: los respaldos y el registro de cambios pasan a `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md` (secciones 2.1, 2.4, 3.1 y 3.5).
- 2026-12-29: contraste de las áreas rotuladas con el dibujo (sección 3.6).
- 2026-12-27: los recuadros de `_SUSTENTOS` pasan a bloques de tamaño fijo `MTR-REC-A3` a `MTR-REC-A10` de la plantilla `MTR-PUENTES.dwg`. Cambian 1.4, 1.4.1 y las reglas 1 y 2 de 1.4.2.
- 2026-12-27: se agrega `DIRECTIVA_PREPARACION_PRELIMINAR_METRADO.md` y la regla 2 de 1.4.2 pasa de rótulo a encabezado con grupo, partidas y códigos de plano.
- 2026-12-27: se agrega la sección 1.4.3: las capas en negro fijo (color 250 o RGB 0,0,0) de los `*_MTR.dwg` pasan a color 7 (blanco/negro), y los objetos con negro propio a por capa.
- 2026-12-24: se agrega la sección 3.7, varias partidas en la misma copia.
- 2026-12-24: una instrucción puesta en una sección se revisa en todas (sección 3.6).
- 2026-12-23: estado `NO APLICA`, alcance por confirmar y búsqueda de recortes en todas las capas (sección 3.6).
- 2026-12-23: en la sección 3.6 se agrega usar primero la geometría existente, buscándola también en capas ocultas.
- 2026-12-23: se agrega la directiva 210.A y, en la sección 3.6, las longitudes por sección, las secciones en `ERROR` dentro de un promedio y los datos dudosos de otra partida.
- 2026-12-23: en la sección 3.6 se agregan las observaciones pospuestas y la comparación con un archivo guía.
- 2026-12-22: se agrega la sección 3.6 (**control por secciones con recuadros de estado**): estados `CONFORME`, `REVISAR` y `ERROR`, controles mínimos, secciones complejas y nueva medición en AutoCAD. Obligatoria en metrados con muchas secciones.
- 2026-12-22: se agrega la directiva de 515.A, 515.B y 515.C en estribos, con la separación por cara interior o exterior y por el NAME.
- 2026-12-22: se agrega la directiva de 503.C y 503.H en estribos, con la partición del volumen por pieza.
- 2026-12-22: se agregan las secciones 1.4.1 y 1.4.2: **estructura y orden fijo de los recuadros de `_SUSTENTOS`** por título y partida, vistas que debe contener cada uno, medidas, rótulo con códigos, regla de mover sin rehacer (conserva los vínculos VM), recuadro `SIN CLASIFICAR (POR DEPURAR)` y verificación final.
- 2026-12-19: se incorporan **`VMX 0.4.3` / `VMT 0.2.2`**: **ficha persistente por objeto** dentro del libro (`Objeto`, `Capa`, `Medida`, `Texto`, `Valor extraído` y columna editable **`Comentario`** vía `vmt_objeto` o `vmt_regla_poner.objetos`) visible sin tener AutoCAD abierto, y aviso automático de dibujo distinto protegiendo la caché guardada.
- 2026-12-19: se incorporan las capacidades de **`VMX 0.4.2`**: vista consolidada **Toda la celda** (un solo listado e **Ir a objetos** de todas las sub-celdas a la vez), modo **Solo referencia** (`referencia = true`) para vincular listados de sustento en fórmulas complejas sin falsos `Difiere`, soporte de sub-celdas en fórmulas que combinan números y referencias (`=18.89-0.05*2+2*C405`, `=ROUNDUP((18.89-2*0.05)/K408,0)-1`), notas sin `Sub = 0` fantasma y huellas estables en bloques repetidos.
- 2026-12-19: se refuerza la metodología de metrado con **Complementos VM**: (a) **creación de objetos de apoyo en `00-MTR` (`_LAYSINC`)** dentro de `_SUSTENTOS` para toda celda que requiera un dato del DWG sin objeto/cota directa (incluyendo supuestos para validación y corrección visual de criterio en AutoCAD); y (b) **revisión y notas estrictamente independientes celda por celda**, sin agrupar varias celdas bajo una sola nota representativa, vinculando cada celda exacta al objeto exacto del problema.
- 2026-12-19: se incorporan los cambios de **`VMX 0.4.0`**: **historial de notas por celda** con `titulo`, `tipo` (`Revisión`, `Observación`, `Supuesto`, `Pendiente`, `Referencia`, `Medición`), texto en **Markdown**, estado `Resuelta` y correspondencia tipo ↔ paleta de 5 colores; panel de 3 pestañas (`Celda`, `Notas`, `Índice` con filtros, alertas y pendientes `⚑`); entrada automática `Medición` al escribir y nota de compatibilidad con `0.3.x`.
- 2026-12-19: en modalidad **Complementos VM**, los comentarios de cambios y observaciones se guardan exclusivamente en **Nota VMT (`vmt_nota`)**, retirando los comentarios incrustados clásicos de Excel en la partida procesada y manteniendo los colores de sombreado de la paleta de 5 colores.
- 2026-12-19: se incorporan las mejoras de `VMT 0.2.1` / `VMX 0.3.1` (puerto `:7794` para AutoCAD 2024, paso automático de foco Excel↔AutoCAD, *Seleccionar al ir* con pinzamientos, *Insertar en la celda* `Ctrl+Enter` y `=` automático) y las reglas de vinculación limpia: **solo vincular celdas/sub-celdas que almacenan datos directos de objetos del plano** y usar `Propiedad = Medicion` en cotas con texto sobreescrito (`H/2`, `var.`).
- 2026-12-18: se agrega la sección 1.4 (**Zona de sustentos `_SUSTENTOS` y estilos `_LAYSINC`**): verificación previa de existencia en recuadros `_SUSTENTOS`, trabajo directo sobre el recuadro sin re-validar layouts una vez ubicado, reporte de saturación previo a limpieza, uso de recuadros como `Zona` VM y estilos oficiales de anotación (`Standard`, `DIM-STL-MTR`, `DIM-STL-MTR-HL`, `MLE-STL-MTR`).
- 2026-12-18: se agrega el parámetro obligatorio **Modalidad de metrado** (`Tradicional` vs `Complementos VM`) en las secciones 1.3, 2.1, 3.1 y 3.5, integrando el flujo de `VinculosMetrado` (`VMT`, AutoCAD/Civil 3D) y `VinculosMetradoExcel` (`VMX`, Excel) en vivo por MCP y en lote por archivos `.vmt.json`/`.vmx.json`.
- 2026-12-12: se agrega el sombreado por estado a nivel de partida en la hoja `RES` (`A:E`) y en la fila de código y nombre de la partida en `M. PTE xx` (prioridad: rojo > amarillo > naranja > azul > verde confirmado; partidas no procesadas sin color).
- 2026-12-12: se refina la clasificación de colores en modo actualización a 5 categorías: azul claro (dato directo del plano), verde tenue (fila nueva insertada), naranja tenue (calculado/supuesto o conflicto resuelto por criterio), amarillo (sin verificar) y rojo tenue (alerta/código sobrante o contradicción fuerte).
- 2026-12-12: se agrega la sección 3.1.1: solo se trabaja dentro del rango de celdas de la partida y el resumen de metrados del archivo sirve como contexto complementario.
- 2026-12-12: se agrega la sección 1.2, con el reconocimiento de elementos que no son bloques (objetos sueltos en capas afines, conteo por posición distinta, y qué cota da el largo).
- 2026-12-12: se agrega el criterio de completado (sección 1.1): dato directo, cálculo con lo disponible, referencia de metrados similares, y solo si no alcanza se deja sin cambios.
- 2026-12-12: versión inicial. Se agregan el tipo de proceso (revisión o actualización), la regla del azul para el modo actualización (azul en lo reemplazado, amarillo en lo sin verificar) y la lista de parámetros del metrado, clasificados en obligatorios, necesarios y opcionales.
