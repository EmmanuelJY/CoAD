# Mejoras y correcciones pendientes — VinculosMetradoExcel (`VMX`) y núcleo `VMT`

Registro vivo de fallos detectados en uso real y mejoras priorizadas para la siguiente iteración (implementado hasta **`VMX 0.4.3` / `VMT 0.2.2`**; siguiente objetivo **`VMX 0.4.4` / `VMT 0.2.3`** / núcleo compartido en `DEV/01_Metrados/VinculosMetrado/src/Nucleo`).

Diseñado para que cualquier sesión futura pueda tomar uno o varios ítems directamente, implementarlos, compilar (`Compilar.ps1`) y verificarlos sin depender del historial previo.

## Estado (VMX 0.4.4 / VMT 0.2.3, 2026-12-19)

| ID | Estado | Qué se hizo |
|---|---|---|
| `VMX-01` | ✔ Resuelto | `vmt_nota` usa `DatoPorClave(clave, false)` y guarda la nota en `Hoja!Ref` (sin `.Sub`); `vmt_celdas`, `vmt_regla_ver`, `vmt_regla_quitar`, `vmt_ir`, `vmt_probar` y `vmt_confirmar` tampoco crean datos. Defensa en `PanelVmt.Mostrar()`: un `Sub = 0` sin regla no tapa a las sub-celdas. |
| `VMX-02` | ✔ Resuelto | Celdas con sub-celdas: el panel abre en **Toda la celda** con un solo listado de objetos (columna Origen `.1`, `.2`… o `celda`), estado consolidado e **Ir a objetos** de todos a la vez; cada número sigue en el desplegable. Nueva bandera de regla **Solo referencia** (`Regla.Referencia`): listado de objetos de sustento a nivel de celda, sin comparar (no da `Difiere`) ni escribir. Se marca sola en fórmulas complejas. |
| `VMX-03` | ✔ Resuelto | La huella de una celda libre hereda el n.º de ocurrencia de su fila; `Proyecto.Unir()` no mueve reglas por una huella repetida y deja la regla en su clave si la celda conserva partida, elemento, encabezado y sub. Pruebas unitarias nuevas. |
| `VMX-04` | ✔ Resuelto | `Analizador.Literales(formula, conReferencias: true)` salta referencias (`C405`, `$A$1`, rangos, `'Hoja x'!B2`, nombres). El análisis automático sigue tratando esas fórmulas como cálculo; el panel las ofrece como sub-celdas al seleccionarlas. `Analizador.ReemplazarLiteral` (compartido por VMT y VMX) cambia el número por su posición exacta. Pruebas unitarias nuevas. |
| `VMX-05` | Pendiente (opcional) | No se implementó. El punto 1 queda cubierto en la práctica por **Solo referencia** (listado a nivel de celda); el punto 2 requiere cambiar el conector de AutoCAD (`Lector.cs`) y reinstalar los conectores 2024–2027. |
| `VMX-06` | ✔ Resuelto (0.4.3) | `CeldaProyecto.Objetos` (`ObjetoVinculado`: `Handle`, `Clase`, `Capa`, `Medida`, `Texto`, `ValorExtraido`, `Comentario`, `Dwg`, `Leido`) se guarda en el libro y en `.vmx.json`. Se llena al medir con detalle (`LibroVmt.Evaluar`), conservando valor y comentario, y quita las fichas de objetos que ya no son de la celda. Panel: columnas editables **Valor** y **Comentario**, lista con lo guardado sin AutoCAD. MCP: `vmt_objeto`, `objetos[]` en `vmt_regla_poner` y `fichas` en `vmt_celdas`. El conector 0.2.2 envía el texto visible (`Candidato.TextoParaFicha`). |
| `VMX-07` | ✔ Resuelto (0.4.3) | `Guardar()` ya no sobrescribe `Proyecto.Dwg`. Con otro DWG abierto (`LibroVmt.DwgCoincide = false`) se mide en vivo, pero no se tocan `UltimoValor` ni las fichas. El panel muestra un aviso con **Usar este dibujo** (`UsarDibujoActual`) o **Mantener el original** y el resultado de `ComprobarDibujo()` (hasta 25 handles guardados: existen y coinciden en capa y clase, o no). `ClienteCad.Vivo()` pone al día el dibujo activo antes de guardar fichas. |
| `VMX-08` | ✔ Resuelto (0.4.4 / 0.2.3) | `ObjetoVinculado` gana `EstadoRevision`, `ValorAnterior`, `FechaRevision` y `OrigenRevision`, más la clase `Revision` en el núcleo. VMX: `CambiosCad.cs` con `indice_vinculos` (handle → celdas, con firma para no repetir) y `marcar_cambio` (marca, guarda y vuelve a medir) en `vmt_desde_cad`. Conector: `Vigilante.cs` (índice cada 8 s, `ObjectModified` + `CommandEnded` + `Idle` → comando `VMTMARCAR` con `[Aprobar/Pendiente/Omitir]`, última opción y modo en `conector.json`), cinta con lista **Con confirmación / Desactivado**, inspector de celda y estado, y `VMTESTADO` / `VMTCAMBIOS`. Panel: columna Estado y menú. MCP: `cambiosAprobados`, `estadoRevision`. **No hecho:** respaldo en XData sin Excel abierto. |
| `VMX-09` | ✔ Resuelto (0.4.4) | `FilaObjeto.Valor` muestra el valor extraído o, si no hay, la medida (en vivo o la guardada, en gris y cursiva). Escribir la misma medida no fija nada; otro número fija `ValorExtraido` (en negrita); vacío vuelve a la medida. Se quitó la columna `Medida`. Si el objeto no da un número en vivo, se usa la `Medida` guardada. `vmt_objeto` indica no fijar valor en objetos que se miden directo. |

---

## Resumen priorizado

| ID | Prioridad | Tipo | Componente afectado | Resumen |
|---|---|---|---|---|
| `VMX-01` | **Alta** | Bug | `HerramientasVmx.cs` | `vmt_nota` crea una sub-celda fantasma `Sub = 0` que oculta las reglas de `.1`, `.2`… en el panel |
| `VMX-02` | **Alta** | UX / Diseño | `PanelVmt.cs`, `LibroVmt.cs`, `Reglas.cs` | En celdas con fórmulas complejas o múltiples términos (`=0.6+(8.4-1.55)+(9-1.55)+5.6+0.6`), manejar los vínculos de forma simple como un **listado directo de objetos de la celda** (sin obligar a crear o encajar en una estructura rígida de sub-celdas), mostrando y permitiendo encuadrar todos sus objetos juntos |
| `VMX-03` | **Media** | Bug | `Metrado.cs`, `Proyecto.cs` | Colisión de `Huella` entre grupos repetidos (p. ej. estribo izquierdo vs derecho) al reanalizar la hoja |
| `VMX-04` | **Media** | Mejora | `Metrado.cs` | `Analizador.Literales()` devuelve `null` cuando una fórmula mezcla literales con referencias de celda (`=18.89-0.05*2+2*C405`, `=ROUNDUP((18.89-2*0.05)/K408,0)-1`) |
| `VMX-05` | **Baja** | Mejora | `Reglas.cs`, `Lector.cs`, `PanelVmt.cs` | Soporte opcional de signo por objeto o expresión en regla (para fórmulas con traslapes restados) y lectura directa del límite mínimo en cotas con texto variable (`VAR 4.55-<>`) |
| `VMX-06` | **Alta** | UX / Datos | `Proyecto.cs`, `LibroVmt.cs`, `PanelVmt.cs`, `HerramientasVmx.cs` | Ficha persistente por objeto en el listado de la celda (`Objeto`, `Capa`, `Valor extraído`/`Medida`, `Texto` y columna editable **`Comentario`** manual/IA), independiente de sub-celdas y visible sin tener el DWG abierto |
| `VMX-07` | **Media** | Seguridad / UX | `PanelVmt.cs`, `LibroVmt.cs` | Gestión de cambios de nombre/versión de DWG: aviso no bloqueante si difiere `Proyecto.Dwg`, comprobación de handles y opción **Usar este dibujo** sin perder la caché `VMX-06` |
| `VMX-08` | **Alta** | Flujo / UX CAD↔Excel | `Cinta.cs`, `Plugin.cs`, `Proyecto.cs`, `Escucha.cs`, `HerramientasVmx.cs`, `PanelVmt.cs` | Marca de modificación aprobada desde la pestaña `VMT` de AutoCAD (2 modos: **Con confirmación** en entrada dinámica tipo listado con memoria persistente de la última opción elegida, y **Desactivado**) + visualización en la misma pestaña de la celda vinculada en Excel y su estado (`Aprobado`, `Actualizado`, `Pendiente`, etc.) |
| `VMX-09` | **Alta** | UX / Claridad | `PanelVmt.cs`, `LibroVmt.cs` | Unificar las columnas **Medida** y **Valor** en una sola columna inteligente **Valor** dentro de **Objetos vinculados**: mostrar en vivo cuando se pueda medir y caer en el mismo campo al último valor recordado/guardado cuando no se pueda obtener la medida |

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

### `VMX-06` · Información de salida persistente y comentario editable por objeto (sin estructura rígida de sub-celdas)

- **Prioridad:** Alta (objetivo `VMX 0.4.3`).
- **Síntoma:**
  1. Antes de medir con detalle (o con AutoCAD cerrado), la tabla **Objetos vinculados** muestra `(sin medir)` con `Capa` y `Medida` vacías, obligando a abrir el DWG solo para saber qué dato aportó cada objeto.
  2. Hay objetos con información que no se presta a un cálculo numérico automático directo —por ejemplo una cota con texto reemplazado como `Variable 1,3-5` o `VAR 4.55-<>`, o una anotación con varios datos (`2 [] Ø3/8" 1@0.05, R@0.15`)— donde forzar un cálculo rígido o una estructura fija de sub-celdas añade complejidad innecesaria.
- **Principio de diseño pedido:**
  - **Sin estructura rígida de sub-celdas:** no hace falta guardar ni forzar cómo se organiza una sub-celda asociada a cada objeto; lo importante es conservar de forma simple **qué información/valor se extrajo de cada objeto** junto con **un comentario breve en columna** que guíe y diferencie un objeto de otro dentro del listado de la celda.
  - **Sin forzar cálculo automático en textos complejos:** en cotas modificadas (`Variable 1,3-5`) o textos mixtos, el usuario o la IA interpreta el texto, lleva el valor a la celda y deja registrado en la fila del objeto el **valor extraído** y un **comentario orientador** (p. ej. `mín=1.3, máx=5.0 → prom. 3.15` o `gancho izq.`).
  - **Autonomía sin DWG abierto:** la **información de salida** de cada objeto vinculado (`Valor`/`Medida` extraída, `Comentario`, `Objeto`, `Capa`, `Texto` breve) debe quedar **guardada dentro del libro** (`.xlsx` + `.vmx.json`) para revisar sin depender de tener AutoCAD abierto; el resto (geometría completa, resaltado, encuadre) se recupera al vuelo cuando el DWG esté abierto.
- **Causa raíz:**
  - `CeldaProyecto` (`DEV/01_Metrados/VinculosMetrado/src/Nucleo/Proyecto.cs`) guarda solo `UltimoValor` (un escalar para toda la regla), sin ficha por objeto ni campo `Comentario` por handle.
  - En `PanelVmt.cs` (`MostrarObjetos` y `ObjetosConsolidados`, líneas ~755 y ~791), sin `r?.Detalle` en vivo todo cae a `Clase = "(sin medir)"` con `Medida` vacía.
- **Solución propuesta:**
  1. **Modelo persistente por objeto (`Proyecto.cs`):** añadir en `CeldaProyecto` (o `Regla`) una lista `List<ObjetoVinculado>` (`Handle`, `Clase`, `Capa`, `Medida`, `Texto`, `ValorExtraido`, `Comentario`, y opcionalmente `X`, `Y` como huella espacial de respaldo) serializada dentro de la parte XML del libro y `.vmx.json`.
  2. **Columna `Comentario` editable en `PanelVmt.cs` y soporte MCP (`HerramientasVmx.cs`):**
     - Mostrar en la lista **Objetos vinculados** las columnas: `Handle` · `Objeto` · `Valor / Medida` · `Comentario` · `Capa` (permitiendo editar el `Comentario` y opcionalmente el `ValorExtraido` de cada objeto en el panel, así como pasarlos desde `vmt_regla_poner` por MCP para que la IA deje documentado qué dato extrajo de cada handle).
     - En cotas/textos modificados (`Variable 1,3-5`), si no se fuerza cálculo automático, mostrar el `Texto` leído y/o el `ValorExtraido` + `Comentario` sin marcar error ni falso `Difiere`.
  3. **Poblado automático al vincular y lectura offline (`LibroVmt.cs`, `PanelVmt.cs`):**
     - Al vincular objetos (`Designar`, `+ selección`, `VMTAGREGAR`, `vmt_regla_poner` con CAD conectado), leer inmediatamente `Objeto`, `Capa`, `Medida` y `Texto` (`detalle: true`) y guardarlos en el libro junto al `Comentario` que haya puesto el usuario o la IA.
     - Al abrir el libro sin AutoCAD (o antes de remedir), mostrar inmediatamente los valores y comentarios guardados (con indicador discreto `guardado` vs `en vivo`), y al hacer doble clic en un renglón con CAD conectado, rastrear y encuadrar ese objeto exacto en AutoCAD.
- **Criterio de verificación:**
  - Vincular objetos simples y una cota con texto sobreescrito (`Variable 1,3-5`) a una celda como listado simple (sin sub-celdas), asignar `Comentario` y valor extraído a cada objeto, guardar el libro y cerrar AutoCAD.
  - Al reabrir Excel sin AutoCAD, la celda muestra al instante cada objeto con su `Valor / Medida`, `Comentario`, `Objeto` y `Capa`. Al abrir el DWG y hacer doble clic en cualquier fila, AutoCAD encuadra ese objeto exacto.

---

### `VMX-07` · Gestión de cambios de nombre/versión de DWG y persistencia de identificadores (`Handles`)

- **Prioridad:** Media (objetivo `VMX 0.4.3`).
- **Comportamiento de los `Handles` en AutoCAD (contexto técnico):**
  - Los `Handles` de AutoCAD son identificadores hexadecimales permanentes por entidad dentro de un DWG: **se conservan intactos** al renombrar el archivo, al hacer `Guardar como` (`SAVEAS`) o al editar/agregar/borrar otras zonas del dibujo.
  - **Solo cambian** si el objeto en cuestión se borra y vuelve a dibujar, o si se copia a un **archivo nuevo en blanco** mediante `COPYCLIP`/`PASTECLIP`, `WBLOCK` o `INSERT` + `EXPLODE`.
- **Síntoma actual:**
  - `Proyecto.Dwg` guarda solo el nombre del archivo (`Path.GetFileName`), pero `PanelVmt` y `LibroVmt` no advierten cuando el DWG abierto en AutoCAD es otro diferente (p. ej. otro puente de la misma serie). Eso hace que los handles aparezcan como `(sin medir)` sin explicación o que un doble clic salte a un objeto homónimo del dibujo equivocado.
- **Solución propuesta:**
  1. **Detección no bloqueante de DWG distinto (`PanelVmt.cs`):** al conectar AutoCAD, comparar `lv.Proyecto.Dwg` con `Path.GetFileName(LibroVmt.Cad.Dibujo)`. Si difieren, mostrar un aviso claro en la parte superior del panel con dos acciones rápidas:
     - **Es una nueva versión de este dibujo (actualizar nombre):** útil cuando se renombró el DWG o se hizo `SAVEAS` (los handles siguen siendo válidos; actualiza `Proyecto.Dwg` y mide con normalidad).
     - **Mantener vínculo original (solo ver caché):** útil cuando simplemente está abierto otro proyecto en AutoCAD; **protege `VMX-06`** para no pisar la información guardada con vacíos.
  2. **Indicador de coincidencia de handles (opcional):** al detectar otro nombre de DWG, comprobar rápidamente si una muestra de handles del libro existen en el dibujo abierto (si existen y coinciden en capa/tipo, sugerir que probablemente es una versión renombrada del mismo archivo; si no existen, advertir que parece otro archivo distinto).
- **Criterio de verificación:**
  - **Caso 1 (renombrado / nueva versión del mismo DWG):** renombrar `Plano_v1.dwg` → `Plano_v2.dwg` con ediciones en otra zona; al abrirlo, el panel avisa del cambio de nombre, el usuario pulsa **Usar este dibujo** y todos los handles se miden y encuadran correctamente.
  - **Caso 2 (DWG de otro elemento):** abrir `Plano_06.dwg` con el Excel del `05`; el panel avisa que es otro archivo y conserva intacta la información guardada (`VMX-06`) sin sobrescribirla.

---

### `VMX-08` · Marca de modificación aprobada e inspector de vínculo en la pestaña `VMT` de AutoCAD

- **Prioridad:** Alta (objetivo **`VMX 0.4.4`** / **`VMT Conector 0.2.3`**).
- **Necesidad operativa:**
  - Durante la inspección de un metrado, el ingeniero corrige directamente en AutoCAD objetos ya vinculados (p. ej. estira una cota auxiliar de `1.70` a `1.60` o ajusta una polilínea de sustento). Hoy ese cambio no deja ninguna marca de aprobación que distinga un objeto **modificado y aprobado por el usuario** de una diferencia pendiente o un ajuste sin revisar, por lo que luego hay que explicar manualmente qué objetos ya fueron validados para que la IA (o el panel de Excel) actualice el metrado.
  - Además, al seleccionar una entidad en AutoCAD conviene ver **en la misma pestaña de la cinta (`CoAD` → `Vínculos de metrado`)** a qué celda(s) del Excel está vinculada y en qué estado se encuentra, sin tener que ejecutar un comando aparte ni cambiar de ventana.
- **Comportamiento requerido en la pestaña `CoAD` de AutoCAD (`Cinta.cs` / `Plugin.cs`):**
  1. **Control de modo de marca de cambios (2 opciones visibles en la cinta):**
     - **`Con confirmación` (activo):** cuando se detecta una modificación sobre una entidad cuyo `Handle` figure en el listado de vínculos del Excel conectado, al terminar el comando de edición AutoCAD presenta una **entrada dinámica en forma de listado** junto al cursor (`PromptKeywordOptions` con Dynamic Input, p. ej. `Cambio en objeto vinculado <Handle> (<Hoja!Celda>): [Aprobar/Pendiente/Omitir] <ÚltimaElegida>`) para que el usuario elija el estado o descarte la marca en el acto.
       - **Memoria persistente de la última opción elegida:** cada vez que el usuario selecciona una opción del listado dinámico (`Aprobar`, `Pendiente`, `Omitir`, etc.), esa opción se guarda de forma persistente (en `%APPDATA%\VinculosMetrado\preferencias.json` o `conector.json`) y pasa a ser la **opción por defecto** en la siguiente edición (incluso tras reiniciar AutoCAD), permitiendo confirmar en serie con solo pulsar `Enter` / clic derecho sin reelegir cada vez.
     - **`Desactivado`:** no se registran marcas al modificar objetos ni se interrumpe con mensajes dinámicos.
     - Persistir también el modo activo (`Con confirmación` / `Desactivado`) en `%APPDATA%\VinculosMetrado\preferencias.json` (o `conector.json`) para conservarlo entre sesiones de AutoCAD.
  2. **Información del objeto vinculado en la misma pestaña `CoAD`:**
     - Al cambiar la selección en AutoCAD (`Document.ImpliedSelectionChanged`), actualizar un bloque informativo compacto dentro del panel `Vínculos de metrado` (o un subpanel adyacente en la pestaña `CoAD`) que muestre para el objeto seleccionado:
       - **Vínculo en Excel:** identificador exacto (`Hoja!Celda` o `Hoja!Celda.Sub`, p. ej. `M. PTE 05!J368.1`; si pertenece a varias celdas, listar el resumen con conteo, p. ej. `2 celdas: J368.1, F368`; si no está vinculado, `Sin vínculo`).
       - **Contexto breve (tooltip o segunda línea):** partida y elemento asociados, más último valor guardado vs medido si difieren.
       - **Estado actual:** `Aprobado`, `Actualizado`, `Pendiente`, `Propuesta`, `Confirmada` (u otro estado extensible que maneje el flujo), con un botón/selector rápido para cambiar o limpiar manualmente el estado del objeto seleccionado cuando haga falta.
- **Diseño técnico sugerido (sin bloquear AutoCAD ni ensuciar el DWG):**
  1. **Modelo de estado en el núcleo (`DEV/01_Metrados/VinculosMetrado/src/Nucleo/Proyecto.cs`):**
     - Ampliar `ObjetoVinculado` con propiedades opcionales serializadas con `WhenWritingNull`:
       - `EstadoRevision` (`string`, p. ej. `""`, `"Pendiente"`, `"Aprobado"`, `"Actualizado"`, extensible a estados futuros).
       - `ValorAnterior` (`double?`, valor previo antes del cambio aprobado).
       - `FechaRevision` (`DateTime?`).
       - `OrigenRevision` (`string`: `"cad-confirmado"`, `"excel"`, `"ia"`).
  2. **Caché de vínculos y detección segura en `VMT Conector` (`Plugin.cs`, `Cinta.cs`, clase nueva `VigilanteVinculos.cs`):**
     - Mantener en el conector una tabla en memoria `Dictionary<string, List<InfoVinculoCad>>` indexada por `Handle` (obtenida desde `VMX :7791` al conectar, al recibir comandos y periódicamente o cuando `VMX` notifique cambios) para que `ImpliedSelectionChanged` y `Database.ObjectModified` operen en **0 ms** sin hacer llamadas HTTP dentro de eventos críticos de AutoCAD.
     - Respetar el resguardo de DWG (`VMX-07`): solo vigilar y marcar cuando el dibujo activo coincide con `Proyecto.Dwg` del Excel conectado.
     - **Acumulación en `ObjectModified` + resolución en `CommandEnded`:** en `Database.ObjectModified` solo encolar el `Handle` en un `HashSet<string>` si existe en la tabla de vínculos; al finalizar el comando (`Document.CommandEnded`, o tras soltar grips), leer la nueva medida/texto en una sola transacción limpia:
       - Ignorar ediciones que no alteraron ni la medida relevante ni el texto visible (p. ej. cambios meramente cosméticos si no modifican el dato) o distinguirlas si corresponde.
       - En modo **`Con confirmación`**, invocar `Editor.GetKeywords` (con entrada dinámica habilitada, lista de opciones `Aprobar`, `Pendiente`, `Omitir`, fijando `Keywords.Default` con la última opción elegida persistida en preferencias); al responder el usuario, actualizar la última opción persistida y, si no eligió `Omitir`, enviar el estado elegido a `VMX :7791` en segundo plano (`accion = "marcar_cambio"`).
     - **Opcional para trabajo sin Excel abierto:** contemplar un respaldo ligero (p. ej. `XData` registrada bajo `COAD_VMT` solo en copias de trabajo `*_MTR.dwg` o archivo lateral temporal en `%TEMP%`) para no perder una aprobación si Excel se cerró momentáneamente y sincronizarla al reconectar.
  3. **Puente `Escucha.cs` + `PanelVmt.cs` + MCP (`HerramientasVmx.cs`):**
     - En `Escucha.cs` (`vmt_desde_cad` o consulta ligera en `:7791`), soportar:
       - `accion = "indice_vinculos"`: devuelve el mapa liviano de `Handle → [{ clave, partida, elemento, estadoRegla, estadoRevision, valor }]` y `dwg` del libro activo.
       - `accion = "marcar_cambio"`: actualiza `ObjetoVinculado` (`EstadoRevision`, `ValorAnterior`, `Medida`, `Texto`, `FechaRevision`, `OrigenRevision`), guarda el libro (`.xlsx` + `.vmx.json`) y refresca `PanelVmt` si esa celda está visible.
     - En `PanelVmt.cs`: mostrar visualmente el estado de revisión del objeto (p. ej. badge/icono en la fila o tooltip `✔ Aprobado en AutoCAD: 1.7 → 1.6`) y permitir cambiar/limpiar el estado desde el menú contextual.
     - En `HerramientasVmx.cs`:
       - `vmt_estado` reporta `cambiosAprobados` (conteo y lista breve de celdas/handles en estado `Aprobado` listos para actualizar en Excel).
       - `vmt_celdas` incluye `estadoRevision`, `valorAnterior` y `fechaRevision` dentro de `fichas`.
       - `vmt_objeto` acepta el parámetro opcional `estadoRevision` para que la IA, tras aplicar la actualización en el Excel, pase el objeto de `"Aprobado"` a `"Actualizado"`.
- **Criterio de verificación:**
  - **Modo `Con confirmación` y memoria persistente:** seleccionar en AutoCAD una cota vinculada a `J368.1` (`1.70`) —la pestaña `CoAD` muestra `M. PTE 05!J368.1` y su estado actual—, estirarla a `1.60` y verificar que al terminar el comando aparece la entrada dinámica en listado (`[Aprobar/Pendiente/Omitir]`). Elegir `Aprobar` y comprobar que pasa a `Aprobado` en la cinta de AutoCAD, en `PanelVmt` y en `vmt_estado` / `vmt_celdas` por MCP.
  - **Persistencia de última opción:** modificar una segunda cota vinculada y comprobar que el listado dinámico ofrece `Aprobar` preseleccionado (`<Aprobar>`, aceptable con `Enter`); cambiar a `Pendiente`, cerrar y reabrir AutoCAD, modificar otra cota vinculada y verificar que la opción predeterminada recordada sigue siendo `<Pendiente>`.
  - **Modo `Desactivado`:** modificar un objeto vinculado y comprobar que no se muestra ningún aviso ni se altera su estado de revisión.
  - **Objeto no vinculado y selección múltiple:** seleccionar una entidad libre (la cinta muestra `Sin vínculo`) y luego una entidad compartida por varias celdas (la cinta muestra el resumen de celdas vinculadas).

---

### `VMX-09` · Unificar `Medida` y `Valor` en una sola columna inteligente en **Objetos vinculados**

- **Prioridad:** Alta (objetivo **`VMX 0.4.4`**).
- **Síntoma:**
  - En `VMX 0.4.3` (`PanelVmt.cs`, líneas ~272–273), la lista **Objetos vinculados** muestra dos columnas numéricas contiguas: **`Medida`** (solo lectura) y **`Valor`** (editable).
  - En el panel lateral estrecho de Excel eso consume ancho útil (recortando `Handle`, `Comentario` y `Capa`) y genera ambigüedad visual cuando ambas muestran números distintos tras editar el dibujo (p. ej. `Medida = 1.6` al lado de `Valor = 1.7` por haberse guardado previamente un `ValorExtraido`).
- **Principio de diseño pedido:**
  - Unificar ambas en **una sola columna editable (`Valor`)**:
    - Si se puede obtener el **valor medido** en vivo desde AutoCAD con la regla del Excel, mostrar ese valor directamente en la columna.
    - Si **no se puede obtener el valor medido** (AutoCAD cerrado, DWG distinto, objeto sin medida numérica directa o cota con texto sobreescrito como `Variable 1,3-5`), mostrar **en ese mismo lugar** el **último valor recordado o guardado** (`ValorExtraido` si existe, o la última `Medida` persistida en la ficha).
- **Solución propuesta (`PanelVmt.cs`, `LibroVmt.cs`, `HerramientasVmx.cs`):**
  1. **Una sola columna en `gvO` (`PanelVmt.cs`):**
     - Eliminar la columna separada `Medida` y dejar únicamente `Handle` · `Objeto` · **`Valor`** (editable) · `Comentario` · `Capa` · `Origen`, redistribuyendo el ancho liberado en favor de `Handle` y `Comentario`.
  2. **Regla clara de resolución del valor mostrado (`FilaObjeto` en `PanelVmt.cs`):**
     - **Caso A — Objeto con medida en vivo obtenida del CAD (`vivo != null` y `MedidaNum != null`):**
       - Si no tiene un valor manual/extraído explícito que reemplace una medida no utilizable (es decir, `ficha.ValorExtraido == null`), mostrar `MedidaNum` en vivo (y actualizar `ficha.Medida` cuando `lv.DwgCoincide == true`).
       - Si existe `ficha.ValorExtraido != null` (p. ej. porque el objeto es una cota sobreescrita como `Variable 1,3-5` o porque el usuario/IA fijó un valor extraído manual), respetar `ValorExtraido` en la columna **o** indicar claramente si la medida geométrica en vivo cambió respecto al valor guardado (p. ej. en el tooltip `fo.Info` y un matiz visual discreto). Al borrar la edición manual (`""` + Enter), vuelve inmediatamente a mostrar `MedidaNum` en vivo.
     - **Caso B — No se puede obtener la medida en vivo (AutoCAD cerrado, DWG distinto, o entidad no medible directamente):**
       - Mostrar en esa misma columna `Valor` el respaldo persistido: `ficha.ValorExtraido ?? ficha.Medida` (el último valor recordado/guardado), con estilo sutil (p. ej. texto atenuado o cursiva) y tooltip indicando que proviene de lo guardado en el libro (`Guardado en el libro el ... desde ...`).
  3. **Criterio limpio al poblar fichas desde MCP (`vmt_objeto` / `vmt_regla_poner`):**
     - Distinguir en la documentación y comportamiento de `vmt_objeto` entre objetos **medibles directamente** (basta con `Medida` guardada al evaluar + `Comentario`, sin congelar `ValorExtraido` salvo que difiera de la medida CAD) y objetos **de texto/compuestos** (donde `ValorExtraido` sí guarda el número interpretado manualmente o por la IA). Así, al estirar una cota normal en AutoCAD (`1.7 → 1.6`), la columna única refleja `1.6` de inmediato sin conflicto visual.
- **Criterio de verificación:**
  - **Con AutoCAD abierto y cota normal:** la lista muestra una sola columna `Valor` (sin columna `Medida` duplicada) con `1.6`; al estirar la cota en AutoCAD y remedir, el mismo campo cambia a `1.6` y el libro recuerda ese último valor.
  - **Con AutoCAD cerrado (o con otro DWG abierto):** la misma columna `Valor` sigue mostrando `1.6` (el último valor recordado/guardado) con indicación discreta en el tooltip de que está leyendo la caché del libro.
  - **Con cota de texto sobreescrito (`Variable 1,3-5`) o valor manual:** el usuario/IA escribe `3.15` en `Valor` y pulsa Enter; queda guardado y visible en esa misma columna tanto online como offline, y el tooltip sigue mostrando el texto leído del dibujo (`Texto: Variable 1,3-5`). Borrar el campo y pulsar Enter vuelve a la medida en vivo si existe.

---

## Flujo recomendado para implementar en una nueva conversación

1. Leer este archivo junto con `DEV/01_Metrados/VinculosMetradoExcel/README.md` y `DEV/01_Metrados/VinculosMetrado/DISENO.md`.
2. Para la iteración **`VMX 0.4.4` / `VMT Conector 0.2.3`**, implementar **`VMX-09`** (columna única `Valor` con respaldo automático al último valor guardado en `PanelVmt.cs`) y **`VMX-08`** (marca de modificación aprobada con 2 modos —`Con confirmación` por entrada dinámica con memoria persistente de la última opción elegida, y `Desactivado`— e inspector de vínculo/estado en la pestaña `CoAD` de AutoCAD + sincronización con `VMX` y MCP), con pruebas unitarias en `DEV/01_Metrados/VinculosMetrado/tests/Pruebas`.
3. Compilar con `DEV/01_Metrados/VinculosMetrado/Compilar.ps1` (incluyendo los conectores 2024–2027) y `DEV/01_Metrados/VinculosMetradoExcel/Compilar.ps1`, validar el repositorio con `scripts/Verificar-Repo.ps1` y actualizar `README.md` + `herramientas.json` con las nuevas versiones (`0.4.4` / `0.2.3`).
4. Marcar cada ítem resuelto en la tabla de **Estado** al inicio de este documento.
