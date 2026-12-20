# Mejoras y correcciones pendientes — VinculosMetradoExcel (`VMX`) y núcleo `VMT`

Registro vivo de fallos detectados en uso real y mejoras priorizadas para la siguiente iteración (objetivo original **`VMX 0.4.1`**, implementado en **`VMX 0.4.2`** / núcleo compartido en `DEV/01_Metrados/VinculosMetrado/src/Nucleo`).

Diseñado para que cualquier sesión futura pueda tomar uno o varios ítems directamente, implementarlos, compilar (`Compilar.ps1`) y verificarlos sin depender del historial previo.

## Estado (VMX 0.4.2, 2026-12-19)

| ID | Estado | Qué se hizo |
|---|---|---|
| `VMX-01` | ✔ Resuelto | `vmt_nota` usa `DatoPorClave(clave, false)` y guarda la nota en `Hoja!Ref` (sin `.Sub`); `vmt_celdas`, `vmt_regla_ver`, `vmt_regla_quitar`, `vmt_ir`, `vmt_probar` y `vmt_confirmar` tampoco crean datos. Defensa en `PanelVmt.Mostrar()`: un `Sub = 0` sin regla no tapa a las sub-celdas. |
| `VMX-02` | ✔ Resuelto | Celdas con sub-celdas: el panel abre en **Toda la celda** con un solo listado de objetos (columna Origen `.1`, `.2`… o `celda`), estado consolidado e **Ir a objetos** de todos a la vez; cada número sigue en el desplegable. Nueva bandera de regla **Solo referencia** (`Regla.Referencia`): listado de objetos de sustento a nivel de celda, sin comparar (no da `Difiere`) ni escribir. Se marca sola en fórmulas complejas. |
| `VMX-03` | ✔ Resuelto | La huella de una celda libre hereda el n.º de ocurrencia de su fila; `Proyecto.Unir()` no mueve reglas por una huella repetida y deja la regla en su clave si la celda conserva partida, elemento, encabezado y sub. Pruebas unitarias nuevas. |
| `VMX-04` | ✔ Resuelto | `Analizador.Literales(formula, conReferencias: true)` salta referencias (`C405`, `$A$1`, rangos, `'Hoja x'!B2`, nombres). El análisis automático sigue tratando esas fórmulas como cálculo; el panel las ofrece como sub-celdas al seleccionarlas. `Analizador.ReemplazarLiteral` (compartido por VMT y VMX) cambia el número por su posición exacta. Pruebas unitarias nuevas. |
| `VMX-05` | Pendiente (opcional) | No se implementó. El punto 1 queda cubierto en la práctica por **Solo referencia** (listado a nivel de celda); el punto 2 requiere cambiar el conector de AutoCAD (`Lector.cs`) y reinstalar los conectores 2024–2027. |

---

## Resumen priorizado

| ID | Prioridad | Tipo | Componente afectado | Resumen |
|---|---|---|---|---|
| `VMX-01` | **Alta** | Bug | `HerramientasVmx.cs` | `vmt_nota` crea una sub-celda fantasma `Sub = 0` que oculta las reglas de `.1`, `.2`… en el panel |
| `VMX-02` | **Alta** | UX / Diseño | `PanelVmt.cs`, `LibroVmt.cs`, `Reglas.cs` | En celdas con fórmulas complejas o múltiples términos (`=0.6+(8.4-1.55)+(9-1.55)+5.6+0.6`), manejar los vínculos de forma simple como un **listado directo de objetos de la celda** (sin obligar a crear o encajar en una estructura rígida de sub-celdas), mostrando y permitiendo encuadrar todos sus objetos juntos |
| `VMX-03` | **Media** | Bug | `Metrado.cs`, `Proyecto.cs` | Colisión de `Huella` entre grupos repetidos (p. ej. estribo izquierdo vs derecho) al reanalizar la hoja |
| `VMX-04` | **Media** | Mejora | `Metrado.cs` | `Analizador.Literales()` devuelve `null` cuando una fórmula mezcla literales con referencias de celda (`=18.89-0.05*2+2*C405`, `=ROUNDUP((18.89-2*0.05)/K408,0)-1`) |
| `VMX-05` | **Baja** | Mejora | `Reglas.cs`, `Lector.cs`, `PanelVmt.cs` | Soporte opcional de signo por objeto o expresión en regla (para fórmulas con traslapes restados) y lectura directa del límite mínimo en cotas con texto variable (`VAR 4.55-<>`) |

---

## Detalle técnico por ítem

### `VMX-01` · `vmt_nota` por MCP crea un `Sub = 0` fantasma en celdas con fórmula descompuesta

- **Prioridad:** Alta (bug reproducible en `VMX 0.4.0`).
- **Síntoma:** Cuando una celda contiene una fórmula numérica descompuesta en sub-celdas (`J368 = =1.7-2*0.075` → `J368.1`, `J368.2`, `J368.3`) y se agrega una nota por MCP con `vmt_nota(celda="J368")`, al seleccionar la celda en Excel el panel muestra **`Sin regla`** y **`0` objetos**, porque aparece una entrada `Sub = 0` (`J368`) delante de `J368.1` (donde sí vive el vínculo). Solo desaparece tras volver a ejecutar **Analizar hoja** (`VMX.ANALIZAR`).
- **Causa raíz:**
  - En `DEV/01_Metrados/VinculosMetradoExcel/src/PanelVmt.cs` (línea ~969), las notas siempre se indexan por celda completa (`ClaveNota => hojaSel + "!" + RefXl.Ref(fila, col)`).
  - En `DEV/01_Metrados/VinculosMetradoExcel/src/HerramientasVmx.cs` (línea ~286), `vmt_nota` llama `lv.DatoPorClave(S(a, "celda"))` con el valor por defecto `crear = true`. Al no existir `Sub = 0` en `lv.Datos` (solo existen `.1`, `.2`, `.3`), `DatoPorClave` crea e inserta un nuevo `DatoXl` con `Sub = 0` en `lv.Datos`.
  - Luego `LibroVmt.DatosEn(fila, col)` ordena por `Sub` ascendente y `PanelVmt.Mostrar()` (líneas ~479–488) selecciona `datosCelda.FirstOrDefault()` (`Sub = 0`, vacío).
- **Solución propuesta:**
  1. En `HerramientasVmx.cs` (`vmt_nota`), normalizar la clave de nota a `Hoja!ColFila` (sin `.Sub`) sin insertar un `DatoXl` en `lv.Datos` (usar `DatoPorClave(clave, crear: false)` solo para obtener etiqueta/huella si existe, o tomar el primer dato de esa celda).
  2. Como defensa adicional en `PanelVmt.Mostrar()`, si `datosCelda` tiene elementos con `Sub > 0` y uno `Sub = 0` sin regla, omitir el `Sub = 0` vacío o seleccionar por defecto la primera sub-celda que tenga regla.
- **Criterio de verificación:**
  - Poner una regla en `J368.1` (`=1.7-2*0.075`), luego llamar `vmt_nota(celda="J368", tipo="Pendiente", titulo="...", texto="...")` por MCP.
  - Al seleccionar `J368` en Excel (sin reanalizar), el panel debe mostrar `J368.1` con su objeto vinculado y, simultáneamente, la nota en la sección **Notas de VMT** y en la pestaña **Notas**.

---

### `VMX-02` · Manejo simple como listado de objetos en celdas complejas (sin estructura rígida de sub-celdas)

- **Prioridad:** Alta (mejora clave de simplicidad y revisión visual).
- **Síntoma:** En fórmulas complejas o con múltiples términos —como despieces con traslapes (`=0.6+(8.4-1.55)+(9-1.55)+5.6+0.6`) o fórmulas que mezclan literales y referencias (`=18.89-0.05*2+2*C405`, `=ROUNDUP((18.89-2*0.05)/K408,0)-1`)—, descomponer y forzar cada objeto dentro de una estructura rígida de sub-celdas (`.1`…`.7`) complica tanto la vinculación como la revisión: al hacer clic en `F367` o `F368`, el panel muestra solo `1` objeto (el de `.1`) y obliga a recorrer `7` sub-celdas para comprobar que las `7` cotas están vinculadas.
- **Principio de diseño pedido:**
  - En situaciones complejas, **no forzar una correspondencia estricta con una estructura fija de sub-celdas ni exigir crear estructuras nuevas**. Manejar los vínculos de la celda simplemente como un **listado plano de objetos vinculados a la celda** (trazabilidad y salto inmediato al CAD), reservando las sub-celdas solo para los casos simples donde realmente se quiera sustituir un número puntual dentro de una fórmula sencilla.
- **Causa raíz:**
  - `PanelVmt.cs` (líneas ~484–491 y ~513–521) asume que una fórmula con varios números siempre debe dividirse y revisarse de a un `DatoXl` (`Sub = 1..n`) por vez, mostrando únicamente los objetos de la sub-celda activa en **Objetos vinculados** y al ejecutar **Ir a objetos**.
- **Solución propuesta:**
  1. **Modo listado simple a nivel de celda (sin sub-celdas obligatorias):**
     - Permitir que cualquier celda con fórmula compleja almacene directamente su **listado de objetos vinculados** (en `Hoja!ColFila`, `Sub = 0`), sin depender de que la fórmula se descomponga en literales ni de que la suma aritmética de los objetos coincida con el resultado de la fórmula (p. ej. un modo o bandera de regla de solo referencia/listado, o simplemente listar todos los handles asociados a la celda para trazabilidad visual).
  2. **Consolidación automática cuando ya existen sub-celdas (`.1`…`.n`):**
     - Si una celda ya tiene vínculos repartidos en sub-celdas, el panel debe mostrar de entrada un **listado único consolidado de todos los objetos de la celda** (con el total visible, p. ej. `7 objetos vinculados`) y que **Ir a objetos** seleccione y encuadre **todos a la vez** en AutoCAD, dejando la selección de sub-celda individual como opción secundaria solo si se desea editar/escribir un número específico.
  3. **Sin fricción en fórmulas mixtas:**
     - Evitar tener que diseñar gramáticas complejas de fórmulas para poder vincular objetos de sustento a celdas como `=18.89-0.05*2+2*C405` o `=ROUNDUP((18.89-2*0.05)/K408,0)-1`: basta asociar el listado de objetos fuente directamente a la celda.
- **Criterio de verificación:**
  - Al seleccionar `F367` (`=0.6+(8.4-1.55)+(9-1.55)+5.6+0.6`), el panel muestra de inmediato el listado completo de sus `7` cotas vinculadas y **Ir a objetos** las selecciona y encuadra todas juntas en AutoCAD sin abrir desplegables de sub-celdas.
  - En una celda con fórmula compleja (con restas, funciones o referencias a otras celdas), se pueden asociar sus objetos fuente como un listado directo sin necesidad de crear ni mapear sub-celdas.

---

### `VMX-03` · Colisión de `Huella` entre secciones repetidas al reanalizar (`Proyecto.Unir`)

- **Prioridad:** Media (bug reproducible al ejecutar `VMX.ANALIZAR` en partidas simétricas).
- **Síntoma:** En una partida con dos bloques con subgrupos de igual nombre (p. ej. `ESTRIBO IZQUIERDO → Varillas de Montaje` en fila `377` y `ESTRIBO DERECHO → Varillas de Montaje` en fila `426`, ambas sin código en columna `A`), al reanalizar la hoja, `Proyecto.Unir()` puede reportar `"La regla de J377.1 pasó a J426.1 (se movieron filas)"` y reubicar erróneamente reglas del primer bloque al segundo.
- **Causa raíz:**
  - `Analizador` (`DEV/01_Metrados/VinculosMetrado/src/Nucleo/Metrado.cs`) construye `DatoXl.Huella` solo con el último subtítulo inmediato (`Grupo`), sin incluir el bloque padre (`ESTRIBO IZQUIERDO` / `ESTRIBO DERECHO`).
  - `Proyecto.Unir()` (`DEV/01_Metrados/VinculosMetrado/src/Nucleo/Proyecto.cs`, líneas ~98–120) mapea `porHuella[kh]` al primer/único dato con esa huella; si dos filas tienen la misma huella y además ya tienen anclas válidas, la reubicación por huella puede colisionar.
- **Solución propuesta:**
  1. Mantener jerarquía de grupos (`GrupoPadre / Grupo`, p. ej. `ESTRIBO IZQUIERDO | Varillas de Montaje`) al analizar las filas de la partida en `Metrado.cs`, o añadir un índice de ocurrencia (`#1`, `#2`) cuando una huella se repite dentro de la misma partida.
  2. En `Proyecto.Unir()`, no mover una regla por huella si la clave original sigue existiendo en `porClave` con el mismo `Sub` y mismo tipo de dato (dar prioridad al ancla/clave estable antes que a una huella no única).
- **Criterio de verificación:**
  - Tener reglas distintas en `F377.1..5` / `J377.1` (bloque 1) y `F426.1..5` / `J426.1` (bloque 2), ejecutar `VMX.ANALIZAR` repetidamente y comprobar `0` avisos de movimiento indebido y conservación exacta de todas las reglas en ambos bloques.

---

### `VMX-04` · Sub-celdas en fórmulas que combinan números literales con referencias de celda *(opcional si `VMX-02` cubre la vinculación por listado)*

- **Prioridad:** Media (mejora opcional de escritura automática; para solo vinculación y revisión en fórmulas complejas prevalece el enfoque simple de listado de `VMX-02`).
- **Síntoma:** Fórmulas habituales en metrados como `=18.89-0.05*2+2*C405` (largo de barra longitudinal referenciando gancho `C405`) o `=ROUNDUP((18.89-2*0.05)/K408,0)-1` (cantidad de estribos referenciando espaciamiento `K408`) no generan sub-celdas (`.1`, `.2`…). Si se fuerza un vínculo en `.1`, `RefrescarValores` no encuentra literales y compara el valor medido (`18.89`) contra el resultado total de la celda (`19.17` o `125`), produciendo un falso `Difiere`.
- **Causa raíz:**
  - En `DEV/01_Metrados/VinculosMetrado/src/Nucleo/Metrado.cs` (líneas ~320–336), `Analizador.Literales()` aborta y devuelve `null` en cuanto detecta cualquier identificador que no sea nombre de función ni booleano (`return null; // referencia a celda o nombre definido`), o los caracteres `!`, `'`, `[`, `:`, `$`.
- **Solución propuesta:**
  1. Permitir que `Analizador.Literales()` ignore referencias de celda (p. ej. `C405`, `K408`, `$A$1`, `Hoja!B2`) en lugar de abortar con `null`, extrayendo únicamente los números literales que no sean argumentos de dígitos de funciones (`ROUND`/`ROUNDUP`/`ROUNDDOWN` segundo argumento) ni parte de una dirección de celda.
  2. Mantener la misma lógica de posición en `LibroVmt.ReemplazarLiteral()` (`LibroVmt.cs`, líneas ~521–533) verificando que no reemplace dígitos pertenecientes a referencias (`C405`, `K408` — ya protegido por `(?<![A-Za-z_$\d.])`).
- **Criterio de verificación:**
  - Pruebas unitarias en `DEV/01_Metrados/VinculosMetrado/tests/Pruebas/Program.cs` para `=18.89-0.05*2+2*C405` (literales: `18.89`, `0.05`, `2`, `2`) y `=ROUNDUP((18.89-2*0.05)/K408,0)-1` (literales: `18.89`, `2`, `0.05`, `1`, omitiendo el `0` de dígitos de `ROUNDUP`), más prueba de `ReemplazarLiteral` actualizando `18.89 → 19.20` sin alterar `C405` ni `K408`.

---

### `VMX-05` · Mejoras opcionales del motor de reglas (`Reglas.cs` / `Lector.cs`)

- **Prioridad:** Baja (ergonomía para casos avanzados de acero).
- **Alcance opcional:**
  1. **Signo por handle o handles restados (`HandlesRestar`):** permitiría vincular una barra con traslapes (como `=0.6+(8.4-1.55)+(9-1.55)+5.6+0.6`) en una sola regla si el usuario prefiere vínculo a nivel de celda completa en lugar de `7` sub-celdas (aunque `VMX-02` ya resuelve la visualización y selección conjunta manteniendo la escritura por sub-celda).
  2. **Lectura de mínimo/rango en cotas con texto variable (`VAR 4.55-<>`):** hoy `Propiedad = Medicion` devuelve el máximo (`4.75`), pero `Valor` también devuelve `4.75` en lugar del `4.55` escrito antes de `-<>`. Exponer una propiedad derivada (p. ej. `ValorTexto` o `MinVariable` / `PromedioVariable`) permitiría vincular directamente ambos extremos de barras de longitud variable (`A4`, `A5`, `P6`, `P7`).

---

## Flujo recomendado para implementar en una nueva conversación

1. Leer este archivo junto con `DEV/01_Metrados/VinculosMetradoExcel/README.md` y `DEV/01_Metrados/VinculosMetrado/DISENO.md`.
2. Comenzar por **`VMX-01`** y **`VMX-02`** (máximo impacto inmediato en usabilidad), seguidos de **`VMX-03`** y **`VMX-04`** con pruebas unitarias en `DEV/01_Metrados/VinculosMetrado/tests/Pruebas`.
3. Compilar con `DEV/01_Metrados/VinculosMetrado/Compilar.ps1` y `DEV/01_Metrados/VinculosMetradoExcel/Compilar.ps1`, validar el repositorio con `scripts/Verificar-Repo.ps1` y actualizar `README.md` + `herramientas.json` con la nueva versión (`0.4.1`).
4. Marcar cada ítem resuelto en este documento (o moverlo al historial de `README.md`).
