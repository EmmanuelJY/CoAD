# LayoutPlotStyle v1.1: cambia la tabla de estilos de trazado de varios layouts

## Qué hace

Muestra la lista de layouts del dibujo con su tabla actual (CTB o STB), deja marcar todos o algunos y les aplica la tabla elegida (propone `monochrome`). Permite guardar perfiles para reusarlos en otros dibujos.

## Instalación

`APPLOAD` → `LayoutPlotStyle.lsp`, o agrégalo al *Conjunto de inicio*.

## Uso

1. Escribe `LPS`.
2. Marca los layouts (al abrir viene marcado el actual). `Buscar` filtra la lista y conserva lo marcado.
3. Elige la tabla de estilos o un perfil y pulsa **Aplicar**.
4. Revisa el plan en la línea de comandos y confirma. Un solo `U` deshace el cambio.

## Comandos

| Comando | Qué hace |
|---|---|
| `LPS` | Diálogo: elegir layouts, aplicar tabla, guardar y borrar perfiles. |
| `-LPS` | Lo mismo por línea de comandos: `Aplicar`, `Perfil`, `Guardar`, `Borrar`, `Listar`. |
| `LPSHELP` | Lista los comandos. |

En `-LPS`, los layouts se indican con `Enter` (todos), números (`1,3,5-8`) o nombres (`PL-*`, `!borrador`, `=A-01`).

## Perfiles

| Contenido | Cuándo se guarda |
|---|---|
| Tabla de estilos y "mostrar estilos en pantalla" | Siempre |
| Impresora y papel | Solo si se marca la casilla; se copian del primer layout marcado (en `-LPS`, del actual) |

Se guardan en `%APPDATA%\CoAD\LayoutPlotStyle\presets.txt`, así que sirven en cualquier dibujo del mismo PC. `last.txt`, en la misma carpeta, recuerda la última tabla aplicada.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Dibujo con estilos por color o por nombre | Lista solo `.ctb` o solo `.stb`, según `PSTYLEMODE`. |
| Espacio modelo | No se modifica. |
| Impresora o papel del perfil no disponibles | Aplica la tabla y avisa. |
| Tabla del perfil inexistente | El diálogo avisa; `-LPS` no modifica nada. |
| `FILEDIA` = 0 | `LPS` funciona por línea de comandos. |

## Datos en el DWG

Ninguno propio. Solo cambia la configuración de trazado de cada layout.

## Pruebas

El 2026-12-30 se cargó en **AutoCAD 2026** y se comprobó que define los comandos, lee los layouts y encuentra `monochrome.ctb`. No probado todavía: el diálogo, los perfiles, aplicar el cambio y deshacerlo, dibujos STB y AutoCAD 2027.

## Limitaciones

- Trabaja sobre el dibujo activo, no por lote sobre varios DWG.
- El perfil no guarda escala, giro ni área de trazado.

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-30 | Primera versión. |
| 1.1 | 2026-12-30 | Corrige `bad argument type: fixnump: nil` al abrir `LPS` después de haber aplicado una tabla. |
