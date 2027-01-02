# Directivas para revisar metrados de la partida 1018.A Sumidero para puente contra planos

Partida del metrado: **1018.A SUMIDERO PARA PUENTE**, unidad **u** (código P1018-01).

Copia de las directivas de la partida 504.A (`DIRECTIVAS_REVISION_METRADOS_504A_ACERO_DE_REFUERZO_FY4200.md`), con solo las reglas que valen para cualquier partida, más las propias de esta. Es un documento vivo. El historial está al final.

## 0. Tipo de proceso y parámetros

**Alcance en el Excel:** solo se trabaja dentro del rango de celdas de la partida (fila del título hasta su fila TOTAL), y el resumen de metrados del archivo se usa como contexto complementario. Ver la sección 3.1.1 de la directiva general.

Esta partida se procesa en **modo actualización**. Los dos modos (revisión y actualización), la lista de parámetros obligatorios, necesarios y opcionales, y la regla del azul están en `DIRECTIVAS_GENERALES_METRADOS.md`. En resumen, para esta partida:

- No se compara antes de cambiar. Todo dato que el plano da (cantidad dibujada, Ø, L, @) reemplaza al valor del Excel, sin umbral del 25%.
- **Azul claro `RGB(221,235,247)`** en datos reemplazados directamente con el plano; **naranja tenue `RGB(252,228,214)`** en valores calculados/supuestos (pasos 2 y 3); **verde tenue `RGB(226,239,218)`** en filas nuevas insertadas; **amarillo `RGB(255,235,156)`** en lo sin verificar; **rojo tenue `RGB(255,199,206)`** en alertas/sobrantes o contradicciones fuertes.
- Se completa con el criterio de la sección 1.1 de la directiva general: dato directo, cálculo con lo disponible (separación @ y largo de distribución), y referencia de los sumideros de otros puentes similares. Solo si no alcanza, el valor queda sin cambios y en amarillo.
- Las celdas cambiadas llevan un comentario con el valor anterior y la fuente.

Parámetros de esta partida:

| Clase | Parámetro | Valor |
|---|---|---|
| Obligatorio | Partida | P1018-01, 1018.A SUMIDERO PARA PUENTE, u |
| Obligatorio | Proceso | Actualización |
| Necesario | Vista de conteo | ENCOFRADO DE LOSA EN PLANTA o VISTA EN PLANTA |
| Necesario | Dato que se verifica | Cantidad por lado, Ø, L y @ |
| Opcional | Registro externo | Página en la base Observation de Notion |

## 1. Reglas generales (valen para cualquier partida)

### 1.1 Forma de trabajo

- Los cambios se hacen sobre el mismo Excel del puente, que el usuario abre para revisar.
- Antes de editar se crea un respaldo idéntico en `90_ARCHIVE\YYYY-MM-DD_<motivo>\` verificado por hash SHA-256 (`DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`), sin sobrescribir respaldos existentes, y se registra el cambio en `CHANGELOG.xlsx` y `CONTROL_METRADOS.xlsx`. Se aplica siempre **`Respetar aprobados`** (`Sí` por defecto seguro) y modalidad **Complementos VM / MLINK `0.8.4`** sobre `_SUSTENTOS` (`MTR-PUENTES.dwg`).
- El Excel se edita con Excel (COM), no con openpyxl, para no perder validaciones ni formatos.
- Los DWG no se abren ni se modifican. Se trabaja sobre copias con AutoCAD Core Console (accoreconsole).

### 1.2 Parámetros particulares del proyecto o la situación

Cada proyecto puede fijar reglas propias. Se definen antes de empezar y mandan sobre las reglas generales. Si un proyecto nuevo no las define, se usan los valores generales y solo se pregunta lo que cambie el resultado.

| Parámetro | Valor general | Ejemplo (serie de puentes) |
|---|---|---|
| Qué manda en una medida: acotación o dibujo | Acotación | Acotación siempre |
| Anotaciones que señalan un elemento | Texto junto al elemento | También MULTILEADER o LEADER con flecha. Un MULTILEADER con varias líneas de guía señala todo lo que toca |
| Cambio que se aplica pero queda en amarillo | Más del 25% | Igual |

### 1.3 Fuente de verdad

- Manda el plano. El Excel es una versión anterior y se actualiza al plano.
- Solo cuenta lo que se ve en una presentación (layout):
  - el objeto debe estar dentro de una ventana y de su recorte;
  - su capa debe estar encendida y no congelada, ni en general ni en esa ventana;
  - las copias antiguas que quedan en el modelo fuera de las láminas no cuentan.
- La vista se identifica por el título más cercano dentro de la misma ventana, por ejemplo ENCOFRADO DE LOSA EN PLANTA o SECCIÓN TRANSVERSAL.

### 1.4 Primer paso: la partida y sus elementos están completos

- Se revisa que la partida esté en el Excel con el código correcto. Si los planos muestran el elemento y el Excel lo tiene con otro código, se marca en amarillo y se avisa. El código no se cambia sin el visto bueno del usuario, porque cambia el resumen.
- Si el plano tiene un elemento que el Excel no tiene, se inserta la fila en el grupo más probable, o al final de la sección más general. Toda la fila insertada va en **verde tenue** `RGB(226,239,218)` con su nota/comentario.

### 1.5 Colores

Cada celda marcada lleva un comentario que explica el motivo.

- **Rojo tenue `RGB(255,199,206)`:** prioridad alta / alerta. El plano contradice al Excel o el código no existe en el plano (posible doble conteo).
- **Verde tenue `RGB(226,239,218)`:** fila nueva insertada desde el plano.
- **Naranja tenue `RGB(252,228,214)`:** en modo actualización, valor calculado o supuesto por referencia (pasos 2 y 3) o conflicto resuelto por criterio.
- **Amarillo `RGB(255,235,156)`:** en modo revisión, prioridad menor pero igual se revisa. En modo actualización, valor sin verificar, que el plano no cubre.
- **Azul claro, `RGB(221,235,247)`:** en modo actualización, valor reemplazado con dato directo del plano. Solo en celdas de cálculo directo.
- **Celdas cambiadas:** sin color, salvo que el cambio pase el 25%. Llevan un comentario con el valor anterior y lo que dice el plano.
- **Celdas confirmadas:** sin color. Llevan un comentario con la evidencia del plano.
- Los comentarios se escriben desde un script guardado en UTF-8 con BOM. Sin el BOM, Windows PowerShell 5.1 rompe las tildes.

### 1.6 Entregables por puente

1. El Excel con los cambios, las marcas de color y los comentarios.
2. Un resumen con los cambios, las celdas marcadas y su motivo.

## 2. Reglas propias de la partida 1018.A Sumidero para puente

### 2.1 Qué se busca en el plano

El sumidero es un tubo vertical que atraviesa la losa del tablero junto a la vereda o al sardinel. Se busca en tres sitios:

1. **Nota del sumidero.** MULTILEADER o texto con "Sumidero", por ejemplo `Sumidero tub. PVC-SAP Ø4" L=1.50 @4.00m`. De la nota se leen el material, el Ø, la longitud L y la separación @.
2. **Planta de la losa del tablero**, en la vista ENCOFRADO DE LOSA EN PLANTA o VISTA EN PLANTA. Cada sumidero se dibuja como un par de círculos concéntricos (por ejemplo: r=0.045 en la capa S-STEEL-C2 y r=0.050 en G-PROYECCIONES), a los lados del pavimento. Puede estar:
   - como **bloque en arreglo** (array asociativo, bloque anónimo `*U`), uno por lado de la losa;
   - como **círculos sueltos**.
3. **DETALLE DE SUMIDERO.** Muestra un solo sumidero y no se cuenta.

### 2.2 Cómo se cuenta

- Se cuentan los sumideros de la planta de la losa que se ven en un layout. Los arreglos se expanden, incluidos los anidados, y se cuenta un sumidero por par de círculos.
- Se cuenta cada lado de la losa por separado, y se comprueba que la separación del arreglo sea la de la nota.
- Las secciones transversales y el detalle no se suman. En una sección, un tubo puede verse como círculo, pero corre a lo largo del puente y no es un sumidero.
- Si la planta dibuja una sola fila de sumideros, en modo actualización **se toma lo dibujado** como cantidad (una fila, N° veces 1) y se pinta de azul claro. El comentario anota el largo del tablero y cuántos cabrían con la separación `@`, porque la fila puede estar incompleta. El largo del tablero se lee de las cotas lineales (no de las cotas radiales, que dan el radio de un tablero curvo).
- **Sin bloques**, el sumidero puede estar dibujado con objetos sueltos (sección 1.2 de la directiva general): círculos en las capas `G-PROYECCIONES` y `S-STEEL-C2`, o polilíneas de 0.2 a 0.4 m en las capas `1-Tuberias` o `Tubos`. Se cuenta una vez por posición distinta y se contrasta la separación con la `@` de la nota. Ejemplo: P11 dibuja 7 polilíneas de 0.40 m, repetidas dos veces cada una, a 5.0 m, en la capa `Tubos`.
- **Sin bloques ni objetos contables** (solo una nota con la separación `@`): se calcula con la información que sí hay, `INT(largo de distribución / @)`, con una sola fila (N° veces 1). El largo de distribución es el largo del tablero, tomado de las cotas lineales de la planta. Si los dos bordes difieren, se usa el promedio, como en las alturas variables. La fórmula se escribe con los números del plano, por ejemplo `=INT((15.75+14.7)/2/5)`, y se pinta de azul claro. El comentario anota la nota, el largo y el supuesto de que el tubo recorre todo el tablero.
- Si falta alguno de los dos datos (separación o largo), se toma como referencia el mismo dato de otro puente de la serie que tenga la misma nota. Si tampoco así alcanza, el valor queda sin actualizar y en amarillo (sin verificar).

### 2.3 Qué se compara

| Dato | Cómo se verifica |
|---|---|
| Cantidad | Los sumideros dibujados en la planta de la losa, por lado |
| Características | Material, Ø, L y @ de cada nota. Se comparan entre las vistas del mismo puente y entre los puentes |
| Código de la partida | Debe ser el de 1018.A (P1018-01) cuando el plano muestra sumideros de tubo PVC |

### 2.4 Cuándo se aplica un cambio

- **Se aplica, y la celda cambiada se pinta de azul claro,** cuando la planta dibuja la distribución completa (un arreglo o una fila por lado) y la cantidad difiere del Excel. Sin umbral. Si la cantidad ya coincide, no se pinta.
- **Queda sin cambiar y en amarillo (sin verificar)** solo cuando el plano no da símbolos, ni separación, ni largo del tablero.
- **Se actualiza, y la discrepancia se anota en el comentario**, cuando la nota de la planta y la de la sección no coinciden en L o @. Manda lo dibujado.

## 3. Extracción con accoreconsole

- `ins.scr`: vuelca los INSERT y los círculos pequeños del espacio modelo, con el nombre efectivo del bloque. El nombre efectivo se lee con `vl-catch-all-apply` sobre `vla-get-EffectiveName`, porque `vlax-property-available-p` falla con objetos nulos y corta el script. Los arreglos anónimos `*U` se expanden con su número de elementos.
- `blk.scr`: vuelca la definición de cada bloque (INSERT y CIRCLE internos), para contar dentro de bloques y arreglos anidados.
- Las notas MULTILEADER salen del volcado de textos. Sus líneas de guía, del volcado de geometría.
- La visibilidad se decide con las ventanas de cada layout, igual que en la partida 504.A.

## 4. Lecciones aprendidas

- **P12 (largo del puente):** las cotas radiales de la planta (52.0, 58.6) no son largos. El largo sale de las progresivas de los ejes de estribo (km 243+340.00 y 243+350.00 = 10.00 m), con lo que INT(10/3) = 3 coincide con los 3 dibujados, en un solo borde del tablero. El 18.97 m del Excel pertenece a otra partida y no se usa.
- **Ancho contra largo (P11):** el primer cálculo de P11 usó 15.75 m y 14.70 m, que son el ancho del tablero, y dio 3. Los objetos de la capa `Tubos` dan 7 a 5.0 m, a lo largo de unos 30 m. Se cambió a 7. Antes de usar una cota como largo hay que ver su dirección.
- **Cotas tipo radio:** en los tableros curvos, las cotas más grandes de la planta (por ejemplo 56.4 o 231.6) son radios, no largos. Se descartan para contar sumideros.
- **Revisión de referencia (12 puentes, 2026-12-12):**
  - Solo P01, P08 y P12 usan el código 1018.A (P1018-01). Los otros nueve usan P0540-06 (540.G SUMIDERO DE PUENTE D=4"), aunque el plano dibuja el mismo sumidero de tubo PVC-SAP Ø4". El código se marcó en amarillo en la hoja RES y, a pedido del usuario, se uniformizó a P1018-01 en los 12 puentes.
  - Varios Excel tenían 12 escrito a mano, copiado de una plantilla. El plano no lo respalda en P05, P06, P09, P10 ni P11.
  - La separación de las notas cambia entre puentes, @4.00 m o @5.00 m, y en P12 es @3.0 m. Dentro de un mismo puente puede no coincidir: en P03 el arreglo está a 4.00 m, pero la nota dice 5.00 m. En P04 la nota de la planta dice L=1.0 @3.0 y la de la sección L=1.50 @4.00.
  - La fórmula `INT(L/@)` del Excel puede dar un sumidero más de los dibujados. En P04, `INT(55/4)` da 13, pero el arreglo tiene 12 por lado. Manda lo dibujado.

## Historial

- 2027-01-02: armonización con `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md` (`90_ARCHIVE\` + `CHANGELOG.xlsx`), modalidad MLINK `0.8.4`, `_SUSTENTOS`, `Respetar aprobados` y corrección de color de fila insertada en §1.4 (verde tenue `RGB(226,239,218)`).
- 2026-12-12: se adopta la clasificación de 5 colores en modo actualización (azul directo, verde fila insertada, naranja calculado/supuesto, amarillo sin verificar y rojo alerta/sobrante).
- 2026-12-12: se define el tipo de proceso. Esta partida es de actualización: se reemplaza con lo que da el plano y esos valores van en azul (P04 y P07). Lo que queda sin actualizar va en amarillo (ninguno por ahora). P11, sin símbolos, se calculó con @5.0 m y el largo del tablero (3). Los puentes con una sola fila dibujada (P05 = 2, P06 = 4, P09 = 5, P10 = 3) se actualizaron con lo dibujado y van en azul. La lista de parámetros pasa a `DIRECTIVAS_GENERALES_METRADOS.md`.
- 2026-12-12: versión inicial, copiada de las directivas de la partida 504.A, con solo las reglas generales, más las reglas propias de los sumideros. Creada con la revisión de una serie de 12 puentes.
