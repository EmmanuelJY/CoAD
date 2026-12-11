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
- Los aleros vistos en la elevación se sombrean en verde y se descuentan de los demás elementos.

## 6. Vistas laterales (alero)
- La pantalla, la cajuela y el parapeto vistos detrás del alero suelen estar dibujados con línea discontinua. Se ubican según ese contorno oculto: se ajustan posición, espejo y escala horizontal para considerar el esviaje.
- Ese contorno se sombrea con su color, con la trama girada 90° (elemento oculto). El alero (verde) ocupa solo el resto de la vista.

## 7. Elementos ocultos (polilíneas cerradas discontinuas)
- Una polilínea cerrada con línea discontinua representa un elemento que no se ve directamente en esa vista. Se sombrea con el color del elemento que representa y con la trama girada 90°.
- Se omiten las piezas muy pequeñas (menores de 10 cm, como neoprenos o anclajes).

## 8. Esviaje y alineación del tablero
- Las elevaciones pueden estar alineadas con el eje del puente, y ese eje puede estar esviado. Las longitudes en elevación y planta pueden diferir de las de la sección. Por eso la ubicación en cada vista se toma de su propia geometría: líneas propias, contorno oculto o bordes de planta, y no solo de un desplazamiento fijo.
- El borde superior puede ser inclinado por la pendiente del tablero. El sombreado llega hasta ese borde real.

## 9. Encofrado
- Recuadro ENCOFRADO en la columna SUBESTRUCTURA, con copia de las vistas. En la sección, cada cara encofrada lleva su color y su longitud "L =". Se completa con una tabla de áreas.
- Criterio vigente (pendiente de revisión):
  - Se cuentan las caras verticales o inclinadas y los fondos de voladizo, por la longitud.
  - Se cuentan los extremos de la zapata y de la pantalla.
  - Aleros: 2 caras. Contrafuertes: 2 caras por unidad.
  - No se cuentan las caras superiores ni los apoyos.

## 10. Revisión final obligatoria
Por cada vista y elemento:
1. Preferir que cada elemento sea una sola pieza de hatch, sin áreas del mismo elemento completamente separadas, salvo que realmente sean piezas distintas (por ejemplo, dos aleros).
2. Cada área debe quedar delimitada por los bordes visibles de la vista: nada fuera del contorno y nada que salte un borde.
3. Sin solapes entre elementos visibles distintos.

La rutina informa esto por vista: número de piezas por color, área fuera del contorno y solapes.
