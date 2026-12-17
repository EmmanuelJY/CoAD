# Directivas generales para procesar metrados contra planos

Documento base de todas las directivas por partida. Cada partida tiene su propio documento con las reglas de su elemento:

- `DIRECTIVAS_REVISION_METRADOS_504A_ACERO_DE_REFUERZO_FY4200.md`
- `DIRECTIVAS_REVISION_METRADOS_1018A_SUMIDERO_PARA_PUENTE.md`
- `DIRECTIVAS_REVISION_METRADOS_BLOQUE1_APOYOS_BARANDA_JUNTA_ANCLAJE_PLACA.md`
- `DIRECTIVAS_REVISION_METRADOS_BLOQUE2_VEREDA_ASFALTO_NEWJERSEY_SOLADO.md`
- `DIRECTIVAS_REVISION_METRADOS_1002E_TRAZO_TOPOGRAFIA_REPLANTEO.md`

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

## 2. Parámetros del metrado

Qué hay que definir para procesar un metrado. Si se pide procesar, siempre hacen falta los obligatorios y los necesarios de la partida. Los opcionales se usan si están definidos y, si no, se aplica el valor por defecto.

### 2.1 Obligatorios (sin ellos no se empieza)

| Parámetro | Qué es | Valor por defecto |
|---|---|---|
| Partida | Código, nombre y unidad, por ejemplo P1018-01, 1018.A SUMIDERO PARA PUENTE, u | Ninguno |
| Archivo y hoja | Excel de cada puente y la hoja de metrados (`M. PTE xx`) | Ninguno |
| DWG fuente | Plano de cada puente (el `_MTR`) | Ninguno |
| Tipo de proceso | Revisión o actualización (sección 1) | Se pregunta |
| Carpeta de respaldos | Carpeta con prefijo "_" dentro de la de los Excel | `_RESPALDO_antes_<proceso>_<fecha>` |
| Fuente de verdad | Qué manda cuando el Excel y el plano difieren | El plano |
| Regla de visibilidad | Qué cuenta del plano | Solo lo visible en un layout |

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
- Respaldos: `<carpeta_proyecto>\_RESPALDO_antes_...`.
- Resultados de los sumideros: base de seguimiento externa (p. ej. Notion).

## 3. Reglas comunes

### 3.1 Forma de trabajo

- Se trabaja sobre el mismo Excel del puente. Antes de editarlo se crea un respaldo idéntico `_RESPALDO_NN`, verificado por hash. Nunca se sobrescribe un respaldo.
- El Excel se edita con Excel (COM), no con openpyxl. Los scripts de PowerShell se guardan en UTF-8 con BOM.
- Los DWG no se abren ni se modifican. Se trabaja sobre copias con AutoCAD Core Console (accoreconsole), sin automatizar AutoCAD por COM.
- Se comprueba que el respaldo no quede duplicado: si es idéntico al archivo actual, se borra.

### 3.1.1 Rango de la partida y resumen de metrados

- **Solo se trabaja dentro del rango de celdas de la partida**: desde la fila del título de la partida (la que enlaza con la hoja RES) hasta su fila `TOTAL`. No se editan, ni se mueven, ni se pintan celdas de otras partidas, aunque se parezcan, y las filas insertadas quedan dentro del rango. Antes de escribir se comprueba que cada celda a modificar esté en ese rango, y al terminar se comprueba que las celdas fuera de él no cambiaron.
- La hoja RES (el resumen) solo se modifica en lo que la tarea pide, como el código de la partida o el **sombreado de estado de la fila de la partida revisada** (`A:E`), y no en sus cantidades, que son fórmulas. El mismo sombreado de estado se aplica en la fila de código y nombre de la partida en la hoja `M. PTE xx`.
- **El resumen de metrados del archivo es contexto complementario**: sirve para orientarse, no para decidir un valor. Se usa para ubicar la partida, ver qué otras partidas hay y qué código usan, ver las unidades y el total que ya recoge cada puente, y comparar el total con los puentes similares. Un dato del resumen no reemplaza lo que dice el plano.

### 3.2 Qué cuenta del plano

- Solo lo que se ve en un layout: dentro de una ventana y de su recorte, con la capa encendida y no congelada ni en general ni en esa ventana.
- La vista se identifica por el título más cercano dentro de la misma ventana.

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
- Cada celda cambiada o marcada lleva un comentario con el motivo.
- **Sombreado a nivel de partida (fila en `RES` `A:E` y fila de código/nombre en `M. PTE xx`):** solo se sombrean las partidas ya revisadas o actualizadas (las no procesadas quedan sin color), según la prioridad más alta presente dentro de su rango:
  1. **Rojo tenue `RGB(255,199,206)`:** contiene alertas críticas / códigos sobrantes o contradicción fuerte.
  2. **Amarillo `RGB(255,235,156)`:** sin rojo, pero contiene celdas sin verificar.
  3. **Naranja tenue `RGB(252,228,214)`:** sin rojo ni amarillo, pero contiene datos calculados/supuestos o conflictos resueltos por criterio.
  4. **Azul claro `RGB(221,235,247)`:** actualizada al 100% con datos directos del plano (sin pendientes).
  5. **Verde tenue `RGB(226,239,218)`:** revisada y confirmada conforme al 100% (sin cambios ni observaciones).

### 3.5 Entregables

1. El Excel con los cambios, las marcas y los comentarios.
2. Un resumen con cambios, celdas marcadas y motivo.
3. Actualización de `CONTROL_METRADOS.xlsx` (hojas `AVANCE` y `LOG`, dentro de la carpeta del proyecto).
4. Opcional: la página de resultados en Notion.

## Historial

- 2026-12-12: se agrega el sombreado por estado a nivel de partida en la hoja `RES` (`A:E`) y en la fila de código y nombre de la partida en `M. PTE xx` (prioridad: rojo > amarillo > naranja > azul > verde confirmado; partidas no procesadas sin color).
- 2026-12-12: se refina la clasificación de colores en modo actualización a 5 categorías: azul claro (dato directo del plano), verde tenue (fila nueva insertada), naranja tenue (calculado/supuesto o conflicto resuelto por criterio), amarillo (sin verificar) y rojo tenue (alerta/código sobrante o contradicción fuerte).
- 2026-12-12: se agrega la sección 3.1.1: solo se trabaja dentro del rango de celdas de la partida y el resumen de metrados del archivo sirve como contexto complementario.
- 2026-12-12: se agrega la sección 1.2, con el reconocimiento de elementos que no son bloques (objetos sueltos en capas afines, conteo por posición distinta, y qué cota da el largo).
- 2026-12-12: se agrega el criterio de completado (sección 1.1): dato directo, cálculo con lo disponible, referencia de metrados similares, y solo si no alcanza se deja sin cambios.
- 2026-12-12: versión inicial. Se agregan el tipo de proceso (revisión o actualización), la regla del azul para el modo actualización (azul en lo reemplazado, amarillo en lo sin verificar) y la lista de parámetros del metrado, clasificados en obligatorios, necesarios y opcionales.
