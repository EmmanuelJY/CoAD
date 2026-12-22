# Directivas para metrar corte y relleno en alcantarillas

Valen para alcantarillas tipo marco de concreto (MC) y de tubería metálica corrugada (TMC), con cabezal de aleros o caja receptora.

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md`. Aquí van solo las reglas de corte y relleno en alcantarillas. Documento vivo. Historial al final.

## 1. Regla general

- Las áreas se miden en **una sección longitudinal por el eje de la alcantarilla**, una por progresiva.
- **Volumen = área × ancho de excavación** de cada zona. No se usan áreas medias entre progresivas.
- **Corte:** del terreno natural hasta el fondo de la excavación, sin pasar por encima de la subrasante. Lo que está más arriba es de explanaciones.
- **Relleno:** desde la base de la estructura hasta la subrasante, menos el volumen que ocupa la estructura.
- Las paredes de la zanja son verticales en el sentido del ancho. No se suma talud lateral.

## 2. Zonas y áreas

| Zona | Corte | Relleno | Partida del corte |
|---|---|---|---|
| Encauzamiento de entrada | 01 | – | 208.C |
| Emboquillado de entrada | 02 | 08 | 501.E |
| Alero o caja de entrada | 03 | 09 | 501.E |
| Centro (cuerpo o tubería) | 04 | 10 | 501.E |
| Alero de salida | 05 | 11 | 501.E |
| Emboquillado de salida | 06 | 12 | 501.E |
| Encauzamiento de salida | 07 | – | 208.C |

El relleno va a 502.A. El encauzamiento no lleva relleno.

## 3. Límites del corte

| Zona | Límite superior | Límite inferior |
|---|---|---|
| Centro (04) | El más bajo entre terreno natural y subrasante | 0.10 m bajo la base del cuerpo (solado o cama) |
| Aleros y caja (03, 05) | Terreno natural; donde hay explanación, su talud o la subrasante | Base de la estructura con su uña; en MC, 0.10 m más por el solado |
| Emboquillados (02, 06) | Igual que los aleros | Fondo del emboquillado y de su uña |
| Encauzamientos (01, 07) | Terreno natural | Línea de encauzamiento |

- **En corte:** el centro se mide solo de la subrasante hacia abajo.
- **En relleno:** el centro se mide solo del terreno hacia abajo. El relleno sí sube hasta la subrasante.
- El límite entre emboquillado y encauzamiento es la vertical al final del emboquillado.
- El mejoramiento bajo la estructura (207.B) se mide aparte, con su propia excavación en 501.E. No se incluye en 03, 04 ni 05.

## 4. Anchos de excavación

| Zona | Ancho |
|---|---|
| Centro | Ancho exterior del cuerpo o diámetro + 2 × 0.45 m |
| Caja receptora | Ancho exterior + 2 × 0.45 m |
| Aleros inclinados | Promedio de los tres anchos en planta, con 0.45 m de sobreancho por lado |
| Aleros rectos | Ancho exterior + 2 × 0.45 m |
| Emboquillado TMC | Ancho del emboquillado + 2 × 0.20 m, igual en entrada y salida |
| Emboquillado MC | Ancho del emboquillado indicado en el plano |
| Encauzamiento | Ancho del emboquillado contiguo, sin sobreancho en TMC |

- Los tres anchos del alero inclinado son el arranque (en el cabezal), el máximo y la punta.
- Si la planta trae las estructuras como sólidos 3D, los anchos se miden en ellos y no se toman de otro proyecto. Se arma una tabla por tipo y se anota la alcantarilla que sale de ella.
- El espesor de los muros se mide en la planta. No es igual al de la losa.
- En la caja receptora, el canal de llegada ocupa el lugar del emboquillado de entrada, con su propio ancho.

## 5. Cálculo

**Corte (501.E)** = A02·b02 + A03·b03 + A04·b04 + A05·b05 + A06·b06

**Encauzamiento (208.C)** = A01·b01 + A07·b07

**Relleno (502.A)** = suma de:

| Zona | Volumen |
|---|---|
| Centro | A10 × ancho del centro − área exterior del cuerpo o tubo × longitud |
| Aleros o caja | Área en planta del espacio entre la estructura y el borde de excavación × altura promedio de relleno |
| Emboquillados | A08 y A12 × ancho del emboquillado; en caja se suma el relleno lateral |

- En los aleros **no** se multiplica A09 o A11 por el ancho: esas áreas incluyen la estructura.
- Con 0.45 m por lado, el relleno del alero o de la caja es A09 o A11 × 0.90 m. La altura llega a la subrasante o al terreno, sin pasar la corona del alero.
- A08 y A12 son el relleno bajo el emboquillado, donde el terreno queda más bajo que su base (criterio por confirmar).
- El área exterior incluye las paredes de concreto, no solo la luz libre.
- Material de cantera (205.B) = 502.A, si todo el relleno viene de cantera.

**Ejemplo inventado, TMC de 1.22 m y 10 m de largo:** A10 = 15.00 m², ancho 2.12 m, área del tubo 1.17 m². Relleno del centro = 15.00 × 2.12 − 1.17 × 10 = **20.10 m³**.

## 6. Casos especiales

| Caso | Regla |
|---|---|
| Salida o entrada en muro (MCA, MCC, MSR, MG) | El corte y relleno del muro van en el metrado de muros. En la alcantarilla quedan el centro, hasta el límite de excavación del muro, y el emboquillado |
| Alcantarilla dentro de un muro de suelo reforzado | El tramo cubierto por el muro se omite en 04 y 10. Tampoco se descuenta el cuerpo en esa longitud |
| Muro que cubre parte del centro | Se descuenta el tubo solo en la longitud medida, no en la total |

Toda omisión lleva un comentario con el número del muro donde se metra.

## 7. Controles

1. Las doce áreas de la hoja coinciden con los rótulos de la sección.
2. A04 no pasa de la subrasante.
3. Ningún relleno del centro es negativo.
4. Los anchos de entrada y salida son iguales cuando la estructura es igual.
5. Una zona con corte y ancho cero tiene su comentario.
6. El volumen de la cama de 0.10 m está en alguna partida.
7. Ningún volumen aparece a la vez en alcantarillas, muros y explanaciones.

Con muchas alcantarillas se usa el control por secciones con recuadros de estado de las directivas generales (sección 3.6), con estas reglas:

| Condición | Estado | Partida |
|---|---|---|
| El terreno no cubre un alero, caja o emboquillado (0.10 m) | `ERROR` | 501.E, 502.A |
| La subrasante corta la estructura | `ERROR` | 502.A |
| Falta la línea de encauzamiento y hay terreno por encima | `ERROR` | 208.C |
| Poza de salida sin ancho ni partida | `ERROR` | 501.E, 502.A |
| Cotas del rótulo distintas del dibujo en más de 0.50 m | `ERROR` | 501.E, 502.A |
| Las mismas cotas, entre 0.10 y 0.50 m | `REVISAR` | 501.E, 502.A |
| Encauzamiento sin cerrar contra el terreno (0.15 m) | `REVISAR` | 208.C |
| Muro sin su número | `REVISAR` | 501.E, 502.A |
| Terreno bajo el fondo de excavación | `REVISAR` | 502.A |
| Largo del cuerpo distinto entre sección y planta (2.00 m) | `REVISAR` | 501.E, 502.A |
| Alero en la planta y no en la sección | `REVISAR` | 501.E, 502.A |

## 8. Pendiente de definir

- Partida y ancho de la poza de salida.
- Partida del relleno bajo la base cuando el terreno queda por debajo del fondo.
- Ancho del centro en los extremos de los marcos, donde la base del cabezal es más ancha que la excavación.

## Historial

- 2026-12-22: anchos medidos en los sólidos de la planta, estados por sección (sección 7) y lista de pendientes (sección 8), después de aplicarla a 328 alcantarillas.
- 2026-12-22: versión inicial, validada por el usuario. Deducida de un metrado de 336 alcantarillas y de sus secciones.
