---
name: desarrollar-metrado-partida
description: Usar al revisar, actualizar o completar el metrado de una partida en los Excel de metrados (por ejemplo "1000 Puente xx.xlsx") contra los planos DWG, partida por partida y puente por puente. Da el flujo, los parámetros que hay que definir, los colores y las reglas de completado.
---

# Desarrollar el metrado de una partida contra los planos

Textos en español y terminología nueva en inglés (ver `AGENTS.md`). El detalle está en las directivas, que son documentos vivos en `Documentation/metrados/`. Esta skill es el flujo resumido:

- `Documentation/metrados/DIRECTIVAS_GENERALES_METRADOS.md`: reglas de cualquier partida. Léela siempre primero.
- `Documentation/metrados/DIRECTIVA_PREPARACION_PRELIMINAR_METRADO.md`: preparación del DWG antes de medir (orden, encabezado de cada recuadro, códigos de plano y sustentos).
- `Documentation/metrados/DIRECTIVA_ORGANIZACION_ARCHIVOS_METRADO.md`: carpetas, versiones y `CHANGELOG.xlsx`. También vale para cualquier partida.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_504A_ACERO_DE_REFUERZO_FY4200.md`: acero de refuerzo.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_1018A_SUMIDERO_PARA_PUENTE.md`: sumideros.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_BLOQUE1_APOYOS_BARANDA_JUNTA_ANCLAJE_PLACA.md`: apoyos, baranda, junta, anclajes, placa y prueba de carga.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_BLOQUE2_VEREDA_ASFALTO_NEWJERSEY_SOLADO.md`: veredas, riego de liga, asfalto MAC, New Jersey y solados.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_1002E_TRAZO_TOPOGRAFIA_REPLANTEO.md`: trazo, topografía y replanteo de puentes.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_503C_503H_CONCRETO_ESTRIBOS_SOLADO.md`: concreto de estribos y solado de zapatas, con la partición del volumen por pieza.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_515A_515B_515C_ENCOFRADO_ESTRIBOS.md`: encofrado de estribos, separado en interior, exterior sobre el NAME y exterior bajo el NAME.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_501E_502A_CORTE_RELLENO_ALCANTARILLAS.md`: corte, relleno y encauzamiento de alcantarillas.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_613B_EMBOQUILLADO_ALCANTARILLAS.md`: emboquillado de piedra en la entrada y la salida de alcantarillas.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_210A_PERFILADO_COMPACTADO_ZONA_CORTE.md`: perfilado y compactado en zona de corte, desde secciones de corredor.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_201B_DESBROCE_LIMPIEZA_ZONAS_NO_BOSCOSAS.md`: desbroce y limpieza en zonas no boscosas, desde secciones de corredor.
- `Documentation/metrados/DIRECTIVAS_REVISION_METRADOS_1003A_1215A_VIGAS_METALICAS.md`: vigas metálicas (peso, transporte, montaje y pintura).
- `Documentation/metrados/DIRECTIVAS_METRADO_MOVIMIENTO_TIERRAS_MUROS.md`: excavación, rellenos, excedente y transporte de muros.

Si la partida no tiene directiva propia, se crea una copia de la general con las reglas del elemento y se nombra con el código de la partida: `DIRECTIVAS_REVISION_METRADOS_<COD>_<NOMBRE>.md`.

## 1. Antes de empezar: definir parámetros (directiva general, sección 2)

- **Obligatorios, sin ellos no se empieza:** partida (código, nombre y unidad), archivo y hoja del Excel, DWG de cada puente, **tipo de proceso**, **modalidad de metrado** (`Tradicional` o `Complementos VM`), **`Respetar aprobados`** (`Sí` = conservar intactas las celdas ya aprobadas y actualizar solo lo pendiente; `No` = rehacer todo el rango), carpeta de respaldos, fuente de verdad (el plano) y regla de visibilidad.
- **Necesarios según la partida:** vista donde se cuenta o mide, dato a verificar, qué manda al medir (por defecto, la acotación), anotaciones que señalan un elemento, convención de lados y estructura del Excel.
- **Opcionales:** umbral de cambio fuerte, registro en Notion, copias de la directiva.
- La tabla `CONTROL_METRADOS.xlsx` (hoja `PUENTES`) de la carpeta de los Excel relaciona cada puente con su DWG, su Excel y su modo (`REV`/`ACT`); la hoja `AVANCE` registra el estado por partida. El historial va en `CHANGELOG.xlsx`, o en la hoja `LOG` si la carpeta aún no adoptó la estructura. Si falta un obligatorio, se pregunta una sola vez.

## 2. Tipo de proceso y modalidad de metrado (secciones 1 y 1.3)

- **Tipo de proceso:**
  - **Revisión:** se revisa el metrado y se compara con el DWG. Lo dudoso se marca en rojo o amarillo.
  - **Actualización:** no se compara. Todo dato que el plano da reemplaza al del Excel, sin umbral del 25%.
- **Modalidad de metrado** (ortogonal al tipo de proceso):
  - **Tradicional:** extracción con `accoreconsole` sobre copias del DWG y edición directa en Excel por COM.
  - **Complementos VM (`VM`):** vincula cada celda a los objetos del recuadro del DWG con `VinculosMetrado` (`VMT 0.2.2+`, conector `:7794`–`:7797`, app MCP `:7790` cerrada si se usa `VMX`) y `VinculosMetradoExcel` (`VMX` / **MLINK `0.8.4`**, MCP `:7791`, datos en `urn:coad:vinculosmetrado:1` + `.vmx.json` con `Esquema 2/3`, `AnclasRevision`, `PropiedadesNotas` y estados `""` / `"Aprobada"` / `"Observada"` + `Grave` / `"No aplica"`). Al editar en lote, mutar siempre in-place para preservar todos los campos de MLINK `0.8.4`. Las reglas creadas por el agente quedan siempre como **`Propuesta`** hasta confirmación del usuario.
- **Tratamiento de aprobados (`Respetar aprobados`, sección 1.5):**
  - **`Sí` (por defecto seguro):** toda celda/ítem ya aprobado por el revisor (`Regla.Estado = Confirmada`, ítem `Estado = Aprobada` por usuario en `GruposRevision`, objeto `EstadoRevision = Aprobado`, o celda aprobada en Excel) se conserva intacta sin modificar valor, fórmula ni aprobación; solo se actualiza lo no revisado/pendiente. Si hay discrepancia grave contra el plano, se deja nota sin sobrescribir.
  - **`No` (rehacer completo):** solo con confirmación expresa del usuario; rehace el 100 % del rango de la partida contra el plano.

## 3. Flujo de trabajo

1. **Respaldo** idéntico, con el mismo nombre y verificado por hash, en `90_ARCHIVE\YYYY-MM-DD_reason\`. Nunca se sobrescribe un respaldo. Si un respaldo queda idéntico al archivo actual, se borra.
2. **Confinamiento espacial estricto (Excel y AutoCAD):** en Excel solo se edita y vincula dentro del **rango de celdas de la partida** (fila del título hasta su fila TOTAL); en AutoCAD solo se vinculan objetos contenidos **estrictamente dentro del recuadro `MTR-FILA-*` de esa partida** en `_SUSTENTOS`. Si hace falta otro elemento del plano, se trae una copia dentro del recuadro o se crea un elemento auxiliar dentro del mismo recuadro. El resumen de metrados (hoja RES) es contexto complementario y solo se toca lo que se pide (como código o sombreado de estado). Se comprueba que lo de afuera no cambió.
3. **Zona `_SUSTENTOS`, depuración visual y estilos diferenciados (`MTR-PUENTES.dwg` / `_LAYSINC`, sección 1.4):**
   - Si el DWG no tiene el formato de la preparación preliminar, aplicarla antes de medir.
   - Primero comprobar si los elementos de la partida ya están en un recuadro (`00-RECUADROS`) dentro de **`_SUSTENTOS`** (bloque `MTR-REC-A*` con atributos `GRUPO`, `PARTIDAS` y `PLANOS`, o rótulo `TEXT`/`MTEXT` en los DWG anteriores; un recuadro puede servir a más de una partida). Si ya están, trabajar **directamente** sobre ese recuadro sin volver a validar vigencia contra layouts hasta nuevo aviso. Si aún no están, identificar el dibujo vigente en layouts (dentro de la ventana y su recorte, capa encendida y no congelada) y copiarlo al recuadro correspondiente.
   - **Depuración de carga visual innecesaria:** dentro de los recuadros de `_SUSTENTOS` (en `01_WORKING\*_MTR*.dwg`, con respaldo previo y verificando que ningún handle a borrar esté vinculado en MLINK) se permite retirar detalles ajenos al metrado que solo saturan visualmente al revisor —como **estratigrafía / sondajes (`S-I-01`, `S-I-02`) en corte y relleno (`501.E`/`502.A`)**— registrándolo en el resumen y `CHANGELOG.xlsx`. Si hay duda, emitir primero un reporte de saturación.
   - Dentro del recuadro exacto de `_SUSTENTOS` (sobre `*_MTR.dwg`) se crean acotaciones (`DIMENSION` / `DIMARC`), trazos, sombreados o marcadores **siempre que no exista una medida explícita visible en el plano** (aunque una polilínea o línea cubra esa dimensión internamente), **trazando siempre cada acotación directamente sobre el dibujo real y lo suficientemente apegada al objeto medido con baja carga visual** (nunca flotante en vacío; trayendo copia 1:1 si falta la vista; y **redistribuyendo ligeramente las vistas dentro del recuadro** con `MOVE` sin alterar `handles` si falta espacio y hay superposición). Se usan **exclusivamente** los estilos catalogados en **`MTR-PUENTES.dwg` / `_LAYSINC`** (sincronizados en cada puente con `SPL` / `SYNCMTRSTYLES`, fijando siempre `DIMLAYER = "00-MTR"` o `"00-OBS"`): 12 capas (`00-MTR`, `00-MTR-AUX`, `00-MTR-EJE`, `00-MTR-HAT*` con transparencia 65–70 %, `00-OBS`, `00-RECUADROS`, `_LAYSINC`, `_SUSTENTOS`), 4 textos (`MTR-TXT`, `MTR-TXT-TIT`, `MTR-TXT-DET`, `Standard`), 4 cotas (`DIM-STL-MTR`, `DIM-STL-MTR-HL`, `DIM-STL-MTR-DET` para detalles `< 1.50 m`, `DIM-STL-MTR-OBS`), 3 directrices (`MLE-STL-MTR`, `MLE-STL-MTR-HL`, `MLE-STL-MTR-OBS`), 5 `HATCH` (`ANSI31`/`ANSI37`/`ANSI32`) y 2 bloques de conteo (`MTR-CNT`, `MTR-CNT-OBS`).
   - En modalidad **Tradicional** (o en lote sin sesión abierta), usar `accoreconsole` sobre copias (`VMTVOLCAR` con `VMT_HEADLESS=1` y `VMT_VOLCAR_SALIDA`) y `VmxLote` para validar/inyectar `.vmx.json`. En modalidad **Complementos VM** en vivo, consultar el dibujo vía conector `VMT` (`vmt_capas`, `vmt_clases`, `vmt_objetos`, `vmt_probar`) y/o `AutoCAD-MCP`.
3b. **Vínculos limpios, fichas por objeto y notas independientes por celda (solo en modalidad VM):** vincular **cada celda o sub-celda que almacena un dato directo requerido del plano** (nunca constantes de recubrimiento, divisores, referencias a otras celdas ni columnas calculadas), confinado al recuadro de la partida y creando el objeto auxiliar `00-MTR`/`00-MTR-AUX` si hace falta. En reglas por **handles explícitos**, fijar obligatoriamente **`PorCriterio = false` y `Espacio = ""`** (nunca `PorCriterio = true` con `Espacio = "Model"` sin filtros, que arrastraría todo el espacio Modelo) y verificar que cada sub-celda (`Sub = N`) coincida con el N-ésimo literal numérico real de la fórmula. Usar `Propiedad = Medicion` en cotas con texto sobreescrito (`H/2`, `var.`), sub-celdas incluso en fórmulas con referencias (`F373.1`, `I408.1`) y **`referencia = true` ("Solo referencia")** sobre la celda entera cuando una fórmula compleja requiera solo un listado de objetos de sustento sin forzar sub-celdas. Documentar cada objeto vinculado con su **`valor` extraído** y un **`comentario` breve** mediante `vmt_objeto` (o `objetos[]` en `vmt_regla_poner`) y ejecutar `vmt_probar(detalle=true)` para que la ficha quede guardada en el libro y visible sin AutoCAD abierto. Dejar siempre las reglas como **`Propuesta`** (sin pisar las **`Confirmada`** si `Respetar aprobados = Sí`) y registrar **una nota `vmt_nota` independiente en cada celda afectada** con `titulo`, `tipo` (`Revisión` en azul/verde, `Supuesto` en naranja, `Pendiente` en amarillo/rojo sin resolver, `Referencia`/`Observación` en confirmaciones) y **Markdown**, **sin incluir nombres ni números de `handles`** en el texto de la nota (la vinculación MLINK con los objetos ya cubre esa trazabilidad). Solo se escriben celdas con reglas **`Confirmada`**.
   - **Grupo de revisión obligatorio:** con observaciones, cambios o datos por revisar, crear el grupo `<código> - <sección>` en `GruposRevision` con todas las celdas vinculadas u observadas (directiva general §1.3). El agente nunca marca `Aprobada`. Sin el grupo, la partida no está terminada.
4. **Códigos completos primero:** si falta un elemento del plano, se inserta la fila en el grupo más probable, completa en **verde tenue** `RGB(226,239,218)` y dentro del rango.
5. **Reconocer el elemento (sección 1.2):** bloque o arreglo; si no, círculos, polilíneas o arcos en capas afines, contados una vez por posición distinta; si no, cálculo.
6. **Completar (sección 1.1):** dato directo del plano, luego cálculo con lo disponible (por ejemplo `INT(largo / @)`), luego referencia de metrados similares. Una plantilla copiada de otro puente no es referencia. Solo si la información no alcanza, el valor queda sin cambios y en amarillo.
7. **Largo del puente: del plano,** no del Excel. Se busca la diferencia de progresivas de `EJE ESTRIBO IZQUIERDO` y `DERECHO`, la cota `LUZ DEL PUENTE` o una cota lineal paralela al eje. Las cotas radiales y las perpendiculares no son el largo.
8. **Una fila o dos lados:** una fila única resume el total de uno o de ambos lados. Se comprueba en la planta.
9. **Editar con Excel COM** (no openpyxl), con scripts de PowerShell en UTF-8 con BOM. En modalidad **Tradicional**, cada celda cambiada lleva un comentario incrustado con el valor anterior, la fuente y el supuesto; en modalidad **Complementos VM**, esos motivos van como entradas tipificadas en el **historial de notas VMT (`vmt_nota`)** (visibles en las pestañas `Notas` e `Índice` del panel `VMX 0.4.0`) y se retiran los comentarios incrustados clásicos dentro de la partida, manteniendo intactos los colores de sombreado.
10. **Verificar:** recalcular, comprobar subtotales (SUM) y que no queden errores de fórmula.

## 4. Colores (sección 3.4)

- **Sin color:** confirmado sin cambios.
- **Azul claro `RGB(221,235,247)`:** en actualización, valor reemplazado con **dato directo del plano** (cota, nota o cantidad explícita). Solo en celdas de cálculo directo.
- **Verde tenue `RGB(226,239,218)`:** fila nueva insertada desde el plano.
- **Naranja tenue `RGB(252,228,214)`:** en actualización, valor **calculado o supuesto** (pasos 2 y 3) o conflicto resuelto por criterio. Solo en celdas de cálculo directo.
- **Amarillo `RGB(255,235,156)`:** revisar (revisión) o **sin verificar** (actualización: el plano no lo cubre).
- **Rojo tenue `RGB(255,199,206)`:** **alerta / posible doble conteo** (código que no está en el plano) o contradicción fuerte.
- **Sombreado de partida (fila en `RES` `A:E` y fila de código/nombre en `M. PTE xx`):** solo en partidas ya procesadas, según el estado más crítico dentro de su rango: rojo (alertas) > amarillo (sin verificar) > naranja (supuestos/conflictos) > azul (actualizada directa) > verde (revisada y confirmada al 100%).

## 5. Entregables

1. El Excel con cambios, colores y comentarios.
2. Un resumen por puente con los cambios, las celdas marcadas y lo que debe revisarse.
3. Actualizar `CHANGELOG.xlsx` (`CHANGES`, `FILES`, `PENDING`) y la hoja `AVANCE` de `CONTROL_METRADOS.xlsx` (en la carpeta del proyecto, nunca en CoAD).
4. En modalidad **Complementos VM**: vínculos guardados en el libro (`urn:coad:vinculosmetrado:1` + `.vmx.json`) y/o `<excel>.vmt.json`, más el informe CSV (`vmt_informe`).
5. Opcional: una página en la base Observation de Notion.
6. Registrar lo aprendido en la directiva (historial y lecciones) y sincronizar las copias.

## 6. Lecciones que ya costaron un error

- Una cota grande en una planta curva suele ser un **radio**, y una cota perpendicular da el **ancho**. Mirar su dirección antes de usarla como largo.
- Un Excel copiado de otro puente (valores repetidos como un 12 fijo) no cuenta como dato verificado.
- Si el usuario aclara una regla, se cambia en las tres partes: el Excel, las directivas y esta skill. Si hay duda entre dos lecturas de una instrucción, se aplica la más probable y se dice cuál.
- **MLINK `PorCriterio = true` + `Espacio = "Model"` sin otros filtros:** en `Reglas.cs` (`Motor.Evaluar`), `Espacio` no vacío activa `hayCriterio = true` y hace que una regla por handle arrastre todos los objetos visibles del espacio Modelo (`201 objeto(s)` en el panel). En vínculos explícitos por handles, usar siempre `PorCriterio = false` y `Espacio = ""`, y validar que `Sub = N` coincida con el N-ésimo literal numérico de la fórmula.
