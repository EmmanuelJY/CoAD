# Directivas para revisar metrados de la partida 504.A Acero de refuerzo fy=4200 kg/cm2 contra planos

Partida del metrado: **504.A ACERO DE REFUERZO FY=4200 KG/CM2** (código P0504-01).

Documento vivo. Se actualiza al terminar cada puente con lo aprendido.
Historial al final.

## 0. Tipo de proceso y parámetros

**Alcance en el Excel:** solo se trabaja dentro del rango de celdas de la partida (fila del título hasta su fila TOTAL), y el resumen de metrados del archivo se usa como contexto complementario. Ver la sección 3.1.1 de la directiva general.

El tipo de proceso (revisión o actualización), la **modalidad de metrado** (`Tradicional` o `Complementos VM`, sección 1.3), el trabajo en recuadros **`_SUSTENTOS`** y estilos **`_LAYSINC`** (sección 1.4), la lista de parámetros del metrado (obligatorios, necesarios y opcionales) y la regla del azul para el modo actualización están en `DIRECTIVAS_GENERALES_METRADOS.md`.

- Esta directiva se aplicó en **modo revisión**: se compara el Excel con el plano, y los casos dudosos se marcan en rojo y amarillo.
- En **modo actualización** se omite la comparación: todo dato que el plano da reemplaza al del Excel, sin umbral del 25%. Se aplica la paleta de 5 colores de la directiva general: **azul claro** `RGB(221,235,247)` en datos directos del plano, **naranja tenue** `RGB(252,228,214)` en datos calculados/supuestos (pasos 2 y 3) o conflictos resueltos por criterio, **verde tenue** `RGB(226,239,218)` en filas nuevas insertadas desde el plano, **amarillo** `RGB(255,235,156)` en lo sin verificar (el plano no lo cubre), y **rojo tenue** `RGB(255,199,206)` en códigos sobrantes que no existen en el plano (posible doble conteo) o contradicciones fuertes. Las barras pueden estar dibujadas como polilíneas, líneas o bloques: ver la sección 1.2 de la directiva general.

## 1. Alcance y forma de trabajo

- Se revisa un puente a la vez. No se pasa al siguiente sin la confirmación del usuario.
- El orden dentro de cada puente es por partida:
  1. Primero el acero de subestructura (grupo 1002, partida 504.A).
  2. Después el resto de partidas, cuando se pida.
- Los cambios se hacen sobre el mismo Excel del puente, que el usuario abre para revisar.
- Antes de modificarlo se crea un respaldo idéntico con sufijo `_RESPALDO_NN`. Ejemplo: `1000 Puente 02__RESPALDO_01.xlsx`.
  - Todos los respaldos de este proceso van en una sola carpeta con prefijo "_", dentro de la carpeta de los Excel, siguiendo la convención existente: `_RESPALDO_antes_revision_acero_plano_20261211`.
  - El número sube con cada respaldo nuevo del mismo archivo: 01, 02…
  - Nunca se sobrescribe un respaldo existente.
  - Se comprueba que el respaldo sea idéntico al original (hash) antes de editar.
- El Excel se edita con Excel (COM), no con openpyxl, para no perder validaciones ni formatos.
- Los DWG no se abren ni se modifican. Se trabaja sobre copias extraídas con AutoCAD Core Console.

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

## 2. Fuente de verdad

- Manda el plano. El Excel es una versión anterior y se actualiza al plano.
  - Si el plano tiene barras que el Excel no tiene, se agregan filas.
- **Prioridad de recuadros `_SUSTENTOS` (directiva general, sección 1.4):** primero se verifica si los despieces/vistas de acero de la sección (`SUBESTRUCTURA / ACERO`, `SUPERESTRUCTURA / ACERO`, `LOSA DE APROXIMACION Y JUNTA`, `BARANDA, MURO NJ Y APOYOS`) ya están en `_SUSTENTOS`. Si ya están, se trabaja directamente sobre el recuadro sin re-validar contra layouts hasta nuevo aviso; si faltan, se identifica el dibujo vigente en layouts y se lleva al recuadro correspondiente. Si el recuadro está saturado, se emite reporte antes de limpiar.
- **Estilos de anotación (`_LAYSINC`):** cualquier cota, texto o directriz nueva de sustento usa `Standard`, `DIM-STL-MTR`, `DIM-STL-MTR-HL` y `MLE-STL-MTR` en capa `00-MTR` / `00-OBS`.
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
