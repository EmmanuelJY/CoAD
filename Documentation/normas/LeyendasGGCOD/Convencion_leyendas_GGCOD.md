# Convención de leyendas geológicas por tramo (LEYENDA + GGCOD)

Reglas comunes para los dibujos de perfiles con láminas por tramo. Las usa `LEYGG` ([DEV/02_Geologia/LeyendaGGCOD](../../DEV/02_Geologia/LeyendaGGCOD/README.md)) y deben respetarlas otras rutinas que lean o escriban leyendas.

## Layouts

- Nombre `TTT-CC` (o `PREFIJO-TTT-CC`): `TTT` = tramo (3 dígitos), `CC` = componente o lámina dentro del tramo (2 dígitos).
- `000-00` = **layout base**: no es una lámina; guarda la posición de referencia del recuadro LEYENDA y del resto del membrete.

## Bloque LEYENDA (recuadro)

- Nombre `LEYENDA`. Medidas externas **215 × 105** (unidades del bloque), con una franja de título de ~13 de alto.
- Punto de inserción: **esquina superior izquierda**.
- En el dibujo `…Perfiles-S1-1_LAM.dwg` va a escala **0.6** en `000-00`, capa `_NAY SUBRASANTE` (2026-12-08).

## Bloques GGCOD (fila de leyenda)

- Nombre `GGCOD-N` o `GGCOD-N-texto`: **N** = número de código (1, 2, 3…, sin límite); el texto posterior es libre y solo informativo (ej. `GGCOD-12-Q-al2`).
- **El número N identifica al bloque**: no debe haber dos bloques con el mismo N. Si conviven `GGCOD-1` y `GGCOD-1-Q-alfl`, LEYGG usa el que tiene texto.
- Caracteres no permitidos en nombres de bloque: el código se escribe en el nombre con `/` → `_` y `,` → `+` (ej. `Ks-bc/sr-tn,gd` → `GGCOD-9-Ks-bc_sr-tn+gd`). El código original, sin sustituir, va en el texto del bloque.
- Atributos: `COD-NAME` (nombre del estrato o depósito) y `COD-DESC` (descripción, MText). `Nose` = dato pendiente.
- Medidas 105 × 25, punto de inserción en la esquina superior izquierda (igual que LEYENDA). Contenido: cuadro de sombreado, código y atributos de descripción.
- Dentro del recuadro van en 2 columnas × 3 filas (6 por leyenda), con paso horizontal 105 y vertical 30.

## Tabla TRAMO | LEYENDA

| TRAMO | LEYENDA |
|---|---|
| 1 | 1,2,3,4 |
| 2 | 10,11,15 |

- Una fila por tramo; LEYENDA = números N separados por coma `,` (se aceptan rangos `3-6`); columna con formato Texto.
- El orden de la lista es el orden en la leyenda.
- Se recomienda guardarla en la carpeta del DWG con un nombre que contenga `LEYENDA` (ej. `LEYENDA_tramos.xlsx`).
- Relación con [`leyendas_geologia_codigos.csv`](../datos/leyendas_geologia_codigos.csv): ese archivo describe cada unidad (código, depósito, patrón de sombreado). Una futura mejora es enlazar N ↔ código para generar los GGCOD automáticamente.

## Catálogo creado en `…Perfiles-S1-1_LAM.dwg` (2026-12-09)

| N | Código | Bloque | Datos del CSV |
|---|---|---|---|
| 1 | `Q-alfl` | `GGCOD-1-Q-alfl` | no: hatch sólido y textos Nose |
| 2 | `Qh-fl` | `GGCOD-2-Qh-fl` | sí |
| 3 | `JsKi-a` | `GGCOD-3-JsKi-a` | no: hatch sólido y textos Nose |
| 4 | `Q-eoal` | `GGCOD-4-Q-eoal` | no: hatch sólido y textos Nose |
| 5 | `Q-eo` | `GGCOD-5-Q-eo` | sí |
| 6 | `Ki-mar` | `GGCOD-6-Ki-mar` | no: hatch sólido y textos Nose |
| 7 | `Q-eo1` | `GGCOD-7-Q-eo1` | no: hatch sólido y textos Nose |
| 8 | `Ks-bc/pt-gbdi` | `GGCOD-8-Ks-bc_pt-gbdi` | sí |
| 9 | `Ks-bc/sr-tn,gd` | `GGCOD-9-Ks-bc_sr-tn+gd` | sí |
| 10 | `Qh-al` | `GGCOD-10-Qh-al` | no: hatch sólido y textos Nose |
| 11 | `Q-fl` | `GGCOD-11-Q-fl` | no: hatch sólido y textos Nose |
| 12 | `K-bc/j-gd` | `GGCOD-12-K-bc_j-gd` | no: hatch sólido y textos Nose |
| 13 | `Kis-c` | `GGCOD-13-Kis-c` | no: hatch sólido y textos Nose |
| 14 | `Kis-chil` | `GGCOD-14-Kis-chil` | no: hatch sólido y textos Nose |
| 15 | `Qpl-al` | `GGCOD-15-Qpl-al` | no: hatch sólido y textos Nose |
| 16 | `Qpl-c` | `GGCOD-16-Qpl-c` | sí (Formación Cañete; el CSV tiene 2 filas Qpl-c) |
| 17 | `Qh-cl` | `GGCOD-17-Qh-cl` | no: hatch sólido y textos Nose |
| 18 | `Kis-qui` | `GGCOD-18-Kis-qui` | no: hatch sólido y textos Nose |
| 19 | `Ks-bc/sr-tn,di` | `GGCOD-19-Ks-bc_sr-tn+di` | nombre: Tonalita, diorita |
| 20 | `Q-al` | `GGCOD-20-Q-al` | no: hatch sólido y textos Nose |
| 21 | `Ks-bc/sr-tn,gd` | `GGCOD-21-Ks-bc_sr-tn+gd` | sí; nombre: Tonalita, granodiorita |
