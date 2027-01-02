# Directivas para revisar y actualizar metrados: 503.C Concreto de estribos y 503.H Solado de zapatas

Partidas cubiertas, solo en la subestructura de puentes:
- **503.C CONCRETO CLASE C (f'c=280 kg/cm²), ESTRIBOS** (`m³`)
- **503.H CONCRETO CLASE H (f'c=100 kg/cm²), SOLADO DE ZAPATAS** (`m³`)

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md`. El solado de las losas de aproximación está en `DIRECTIVAS_REVISION_METRADOS_BLOQUE2_VEREDA_ASFALTO_NEWJERSEY_SOLADO.md`, y el 503.C de losa, vigas y losas de aproximación no se cubre aquí. Los colores y la forma de sombrear están en `DEV/01_Metrados/MTR_DESPIECE/DIRECTIVAS_SOMBREADO_ESTRIBOS.md`, sección 11. Documento vivo.

## 1. Dónde se mide

Recuadro `503.C / 503.H` de la columna SUBESTRUCTURA en `_SUSTENTOS` (sección 1.4.1 de la directiva general). Debe tener, por estribo: planta, elevación frontal, sección A-A, las dos elevaciones laterales y las secciones de alero. Cada estribo se mide con sus propias vistas: el derecho no siempre es igual al izquierdo.

## 2. Partición del estribo (una pieza, una fila, un color)

| Fila | Se mide en | Fórmula | Color |
|---|---|---|---|
| Zapata | Planta y sección | largo x ancho x altura | 5 |
| Pantalla, con su ménsula | Sección A-A, hasta la base de la cajuela | área x ancho exterior del estribo | 6 |
| Aleros | Elevación lateral, detrás de la cara posterior de pantalla, ménsula y cajuela | área x espesor promedio, por cada alero | 3 |
| Estribo o cabezal (cajuela con orejas) | Elevación frontal, todo el ancho | área x espesor de la cajuela | 40 |
| Parapeto | Elevación frontal, entre orejas | área x espesor del parapeto | 4 |
| Contrafuertes, si existen | Sección | área x espesor x cantidad | 30 |
| Solado (503.H) | Planta de la zapata | largo x ancho x 0.10 m | Sin sombreado |

- **Ménsula:** va con la pantalla. No se suma a la cajuela.
- **Orejas:** la parte alta de los aleros junto al parapeto, dentro del espesor de la cajuela, va con la cajuela y se descuenta del alero.
- **Espesor promedio del alero:** promedio entre el espesor en la base y en la corona, de la sección de alero.
- **Espesores:** se leen de la sección de cada puente. En la mayoría de la serie son 1.20 m en la cajuela y 0.30 m en el parapeto. El puente 04 separa el cabezal en dos filas (orejas y tramo central) con 1.35 m y 1.50 m.
- **Nombres:** algunos libros llaman Cabezal a la fila Estribo. Se conserva el nombre del libro y se comprueba que el área sea la de la pieza correcta.
- **Puente esviado:** el largo de la zapata y el ancho de la pantalla se toman en planta, paralelos al eje del estribo, y el ancho de la zapata perpendicular a ese eje. No se usa el lado inclinado.

## 3. Comprobaciones

1. Zapata, pantalla, dos aleros, cajuela y parapeto deben tener fila en cada estribo. Si el plano muestra contrafuertes y no hay fila, se inserta.
2. El N° de veces es 1 en zapata, pantalla, cajuela y parapeto de cada estribo. Un 2 en esas filas puede duplicar el volumen.
3. Los dos aleros deben tener volumen. Si sus áreas difieren, cada uno va en su fila.
4. El largo y el ancho del solado coinciden con los de la zapata, salvo que el plano indique sobreancho.
5. **Plantilla copiada:** las áreas 4.57 (pantalla), 30.06 (alero), 9.71 (estribo) y 17.35 (parapeto) son del puente 02. Si aparecen en otro puente, son valores sin verificar.
6. Las áreas del Excel deben coincidir con las etiquetas y con la tabla DESPIECE DE VOLUMEN 503.C del DWG.
7. Las piezas no se superponen ni dejan huecos, y el área de cada sombreado leída del DWG coincide con la de la tabla.

## 4. Colores en el Excel

Los de la directiva general. Un área leída de un sombreado o una polilínea trazados sobre los bordes del plano es un valor calculado y va en naranja tenue. Una cota directa va en azul claro.

## Historial

- 2026-12-22: versión inicial, con la partición tomada de los puentes 02, 03, 04 y 05 y aplicada al sombreado de 07, 09, 10 y 11. El color naranja para áreas medidas es una propuesta por confirmar.
