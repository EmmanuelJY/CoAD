# Directivas para revisar metrados de la partida 504.A Acero de refuerzo fy=4200 kg/cm2 contra planos

Partida del metrado: **504.A ACERO DE REFUERZO FY=4200 KG/CM2** (código P0504-01).

Documento vivo. Se actualiza al terminar cada puente con lo aprendido.
Historial al final.

## 0. Tipo de proceso y parámetros

**Alcance confinado (Excel y AutoCAD):** en Excel solo se trabaja y vincula dentro del rango de celdas de la partida (fila del título hasta su fila TOTAL), usando el resumen como contexto complementario (directiva general §3.1.1); en AutoCAD solo se vinculan objetos contenidos dentro del recuadro `MTR-FILA-*` correspondiente a la sección de `504.A` en `_SUSTENTOS` (§1.4).

El tipo de proceso (revisión o actualización), la **modalidad de metrado** (`Tradicional` o `Complementos VM`, §1.3), el trabajo en recuadros **`_SUSTENTOS`**, la depuración de carga visual innecesaria y los estilos diferenciados de **`MTR-PUENTES.dwg` / `_LAYSINC`** (§1.4), el parámetro obligatorio **`Respetar aprobados`** (`Sí` / `No`, §1.5 y §2.1), la lista de parámetros del metrado y la paleta de 5 colores están en `DIRECTIVAS_GENERALES_METRADOS.md`.

- Esta directiva se aplicó en **modo revisión**: se compara el Excel con el plano, y los casos dudosos se marcan en rojo y amarillo.
- En **modo actualización** se omite la comparación: todo dato que el plano da reemplaza al del Excel, sin umbral del 25%. Se aplica la paleta de 5 colores de la directiva general: **azul claro** `RGB(221,235,247)` en datos directos del plano, **naranja tenue** `RGB(252,228,214)` en datos calculados/supuestos (pasos 2 y 3) o conflictos resueltos por criterio, **verde tenue** `RGB(226,239,218)` en filas nuevas insertadas desde el plano, **amarillo** `RGB(255,235,156)` en lo sin verificar (el plano no lo cubre), y **rojo tenue** `RGB(255,199,206)` en códigos sobrantes que no existen en el plano (posible doble conteo) o contradicciones fuertes. Las barras pueden estar dibujadas como polilíneas, líneas o bloques: ver la sección 1.2 de la directiva general.

## 1. Alcance y forma de trabajo

- Se revisa un puente a la vez. No se pasa al siguiente sin la confirmación del usuario.
- El orden dentro de cada puente es por partida:
  1. Primero el acero de subestructura (grupo 1002, partida 504.A).
  2. Después el resto de partidas, cuando se pida.
- Los cambios se hacen sobre el mismo Excel del puente, que el usuario abre para revisar, aplicando el parámetro **`Respetar aprobados`** (`Sí` por defecto seguro, directiva general §1.5).
- Antes de modificarlo se crea un respaldo idéntico, con su mismo nombre y verificado por hash SHA-256, en **`90_ARCHIVE\YYYY-MM-DD_<motivo>\`** (`DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`), sin sobrescribir nunca respaldos existentes y borrando los duplicados idénticos al finalizar. Todos los cambios se registran en **`CHANGELOG.xlsx`** y `CONTROL_METRADOS.xlsx`.
- El Excel se edita con Excel (COM), no con openpyxl, para no perder validaciones ni formatos. En modalidad **Complementos VM / MLINK `0.8.4`**, los metadatos se mutan in-place preservando todas las claves del esquema `2/3` (`urn:coad:vinculosmetrado:1` + `.vmx.json`).
- Los DWG originales (`00_SOURCE`) no se abren ni se modifican. En modalidad tradicional/lote se trabaja sobre copias con AutoCAD Core Console (`accoreconsole`); en modalidad VM se trabaja sobre `01_WORKING\*_MTR.dwg` (recuadros `_SUSTENTOS`) y/o vía conector `VMT`.

## 1.1 Parámetros particulares del proyecto o la situación

Cada proyecto puede fijar reglas propias. Se definen aquí antes de empezar y se respetan por encima de las reglas generales. Si un proyecto nuevo no las define, se usan los valores generales y se pregunta solo lo que cambie el resultado.

| Parámetro | Valor general | Ejemplo (serie de puentes) |
|---|---|---|
| Qué manda en una longitud: acotación o dibujo | Acotación | **Acotación siempre.** Aunque la polilínea mida otra cosa (gancho dibujado 0.40 y acotado 0.50), vale lo acotado |
| Diferencia aceptada entre la cota y el tramo dibujado para asociarla | 0.05 en los extremos; hasta 0.15 en tramos cortos (ganchos) | Igual |
| Anotaciones que pueden señalar un despiece | Texto sin flecha junto a la barra, etiqueta suelta del código | También **MULTILEADER o LEADER con flecha**, si la barra está acotada entera y solo ese código la señala. Un MULTILEADER con varias líneas de guía señala todas las barras que toque |
| Traslape en la longitud | Se resta en LONGITUD; la columna EMPALME lo suma | Igual |
| Lámina de cada estribo | Según el membrete | 04 = izquierdo, 06 = derecho (confirmar en cada puente) |
| Altura variable | Promedio `(máx+mín)/2` | Igual |
| Cambio de longitud que se aplica pero queda en amarillo | Más del 25% | Igual |
| **Refuerzo en zona de apoyos (`Refuerzo para Neoprenos`) — *solo para este proyecto (`1000 Puentes`)*** | No aplica por defecto (depende del proyecto) | **Sí, solo en este proyecto:** cuando las láminas vigentes de dispositivos de apoyo (`1004.A`/`1004.B`) incluyan el detalle `REFUERZO EN ZONA DE APOYOS` bajo los neoprenos, insertar al final de cada estribo de `504.A` subestructura la subsección `Refuerzo para Neoprenos` (tomando como ejemplo **Puente 01**, filas `934–936` y `976–978`, en **verde tenue** `RGB(226,239,218)` e incluyéndola en los `SUM` de cada estribo). Leer Ø, longitud, mallas/capas y barras por sentido del detalle vigente de cada puente (y `N° DE VECES` = apoyos por estribo en `1004.A`/`1004.B`), y copiar ese detalle dentro de un espacio libre del recuadro `504.A ACERO DE REFUERZO DE ESTRIBOS` en `_SUSTENTOS` para mantener los vínculos MLINK confinados al recuadro de la partida |
| **Longitud de distribución en puentes esviados (eje paralelo al estribo)** | Según plano | **En puentes con esviaje:** para barras longitudinales distribuidas a lo ancho del tablero o losa de aproximación (p. ej. `L4`/`L5` en losa y `LA1`/`LA2`/`LA5`/`LA6` en losas de aproximación), la longitud de distribución (`J`) se toma **paralela al estribo** (es decir, paralela al lado mayor esviado, p. ej. `19.46 m` en Puente 04 en lugar del ancho perpendicular `13.20 m`), acotando y vinculando esa dimensión en `00-MTR` dentro del recuadro correspondiente |
| **Descripción en paréntesis y orden de filas en columna `CODIGO`** | Código base del plano | Mantener el código base y agregar o corregir entre paréntesis la posición física **abreviada** —**`(Sup.)`**, **`(Inf.)`**, **`(Int.)`**, **`(Ext.)`**— **solo cuando sea claramente discernible en el plano** (sin forzar en estribos cerrados, barras en ambas caras ni quiebres/inclinadas). Ordenar los bloques y códigos de forma uniforme siguiendo el patrón de los Puentes 02 y 03 cuando sea identificable: en subestructura `Zapata` (`(Sup.)` → `(Inf.)` → `Borde largo/corto` o `Varillas Puntuales` → `Varillas de Montaje`) → `Pantalla` (`P1..P4/P5`) → `Aleros` (`A1..A8`) → `Parapeto` (`P5..P7` / `P6..P8`) → `Viga Cabezal` (`V01, V02` / `VC1, VC2`) → `Contrafuerte` (`C01..C04`) → `Refuerzo para Neoprenos` |

## 2. Fuente de verdad

- Manda el plano. El Excel es una versión anterior y se actualiza al plano.
  - Si el plano tiene barras que el Excel no tiene, se agregan filas.
- **Prioridad de recuadros `_SUSTENTOS` y depuración de carga visual (directiva general, §1.4):** primero se verifica si los despieces/vistas de acero de la sección (`504.A ACERO DE REFUERZO DE ESTRIBOS`, `504.A ACERO DE REFUERZO DE LOSA`, `LOSAS DE APROXIMACIÓN`, `MURO NEW JERSEY`) ya están en `_SUSTENTOS`. Si ya están, se trabaja directamente sobre el recuadro sin re-validar contra layouts hasta nuevo aviso; si faltan, se identifica el dibujo vigente en layouts y se lleva al recuadro correspondiente. Dentro de los recuadros de `_SUSTENTOS` (en `01_WORKING\*_MTR*.dwg` y con respaldo previo) se puede retirar carga visual innecesaria que dificulte la lectura humana sin afectar objetos vinculados ni geometría medible (por ejemplo, estratigrafía/sondajes en corte y relleno o simbología ajena a la partida).
- **Confinamiento estricto, catálogo cerrado (`MTR-PUENTES.dwg` / `_LAYSINC`), acotación explícita visible, baja carga visual y redistribución:** cualquier objeto vinculado en MLINK para `504.A` debe estar **exclusivamente dentro del recuadro exacto (`MTR-FILA-*`)** de la sección de acero en curso. Si hace falta un elemento o medida externa, se trae una copia dentro de ese recuadro o se crea un objeto auxiliar dentro del mismo recuadro. **Siempre que una longitud, ancho o desarrollo de barra no tenga una cota explícita visible en el plano** (aunque exista una polilínea o línea que cubra esa longitud internamente), **debe crearse la cota correspondiente (`DIMENSION` / `DIMARC` en `00-MTR`, fijando `DIMLAYER = "00-MTR"`)** y vincularse en MLINK para lectura inmediata del revisor. Toda cota nueva se coloca **directamente sobre la geometría del dibujo estructural medido y lo suficientemente apegada al objeto con baja carga visual** (nunca flotante en espacio vacío; trayendo copia 1:1 de la vista faltante cuando corresponda, p. ej. planta de tablero en `MURO NEW JERSEY`). Si falta espacio y la cota se superpone a otros elementos empeorando la visibilidad, **se redistribuyen ligeramente las vistas dentro del recuadro** (`MOVE` conservando handles). Se utilizan **exclusivamente** los estilos catalogados en **`MTR-PUENTES.dwg`** (sincronizados en los 12 planos): capas `00-MTR`, `00-MTR-AUX`, `00-MTR-EJE`, `00-MTR-HAT*` (transp. 65–70 %), `00-OBS`, `00-RECUADROS`; textos `MTR-TXT`, `MTR-TXT-TIT`, `MTR-TXT-DET`, `Standard`; cotas `DIM-STL-MTR` (medida directa), `DIM-STL-MTR-HL` (criterio/supuesto), `DIM-STL-MTR-DET` (detalles `< 1.50 m`: diafragma, apoyos `1/10`, ganchos) y `DIM-STL-MTR-OBS` (alerta/conflicto en `00-OBS`); directrices `MLE-STL-MTR`, `MLE-STL-MTR-HL`, `MLE-STL-MTR-OBS`; y marcadores `MTR-CNT` / `MTR-CNT-OBS`.
- **Reglas MLINK `0.8.4` limpias, notas sin `handles` y parámetro `Respetar aprobados`:** los vínculos explícitos por handles deben llevar **`PorCriterio = false` y `Espacio = ""`** (evitando barridos del espacio Modelo) y cada sub-celda (`Sub = N`) debe corresponder al N-ésimo literal numérico real de la fórmula de Excel. Al actualizar `.vmx.json` / `urn:coad:vinculosmetrado:1` se deben **preservar intactos todos los campos de MLINK `0.8.4`** (`Esquema 2/3`, `AnclasRevision`, `PropiedadesNotas`, `Grave`, `Sustento`, `ValorMarcado`, `Repintar` y estados `""` / `"Aprobada"` / `"Observada"` / `"No aplica"`). Al redactar notas `vmt_nota`, **no se incluyen nombres ni números de `handles`**, ya que la vinculación MLINK con los objetos del dibujo cubre esa trazabilidad. Antes de modificar celdas en Excel se aplica el parámetro **`Respetar aprobados`** (`Sí` por defecto seguro: no alterar valor, fórmula ni aprobación de celdas ya aprobadas por el revisor; `No`: rehacer todo solo con confirmación explícita).
- Solo cuenta lo que se ve en una presentación (layout) al identificar el dibujo vigente por primera vez:
  - El texto debe estar dentro de una ventana, dentro de su recorte.
  - Su capa debe estar encendida y no congelada, ni en general ni en esa ventana.
  - Las copias antiguas que quedan en el modelo fuera de las láminas no cuentan.
- El estribo se toma del membrete de la lámina: IZQUIERDO o DERECHO.
  - En los planos revisados, la lámina 04 es el estribo izquierdo y la 06 el derecho. Hay que confirmarlo en cada puente.
- El elemento se toma del título de la vista dentro de la misma ventana. Ejemplos: ARMADURA EN ZAPATA, PANTALLA, ALEROS, PARAPETO Y CABEZAL.

## 3. Qué se compara en cada fila

### 3.0 Primer paso: los códigos están completos

Antes de comparar valores, se revisa que cada código del plano esté en el Excel. El código tiene que estar visible en un layout y pertenecer a la partida revisada, y se revisa por estribo. También se mira lo contrario: un código del Excel que no está en el plano.

Si falta un código, se inserta una fila:
1. Va en el grupo más probable según el código, junto a sus parientes. Por ejemplo, un `P9` va después de `P8` en el grupo de pantalla o parapeto, y un `Z5` va con las `Z`.
2. Si no hay suficiente coincidencia o parentesco, va al final de toda la sección del grupo más general al que pueda pertenecer, por ejemplo al final del estribo.
3. La fila se copia del formato de una fila vecina, con sus fórmulas de E, G, H, I y M. Se llena con el Ø, la @ y la longitud del plano.
4. **Toda la fila insertada se pinta de verde tenue** `RGB(226,239,218)` (en modo actualización) y lleva un comentario con el origen.
5. Después se confirma que el subtotal del grupo (SUM) incluye la nueva fila.

Los códigos de otras partidas no se insertan en subestructura. Por ejemplo, los `LA` de la losa de aproximación tienen su propia sección en el Excel.

| Columna del Excel | Cómo se verifica |
|---|---|
| Código (col. A) | Debe existir en una lámina de ese mismo estribo |
| Ø (col. B) | Texto de la anotación del plano |
| @ (col. K) | Texto de la anotación del plano. En estribos tipo `1@0.05, R@0.15` valen las dos filas: la del primer espaciamiento y la del resto |
| LONGITUD sin traslape (col. F) | Todas las barras del plano que se refieren al código, con este orden de prioridad (ver 3.1) |

### 3.1 Longitud: juntar todas las evidencias del código y comparar

Para cada código y estribo se juntan **todas** las barras visibles que se refieren a él, y se comparan entre sí:

1. **Despiece o detalle del propio código (prevalece).** Es la barra con la etiqueta del código escrita a su lado, sin flecha.
   - Si un mismo despiece lleva las etiquetas de dos códigos con igual Ø/@ (por ejemplo `(Z2)` y `(Z4)`), vale para los dos.
   - **Despiece con flecha.** Algunos despieces llevan su anotación con flecha, como el P4 del P01. Si la flecha toca una barra que ningún otro código señala, no es un estribo cerrado y todos sus tramos tienen acotación, la barra se toma como despiece del código. Así también se juntan sus piezas empalmadas.
   - **Acotación de gancho más larga que el dibujo.** Pasa cuando el gancho está dibujado con 0.40 pero acotado con 0.50. Si la acotación arranca en un extremo del tramo y el otro extremo difiere hasta 0.15, vale la acotación. Para eso tiene que ser la única candidata y el tramo debe medir menos de 1.50.
   - **Último recurso, despiece con etiqueta suelta.** Si el código no tiene despiece junto a su anotación, se busca en las láminas visibles un texto que sea solo el código. Puede llevar paréntesis o listar varios códigos, como `P6`, `(A4),(A5)`.
     - Si ese texto está junto a un despiece que ningún otro código ha tomado (a menos de 1.5 m), ese despiece es del código.
     - Si el texto lista varios códigos, el despiece vale para todos.
     - Ejemplo: en el P02, los despieces de P6 y P7 solo llevan el nombre debajo del dibujo.
2. **Barra señalada con flecha**, cuando solo ese código la señala.
3. **Barra señalada a la vez por varios códigos.** Solo sirve como referencia.

En cada tramo, la medida se toma en este orden de preferencia:

1. **Acotación** (objeto DIMENSION de AutoCAD, también llamada "cota"). Es la fuente preferida.
   - Se asocia al tramo cuando sus puntos de definición (códigos DXF 13 y 14) coinciden con los extremos del tramo.
   - Se usa la medida de la acotación (código 42), o su texto si fue reemplazado por un número.
   - **Acotación variable:** si el texto indica un rango, como `var. 1.70-<>` o `variable 3.95-<>` (donde `<>` es la medida real), el tramo se escribe como promedio: `(1.9+1.7)/2`. Así lo hace el Excel.
2. **Texto de medida**: un TEXT o MTEXT con solo un número (por ejemplo "0.50") colocado junto al tramo, sin ser acotación. Se usa solo si el tramo no tiene acotación.
3. **Longitud de la polilínea** dibujada, solo si no hay ni acotación ni texto de medida. Se marca como "sin cota".

Detalles adicionales:
- En barras empalmadas, las piezas colineales del despiece se unen y se resta el traslape acotado. Ejemplo: `0.5+8.5-1.55+7.9+0.5`.
- Si un tramo no tiene cota, se usa la polilínea y se marca como "sin cota".

Si un despiece acotado del propio código coincide con el Excel, la fila queda **confirmada**, aunque otras vistas dibujen otra cosa. Las otras vistas suelen ser esquemáticas: un gancho dibujado en planta, una sección sin cotas o una barra inclinada.

### 3.2 Formato de la longitud

- La longitud se escribe siempre como **fórmula de tramos**, con el mismo estilo del Excel: gancho + tramo + gancho.
  - Los tramos se toman de las cotas cuando existen. Ejemplo: `=0.2+7.4+0.5`.
  - Sin cota, se usan 2 decimales del dibujo.
  - Si la barra está inclinada, se usa la longitud real del tramo inclinado.
- Las columnas G a M (empalme, total, cantidad, kg) son fórmulas del Excel y no se tocan. Se comprueba que recalculen.

### 3.3 Columna `CODIGO`: descripciones abreviadas en paréntesis y orden uniforme

- **Descripciones abreviadas en paréntesis (verificadas contra el plano):** manteniendo intacto el código base del acero, se agrega o corrige entre paréntesis su posición física **abreviada** **solo cuando es claramente discernible en las vistas del plano**:
  - **`(Sup.)`** = capa/cara superior (p. ej. zapatas `Z1 (Sup.)`, losa `L1 (Sup.)`, `L2 (Sup.)`, `L4 (Sup.)`, losas de aproximación `LA1 (Sup.)`, `LA3 (Sup.)`, acero superior de vigas/diafragmas `V01 (Sup.)`, `D3 (Sup.)`).
  - **`(Inf.)`** = capa/cara inferior (p. ej. zapatas `Z2 (Inf.)`, `Z4 (Inf.)`, losa `L3 (Inf.)`, `L5 (Inf.)`, losas de aproximación `LA2 (Inf.)`, `LA4 (Inf.)`, acero inferior de vigas/diafragmas `V03 (Inf.)`, `D1 (Inf.)`, `D9 (Inf.)`).
  - **`(Int.)`** = cara interior en contacto con el relleno/terreno en pantallas, parapetos y aleros (p. ej. `P1 (Int.)`, `P4 (Int.)`, `P5 (Int.)` en estribos con contrafuertes, `A1 (Int.)`, `A3 (Int.)`).
  - **`(Ext.)`** = cara exterior expuesta hacia el puente/cauce o exterior del alero (p. ej. `P2 (Ext.)`, `P3 (Ext.)` en estribos con contrafuertes, `P5 (Ext.)` en pantallas en voladizo, `A2 (Ext.)`).
  - **No se fuerza etiqueta** cuando la posición no corresponda a una única cara/capa discernible: barras en ambas caras (`P7` en P01/P04, `P8` en P02/P03, `C03`/`C04`), estribos cerrados (`V02`, `VC2`, `V04–V09`, `D4`, `D11`), refuerzos de piel/perimetrales (`V01` en cabezal, `VC1`, `V02`/`V02'`, `D2`/`D10`), barras inclinadas o de quiebre (`C01`/`C02`, `LA5`/`LA6`) y New Jersey `(1)`, `(2)`, `(3)`.
  - Nunca copiar etiquetas de la plantilla de otro puente sin confirmarlas en el corte/planta del puente en curso (p. ej., en estribos con contrafuertes `Z2`/`Z3` y `P3`/`P5`/`P6`/`A4`/`A5` difieren respecto a estribos en voladizo).
- **Orden uniforme (referencia Puentes 02 y 03, siempre que sea identificable):**
  - **Subestructura (`1002`):** `Zapata` (primero `(Sup.)`, luego `(Inf.)`, luego `Borde largo`/`Borde corto` o `Varillas Puntuales`, y al final `Varillas de Montaje`) → `Pantalla` (orden numérico `P1, P1', P2, P3, P4[, P5]`) → `Aleros` (`IZQUIERDO`, `DERECHO`: orden numérico `A1..A8`) → `PARAPETO` (`P5, P6, P7` o `P6, P7, P8`, ubicando cada barra en su elemento real del plano) → `VIGA CABEZAL` (`V01, V02` o `VC1, VC2`) → `CONTRAFUERTE` (`C01..C04`, si existe) → `Refuerzo para Neoprenos` (cuando aplica en este proyecto).
  - **Superestructura (`1003.02`, `1003.03`, `1003.04`):** mantener orden ascendente por código (`L1..L5`, `V01..V09`, `D1..D4`/`D9..D11`, `LA1..LA6`, `(1)..(3)`).
- **Resguardo al reordenar filas:** al permutar filas en un Excel ya metrado se deben remapear todas las fórmulas cruzadas dentro del bloque (`fila_anterior → fila_nueva`), conservar intactos formatos/colores/validaciones, remapear MLINK 0.7 (`Clave`, `Huella`, `Elemento`, `Notas`, `GruposRevision`) preservando el **100 % de las aprobaciones del revisor** (`Respetar aprobados = Sí`), limpiar anclas `_VMT_*` antiguas para reanclaje limpio y verificar **`0.00 kg` de variación** en subtotales y hoja `RES` más `VmxLote validar OK`.

## 4. Cuándo se aplica un cambio y cuándo solo se marca

**Se aplica** cuando la confianza es ALTA y el dato del plano es único:
- un solo Ø/@ para ese código y ese estribo, o
- una longitud de un despiece acotado del propio código, distinta del Excel.

**Nunca** se cambia una longitud solo con la medida de una polilínea sin cota si existe un despiece acotado del código. Si el despiece no existe, la medida sin cota solo sirve para marcar en amarillo o rojo, no para cambiar.

**No se aplica, se marca** en estos casos:
- Hay dos vistas del plano que dibujan la misma barra con medidas distintas.
- La barra está dibujada de forma parcial: corte, simetría o empalme.
- La flecha toca una barra que también señalan otros códigos.
- El Excel usa un promedio, como `(1.9+1.7)/2` en barras de altura variable, y el plano solo muestra una sección.
- La barra es cerrada (estribo). El dibujo no trae ganchos, así que se compara solo el perímetro.

## 5. Colores en la copia del Excel

Cada celda marcada lleva un comentario que explica el motivo.

- **Rojo tenue (prioridad alta):** el plano contradice al Excel o se contradice a sí mismo, y el resultado cambia el peso de forma apreciable.
  - Ejemplos: ganchos 0.30 contra 0.50 en la zapata; dimensiones de estribo distintas.
- **Amarillo (prioridad menor, igual se revisa):**
  - longitud que no se pudo medir, porque la barra se señala en corte;
  - barra compartida con otro código;
  - promedios de altura;
  - fila sin código que no se puede asociar al plano.
- **Azul claro (valor no verificado):** un dato que ya estaba en el Excel o que se puso como supuesto para completar el metrado, y que no se comprobó contra el plano. No es un error detectado. Solo se pinta una **celda de cálculo directo**: un valor escrito, o una fórmula con números propios del metrado y poca o ninguna dependencia de otras celdas, como `=15-2*0.075` o `=ROUNDUP((13.4-2*0.05)/K197,0)-1`. Una celda que solo opera referencias, como `=ROUNDUP(J213/K213,0)-1` o un VLOOKUP, no se pinta, porque el dato no verificado está en la celda de origen. Si la celda ya está en rojo o amarillo, conserva ese color. Se marcan:
  - la longitud de distribución (J);
  - las cantidades fijas o calculadas con medidas propias (I);
  - los "veces" distintos de 1 (L);
  - en las filas sin código (bordes, varillas de montaje), el Ø, la longitud, la separación y el gancho (C) si la longitud lo usa.
  - El color es RGB(221,235,247). La leyenda de colores va como comentario en la celda "CODIGO" del encabezado.
- **Celdas cambiadas:** no llevan color. Llevan un comentario con la fórmula anterior, el valor del plano y la confianza.
- **Celdas confirmadas por despiece acotado:** no llevan color. Llevan un comentario con el despiece que las confirma.

- En modalidad **Complementos VM** (`VMX 0.4.3` + `VMT 0.2.2`): la revisión es **celda por celda** sobre cada dato de entrada que alimenta el cálculo. Cada celda afectada, con supuesto o pendiente lleva **su propia nota `vmt_nota` independiente** (nunca agrupada en una fila vecina aunque compartan el mismo problema), con `titulo`, `tipo` (`Revisión` en azul/verde, `Supuesto` en naranja, `Pendiente` en amarillo/rojo sin resolver, `Referencia`/`Observación` en confirmaciones) y formato **Markdown**, retirando los comentarios incrustados clásicos de Excel dentro de `504.A` y conservando intactos los colores de sombreado. Toda celda/sub-celda de dato directo que requiera información del DWG queda vinculada a su objeto exacto —guardando en su **ficha por objeto (`vmt_objeto`)** el **`valor` extraído** y un **`comentario` breve** visible incluso sin AutoCAD abierto (especialmente en cotas con texto sobreescrito como `VAR 4.55-<>` o `H/2`), usando `Propiedad = Medicion`, sub-celdas incluso en fórmulas con referencias (`F373.1`/`I408.1`) y **`referencia = true` ("Solo referencia")** cuando convenga listar los objetos de sustento de una fórmula compleja sin forzar sub-celdas—; si el plano no trae cota u objeto directo dentro de `_SUSTENTOS`, se crea el objeto auxiliar de apoyo (`DIMENSION` / polilínea en capa `00-MTR`, estilos `_LAYSINC`, sobre `*_MTR.dwg`) y se vincula a esa celda exacta para validar o corregir el criterio con el revisor.
- En modalidad **Tradicional**, los comentarios se escriben desde un script guardado en UTF-8 con BOM. Sin el BOM, Windows PowerShell 5.1 rompe las tildes (por ejemplo, "RevisiÃ³n").

## 6. Índice de confianza

Se calcula solo con datos del plano. Tiene tres criterios, cada uno de 0 a 1:

1. La lámina identifica el estribo.
2. El Ø/@ es único en todas las anotaciones del código.
   - Vale 0.5 si las variantes están en vistas distintas.
   - Vale 0 si chocan en la misma vista.
3. La longitud se midió en una barra exclusiva del código y es igual en todas las vistas.
   - Vale 0.5 si hay diferencias entre vistas.
   - Vale 0 si no se pudo medir.

Niveles: ALTA ≥ 0.85, MEDIA ≥ 0.50, BAJA < 0.50.

## 7. Entregables por puente

1. La copia del Excel con los cambios y las marcas de color.
2. Un resumen en el hilo con:
   - los cambios aplicados;
   - la variación de kg de la partida;
   - las celdas en rojo y en amarillo, con su motivo.

## 8. Lecciones aprendidas

- **P02 (2026-12-11):**
  - **Error de la primera pasada:** se cambiaron P1 y P2 a 8.22 y 8.28 m usando solo la barra de la sección, que dibuja un gancho de 0.60 sin cota. El despiece acotado de cada código dice 0.20+7.40+0.50 = 8.10, igual que el Excel. Se revirtió. De ahí salió la regla 3.1.
  - En la planta de zapata, los ganchos se dibujan como un trazo de 0.30 sin cota. Su medida real es la del despiece: 0.50.
  - Con las cotas de los despieces se confirmaron Z1–Z4', P1–P5, P1', A1, A2, VC1 y VC2. El Excel del P02 estaba correcto en longitudes.
  - Las barras P2 de la cara exterior de la pantalla están inclinadas por el talud, así que su tramo dibujado mide un poco más que la cota.
  - Con la búsqueda de etiquetas sueltas se confirmaron P6 y P7 (despiece con acotación variable), A3 (etiqueta `A3`), y A4 y A5 (etiqueta `(A4),(A5)`). La flecha de A5 en la elevación toca la barra de A2: era un error de dibujo de la flecha.
  - En la lámina 06, las acotaciones de P6 y P7 no dicen "var.", aunque en la 04 sí. Quedan en amarillo para confirmar.
  - Al final quedan 10 celdas amarillas: P8 (sin despiece en el plano), P6 y P7 del estribo derecho, y 6 filas sin código.
  - Las cotas no se extraen con el volcado de textos. Hay que volcar las DIMENSION aparte, con sus puntos de definición (13 y 14) y el valor medido (42).

- **P01–P04 estandarización de códigos y orden (2026-12-31):**
  - Al verificar cada barra contra su DWG para estandarizar etiquetas abreviadas `(Sup.)`/`(Inf.)`/`(Int.)`/`(Ext.)` y el orden de P02/P03 (§3.3), se detectaron y corrigieron errores heredados de plantilla: en **P02** `P5 (Int.)` era en realidad `P5 (Ext.)`; en **P04** `P5` estaba metido en `Pantalla` siendo barra de `PARAPETO`, faltaba el subtítulo `CONTRAFUERTE` en ED, `A7/A8`, `V01/V02` y `C01–C04` estaban invertidos, y tenían etiqueta errónea `Z2`, `Z3`, `P3`, `P5`, `P6`, `P7`, `A4`, `A5` y `L2–L5`. Al reordenar P01 y P04 mediante permutación biyectiva y remapeo de MLINK 0.7 se conservaron `0.00 kg` de variación y el 100 % de las aprobaciones previas (`65/65` celdas aprobadas entre P01–P04).
- **P04 en modo actualización (2026-12-12):**
  - El plano contesta casi todo lo que la revisión había dejado en amarillo: lo reemplazado pasa a azul y solo queda en amarillo lo que el plano no cubre.
  - **@ en conflicto dentro de la zapata** (la flecha dice 0.15 y el texto del despiece dice 0.20): se toma la anotación con flecha en la vista de la zapata, porque identifica la barra. La vista PANTALLA y el texto suelto se anotan en el comentario.
  - **Despiece con un tramo sin cota** (4 de 5 tramos acotados, como Z1 y Z2): se completa con la longitud dibujada del tramo, si ese valor aparece acotado en otro despiece del mismo estribo (el 8.2 de Z3 y Z4).
  - **Flecha sin cotas** (P7): se toma la medida acotada de la barra gemela (P5 y P6, 3.3+0.15) y el comentario lo dice.
  - **Un mismo código con dos cantidades** en el plano (C02: 7Ø1" con flecha y 2Ø1" en texto suelto) se suman.
  - **Subtotales:** el del estribo derecho dejaba fuera las 8 últimas filas; se corrigió el rango.
  - **Códigos que no están en el plano** (Z4', P8, VC1, VC2, P1') se dejan en rojo sin tocar. VC1 y VC2 coinciden con V01 y V02, que el plano sí trae, así que puede haber doble conteo y lo decide el usuario.
  - El azul de "no verificado" de la revisión (longitudes de distribución, cantidades fijas, "veces") pasó a amarillo, porque en este modo el azul solo significa reemplazado.
## Historial

- 2027-01-02 (rev. 9): se actualiza §1 retirando la convención heredada de respaldos `_RESPALDO_NN` / `_RESPALDO_antes_revision_acero_plano_20261211` y alineándola a `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md` (`90_ARCHIVE\YYYY-MM-DD_<motivo>\` con manifiesto SHA-256 + `CHANGELOG.xlsx`), `Respetar aprobados` y modalidad MLINK `0.8.4`.
- 2027-01-02 (rev. 8): se alinea `504.A` (§2) con **MLINK `0.8.4`** (preservación in-place de `Esquema 2/3`, `AnclasRevision`, `PropiedadesNotas`, `Grave`, `Sustento`, `ValorMarcado`, `Repintar` y nuevos estados), con el **catálogo cerrado de estilos de `MTR-PUENTES.dwg` (`_LAYSINC`)** (12 capas con `DIMLAYER = "00-MTR"`, 4 `DimStyle` incl. `DIM-STL-MTR-DET` `< 1.50 m` y `DIM-STL-MTR-OBS`, 3 `MLeaderStyle`, 4 `TextStyle`, 5 `HATCH` transparentes 65–70 % y 2 bloques `MTR-CNT` / `MTR-CNT-OBS`), con la **regla de acotación explícita obligatoria** cuando la dimensión solo exista implícitamente en una polilínea/línea, y con la **baja carga visual, cercanía al objeto y redistribución controlada de vistas dentro del recuadro** cuando falte espacio.
- 2026-12-31 (rev. 7): se precisa en §2 que al redactar notas `vmt_nota` **no se incluyen nombres ni números de `handles`**, pues la vinculación MLINK con los objetos del DWG ya cubre esa trazabilidad.
- 2026-12-31 (rev. 6): se refuerza §2 indicando que toda acotación auxiliar nueva (`00-MTR`, `DIM-STL-MTR` / `DIM-STL-MTR-HL`) debe trazarse **directamente sobre el dibujo real del elemento medido** (eliminando cotas flotantes aisladas sobre líneas sintéticas en espacio vacío) y trayendo copia 1:1 de la vista faltante (p. ej. planta de tablero para `MURO NEW JERSEY` o vista de alero/contrafuerte) dentro del recuadro correspondiente cuando haga falta.
- 2026-12-31 (rev. 5): se registra en §1.1, §3.3 y §8 la convención de etiquetas abreviadas en paréntesis para la columna `CODIGO` (**`(Sup.)`**, **`(Inf.)`**, **`(Int.)`**, **`(Ext.)`**, verificadas contra plano solo cuando sea claramente discernible), el orden uniforme de grupos y barras basado en Puentes 02 y 03 y el protocolo de remapeo sin pérdida en Excel + MLINK 0.7 (aplicado a P01–P04 y vigente para P05–P12).
- 2026-12-31 (rev. 4): se registra en §1.1 el criterio para **puentes esviados**: la longitud de distribución a lo ancho del tablero y losas de aproximación (p. ej. `L4`/`L5` y `LA1`/`LA2`/`LA5`/`LA6`) se toma **paralela al estribo** (lado mayor esviado, p. ej. `19.46 m` en P04 en lugar del ancho perpendicular `13.20 m`), con cota auxiliar en `00-MTR` dentro de su recuadro.
- 2026-12-30 (rev. 3): se registra en §1.1 la regla particular **solo para este proyecto (`1000 Puentes`)** de incluir `Refuerzo para Neoprenos` al final de cada estribo en `504.A` subestructura cuando el plano vigente de apoyos traiga el detalle `REFUERZO EN ZONA DE APOYOS` (modelo Puente 01), trayendo una copia del detalle al recuadro `504.A ACERO DE REFUERZO DE ESTRIBOS` para mantener el confinamiento MLINK.
- 2026-12-30 (rev. 2): se incorporan el confinamiento dual estricto (Excel y recuadro DWG, trayendo copias o creando auxiliares dentro del recuadro), los estilos visuales diferenciados de `MTR-PUENTES.dwg` (`00-MTR` Cian `4`, `00-MTR-AUX` Verde menta `DASHED2`, `MTR-TXT` Arial Bold, `DIM-STL-MTR`, `DIM-STL-MTR-HL` recuadrado, `MLE-STL-MTR` con marco) con regla de no superposición, la depuración controlada de carga visual innecesaria en `_SUSTENTOS`, la regla MLINK anti-barrido (`PorCriterio = false`, `Espacio = ""` y verificación exacta de sub-celda `Sub = N`) y el parámetro obligatorio `Respetar aprobados`.
- 2026-12-30: se explicita en §2 que toda acotación (`DIMENSION`) o elemento anotativo auxiliar requerido para metrar `504.A` debe dibujarse estrictamente dentro del recuadro exacto (`MTR-FILA-*`) de la sección de acero en curso en `_SUSTENTOS`, sin enlazar ni acotar en recuadros de otras partidas ni fuera de `_SUSTENTOS`.
- 2026-12-19: se alinea `504.A` con **`VMX 0.4.3` / `VMT 0.2.2`**: fichas persistentes por objeto (`vmt_objeto` con `valor` extraído y `comentario` orientador visibles sin DWG abierto) y aviso automático de dibujo distinto.
- 2026-12-19: se alinea `504.A` con **`VMX 0.4.2`**: vista consolidada **Toda la celda**, modo **Solo referencia** (`referencia = true`) para listados en fórmulas complejas y sub-celdas en fórmulas que mezclan literales y referencias (`F373.1`, `I408.1`, etc.).
- 2026-12-19: se refuerza la modalidad VM en `504.A`: creación de objetos auxiliares en `00-MTR` (`_LAYSINC`) cuando una celda requiere un dato geométrico sin cota directa en `_SUSTENTOS` (para validar/corregir supuestos visualmente en CAD) y **notas `vmt_nota` estrictamente independientes por cada celda** vinculadas al objeto exacto del problema.
- 2026-12-19: se alinea la partida `504.A` con **`VMX 0.4.0` / `VMT 0.2.1`**: notas estructuradas por historial (`vmt_nota` con `titulo`, `tipo` alineado a la paleta de 5 colores y Markdown), retiro de comentarios incrustados clásicos manteniendo sombreado, vinculación exclusiva a celdas/sub-celdas de dato directo y uso de `Propiedad = Medicion` en cotas con texto sobreescrito.
- 2026-12-18: se integra la modalidad **Complementos VM**, el flujo directo sobre los recuadros **`_SUSTENTOS`** (con verificación previa y reporte de saturación) y los estilos de anotación de **`_LAYSINC`** (referenciando `DIRECTIVAS_GENERALES_METRADOS.md` §§1.3 y 1.4).

- 2026-12-12: se adopta la clasificación de 5 colores en modo actualización (azul directo, verde fila insertada, naranja calculado/supuesto, amarillo sin verificar y rojo alerta/sobrante).
- 2026-12-12 (P04, modo actualización): se actualizó el acero de subestructura del P04 (Z1, Z2, Z3, Z4, P5 a P7, V02, C01, C02 y el subtotal derecho). Reglas nuevas en las lecciones.
- 2026-12-12: se agregan el tipo de proceso (revisión o actualización) y la regla del azul para el modo actualización (azul en lo reemplazado, amarillo en lo sin verificar), que están en `DIRECTIVAS_GENERALES_METRADOS.md`.
- 2026-12-11: versión inicial, creada con la revisión del Puente 02 (acero de subestructura).
- 2026-12-11: los cambios pasan a hacerse en el Excel original, con respaldo numerado `_RESPALDO_NN` antes de editar.
- 2026-12-11: la longitud se decide comparando todas las barras del código; prevalece el despiece propio, y la cota manda sobre la polilínea (regla 3.1).
- 2026-12-11: se nombra el orden de fuentes de medida por tramo: acotación (DIMENSION) > texto de medida adyacente > polilínea. En el P02 todas las medidas eran acotaciones; no hubo textos de medida sueltos.
- 2026-12-11: se agrega la sección 1.1, con los parámetros particulares por proyecto. En este proyecto manda siempre la acotación. Los MULTILEADER con flecha ahora se leen con todas sus líneas de guía, antes solo se leía una. Se volvieron a evaluar los puentes y se aplicaron las diferencias.
- 2026-12-11 (P01, despiece de P4): se agregan el despiece con flecha y la acotación de gancho más larga que el dibujo. Con eso se volvieron a evaluar todos los puentes: se aplicaron 59 diferencias, y se devolvió la fórmula original donde el nuevo análisis encontró despieces en conflicto.
- 2026-12-11 (P01 y P04–P12): la revisión se aplicó con el proceso automatizado del P03.
  - Si una longitud cambia más del 25% con un despiece acotado, el cambio se aplica pero la celda queda en amarillo. Así se confirma que el despiece corresponde a esa barra, porque un cambio así suele venir de un Excel copiado de otro puente o de un código que el plano usa para otra barra.
  - Varios Excel eran copias de la plantilla de otro puente. P05, P06, P07, P09 y P10 tenían longitudes del P02, y P04 y P11 tenían la estructura de un estribo sin contrafuerte. En P04 y P11 se insertaron los códigos del contrafuerte (C01–C04), A7, A8, Z5, V01 y V02, y se marcaron en rojo los códigos del Excel que no existen en el plano.
  - Las celdas de longitud que solo referencian otra fila (`=+D616`) se reemplazan por la fórmula del plano cuando cambian.
- 2026-12-11: se agrega el paso 3.0, que revisa que los códigos estén completos e inserta los que falten en rojo. En P02 y P03 los códigos de subestructura estaban completos en los dos estribos.
- 2026-12-11 (P03): se agrega revisar los rangos de los subtotales (SUM) de cada estribo. En el P03, el subtotal del estribo derecho dejaba fuera las 3 últimas filas de VC2. También se vio que un estribo puede tener valores de una versión vieja del plano, como el izquierdo del P03, mientras el otro está al día. Por eso cada lado se compara por separado.
- 2026-12-11: se agregan la búsqueda de último recurso (etiqueta suelta del código junto a un despiece sin asignar) y la lectura de acotaciones variables como promedio.
