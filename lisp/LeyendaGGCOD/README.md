# LeyendaGGCOD.lsp v1.3: leyenda geológica por tramo en cada layout

Comando: **`LEYGG`**

## Qué hace

Para cada layout de lámina (`001-01`, `001-02`, `002-01`…; también `PREFIJO-001-01`) coloca:

1. El bloque **`LEYENDA`** (recuadro de 215 × 105, punto de inserción en la esquina superior izquierda), en la **misma posición, escala, giro y capa** que el `LEYENDA` del layout base (`000-00` por defecto).
2. Dentro de él, los bloques **`GGCOD-N-XXXX`** que la tabla indica para el **tramo** de ese layout, en cuadrícula de 2 columnas.

El nombre del layout se lee así: `…TTT-CC` → `TTT` = tramo, `CC` = componente (lámina dentro del tramo). Todas las láminas de un tramo reciben la misma leyenda. El layout base no se modifica.

## Tabla TRAMO | LEYENDA

| TRAMO | LEYENDA |
|---|---|
| 1 | 1,2,3,4 |
| 2 | 10,11,15 |

- `LEYENDA` = números de bloque `GGCOD-N` separados por **coma** `,` (también se aceptan `;`, espacio y rangos `3-6`).
- Conviene dar formato **Texto** a la columna LEYENDA. Si Excel convierte la celda en número decimal (`1,2` → 1.2 con coma decimal) se recupera como 1 y 2; pero si la toma como miles (`1,100` → 1100) no se puede recuperar.
- El tramo puede escribirse `1`, `001` o `T-001`.
- Las columnas se reconocen por el encabezado (`TRAMO`, `LEYENDA`/`BLOQUE`/`COD`). Sin encabezado: columna A = tramo, B = leyenda.
- Formatos: **.xlsx / .xlsm** (se leen directo del archivo, **no hace falta Excel instalado**; se lee la primera hoja), **.xls** (necesita Excel), **.csv / .txt** (separador `;`, `,` o tabulación; si el separador del CSV es la coma, la lista de bloques queda repartida en varias columnas y se une sola) o **portapapeles** (copiar las celdas en Excel con Ctrl+C).
- Hay una plantilla en [`plantilla_LEYENDA_tramos.csv`](plantilla_LEYENDA_tramos.csv).

## Bloques GGCOD

- Nombre `GGCOD-N` o `GGCOD-N-texto`. Se busca **solo por el número N**; el texto posterior se ignora (`GGCOD-12-Q-al2` = bloque 12).
- El prefijo `GGCOD` se puede cambiar (Configurar > Bloques).
- Deben estar **definidos en el dibujo** (insertados al menos una vez o importados con DesignCenter).

## Uso

1. `APPLOAD` → `LeyendaGGCOD.lsp`.
2. `LEYGG`. Muestra la configuración actual: **Enter** para seguir o `C` para Configurar.
3. **Layout base** `<000-00>`: Enter o escribir otro nombre. Debe contener un bloque `LEYENDA`.
4. **Tabla**:
   - `Dialogo`: ventana para elegir el archivo (abre en la carpeta del dibujo o en la del último archivo usado).
   - `Carpeta`: usa la tabla de la **carpeta del DWG** cuyo nombre cumpla el patrón (`*LEYENDA*` por defecto). Si hay una sola, es la opción por defecto; si hay varias, se elige por número.
   - `Portapapeles`.
5. **Tramos a procesar**: Enter = todos, o `1,3,5-8`.
6. Se muestra el **plan** por tramo (layouts y bloques) y los **avisos**. Responder `Si` para insertar.
7. Todo el proceso se deshace con **un solo `U`**.

## Configuración (se guarda en el dibujo)

| Opción | Por defecto | Notas |
|---|---|---|
| Escala LEYENDA | `Base` (0) | 0 = la del LEYENDA del layout base |
| Escala GGCOD | `=LEYENDA` (0) | 0 = la misma del LEYENDA; independiente si se indica un valor |
| Columnas × filas | 2 × 3 | Filas = las que caben en el recuadro (capacidad 6) |
| Espaciado H / V | 105 / 30 | En unidades del bloque GGCOD (se multiplica por su escala) |
| Desfase 1er GGCOD | (2, −16) | Desde la esquina sup. izq. del LEYENDA, en unidades del LEYENDA (medido de la captura de referencia: 3 bajo la franja del título de 13; las 3 filas terminan a 101 de 105). **`Designar`**: con el layout base activo, clic donde va la esquina sup. izq. del primer GGCOD y se calcula solo |
| Llenado | Filas | `Filas`: 1 2 / 3 4 / 5 6 · `Columnas`: 1 4 / 2 5 / 3 6 |
| Orden | Tabla | `Tabla` (como en el Excel) o `Numerico` |
| Existentes | Reemplazar | Si el layout ya tiene LEYENDA/GGCOD: `Reemplazar` (borra los LEYENDA y GGCOD de ese layout y vuelve a colocar) u `Omitir` |
| Desborde | Continuar | Más bloques que la capacidad: `Continuar` (filas extra bajo el recuadro), `Reducir` (achica los GGCOD para que entren) o `Recortar` (solo los primeros) |
| Capa | la del LEYENDA base | |
| Patrón de tabla | `*LEYENDA*` | Para la opción Carpeta |

Posición de cada GGCOD: `LEYENDA + (OFX, OFY)·escLEY + (col·ESPH, −fila·ESPV)·escGG`, girado como el LEYENDA base.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Layout sin fila en la tabla | No se toca; se avisa |
| Tramo en la tabla sin layouts | Se avisa |
| Tramo con leyenda vacía | No se tocan sus layouts; se avisa |
| Número repetido en una leyenda | Se coloca una vez; se avisa |
| Tramo repetido en varias filas | Se unen sus listas; se avisa |
| `GGCOD-N` que no existe en el dibujo | Se omite (sin dejar hueco); se avisa |
| Dos bloques con el mismo N (`GGCOD-2-A` y `GGCOD-2-B`) | Se prefiere el que tiene texto (`GGCOD-1-Q-alfl` antes que `GGCOD-1`); entre varios con texto, el primero en orden alfabético; se avisa |
| Valores no numéricos en LEYENDA | Se ignoran; se avisa |
| Layouts con otro formato de nombre (`Layout1`, `000-00`) | Se ignoran |

## Pruebas (2026-12-08, Civil 3D 2026 por MCP)

En un dibujo de prueba (layouts `000-00`, `001-01`…`PP-006-01`, bloques `GGCOD-1` … `GGCOD-15-Qh-co`, LEYENDA a escala 0.6 como en el dibujo real):

- Lectura de la misma tabla por CSV, .xlsx sin Excel y Excel COM: resultados idénticos.
- Inserción: 7 layouts, 7 LEYENDA, 31 GGCOD en las posiciones esperadas; reemplazo de un LEYENDA previo; avisos de repetidos, faltantes, vacío, sin layouts y desborde.
- Opciones `Reducir`, `Columnas` y `Numerico`; un `U` revierte toda la inserción.
- En el dibujo real `…Perfiles-S1-1_LAM.dwg`, solo el plan (sin insertar): reconoce 241 layouts, el LEYENDA de `000-00` (escala 0.6, capa `_NAY SUBRASANTE`) y el bloque `GGCOD-1`.

No se pudo probar con el MCP el diálogo interactivo (prompts y ventana de archivo); la lógica que hay detrás sí está probada.
