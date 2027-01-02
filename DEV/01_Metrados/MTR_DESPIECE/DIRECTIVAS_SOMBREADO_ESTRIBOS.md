# Directivas e indicaciones: sombreado de vistas de un estribo

Proceso: despiece de volumen y encofrado de estribos sobre la plantilla MTR-PUENTES (rutinas `mtr.lsp` + `ml.lsp` + `specs/spec_*.lsp`, ejecutadas con `run_b.ps1`).
Fuente: indicaciones de Emmanuel Jurado, diciembre 2026. Ejemplos aprobados: Puente 2 Samaniato y Puente 4 Maquete.

## 1. Alcance y seguridad
- Trabajar siempre sobre copias `*_MTR.dwg`; no guardar los originales.
- Solo se agregan anotaciones (hatch, polilíneas de cara, textos, tablas) en la capa `00-MTR`, o copias de vistas dentro de los recuadros de la plantilla. No se modifica, mueve ni borra ningún trazo original.
- Al terminar, comparar original y copia objeto por objeto (por handle) y confirmar 0 faltantes y 0 modificados. Solo se aceptan recálculos automáticos de AutoCAD: campos, cotas y hatch asociativos, bloques anónimos.
- Usar solo los dibujos vigentes, es decir los que se ven en los viewports de los layouts. Si hay varias versiones de un mismo elemento o detalle, manda la que aparece en el layout.

## 2. Vistas que se sombrean
Todas las vistas del estribo: sección transversal (corte en el eje), elevación frontal, vistas laterales o de alero, y planta. Esto aplica al recuadro CONCRETO y al recuadro ENCOFRADO.

## 3. Colores (mismo elemento, mismo color en todas las vistas)
| Elemento | Color |
|---|---|
| Zapata | 5 (azul) |
| Pantalla, tramo inferior | 6 (magenta) |
| Cajuela, asiento o tramo superior | 40 (amarillo-naranja) |
| Tramos adicionales | 1 y 2 |
| Parapeto | 4 (cian) |
| Aleros | 3 (verde) |
| Contrafuertes u otros elementos extra | 30 (naranja), o un color adicional que se distinga del resto |

Trama ANSI31 a escala 0.025, no asociativa.

## 4. Secciones de corte
- Una sección de corte (por ejemplo "SECCIÓN A-A" o "sección transversal en eje de vía") muestra solo lo que corta el plano. El sombreado de cada elemento abarca únicamente el área cortada, delimitada por el contorno de la sección.
- Lo que se ve más allá del corte (aleros, contrafuertes, proyecciones) se sombrea solo dentro de su propio contorno visible y nunca se superpone al área cortada.
- La sección en el eje del puente es la referencia de alturas y espesores de cada elemento. Las demás vistas deben ser coherentes con ella, pero cada vista se delimita con sus propios bordes, como se indica abajo.

## 5. Elevación frontal
- Los límites entre elementos siguen las líneas que dibuja la propia vista, no franjas horizontales tomadas de la sección. Por ejemplo, si el asiento o cajuela (color 40) es escalonado, su sombreado respeta los escalones.
- El parapeto es complementario a la cajuela: cubre todo lo que la cajuela no cubre hasta el borde superior real, aunque ese borde sea inclinado (pendiente o esviaje). Entre ambos no quedan huecos ni solapes.
- En CONCRETO los aleros no se sombrean en la frontal: la pantalla y la cajuela ocupan todo el ancho exterior y las orejas (parte alta de los aleros junto al parapeto) son de la cajuela. Ver la sección 11.

## 6. Vistas laterales (alero)
- La pantalla, la cajuela y el parapeto vistos detrás del alero suelen estar dibujados con línea discontinua. Se ubican según ese contorno oculto: se ajustan posición, espejo y escala horizontal para considerar el esviaje.
- Ese contorno se sombrea con su color, con la trama girada 90° (elemento oculto). El alero (verde) ocupa solo el resto de la vista.

## 7. Elementos ocultos (polilíneas cerradas discontinuas)
- Una polilínea cerrada con línea discontinua representa un elemento que no se ve directamente en esa vista. Se sombrea con el color del elemento que representa y con la trama girada 90°.
- Se omiten las piezas muy pequeñas (menores de 10 cm, como neoprenos o anclajes).

## 8. Esviaje y alineación del tablero
- Las elevaciones pueden estar alineadas con el eje del puente, y ese eje puede estar esviado. Las longitudes en elevación y planta pueden diferir de las de la sección. Por eso la ubicación en cada vista se toma de su propia geometría: líneas propias, contorno oculto o bordes de planta, y no solo de un desplazamiento fijo.
- El borde superior puede ser inclinado por la pendiente del tablero. El sombreado llega hasta ese borde real.

## 9. Encofrado: 515.A, 515.B y 515.C
Indicación de Emmanuel Jurado del 22 dic 2026. Ejemplos: puentes 02, 03, 04 y 05. Aplicado en 07, 09, 10 y 11. Reemplaza el criterio anterior, que contaba caras por tramo sin separar partidas. En el recuadro ENCOFRADO manda esta sección. Las reglas de medición están en `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_515A_515B_515C_ENCOFRADO_ESTRIBOS.md`.

| Cara | Partida | Color |
|---|---|---|
| Pantalla y alero exterior bajo el NAME | 515.C | 32 (naranja) |
| Pantalla y alero exterior sobre el NAME | 515.B | 6 (magenta) |
| Cabezal o cajuela, cara frontal | 515.B | 40 |
| Parapeto y orejas, cara interior | 515.A | 4 (cian) |
| Cara interior de estribo y aleros, tapa de alero | 515.A | 3 (verde) |
| Contrafuertes | 515.A | 8 (gris) |
| Zapata | 515.C bajo el NAME, 515.A fuera del agua | 5 (azul) |
| Línea NAME | | 1 (rojo), discontinua |

- Frontal: zapata, pantalla a todo el ancho partida en el NAME, cajuela y parapeto. Sin verde.
- Sección: una polilínea por cara con su color y su longitud "L =". La cara posterior es una sola línea verde, de la zapata a la corona del parapeto.
- Lateral: se sombrea toda la cara exterior, partida en el NAME. El área interior del alero va encima como contorno verde discontinuo y la oreja como contorno cian discontinuo.
- Sección de alero: sombreado verde (tapa), con la cara exterior partida en el NAME.
- Planta: caras en polilíneas de color, sin sombreado.
- Etiquetas con el código de la partida y fondo de máscara, delante del sombreado. La tabla ENCOFRADO agrupa las filas por partida e indica el NAME, el fondo de cimentación y la altura entre ambos.
- Si el NAME queda bajo el fondo de cimentación, no se dibuja la línea ni hay naranja, y la tabla lo indica.
- Rutinas: `enc_estribos_caras.py` (caras y medidas), `enc_estribos_aplicar.py` (reemplaza en una copia) y `enc_estribos_verificar.py` (compara por handle y relee áreas y longitudes).
- En una directriz con el texto a la izquierda, cambiar también el enganche del lado derecho (códigos 175 y 95 a 1). Si no, AutoCAD dibuja un subrayado largo.

## 10. Revisión final obligatoria
Por cada vista y elemento:
1. Preferir que cada elemento sea una sola pieza de hatch, sin áreas del mismo elemento completamente separadas, salvo que realmente sean piezas distintas (por ejemplo, dos aleros).
2. Cada área debe quedar delimitada por los bordes visibles de la vista: nada fuera del contorno y nada que salte un borde.
3. Sin solapes entre elementos visibles distintos.

La rutina informa esto por vista: número de piezas por color, área fuera del contorno y solapes.

## 11. Partición de CONCRETO según las filas del metrado (503.C y 503.H)
Indicación de Emmanuel Jurado del 22 dic 2026. Ejemplos: puentes 02, 03, 04 y 05. Aplicado en 07, 09, 10 y 11. El sombreado sirve para identificar las piezas del estribo y seguir el metrado, por lo que cada color corresponde a una fila de 503.C. Si esta sección difiere de otra, manda esta para el recuadro CONCRETO Y SOLADO. Las reglas de medición están en `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_503C_503H_CONCRETO_ESTRIBOS_SOLADO.md`.

| Fila del metrado | Color | Área que se mide | Se multiplica por |
|---|---|---|---|
| Zapata | 5 | largo x ancho | altura |
| Pantalla, con ménsula | 6 | sección A-A, hasta la base de la cajuela | ancho exterior del estribo |
| Aleros | 3 | elevación lateral, detrás de la cara posterior de pantalla, ménsula y cajuela | espesor promedio, dos aleros |
| Estribo (cajuela con orejas) | 40 | elevación frontal, todo el ancho | espesor de la cajuela en la sección (1.20 m en 07, 09, 10 y 11) |
| Parapeto | 4 | elevación frontal, entre orejas | espesor en la sección (0.30 m) |
| Contrafuertes, si existen | 30 | sección | espesor y cantidad |

- Frontal: zapata, pantalla a todo el ancho, cajuela escalonada con orejas hasta el borde superior del alero, y parapeto entre orejas. Sin verde.
- Sección: la ménsula va con la pantalla, no con la cajuela.
- Lateral: pantalla y ménsula (trama a 90°), bloque de cajuela de 1.20 m hasta el borde superior del alero (trama a 90°) y alero en el resto.
- Sección de alero: alero y zapata.
- Planta: aleros solo detrás del parapeto. Cajuela, parapeto y pantalla no pasan del borde del estribo ni invaden la zapata.
- El solado (503.H) no se sombrea: se mide con la planta de la zapata por 0.10 m y se anota en la tabla.
- Cada área lleva su etiqueta en la vista donde se mide, y la tabla DESPIECE DE VOLUMEN 503.C usa las mismas filas y nombres.
- Rutinas: `som_estribos_particion.py` (vértices de cada pieza ajustados al dibujo) y `som_estribos_aplicar.py` (reemplaza los hatch, etiquetas y tabla en una copia).
- Verificación: comparar por handle (solo cambian hatch, etiquetas y tabla de `00-MTR`) y leer las áreas del DWG nuevo contra las calculadas.
