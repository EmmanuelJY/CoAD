# MetradoPerfilado v1.0: trazos y marcos de estado de la partida 210.A en secciones transversales

## Qué hace

Dibuja en cada sección el trazo de **perfilado y compactado en zona de corte** y un marco con su estado (`CONFORME`, `REVISAR`, `ERROR`), a partir de un archivo de datos. Debajo del marco escribe la progresiva, la longitud, el motivo del estado y las notas. Las reglas están en la directiva [210.A](../../../Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_210A_PERFILADO_COMPACTADO_ZONA_CORTE.md).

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

## Comandos

| Comando | Qué hace |
|---|---|
| `MPF` | Dibuja trazos y marcos en el dibujo activo |
| `MPFLOTE` | Lo mismo en una carpeta, sobre copias `_MTR.dwg`, sin abrirlas en pantalla |
| `MPFCONTROL` | Vuelve a medir y compara con los datos (0.01 m) |
| `MPFBORRA` | Borra solo lo creado por la rutina |
| `MPFAYUDA` | Lista de comandos |

## Capas

| Capa | Contenido |
|---|---|
| `02-PERF` | Trazo de la partida |
| `95-EMET-CONF`, `95-EMET-REV`, `95-EMET-ERR` | Marco y rótulo según el estado |
| `95-OBS-ABIERTA` | Motivo de `REVISAR` y `ERROR` |
| `90-ETQ` | Notas que no cambian el estado |

Las capas nuevas no se imprimen. Si una capa ya existe, se respeta como está.

## Archivo de datos

Texto ASCII, una línea por sección, campos separados por `;`. El modelo está en `plantilla_datos.txt`.

| Campo | Contenido |
|---|---|
| 1 | `S` |
| 2 | Progresiva |
| 3 | Estado |
| 4 | Handle del marco de la sección (capa `LOTE_MARCOS`) |
| 5 | Esquinas del marco: `xmin,ymin,xmax,ymax` |
| 6 | Longitud total (m) |
| 7 | Trazos: vértices `x,y` separados por espacio; varios trazos separados por `\|` |
| 8 | Motivos |
| 9 | Notas |

Si el marco no existe o cambió de posición (0.002 m), la sección se omite y se informa.

## Notas

- Los valores que se pueden ajustar están en `CONFIGURACION`, al inicio del archivo.
- Los objetos creados llevan XDATA `MPF` con la progresiva. Así los reconocen `MPFCONTROL` y `MPFBORRA`.
- En archivos grandes AutoCAD queda ocupado mientras guarda cada copia.

## Probado

AutoCAD 2027 (2026-12-23): lectura, dibujo sobre copias, guardado y nueva medición. Los comandos interactivos (`MPF`, `MPFLOTE`, `MPFCONTROL`, `MPFBORRA`) no se han probado en pantalla.

## Historial

- 1.0 (2026-12-23): versión inicial.
