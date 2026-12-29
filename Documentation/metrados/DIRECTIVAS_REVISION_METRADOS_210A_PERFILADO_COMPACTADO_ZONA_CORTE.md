# Directivas para metrar perfilado y compactado en zona de corte

Partida **210.A Perfilado y compactado en zona de corte (m²)**. Valen para metrados que salen de secciones transversales de un corredor.

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md`. Aquí van solo las reglas del perfilado. Documento vivo. Historial al final.

## 1. Regla general

- Se mide **la superficie de la subrasante que queda debajo del paquete de pavimento**: el plano que recibe la base o la subbase, sobre el que después va el pavimento asfáltico o rígido.
- En cada sección se mide la **longitud del trazo** (m) sobre la línea de subrasante, con su inclinación. No se usa la proyección horizontal.
- **Donde hay mejoramiento bajo la subrasante, se mide en su fondo**: el perfilado va en el nivel más bajo de la excavación (sección 2). Lo que sigue sobre la subrasante vale también para ese fondo.
- Solo cuenta la parte **en corte**: donde el terreno natural está más alto que la línea que se mide.
- **Área = longitud media de dos secciones seguidas × distancia entre ellas.**
- **Solo cuentan las secciones con carpeta asfáltica**: las que tienen, como mínimo, subrasante y rasante como polilíneas. Las demás no suman (secciones 4 y 6).
- No es el contorno completo de la explanación. Taludes, cunetas, banquetas y relleno quedan fuera.

## 2. Qué línea es la subrasante

### Primero, usar la polilínea que ya existe

El trazo no se dibuja desde cero: se **recorta de la polilínea que define la subrasante**.

| Orden | Línea que se recorta |
|---|---|
| 1 | La polilínea de subrasante de la sección. Se busca en todas las capas, también en las apagadas y congeladas. Suele ser el contorno inferior del par que trae cada sección en `O-SECC-OBJ-PROY`; el superior es la rasante |
| 2 | Si no existe, la polilínea inferior común a las secciones |
| 3 | Última opción: un contorno generado con el fondo de la capa más baja del pavimento. La sección queda en `REVISAR` |

Después se compara con el fondo de la capa más baja del pavimento (`O-CORR-OBJ-SUBBASE-LINEA`):

| Resultado | Qué se hace |
|---|---|
| Cubre todo el ancho del pavimento, al nivel del fondo de la subbase | Se usa |
| No cubre todo el ancho: faltan más de 0.10 m | `REVISAR`. **Se respeta la polilínea, no se alarga.** La parte que falta puede estar contada en otro plano: lo confirma el usuario |
| Pasa más de 0.05 m por encima del fondo de la subbase | `ERROR` |
| Queda más de 0.25 m por debajo de la subbase | `REVISAR` |
| La sección no tiene capas de pavimento | Se comprueba con el contorno superior y se deja una nota |
| El pavimento está dibujado con líneas sueltas, sin subrasante ni rasante como polilíneas | `REVISAR`. No suma hasta que el usuario lo confirme |

- Solo se recorta el contorno inferior. Un tramo del contorno superior no es perfilado, aunque sea casi horizontal.

### Qué parte de la polilínea se mide

La subrasante es el tramo casi horizontal de la **línea inferior** del corredor que tiene encima el paquete de pavimento. Se acepta si cumple las tres condiciones:

| Condición | Valor |
|---|---|
| Espesor de paquete encima (de la subrasante a la rasante) | De 0.30 a 1.30 m en al menos el 60 % del ancho. Desde 0.15 m si el tramo mide 2.50 m o más |
| Ancho mínimo del tramo | 1.00 m en la vía principal, 1.50 m en una plataforma lateral |
| Inclinación | Según la tabla siguiente |

**Margen de inclinación**

| Inclinación | Qué se hace |
|---|---|
| Hasta 15 % | Se mide. Cubre el bombeo y el peralte |
| Más de 15 % y hasta 25 % | Se mide solo si soporta el pavimento, y la sección queda en `REVISAR` |
| Más de 25 % | No se mide. Es cuneta o talud |

- Un extremo más inclinado, sin al menos 0.25 m de paquete encima, no es parte del trazo.
- **Apoyo de cuneta:** el extremo que sube o baja más de 15 % para recibir la cuneta no es perfilado, aunque tenga paquete encima. Se reconoce porque quiebra respecto a la plataforma, mide hasta 1.50 m y termina en el talud. El trazo acaba en el quiebre y queda una nota con los metros quitados.
- **Empalme sin paquete dibujado:** si la polilínea sigue donde no hay asfalto, base ni subbase dibujados, ese tramo empalma con una intersección y no se metra en estos planos. Se elimina y queda una nota con los metros quitados. Es una regla de este proyecto: en otro, primero se deja en `REVISAR` y se pregunta al usuario.
  - Es empalme cuando la rasante del tramo mide 1.10 m o más de ancho. Uno menor cuenta solo si está entre dos pavimentos, en una plataforma suelta, o si con otros de la misma sección suma 1.10 m.
  - Una plataforma aparte de la vía, sin paquete dibujado, también es empalme.
  - La franja que se repite en el corredor bajo la cuneta no es empalme.
  - Una sección sin ninguna capa de pavimento dibujada no entra en esta regla.
- Un quiebre en el eje no corta el trazo: los dos lados del bombeo son uno solo.
- **No cuentan:** cunetas y su fondo plano, veredas, banquetas de talud, separador central y fondo de excavación de muros o alcantarillas.
- Si el dibujo tiene un contorno de explanación de otro nivel, se usa el del proyecto (`O-SECC-OBJ-PROY`). El de metrado (`00-MTR-PERF`) se usa solo si falta el del proyecto.

### Mejoramiento bajo la subrasante

- El trazo baja al fondo del mejoramiento en el ancho que este ocupa. En el resto del ancho sigue en la subrasante. Los lados verticales no se miden.
- El fondo se recorta con el terreno y con los muros igual que la subrasante. Una sección con la subrasante en relleno puede tener el fondo del mejoramiento en corte.
- El recinto se reconoce por las líneas del corredor: su techo es el fondo del pavimento o la subrasante, y su área debe dar la rotulada como mejoramiento. Diferencia aceptada: 0.06 m² o 2 % (valor propuesto).
- **Corte por mejoramiento:** el área entre la subrasante y ese fondo, por debajo del terreno y fuera de la excavación de muros. El rótulo de corte de la sección suele llegar solo a la subrasante y no la incluye: se comprueba antes de sumarla. Se sombrea y se anota en el dibujo (sección 5). Se suma al corte de explanaciones, no a 210.A.
- Si la polilínea de subrasante pasa por debajo del fondo de la subbase, solo se cuenta lo que queda debajo de la polilínea, para no repetir corte.

## 3. Recortes

Se aplican en este orden:

| Orden | Zona | Qué se hace |
|---|---|---|
| 1 | Relleno: terreno igual o más bajo que la subrasante | Se quita. El corte va en el cruce exacto del terreno con la subrasante |
| 2 | Corte o relleno de un muro | Se quita el ancho que ocupa la excavación del muro a la altura de la subrasante, incluidos sus taludes |
| 3 | Segmentos aislados menores de 0.10 m | Se omiten, con una nota de los metros quitados |

- Una sección a media ladera deja solo el lado en corte. Si el terreno cruza varias veces, quedan varios trazos y se suman.
- La excavación del muro se reconoce por su base horizontal y sus lados inclinados, por un solo lado inclinado, o por la caja que baja del contorno de metrado.
- Los muros se buscan en todas las capas. Además de las líneas del corredor (`O-CORR-OBJ-GENERAL-LINEA`), puede haber muros dibujados a mano en `00_MU` y su excavación en `00_MU.EXC`.
- Un muro dibujado a mano que baja de la subrasante quita al menos su propio ancho.
- Si la excavación solo está en otra versión del dibujo, con la misma geometría, se recorta con ella y la sección queda en `REVISAR`.
- Si hay muro y no está dibujada su excavación, no se inventa un ancho: se mide sin recorte y queda en `REVISAR`.
- El perfilado del fondo del muro va en el metrado del muro.

## 4. Cálculo

**Área del tramo** = (L1 + L2) / 2 × distancia entre progresivas

**Ejemplo inventado:** L1 = 9.00 m, L2 = 7.00 m y 10 m entre secciones. Área = (9.00 + 7.00) / 2 × 10 = **80.00 m²**.

- Una sección toda en relleno vale 0.00 y entra en el promedio.
- Una sección en `ERROR` con trazo suma lo que mide su polilínea, como dato parcial, y su área se informa aparte.
- Una sección en `ERROR` sin trazo no vale cero: se salta y el promedio se hace entre las dos vecinas con medida.
- Una sección `NO APLICA` no vale cero: se salta. Se promedia entre sus vecinas solo si están a 20 m o menos, como en una sección de alcantarilla intercalada. En un tramo más largo sin pavimento no se suma área.
- El total se entrega con el desglose por estado.

## 5. Dibujo

Se trabaja siempre en una copia (`…_MTR.dwg`). El archivo original no se modifica.

Cuando la copia ya existe, **es el archivo de trabajo**: las correcciones se hacen directamente en ella y no se vuelve a generar desde el original. Una sección corregida a mano no se reemplaza: se vuelve a medir y se actualizan su marco y la hoja.

| Capa | Contenido |
|---|---|
| `02-PERF` | Trazo final de la partida, uno o varios por sección |
| `95-EMET-CONF`, `95-EMET-REV`, `95-EMET-ERR`, `95-EMET-NA` | Marco de estado y rótulo con progresiva, estado y longitud |
| `95-OBS-ABIERTA` | Motivo de cada `REVISAR` y `ERROR` |
| `90-ETQ` | Notas que no cambian el estado |
| `02-EXC-MEJ` | Sombreado del corte por mejoramiento. Deriva de `02-EXC`; todavía no está en la norma de capas |
| `90-ETQ-EXC-MEJ` | Texto y flecha con el área del sombreado |

- El trazo que ya traía el dibujo (`00-MTR-PERF` o parecido) se conserva en su capa, para comparar. No se suma con el nuevo.
- Una sola línea por tramo. Un trazo duplicado o superpuesto cuenta dos veces al medir por capa.

Lo dibuja la rutina `MetradoPerfilado` (`MPF` en el dibujo abierto, `MPFLOTE` en copias de varios archivos, `MPFCAMBIA` para reemplazar solo las secciones que cambiaron, `MPFCONTROL` para volver a medir, `MPFMEJ` para el corte por mejoramiento).

Los dibujos originales pueden no tener marco de sección (`LOTE_MARCOS`). En ese caso cada sección se ubica por su título, que lleva la progresiva.

### Dibujo de criterios

Los criterios se registran también en un DWG propio, con dos láminas:

- **Guía:** una sección real con lo que se mide y lo que no, el orden de las fuentes y los pasos.
- **Casos:** cada caso con su código (`P01`, `P02`…), la sección como llega y la sección resuelta, con su estado. Un caso nuevo se agrega al final, con el código siguiente.

| Casos | Tema |
|---|---|
| P01 a P04 | Corte completo, media ladera, varios trazos, relleno completo |
| P05, P06, P18, P19 | Muros: con excavación, sin ella, dibujado a mano, excavación tomada de otra versión |
| P07 | Segmento aislado menor de 0.10 m |
| P08 a P12 | Polilínea incompleta, alta, baja, polilínea inferior y contorno generado |
| P13, P14 | Sin carpeta asfáltica, y pavimento con líneas sueltas |
| P15 a P17 | Plataforma lateral, inclinación de 15 a 25 %, sin terreno |
| P20, P21 | Apoyo de cuneta, empalme sin paquete de pavimento |
| P22 | Mejoramiento bajo la subrasante |

El dibujo contiene secciones del proyecto: no se sube al repositorio.

## 6. Marcos de estado por sección

Se aplica la sección 3.6 de las directivas generales. El marco va por fuera del que ya tenga la sección.

| Condición | Estado |
|---|---|
| No tiene carpeta asfáltica: faltan la subrasante y la rasante | `NO APLICA` |
| Pavimento con líneas sueltas, sin esas polilíneas | `REVISAR`, sin sumar |
| La polilínea no completa la subrasante del pavimento | `REVISAR`: se respeta el trazo y lo confirma el usuario |
| La polilínea pasa por encima del fondo de la subbase | `ERROR` |
| Contorno generado (tercera opción de la sección 2) | `REVISAR` |
| La polilínea queda más de 0.25 m por debajo de la subbase | `REVISAR` |
| No se encuentra un tramo con paquete de pavimento | `ERROR` |
| No hay línea de terreno | `ERROR` |
| Inclinación mayor de 15 % en un tramo que soporta pavimento | `REVISAR` |
| Empalme sin paquete de pavimento dibujado | Se elimina, con nota. No cambia el estado |
| Rótulo de mejoramiento sin mejoramiento dibujado | `REVISAR`: se mide en la subrasante y no se suma su corte |
| Mejoramiento dibujado sin rótulo, o con un área distinta de la rotulada | `REVISAR`: se mide lo dibujado |
| Piezas del fondo del mejoramiento con más de 0.12 m de diferencia de nivel | `REVISAR` |
| Plataforma lateral con su paquete dibujado, o en una sección sin capas de pavimento | `REVISAR`: puede estar ya en el metrado de intersecciones |
| Muro a menos de 3 m del trazo, sin excavación dibujada | `REVISAR` |
| Excavación de muro tomada de otra versión del dibujo | `REVISAR` |
| Segmento menor de 0.10 m omitido | Nota, sin cambio de estado |
| La subrasante llega al borde de la ventana de dibujo | `REVISAR`: puede faltar ancho |
| El terreno no cubre todo el ancho de la subrasante | `REVISAR` |
| Dos líneas de terreno en la misma sección | `REVISAR` |
| Apoyo de cuneta quitado | Nota con los metros quitados, sin cambio de estado |
| Recorte por muro | Nota con los metros quitados, sin cambio de estado |
| Sección toda en relleno | Nota, sin cambio de estado |
| Rótulo de corte en 0.00 y subrasante en corte | Nota, sin cambio de estado: el dato por revisar es de la partida de corte |

## 7. Controles

1. La longitud medida en el dibujo es igual a la de la hoja (0.01 m).
2. Ninguna sección tiene trazos duplicados ni superpuestos.
3. Ningún trazo queda por encima del terreno.
4. Ningún trazo pasa por una cuneta, un talud o el separador central.
5. Todas las secciones tienen marco y estado.
6. La distancia entre secciones seguidas es la del corredor. Un salto mayor se informa.
7. La longitud no pasa del ancho de plataforma. Si es mucho mayor, el trazo es el contorno completo y no la subrasante.
8. Las plataformas laterales no están también en el metrado de intersecciones o accesos.
9. Ningún trazo mide menos de 0.10 m y todos están sobre la polilínea usada.
10. Si llega otra versión de los dibujos, se compara la geometría por capa antes de volver a medir, y el informe dice qué cambió.
11. El área de cada sombreado de `02-EXC-MEJ` es la de su texto y la de la hoja (0.02 m²), y no se repite en el rótulo de corte.

## 8. Pendiente de definir

- **Plataformas laterales:** si van en el corredor o en el metrado de intersecciones. Hoy se miden y quedan en `REVISAR`.
- **Tramos sobre puentes:** falta la lista de progresivas para descontarlos.
- **Muros sin excavación dibujada:** falta el ancho que se quita.
- **Ancho de 1.10 m para reconocer un empalme:** valor propuesto, por confirmar.
- **Subrasante plana bajo la cuneta:** en muchas secciones la polilínea sigue unos 0.85 m más allá del pavimento, bajo la cuneta, con la misma inclinación. Hoy se mide; falta confirmar si se quita.
- **Límite de 25 %, ancho de 1.50 m del apoyo de cuneta y tolerancias de la sección 2** (0.10, 0.05 y 0.25 m): valores propuestos, por confirmar.
- **Salto máximo de 20 m** para promediar sobre una sección sin medida: valor propuesto, por confirmar.

## Historial

- 2026-12-29: donde hay mejoramiento, el perfilado se mide en su fondo, el nivel más bajo de la excavación, y el corte bajo la subrasante se mide y se anota (secciones 1, 2, 5, 6 y 7). Por indicación del usuario. Las tolerancias son propuestas.
- 2026-12-24: el perfilado sin paquete de pavimento dibujado es un empalme con intersección y se elimina (secciones 2 y 6). Por indicación del usuario.
- 2026-12-24: el margen de inclinación sube de 10 a 15 % y el apoyo de cuneta no se mide (secciones 2 y 6). Por indicación del usuario.
- 2026-12-23: solo cuentan las secciones con carpeta asfáltica; orden de las tres fuentes de la línea; segmentos menores de 0.10 m omitidos; la polilínea incompleta pasa de `ERROR` a observación por confirmar; muros de cualquier capa; dibujo de criterios. Por indicación del usuario. Se agregan el estado `NO APLICA` y la ubicación de secciones por su título.
- 2026-12-23: el trazo se recorta de la polilínea de subrasante existente, buscada también en capas ocultas. Si no cubre todo el pavimento, la sección es `ERROR` (secciones 2, 4 y 6). Por indicación del usuario.
- 2026-12-23: la copia `_MTR` pasa a ser el archivo de trabajo (sección 5), por indicación del usuario.
- 2026-12-23: versión inicial. Regla principal, margen de inclinación, recortes por relleno y muros, y marcos de estado, por indicación del usuario. Los valores de espesor, ancho e inclinación salen de aplicarla a unas 6 700 secciones.
