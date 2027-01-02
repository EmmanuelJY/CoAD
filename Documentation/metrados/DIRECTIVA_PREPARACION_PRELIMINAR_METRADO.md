# Preparación preliminar del metrado

Qué se hace en el DWG **antes** de medir una partida, para que todos los puentes de una serie queden con el mismo formato: los dibujos necesarios ordenados por partida, cada recuadro identificado con su grupo, sus partidas y sus planos, y los sustentos de medida ya dibujados.

Complementa a `DIRECTIVAS_GENERALES_METRADOS.md`: el orden de los recuadros está en 1.4.1, las reglas para mover objetos en 1.4.2 y el color de capas en 1.4.3. Documento vivo. Historial al final.

**Puente de ejemplo:** Puente 01, archivo `ES-T1-01  PUENTE ROCA- 20 nov_MTR.dwg`, zona `_SUSTENTOS`. Tiene los cuatro grupos, vigas metálicas y todos los sustentos de la sección 5. Ante una duda de formato se abre ese archivo y se imita.

## 1. Cuándo se aplica y qué deja listo

- Se aplica una vez por DWG, sobre la copia `*_MTR.dwg` y con respaldo previo. Nunca sobre el plano original.
- Se vuelve a aplicar cuando el plano cambia de versión o cuando un recuadro recibe vistas nuevas.
- Termina cuando se cumple la lista de comprobación de la sección 7. Recién entonces empieza el metrado de las partidas.

## 2. Pasos

1. **Respaldo** del DWG, verificado por hash. Comprobar que nadie lo tenga abierto (`.dwl`).
2. **Inventario** de la zona `_SUSTENTOS`: qué recuadros existen, qué vistas tienen y qué falta según la tabla 1.4.1.
3. **Leer los planos:** código y nombre de cada lámina en su membrete, y qué vistas muestra (sección 4).
4. **Ordenar** los dibujos por grupo y partida. Lo que ya está en la zona se mueve; lo que falta se copia desde las láminas (1.4.2).
5. **Completar los sustentos** de medida (sección 5).
6. **Insertar el bloque de recuadro** de cada partida (sección 3) y el cuadro de planos.
7. **Unificar colores:** marcos, encabezados, textos y directrices de `00-MTR` por capa.
8. **Comprobar** (sección 7), reemplazar el archivo y registrar en `CONTROL_METRADOS.xlsx`.

## 3. Formato del recuadro

Cada recuadro es **un bloque individual de tamaño fijo**, insertado a escala 1 desde la plantilla `MTR-PUENTES.dwg`. El bloque trae el marco, la línea del encabezado y tres atributos. En la franja del encabezado solo van esos datos, y ningún dibujo entra en ella.

### 3.1 Lista de bloques

| Bloque | Medida | Encabezado | Uso habitual |
| --- | --- | --- | --- |
| `MTR-REC-A3` | 420 x 297 | 11 | Reserva: lámina completa |
| `MTR-REC-A4` | 297 x 210 | 11 | Reserva: varias partidas muy grandes |
| `MTR-REC-A5` | 210 x 148 | 11 | Excavación y relleno de puentes largos |
| `MTR-REC-A6` | 148 x 105 | 11 | Excavación y relleno; lo que no cabe en A7 |
| `MTR-REC-A7` | 105 x 74 | 9 | Trazo; concreto, acero y encofrado de estribos; vigas metálicas; acero de losa |
| `MTR-REC-A8` | 74 x 52 | 7.5 | Cuadro de planos; concreto y encofrado de losa y vigas |
| `MTR-REC-A9` | 52 x 37 | 6 | Losas de aproximación; pavimento y vereda; encofrado de losa cuando va aparte |
| `MTR-REC-A10` | 37 x 26 | 5 | Muro New Jersey y los demás de Varios |

La plantilla tiene los ocho bloques definidos, una muestra de cada uno (de A5 a A10) con esta tabla, y los recuadros habituales de un puente ya colocados en su zona `_SUSTENTOS`.

### 3.2 Atributos

| Atributo | Contenido | Ejemplo |
| --- | --- | --- |
| `GRUPO` | Grupo | `GRUPO: SUBESTRUCTURA` |
| `PARTIDAS` | Códigos y nombre | `503.C / 503.H  CONCRETO DE ESTRIBOS Y SOLADO` |
| `PLANOS` | Planos de origen | `PLANOS: ES-T1-01-03, ES-T1-01-05` |

Se cambian con doble clic sobre el bloque. No se explota ni se escala el bloque: para otro tamaño se inserta otro.

### 3.3 Reglas

1. **Elegir el tamaño.** Se empieza por el uso habitual de la tabla. Si las vistas no caben sin girarlas ni escalarlas, se sube un tamaño. Si sobra casi todo el espacio, se baja.
2. **Colocación.** Los bloques de un grupo van de izquierda a derecha y luego hacia abajo, a 3 de separación y hasta 213 de ancho. Los cuatro grupos empiezan cada 230 unidades, con su título arriba. La primera fila queda 20 por debajo del borde superior de `_SUSTENTOS`.
3. **Dibujos.** Van debajo de la línea del encabezado y dentro del marco, con las vistas juntas. En los estribos, primero el izquierdo y debajo el derecho.
4. **Capas y estilo.** Marco y línea en `00-RECUADROS`, atributos en `00-MTR`, estilo `Standard`, todo por capa.
5. **Grupos.** `TRABAJOS PRELIMINARES`, `SUBESTRUCTURA`, `SUPERESTRUCTURA`, `VARIOS`, y `GENERAL` solo para el cuadro de planos.
6. **Si un dibujo choca con el encabezado, se mueve el dibujo**, no el encabezado. Se mueve por handle, con todas sus cotas y directrices, para no romper los vínculos del Excel.
7. **Un solo encabezado por recuadro.** Los rótulos genéricos de otros procesos (`APROX/VARIOS: …`, `SUBESTRUCTURA: …`) se retiran al aplicar este formato.
8. **Códigos de partida:** los que usa la hoja de ese puente.

### 3.4 Cuadro de planos del puente

Junto al recuadro de trazo va el recuadro `CUADRO DE PLANOS DEL PUENTE` (`GRUPO: GENERAL`, bloque A8), con una fila por lámina: **código**, **nombre del plano** y **usado en** (grupos donde aparece). Un guion significa que esa lámina no sustenta ninguna partida, como las especificaciones técnicas.

## 4. Cómo se sacan los códigos de plano

1. El código se lee en el **membrete** de la lámina, no en el nombre del archivo ni en el de la pestaña.
2. Un recuadro cita solo las láminas de donde salen sus vistas. Se comprueba con las ventanas de cada lámina.
3. **Membrete equivocado.** Si el nombre no corresponde a lo dibujado, se respeta el nombre y se agrega el contenido real entre paréntesis: `(contenido: acero)`. Se informa.
4. **Lámina en otro DWG.** Se cita igual y se indica `(otro DWG)` en el cuadro de planos.
5. **Código repetido** en dos puentes, o distinto del índice: se escribe el del membrete y se informa. No se corrige por cuenta propia.

## 5. Sustentos que debe tener cada puente

| Recuadro | Sustento | Cómo se dibuja |
| --- | --- | --- |
| Trazo, topografía y replanteo | Contorno cerrado, largo y ancho acotados, y área | Polilínea magenta sobre la planta general, cotas y directriz `A = … m²` |
| Excavación y relleno | Dos perfiles: excavación arriba y relleno abajo, un polígono por estribo | Excavación en azul y relleno en magenta, con texto `EXCAVACIÓN` o `RELLENO`, estribo y área |
| Concreto de estribos y solado | Piezas sombreadas en todas las vistas, áreas y cuadro de despiece por estribo | Directiva de 503.C y 503.H |
| Encofrado de estribos | Caras sombreadas en interior, exterior sobre el NAME y exterior bajo el NAME, línea del NAME y cuadro por estribo | Directiva de 515.A, 515.B y 515.C |
| Los demás | Las vistas de la tabla 1.4.1 | Copia de la lámina vigente |

Reglas:

1. **La medida sale del dibujo, no del Excel.** Si no coincide con la hoja, se dibuja lo que dice el plano y se informa la diferencia. Esta preparación no cambia el Excel.
2. **Puentes esviados o curvos.** Se anota el producto que usa la hoja (largo por ancho) y se comprueba contra el área del contorno. Si difieren, se informa. En el Puente 05 la diferencia es de 9 %.
3. **Ambos estribos.** Se dibujan los dos, salvo nota expresa de que son similares.
4. **Lo hecho a mano por el responsable** no se vuelve a dibujar. Los puentes 02, 04 y 05 conservan su sombreado propio, aunque sus colores o cuadros difieran de esta tabla.

## 6. Precauciones con AutoCAD

- **Mover conserva el handle**; copiar y borrar no. De eso dependen los vínculos VM.
- **Color actual del dibujo.** Antes de crear objetos se pone `CECOLOR`, `CELTYPE` y `CELWEIGHT` por capa, y al final se restauran. Si no, los objetos nuevos heredan un color fijo.
- **Directrices múltiples.** Tienen color propio en la línea y en el texto. Cambiar el color del objeto no basta: hay que pasar también esos dos a por capa.
- **Cajas reales.** La extensión de textos, sombreados y directrices se mide en el dibujo. Una caja estimada hace creer que algo choca, o que no choca.
- **Bloques con el dibujo lejos de su punto base.** Hay bloques (marcas de acero de losa, sumideros, arreglos) cuyo contenido está a millones de unidades de la inserción. Con pocos decimales en la escala o el giro, su posición calculada sale corrida varios metros y el bloque termina separado de su vista. Se lee la inserción con 14 decimales.
- **Texto de cotas.** Puede salir de los puntos de la cota, sobre todo en cotas cortas o verticales. Se comprueba contra el marco con una selección por ventana en AutoCAD.
- **Títulos.** Si un título se parte en dos líneas, se usa espacio duro (`\~`) o más ancho de texto.
- **Marcos interiores.** Si un recuadro tiene subdivisiones propias, se ajustan a la nueva posición de los dibujos y quedan dentro del marco, separadas 1.5.
- **Objetos sin fin** (`XLINE`, `RAY`). Cruzan toda la zona y falsean las medidas. No se mueven ni se borran sin permiso: se informan.

## 7. Lista de comprobación

- [ ] Cada recuadro es un bloque `MTR-REC-A*` a escala 1, del menor tamaño donde caben sus vistas.
- [ ] Los recuadros están en el orden de 1.4.1, sin huecos, y las partidas del puente que se miden en dibujo tienen el suyo.
- [ ] Todos los encabezados tienen grupo, partidas y planos.
- [ ] Ningún dibujo, cota ni texto entra en la franja del encabezado o sale del marco.
- [ ] El cuadro de planos lista todas las láminas del puente.
- [ ] Están los sustentos de la sección 5.
- [ ] Comparado por handle con el respaldo: solo faltan los objetos reemplazados a propósito, las cotas dan lo mismo, y las ventanas y capas no cambiaron.
- [ ] Cada objeto se movió igual que los que tiene al lado: ninguna pieza quedó separada de su vista.
- [ ] Los handles vinculados desde el Excel siguen existiendo.
- [ ] Nada en `00-MTR` ni `00-RECUADROS` quedó en negro fijo.
- [ ] Se vio la zona completa en imagen, comparada con el puente de ejemplo.
- [ ] El material sin partida quedó en `SIN CLASIFICAR (POR DEPURAR)` y se informó.

Rutinas: `DEV/01_Metrados/MTR_DESPIECE/preparacion_preliminar/`.

## Historial

- 2026-12-27: los recuadros pasan a **bloques `MTR-REC-A3` a `MTR-REC-A10`** con atributos, incluidos en la plantilla `MTR-PUENTES.dwg`. Cambian la sección 3 y la lista de comprobación, y se agregan dos precauciones en la sección 6.
- 2026-12-27: versión inicial, a partir de la uniformización de los 12 puentes de la serie.
