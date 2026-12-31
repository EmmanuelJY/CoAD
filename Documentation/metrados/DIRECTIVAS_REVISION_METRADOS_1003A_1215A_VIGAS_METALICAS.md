# Directivas para revisar metrados de vigas metálicas (1003.A, 1015.A, 1016.A y 1215.A) contra planos

Partidas del subtítulo **1003.01 VIGAS METÁLICAS**:

| Código | Partida | Unidad | Origen |
|---|---|---|---|
| 1003.A | Acero estructural ASTM A-709 G-50 | t | Se calcula |
| 1016.A | Transporte de estructura metálica a obra | t | Igual a 1003.A |
| 1015.A | Montaje y lanzamiento de estructura metálica | t | Igual a 1003.A |
| 1215.A | Pintura de estructura metálica (armadura) | m2 | Se calcula |

Documento vivo. Se redactó al revisar los puentes 01 y 03. Historial al final. Lo que no se dice aquí se rige por `DIRECTIVAS_GENERALES_METRADOS.md`.

## 1. Cuándo aplica

- Solo en puentes con vigas de acero. En la serie 1000 PUENTES son P01, P03, P04 y P08. Los puentes de vigas postensadas (P02 y otros) no llevan este subtítulo.
- Los planos que mandan son los de vigas metálicas del puente (en P01, `ES-T1-01-08` y `ES-T1-01-09`). La nota al pie de la planilla debe citar esos planos y no los de otro puente.

## 2. Criterio de metrado del peso (1003.A)

`Peso (t) = N° x ancho x largo x espesor x 7.85`

| Elemento | Criterio |
|---|---|
| Alas y alma | Plancha bruta. Largo del tramo más el volado que pasa el eje de apoyo (15.00 + 0.40). Una fila por cada cambio de ancho **o de espesor**, en el ala inferior y en la superior por separado |
| Transición de ancho del ala y recortes de 25 x 25 mm en rigidizadores | No se descuentan |
| Rigidizador en apoyos (RA) y en diafragmas (RD) | Alto completo entre alas. Dos planchas por posición |
| Rigidizador del alma (RW) | Alto acotado en su detalle, menor que el del RD (no llega al ala inferior). Dos planchas por posición |
| Cantidad de rigidizadores | Se cuentan en la elevación de la viga, por tramo. No se deducen de la separación |
| Diafragma, largo | De borde a borde de rigidizadores: `separación entre ejes - espesor del alma - 2 x ancho del rigidizador`. **No** la distancia entre ejes de vigas |
| Diafragma, alma | Alto total acotado menos las dos alas |
| Placas de empalme | `diafragmas x 2 extremos x caras dibujadas`. El número de caras se lee en la planta de conexión |
| Conectores (studs) | `filas dibujadas en el ala superior x conectores por fila x vigas`. Diámetro y largo de la nota del plano, no del símbolo dibujado |
| Peso del conector | Cuerpo más cabeza. El 7.85 se aplica **una sola vez** |
| Soldadura, pernos y desperdicio | No se suman. Van en el análisis de precios |
| Arriostres temporales de montaje | No se suman. Se avisa si el plano los dibuja |

Reglas de lectura:

- La cota y la nota escrita mandan sobre lo dibujado.
- Un espesor que el plano no acota se toma de lo dibujado, en naranja y con nota `Supuesto`.
- El cuadro de cálculo del proyectista, si está junto a la lámina, sirve para comprobar, no como fuente.
- La cabeza del conector no suele venir en el plano. Para Ø7/8" se usa 34.9 x 9.5 mm (medida estándar de AWS), en naranja.

## 3. Transporte y montaje (1016.A y 1015.A)

- Son iguales a 1003.A y se escriben como referencia a su total, nunca como número.
- Incluyen los conectores, porque se sueldan a la viga.

## 4. Criterio de metrado de la pintura (1215.A)

Se mide la superficie expuesta de las mismas planchas de la tabla de peso:

| Elemento | Caras |
|---|---|
| Ala, cara exterior | Ancho completo |
| Ala, cara interior | Ancho menos el espesor del alma |
| Ala, bordes | Dos por plancha, con el espesor de su tramo |
| Alma | Dos caras |
| Rigidizadores | Dos caras, sin bordes |
| Diafragma | Alas (exterior, interior y bordes) y alma en dos caras, con el mismo largo que en el peso |
| Placas de empalme | No suman: tapan casi la misma área que agregan |
| Conectores | No se pintan |
| Cara superior del ala superior | **Por decidir.** Queda en contacto con la losa. Hoy se cuenta, en naranja. Se recomienda excluirla |

## 5. Vínculos MLINK

- Un vínculo por dato directo del plano en la tabla de **peso**. La pintura toma sus medidas de esa tabla y no se vincula.
- Cotas en milímetros: `Medida=Propiedad`, `Propiedad=Medicion`, `Factor=0.001`. Largo con volado: se suman las dos cotas.
- Rigidizadores: `Medida=Conteo` sobre sus etiquetas (RA, RD, RW) en la elevación, si cada etiqueta vale por una unidad de la celda. Si la celda lleva además planchas o vigas, el vínculo es de referencia.
- Notas con varios datos (`PL 1000x200x12`, `3 Conectores tipo Stud @20 h=6" y Ø=7/8"`): `Referencia=true`, con el valor de cada celda.
- La planta de conexión (espesor de rigidizadores y caras de empalme) debe estar dentro del recuadro `MTR-FILA-*` de la partida. Si falta, se copia allí.
- Grupos de revisión obligatorios: `1003.A - Peso de vigas metálicas` y `1215.A - Pintura de vigas metálicas`. 1016.A y 1015.A no llevan grupo, porque solo repiten el total.

## 6. Errores frecuentes

| Error | Cómo se detecta |
|---|---|
| Densidad aplicada dos veces en conectores | Un conector de 7/8" x 6" pesa cerca de 0.5 kg. Si `peso / cantidad` da varios kg, está repetida |
| Largo del diafragma igual a la distancia entre ejes | Comparar con la separación entre vigas |
| Un solo espesor en el ala superior | Comparar las secciones de apoyo y de centro |
| Rigidizadores con el espesor del diafragma | Leer la nota `e=` de la planta de conexión |
| Placas de empalme en dos caras | Contar en la planta de conexión |
| `0.4-0.12` en vez de `0.4-0.012` | Espesores escritos en metros |
| Cantidades distintas en peso y pintura | Pintura = 2 x peso en rigidizadores |
| Tabla o nota copiada de otro puente | Comparar largos, cantidades y número de plano |

## 7. Comprobaciones al cerrar

1. 1016.A y 1015.A son iguales a 1003.A.
2. Los tramos suman el largo total de la viga con sus dos volados.
3. Rigidizadores de pintura = 2 x rigidizadores de peso.
4. Peso unitario del conector cerca de 0.5 kg para 7/8" x 6".
5. Relación pintura / peso. Referencia: P01 12.1 m2/t, P03 12.7 m2/t. Un valor muy distinto pide revisar.

## 8. Mejoras propuestas para la planilla

Son propuestas. No se han aplicado.

1. **Una sola tabla de geometría.** Cada plancha se escribe una vez (cantidad, ancho, largo, espesor) y de ella salen el peso y la pintura. Es la que más errores evita.
2. **Filas fijas:** apoyos y centro por separado, y RA, RD y RW por separado, aunque alguna quede en cero.
3. **Bloque de conectores** con filas, conectores por fila, vigas, diámetro, largo, cabeza y peso unitario en kg.
4. **Bloque de comprobación** bajo el TOTAL, con las cinco pruebas del punto 7.
5. **El mismo formato y las mismas columnas** en P01, P03, P04 y P08, para copiar fórmulas y comparar puentes.
6. **Número de plano como dato de la planilla**, no como texto copiado.

## Historial

- 2026-12-31: versión inicial, con la revisión de P01 y P03. 1003.A pasa de 226.29 a 223.98 t en P01 y de 87.08 a 79.50 t en P03. 1215.A pasa de 2,781.64 a 2,716.88 m2 en P01 y de 1,004.29 a 1,010.34 m2 en P03. Queda por decidir la pintura de la cara superior del ala.
- 2026-12-31: se agregan los grupos de revisión como paso obligatorio (§5).
