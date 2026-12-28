# Directivas para metrar corte y relleno en alcantarillas

Valen para alcantarillas tipo marco de concreto (MC) y de tubería metálica corrugada (TMC), con cabezal de aleros o caja receptora.

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md`. Aquí van solo las reglas de corte y relleno en alcantarillas. Documento vivo. Historial al final.

## 1. Regla general

- Las áreas se miden en **una sección longitudinal por el eje de la alcantarilla**, una por progresiva.
- **Volumen = área × ancho de excavación** de cada zona. No se usan áreas medias entre progresivas.
- **Corte:** del terreno natural hasta el fondo de la excavación, sin pasar por encima de la subrasante. Lo que está más arriba es de explanaciones.
- **Relleno:** desde la base de la estructura hasta la subrasante o el talud que baja a la estructura (sección 3), menos el volumen que ocupa la estructura.
- Las paredes de la zanja son verticales en el sentido del ancho. No se suma talud lateral.

## 2. Zonas y áreas

| Zona | Corte | Relleno | Partida del corte |
|---|---|---|---|
| Encauzamiento de entrada | 01 | – | 208.C |
| Emboquillado de entrada | 02 | 08 | 501.E |
| Alero o caja de entrada | 03 | 09 | 501.E |
| Centro (cuerpo o tubería) | 04 | 10 | 501.E |
| Alero o caja de salida | 05 | 11 | 501.E |
| Emboquillado de salida | 06 | 12 | 501.E |
| Encauzamiento de salida | 07 | – | 208.C |

El relleno va a 502.A. El encauzamiento no lleva relleno. La piedra del emboquillado (613.B) usa las áreas 14 a 16: ver `DIRECTIVAS_REVISION_METRADOS_613B_EMBOQUILLADO_ALCANTARILLAS.md`.

**Una zona puede tener varios recintos.** Todos llevan el mismo número y el área de la zona es la suma. Pasa cuando el terreno corta el fondo y parte el corte en dos, y en el centro cuando el terreno queda más abajo que el fondo: el relleno bajo la base es un segundo recinto de A10, no un área aparte.

## 3. Límites del corte

### Preparativo: cerrar las líneas en los extremos

Antes de medir se completan tres líneas en cada extremo de la sección, en este orden. Sin este paso quedan áreas sueltas, columnas sin hatch o zonas sin medir.

| Línea | Situación | Cierre |
|---|---|---|
| Terreno | Acaba antes que la estructura | Se prolonga su último tramo, con su pendiente, hasta el fin de la estructura o del encauzamiento (T1) |
| | Igual, pero salió por el tope de la ventana de dibujo | Horizontal en ese tope; el área es una medida mínima (T2) |
| | Solo el encauzamiento pasa del terreno | No se completa: vertical donde termina el terreno (T3) |
| Subrasante | Toca el terreno o termina encima | De ese punto hacia afuera manda el terreno (S1) |
| | Un talud de relleno termina bajo el terreno | Limita el corte solo hasta su último cruce con el terreno (S2) |
| | Un talud de corte no llega al terreno | Se prolonga con su pendiente (S3) |
| | Termina bajo el terreno y no es talud | Vertical hasta el terreno (S4) |
| Encauzamiento | No llega al terreno | Se prolonga su último tramo hasta el terreno o hasta donde este termina (E2) |
| | No existe y el terreno queda sobre el emboquillado | Horizontal desde el lomo del emboquillado; va en 208.C (E3) |

Tres situaciones no tienen regla. Se resuelven mirando la misma sección en el archivo guía:

| Caso | Situación | Cómo lo resuelve el archivo guía |
|---|---|---|
| G1 | La subrasante se corta antes del cabezal | Se prolonga con su pendiente hasta pasar el cabezal y ahí sube en vertical |
| G2 | El terreno salió por el tope de la ventana y solo pasa el encauzamiento | Unas veces sigue la pendiente del terreno y otras cierra con una vertical |
| G3 | El encauzamiento no nace en la esquina del emboquillado | Se vuelve a trazar desde esa esquina |

- La línea del talud de relleno sobre el alero limita el **relleno**, no el corte.
- Si una sección no entra en estas reglas, se mira su solución en el archivo guía del proyecto. Si se puede escribir como instrucción, pasa a ser regla. Si no, se guarda su estado inicial y su estado final en la lámina de casos.
- Los cierres se dibujan como objetos nuevos en la capa de la línea que completan. El plano original no se modifica.
- El terreno completado queda como nota en la sección, con el largo agregado.

### Límites por zona

| Zona | Límite superior | Límite inferior |
|---|---|---|
| Centro (04) | El más bajo entre terreno natural y subrasante | TMC: línea de la cama dibujada bajo el tubo. MC: base del cuerpo, sin desfase |
| Aleros y caja (03, 05) | El más bajo entre terreno natural y subrasante, con su talud de corte | Contorno inferior de la estructura con su uña, sin desfase |
| Emboquillados (02, 06) | Igual que los aleros | Fondo del emboquillado y de su uña |
| Encauzamientos (01, 07) | El más bajo entre terreno natural y subrasante | Línea de encauzamiento |

- **En corte:** el centro se mide solo de la subrasante hacia abajo.
- **En relleno:** el centro se mide solo del terreno hacia abajo. El relleno sí sube hasta la subrasante o el talud.
- En MC no se suma el solado de 0.10 m. En TMC tampoco se suma otro desfase: la cama ya está en el dibujo.

### Guías de corte

Son líneas verticales que separan un área de corte de la siguiente. Valen para el corte, no para el relleno.

| Elemento | Cómo se traza |
|---|---|
| Caja o alero (03, 05) | De cada **esquina inferior**, 0.50 m horizontales hacia afuera al nivel de esa esquina, y de ahí la vertical |
| Emboquillado (02, 06) | Vertical en su extremo exterior: al inicio en la entrada y al final en la salida |
| Centro sin alero | Vertical en el extremo del cuerpo o en el límite de excavación del muro |

- Toda guía baja **0.50 m por debajo** del fondo de excavación, para que se vea dónde corta.
- El tramo horizontal de 0.50 m se dibuja solo en el lado exterior del alero o de la caja, donde es el fondo del área. En el lado del centro no va: queda por encima del fondo general.
- En corte, los 0.50 m se restan del emboquillado (02, 06) y del centro (04). En relleno no: el límite entre el alero o la caja y el centro es la pared, no la guía (ver «Límite entre 09 u 11 y 10»).
- **Pieza inclinada:** se parte de la esquina inferior girada, no del borde más saliente del muro.
- El fondo del área sigue el contorno inferior de la pieza y el tramo horizontal de la guía. El área queda en **una sola figura, sin ranuras ni cavidades**. Solo se divide donde el terreno baja del fondo.
- **Cierre vertical:** si después del preparativo un área sigue sin cerrar en su inicio o en su final, se limita con una línea vertical. La sección no cambia de estado por eso; se anota.
- El mejoramiento bajo la estructura (207.B) se mide aparte, con su propia excavación en 501.E. No se incluye en 03, 04 ni 05.

### Límite superior del relleno en aleros y cajas

El relleno no llega a la corona de la pieza. Sube hasta el **punto F**, en la pared del lado de la vía, y de ahí sigue hasta la subrasante según los casos de abajo.

| Tramo | Alero (TMC o MC) | Caja |
|---|---|---|
| Sobre la pieza | Por la cara exterior hasta la mitad de su altura, y recto hasta F | Bajo la losa del canal hasta la cara exterior, sube por ella y sigue la línea del bloque hasta F |
| De F hacia la vía (09, 11 y 10) | Subrasante o talud, según el caso | Subrasante |

Cómo se une la subrasante con esa pared, en orden. Se aplica el primer caso que se cumpla:

| Orden | Caso | Cómo viene | Cómo se resuelve |
|---|---|---|---|
| 1 | L7 | La plataforma termina en un muro, o pasa muy por encima del alero | No se une. F va en la corona de la pared |
| 2 | L5 | Una cuneta de paredes verticales queda abierta contra la pared | Recta al nivel de la plataforma por encima de la cuneta, hasta la pared |
| 3 | L4 | Junto a la pared, la subrasante sube como talud de corte (más de 1:1) | La subida no cuenta. La plataforma se prolonga con su pendiente hasta la pared, si faltan menos de 0.45 m. Si la subida no llega a la pared y hay un talud dibujado, es L3 |
| 4 | L1 | La subrasante toca la pared | Se corta ahí. Si hay varios cortes, vale el primero viniendo de la vía |
| 4 | L2 | La subrasante toca la pared y además hay un talud dibujado | Manda la subrasante. El talud dibujado no se usa |
| 5 | L3 | La subrasante no toca la pared y hay un talud dibujado | Se deja la subrasante donde corta al talud y se baja por él. En marcos, el talud se prolonga a través del parapeto |
| 6 | L6 | No toca la pared y no hay talud dibujado | Talud **1.5H:1V** desde su punto más cercano |

- **L7:** hay muro si la subrasante baja a plomo más de 1.50 m junto a la pared, o si la plataforma queda más de 1.50 m por encima de la corona.
- **L5:** es cuneta si sus paredes son verticales, tiene fondo plano y entre 0.25 y 0.90 m de profundidad.
- **L6:** si la plataforma queda más alta que la corona, sigue a nivel y baja a 1.5H:1V hasta la corona.
- Una subrasante que solo roza la corona de la pared no la toca: se pasa a L3 o L6.
- Una cuneta cerrada antes de la pared se respeta: el relleno sigue su fondo.
- **Decisiones caso por caso.** Si el archivo guía se aparta de la regla, se sigue el archivo guía y se anota: baja por el talud aunque la subrasante toque la pared (L8), o cubre una cuneta cerrada (L9).
- Antes de comparar con un archivo guía, se mide si su subrasante está desfasada en altura en toda la sección. Ese desfase se descuenta.
- F no pasa la corona del alero ni queda por debajo de la corona del tubo o de la losa. Si sale de ese tramo, se lleva a su límite.
- Para empalmar se modifica el límite del relleno, no la subrasante del plano. El tramo que falta se dibuja con las propiedades de la subrasante.
- El corte no cambia: sigue hasta el menor entre terreno y subrasante.
- **Plataforma que termina en un muro, o muy por encima del alero:** también se coloca el bloque, con F en la corona de la pared. No hay empalme con la subrasante: detrás de la pared, el relleno va en el metrado del muro. Se deja como nota.

### Límite entre 09 u 11 y 10

La **pared del lado de la vía** separa el relleno del alero o de la caja del relleno del centro. En los bloques `RELL-ALC` es la polilínea de la capa 0: baja de F a la base de la pared y sigue hasta el borde de la base.

| Parte | Va en |
|---|---|
| De la pared hacia afuera | Alero o caja (09, 11) |
| De la pared a la guía de 0.50 m, por encima de la base | Centro (10) |
| Franja de la base que sobresale hacia la vía, hasta la guía de 0.50 m | Alero o caja (09, 11) |

- En TMC la franja de la base termina en el fondo de la cama. La cama no es relleno.
- En marcos, si la base del alero y la del cuerpo están al mismo nivel, no queda franja: la pared es todo el límite.
- La guía de 0.50 m sigue separando las áreas de **corte**.
- Donde la plataforma termina en un muro y el centro no llega a la pared, 09 u 11 termina igual en la pared. Lo que queda detrás no pasa a 10.

## 4. Anchos de excavación

| Zona | Ancho |
|---|---|
| Centro | Ancho exterior del cuerpo o diámetro + 2 × 0.45 m |
| Caja receptora | Ancho exterior + 2 × 0.45 m |
| Poza de salida y su emboquillado (muros) | Ancho del emboquillado escalonado + 2 × 0.20 m, para las dos piezas |
| Aleros inclinados | Promedio de los tres anchos en planta, con 0.45 m de sobreancho por lado |
| Aleros rectos | Ancho exterior + 2 × 0.45 m |
| Emboquillado TMC | Ancho del emboquillado + 2 × 0.20 m, igual en entrada y salida |
| Emboquillado MC | Ancho del emboquillado indicado en el plano. En salidas que terminan en un muro, sin aleros, el medido en la planta: es menor que el de su tipo |
| Encauzamiento | Ancho del emboquillado contiguo, sin sobreancho en TMC |

- **Corte y relleno usan el mismo ancho de excavación** en cada zona: b08 = b02, b09 = b03, b10 = b04, b11 = b05 y b12 = b06. Al relleno se le descuenta después lo que ocupa la estructura (sección 5).
- Estos sobreanchos son en transversal: **0.45 m por lado** en centro, cajas y aleros. El de 0.50 m de las guías (sección 3) es solo a lo largo del eje; no se usa en el ancho.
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
| Centro | A10 × ancho del centro − área exterior del cuerpo o tubo × tramo de cuerpo dentro del relleno del centro |
| Aleros o caja | Área en planta del espacio entre la estructura y el borde de excavación × altura promedio de relleno |
| Emboquillados | A08 y A12 × ancho del emboquillado; en caja se suma el relleno lateral |

- En los aleros **no** se multiplica A09 o A11 por el ancho: esas áreas incluyen la estructura.
- Con 0.45 m por lado, el relleno junto al alero o la caja es A09 o A11 × 0.90 m. En la franja de la base, hasta la guía, es el área por todo el ancho de la excavación. El límite superior es el de la sección 3.
- La parte entre la pared y la guía ya está en A10: se multiplica por el ancho del centro, y el cuerpo se descuenta en toda su longitud hasta la pared.
- A08 y A12 son el relleno bajo el emboquillado, donde el terreno queda más bajo que su base (criterio por confirmar).
- El relleno bajo la base va del terreno natural al fondo del centro (sección 3), termina en las guías y se suma a A10. Usa el mismo ancho y no lleva otro descuento del cuerpo. No entra en la zona de los aleros: ahí A09 y A11 ya bajan hasta su propio fondo, y contarlo de nuevo duplicaría volumen.
- El área exterior incluye las paredes de concreto, no solo la luz libre.
- Material de cantera (205.B) = 502.A, si todo el relleno viene de cantera.

### Longitud de la alcantarilla

Son dos medidas distintas y no se intercambian:

| Medida | Cómo se toma | Para qué |
|---|---|---|
| **Longitud** | Sobre la línea de fondo del tubo o marco (capa `DATOS`), con su pendiente, de pared a pared de los cabezales | Reporte y partidas por metro |
| **Cuerpo que se descuenta en el centro** | Solo el tramo de cuerpo que está dentro del relleno del centro: no cuenta lo que cubre un muro ni lo que queda sobre la subrasante o el límite del muro | Relleno del centro |

- La segunda es menor o igual que la primera. En una alcantarilla con suelo reforzado puede ser la cuarta parte.
- Si el tubo dibujado no llega a la pared, manda la línea de fondo, y se revisa cuando la diferencia pasa de 0.10 m.
- La longitud en la planta se usa para comparar (sección 8), no para el reporte.

**Ejemplo inventado, TMC de 1.22 m y 10 m de cuerpo dentro del relleno:** A10 = 15.00 m², ancho 2.12 m, área del tubo 1.17 m². Relleno del centro = 15.00 × 2.12 − 1.17 × 10 = **20.10 m³**.

## 6. Casos especiales

| Caso | Regla |
|---|---|
| Salida o entrada en muro (MCA, MCC, MSR, MG) | El corte y relleno del muro van en el metrado de muros. En la alcantarilla quedan el centro, hasta el límite de excavación del muro, y el emboquillado |
| Alcantarilla dentro de un muro de suelo reforzado | El tramo cubierto por el muro se omite en 04 y 10. Tampoco se descuenta el cuerpo en esa longitud |
| Poza al pie del muro y su emboquillado escalonado | Se metran juntos como **emboquillado** (06 y 12), con un total **aparte que va en muros**. No suman en 501.E ni 502.A de la alcantarilla. Sin guías de 0.50 m: solo la vertical en su extremo exterior. El encauzamiento sigue en la alcantarilla |
| Terreno más bajo que el fondo del centro | No hay corte en ese tramo. El vacío hasta el fondo es relleno del centro (se suma a A10), en 502.A |
| Muro que cubre parte del centro | Se descuenta el tubo solo en la longitud medida, no en la total |

Toda omisión lleva un comentario con el número del muro donde se metra.

### Elementos de entrada y salida

Cada extremo lleva el código del elemento que tiene dibujado:

| Código | Elemento | Cómo se reconoce en la sección |
|---|---|---|
| AR | Alero recto | En planta, el ancho no cambia del arranque a la punta. Sin ejemplo todavía |
| AI | Alero inclinado | En planta se abre del arranque hacia la punta. En sección, la corona baja hacia afuera |
| CR | Caja receptora | Dos paredes y losa, con el canal de la cuneta que llega a una de ellas |
| CI | Caja intermedia | Caja entre dos tramos de cuerpo. Sin ejemplo todavía |
| CT | Caja toma | Sin ejemplo todavía |
| MCA | Muro de concreto armado | Pantalla delgada con zapata. El cuerpo termina en la pantalla |
| CU | Muro de concreto ciclópeo | Sin ejemplo todavía |
| MSR | Muro de suelo reforzado | Bloque con líneas de geomalla a cada metro |
| PD | Poza disipadora | Al pie del muro, con emboquillado escalonado. Código agregado |
| NP | No presenta | El extremo no tiene ningún elemento |

- Si en un extremo hay dos elementos, van los dos códigos unidos con `+`: `MCA+PD`, `AI+MSR`.
- En la hoja de cálculo van en cuatro columnas: `Entrada` y `Salida` solo con los elementos propios de la alcantarilla (AR, AI, CR, CI, CT), y `MURO ENTRADA` y `MURO SALIDA` con el muro (MCA, CU, MSR). La poza va con su muro: `MCA+PD`. Si el cuerpo termina directo en el muro, la columna propia lleva `NP`. Sin muro, su columna queda vacía. En el dibujo el rótulo sigue con los códigos unidos.
- Entrada y salida salen del sentido del agua, no del lado del dibujo.
- La columna `SENTIDO` dice hacia dónde desciende la alcantarilla en la sección: `I-D` de izquierda a derecha, `D-I` de derecha a izquierda. Sale de la pendiente de la línea de fondo y se comprueba con el lado de los rótulos Ce y Cs. Si no coinciden, se revisa la sección.
- También se buscan muros dibujados sueltos, fuera de su bloque: no aparecen al leer solo los bloques.
- Un elemento que no está en la tabla recibe un código nuevo y un modelo en la lámina de inventario.

## 7. Dibujo

- Cada área es una polilínea cerrada en la capa de su zona. No se dejan otras líneas superpuestas a sus bordes (fondo, techo).
- Las guías van en `00-MTR`: 10 m de alto en aleros y cajas, 12 m en emboquillados, o menos si salen del recuadro de la sección.
- Cada una de las 7 áreas de corte lleva además un hatch en su capa `00-CORTE-…` (`00-CORTE-01_ENC_ENT` a `00-CORTE-07_ENC_SAL`). Las áreas de relleno llevan el suyo en `00-RELLENO-…` (`00-RELLENO-08_EMB_ENT` a `00-RELLENO-12_EMB_SAL`), girado respecto al de corte porque se superponen.
- El límite superior del relleno se dibuja en `00-RELLENO` con los bloques dinámicos `RELL-ALC-CAB-TMC`, `RELL-ALC-CAB-MC` y `RELL-ALC-CAJ`: se insertan en la base de la cara exterior, se ajustan (F, corona exterior y base de la pared) y se explotan.
- El contorno de cada área usa los vértices reales de la estructura y las guías. No se aceptan escalones ni quiebres que no estén en el dibujo.
- Los rótulos de área y partida van con texto de 0.125 m.
- Si el metrado cambia cuando ya está dibujado, se reemplaza solo lo que cambió. Una sección cuyo recinto se editó a mano no se toca: se informa y se revisa.
- La longitud va como cota alineada, paralela a la línea de fondo y debajo de la estructura, en `90-LONG`. El texto es la medida de la cota (`L = <> m`), no un número escrito a mano.
- El código de cada extremo va debajo de la cota, en `90-ELEM`, con las palabras Entrada o Salida.
- Los hatch de corte y de relleno se ven por separado con los estados de capas `MTR-1-CORTE`, `MTR-2-RELLENO` y `MTR-3-METRADO`.
- El hatch no va en la capa de la polilínea: una suma de áreas por capa contaría dos veces.

### Lámina de guía

El dibujo de criterios lleva una lámina de guía, para que quien mide no dependa de este documento. Tiene cinco partes:

1. Áreas de corte (01 a 07) sobre una sección real, con guías y hatch.
2. Áreas de relleno (08 a 12) sobre la misma sección, con polilínea y hatch.
3. Tabla por área: elemento, partida, límite superior, límite inferior y ancho.
4. Fórmulas de volumen por partida, con el cálculo numérico de esa sección.
5. Pasos para metrar una sección, hasta marcar su estado.

- La sección se elige con las 7 áreas de corte presentes y estado CONFORME. No lleva progresiva.
- Lo que está en la sección 9 se escribe en la tabla como "Por confirmar". Si cambia una regla de las secciones 2 a 6, se actualiza también la lámina.

## 8. Controles

1. Las doce áreas de la hoja coinciden con los rótulos de la sección.
2. A04 no pasa de la subrasante.
3. Ningún relleno del centro es negativo.
4. Los anchos de entrada y salida son iguales cuando la estructura es igual.
5. Una zona con corte y ancho cero tiene su comentario.
6. El volumen de la cama de 0.10 m (TMC) está en alguna partida.
7. Cada área de corte es una sola figura, salvo donde el terreno baja del fondo.
8. El área de cada hatch, de corte o de relleno, es igual a la de su polilínea.
9. Ningún volumen aparece a la vez en alcantarillas, muros y explanaciones.
10. La longitud del reporte es igual a la cota de la sección, y no es menor que el tramo de cuerpo que se descuenta.
11. Los dos extremos de cada sección tienen código.

Con muchas alcantarillas se usa el control por secciones con recuadros de estado de las directivas generales (sección 3.6), con estas reglas:

| Condición | Estado | Partida |
|---|---|---|
| No hay terreno en toda una zona de alero, caja o emboquillado | `ERROR` | 501.E, 502.A |
| Cuerpo dibujado incompleto: falta una cara de la losa o del muro | `ERROR` | 501.E, 502.A |
| La subrasante corta la estructura en la calzada (0.02 m) | `ERROR` (*) | 502.A |
| Terreno, subrasante o encauzamiento completados en el preparativo | Nota con el largo, sin cambio de estado | 208.C, 501.E |
| Área cerrada con línea vertical | Nota, sin cambio de estado | 208.C, 501.E |
| Muro sin su número | `REVISAR` (*) | 501.E, 502.A |
| Terreno bajo el fondo del centro: su relleno se suma a A10 | Nota, sin cambio de estado | 502.A |
| Plataforma que termina en un muro junto al alero | Nota, sin cambio de estado | 502.A |
| Largo del cuerpo distinto entre sección y planta (2.00 m) | `REVISAR` (*) | 501.E, 502.A |
| Alto del rótulo distinto al dibujado (0.05 m) | `REVISAR` (*) | 501.E, 502.A |
| Progresiva del membrete distinta a la de la sección (0.05 m) | `REVISAR` (*) | 501.E, 502.A |
| Cuerpo que no está en la planta: anchos según su tipo | `REVISAR` (*) | 501.E, 502.A |
| Alero en la planta y no en la sección | `REVISAR` | 501.E, 502.A |
| Salida sin alero, emboquillado ni poza | `REVISAR` | 501.E |
| Poza que no está en la planta: ancho igual al de las otras | `REVISAR` | 501.E, 502.A |
| Poza y su emboquillado pasados a muros | Nota con sus volúmenes, sin cambio de estado | 501.E |
| Volumen por metro del centro lejos del común de su tipo (3.5 desviaciones robustas) | Nota si lo explica la altura sobre la estructura o un terreno cercano al fondo. Si no, `REVISAR` | 501.E, 502.A |

(*) **Se puede posponer** cuando lo primero es emitir el reporte de metrado y el usuario lo indica. La observación pasa a la capa `95-OBS-POSPUESTA`, no cuenta en el estado y queda en una lista aparte de la hoja de cálculo. El volumen usa lo dibujado en la sección y el reporte, la progresiva del membrete. No se borra: se revisa después.

Antes de marcar que falta una línea de la estructura, se busca en las demás capas por su forma y ubicación: por ejemplo, las dos caras de la losa inferior del marco dibujadas en la capa del cabezal (`A01_CABE`) y no en la del cuerpo (`A02_CUER`). Si está, se mide con ella y no hay error.

Las cotas Ce y Cs del rótulo no se comparan con el dibujo: para el metrado manda la estructura dibujada.

### Lámina de casos

El dibujo de criterios lleva también una lámina con los casos de cierre: estado inicial, estado final y regla de cada uno. Los casos que se copian del archivo guía van marcados como `GUÍA`. Crece cada vez que aparece un caso nuevo.

Otra lámina muestra cómo se colocan los bloques `RELL-ALC` en aleros y cajas: puntos de la pieza (B, P, R y T), bloque ajustado sin explotar y límite explotado con su relleno. T es el punto F de la sección 3. Lleva un modelo por tipo de pieza y uno por cada forma de ubicar T.

Otra lámina muestra cómo llega la subrasante a la pared (L1 a L9), con el mismo extremo en tres estados: original, archivo guía y final. La hoja de cálculo lista el caso de cada extremo, con la altura en los tres estados.

Una lámina más reúne ejemplos de relleno con hatch, sin el corte: caja, aleros, marco, plataforma que termina en un muro, y terreno por debajo del fondo o del emboquillado.

La lámina de inventario muestra un modelo de cada elemento de entrada y salida, con su código, su cantidad y un ejemplo de la cota de longitud. Los códigos sin ejemplo quedan en la tabla hasta que aparezca uno.

## 9. Pendiente de definir

- Sobreancho de los emboquillados: hoy 0.20 m por lado en TMC y ninguno en MC. Falta confirmar si también pasan a 0.45 m.
- A08 y A12 como relleno bajo el emboquillado (sección 5).
- Muros sin número en el dibujo: falta la lista con sus progresivas, o decidir que quede como nota.
- Relleno bajo el fondo de los aleros cuando el terreno queda más abajo. Es poco volumen y no se cuenta.
- Ancho del centro en los extremos de los marcos, donde la base del cabezal es más ancha que la excavación. El sobreancho de 0.50 m lo cubre solo en parte.

## Historial

- 2026-12-28: el ancho de excavación es el mismo para corte y relleno, y en aleros y cajas se descuenta la estructura con su interior. Confirmado por el usuario.
- 2026-12-28: los muros de entrada y salida van en columnas propias, aparte de los elementos de la alcantarilla. Se agrega el sentido del descenso. Por indicación del usuario.
- 2026-12-28: en marcos con salida en un muro, el ancho del emboquillado se toma de la planta y no del tipo. Vale también para el encauzamiento contiguo.
- 2026-12-23: antes de marcar una línea faltante se busca en otras capas (sección 8). El usuario encontró así la losa inferior de una sección marcada con error.
- 2026-12-23: la falta del número de muro también se puede posponer (sección 8), por indicación del usuario.
- 2026-12-23: el relleno bajo la base deja de ser el área 13 y pasa a ser parte de A10. Códigos de entrada y salida (sección 6), con PD agregado. Se separan la longitud de la alcantarilla y el tramo que se descuenta en el centro (sección 5), y la longitud se acota en el dibujo. Por indicación del usuario.
- 2026-12-23: repaso completo contra lo aplicado en 328 secciones. Se agregan los casos G1 a G3, las medidas que separan L5, L6 y L7, cinco controles, los estados de capas y tres pendientes. Se corrige el límite superior del corte en aleros y cajas: el talud de relleno no lo limita.
- 2026-12-23: nueve casos de llegada de la subrasante a cajas y aleros (sección 3), sacados de comparar 571 extremos en el original, el archivo guía y el final. **Cambia el orden:** si la subrasante toca la pared, manda sobre el talud dibujado. Sale la regla de subir un talud desde la corona, porque el archivo guía no la usa.
- 2026-12-23: hatch también en las áreas de relleno, lámina de ejemplos de relleno y observaciones pospuestas (secciones 7 y 8), por indicación del usuario.
- 2026-12-23: donde la plataforma termina en un muro también va el bloque, con F en la corona de la pared, y el relleno del alero sube hasta esa línea. Antes llegaba solo al terreno natural. Por indicación del usuario.
- 2026-12-23: el usuario confirma que el relleno entre la pared y la guía, que pasó a A10, se multiplica por el ancho del centro, aunque su corte use el ancho del alero o la caja.
- 2026-12-23: el relleno del alero o la caja se separa del relleno del centro en la pared del lado de la vía (polilínea de la capa 0 del bloque), no en la guía. La franja de la base sigue en el alero o la caja (secciones 3 y 5). Por indicación del usuario, con dos secciones corregidas por él como referencia.
- 2026-12-23: preparativo de cierre de terreno, subrasante y encauzamiento (sección 3) y lámina de casos, a pedido del usuario. Reglas sacadas de comparar 328 secciones con un archivo guía resuelto a mano: el área de corte difiere en 0.1 %. El encauzamiento no pasa de la subrasante.
- 2026-12-23: límite superior del relleno en aleros y cajas con el punto F, el talud 1.5H:1V y los bloques `RELL-ALC` (secciones 3 y 7). Guías 0.50 m más abajo del fondo y sin tramo horizontal en el lado del centro. Contornos con los vértices reales y rótulos a la mitad. Todo por indicación del usuario.
- 2026-12-22: el relleno bajo la base del centro va en 502.A, por indicación del usuario. Se le da el área 13 y deja de ser observación.
- 2026-12-22: lámina de guía en el dibujo de criterios (sección 7): partición en áreas, partidas, fórmulas y pasos, a pedido del usuario.
- 2026-12-22: la poza de salida y su emboquillado pasan a emboquillado de muros, con total aparte, por indicación del usuario.
- 2026-12-22: el usuario confirma 0.45 m por lado en transversal; los 0.50 m valen solo a lo largo del eje.
- 2026-12-22: guías de corte (sección 3), área en una sola figura en piezas inclinadas y fondo de los marcos sin el desfase de 0.10 m, por indicación del usuario y según su dibujo de criterios.
- 2026-12-22: sobreancho de 0.50 m a lo largo en cajas, aleros y pozas, cierre con línea vertical y hatch de las 7 áreas de corte, por indicación del usuario. Pozas medidas en planta. Nueva sección 7 (dibujo); controles pasa a la 8 y pendientes a la 9.
- 2026-12-22: anchos medidos en los sólidos de la planta, estados por sección (sección 7) y lista de pendientes (sección 8), después de aplicarla a 328 alcantarillas.
- 2026-12-22: versión inicial, validada por el usuario. Deducida de un metrado de 336 alcantarillas y de sus secciones.
