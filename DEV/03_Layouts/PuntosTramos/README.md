# PuntosTramos

Lee la tabla de tramos (`TRAMO | INICIO | FINAL | DESCRIPTION`, Excel o CSV junto al DWG) y crea puntos COGO en las progresivas límite de cada viewport de cada lámina, sobre un alineamiento de Civil 3D o una polilínea del eje.

## Comandos

| Comando | Qué hace |
|---|---|
| `PCT` | Crea los puntos de todos los tramos. |

## Archivos

- `PuntosTramos.lsp`: versión vigente.

## Relación con otras rutinas

Sus puntos los usa [LayoutsTramo](../LayoutsTramo) (`LPT`).

## Uso

`APPLOAD` → cargar el `.lsp` → escribir el comando.
