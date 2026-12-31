# MLINK CAD (VinculosMetrado) 0.7.4: celdas del metrado vinculadas a sus objetos en AutoCAD / Civil 3D

> **0.7.4:** la paleta de secciones muestra siempre qué revisión se recorre, por su nombre y con la partida si la tiene. Reconoce revisiones de otras rutinas, declaradas en el DWG (diccionario `VMT_REVISIONES`), sin cambiar el plugin.

> **0.7.2:** avisa si una progresiva tiene más de un recuadro en la misma partida.

> **0.7.1:** con copias del mismo DWG en carpetas distintas ya no se mide ni se abre una por otra: con ruta se exige esa ruta, y con el nombre solo se avisa si hay varias. **Ir a los objetos** se detiene si AutoCAD no pasa al dibujo pedido.

> **Novedades 0.7.0:** en la paleta de secciones, **Ver solo la partida en revisión** y **Pasar a la siguiente al marcar**; comandos `MLINKSECMARCAR`, `MLINKSECIR`, `MLINKSECEXCEL` y `MLINKSECEXPORTAR`; la cinta y las paletas usan el nombre MLINK. Sin probar todavía en AutoCAD.

> **Novedades 0.6.0:** marca **MLINK** con comandos alias `MLINK*` (100 % compatible con `VMT*`), soporte **Multi-DWG** (`/api/dibujos`, `/api/abrir`, parámetro `dibujo` en evaluación y navegación), diagnóstico de **elementos ocultos** (`HIDEOBJECTS`, capas apagadas/inutilizadas y borrados) con botón para mostrarlos, doble clic / botón `◎ Ir` en las paletas `MLINKREV`/`MLINKSEC`, y soporte en el núcleo para reconocimiento personalizado de partidas (`PartidaManual` y `PerfilMetrado`).

Aplicación de Windows que abre un Excel de metrados y permite decir, celda por celda, **qué objetos del dibujo son la fuente del dato**. El vínculo es una **regla por criterio**: capas, tipos de objeto, bloques, espacio o layout, zona, texto cercano y, si hace falta, objetos elegidos a mano. La aplicación mide en el dibujo, compara con el Excel y, cuando el usuario lo confirma, escribe el valor medido en el Excel con respaldo previo.

No busca objetos cuyo valor se parezca al del Excel: la propuesta preliminar (del motor o de Claude) se hace por criterio, y el usuario la revisa en los dos sentidos, de la celda a los objetos y del objeto a las celdas.

Tiene tres piezas:

| Pieza | Qué hace |
|---|---|
| **Conector** (`VinculosMetrado.Conector.dll`, dentro de AutoCAD / Civil 3D) | Agrega el panel **Vínculos de metrado** a la pestaña **CoAD** de la cinta. Lee los objetos y sus medidas, evalúa reglas, selecciona y encuadra objetos (cambia de layout si hace falta), pide designar objetos o una zona y resalta por color sin modificar el dibujo. Sirve una API local en `http://localhost:7797` (2027), `7796` (2026), `7795` (2025) o `7794` (2024). |
| **Aplicación** (`VinculosMetrado.exe`) | Muestra las partidas, cada partida con el formato original del Excel y el editor de reglas con vista previa. Modo claro, nocturno o según Windows. Escribe en el Excel por COM. |
| **MCP** (servidor dentro de la aplicación, `http://localhost:7790/mcp`) | Permite a Claude ver y editar lo que muestra la aplicación: proponer y cambiar reglas, medir, ir a objetos y preparar la escritura. |

Para trabajar desde el propio Excel está el complemento aparte [VinculosMetradoExcel](../VinculosMetradoExcel/README.md). Usa el mismo núcleo y el mismo conector, y guarda las reglas, el avance y las notas dentro del libro. Los comandos `VMTCELDAS` y `VMTAGREGAR` avisan a la aplicación y al complemento, y basta con que uno de los dos esté abierto.

Diseño y decisiones: [DISENO.md](DISENO.md).

## Requisitos

- AutoCAD o Civil 3D 2024, 2025, 2026 o 2027 (Windows 64 bits). En 2024 (.NET Framework 4.8) el conector lleva junto a él `System.Text.Json` y sus dependencias.
- .NET 8 Desktop Runtime para la aplicación (lo instalan AutoCAD 2025 y 2026; con solo AutoCAD 2027 puede hacer falta instalarlo).
- Microsoft Excel, solo para escribir en el Excel. Leer el Excel no necesita Excel.

## Instalación

1. Ejecuta `Compilar.ps1` (o descarga el bundle ya compilado).
2. Doble clic en `Instalar.bat`. Copia `VinculosMetrado.bundle` a `%APPDATA%\Autodesk\ApplicationPlugins` sin permisos de administrador.
3. Abre AutoCAD o Civil 3D: debe aparecer `VinculosMetrado conector 0.4.2 listo en http://localhost:7797/` y, en la cinta, la pestaña **CoAD** con el panel **Vínculos de metrado**.
4. Pulsa **Vínculos de metrado** en la cinta, o escribe `VMT`, para abrir la aplicación.

Para que Claude Code use el MCP:

```powershell
claude mcp add --transport http vinculos-metrado http://localhost:7790/mcp
```

## Cómo se trabaja

1. **Abrir** y elegir la hoja de metrado. Por defecto se usa la primera hoja que empieza por `M.`.
2. Elegir el dibujo en **Dibujo**: lista los AutoCAD / Civil 3D abiertos con el conector. Con `↻` se vuelve a buscar.
3. Elegir una partida a la izquierda. Al centro se ve **la partida con el formato original del Excel**: solo sus filas, con los mismos anchos, colores, bordes, letras, celdas combinadas y formato de número. La pestaña **Lista de datos** muestra lo mismo en tabla, con valor del Excel, medido, diferencia, estado, regla y autor.
4. **Proponer**: el motor propone reglas por criterio para las celdas sin regla de la partida, usando:
   - el catálogo de capas de NomCapas (por ejemplo `503.<X>` → `*-*-CON*`);
   - los nombres de capa y de bloque del dibujo;
   - el texto del grupo, por ejemplo "ESTRIBO IZQUIERDO", si existe en el dibujo.

   Las reglas propuestas quedan como **propuesta**.
5. Revisar cada celda en el editor de la derecha. Cada cambio se mide al momento y los objetos se resaltan en AutoCAD. **Ir a objetos** los selecciona y encuadra.
6. **Confirmar** las reglas correctas. Solo las confirmadas se escriben en el Excel.
7. **Escribir** muestra el plan (celda, antes, después) y pide aceptar.

Cualquier celda se puede vincular, aunque no esté en una columna de medida: haz clic en ella en la vista de la partida, o escríbela en **Otra celda** (`F45`, `F31.2`). Las columnas de medida aparecen solas en su partida.

### Vista de la partida

- Muestra solo las filas de la partida, con el formato original. **Encabezado de la hoja** añade las filas de título de la hoja.
- La **esquina de color** de cada dato vinculable indica el estado. La gris indica que no tiene regla. Pasa el ratón para ver el valor medido y la regla.
- **Clic**: elige la celda y la abre en el editor. Si la celda tiene varios números dentro de una fórmula (`=AVERAGE(7.36,6.94)`), se elige cuál.
- **Doble clic**: va a los objetos en AutoCAD.
- **Ver valores medidos**: cambia los valores de los datos por lo medido, en azul.
- **Zoom**: con el deslizador o con Ctrl + rueda.

### Objetos a considerar y propiedades

En el editor, **Objetos a considerar** lista las clases de objeto del dibujo con su cantidad, por ejemplo `DIMENSION`, `MULTILEADER`, `INSERT`, `LWPOLYLINE`, `HATCH`, `3DSOLID`, `AECC_ALIGNMENT` o `AECC_TIN_VOLUME_SURFACE`. **↻ del dibujo** la vuelve a leer, limitada a las capas escritas arriba. Sin conexión se muestra una lista de referencia.

**Propiedades de esos objetos** lista lo que el conector lee de los objetos marcados, con cuántos lo tienen y ejemplos de valores:

| Objeto | Propiedades |
|---|---|
| Cotas | `Medicion`, `TextoCota`, `TipoCota` (Rotated, Aligned, Radial…), `EstiloCota` |
| Directrices múltiples | `Texto`, `Valor` (el número del texto), atributos del bloque, `EstiloDirectriz` |
| Bloques | Atributos, propiedades dinámicas, `EscalaX/Y/Z`, `Rotacion` |
| Polilíneas | `Longitud`, `Area`, `Vertices`, `Elevacion`, `AnchoConstante` |
| Círculos y arcos | `Radio`, `Diametro`, `AnguloTotal` |
| Sombreados | `Area`, `Patron`, `Escala` |
| Sólidos | `Volumen`, `AreaSuperficie` |
| Textos | `Texto`, `Valor`, `Altura`, `Estilo` |
| Civil 3D | Todas sus propiedades simples (`Length`, `StartingStation`, `Area2D`, `Name`…). En superficies de volumen, también `Corte`, `Relleno` y `Neto`. |
| Todos | `Color`, `TipoLinea` |

Uso de la lista:

- **Doble clic** en una propiedad la mide: medida **Propiedad**, o longitud, área o volumen si es una de esas.
- **Clic derecho** la agrega al **filtro por propiedad**.

### Estados

| Estado | Significado |
|---|---|
| Sin regla | La celda no tiene vínculo. |
| Propuesta | La regla es una propuesta (del motor, de Claude o tuya) pendiente de confirmar. |
| OK | Lo medido coincide con el Excel dentro de la tolerancia: 0.05 o 0.1 %, lo que sea mayor. |
| Difiere | Lo medido no coincide. |
| Sin objetos | La regla no encuentra objetos. |

### La regla de una celda

| Campo | Uso |
|---|---|
| Capas | Patrones con `*` y `?`; la coma separa opciones, `!` excluye y `=` exige coincidencia exacta. Ejemplo: `*-EXC*, !*TXT*`. No distingue mayúsculas ni tildes. |
| Objetos a considerar | Clases DXF del dibujo, por ejemplo `DIMENSION`, `MULTILEADER` o `AECC_*`. Vacío = todas. |
| Filtro por propiedad | Cláusulas separadas por `;`: `TipoCota=Rotated; Medicion>0.5; TIPO=ZAP*`. Con `=` y `!=` el valor es un patrón; `>`, `<`, `>=` y `<=` comparan números. |
| Tipos genéricos | Agrupaciones del motor (línea, polilínea, cota, directriz…). Se combinan con los objetos. |
| Bloques | Nombre del bloque. En los dinámicos, el nombre del bloque original. |
| Espacio | `Model`, el nombre de un layout o un patrón. Vacío = todos. |
| Zona | Polilínea cerrada o puntos marcados en AutoCAD. Cuenta el objeto cuyo centro cae dentro. |
| Texto cercano | El objeto cuenta solo si hay cerca un texto que cumple el patrón (radio en m). |
| Solo visibles | Ignora objetos en capas apagadas o inutilizadas. |
| Objetos a mano | Handles elegidos con **Designar…** o **+ selección**. Se suman al criterio. |
| Medida | Longitud, área, volumen, conteo, valor (cotas y números en textos) o propiedad (atributo o propiedad dinámica). **Auto** usa la unidad de la columna. |
| Combinar | Suma, promedio, conteo o máximo. |
| Factor / Dec. | Multiplicador final (número de veces, dos caras) y redondeo. |

El conteo cuenta **una vez por posición distinta** (directiva de metrados): dos bloques en el mismo punto cuentan uno.

Las unidades del dibujo se convierten con el factor del proyecto (**Preferencias**): 1 = m, 0.01 = cm, 0.001 = mm. Al conectar se sugiere según `INSUNITS`.

### Del objeto a la celda

Selecciona objetos en AutoCAD y pulsa **Objeto → celdas** en la aplicación, o **Celdas del objeto** en la cinta: se marcan las celdas que los usan y se salta a la primera.

### Cinta de AutoCAD y Civil 3D

El panel **Vínculos de metrado** está en la pestaña **CoAD**, la misma que usan los demás plugins CoAD. Se vuelve a crear si se cambia de espacio de trabajo.

| Botón | Comando | Qué hace |
|---|---|---|
| Vínculos de metrado | `VMT` | Abre la aplicación conectada a este dibujo. |
| Celdas del objeto | `VMTCELDAS` | Designa objetos y la aplicación muestra las celdas que los usan. |
| Agregar a la celda | `VMTAGREGAR` | Designa objetos y se agregan como fuente de la celda activa del Excel vinculado (o de la celda abierta en la aplicación). |
| Quitar resaltado | `VMTLIMPIAR` | Quita los colores del resaltado. |
| Conector | `VMTCONECTOR` | Estado del conector. |
| Volcar objetos | `VMTVOLCAR` | Revisión de lo que lee el conector. |
| Ayuda | `VMTAYUDA` | Lista de comandos. |
| Cambios (lista) | `VMTCAMBIOS` | **Con confirmación** o **Desactivado**: qué pasa al editar un objeto vinculado (se recuerda entre sesiones). |
| (dos líneas de texto) | | Celda del Excel del objeto seleccionado (`M. PTE 05!J368.1`, `2 celdas: J368.1, F368` o `Sin vínculo`) y su estado de revisión. El tooltip da partida, elemento y valor guardado. |
| Secciones | `VMTSEC` | Paleta de recuadros de estado por sección: recorrer, comentar y cambiar el estado. |
| Revisión elementos | `VMTREV` | Paleta de grupos de revisión para elementos de metrado (puentes, detalles, cotas): marca estado con la paleta oficial y colorea visualmente por *overrule* sin alterar capas del DWG. |
| Estado del objeto | `VMTESTADO` | Marca los objetos designados como Aprobado, Pendiente o Actualizado en el Excel, o les quita la marca. |

Si hay objetos seleccionados antes de pulsar, se usan esos. El pedido va primero al Excel con el complemento VinculosMetradoExcel y, si no está abierto, a la aplicación (nunca a los dos). Responde enseguida y hace el trabajo después, así AutoCAD no se queda esperando.

### Cambio de ventana (0.2.1)

- **De AutoCAD a Excel o a la aplicación**: con **Celdas del objeto** o **Agregar a la celda**, la ventana del Excel (o de la aplicación) pasa a ser la activa, con la celda seleccionada y el cursor en el centro de la ventana.
- **A AutoCAD**: con **Ir a objetos**, doble clic en un objeto, **Designar** o **Zona**, AutoCAD pasa a ser la ventana activa, la vista se centra en los objetos, quedan seleccionados y el cursor va al centro de la ventana.
- "Encuadrar en AutoCAD al elegir una celda" encuadra sin quitarle el foco a la ventana en la que se trabaja. Las herramientas MCP tampoco cambian de ventana.
- Windows solo deja traer una ventana al frente al programa que el usuario está usando. Por eso cada destino devuelve su ventana (`hwnd` en `/api/estado`, `/api/ir` y en la respuesta de `vmt_desde_cad`) y la activa quien hizo el pedido.

### Marcas de revisión por sección (0.3.0)

Trabaja sobre los recuadros `CONFORME`, `REVISAR`, `ERROR` y `NO APLICA` que dibujan [MetradoPerfilado](../MetradoPerfilado/README.md) (XDATA `MPF`), el metrado de desbroce 201.B (XDATA `MDB`, capas `95-EMET-…-201B`) y [PrepMetradoAlc](../../04_Obras_de_arte/PrepMetradoAlc/README.md) (XDATA `PMA`), los de 202 Corte (XDATA `MEX`) y 205.A Terraplén (XDATA `MTE`), y los de cualquier otra rutina que siga el formato de **Agregar una revisión**. No necesita Excel ni la aplicación.

| Comando | Qué hace |
|---|---|
| `VMTSEC` | Abre la paleta: filtro por estado o por marca, buscador, anterior y siguiente, comentario y botones de estado. Elegir una sección la encuadra. La lista de arriba dice qué revisión se recorre. **Ver solo Perfilado · 210.A en el dibujo** (o la revisión elegida) oculta los recuadros y objetos de las otras revisiones sin modificarlos y activa las capas de la que se revisa; al quitarla o cerrar la paleta todo vuelve a como estaba. Si guardas el DWG con la opción puesta, esas capas quedan activas. **Pasar a la siguiente al marcar** encuadra la sección que sigue a la marcada, con cualquier estado. Las dos opciones son independientes y se recuerdan. |
| `VMTSECMARCAR` | Lo mismo sin paleta: clic dentro de la sección, o selección de varias, estado y comentario. |
| `VMTSECIR` | Encuadra una sección por su nombre. |
| `VMTSECEXCEL` | Va a la fila de la sección en el reporte abierto en Excel (botón **Ver en Excel** de la paleta). Necesita VinculosMetradoExcel 0.5.0. |
| `VMTSECEXPORTAR` | Guarda las marcas en `<dibujo>_REVISION.csv`, junto al DWG. |

- **El estado del usuario manda.** Cambia la capa del recuadro y el estado del rótulo principal. El estado que dieron los controles se guarda al lado. **Quitar marca** lo restituye. El motivo y los rótulos por partida no cambian.
- **Varias revisiones en el mismo dibujo:** la misma progresiva puede tener un recuadro en 210.A y otro en 201.B. Se recorre una a la vez y cada una guarda sus marcas. Los comandos sin paleta preguntan la revisión.
- El buscador filtra también por el motivo: con la 201.B, `via existente` deja las secciones en que falta aprobar el descuento de la vía. **Conforme** lo aprueba, aunque la sección tenga otra observación en su motivo. Para rechazarlo o dar otro ancho, **Revisar** con un comentario (`No descontar`, `Descontar 5.20 m`): queda pendiente hasta volver a medir.
- `NO APLICA` (capa `95-EMET-NA`) es para secciones que no llevan la partida: no quedan por revisar. Con longitud medida dan un aviso.
- Cada marca queda **pendiente** hasta que su cambio se pasa al reporte. Si se vuelve a marcar después de leer la lista, sigue pendiente.
- `CONFORME` en una sección sin longitud medida da un aviso: el estado no agrega una medida al reporte.
- `MPFCAMBIA` y `PMACAMBIA` no tocan una sección con marca pendiente y, si ya está atendida, la dibujan con el estado del usuario.

**Dónde se guarda:** diccionario `VMT_REVISION` del DWG, un Xrecord por sección: 1 rutina, 2 sección, 3 estado del usuario, 4 estado calculado, 300 comentario, 301 respuesta, 70 pendiente (1) o atendida (0), 40 fecha, 41 fecha de atención. El XDATA de las rutinas no cambia.

**Agregar una revisión (0.7.4).** La rutina que dibuja los recuadros graba en el DWG:

1. En el diccionario `VMT_REVISIONES`, un Xrecord cuya clave es su aplicación de XDATA: 1 aplicación, 2 nombre, 3 partida (vacía si no corresponde), 4 sufijo de sus capas de estado (`-MURSEC`), 70 = 1 si sus trazos miden longitud. No uses `MPF`, `MDB`, `PMA`, `MEX` ni `MTE`.
2. En cada objeto, XDATA de esa aplicación con dos textos (código 1000): la sección y `ESTADO`, `ROTULO`, `MOTIVO` o `TRAZO`.
   - `ESTADO`: polilínea del modelo, una por sección, en `95-EMET-CONF`, `-REV`, `-ERR` o `-NA` más el sufijo.
   - `ROTULO`: texto que empieza por la sección y el estado (`MU01 180+370.00 REVISAR`).
   - `MOTIVO`: uno o varios textos con la observación.
   - `TRAZO`: polilínea que da la longitud, solo si la revisión la mide.

Si falta el paso 1, la revisión aparece como «Sin nombre» con el código de la aplicación. El reporte de Excel solo distingue por partida la 201.B, 202, 205.A y 210.A, por el título de la longitud o del área.

**Vínculo con el Excel (0.4.0):** el complemento [VinculosMetradoExcel](../VinculosMetradoExcel/README.md) 0.5.0 une cada fila del reporte por secciones con su recuadro, salta en los dos sentidos y pasa las marcas a la hoja. Sus herramientas MCP `vmt_secciones_…` son las que usa Claude para «revisa los cambios».

**Rutas locales:** todas aceptan `dibujo` (ruta completa, o nombre si no se repite) y trabajan sobre cualquier dibujo abierto, no solo el activo. Si el que se pide no está abierto, dan error y no tocan otro.

| Ruta | Qué hace |
|---|---|
| `/api/secciones/dibujos` | Dibujos abiertos en los que trabajó alguna de las dos rutinas. |
| `/api/secciones` | Las pendientes y las que tienen un aviso (`todas` para todas). |
| `/api/secciones/ir` | Pasa a ese dibujo y encuadra la `seccion`. Con `abrir`, lo abre si hace falta. |
| `/api/secciones/atender` | Las marca como atendidas, con la `fecha` leída y una respuesta. |

**Probado (2026-12-24):** compila para 2024, 2025, 2026 y 2027 sin errores y pasan las 18 comprobaciones de la lógica de marcas. En AutoCAD 2027 por consola, sobre dibujos de prueba: marcar, exportar, quitar, `NO APLICA`, guardar y reabrir, con AUDIT sin errores. La 0.3.0 se probó también con ventana: paleta (lista, filtros, estados, comentario, quitar, exportar, un solo `U`), `MPFCAMBIA` y las dos rutas. La 0.3.1 corrige dos marcas hechas en el mismo minuto (la segunda quedaba atendida sin verla) y el tamaño y los colores de la paleta, probado con ventana. La 0.3.2, también probada con ventana, no deja otra sección elegida cuando la recién marcada sale de la lista: **Siguiente** continúa desde ahí. En 2024, 2025 y 2026 solo está compilado.

**0.4.0:** agrega **Ver en Excel**, las rutas de arriba y una corrección: tras un `U`, la paleta elige la sección que quedó a la vista. Probado en AutoCAD 2027 con copias de dibujos reales (0.4.0 y 0.4.1): los totales por estado y las longitudes de 210.A y 201.B coinciden con sus reportes, marcar una partida no toca la otra, y leer un dibujo tarda menos de 0,6 s.

**0.4.2:** marcar como atendidas ya no se detiene con AutoCAD en segundo plano, ir a una sección funciona con el dibujo en una lámina, y un pedido que vence sin empezar no se ejecuta más tarde. Falta repetir la prueba con estas correcciones.

### Revisión por grupos de elementos (`VMTREV`, 0.5.0)

Generaliza la paleta `VMTSEC` para revisar cualquier elemento de metrado (puentes, detalles de acero, cotas, directrices, recuadros `_SUSTENTOS`), de forma **independiente de Excel** (funciona con Excel cerrado y también puede importar el índice de vínculos si está abierto):

- **Grupos de revisión:** guarda uno o varios grupos por partida o frente (p. ej. `504.A - Subestructura`, `504.A - Losa y Vigas`) en el diccionario `VMT_REVISION_GRUPOS` del DWG (un solo `U` deshace cualquier cambio; 100 % compatible con `AUDIT`).
- **Paleta oficial de 6 estados:** `Aprobada` (verde), `Directo` (azul), `Supuesto` (naranja), `Revisar` (amarillo), `Alerta` (rojo), `No aplica` (gris) y `Quitar marca`.
- **Coloreado visual no destructivo:** refleja el estado de cada elemento sobre el dibujo usando `DrawableOverrule` (`Colorear en dibujo`, activable/desactivable), sin modificar capas ni colores reales del DWG.
- **Comandos:** `VMTREV` (paleta), `VMTREVAGREGAR` (agrega selección al grupo activo), `VMTREVMARCAR`, `VMTREVEXPORTAR` (`<dibujo>_REV_<grupo>.csv`).

### Mejoras del núcleo y soporte *headless* (`accoreconsole`, 0.5.0)

- **Modo consola (`accoreconsole` / `VMT_HEADLESS=1`):** el conector omite automáticamente el servidor HTTP, la cinta y el vigilante en consola; `VMTVOLCAR` admite ruta de salida por variable de entorno `VMT_VOLCAR_SALIDA` para extracciones por lotes sin UI.
- **Reglas avanzadas (`Reglas.cs`):** nuevos campos opcionales `HandlesRestar` (handles con signo negativo para traslapes/huecos) y `Offset` (ajuste lineal constante en m), más parser nativo `Motor.RangoVariable` y propiedades virtuales `PromedioVariable` / `MinVariable` / `MaxVariable` para cotas con rango variable (`VAR 0.65-0.80`, `VAR 4.55-<>`).
- **Fichas de objetos textuales/compuestos (`Proyecto.cs`):** `ObjetoVinculado` incorpora `ValorTexto`, `EsTextualOCompuesto()` y `AplicarValorRecortado(...)` para almacenar el valor recortado (ej. `0.15` o `1/2"`) y preservar la versión completa del texto original en `Comentario` (`"Acero Z1: 1/2\" @ 0.15"`).
- **174/174 pruebas unitarias** pasan (`Compilar.ps1`, 2024–2027).

### Fichas de objetos (0.2.2)

- Al medir con detalle, el conector envía también el **texto visible** de cada objeto (el texto reemplazado de una cota, aunque tenga `<>`, o el de un MText sin códigos de formato). El complemento de Excel lo guarda en la ficha del objeto (VMX 0.4.3) para verlo sin AutoCAD.
- La aplicación VMT y el complemento comparten el núcleo: las fichas (`Objetos` de cada celda del proyecto) viajan en el mismo JSON. Un libro guardado con una versión anterior se abre sin fichas.

### Cambios en objetos vinculados (0.2.3)

- Necesita Excel abierto con el complemento VinculosMetradoExcel 0.4.4. Cada 8 segundos el conector le pide un índice liviano de los objetos vinculados (handle → celdas). Solo se transfiere de nuevo si cambió. Los eventos de AutoCAD consultan ese índice en memoria, sin llamadas a Excel.
- **Con confirmación**: al terminar un comando que editó objetos vinculados (estirar con pinzamientos, MOVE, propiedades…), aparece junto al cursor `Cambio en objeto vinculado 2C4 (M. PTE 05!J368.1) [Aprobar/Pendiente/Omitir] <Aprobar>`.
  - **Enter** repite la última opción elegida, que se guarda en `%APPDATA%\VinculosMetrado\conector.json` junto con el modo.
  - **Esc** u **Omitir** no marca nada.
  - **Aprobar** y **Pendiente** guardan el estado en la ficha del objeto, con la medida anterior. Excel vuelve a medir esas celdas, así la ficha queda con `1.7 → 1.6`.
- **Desactivado**: no pregunta ni marca.
- Solo se vigila el dibujo del libro (`Proyecto.Dwg`). UNDO, REDO, guardar y los comandos `VMT…` no cuentan como edición.
- No escribe nada en el DWG. Si Excel está cerrado, el cambio no se marca; no hay respaldo en el dibujo.

### Propiedades de los objetos (0.2.4)

- Ruta `/api/propiedades` (`handles`): devuelve las propiedades de esos objetos. La usa la ventana **Procesar objetos** del complemento de Excel (0.4.5) para elegir qué propiedad se toma como medida.

### AutoCAD bloqueado y versión de compilación (0.2.7)

- Antes de `/api/ir`, `/api/designar`, `/api/zona` y `/api/resaltar` el conector comprueba si AutoCAD puede atender: con un **cuadro de diálogo abierto** (la ventana principal queda deshabilitada, o CMDACTIVE 8) o un **comando en curso** (CMDACTIVE 1, 2, 4 o 64) responde al momento **409** con `error`, `bloqueo` (`modal`, `comando` u `ocupado`), `comando` (CMDNAMES), `ventana` (título del cuadro) y `hwnd` (para traerlo al frente), en lugar de esperar hasta el tiempo de espera. `/api/ir` espera como máximo 20 s.
- Ruta nueva `/api/cancelar`: cancela el comando en curso (Esc Esc). Un cuadro de diálogo no se cierra desde fuera: lo cierra el usuario.
- `/api/estado` añade `compilacion` (versión+commit y fecha de compilación), `ocupado` (CMDACTIVE), `comando` y `modal`.
- `ClienteCad`: `CadOcupadoException`, `ComprobarLibre()` (detecta el cuadro de diálogo desde Windows, con cualquier versión del conector), `Libre()`, `CancelarComando()`, `TraerBloqueo()`, `Conector` y `Compilacion`.
- La constante de versión del conector decía 0.2.5 aunque el paquete era 0.2.6 (el mensaje «conector … listo» y `/api/estado` mostraban 0.2.5); ahora coincide. `Instalar.ps1` lee la versión del paquete instalado en lugar de tenerla fija.

### Ventana activa y puntero opcionales (0.2.6)

Al enviar objetos a Excel (VMTCELDAS, VMTAGREGAR), el conector respeta lo que pide el destino: si responde sin ventana (`hwnd` 0) no cambia de ventana, y con `"cursor": false` no mueve el puntero. El complemento de Excel 0.4.12 lo pide así según su ventana de Configuración. El cliente (`ClienteCad`) también tiene `ActivarAlIr` y `CentrarCursor` para no traer AutoCAD al frente ni mover el puntero al ir a los objetos.

### Lectura más rápida (0.2.5)

- Las lecturas del dibujo (`/api/evaluar`, `/api/objetos`, `/api/clases`, `/api/propiedades`, `/api/contexto`) se hacen enseguida en el contexto de la aplicación. Antes esperaban a que AutoCAD quedara libre para un comando, y con AutoCAD en segundo plano eso podía demorar. Si una lectura directa falla, se reintenta como antes.
- Los objetos leídos quedan en memoria hasta que el dibujo cambie: cualquier alta, cambio o borrado invalida la copia. Así medir varias veces seguidas no vuelve a recorrer todo el dibujo. Una lectura de más de 0,5 s queda en `%TEMP%\VinculosMetrado.log`.

### Aspecto y modo nocturno

- El botón de la luna o el sol, arriba a la derecha, cambia entre modo claro y nocturno. En **Preferencias** también está **Sistema**, que sigue el modo de Windows y cambia solo.
- En modo nocturno, la hoja de la partida usa papel oscuro: el texto y los bordes negros pasan a claros. Las celdas con relleno de color conservan sus colores originales.
- La barra de título de la ventana también se oscurece en Windows 10 y 11.

## Comandos

| Comando | Qué hace |
|---|---|
| `VMT` | Abre la aplicación conectada a este AutoCAD. |
| `VMTCELDAS` | Objeto → celdas: la aplicación muestra qué celdas usan los objetos designados. |
| `VMTAGREGAR` | Agrega los objetos designados como fuente de la celda abierta en la aplicación. |
| `VMTLIMPIAR` | Quita el resaltado de objetos. |
| `VMTCONECTOR` | Muestra el estado del conector y lo reinicia si está detenido. |
| `VMTVOLCAR` | Vuelca a `%TEMP%\VinculosMetrado_objetos.json` los objetos tal como los lee el conector, para revisar medidas, capas y espacios. |
| `VMTESTADO` | Marca los objetos designados (Aprobado, Pendiente, Actualizado o Limpiar) en el Excel vinculado. |
| `VMTCAMBIOS` | Modo de los cambios en objetos vinculados: Confirmación o Desactivado. |
| `VMTMARCAR` | Lo lanza el conector tras una edición en modo Con confirmación (no hace falta escribirlo). |
| `VMTSEC`, `VMTSECMARCAR`, `VMTSECIR`, `VMTSECEXCEL`, `VMTSECEXPORTAR` | Marcas de revisión por sección (ver *Marcas de revisión por sección*). |
| `VMTAYUDA` | Lista los comandos. |

## Herramientas MCP

| Herramienta | Qué hace |
|---|---|
| `vmt_estado`, `vmt_partidas`, `vmt_celdas` | Ver el Excel, sus partidas y sus celdas con valor, regla y estado. |
| `vmt_capas`, `vmt_clases`, `vmt_objetos` | Conocer el dibujo: capas, bloques, layouts, clases de objeto con sus propiedades, y objetos con sus medidas. |
| `vmt_regla_ver`, `vmt_regla_poner`, `vmt_regla_quitar` | Leer y editar reglas. Lo que pone Claude queda como propuesta. |
| `vmt_proponer`, `vmt_probar`, `vmt_confirmar` | Proponer por criterio, medir y confirmar (solo si el usuario lo pide). |
| `vmt_ir`, `vmt_celdas_de_objeto` | Ir a los objetos de una celda y ver qué celdas usan un objeto. |
| `vmt_desde_cad` | Lo usa la cinta de AutoCAD (`VMTCELDAS`, `VMTAGREGAR`). |
| `vmt_config` | Cambiar el factor de unidades y las tolerancias. |
| `vmt_escribir` | Sin `confirmar=true` devuelve solo el plan; con él escribe (respaldo, comentario y color). |
| `vmt_informe` | Guarda el informe CSV junto al Excel. |

Las herramientas corren en la ventana: lo que cambia Claude se ve al momento.

## Dónde se guardan los datos

- **Reglas**: `<excel>.vmt.json` junto al Excel, como JSON legible. Cada regla guarda su celda y una **huella** de la partida, el grupo, el elemento y la columna. Si se insertan filas en el Excel, al abrirlo la regla se mueve sola a su nueva celda y se avisa.
- **Preferencias de la aplicación**: `%APPDATA%\VinculosMetrado\preferencias.json` (tema, tamaño de letra, resaltado, vista previa y puerto MCP).
- **El DWG no se modifica.** El resaltado usa un *overrule* de dibujo y desaparece al cerrar.

## Escritura en el Excel

La escritura sigue la directiva de metrados:

- Se escribe **por COM**. Si el libro ya está abierto en Excel, se escribe ahí y el usuario guarda cuando lo revise.
- Antes de la primera escritura de la sesión se hace un **respaldo idéntico, verificado por hash**, en `_RESPALDO_antes_vinculos_AAAAMMDD` junto al Excel.
- Solo se escriben reglas **confirmadas**, y solo cuando el valor medido cambia.
- Si el dato es un número dentro de una fórmula (`=AVERAGE(7.36,6.94)`, celda `F31.2`), se cambia ese número y la fórmula se conserva.
- Cada celda escrita lleva un **comentario** con el valor anterior, el DWG, la regla y el número de objetos. Si está activado en Preferencias, se pinta azul claro `RGB(221,235,247)`, el color de dato directo del plano.

## Informe

**Informe CSV** (o `vmt_informe`) guarda, por celda, estos datos separados por `;`:

- partida, celda, grupo, elemento y columna;
- valor del Excel, valor medido y diferencia;
- estado, regla, objetos y capas;
- autor y motivo.

## Qué está probado y qué no

| Probado | Cómo |
|---|---|
| Lectura del Excel, detección de partidas y unidades, reglas, objetos y filtros por propiedad, formato de número, propuesta, proyecto e informe | 81 pruebas automáticas (`tests/Pruebas`). |
| Análisis de un metrado real de puente | 35 partidas detectadas en la hoja `M. PTE xx`, con bloques de partidas compartidas y números dentro de fórmulas. |
| Lectura de objetos y evaluación de reglas dentro de AutoCAD 2027 | `accoreconsole` en un dibujo nuevo, con dos casos. Regla de capa, tipo y texto cercano: da los 50 m² esperados. Cotas y directriz múltiple: `DIMENSION` + `TipoCota=Rotated` + `Medicion` suma 10 + 5 = 15 y deja fuera la alineada; la directriz se lee con `Valor` 4.25. |
| Vista de la partida con formato original | Con el metrado de puente: rellenos, bordes, combinadas, columnas ocultas y formato de número. |
| Aplicación y MCP | Abiertos con el metrado real: partidas, celdas, regla puesta por MCP (aparece al instante en la ventana) e informe. |
| Conexión con AutoCAD 2027 abierto | La aplicación se conectó a un dibujo real y leyó sus clases de objeto y propiedades (`/api/clases`). |
| Modo claro y nocturno | Capturas de la aplicación en los dos modos. Pedido `vmt_desde_cad` con la acción "agregar". |
| Carga del conector 0.2 | `accoreconsole` 2027: carga sin la cinta, que no existe ahí, y los comandos responden. |

Falta probar, con AutoCAD abierto y la interfaz:

- la cinta dentro de AutoCAD y Civil 3D con interfaz, y los botones `VMTCELDAS` y `VMTAGREGAR`;
- la API HTTP del conector: medir, ir a objetos, designar, zona y resaltar;
- Civil 3D (superficies, alineamientos y corredores por reflexión);
- la escritura por COM en un Excel de prueba.

## Desinstalar

`Desinstalar.bat` quita el bundle. Las reglas (`.vmt.json`) y las preferencias no se tocan.

## Compilar desde el código fuente

```powershell
.\Compilar.ps1
```

`Compilar.ps1` compila el conector para 2024 (net48), 2025, 2026 y 2027, la aplicación (net8.0-windows) y las pruebas, y arma `VinculosMetrado.bundle`.

Los intermedios de la aplicación van a `%TEMP%\VinculosMetrado\obj`: en una carpeta sincronizada con Google Drive, la creación del `.exe` falla.

| Carpeta | Contenido |
|---|---|
| `src/Nucleo` | Sin AutoCAD: lectura del .xlsx, partidas, reglas, motor y proyecto. La comparten el conector, la aplicación y las pruebas. |
| `src/Conector` | Plugin de AutoCAD: API local, lector de objetos y acciones. |
| `src/App` | Aplicación WPF, sesión, MCP y escritura en Excel. |
| `tests/Pruebas` | Pruebas del núcleo. Con `--excel <ruta>` vuelca el análisis de un metrado real. |
