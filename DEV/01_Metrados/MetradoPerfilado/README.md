# MetradoPerfilado v1.4: trazos y marcos de estado de la partida 210.A en secciones transversales

## Qué hace

Dibuja en cada sección el trazo de **perfilado y compactado en zona de corte** y un marco con su estado (`CONFORME`, `REVISAR`, `ERROR`, `NO APLICA`), a partir de un archivo de datos. Debajo del marco escribe la progresiva, la longitud, el motivo del estado y las notas. Las reglas están en la directiva [210.A](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_210A_PERFILADO_COMPACTADO_ZONA_CORTE.md).

La rutina **no calcula** el trazo: dibuja y vuelve a medir lo que trae el archivo de datos. No cambia ni borra lo que ya existe.

## Uso

**Un dibujo abierto**

1. `APPLOAD` → `MetradoPerfilado.lsp`.
2. `MPF` y elige el archivo `_PERF.txt` de ese dibujo.
3. La rutina dice cuántas secciones hay por estado y pide confirmación. Un solo `U` lo deshace.
4. `MPFCONTROL` vuelve a medir y lista las secciones que no coinciden con los datos.

**Varios dibujos**

1. Deja los archivos `<dibujo>_PERF.txt` en la carpeta de los DWG o en una subcarpeta.
2. `MPFLOTE` y elige uno de ellos.
3. Junto a los datos se guarda una copia `<dibujo>_MTR.dwg` de cada uno. El original no se modifica y una copia que ya existe no se toca.

**Corregir un `_MTR.dwg` ya dibujado**

1. Abre el dibujo, usa `MPFCAMBIA` y elige su archivo `_CAMBIOS.txt`.
2. Solo se reemplazan las secciones de ese archivo. Una sección editada a mano no se toca: se informa. Tampoco una con marca de revisión pendiente.

**Marcas de revisión**

Con la paleta `VMTSEC` de [VinculosMetrado](../VinculosMetrado/README.md) se cambia el estado de una sección y se deja un comentario. Ese estado manda: `MPFCAMBIA` dibuja la sección con él y anota en la marca el que dan los controles. También cuenta como editada a mano una sección cuyo recuadro está en una capa de estado distinta a la de su rótulo.

**Corte por mejoramiento**

Donde hay mejoramiento bajo la subrasante, el trazo de 210.A va por su fondo. `MPFMEJ` sombrea además el corte que queda entre la subrasante y ese fondo y anota su área con un texto y una flecha. Lee un archivo `_MEJ.txt` (ver más abajo) y al terminar compara el área de cada sombreado con los datos.

## Comandos

| Comando | Qué hace |
|---|---|
| `MPF` | Dibuja trazos y marcos en el dibujo activo |
| `MPFLOTE` | Lo mismo en una carpeta, sobre copias `_MTR.dwg`, sin abrirlas en pantalla |
| `MPFCAMBIA` | Reemplaza solo las secciones de un archivo de cambios |
| `MPFCONTROL` | Vuelve a medir y compara con los datos (0.01 m) |
| `MPFBORRA` | Borra solo lo creado por la rutina |
| `MPFMEJ` | Sombrea el corte por mejoramiento y anota su área |
| `MPFMEJBORRA` | Borra solo ese sombreado, sus flechas y sus textos |
| `MPFAYUDA` | Lista de comandos |

## Capas

| Capa | Contenido |
|---|---|
| `02-PERF` | Trazo de la partida |
| `95-EMET-CONF`, `95-EMET-REV`, `95-EMET-ERR`, `95-EMET-NA` | Marco y rótulo según el estado |
| `95-OBS-ABIERTA` | Motivo de `REVISAR` y `ERROR` |
| `90-ETQ` | Notas que no cambian el estado |
| `02-EXC-MEJ` | Sombreado del corte por mejoramiento. El área se mide sobre el sombreado: no lleva contorno, para no contarla dos veces |
| `90-ETQ-EXC-MEJ` | Flecha y texto con el área |

El rótulo mide 0.50 m y el motivo y la nota 0.40 m, uno debajo del otro. Se cambian en `*MPF:ALTO-ROTULO*` y `*MPF:ALTO*`.

Las capas nuevas no se imprimen. Si una capa ya existe, se respeta como está.

## Archivo de datos

Texto ASCII, una línea por sección, campos separados por `;`. El modelo está en `plantilla_datos.txt`.

| Campo | Contenido |
|---|---|
| 1 | `S` |
| 2 | Progresiva |
| 3 | Estado |
| 4 | Handle del marco de la sección (capa `LOTE_MARCOS`) o, si el dibujo no tiene marcos, del título de la sección (TEXT en `O-SECC-TXT-VISTA-TIT`) |
| 5 | Esquinas del marco: `xmin,ymin,xmax,ymax` |
| 6 | Longitud total (m) |
| 7 | Trazos: vértices `x,y` separados por espacio; varios trazos separados por `\|` |
| 8 | Motivos |
| 9 | Notas |
| 10 | Solo en `_CAMBIOS.txt`: longitud anterior (m). Si el dibujo mide otra cosa, la sección se editó a mano. Vacío = no se comprueba |
| 11 | Solo en `_CAMBIOS.txt`, opcional: `ATENDER` reemplaza la sección aunque su marca siga pendiente. La marca sigue pendiente hasta que el cambio pase al reporte |

Si el marco no existe o cambió de posición (0.002 m), la sección se omite y se informa. Con el título se comprueba que su texto sea la progresiva y que su punto de inserción esté entre `xmin` y `xmax` y a menos de 1 m de `ymax`.

`NO APLICA` es para secciones que no llevan la partida: no suman ni entran en el promedio del reporte.

### Archivo `_MEJ.txt`

Una línea por sección con corte por mejoramiento. El modelo está en `plantilla_datos_mej.txt`.

| Campo | Contenido |
|---|---|
| 1 | `M` |
| 2 | Progresiva |
| 3 | Handle del marco o del título, como en el archivo de datos |
| 4 | Esquinas del marco |
| 5 | Área total (m²) |
| 6 | Contornos cerrados: vértices `x,y` separados por espacio; varios contornos separados por `\|` |
| 7 | Punta de la flecha |
| 8 | Esquina superior del texto |
| 9 | `D` si el texto va a la derecha de la flecha, `I` si va a la izquierda |

## Notas

- Los valores que se pueden ajustar están en `CONFIGURACION`, al inicio del archivo.
- Los objetos creados llevan XDATA `MPF` con la progresiva. Así los reconocen `MPFCONTROL` y `MPFBORRA`. Los del corte por mejoramiento llevan `MCM`: `MPFCAMBIA` y `MPFBORRA` no los tocan.
- En archivos grandes AutoCAD queda ocupado mientras guarda cada copia.

## Probado

AutoCAD 2027 (2026-12-23): lectura, dibujo sobre copias, guardado, reemplazo de secciones y nueva medición. Los comandos interactivos (`MPF`, `MPFLOTE`, `MPFCAMBIA`, `MPFCONTROL`, `MPFBORRA`) no se han probado en pantalla.

Versión 1.2 (2026-12-24, AutoCAD 2027 por consola, dibujos de prueba, vía de `MPFLOTE`): marca pendiente y atendida, `ATENDER`, recuadro cambiado a mano, `NO APLICA`, secciones por título y AUDIT sin errores. También el campo 10 vacío y los dos decimales del rótulo.

Versión 1.4 (2026-12-29): sombreado, flecha y texto en 15 dibujos, 14 por consola en AutoCAD 2027 y uno abierto en AutoCAD 2026; áreas vueltas a medir y AUDIT sin errores en los de consola. `MPFMEJ` y `MPFMEJBORRA` no se han probado como comandos en pantalla.

## Historial

- 1.4 (2026-12-29): `MPFMEJ` dibuja el corte por mejoramiento bajo la subrasante, con su área.
- 1.3 (2026-12-28): textos más pequeños y apilados según su alto real, para que no se encimen.
- 1.2 (2026-12-24): `MPFCAMBIA` respeta las marcas de revisión y los recuadros cambiados a mano. Estado `NO APLICA` y secciones ubicadas por su título.
- 1.1 (2026-12-23): `MPFCAMBIA` reemplaza solo las secciones que cambiaron.
- 1.0 (2026-12-23): versión inicial.
