# PrepMetradoAlc v2.3: prepara y dibuja el metrado de corte y relleno en secciones de alcantarillas

## Qué hace

Crea las capas de las 12 áreas de la directiva [501.E y 502.A](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md) y las del emboquillado de piedra ([613.B](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_613B_EMBOQUILLADO_ALCANTARILLAS.md)), con el estilo de texto, el bloque de rótulo y los estados de capas. Luego dibuja en cada sección las guías de corte (y, si el archivo las trae, líneas de fondo y techo u observaciones), a partir de un archivo de datos. Con un segundo archivo dibuja las áreas cerradas de las 12 zonas, sus rótulos, un hatch en cada área, un recuadro de estado por sección (`CONFORME`, `REVISAR`, `ERROR`), la cota de longitud de la alcantarilla y los códigos de los elementos de entrada y salida. En aleros y cajas dibuja el límite superior del relleno con un bloque dinámico que se ajusta a la sección y se explota. No cambia lo que ya existe.

## Uso

1. `APPLOAD` → `PrepMetradoAlc.lsp`.
2. `PMA` y elige el archivo de datos. Sin datos, usa `PMACAPAS`.
3. La rutina dice cuántas secciones coinciden con los datos y pide confirmación. Las que cambiaron se omiten.
4. `PMAMETRADO` y elige el archivo del metrado.
5. Si el metrado cambia después, `PMACAMBIA` y elige el archivo de cambios: reemplaza solo lo que cambió.
6. `PMACONTROL` vuelve a medir las áreas y lista las que no coinciden con su rótulo. Úsalo también después de editar un recinto a mano.

## Comandos

| Comando | Qué hace |
|---|---|
| `PMA` | `PMACAPAS` y después `PMADIBUJA` |
| `PMACAPAS` | Capas, estilo, bloque y estados de capas |
| `PMADIBUJA` | Líneas base y observaciones desde el archivo de datos |
| `PMAMETRADO` | Áreas, rótulos, hatch de corte y de relleno, y recuadros de estado desde el archivo del metrado |
| `PMACAMBIA` | Quita los objetos que nombra el archivo de cambios y dibuja los nuevos. Omite las secciones editadas a mano |
| `PMACONTROL` | Compara el área de cada recinto con su rótulo y con su hatch (0.02 m²) |
| `PMABORRAMET` | Borra solo las áreas, rótulos, hatch y recuadros |
| `PMABORRA` | Borra todos los objetos creados por la rutina |
| `PMAINFO` | Conteo de esos objetos por capa |
| `PMAAYUDA` | Lista de comandos |

## Capas

| Capa | Contenido |
|---|---|
| `05-ATMC-…` y `05-AMC-…` | Tubería metálica y marco de concreto |
| `…-ENC-01_ENC_ENT`, `…-ENC-07_ENC_SAL` | Encauzamientos (208.C) |
| `…-EXC-02_EMB_ENT` a `…-EXC-06_EMB_SAL` | Corte (501.E) |
| `…-RELL-08_EMB_ENT` a `…-RELL-12_EMB_SAL` | Relleno (502.A) |
| `…-EMBO-14_EMB_ENT`, `…-EMBO-15_EMB_SAL` | Emboquillado de piedra (613.B) |
| `00-CORTE-01_ENC_ENT` a `00-CORTE-07_ENC_SAL` | Hatch de las 7 áreas de corte |
| `00-RELLENO-08_EMB_ENT` a `00-RELLENO-12_EMB_SAL`, `00-RELLENO-12_EMB_SAL_MURO` | Hatch de las áreas de relleno |
| `00-BINF`, `00-BSUP`, `00-MTR` | Fondo, techo y guías de corte. Con las áreas ya dibujadas, el fondo y el techo sobran: se superponen a sus bordes |
| `05-MCA-EXC-06_EMB_SAL`, `05-MCA-RELL-12_EMB_SAL`, `00-CORTE-06_EMB_SAL_MURO` | Poza y emboquillado de salida que van en muros |
| `00-EMBO-14_EMB_ENT`, `00-EMBO-15_EMB_SAL` | Hatch del emboquillado de piedra |
| `00-EMBO-SARD` | Trazo superior de cada emboquillado (sardineles) y su longitud. Se dibuja con filas `P` y `E`, etiqueta `MET-SAR14` o `MET-SAR15` |
| `05-MCA-EMBO-15_EMB_SAL`, `05-MCA-EMBO-16_PARED` y su hatch `00-EMBO-…_MURO` | Emboquillado escalonado de poza y sus paredes, en muros |
| `00-RELLENO` | Límite superior del relleno en aleros y cajas |
| `90-LONG` | Cota alineada con la longitud de la alcantarilla |
| `90-ELEM` | Códigos del elemento de entrada y de salida |
| `90-ETQ`, `90-CMET`, `95-OBS-ABIERTA` | Rótulos, cuadros y observaciones |
| `95-OBS-POSPUESTA` | Observaciones que se dejan para después y no cuentan en el estado |
| `95-EMET-CONF`, `95-EMET-REV`, `95-EMET-ERR` | Recuadros de estado |

Las capas nuevas no se imprimen. Si una capa ya existe, se respeta como está.

## Archivo de datos

Texto con `;`, una fila por elemento. Ejemplo en `plantilla_datos.txt`.

| Fila | Campos |
|---|---|
| `C` | alcantarilla; punto del título; primer vértice de `DATOS`; primer vértice y número de vértices del terreno; lo mismo de la subrasante |
| `P` | alcantarilla; capa; etiqueta; vértices `x,y` separados por espacio; ancho de línea (opcional) |
| `K` | alcantarilla; bloque; etiqueta; punto base; volteo (0 o 1); `T=x,y P=x,y R=x,y` medidos desde la base y sin voltear; vértices del límite superior; `1` si el bloque queda ajustado y sin explotar (opcional, para láminas de modelos) |
| `T` | alcantarilla; capa; punto; texto; etiqueta (opcional) |
| `A` | alcantarilla; capa; etiqueta; vértices del recinto cerrado; ancho de línea |
| `H` | alcantarilla; capa; etiqueta; etiqueta del recinto; patrón; escala; ángulo en grados. Va justo después de las filas `A` de su zona |
| `B` | alcantarilla; etiqueta; punto; `A04=22.72`; partida; ancho de excavación |
| `E` | alcantarilla; capa; punto; altura; texto de una línea; etiqueta (opcional) |
| `D` | alcantarilla; capa; etiqueta; inicio, fin y posición de la línea de cota; altura del texto; texto (`<>` es la medida) |
| `X` | alcantarilla; etiqueta que se reemplaza (`*` = todas las de esa alcantarilla); área actual de sus recintos, 0 si no hay que comprobarla. Solo en el archivo de cambios |
| `R` | alcantarilla; `ATENDER`: reemplaza la sección aunque su marca siga pendiente. Solo en el archivo de cambios |

En el archivo del metrado las etiquetas empiezan con `MET-` (`MET-A04`, `MET-ESTADO`, `MET-OBS`) y también va la fila `C` de cada sección. Ejemplo en `plantilla_metrado.txt`.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Sección distinta a los datos (tolerancia 0.002 m) | La omite y la informa |
| Ya hay objetos de la rutina | No dibuja de nuevo: primero `PMABORRA` |
| Falta el bloque del límite superior | Lo copia de otro dibujo abierto que lo tenga (`RELL-ALC-CAB-TMC`, `RELL-ALC-CAB-MC`, `RELL-ALC-CAJ`). Si ninguno lo tiene, dibuja la misma línea sin bloque |
| Bloque explotado | Los vértices se llevan a los del archivo de datos: el bloque tiene milímetros de diferencia con algunas secciones |
| Empalme con la subrasante | Va en `_Subrasante` como objeto nuevo, con etiqueta `EMPALME`. La subrasante original no se toca. `PMABORRA` desbloquea esa capa y las de los cierres solo mientras borra |
| Cierres de terreno, subrasante y encauzamiento | Van como filas `P` en la capa de la línea que completan (`*PMA:CAPAS-CIERRE*`), con etiqueta `CIERRE-TN`, `CIERRE-SR` o `CIERRE-EN`. El original no se toca. Las reglas están en la directiva, sección 3 |
| Relleno bajo la base del centro | Es parte de A10: va como otro recinto con la etiqueta `MET-A10` y el rótulo lleva la suma |
| Recinto editado a mano antes de `PMACAMBIA` | Si su área no es la que espera el archivo (0.02 m²), esa sección se omite completa y se informa |
| Recuadro cambiado a mano | Si su capa de estado no coincide con el rótulo principal, `PMACAMBIA` omite la sección |
| Marca de revisión (paleta `VMTSEC` de VinculosMetrado) | Pendiente: `PMACAMBIA` omite la sección, salvo con una fila `R`. Atendida: el recuadro y el rótulo principal se dibujan con el estado del usuario y el calculado se anota en la marca. Los estados por partida no cambian |
| Tamaño del rótulo | `*PMA:ESC-ROTULO*` en `CONFIGURACION`: 0.5 da texto de 0.125 m |
| Hatch de corte y de relleno | Va en capas `00-CORTE-…` y `00-RELLENO-…`, separadas de las `05-…`: así una suma de áreas por capa no cuenta dos veces. Es asociativo: si se edita la polilínea, el hatch la sigue |
| Corte y relleno en la misma zona | Las áreas se superponen. El hatch de relleno se gira respecto al de corte. `MTR-1-CORTE`, `MTR-2-RELLENO` y `MTR-3-EMBOQUILLADO` muestran uno solo |
| Fondo del centro | La línea de la cama en TMC y la base del cuerpo en marcos; en muros en voladizo se corta en su excavación y en suelo reforzado se omite el tramo |

## Datos en el DWG

XDATA `PMA` en cada objeto: número de alcantarilla y etiqueta (`FONDO`, `TECHO`, `GUIA`, `GUIA-H`, `SUP-E`, `SUP-S`, `EMPALME`, `CIERRE-TN`, `CIERRE-SR`, `CIERRE-EN`, `LIMITE`, `OBS`, `MET-A01`, `MET-H01`…, `MET-LONG`, `MET-ENT`, `MET-SAL`).

## Pruebas

- 2026-12-22, Civil 3D 2026: funciones probadas en una copia (AUDIT sin errores) y en un dibujo de 328 secciones: 30 capas y 3074 objetos, sin cambios en lo existente.
- 2026-12-22, v1.1: en un dibujo vacío, AUDIT sin errores. En el de 328 secciones: 7600 objetos, un solo `U` los quita todos y las 2906 áreas medidas coinciden con sus rótulos (diferencia máxima 0.011 m²).
- 2026-12-22, v1.2: en el mismo dibujo, 2004 hatch asociativos con la misma área que sus recintos y 2955 áreas iguales a sus rótulos (diferencia máxima 0.011 m²). Dibujar los 12 820 objetos tarda unos 20 s.
- 2026-12-22, v1.3: en el mismo dibujo, 12 038 objetos con 1857 guías, sin diferencias de área. También en un dibujo sin las capas de la rutina, con 9 secciones de ejemplo.
- 2026-12-22, v1.4: 11 900 objetos en el mismo dibujo, sin diferencias de área. Pulsar ESC durante el dibujo (unos 20 s) lo corta a medias: deshaga con `U` y repita.
- 2026-12-22, v1.5: en el mismo dibujo, 22 áreas nuevas en la zona 13 y 2947 áreas iguales a sus rótulos. Si los estados de capas ya existían, no incluyen la capa nueva: hay que volver a guardarlos.
- 2026-12-23, v1.6: en el mismo dibujo, 562 bloques ajustados y explotados, 124 empalmes y 13 773 objetos en 41 s. Las 2947 áreas coinciden con sus rótulos (diferencia máxima 0.009 m²) y los 1990 hatch con sus polilíneas.
- 2026-12-23, v1.7: borrado de 13 773 objetos en 1 s, con capas de cierre bloqueadas que vuelven a quedar bloqueadas, y dibujo de 14 361 en 59 s. Las 3041 áreas coinciden con sus rótulos (diferencia máxima 0.009 m²) y los 2084 hatch con sus polilíneas. Los objetos originales y el estado de las capas no cambian.
- 2026-12-23, v1.8: en el dibujo de criterios, 8 bloques ajustados sin explotar y 8 explotados, con el mismo límite de relleno. Los objetos del usuario no cambian.
- 2026-12-23, v1.9: 957 hatch de relleno nuevos en el dibujo de 328 secciones. Los 3041 hatch tienen la misma área que sus polilíneas. Los tres estados de capas se probaron con las capas nuevas.
- 2026-12-23, v2.0: en el dibujo de 328 secciones, cambio de 159 objetos por 1100 en 5 s. Las 3019 áreas coinciden con los datos, las 328 cotas con la longitud calculada (0.005 m) y no se omitió ninguna sección. En un dibujo vacío: la sección editada a mano se omite y un solo `U` deja todo como estaba.
- 2026-12-24, v2.1, AutoCAD 2027 por consola con una alcantarilla de ejemplo, sin filas `H` ni `D`: marca pendiente, fila `R`, marca atendida y recuadro cambiado a mano, con AUDIT sin errores.
- 2026-12-28, v2.2, Civil 3D 2026: en el dibujo de 328 secciones, cambio de 1742 objetos por 4083 y 10 capas del emboquillado nuevas, sin secciones omitidas. Las 3690 áreas coinciden con sus rótulos.
- 2026-12-28, v2.3, Civil 3D 2026: en el dibujo de 328 secciones, 655 trazos con su longitud, sin secciones omitidas ni diferencias de área.
- **Sin probar:** los comandos interactivos (`PMA`, `PMAMETRADO`, `PMACAMBIA`, `PMACONTROL`) y los que borran.

## Limitaciones

- Los estados de capas que ya existían no incluyen las capas nuevas de esta versión: vuelva a guardarlos.
- Al crear un estado de capas, `PMACAPAS` deja encendidas las capas de la rutina, aunque antes estuvieran apagadas.
- La rutina no genera el archivo de datos: hay que calcularlo fuera de AutoCAD.
- Usa los nombres de capa y bloque definidos en `CONFIGURACION`.

## Historial

- 2.3 (2026-12-28): capa `00-EMBO-SARD` para el trazo de los sardineles.
- 2.2 (2026-12-28): áreas 14 a 16 del emboquillado de piedra (613.B), con sus capas y el estado `MTR-3-EMBOQUILLADO`.
- 2.1 (2026-12-24): `PMACAMBIA` respeta las marcas de revisión y los recuadros cambiados a mano.
- 2.0 (2026-12-23): comando `PMACAMBIA`, cota de longitud (fila `D`, capa `90-LONG`) y códigos de entrada y salida (capa `90-ELEM`). El relleno bajo la base pasa a A10 y se quitan las capas de la zona 13.
- 1.9 (2026-12-23): capas `00-RELLENO-…` para el hatch de relleno y `95-OBS-POSPUESTA` para observaciones que no cuentan en el estado.
- 1.8 (2026-12-23): campo opcional en la fila `K` para dejar el bloque ajustado y sin explotar.
- 1.7 (2026-12-23): cierres de terreno, subrasante y encauzamiento, ancho de línea opcional en la fila `P` y desbloqueo de las tres capas al borrar.
- 1.6 (2026-12-23): fila `K` y bloques `RELL-ALC` para el límite superior del relleno, capa `00-RELLENO` y rótulos a la mitad de tamaño.
- 1.5 (2026-12-22): capa `…-RELL-13_BASE` para el relleno bajo la base del centro.
- 1.4 (2026-12-22): capas para la poza y el emboquillado de salida que van en muros.
- 1.3 (2026-12-22): guías de corte en `00-MTR` con etiqueta `GUIA`. El estado `MTR-2-RELLENO` también las oculta.
- 1.2 (2026-12-22): fila `H` y 7 capas `00-CORTE-…` para el hatch de las áreas de corte, y control de su área.
- 1.1 (2026-12-22): áreas cerradas, rótulos, recuadros de estado y control de áreas. Corrige `PMADIBUJA`, que en la 1.0 no dibujaba nada por un choque de nombres de variables dentro de `PMA:con-undo`.
- 1.0 (2026-12-22): primera versión.
