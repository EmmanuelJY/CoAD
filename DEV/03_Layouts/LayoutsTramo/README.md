# LayoutsTramo

Genera las láminas de perfil de un tramo usando como guía los puntos COGO creados con `PCT`: duplica el layout base, alinea cada viewport con su punto (escala 1:1000), elimina los VP2 sin puntos y bloquea los viewports.

## Comandos

| Comando | Qué hace |
|---|---|
| `LPT` | Genera las láminas del tramo. |

## Archivos

- `LayoutsTramo.lsp`: versión vigente.

## Relación con otras rutinas

Depende de los puntos COGO de [PuntosTramos](../PuntosTramos).

## Uso

`APPLOAD` → cargar el `.lsp` → escribir el comando.
