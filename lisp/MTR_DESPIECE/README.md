# MTR_DESPIECE

Despiece de volumen (concreto) y encofrado de estribos de puentes sobre la plantilla **MTR-PUENTES**. Sombrea cada elemento del estribo (zapata, pantalla, cajuela, parapeto, aleros…) con un color fijo en todas sus vistas y arma las tablas de metrado.

Las reglas de sombreado, colores y verificación están en [DIRECTIVAS_SOMBREADO_ESTRIBOS.md](DIRECTIVAS_SOMBREADO_ESTRIBOS.md).

## Archivos

| Archivo | Para qué sirve |
|---|---|
| `mtr.lsp` | Funciones base: inserta la plantilla MTR-PUENTES y copia vistas a los recuadros. |
| `ml.lsp` | Sombreado, caras y tablas de metrado. |
| `specs/spec_*.lsp` | Especificación de cada estribo o puente (posiciones, vistas, elementos). |
| `info.lsp`, `verify3.lsp`, `vischeck2.lsp` | Inspección y verificación (comparación original/copia por handle). |
| `run_b.ps1`, `plan.ps1`, `prep.ps1`, `mcp.ps1`, `qafmt.ps1` | Scripts que ejecutan el proceso a través del servidor [AutoCAD-MCP](../../plugins/AutoCAD-MCP). |

## Notas

- Trabaja siempre sobre copias `*_MTR.dwg`; nunca sobre el original.
- `mtr.lsp` apunta a la ruta de la plantilla MTR-PUENTES.dwg en el disco; ajústala si la plantilla está en otro lugar.
