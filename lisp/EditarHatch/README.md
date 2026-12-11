# EditarHatch.lsp

Edición de sombreados (HATCH) en AutoCAD / Civil 3D con un solo comando y tres modos.

## Carga y comandos

`APPLOAD` → `EditarHatch.lsp`

| Comando | Qué hace |
|---|---|
| `EDH` | Menú `[Cortar/Unir/Separar]` (recuerda el último modo usado) |
| `EDHC` | Modo 1: cortar |
| `EDHU` | Modo 2: unir |
| `EDHS` | Modo 3: separar |

## Modos

**1. Cortar (`EDHC`)**
1. Seleccionar uno o varios hatch.
2. Elegir `Seleccionar` (polilínea, línea, arco, spline, círculo o elipse existente) o `Trazar` (se dibuja una polilínea en el momento, con osnap activo).
3. Cada trozo resultante queda como un hatch independiente con las propiedades del original.

- Polilínea **abierta**: se prolonga por la tangente de sus extremos hasta salir del hatch y lo parte en "un lado / otro lado". Si zigzaguea y deja varios trozos, cada trozo es un hatch.
- Polilínea **cerrada**: separa "dentro / fuera".
- La polilínea trazada a mano se borra al terminar (`*EDH:BORRAR-TRAZO*` = `nil` para conservarla). La seleccionada nunca se toca.
- Un hatch que la polilínea no corta se deja igual.

**2. Unir (`EDHU`)**
1. Seleccionar el hatch **principal**: sus propiedades prevalecen (patrón, escala, ángulo, origen, color, capa, tipo y grosor de línea, transparencia, color de fondo; también degradados).
2. Seleccionar los demás hatch.

Las zonas que se tocan o solapan se funden sin costuras internas; las que están separadas quedan como áreas del mismo hatch. Los huecos se conservan.

**3. Separar (`EDHS`)**
Seleccionar uno o varios hatch. Cada hatch formado por varias áreas aisladas se divide en un hatch por área, y cada área conserva sus huecos e islas. Los hatch de una sola área no se modifican.

## Comportamiento común

- Todo el comando es una sola operación de deshacer: `U` la revierte entera.
- El hatch original solo se borra si los nuevos se crean bien. Si algo falla, el original queda intacto y se informa en la línea de comandos.
- Los hatch nuevos **no son asociativos** y mantienen el orden de dibujo del original.
- Se ignoran los hatch en capas bloqueadas.
- Al cortar o unir se informa el área antes y después para control.

## Cómo funciona (resumen técnico)

- Contornos: `-HATCHEDIT` › *recreate Boundary* como polilíneas temporales (respaldo: lectura de los lazos DXF del hatch).
- Lazos → piezas por anidamiento (profundidad par = relleno, impar = hueco).
- Cortar/Unir: regiones temporales y operaciones booleanas (intersección, diferencia, unión). El resultado se explota y se vuelve a encadenar en lazos.
- Hatch nuevo con `vla-AddHatch` + `AppendOuterLoop`/`AppendInnerLoop` copiando las propiedades del hatch de origen.
- Los objetos temporales se borran siempre, también si hay error o se cancela con Esc.

## Limitaciones

- Hatch en el plano XY (SCU Universal o paralelo).
- Con una polilínea de corte abierta que termina dentro del hatch, el corte sigue en línea recta (por la tangente) hasta el borde.
- Si `-HATCHEDIT` no puede recrear el contorno, el respaldo DXF aproxima los arcos y elipses con 32 tramos y las splines con sus puntos de control.
- Se pierde la asociatividad con los contornos originales.
