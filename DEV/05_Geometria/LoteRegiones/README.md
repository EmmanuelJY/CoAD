# LoteRegiones

Ejecuta cualquier comando LISP de selección por ventana sobre una serie de marcos (recuadros o polígonos cerrados en la capa no imprimible `LOTE_MARCOS`).

## Comandos

| Comando | Qué hace |
|---|---|
| `MARCOS` | Dibuja los marcos. |
| `LOTE` | Ejecuta un comando en cada marco. |

## Archivos

- `LoteRegiones1.2.lsp`: versión vigente.
- Versiones anteriores: [_versiones/LoteRegiones](../../_versiones/LoteRegiones).

## Relación con otras rutinas

Define `LOTE:ssget`, que usa [EXPLI](../../06_Exportar/EXPLI).

## Uso

`APPLOAD` → cargar el `.lsp` → escribir el comando.
