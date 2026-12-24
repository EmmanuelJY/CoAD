# Directivas para el metrado de movimiento de tierras de muros

Valen para los **muros independientes de la vía**, medidos en secciones transversales: concreto armado, concreto ciclópeo o gravedad, suelo reforzado y gaviones. Cubren excavación, rellenos, material de cantera, excedente y transporte.

**Los muros de un puente se metran aparte** (defensas ribereñas, pases provisionales, aleros). Van en el libro y el resumen del puente. Pueden usar las reglas de cálculo de este documento, pero no comparten ficha, hoja, totales ni transporte con los muros de la vía. Un muro está en uno solo de los dos grupos.

Se rigen por `DIRECTIVAS_GENERALES_METRADOS.md` (tipo de proceso, modalidad, respaldos, visibilidad, colores y comentarios). Aquí van solo las reglas de tierras en muros. Documento vivo. Historial al final.

Los parámetros están en tres niveles:

| Nivel | Qué contiene | Dónde se define |
|---|---|---|
| **General** | Reglas de medición y cálculo que no cambian de un proyecto a otro | Sección 2 |
| **Particular del proyecto** | Códigos de partida, límites de pago, factores, canteras y DME | Ficha de la sección 3, una por proyecto |
| **Particular del muro** | Tipo, tramo, alturas, cimentación, material | Ficha de la sección 4, una fila por muro |

Si dos niveles se contradicen, manda el más específico, siempre que tenga una fuente (plano, especificación técnica o acuerdo escrito). **La ficha del proyecto con datos reales se guarda en la carpeta del proyecto, no en este repositorio, que es público.**

## 1. Alcance y partidas

Los códigos son los del catálogo de `NomCapas`. Se confirman con el resumen de cada proyecto, porque cambian entre versiones.

| Concepto | Partida | Und | Posición en que se mide |
|---|---|---|---|
| Excavación no clasificada para estructuras | 501.E | m³ | Banco (terreno sin remover) |
| Excavación clasificada: roca o material común, en seco o bajo agua | 501.A a 501.D | m³ | Banco |
| Relleno para estructuras | 502.A | m³ | Compactado |
| Relleno con material propio | 502.C | m³ | Compactado |
| Material de cantera para rellenos | 205.B | m³ | Compactado, igual al relleno que abastece |
| Transporte de material granular: 120 a 1000 m, y más de 1000 m | 700.A y 700.B | m³km | La que fije la ficha del proyecto |
| Transporte de excedente: 120 a 1000 m, y más de 1000 m | 700.C y 700.D | m³km | La que fije la ficha del proyecto |

**501.E y 501.A–D son excluyentes:** un mismo volumen se paga como no clasificado o como clasificado.

No son tierras, pero ocupan parte de la sección y **se descuentan del relleno** si tienen partida propia: concreto, solado, gaviones, filtro drenante (514.A), material impermeable (514.B), mejoramiento de suelos (207.B) y relleno de geoceldas (609.A).

## 2. Parámetros generales

| Parámetro | Valor |
|---|---|
| Método de volumen | Áreas medias entre secciones transversales (sección 6) |
| Dirección de la sección | Perpendicular al eje del muro, no al eje de la vía |
| Longitud | Medida sobre el eje del muro. Si se usan progresivas de la vía y el muro va en curva o en ángulo, se corrige |
| Separación máxima entre secciones | 10 m en tramo recto, 5 m en curva o en terreno irregular |
| Secciones obligatorias | Inicio y fin del muro, cada cambio de altura, tipo o cota de cimentación (a ambos lados del escalón), quiebres del terreno, y los bordes de un puente o alcantarilla |
| Qué manda al medir | Las cotas. Si la forma es irregular, el área del contorno cerrado, comprobada con las cotas |
| Terreno de partida | El topográfico. Si antes hay corte de explanaciones, la superficie que deja ese corte |
| Decimales | Áreas y volúmenes con 2; progresivas con 2. Se redondea el volumen de cada tramo |
| Tolerancia de control | 3 % en volumen por muro; 0.05 m en longitudes |
| Agrupación | Por muro y por lado (LD, LI), con subtotal por muro |

## 3. Parámetros particulares del proyecto (ficha)

Se llena antes de metrar. Los **obligatorios** no tienen valor por defecto: si faltan, se pregunta. En los demás se usa el valor por defecto y se marca como supuesto (naranja tenue).

| N° | Parámetro | Tipo | Valor por defecto |
|---|---|---|---|
| P1 | Códigos y nombres de partida vigentes | Obligatorio | — |
| P2 | Especificación técnica que manda, con su versión | Obligatorio | — |
| P3 | Excavación clasificada o no clasificada | Obligatorio | — |
| P4 | Límite de pago de la excavación: sobreancho desde el borde de la zapata | Obligatorio | El dibujado en la sección, si está acotado |
| P5 | Talud de excavación (H:V) por tipo de material | Obligatorio | El dibujado en la sección, si está acotado |
| P6 | Criterio de cierre en tramos donde un área es cero (sección 6.2) | Opcional | Áreas medias con la sección cero en su progresiva real |
| P7 | Uso del material excavado: qué parte sirve para 502.C | Obligatorio | — |
| P8 | Factor de compactación `Fc` = volumen compactado / volumen en banco | Opcional | 1.00 |
| P9 | Factor de esponjamiento `Fe` = volumen suelto / volumen en banco | Opcional | 1.00, es decir, no se aplica |
| P10 | Posición en que se paga el transporte | Obligatorio | — |
| P11 | Canteras: nombre, progresiva, acceso y uso | Obligatorio | — |
| P12 | DME: nombre, progresiva, acceso y capacidad | Obligatorio | — |
| P13 | Distancia libre de transporte | Opcional | 0.12 km |
| P14 | Relleno de geoceldas y filtros: dentro de 502.A o en su propia partida | Obligatorio si hay muros de suelo reforzado | — |
| P15 | Límite entre explanaciones (202, 205) y muro (501, 502) | Obligatorio | — |

`Fc` y `Fe` salen de un ensayo o del estudio de suelos. No se toman de una tabla genérica sin decirlo en un comentario.

## 4. Parámetros particulares de cada muro (ficha)

| Dato | Ejemplo |
|---|---|
| Código, tipo y lado | M-01, MSR, LD |
| Progresiva de inicio y de fin; longitud sobre el eje del muro | 0+100.00 a 0+145.00; 45.00 m |
| Altura en cada sección | 1.80 a 4.80 m |
| Cota de cimentación y escalones | 512.30; escalón en 0+120 |
| Base: ancho de zapata, o largo de refuerzo | 3.20 m |
| Material de cimentación y nivel freático | Grava limosa; sin agua |
| Elementos que se descuentan del relleno | Filtro 0.30 m, geocelda 1.90 m |
| Plano de planta, perfil y secciones | Lámina y revisión |
| Interferencias | Puente entre 0+130 y 0+138 |

## 5. Qué se mide en cada sección

### 5.1 Áreas

Cada sección se divide en contornos cerrados que **no se superponen**:

| Área | Contorno |
|---|---|
| `Ac` corte | Entre el terreno de partida, el fondo de excavación y los taludes, hasta el límite de pago (P4, P5) |
| `Ap` relleno propio | Zona indicada en el plano, por lo general delante del muro y sobre la zapata |
| `Ar` relleno estructural | Trasdós, desde el fondo o la zapata hasta la subrasante o el nivel que diga el plano |
| `Ad` descuentos | Concreto, solado, filtro, impermeable y geocelda, según P14 |

- El fondo de excavación incluye el solado y el mejoramiento de suelos.
- Lo que se excava de más por el proceso constructivo no se metra, salvo que la especificación lo pague.
- El corte que ya está en explanaciones no se repite en el muro (P15).
- Si la excavación es clasificada, `Ac` se divide por estrato y por nivel de agua.

### 5.2 Límites en la sección de la vía

- **Lado de la vía:** el talud de excavación se prolonga con su misma pendiente hasta el fondo del pavimento. El relleno sube hasta el fondo del mejoramiento del pavimento donde lo hay y, donde no lo hay, hasta la línea inferior del pavimento o de la vereda. El nivel del mejoramiento no se prolonga hasta el muro. El pavimento y su mejoramiento no entran en el relleno.
- **Pavimento por debajo del terreno natural:** el corte del muro llega solo hasta el fondo del pavimento o de su mejoramiento, porque lo que está encima ya se metra en explanaciones. El corte omitido se reporta en una columna informativa y no se suma. El relleno sigue la regla anterior, aunque pase por encima del terreno.
- **Bloque bajo el solado:** es mejoramiento de suelo (207.B). Se mide aparte, su excavación va en el corte y no se cuenta como relleno.
- **Lado opuesto a la vía:** la excavación y el relleno terminan en el terreno natural. El talud de acabado que aparece en ese lado es un rezago de la sección de la vía y **no se metra**.
- **Muros a ambos lados:** si sus líneas de excavación se cortan antes del pavimento, se recortan en la intersección y desde ahí sube una sola vertical hasta el fondo del pavimento. Esa vertical separa las áreas de los dos muros.
- **Lado del muro:** derecho o izquierdo, mirando hacia progresivas crecientes. Se anota en cada sección y en el reporte. Cada muro, lado y progresiva se cuenta una sola vez.
- Si la prolongación no llega al pavimento, la sección se marca para revisar.

**Color del recuadro de cada sección:** verde, completa; amarillo, con un supuesto o aviso; rojo, con muro y sin procesar; gris, sin muro.

### 5.3 Particularidades por tipo de muro

| Tipo | Capa | Excavación | Relleno |
|---|---|---|---|
| Concreto armado (MCA) | `05-MCA` | Zapata, solado y sobreancho a ambos lados. El dentellón se mide aparte | Trasdós sobre el talón, menos filtro e impermeable. Relleno propio sobre la punta |
| Concreto ciclópeo (MCC) y gravedad (MGR) | `05-MCC`, `05-MGR` | Base y sobreancho. Seguir la cara inclinada del muro | Trasdós, con el contorno real de la cara |
| Suelo reforzado (MSR) | `05-MSR` | Todo el largo del refuerzo, no solo la fachada | El bloque reforzado es relleno estructural. La geocelda de fachada se mide aparte y se suma o no según P14 |
| Gaviones | Según proyecto | Base, colchón antisocavante y sobreancho | Trasdós, sin el volumen de las cajas. La piedra se metra en su partida |

Si se aplica a una defensa ribereña de puente, se separa además la excavación bajo agua si es clasificada, y no se repite la limpieza de cauce (208.A).

## 6. Cálculo del volumen

### 6.1 Regla

`V = (A1 + A2) / 2 × L`, donde `L` es la distancia entre secciones sobre el eje del muro.

La primera sección de cada muro no genera volumen. **Nunca se promedia la última sección de un muro con la primera del siguiente**, ni las de los dos lados de un puente.

### 6.2 Tramos donde un área es cero

Hay tres fórmulas en uso y dan resultados distintos. Se elige una por proyecto (P6) y se aplica igual al corte y al relleno.

| Criterio | Fórmula | Cuándo corresponde |
|---|---|---|
| Áreas medias (por defecto) | `A/2 × L` | El área baja de forma lineal y se anula en la progresiva de la sección cero |
| Punto de paso a media distancia | `A/4 × L` | Se supone que el área se anula a la mitad del tramo |
| Pirámide | `A/3 × L` | El área se reduce en ancho y en alto a la vez |

Es mejor ubicar la progresiva donde el área se anula y poner ahí una sección, porque así no hace falta elegir.

### 6.3 Muro que empieza o termina en cara vertical

El área de la sección extrema no es cero. Se pone una sección en el extremo con su área real. Si la excavación sigue más allá del muro por el talud, se agrega una sección cero en el punto donde termina.

### 6.4 Curvas

Si el centro de gravedad del área está a una distancia `e` del eje de medición y el radio es `R`, la longitud corregida es `L × (1 ± e/R)`: más si está hacia fuera de la curva, menos si está hacia dentro. Se aplica cuando `e/R` pasa de 3 %.

## 7. Balance de materiales

Con los volúmenes de corte `Vc` (banco), relleno propio `Vp` y relleno estructural `Vr` (ambos compactados):

| Resultado | Fórmula |
|---|---|
| Material propio usado, en banco | `Vp / Fc` |
| **Excedente a eliminar, en banco** | `Vexc = Vc − Vp / Fc` |
| Excedente suelto | `Vexc × Fe` |
| **Material de cantera** | `Vcant = Vr`, si todo el relleno estructural viene de cantera |

- Si `Vp / Fc` es mayor que la parte aprovechable de `Vc` (P7), falta material propio: la diferencia pasa a cantera.
- El excedente de los muros entra en la hoja de transporte de excedente. Si esa hoja suma varias estructuras, se comprueba que la fila de muros no esté vacía.
- `Fe` no se aplica dos veces. Si el precio unitario del transporte ya lo incluye, el metrado va sin él (P9, P10).

## 8. Transporte

`D` es la distancia en km entre el centro de gravedad del muro y la cantera o el DME, más el acceso: `D = |Prog. del muro − Prog. del destino| / 1000 + acceso`. Con la distancia libre de 0.12 km:

| Distancia | 700.A o 700.C | 700.B o 700.D |
|---|---|---|
| `D ≤ 0.12` | 0 | 0 |
| `0.12 < D ≤ 1` | `V × (D − 0.12)` | 0 |
| `D > 1` | `V × 0.88` | `V × (D − 1)` |

- El 0.88 es `1 − 0.12`. Si cambia P13, cambia también este número.
- La progresiva del muro y las de canteras y DME deben ser **de la misma ruta**. Si no lo son, se mide la distancia real por el camino.
- Se usa la cantera o el DME más cercano que sirva y que tenga capacidad. Si se elige otro, se escribe el motivo.
- Si el material pasa por una planta, se metran los dos recorridos: cantera a planta y planta a obra.
- Una distancia sumada a mano en la fórmula lleva un comentario que la explique.

## 9. Forma de la hoja de Excel

Una fila por sección, en este orden:

| N° muro | Tipo | Lado | Progresiva | Longitud | Altura | Ac | Ap | Ar | Ad | V corte | V propio | V estructural |
|---|---|---|---|---|---|---|---|---|---|---|---|---|

- Se escriben a mano solo la progresiva, la altura y las áreas. Lo demás es fórmula.
- `Ad` es informativa cuando `Ar` ya se midió neta. Si `Ar` se midió bruta, el volumen usa `Ar − Ad`. El encabezado dice cuál es el caso.
- El volumen va en la fila de la sección final de cada tramo.
- El resumen enlaza con los totales de esta hoja. 205.B enlaza con 502.A, y el excedente con la sección 7.
- La ficha del proyecto va en una hoja propia, y las fórmulas toman de ahí `Fc`, `Fe`, el criterio de cierre y la distancia libre.
- Todo reporte identifica cada fila con su **corredor** y su **número de muro** dentro del corredor, leídos del rótulo del dibujo (por ejemplo `EJE_MU01 CORR-01`: corredor CORR-01, muro MU01). El número de muro se repite entre corredores, así que siempre van los dos datos.

## 10. Trabajo en el DWG

- Los contornos son polilíneas cerradas o hatch, uno por área, en las capas de `NomCapas`: `<muro>-EXC`, `<muro>-RELL` y `<muro>-RPRO` (por ejemplo `05-MSR-EXC`).
- Cada sección lleva su progresiva y su lado como texto dentro del recuadro.
- La escala de la vista se comprueba con una cota antes de medir áreas. Si la sección tiene escala vertical distinta de la horizontal, el área se divide entre la exageración.
- En modalidad Complementos VM se vincula cada celda de área a su contorno, y la progresiva a su texto.

## 11. Controles antes de entregar

1. La suma de longitudes de cada muro es igual a su longitud en planta. Las hojas de tierras, geomalla, geocelda y concreto usan las mismas progresivas.
2. En ninguna sección se superponen las áreas, y corte, propio y estructural están en su columna. Un valor muy distinto al de las secciones vecinas se revisa contra el plano.
3. `Vp / Fc` no supera la parte aprovechable de `Vc`.
4. `205.B = 502.A` si todo el relleno estructural es de cantera.
5. El excedente de los muros está en el transporte y no incluye el material reutilizado.
6. El criterio de cierre es el mismo en corte y en relleno, y en todos los muros.
7. El muro no es copia de otro: áreas y progresivas iguales en dos estructuras distintas se marcan en rojo.
8. No hay vínculos rotos (`#REF!`) ni citas de planos de otra estructura.
9. La relación volumen / longitud es coherente entre muros del mismo tipo y altura.
10. Si existe un modelo de superficies, el corte coincide dentro de la tolerancia.
11. El número y las progresivas de cada muro en las secciones coinciden con las notas de inicio y fin de la planta. Un número repetido o una sección repetida se corrige en el plano antes de cubicar.
12. Toda sección con muro tiene etiqueta de tipo y altura. Las que no la tienen se listan como pendientes; no se dejan en cero.
13. Una sección que el proceso no pudo medir se revisa en imagen antes de pedir un cambio de plano: puede ser una limitación del proceso, como un talud de pocos centímetros.

## 12. Ejemplo de comprobación

Datos inventados. Muro con cuatro secciones y criterio de áreas medias:

| Progresiva | L | Ac | Ap | Ar | V corte | V propio | V estructural |
|---|---|---|---|---|---|---|---|
| 0+000 | — | 0 | 0 | 0 | — | — | — |
| 0+005 | 5 | 12.00 | 2.00 | 8.00 | 30.00 | 5.00 | 20.00 |
| 0+015 | 10 | 16.00 | 2.50 | 11.00 | 140.00 | 22.50 | 95.00 |
| 0+020 | 5 | 0 | 0 | 0 | 40.00 | 6.25 | 27.50 |
| **Total** | **20** | | | | **210.00** | **33.75** | **142.50** |

Con `Fc = 0.90`, `Fe = 1.00`, DME a 3.5 km y cantera a 12 km:

- Excedente: `210.00 − 33.75 / 0.90 = 172.50 m³`.
- 205.B: `142.50 m³`.
- 700.C: `172.50 × 0.88 = 151.80 m³km`. 700.D: `172.50 × 2.5 = 431.25 m³km`.
- 700.A: `142.50 × 0.88 = 125.40 m³km`. 700.B: `142.50 × 11 = 1567.50 m³km`.

## Historial

- 2026-12-22: versión inicial. Parámetros en tres niveles (general, proyecto y muro), reglas por tipo de muro, criterios de cierre, balance, transporte y controles. Los límites de pago (P4) y la posición de pago del transporte (P10) quedan como datos obligatorios de cada proyecto, porque aún no se contrastaron con el texto de medición de la EG-2013.
- 2026-12-21: se separan los muros de la vía de los muros de puentes.
- 2026-12-21: límites de excavación y relleno en la sección de la vía, muros a ambos lados y colores de control.
- 2026-12-22: controles 11 y 12 (numeración contra la planta y secciones sin etiqueta).
- 2026-12-22: límite superior del relleno por tramos, pavimento bajo el terreno y mejoramiento bajo el solado.
- 2026-12-22: se omite del muro el corte por encima del fondo del pavimento, porque está en explanaciones.
- 2026-12-22: los reportes llevan corredor y número de muro.
