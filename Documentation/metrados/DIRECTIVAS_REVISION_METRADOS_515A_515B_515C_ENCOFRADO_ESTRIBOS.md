# Directivas para revisar y actualizar metrados: 515.A, 515.B y 515.C Encofrado de estribos

Partidas cubiertas, solo en estribos de puentes (`m²`):
- **515.A ENCOFRADO Y DESENCOFRADO**: caras interiores
- **515.B ENCOFRADO Y DESENCOFRADO CARAVISTA**: caras exteriores sobre el NAME
- **515.C ENCOFRADO Y DESENCOFRADO BAJO AGUA**: caras exteriores bajo el NAME

Se rige por `DIRECTIVAS_GENERALES_METRADOS.md`. El encofrado de losa, vigas, losas de aproximación y muros New Jersey no se cubre aquí. Los colores y la forma de sombrear están en `DEV/01_Metrados/MTR_DESPIECE/DIRECTIVAS_SOMBREADO_ESTRIBOS.md`, sección 9. Documento vivo.

## 1. Cómo se decide la partida de cada cara

1. **Interior o exterior.** Interior es la cara que mira al relleno o queda dentro del estribo. Va en 515.A.
2. **Si es exterior, sobre o bajo el NAME.** Sobre el NAME va en 515.B y bajo el NAME en 515.C. El NAME es un nivel horizontal y corta todas las vistas a la misma altura.

## 2. Altura del NAME

1. Leer la cota NAME y la cota del fondo de cimentación (NFC o FZ) en los objetos del recuadro **Excavación y Relleno** (501.E, 502.A, 205.B) del mismo puente.
2. **h = NAME - fondo de cimentación.** Es la altura desde el fondo de la zapata, no desde su cara superior ni desde el solado.
3. Trazar la línea NAME a esa altura en la frontal, la sección y las laterales, y partir ahí las caras exteriores.
4. Si falta la cota del fondo, se obtiene como cota de rasante menos la altura total del estribo, y se anota que es calculada.
5. **Si h es negativa o cero, no hay 515.C.** Las caras exteriores de pantalla y aleros van completas en 515.B, y la zapata y el solado van en 515.A.
6. Cada estribo usa su propio fondo de cimentación.

| Puente | NAME | Fondo izq. / der. | h izq. / der. |
|---|---|---|---|
| 07 | 647.21 | 643.256 | 3.954 m |
| 09 | 650.82 | 646.633 | 4.187 m |
| 10 | 1150.75 | 1151.637 | -0.887 m |
| 11 | 1283.70 | 1291.20 / 1292.20 (rasante 1307.20 menos 16.00 / 15.00) | -7.50 / -8.50 m |

El puente 10 tiene otra anotación, NAME 1151.16. También queda bajo el fondo, así que el resultado no cambia.

## 3. Filas de cada partida, por estribo

**515.A interior**

| Fila | Se mide en | Fórmula |
|---|---|---|
| Alero, cara interior | Elevación lateral, detrás de la cara posterior de pantalla, ménsula y cajuela | área x (largo inclinado / altura de la sección de alero), cada alero |
| Alero, tapa | Sección de alero | área de la sección, cada alero |
| Estribo, cara interior | Sección A-A | longitud desarrollada de la cara posterior, de la zapata a la corona del parapeto, x ancho interior promedio |
| Parapeto, cara frontal | Elevación frontal, entre orejas | área |
| Orejas, cara interior | Elevación lateral | ancho de la cajuela x altura del asiento a la corona del alero, cada oreja. Se suma la franja sobre el parapeto |
| Escalones | Elevación frontal | suma de alturas de los escalones del asiento x ancho de la cajuela |
| Contrafuertes, caras | Sección | área x 2 caras x cantidad |
| Contrafuertes, tapa | Sección | largo inclinado x espesor x cantidad |

**515.B exterior sobre el NAME**

| Fila | Se mide en | Fórmula |
|---|---|---|
| Estribo | Sección A-A, cara frontal con ménsula, del NAME a la base de la cajuela | longitud desarrollada x ancho exterior |
| Aleros, cara exterior | Elevación lateral completa, incluido el canto de pantalla y cajuela | área sobre el NAME, cada lado |
| Cabezal, cara frontal | Elevación frontal | área de la cajuela con orejas |

**515.C exterior bajo el NAME**

| Fila | Se mide en | Fórmula |
|---|---|---|
| Zapata | Planta y sección | 2 x (largo + ancho) x altura |
| Solado | Planta | 2 x (largo + ancho) x 0.10 m |
| Aleros, cara exterior | Elevación lateral | área bajo el NAME, cada lado |
| Estribo | Sección A-A | longitud desarrollada bajo el NAME x ancho exterior |

- **Zapata y solado fuera del agua:** van en 515.A, como en el estribo derecho de los puentes 01 y 08.
- **Puente esviado:** los lados de la zapata se miden según el lado inclinado de la planta, porque aquí se mide el perímetro. En el volumen de 503.C se usa el ancho perpendicular.
- **Asiento de la cajuela:** no se encofra. Tampoco las demás caras superiores.

## 4. Comprobaciones

1. Aleros de 515.B más aleros de 515.C = área lateral exterior completa. Lo mismo para la longitud frontal del estribo.
2. El área exterior de cada alero es mayor que la interior: incluye el canto de pantalla y cajuela.
3. Las alturas de las orejas coinciden con las cotas de la frontal, cada una en su lado.
4. Todas las filas con dimensiones tienen valor. En los puentes 04 y 05 hay filas con dimensiones y sin resultado, por ejemplo zapata, solado y aleros de 515.C en el 04.
5. **Plantilla copiada:** 30.14, 5.65, 17.35, 20.31, 17.03, 2.60 y 3.90 son del puente 02. Si aparecen en otro puente, son valores sin verificar.
6. Si el NAME queda bajo la cimentación y el Excel tiene cantidad en 515.C, la cantidad está en la partida equivocada.
7. Las áreas del Excel coinciden con las etiquetas y con la tabla ENCOFRADO del DWG.

## 5. Por confirmar

- **Contacto de contrafuertes con la pantalla:** los puentes 01 y 08 tienen una fila negativa en la cara interior del estribo, que parece descontarlo, y el 04 no. En el puente 11 se siguió el 04, sin descuento. El descuento sería de unos 24.5 m² en el izquierdo y 22.2 m² en el derecho.
- **Exterior fuera del agua:** en su estribo derecho, los puentes 01 y 08 llevan a 515.A una parte de la cara exterior, además de la 515.B. En 10 y 11 se aplicó la regla del NAME y toda la cara exterior de pantalla y aleros va en 515.B.

## Historial

- 2026-12-22: versión inicial, por indicación de Emmanuel Jurado. Partición tomada de los puentes 02, 03, 04 y 05, y aplicada al sombreado de 07, 09, 10 y 11.
