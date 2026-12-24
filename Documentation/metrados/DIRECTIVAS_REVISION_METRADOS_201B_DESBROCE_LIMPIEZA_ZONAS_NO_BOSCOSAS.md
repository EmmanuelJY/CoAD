# Directivas para metrar desbroce y limpieza en zonas no boscosas

Partida **201.B Desbroce y limpieza en zonas no boscosas (ha)**. Valen para metrados que salen de secciones transversales de un corredor.

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md`. Aquí van solo las reglas del desbroce. Documento vivo. Historial al final.

## 1. Regla general

- Se mide **la línea del terreno natural entre los dos puntos donde la polilínea de la subrasante cierra con el terreno**.
- La longitud (m) se toma sobre la polilínea del terreno, con su inclinación. No se usa la proyección horizontal.
- Se mide todo el ancho, en corte y en relleno.
- La excavación de un muro puede ampliar ese ancho (sección 3).
- **La vía existente se descuenta** (sección 4): allí no hay vegetación que retirar.
- **Área = longitud media de dos secciones seguidas × distancia entre ellas.** Se entrega en hectáreas: 1 ha = 10,000 m².
- Una sección sin subrasante es `NO APLICA` y no suma.

## 2. Límites del trazo

### Qué líneas se usan

| Línea | De dónde sale |
|---|---|
| Subrasante | El contorno inferior del par que trae cada sección en `O-SECC-OBJ-PROY`, completo, con sus taludes. Es el mismo del que se recorta el perfilado (210.A) |
| Terreno | `O-SECC-OBJ-TERR` o `00-TN` |

- Aquí se necesita la polilínea **completa** de la subrasante, no el trazo recortado de la 210.A. Si se borró en la copia `_MTR`, se recupera del archivo original.
- Las dos se buscan también en capas apagadas o congeladas.

### Dónde termina cada lado

La subrasante siempre debe comenzar y terminar en el terreno, en corte o en relleno.

| Extremo de la subrasante | Límite | Estado |
|---|---|---|
| Termina en el terreno (hasta 0.02 m) | Ese punto | `CONFORME` |
| Pasa del terreno hasta 1.00 m | El cruce con el terreno | `CONFORME`, con nota |
| Queda a 0.20 m o menos del terreno | El punto más cercano del terreno | `CONFORME`, con nota |
| No llega al terreno | La vertical del extremo | `REVISAR`: es una porción de la sección |
| Sale del borde de la sección | El borde | `REVISAR`: medida mínima |

- **Porción de sección:** si la subrasante no cierra, la sección se completa con otro plano de la misma progresiva o del mismo tramo. Aquí se mide solo la parte dibujada. No se alarga ni se busca el otro plano, pero se deja el aviso.
- **Varias subrasantes en una sección:** si están a 1.50 m o menos, el trazo es uno solo. Si están más lejos, son trazos separados y se suman. La que no es de la vía principal queda en `REVISAR`: puede estar en el metrado de intersecciones.
- Donde dos subrasantes se superponen, el terreno se cuenta una sola vez.

## 3. Muros

- Si la excavación del muro pasa del límite de la subrasante, **el trazo se amplía hasta donde la excavación sale al terreno**. Queda una nota con los metros agregados.
- Si la excavación queda dentro de los límites, no cambia nada.
- La excavación se reconoce por su base horizontal y sus lados que suben al terreno. La base de las capas del pavimento no es excavación.
- Una excavación separada hasta 3.00 m del límite se une al trazo.
- Los muros se buscan en todas las capas: `O-CORR-OBJ-GENERAL-LINEA`, `00_MU` y `00_MU.EXC`.

| Caso | Qué se hace |
|---|---|
| La subrasante cierra en la cara de un muro sin excavación dibujada | Se mide hasta la cara. `REVISAR` |
| Muro dibujado a mano, sin excavación | Se mide hasta su zapata. `REVISAR` |
| La excavación termina bajo el terreno | Se mide hasta su vertical. `REVISAR` |

No se inventa un ancho de excavación.

## 4. Vía existente

Se quita del trazo la parte del terreno que está sobre la vía existente. Queda una nota con los metros descontados.

**Si está dibujada** (borde de asfalto o de plataforma, en planta o en sección), se usa ese borde.

**Si no está dibujada**, se ubica por la forma del terreno. Es una franja que cumple todo esto:

| Condición | Valor |
|---|---|
| Casi plana | Pendiente de hasta 10 % y desvío de hasta 0.12 m respecto a una recta |
| Ancho | De 3.50 a 12.00 m |
| Continua | Se sigue de una sección a otra, con posición y altura parecidas respecto a la vía nueva |

La continuidad es lo que la distingue de una terraza o una banqueta suelta. Se revisa en todo el corredor a la vez, no sección por sección.

| Caso | Qué se hace | Estado |
|---|---|---|
| Plataforma clara | Se descuenta la parte dentro de los límites | No cambia, con nota |
| Terreno plano de más de 12.00 m: no se ve el borde | Se descuenta la mediana del ancho de las secciones claras a 100 m o menos | `REVISAR` |
| Otra franja plana de 3.00 m o más, a menos de 1.50 m de desnivel | Se descuenta solo la que sigue el corredor | `REVISAR` |
| Franja de menos de 3.50 m | No se descuenta | `REVISAR` |
| No se distingue en una o dos secciones, y en las vecinas sí | No se descuenta | `REVISAR` |
| Salta de posición o de altura respecto a la sección anterior | Se descuenta la franja encontrada | `REVISAR` |
| La vía pasa fuera de los límites, o no hay | No se descuenta nada | No cambia, con nota |

- Si todo el ancho es vía existente, la longitud es 0.00 y **sí entra** en el promedio.
- Una franja que queda junto al límite y mide menos de 0.10 m se une al descuento.

## 5. Cálculo

**L** = longitud entre límites − vía existente

**Área del tramo** = (L1 + L2) / 2 × distancia entre progresivas

**Ejemplo inventado:** L1 = 18.00 m, L2 = 22.00 m y 10 m entre secciones. Área = (18.00 + 22.00) / 2 × 10 = 200.00 m² = **0.0200 ha**.

- Una sección sin medida no vale cero: se salta. Se promedia entre sus vecinas solo si están a 20 m o menos.
- El total se entrega en m² y en ha, con el desglose por estado, y con el área antes de descontar la vía.
- Los tramos en zona boscosa van en otra partida. Se descuentan con una lista de progresivas, porque las secciones no muestran la vegetación.

## 6. Dibujo

Se trabaja en la misma copia `_MTR` de las otras partidas, **con capas propias**.

| Capa | Contenido |
|---|---|
| `02-DESB` | Trazo final sobre el terreno, uno o varios por sección. Ancho global de 0.12 para que se distinga del terreno |
| `95-EMET-CONF-201B`, `95-EMET-REV-201B`, `95-EMET-ERR-201B`, `95-EMET-NA-201B` | Marco de estado y rótulo con progresiva, estado y longitud |
| `95-OBS-ABIERTA-201B` | Motivo de cada `REVISAR` y `ERROR` |
| `95-DESC-VIA-201B` | Parte del terreno descontada por ser vía existente. No se suma |
| `90-ETQ-201B` | Notas que no cambian el estado |

- Los objetos creados llevan XDATA `MDB`, distinto del de la 210.A (`MPF`). Así ninguna rutina mezcla las dos partidas.

### Capas visibles

Cada copia guarda un estado de capas por partida. Se cambia con el comando `LAYERSTATE`.

| Estado de capas | Qué se ve |
|---|---|
| `201.B_DESBROCE` | Trazo, vía descontada, marcos y textos de la 201.B, terreno, subrasante, muros y título de la sección |
| `210.A_PERFILADO` | Lo que se veía antes, sin las capas de la 201.B |

Las capas que no hacen falta se apagan. No se borran ni se congelan.

### Dibujo de criterios

| Casos | Tema |
|---|---|
| D01 a D03 | Corte, relleno, media ladera |
| D04 a D06, D16 | Muros: amplía el ancho, queda dentro, sin excavación, dibujado a mano |
| D07 a D09 | Subrasante que no cierra, extremo muy cerca, extremo que pasa del terreno |
| D10 a D12 | Plataforma lateral, sección cortada por el borde, terreno corto |
| D13 a D15 | Sin subrasante, pavimento sin polilínea de subrasante, sin terreno |
| D17 a D21 | Vía existente: clara, en terreno plano, con otra franja plana, no se distingue, pasa fuera |

El dibujo contiene secciones del proyecto: no se sube al repositorio.

## 7. Estado por sección

Se aplica la sección 3.6 de las directivas generales. Cada sección informa su longitud, su estado y cómo cierra cada lado.

| Condición | Estado |
|---|---|
| Los dos lados cierran en el terreno o en la excavación de un muro | `CONFORME` |
| Ampliación por muro, corte en el cruce o cierre a 0.20 m o menos | `CONFORME`, con nota |
| Un lado no cierra, o la sección está cortada por el borde | `REVISAR` |
| Muro sin excavación dibujada en el límite | `REVISAR` |
| Plataforma lateral incluida | `REVISAR` |
| El terreno no llega al límite, o hay dos líneas de terreno | `REVISAR` |
| Vía existente dudosa: terreno plano, otra franja plana, muy angosta o no se distingue | `REVISAR` |
| Hay pavimento, pero no la polilínea de subrasante | `REVISAR`, sin sumar |
| No hay terreno en el ancho de la subrasante | `ERROR`, sin sumar |
| No hay subrasante | `NO APLICA` |

## 8. Controles

1. La longitud medida en el dibujo es igual a la de la hoja (0.01 m).
2. El trazo está sobre la polilínea del terreno en toda su longitud.
3. Ninguna sección tiene trazos superpuestos.
4. Los límites del trazo coinciden con el cierre de la subrasante o con la excavación de un muro.
5. La polilínea completa de la subrasante sigue en la copia `_MTR`: se compara la cantidad y la longitud con el original.
6. Todas las secciones tienen marco y estado.
7. Dibujar esta partida no cambia las longitudes de las otras.
8. En cada sección, trazo + vía descontada = longitud entre límites.
9. La vía existente dibujada a lo largo del corredor es continua: cada salto queda en `REVISAR`.
10. Las longitudes más grandes se miran una por una: deben ser cortes altos reales.

## 9. Pendiente de definir

- **Zonas boscosas:** falta la lista de progresivas para descontarlas.
- **Borde de la vía existente:** falta un plano que lo tenga dibujado, para reemplazar el que sale de la forma del terreno.
- **Otras zonas construidas:** falta decidir si se descuentan.
- **Porciones de sección:** falta confirmar con qué plano se completa cada una.
- **Muros sin excavación dibujada:** falta el ancho de excavación.
- **Plataformas laterales:** si van aquí o en el metrado de intersecciones.
- **Tolerancias** (0.02, 0.20, 1.00, 1.50 y 3.00 m), **valores de la sección 4** **y salto máximo de 20 m**: valores propuestos, por confirmar.

## Historial

- 2026-12-24: se descuenta la vía existente (sección 4), por indicación del usuario. La forma de ubicarla cuando no está dibujada es una propuesta.
- 2026-12-24: versión inicial. Definición, límites, porciones de sección, ampliación por muros y capas ocultas, por indicación del usuario. Las tolerancias salen de aplicarla a unas 6 700 secciones.
