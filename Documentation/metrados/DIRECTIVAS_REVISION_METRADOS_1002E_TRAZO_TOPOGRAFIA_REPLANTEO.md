# Directivas para revisión y actualización de metrados: 1002.E Trazo, Topografía y Replanteo de Puentes

Directiva específica de partida, complementaria a `DIRECTIVAS_GENERALES_METRADOS.md`. Todo lo que no se indique aquí se rige por la directiva general (paleta de 5 colores, respaldos con hash, edición vía Excel COM, regla de visibilidad en layouts y sombreado de estado en `RES` y cabecera `M. PTE`).

## 1. Definición de la partida

| Parámetro | Valor |
|---|---|
| **Código** | `1002.E` |
| **Nombre** | `TRAZO, TOPOGRAFIA Y REPLANTEO DE PUENTES` |
| **Unidad** | `m²` |
| **Alcance geométrico** | Área en planta que abarca íntegramente el puente: **estribos (zapatas), losas de aproximación y tablero**. |

## 2. Criterio 1 General (medición y cálculo)

La forma general de obtener el área de extensión en planta consiste en multiplicar la **longitud total de la trayectoria del eje del puente** (desde el ingreso hasta la salida, extendiéndose hasta el borde exterior de ambas losas de aproximación) por un **ancho equivalente** obtenido a partir de las zapatas de ambos estribos:

$$\text{Área} = L_{\text{trayectoria}} \times W_{\text{equivalente}}$$

donde:

$$W_{\text{equivalente}} = \frac{W_{\text{inicial}} + W_{\text{final}}}{2}$$

### 2.1 Longitud total de la trayectoria ($L_{\text{trayectoria}}$)

Se mide sobre el eje del puente desde el borde exterior de la losa de aproximación de ingreso (`Inicio de longitud`) hasta el borde exterior de la losa de aproximación de salida (`Fin de longitud`), siguiendo la trayectoria recta o curva del puente.

Orden de prioridad para obtener $L_{\text{trayectoria}}$ desde el plano DWG:

1. **Dato directo del plano (Paso 1 — Azul claro):** cota total longitudinal (o longitud de arco en puentes curvos) en planta (`L01`/`L02`) o en capa de sustentos de metrado (`00-MTR`) desde el borde exterior de la losa de aproximación izquierda hasta el borde exterior de la losa de aproximación derecha.
2. **Cálculo geométrico con lo disponible (Paso 2 — Naranja tenue):** cuando el plano no presenta una cota total directa, se calcula sumando la longitud del tablero más las dos losas de aproximación y sus juntas/apoyos:
   $$L_{\text{trayectoria}} = L_{\text{tablero}} + 2 \times L_{\text{losa aprox.}} + \Delta_{\text{juntas}}$$
   Para losas de aproximación típicas de `4.00 m` con juntas/transiciones de `0.05 m` por extremo:
   $$L_{\text{trayectoria}} = L_{\text{tablero}} + 8.10\text{ m}$$
   Si el puente presenta losas de aproximación de otra longitud acotada en las láminas de losa de aproximación (por ejemplo `4.85 m`), se usa el valor acotado en dichas láminas.
3. **Verificación:** contrastar siempre contra la luz entre ejes de estribos (`LUZ DEL PUENTE` en `L02`): $L_{\text{trayectoria}} > L_{\text{tablero}} > L_{\text{luz}}$.

### 2.2 Ancho equivalente ($W_{\text{equivalente}}$) según geometría en planta de las zapatas

El ancho se obtiene **por separado para cada zapata de cada estribo** (`Ancho inicial` en el estribo de ingreso y `Ancho final` en el estribo de salida) en función de su forma vista en planta (`L02`, `L03`/`L05`):

| Forma del puente / zapata en planta | Regla para medir `Ancho inicial` y `Ancho final` |
|---|---|
| **Recto o sesgado (esviajado)** | Distancia paralela entre los **lados cortos** de la zapata. Si los lados cortos no son paralelos, se toma la distancia desde el **punto medio de uno de los lados cortos hacia el otro lado corto**. |
| **Curvo** | Longitud del **lado largo de la zapata** del estribo, el cual se convierte en el "ancho" (`Ancho inicial` / `Ancho final`) del área a calcular. |

Una vez obtenidos ambos anchos:
- Si ambos estribos tienen la misma medida: $W_{\text{equivalente}} = W_{\text{inicial}} = W_{\text{final}}$.
- Si los estribos tienen distinta medida: se registra la fórmula `=AVERAGE(Ancho_inicial, Ancho_final)` en la celda de ancho del Excel.
- Prioridad de color: **Azul claro** si ambos valores provienen de cotas directas de las láminas de estribos (`L03`/`L05`) o planta (`L02`/`00-MTR`); **Naranja tenue** si alguno fue estimado por cálculo indirecto (Paso 2).

### 2.3 Aplicación según modo de control (`REV` / `ACT`) y detección de plantillas

Los valores obtenidos se llevan al metrado del Excel respetando el modo indicado para cada puente en `CONTROL_METRADOS.xlsx` (hoja `PUENTES`):

- **Modo `REV`:** se revisa el cálculo existente contra el criterio anterior; si coincide se confirma en **verde tenue**, y si existe una diferencia menor se documenta en comentario sin alterar el valor (o se marca según gravedad).
- **Modo `ACT`:**
  - Un valor fijo en `AREA CAD` copiado de otro puente (plantilla no verificada) se reemplaza pasando a formato explícito `LONGITUD` (`F`) × `ANCHO` (`G`), limpiando `AREA CAD` (`H`) y colocando `=F18*G18` en la columna de partida (`I`), manteniendo intacta la fila `TOTAL` (`SUM`).
  - Si la hoja ya contiene dimensiones propias del puente que cumplen el Criterio 1 General y coinciden con el plano, se confirma sin modificar valores y se sombrea en **verde tenue**.

## 3. Reglas de colores y sombreado

Se aplica la paleta estándar de 5 colores de `DIRECTIVAS_GENERALES_METRADOS.md`:

- **Sin color (celdas):** valor confirmado sin cambios.
- **Azul claro `RGB(221,235,247)`:** dimensión actualizada con cota directa del plano (`L02`, `L03`/`L05`, `00-MTR`).
- **Naranja tenue `RGB(252,228,214)`:** dimensión obtenida por cálculo geométrico (Paso 2, p. ej. $L_{\text{tablero}} + 8.10\text{ m}$) o discrepancia menor documentada en modo `REV`.
- **Amarillo `RGB(255,235,156)`:** dimensión sin información en el plano para calcular ni verificar.
- **Rojo tenue `RGB(255,199,206)`:** alerta crítica o contradicción grave.
- **Sombreado de partida (`RES` `A:E` y fila de código/nombre en `M. PTE`):** color del estado más crítico dentro del rango (`ROJO > AMARILLO > NARANJA > AZUL > VERDE`).

## 4. Verificaciones obligatorias antes de cerrar

1. Respaldo previo verificado por hash SHA-256 en `90_ARCHIVE\YYYY-MM-DD_<motivo>\` (`DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`).
2. Ediciones estrictamente dentro del rango de `1002.E` (fila de título hasta fila `TOTAL`), respetando `Respetar aprobados` (§1.5 de la directiva general) y el confinamiento en el recuadro `1002.E` de `_SUSTENTOS` (estilos `MTR-PUENTES.dwg` y vínculos MLINK `0.8.4` con `PorCriterio = false`, `Espacio = ""`).
3. Recálculo completo (`CalculateFullRebuild`), cero errores de fórmula (`#REF!`, `#NAME?`, `#VALUE!`) y enlace correcto con `RES. PTE`.
4. Actualización de `CHANGELOG.xlsx` (`CHANGES`, `FILES`, `PENDING`) y de `AVANCE` en `CONTROL_METRADOS.xlsx`.

## Historial

- **2027-01-02 (v1.2):** Armonización con `DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md` (`90_ARCHIVE\` + `CHANGELOG.xlsx`), modalidad MLINK `0.8.4`, `_SUSTENTOS` / `MTR-PUENTES.dwg` y `Respetar aprobados`.
- **2026-12-16 (v1.1):** Incorporación explícita del **Criterio 1 General** (trayectoria por el eje desde borde exterior de losa de aproximación de ingreso hasta borde exterior de salida; medición diferenciada de `Ancho inicial` y `Ancho final` en zapatas de estribos para puentes **rectos/sesgados** vs **curvos**).
- **2026-12-16 (v1.0):** Creación de la directiva específica para `1002.E TRAZO, TOPOGRAFIA Y REPLANTEO DE PUENTES (m²)`.
