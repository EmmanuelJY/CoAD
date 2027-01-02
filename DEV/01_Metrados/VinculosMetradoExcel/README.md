# MLINK Excel (VinculosMetradoExcel) v0.9.4: el metrado vinculado con AutoCAD desde el propio Excel

> **0.9.4:** la observada grave se muestra solo como **Error** en todas las vistas, contadores, filtros y en las respuestas MCP (se sigue guardando como Observada grave). El combo de grupo de la compacta usa filas como datos con plantilla y el tema estira el contenido elegido (`HorizontalContentAlignment`), así el avance «x/y» ya no se recorta después de elegir otro grupo.

> **0.9.3:** en la ventana Revisión (compacta y completa), la celda, su estado, su valor y su elemento (columna · elemento; en la completa también objetos y otros grupos) comparten una sola fila, con rótulos pequeños encima (CELDA · ESTADO · VALOR · ELEMENTO). El elemento se corta con «…» y se ve entero en el tooltip. Los rótulos se ocultan en **⋯ Grupos › Mostrar rótulos de la celda** (activados por defecto).

> **0.9.2:** la lista de estados del panel sale para **cualquier celda**: si no está en ningún grupo muestra «Sin estado» (antes «Sin revisión») y, al elegir otro estado, la celda se agrega al grupo con el código de su partida (se crea si no existe). En la ventana Revisión, la celda, su estado y su valor van en **una sola fila** (columna, elemento, objetos y otros grupos en una línea pequeña debajo; la fecha de marca en el tooltip del estado) para dar más espacio a las notas. Íconos de estado con la fuente de íconos de Windows (Segoe Fluent Icons / MDL2) en botones, lista, contadores y panel, y sin el doble check en Aprobada.

> **0.9.1:** nuevo estado **Sin estado** (◌, gris azulado): la celda sigue en el grupo pero sin etapa ni color de MLINK, y recupera su relleno original; no cuenta como cerrada y su contador solo aparece si hay alguna. Se pone con su botón, la tecla 7, la lista del panel o `vmt_revisar` con estado «Sin estado». Los ocho botones de estado pasan a ir **sin relleno**: recuadro, símbolo y texto del color del estado; el actual lleva ✓, recuadro más grueso y negrita.

> **0.9.0:** **Pendiente** también se elige a mano (botón, tecla 6, lista del panel y `vmt_revisar` con estado Pendiente), aunque la celda tenga dato; sin dato, MLINK la sigue poniendo sola. En el panel, el estado se muestra y se cambia en una sola lista desplegable en la línea de la celda (sin el indicador aparte), con los siete estados y un punto de color. En la ventana Revisión los siete botones de estado son iguales: relleno sólido del color del estado, texto blanco, más compactos y del mismo tamaño en las dos vistas; el actual lleva ✓ y un anillo.

> **0.8.9:** la pestaña de la cinta y el panel se llaman solo **MLINK**. En el panel, el estado de revisión se elige en una **lista desplegable** con todos los estados (el primero es Pendiente o Por verificar, según el valor). En la vista completa de la ventana Revisión, el botón **⋯ Grupos** va junto al recuadro de grupos, cada grupo muestra también su porcentaje cerrado, y el resumen por estado (contadores y barra) pasa encima del detalle de la celda. El título **Notas**, sus botones y la nota rápida quedan fijos: solo se desplazan las tarjetas de notas. **⧉ Nota en ventana** abre una ventana con el editor completo (Markdown en vivo, categoría y propiedades) para escribir una nota nueva, y **⧉ En ventana** en cada nota la edita allí. El combo de grupo de la compacta ya no recorta el avance. En el **Índice** se quita «Con alertas»: las notas solo se cuentan (no son alerta); la única alerta es que el dibujo difiera. Columnas: Partida, Avance, Estados, Cerradas, Nombre, Und, Notas y Dif.

> **0.8.8:** el **estado de revisión se cambia también desde el panel lateral** (pestaña Celda): si la celda está en algún grupo, aparecen los seis botones de estado y los grupos que la tienen; el cambio se copia a todos sus grupos, pinta la celda según Configuración › Revisión y actualiza la ventana Revisión si está abierta. En la vista completa el recuadro de **grupos va encima de la lista de celdas** (ya no en una columna aparte), con cada grupo en una línea: nombre, barra de estados y cerradas/total. En la compacta solo el nombre y «21/30», alineado a la derecha del combo.

> **0.8.7:** cada grupo de revisión muestra su avance como **cerradas/total** (p. ej. «21/30»: aprobadas y no aplica sobre el total). En la vista completa los grupos van en un recuadro a la izquierda, como lista seleccionable con su barra de estados; en la compacta se eligen en el combo de arriba, que ahora ocupa todo el ancho libre. Con una celda elegida, la celda, sus datos y los botones de estado quedan **fijos** y solo se desplazan las notas. Los seis botones de estado tienen el mismo estilo: fondo del tema con texto y recuadro del color del estado; el estado actual va relleno con texto blanco.

> **0.8.6:** **partidas repetidas independientes**: cuando un mismo código aparece varias veces en la hoja (p. ej. 501.A en dos estructuras), cada aparición se muestra numerada («501.A (1)», «501.A (2)») y su avance sale solo de las celdas en revisión dentro de **su** rango de filas; una puede quedar Completa sin la otra. Las revisiones siguen siendo de una sola celda y los grupos de revisión siguen siendo libres: un grupo puede reunir las celdas de varias partidas (o de las dos 501.A) y una celda puede estar en varios grupos. **Avance por estado**: una barra de colores con un tramo por estado (Aprobada, No aplica, Corregida, Observada, Error, Por verificar, Pendiente) en la ventana Revisión, en «Partida y avance» del panel (con la cantidad de cada estado y los grupos que tienen celdas de la partida) y en el Índice, con una columna **Estados** por partida. La vista completa de la ventana Revisión usa **filas de dos líneas más altas** (celda, columna, estado y valor arriba; elemento y última nota abajo) y una lista más ancha; la compacta sigue en una línea. `vmt_partidas` devuelve la etiqueta numerada y los estados de revisión de cada partida. No cambia el conector de AutoCAD (0.7.4).

> **0.8.5:** todos los estados tienen color: **Pendiente** en naranja claro y **Por verificar** en lila, además de los que ya tenían. Las celdas que ya estaban en revisión se pintan solas la primera vez que se abre la ventana Revisión. Al quitar una celda de todos sus grupos vuelve su color de antes. El filtro de la lista usa los nombres de los botones: **Todas**, **Sin cerrar** (antes «Por revisar»), Pendiente, Por verificar, Observada, **Error** (antes «Observada (error)»), Corregida, Aprobada y No aplica. `=VMT.ESTADO` ya no responde «Propuesta». No cambia el conector de AutoCAD (0.7.4).

> **0.8.4:** en la vista compacta de **Revisión**, el avance muestra el ícono y la cantidad de cada estado, como la 0.7. En el panel, la etiqueta junto a la celda muestra su **estado de revisión** (Por verificar, Observada, Aprobada…, o «Sin revisión» si no está en ningún grupo) en lugar del estado de la regla antigua (Propuesta, Confirmada). No cambia el conector de AutoCAD (0.7.4).

> **0.8.3:** la ventana **Revisión** se parece más a la 0.7: la lista tiene filas chatas de una línea (celda · columna — elemento «última nota» y valor). La vista **compacta** conserva todos los filtros y botones de la completa, con todo un poco más chico. Al editar una nota en la compacta se ve el formato en vivo, sin barra de herramientas. Se quita de la ventana la casilla **Pintar la celda en Excel** (sigue en Configuración › Revisión). No cambia el conector de AutoCAD (0.7.4).

> **0.8.2:** la ventana **Revisión** junta lista, estados y notas en las dos vistas. La **compacta** vuelve a mostrar la lista de revisión (arriba, con filtro y búsqueda) y la celda elegida abajo; un divisor arrastrable reparte el alto. En las dos vistas hay una **nota rápida** siempre visible (Enter guarda) y la nota más reciente de la celda se abre sola al entrar; **＋ Con formato** pasa lo escrito al editor completo. No cambia el conector de AutoCAD (0.7.4).

> **0.8.1:** la revisión se simplifica. Se retira el **sistema de reglas por criterio** (la variabilidad de los planos no da propiedades repetibles): los objetos de cada celda se eligen a mano, y se quitan **Proponer**, **Confirmar regla**, **Escribir confirmadas**, la opción de Configuración y las herramientas MCP `vmt_regla_poner`, `vmt_proponer` y `vmt_confirmar`. El **estado de la celda** es lo que cuenta: se quita el sustento (Directo, Supuesto), la categoría de nota Supuesto y las propiedades «Plano o lámina» y «Consultar a». Las notas son opcionales: una observada ya no pide nota. Se retira la pestaña **Revisión** del panel. La ventana **Revisión** tiene seis botones de estado (Por verificar, Observada, Error, Corregida, Aprobada, No aplica), notas como en la pestaña Notas (una fila por nota, clic la despliega, doble clic la edita) y una **vista compacta** con una celda a la vez y notas rápidas. El Índice y «Partida y avance» muestran las celdas revisadas. No cambia el conector de AutoCAD (0.7.4).

> **0.8.0:** revisión por **estados de celda**: Pendiente, Por verificar, Observada (amarillo, o rojo si es error), Corregida (azul, la pone MLINK cuando cambia el valor de una observada), Aprobada (verde) y No aplica (gris). Directo y Supuesto dejan de ser estados y pasan a ser el **sustento** del dato. Una celda en varios grupos tiene un solo estado. Solo hay **notas**: los comentarios de la revisión pasan a ser notas, con título, categoría y propiedades (etiquetas, plano o lámina, consultar a, prioridad y las que agregues), y se escriben con un editor de **Markdown en vivo**. **Revisión** se rehízo: lista con el título de la última nota y la nota completa en la misma ventana, grupos que reúnen otros grupos. El panel suma la pestaña **Revisión** (celdas por revisar), cambia de pestaña con un clic y pierde los botones que saltaban a otras pestañas. Nueva ventana **Rangos de partida**. Los **criterios de regla** quedan en pausa (Configuración › Revisión): el panel solo pide los objetos a mano. Cinta reordenada por grupos. No cambia el conector de AutoCAD (0.7.4).

> **0.7.10:** **Revisión celdas** muestra las notas de la celda elegida. Con la casilla «Resolver la nota al aprobar» (activa al inicio, se recuerda), marcar la celda Aprobada o No aplica da también por resueltas sus notas abiertas; las de Referencia y Medición no se tocan. Cada nota tiene además **Resolver** / **Reabrir**. El texto propio de la revisión pasa a llamarse «comentario» en los botones. No cambia el conector de AutoCAD (0.7.4).

> **0.7.9:** correcciones de una inspección del código. Las celdas de **Revisión celdas** siguen a su fila al insertar, borrar o mover filas; si se borra la suya quedan como «(borrada)». No se escribe un valor medido en otro dibujo, ni en una celda que cambió desde que se analizó, ni sobre un cálculo con referencias. Cerrar guardando y **Guardar como** conservan lo último leído. Si los datos del libro no se pueden leer, se guarda una copia en `%APPDATA%\VinculosMetrado\rescatados`. Con varios AutoCAD abiertos se conecta al que tiene el dibujo del libro. No cambia el conector de AutoCAD (0.7.4).

> **0.7.8:** abre y recorre celdas más rápido. Al abrir un libro sin cambios se analiza el archivo del disco, sin `SaveCopyAs`. Al entrar en una celda se leen sus objetos y se muestran; lo leído se escribe en el libro al guardarlo, no en cada celda, y recorrer celdas ya no deja el libro como modificado. Un objeto sin valor posible queda en blanco.

> **0.7.7:** en **Revisión celdas** la fila elegida queda resaltada en la lista y se suelta al pasar a otra celda en Excel; se retiró la casilla «Resaltar celda y fila» (la **Guía fila/col** sigue en la cinta). En el panel, los **objetos vinculados** muestran solos su valor (longitud de una cota o línea, área de un sombreado…) aunque la regla sea «Automática», al vincularlos y al abrir Excel. Es informativo: no cambia el valor medido de la celda. No cambia el conector de AutoCAD (0.7.4).

> **0.7.6:** en **Revisión celdas**: pasa a la celda siguiente al poner un estado, ordena la lista y busca por celda o rango, elemento o comentario. En el **Índice**, el color de la fila es el avance (verde: completa o revisada; azul: en proceso) y las alertas van aparte, en naranja. No cambia el conector de AutoCAD (0.7.4) ni los datos guardados en el libro.

> **0.7.5:** en **Toda la celda** se puede quitar cualquier objeto elegido a mano, también los de un número (`.1`, `.2`…); la fórmula de Excel no cambia. **Procesar** ya no da por distintos los dibujos cuando un número tiene el DWG escrito en su regla y el listado de la celda no: solo se detiene si los objetos son de dibujos diferentes, y los nombra. No cambia el conector de AutoCAD, que sigue en 0.7.4.

> **0.7.4:** el reporte por secciones reconoce 202 y 205.A por el título de su columna de área, y no pide longitud a las partidas que no la miden.

> **0.7.3:** los DWG de un libro con nombres que empiezan igual (…CORR-1, …CORR-16) ya no comparten alias. En un libro que los tenga repetidos, la medición se detiene y pide elegir otra vez el dibujo.

> **0.7.2:** la ventana **Procesar** y la prueba de reglas pasan por la misma comprobación. La primera vez que se mide, el libro recuerda la carpeta del dibujo: hazlo con el DWG vigente. Para cambiarla, regístralo en las fuentes DWG del libro.

> **0.7.1:** no mide en una copia del DWG de otra carpeta. Compara con la ruta registrada en el libro y, si solo tiene el nombre, avisa cuando hay varios abiertos iguales. El instalador ya no borra las opciones de Excel del usuario.

> **Novedades 0.7.0:** pestaña **MLINK · Metrados**, corrección de teclado en ventanas no modales (`Revisión celdas` y `Cambios y avance`), doble clic / `◎ Ir` bidireccional sin cambiar de fila, advertencia de elementos ocultos (`HIDEOBJECTS` / capa apagada o inutilizada) con botón de restauración, **Copiar / Pegar metadatos** + aviso discreto tras `Ctrl+C`/`Ctrl+V`, soporte **Multi-DWG** (selector por regla y pregunta antes de abrir DWG cerrados), personalización del reconocimiento de partidas (**Definir partida** y **Perfiles planilla**), y exclusión automática de fórmulas derivadas en `+ Desde partida`.

## Qué hace

Complemento de Excel que trabaja en los dos sentidos con AutoCAD o Civil 3D. Al elegir una celda del metrado, un panel lateral muestra:

- su partida y el avance;
- los objetos del dibujo de donde sale el dato (doble clic y AutoCAD los selecciona);
- la fórmula, con explicación de cada referencia;
- sus notas (título, categoría, propiedades y texto en Markdown).

Desde AutoCAD, la cinta salta a la celda que usa lo seleccionado o agrega objetos a la celda activa. Las reglas, el avance y las notas quedan **dentro del libro**.

Es un proyecto aparte de [VinculosMetrado](../VinculosMetrado/README.md), con el que comparte el núcleo (lector de partidas, reglas, medición) y el conector de AutoCAD. La aplicación VMT sigue sirviendo para trabajar fuera de Excel.

Mejoras y correcciones pendientes registradas: [MEJORAS_PENDIENTES.md](MEJORAS_PENDIENTES.md).

## Requisitos

- Excel de escritorio para Windows de 64 bits, versión 16 (Microsoft 365, 2016, 2019, 2021 o 2024), y el runtime de escritorio de .NET 8 (x64). Probado con Microsoft 365. Excel de 32 bits, Excel para Mac y Excel en la web no cargan el complemento.
- Para medir y navegar: AutoCAD o Civil 3D 2024, 2025, 2026 o 2027 con el conector de VinculosMetrado instalado (su `Instalar.bat`).

## Instalación

1. Ejecuta `Compilar.ps1`. Deja `dist\VinculosMetradoExcel.xll`.
2. Con Excel cerrado, doble clic en `Instalar.bat`. Copia el `.xll` a `%APPDATA%\Microsoft\AddIns` y lo registra para el usuario, sin permisos de administrador.
3. Abre Excel: aparece la pestaña **Metrados**.

Para probar sin instalar: Excel → Archivo → Abrir → `build\bin\publish\VinculosMetradoExcel64-packed.xll` → Habilitar.

## Uso

1. Abre el metrado y pulsa **Analizar hoja**. Si el libro ya tiene datos de VMT, se analiza solo al abrirlo (botón **Analizar al abrir**). Si junto al Excel existe un `<libro>.vmt.json` de la aplicación VMT, sus reglas se importan al libro.
2. Abre AutoCAD con el dibujo y pulsa **Conectar AutoCAD**. Se conecta solo si ya estaba abierto.
3. Elige una celda. El panel se actualiza y, si la celda tiene objetos, los mide en el dibujo.
4. En **Objetos vinculados**:
   - doble clic en un objeto: se selecciona y encuadra en AutoCAD;
   - **Designar en AutoCAD…**: eliges los objetos fuente a mano y sus marcas (handles) se guardan en la celda;
   - Supr: quita los objetos elegidos a mano.
5. **Medir partida** mide las celdas con objetos de la partida donde está el cursor.
6. **✎ Escribir medido** (panel) escribe el valor medido en la celda. Antes de la primera escritura copia el archivo a `_RESPALDO_antes_vinculos_AAAAMMDD` y verifica la copia con su hash.
7. La revisión se hace en la ventana **Revisión** (ver más abajo).

### Panel lateral (tres pestañas: Celda, Notas e Índice)

Las pestañas cambian con un solo clic, también después de moverse por las celdas. La pestaña **Celda** tiene secciones desplegables:

| Sección | Contenido |
|---|---|
| Cabecera | Celda, partida, elemento, columna y unidad; valor del Excel, valor medido y su diferencia; etiqueta con el estado de revisión de la celda (o «Sin revisión»). Si la fórmula tiene varios números, se elige cuál vincular. |
| Partida y avance | Datos de la partida y cómo va su revisión: celdas aprobadas, no aplica, observadas, corregidas y por verificar. Estado de avance (Pendiente, En proceso, Completa, Revisada) y **Medir partida**. |
| Objetos vinculados | Estado (✔ aprobado, ⚑ pendiente, ↻ actualizado), handle, objeto, **Valor**, **Comentario**, capa y origen (criterio o a mano). **Valor** muestra la medida del objeto (en vivo, o la última guardada en gris y cursiva) y no se edita, porque sale de una propiedad. Solo los objetos sin medida numérica (textos) aceptan un valor escrito. Para medir con otra propiedad: **Procesar…** → Medida **Propiedad**. Doble clic: ir en AutoCAD. Menú: copiar handles, quitar, borrar valor y comentario, estado de revisión. Abajo: el dibujo fuente (Multi-DWG) y **Quitar todos los objetos**. |
| Fórmula con asistencia | Editor de la fórmula en el idioma de Excel. Sugiere funciones mientras escribes (Tab o Enter) y muestra su sintaxis. Cada referencia muestra su valor, qué dato es (columna y unidad), si está vinculada y avisos: celda vacía, texto, error, otra partida, difiere del dibujo, `#REF!`. **Editor avanzado…** abre la ventana Procesar, donde están las funciones rápidas, los objetos y las celdas de Excel. |

#### Pestaña Notas

Cada celda puede tener varias notas, sin pisar las anteriores. Se guardan dentro del libro y no se ven en la hoja. Desde la 0.8.0 no hay comentarios aparte: los de la revisión pasan solos a ser notas (categoría Observación) al abrir el libro.

- La lista muestra la más reciente arriba, con categoría, título, etiquetas y fecha. Clic en una nota: se despliega con sus propiedades y su texto; **✎ Editar** (o doble clic) la edita ahí mismo; **⤢ Ampliar** la abre en una ventana grande.
- **Categorías:** Observación, Criterio de metrado, Consulta, Referencia y Medición. Las notas antiguas de tipo Revisión, Pendiente o Supuesto se siguen mostrando.
- **Propiedades** (como en Notion), guardadas en el libro: Etiquetas y Prioridad (Alta, Media, Baja). **＋ Agregar propiedad** crea otra (texto, número, fecha, casilla, selección o etiquetas) para todas las notas del libro; clic derecho sobre una propiedad la quita.
- **Markdown en vivo:** el texto se ve con su formato mientras escribes (títulos, **negrita**, *cursiva*, `código`, ~~tachado~~, listas, casillas, citas, líneas, tablas y bloques de código). Las marcas (`**`, `#`…) solo se ven en la línea del cursor. Ctrl+B, Ctrl+I, Ctrl+E (código), Ctrl+Mayús+X (tachado) y Ctrl+Mayús+H (título); Enter sigue la lista; Ctrl+Enter guarda y Esc cancela. Se guarda como Markdown estándar.
- **Ámbito:** esta celda, esta partida o toda la hoja; filtro por categoría y búsqueda en título, texto, propiedades, autor o celda. En partida y hoja, **Ir a la celda** salta a la de cada nota.
- Una nota a medio escribir no se pierde al cambiar de celda.
- **Escribir medido** agrega una nota de categoría Medición (valor anterior → nuevo, dibujo y objetos). `=VMT.NOTA(celda)` devuelve el texto de la nota más reciente.

- **Valor propio de los objetos:** cuando la regla no les da medida, se muestra lo que marca el objeto: longitud de cotas y líneas, área de sombreados, volumen de sólidos. Un texto o directriz solo da valor si tiene un único número. Se guarda en el libro (`Lectura`) para verlo sin AutoCAD y no se suma a la celda. Si la celda tiene objetos pero su regla no los mide, la etiqueta dice **Sin medida**.

#### Pestaña Índice

Resumen de la hoja analizada: cuántas partidas están completas o revisadas, cuántas celdas en revisión están aprobadas o no aplica, cuántos datos difieren del dibujo y cuántos pendientes de nota hay.

- Una fila por partida: código, avance, celdas revisadas sobre las que están en revisión, diferencias, notas (y pendientes ⚑) y nombre. El color de la fila es el **avance**: verde con ✔ si está completa, verde en negrita con ✔✔ si está revisada, azul con ◐ si está en proceso y sin color si está pendiente. Las diferencias y las notas pendientes salen en naranja solo en las columnas **Dif.** y **Notas**, sea cual sea el avance.
- **Doble clic o Enter:** va a la partida en la hoja. Al moverte por la hoja, el índice marca la partida de la celda activa.
- Clic en un encabezado: ordena. Buscar por código o nombre, filtrar por avance y **Con alertas**.
- Clic derecho: cambia el avance de las partidas elegidas.
- **Medir todo** mide la hoja en el dibujo; luego **↻** actualiza el índice. Se calcula en una sola pasada y solo cuando la pestaña está a la vista: con 600 partidas y 18 000 datos tarda 0,1 s.

### Ventana Revisión

Revisión celda por celda, por **grupos** (una partida, p. ej. `504.A`, o un grupo que reúne otros, p. ej. «Todo el puente»). Se abre con **Revisión** en la cinta o con `VMX.REVISION`.

**Estados de la celda.** Uno solo por celda, aunque esté en varios grupos.

| Estado | Color en Excel | Quién lo pone |
|---|---|---|
| Pendiente | naranja claro | MLINK: la celda aún no tiene dato. |
| Por verificar | lila | MLINK: tiene dato y nadie lo revisó. El botón **Por verificar** vuelve a este estado. |
| Observada | amarillo (duda) o rojo (error) | El revisor. |
| Corregida | azul | MLINK, cuando cambia el valor de una celda observada; también el revisor. Falta volver a revisarla. |
| Aprobada | verde | El revisor. Si después cambia su valor, vuelve a Por verificar. |
| No aplica | gris | El revisor. |

La revisión aprueba o no el **valor** de la celda. Una partida queda **Completa** cuando todas sus celdas están Aprobadas o No aplica; **Revisada** la marca el revisor. Las **notas** son opcionales: ayudan a entender la celda, pero no deciden su estado. Los valores se releen al abrir la ventana y al volver a ella.

- **Arriba:** grupo, menú **⋯ Grupos**, ↻ y **Siempre visible**; un resumen por estado (clic en uno filtra la lista) y la barra de avance.
- **Lista:** vista (Por revisar, Todas, cada estado), campo y búsqueda, orden y notas (con o sin). Cada fila muestra el título de la última nota. ↑/↓, **Anterior** y **Siguiente** recorren la lista; la celda se selecciona en Excel.
- **Detalle**, en la misma ventana: valor, otras apariciones en grupos, quién la marcó, los seis botones de estado y las notas de la celda.
- **Notas**, como en la pestaña Notas: una fila con el título por nota; clic la despliega y doble clic en el texto la edita ahí mismo (Markdown en vivo y propiedades). Al entrar a una celda se abre sola su nota más reciente.
- **Nota rápida**, en las dos vistas: se escribe en la caja de arriba y se guarda con Enter (Mayús+Enter agrega una línea; si hay varias, la primera es el título). **＋ Con formato** lleva lo escrito al editor completo con categoría y propiedades.
- **Lista:** una fila chata por celda, como en la 0.7: ícono de estado, celda · columna — elemento, «última nota» y valor.
- **Vista compacta** (botón **⤡ Compacta**): ventana angosta con la lista de revisión arriba, con los mismos filtros, orden y botones que la completa, y la celda abajo con sus estados y notas; todo un poco más chico. El divisor entre las dos se arrastra. Al editar una nota hay solo título y texto, con el formato en vivo y sin barra. **⤢** vuelve a la vista completa. Se recuerda.
- En la vista completa también se arrastra el divisor entre la lista y el detalle.
- **Teclas:** 1 Observada, 2 Error, 3 Aprobada, 4 No aplica, 5 Corregida, 0 Por verificar, N nota nueva.
- **⋯ Grupos:** crear desde la partida activa o desde la selección de Excel, grupo vacío, grupo que reúne otros, renombrar, editar los grupos reunidos, quitar celdas, exportar CSV (con estado y última nota) y borrar.
- **Pasar a la siguiente al marcar** y **Encuadrar en AutoCAD** se recuerdan. Pintar la celda con el color de su estado se activa en Configuración › Revisión. Al quitar una celda de todos sus grupos vuelve el color que tenía antes de la revisión.
- **Libros anteriores:** al abrirlos, Revisar pasa a Observada, Alerta a Observada con error, y Directo o Supuesto quedan sin marca (se les quita el azul o naranja); los comentarios pasan a notas.

### Ventana Rangos de partida

Se abre con **Rangos de partida** en la cinta o con `VMX.RANGOS`. Lista las partidas que MLINK detecta en la hoja (código, nombre, filas, celdas de medida y si es automática o personalizada). Elegir una selecciona su rango en Excel.

- A la derecha se corrigen código, nombre, unidad, filas (**Tomar selección** usa las filas elegidas en Excel), fila de encabezados y de unidades (vacío = la detecta MLINK), columna del elemento, **Solo estas** columnas y **Omitir**. Las columnas detectadas salen como fichas: clic para omitirlas o volver a incluirlas.
- La vista previa dice cuántas celdas de medida quedan con lo escrito, sin guardar nada.
- **Guardar rango** la guarda en el libro como partida personalizada, con prioridad sobre la detección automática, y vuelve a analizar la hoja. **Volver a automática** quita la personalización. **＋ Nueva desde la selección** define una partida que MLINK no detectó.

### Ventana Procesar objetos

Se abre con **Procesar objetos** en la cinta, con **Procesar…** en la sección Objetos vinculados o con la macro `VMX.PROCESAR`. Es una ventana aparte que se puede dejar abierta junto a Excel.

- **Destino:** la celda activa al abrir la ventana. Ahí escriben **Insertar en la celda** y **Fórmula de la celda**, aunque luego se cambie de selección.
- **Fuente:** la celda de la que salen los objetos. Al abrir es la misma que el destino, con los objetos de **todos sus números** (.1, .2…): lo medido, la regla y los objetos guardados. **Usar celda activa** cambia solo la fuente. **Selección de AutoCAD** y **+ selección** traen objetos del dibujo.
- La sección **Tipos y medida** está plegada para dejar más espacio a la lista; su título resume los tipos.

1. **Tipos de objeto.** Los objetos se agrupan por clase y cada tipo tiene su medida por defecto: las cotas dan su valor, las polilíneas y líneas su longitud, los sombreados su área, los sólidos su volumen y los bloques su conteo. Se puede cambiar la medida, la unidad en que está escrito el valor de cotas y textos, y su dimensión (lineal, área o volumen).
2. **Unidad común.** Todo se lleva a m, cm o mm, elevado según la dimensión (m² o m³). Longitud, área y volumen ya llegan en metros. Los textos sin unidad y los conteos no se convierten. La unidad por defecto es la de la columna de la celda.
3. **Herramientas.**
   - Separador entre números: `+` por defecto, o cualquier carácter.
   - Mismo número de decimales para todos, con opción de quitar ceros finales.
   - Factor que multiplica cada valor.
   - Función envolvente: SUMA, PROMEDIO, MAX, MIN o PRODUCTO, en el idioma de Excel y con su separador de lista.
   - Orden: original, por valor, capa o tipo.
   - El separador decimal es el de Excel.
4. **Tres apartados a la vista a la vez.** **1 · Objetos CAD de la fuente** (tipos y lista), **2 · Procesamiento** (herramientas y la fórmula simple con los objetos, editable; **Llevar al armado ↓** la copia en el cursor del armado; la casilla **Entre paréntesis** la encierra en `( )`) y **3 · Armado** (fórmula compleja). Los botones insertan el apartado en que se escribió por última vez, y lo dice **Inserta:** junto a ellos; el armado vacío nunca se inserta.
   - El armado es **texto plano**: lo que llega del procesamiento se copia tal como está, con lo editado a mano, y no cambia aunque luego cambien los objetos. Se inserta en el punto donde quedó el cursor del armado, o en lugar de lo elegido, aunque se haya hecho clic en otra parte; debajo se ve **Se inserta en:** con ese punto marcado.
   - El armado sugiere funciones al escribir, como el editor del panel: ↑/↓ eligen, Tab o Enter insertan, Esc cierra la lista. Debajo se ve la sintaxis de la función en la que está el cursor. Debajo de las herramientas se muestra la suma, con un aviso si se mezclan longitudes, áreas o conteos, o si hay objetos sin medida.
   - **Fórmula de la celda** parte de lo que ya tiene la celda. **+ Objetos en el cursor** pone los valores donde está el cursor.
   - **⌖ Celdas de Excel:** mientras está activo, lo que se elige en Excel entra como referencia en el cursor (`B3`, `B3:B7`, `'Hoja 2'!B3`; varias áreas con el separador de lista). Elegir otra celda reemplaza la anterior hasta que se escriba algo. Esc o el mismo botón terminan, y Excel vuelve a la celda de origen. El panel no cambia de celda mientras tanto.
   - Botones SUMA, PROMEDIO, REDONDEAR y × n: envuelven lo elegido en la fórmula; sin nada elegido, SUMA y PROMEDIO se insertan en el cursor y REDONDEAR y × n toman toda la fórmula.
5. **Insertar.** Pone la fórmula final en el editor de fórmula del panel. Si el editor está vacío, lo reemplaza. Si ya tiene una fórmula, lo inserta en el cursor sin repetir el `=`. La celda no cambia hasta pulsar **Aplicar en la celda**.
6. **Insertar en la celda** (Ctrl+Enter). Escribe el resultado directamente en la celda desde la que se abrió la ventana, sin pasar por el editor. Si es una operación y le falta el `=`, se lo pone. Si la celda ya tenía otra cosa, muestra lo que había y lo nuevo y pide confirmación.

| Tecla | Qué hace |
|---|---|
| Espacio | Activa o desactiva los objetos elegidos. Sobre un tipo, activa o desactiva todos los de ese tipo. |
| Enter | Inserta en el editor de fórmula. |
| Ctrl+Enter | Escribe el resultado directamente en la celda. |
| Alt+↑ / Alt+↓ | Mueve el objeto en el orden del texto. |
| Ctrl+Mayús+A | Activa o desactiva todos. |
| Supr | Quita el objeto de la lista, no del vínculo. |
| Doble clic | Selecciona el objeto en AutoCAD. |
| Esc | Cierra la ventana. |

### Reporte por secciones

Para hojas con una fila por sección, como la hoja `Secciones` de un metrado de perfilado. No usa el análisis de partidas. Necesita el conector VinculosMetrado 0.4.0 y dibujos con recuadros de estado de MetradoPerfilado o PrepMetradoAlc.

- **Qué hoja sirve:** la que tenga títulos **Progresiva** (o Sección, o Alcantarilla), **Estado** y **Longitud…**. **Corredor** y **Área del tramo** se usan si están. Las columnas se buscan por su título, en cualquier orden.
- **Partida:** sale del título de la longitud (`Longitud 210.A`, `Longitud 201.B`). Con un dibujo que tenga varias, el reporte toma solo las marcas de la suya.
- **Clave:** corredor + progresiva. `181+400` y `181+400.00` son la misma. Una sección repetida o sin fila no se toca: sale en **Avisos**.
- **Dibujo de cada corredor:** se busca por nombre entre los abiertos en todos los AutoCAD (`CORR-1` ↔ `CORR-1_MTR.dwg`; `CORR-15` no se confunde). Si no coincide, **Elegir DWG del corredor…** lo fija y queda guardado en el libro, con su ruta.

| Botón | Qué hace |
|---|---|
| **Ver sección** | Encuadra en AutoCAD la sección de la fila activa. Si su DWG no está abierto, ofrece abrirlo. |
| **Siguiente por revisar** | Va a la siguiente fila en REVISAR o ERROR que no has decidido y la encuadra, sin quitarle el foco a Excel. Respeta el filtro de la hoja. |
| **Cambios y avance** | Lista lo que marcaste en los dibujos abiertos, lo pasa al Excel y muestra el avance por corredor. |

Con **Encuadrar al elegir** activado, basta moverse por las filas. Desde AutoCAD, **Ver en Excel** en la paleta `VMTSEC` va a la fila.

**Cambios.** Cada fila de la lista dice qué hacer:

| Qué hacer | Cuándo | Por defecto |
|---|---|---|
| Pasar | Solo cambia el estado y la medida del reporte sigue valiendo. | Se pasa y se da por atendida. |
| Leer comentario | La marca tiene un comentario, que puede pedir algo más. | Se pasa y queda **Por atender**. |
| Volver a medir | El trazo cambió más de 0.02 m, es `CONFORME` sin longitud, o `NO APLICA` con longitud. | No se pasa. |
| Marca quitada | Quitaste en el dibujo una marca que ya estaba en el Excel. | Vuelve al estado calculado. |

**Pasar al Excel** copia antes el libro, con lo que tenga sin guardar, a `_RESPALDO_antes_vinculos_AAAAMMDD` (junto al libro, o en Documentos si el libro está en la nube). Escribe la columna **Estado** y agrega al final **Estado calculado**, **Comentario de la revisión**, **Fecha de la marca** y **Atendido**. No cambia longitudes ni áreas, y el pie muestra cómo queda el área por estado. Excel no puede deshacer esta escritura con Ctrl+Z: para volver atrás está el respaldo. Luego hay que guardar el libro y los dibujos. Si el libro se cierra sin guardar, los cambios vuelven a salir en la lista.

**Avance.** Por corredor: secciones por estado, las que los controles dejaron en REVISAR o ERROR, cuántas de ellas ya decidiste y las que quedan por atender.

## Cinta de Excel (pestaña MLINK)

| Grupo | Botones |
|---|---|
| Libro | **Panel MLINK**, **Revisión** (ventana de revisión), **Analizar hoja**, **Rangos de partida** y **Perfiles de planilla**. |
| AutoCAD | **Ir a objetos**, **Celdas de la selección** (toma lo seleccionado en AutoCAD y salta a la celda que lo usa), **Procesar objetos**, **Conectar** (puertos 7797, 7796, 7795 y 7794) y el menú **Medir**: Medir partida, Medir hoja e Informe CSV. |
| Celda | **Guía fila/col** (resalta la fila, la columna y los encabezados de la celda activa sin alterar el archivo; también `VMX.GUIA`), **Copiar metadatos** y **Pegar metadatos**. |
| Secciones | **Ver sección**, **Siguiente por revisar** y **Cambios y avance**: ver [Reporte por secciones](#reporte-por-secciones). |
| Opciones | **Configuración** (tema; al ir a los objetos y al elegir una celda; pedidos desde AutoCAD; libro; **Revisión**: pintar el estado en Excel; conexión), **Resaltar en AutoCAD**, **Encuadrar al elegir**, **Modo nocturno**, **Versión** y **Ayuda**. Las opciones se guardan en `%APPDATA%\VinculosMetrado\excel.json`, o en un `excel.json` junto al `.xll` si existe. |

## Comandos

| Comando | Dónde | Qué hace |
|---|---|---|
| `VMTCELDAS` | AutoCAD (cinta CoAD) | Envía lo seleccionado. Excel salta a la celda que lo usa. |
| `VMTSECEXCEL` | AutoCAD (paleta `VMTSEC`) | Va a la fila de la sección en el reporte por secciones. |
| `VMTAGREGAR` | AutoCAD (cinta CoAD) | Agrega lo seleccionado a la celda activa de Excel como objetos elegidos a mano. |
| `VMX.PANEL`, `VMX.ANALIZAR`, `VMX.IR`, `VMX.MEDIR`, `VMX.PROCESAR`, `VMX.REVISION`, `VMX.RANGOS`, `VMX.GUIA`, `VMX.TEMA` | Excel (Alt+F8) | Macros que se pueden asignar a un atajo de teclado. |
| `VMX.CAPTURA` | Excel (Alt+F8) | Guarda una imagen del panel completo en `%TEMP%\VMX_panel.png`, para soporte. |
| `=VMT.MEDIDO(celda)` | Hoja | Valor medido en el dibujo. Da `#N/D` si la celda no se midió. |
| `=VMT.ESTADO(celda)` | Hoja | OK, Difiere, Sin objetos o Sin regla. |
| `=VMT.NOTA(celda)` | Hoja | Nota de VMT de la celda. |
| `=VMT.AVANCE(celda)` | Hoja | Avance de la partida a la que pertenece la celda. |

Los comandos de AutoCAD avisan a la aplicación VMT (puerto 7790) y al complemento (puerto 7791). Basta con que uno de los dos esté abierto.

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Libro sin datos de VMT y con `<libro>.vmt.json` al lado | Importa las reglas al libro. El `.vmt.json` no se modifica. |
| Hoja activa sin partidas | Analiza la última hoja analizada o la primera `M. …`. En otras hojas solo se usan la fórmula y la nota. |
| Filas o columnas insertadas, borradas o movidas; celdas cortadas y pegadas | Reglas, notas y avance siguen a su celda por sus anclas (ver Datos en el libro), y la hoja se vuelve a analizar sola. Sin ancla, las reglas y notas se reubican por su huella y el avance por el código de la partida. |
| Celda borrada | Su regla o nota queda guardada con la clave anterior y se avisa. |
| Hoja renombrada | Los vínculos siguen a la hoja: por las anclas y por el nombre de código de la hoja. |
| Libro guardado como `.xls` o `.csv`, o sin la parte XML | Al abrirlo, los datos se recuperan de `<libro>.vmx.json`, que se escribe en cada guardado. |
| Hoja copiada | La copia no hereda vínculos: siguen en la hoja original. |
| Número dentro de una fórmula (`=PROMEDIO(7.36;6.94)`) | Se vincula el número elegido, y al escribir se cambia solo ese número. |
| Objeto elegido a mano y además criterio | Se suman. Los elegidos a mano siempre cuentan. |
| Excel ocupado (editando una celda) | Las escrituras esperan a que Excel quede libre. |
| Puerto 7791 ocupado | El complemento funciona, pero los pedidos desde AutoCAD no llegan. La Ayuda lo avisa. |

## Datos en el libro

Las reglas, el avance y las notas se guardan como una parte XML personalizada del libro, con el espacio de nombres `urn:coad:vinculosmetrado:1`. Contiene un JSON con `Proyecto` (las mismas reglas que el `.vmt.json` de VMT), `Avance` y `Notas`.

- No se ve en las hojas ni altera fórmulas ni formato.
- Viaja con el `.xlsx` o el `.xlsm`.
- El libro se abre con normalidad sin el complemento.
- Para verla sin el complemento: renombra una copia a `.zip` y abre `customXml/itemN.xml`.
- Al guardar, la parte nueva se agrega antes de borrar la anterior, así el libro nunca queda sin datos a mitad del cambio.

**Anclas.** Cada regla, nota y avance tiene un nombre oculto del libro (`_VMT_…`) que apunta a su celda (el avance, a la columna A de la primera fila de la partida). Excel mueve esos nombres solo al insertar o borrar filas y columnas, al cortar y pegar y al renombrar la hoja. Poco después de cada cambio y antes de guardar, el complemento lee los nombres y mueve las claves. Los nombres no se ven en el Administrador de nombres.

**Espejo.** Después de cada guardado se escribe `<libro>.vmx.json` junto al libro, con las mismas reglas, avance y notas (el anterior queda como `.bak`). Se usa solo si el libro no trae la parte XML. Se apaga con `"EspejoJson": false` en `excel.json`.

## IA dentro de Excel (MCP)

El complemento es también un servidor MCP estándar (Streamable HTTP, solo `localhost`) en `http://localhost:7791/mcp`, sobre el libro abierto. Lo puede usar cualquier cliente IA con MCP por HTTP: el nombre que el cliente envía al conectarse (`clientInfo.name`) queda como autor de sus reglas, notas y marcas (p. ej. `claude-code`, `cursor`, `codex`); si no envía nombre, queda `ia`.

| Cliente | Cómo conectarlo |
|---|---|
| Claude Code | `claude mcp add --transport http vmt-excel http://localhost:7791/mcp` |
| Claude Desktop | Configuración → Conectores → agregar conector personalizado con la URL. |
| Codex (OpenAI) | `codex mcp add vmt-excel --url http://localhost:7791/mcp`, o en `~/.codex/config.toml`: `[mcp_servers.vmt-excel]` con `url = "http://localhost:7791/mcp"` |
| Gemini CLI | En `~/.gemini/settings.json`: `"mcpServers": { "vmt-excel": { "httpUrl": "http://localhost:7791/mcp" } }` |
| Cursor | En `~/.cursor/mcp.json`: `"mcpServers": { "vmt-excel": { "url": "http://localhost:7791/mcp" } }` |
| VS Code (Copilot) | En `.vscode/mcp.json`: `"servers": { "vmt-excel": { "type": "http", "url": "http://localhost:7791/mcp" } }` |

Los formatos de configuración de cada cliente cambian con sus versiones: si uno no conecta, revisa su documentación de MCP.

| Herramienta | Qué hace |
|---|---|
| `vmt_estado`, `vmt_partidas`, `vmt_celdas`, `vmt_regla_ver` | Leen el libro: hoja, partidas con avance, celdas con regla, valor medido, estado y nota. |
| `vmt_capas`, `vmt_clases`, `vmt_objetos` | Leen el dibujo de AutoCAD (solo lectura). |
| `vmt_revision_grupos` | Grupos de revisión con el resumen por estado de celda y, con `conItems`, sus celdas (estado y título de la última nota). |
| `vmt_revision_marcar` | Pone Observada, Error, Aprobada, No aplica, Corregida o Quitar en celdas de un grupo; con `nota` agrega una nota (opcional). Pinta la celda salvo `pintar=false`. |
| `vmt_probar` | Mide reglas en el dibujo. Con `regla` y una celda prueba una regla sin guardarla. |
| `vmt_nota` | Agrega una entrada (con título, tipo y markdown) al historial de notas de una celda, con autor `claude`; con texto vacío borra las notas de la celda. |
| `vmt_regla_quitar` | Quita los objetos guardados de una celda. |
| `vmt_ir` | Selecciona la celda y, si se pide, sus objetos en AutoCAD. |
| `vmt_objeto` | Ficha de un objeto: valor extraído, comentario y `estadoRevision` (pasa un objeto Aprobado a Actualizado tras corregir el Excel). `vmt_estado` lista los `cambiosAprobados` y `vmt_celdas` trae las `fichas` con su estado. |

| `vmt_secciones_cambios` | Lista lo que el usuario marcó en AutoCAD frente al reporte por secciones, con el área por estado antes y después y el avance. Solo lectura. |
| `vmt_secciones_aplicar` | Pasa al Excel las secciones indicadas, con respaldo, y las da por atendidas. Pide `confirmado`: el usuario tiene que haber visto la lista. |
| `vmt_secciones_ir` | Selecciona la fila de una sección y la encuadra en su dibujo. |

**Revisa los cambios.** Con esa frase, Claude llama a `vmt_secciones_cambios`, muestra la lista y, con tu visto bueno, usa `vmt_secciones_aplicar`. Lo que pide volver a medir se corrige antes de pasarlo. Tu estado prevalece sobre el calculado.

Las herramientas del metrado por partidas no escriben en las celdas (la única que escribe es `vmt_secciones_aplicar`): los valores los escribe el usuario con **Escribir confirmadas**. El panel se actualiza al momento con lo que hace Claude.

## Pruebas

**0.9.4**, 2027-01-02: núcleo 237/237; `Probar-Revision.ps1` 21/21; `Probar-Datos.ps1` 5/5; `Probar-Secciones.ps1` 20/20; en pantalla: «Error» en lista y leyenda, combo de la compacta con el avance completo.

**0.9.3**, 2027-01-02: `Probar-Revision.ps1` 21/21; en pantalla: fila única con rótulos en completa y compacta.

**0.9.2**, 2027-01-02: `Probar-Revision.ps1` 21/21; en pantalla: cabecera en una fila, botones con íconos nuevos sin doble check, íconos en lista, contadores y panel. La lista del panel en una celda sin grupo no se probó en pantalla (no se pudo elegir esa celda en segundo plano).

**0.9.1**, 2027-01-02: núcleo 237/237; `Probar-Revision.ps1` 21/21; en pantalla: botones sin relleno en 4×2, marcar Sin estado deja la celda sin color, con su contador y la lista del panel en «Sin estado».

**0.9.0**, 2027-01-02: núcleo 236/236 (Pendiente a mano); `Probar-Revision.ps1` 21/21; en pantalla: botones rellenos en completa y compacta, marcar Pendiente pinta la celda de naranja y la lista del panel lo muestra.

**0.8.9**, 2027-01-02: `Probar-Revision.ps1` 21/21; revisión en pantalla de la vista completa (grupos con ⋯ Grupos, resumen sobre el detalle, notas con cabecera fija), la ventana de nota, la compacta (combo sin recorte), la cinta «MLINK» y la lista de estados del panel.

**0.8.8**, 2027-01-01: `Probar-Revision.ps1` 21/21; revisión en pantalla del recuadro de grupos sobre la lista y de los botones de estado en el panel (el clic en el panel no se probó en pantalla: usa el mismo marcado que la ventana Revisión, cubierto por la prueba).

**0.8.7**, 2027-01-01: `Probar-Revision.ps1` 21/21 y `Probar-Secciones.ps1` 20/20; revisión en pantalla de la vista completa (recuadro de grupos, botones) y la compacta (combo con 3/9, notas con su propio desplazamiento).

**0.8.6**, 2027-01-01: núcleo 234/234, `Probar-Revision.ps1` 21/21 (suma una partida 501.A repetida: cada aparición cuenta sus celdas y la segunda queda Completa sola), `Probar-Datos.ps1` 5/5 y `Probar-Secciones.ps1` 20/20.

**0.8.5**, 2027-01-01: núcleo 234/234 (suma colores de Pendiente y Por verificar, paso a esquema 3 y filtro Error), `Probar-Revision.ps1` 17/17, `Probar-Datos.ps1` 5/5 y `Probar-Secciones.ps1` 20/20.

**0.8.4**, 2027-01-01: `Probar-Revision.ps1` 17/17; avance compacto y etiqueta del panel revisados en pantalla.

**0.8.3**, 2027-01-01: `Probar-Revision.ps1` 17/17 y vistas revisadas en pantalla.

**0.8.2**, 2027-01-01: `Probar-Revision.ps1` 17/17 y vistas completa y compacta revisadas en pantalla.

**0.8.1**, 2027-01-01, con libros ficticios en un Excel aparte: `tests/Probar-Revision.ps1` 17/17 (suma Corregida a mano y una observada sin nota), `Probar-Datos.ps1` 5/5, `Probar-Secciones.ps1` 20/20 y núcleo 231/231. Vistas completa y compacta de la ventana Revisión revisadas en pantalla.

**0.8.0**, probado el 2027-01-01 en Excel de Microsoft 365 (64 bits), con libros de prueba ficticios en la carpeta temporal y sin AutoCAD:

- `tests/Probar-Revision.ps1`: 15/15. Paso de los estados antiguos (Revisar, Alerta, Directo) a los nuevos, comentario convertido en nota, colores en Excel, Observada → Corregida y Aprobada → Por verificar al cambiar el valor, un solo estado por celda en dos grupos, quitar la marca y «Proponer» desactivado.
- `tests/Probar-Datos.ps1`: 5/5 y `tests/Probar-Secciones.ps1`: 20/20.
- Pruebas del núcleo: 231/231.
- Vistos en pantalla: la ventana de revisión (lista, detalle, editor de notas), las pestañas Notas y Revisión del panel (cambian con un clic) y **Rangos de partida** (vista previa, omitir una columna y guardar el rango).

Probado el 2026-12-16 en **Excel de Microsoft 365 (64 bits)**, con una copia de un metrado real en la carpeta temporal y AutoCAD 2027 abierto, conectado en solo lectura:

- La cinta **Metrados** carga y el panel abre.
- El análisis detecta las partidas e importa las 2 reglas del `.vmt.json`.
- El panel funciona en modo claro y nocturno.
- La fórmula `=+PROMEDIO(F53:F54)*H54` se explica con 2 referencias y sin avisos.
- `VMT.ESTADO` y `VMT.AVANCE` responden, y `VMT.MEDIDO` da `#N/D` sin medición.
- Al guardar, el libro contiene la parte XML con las reglas.
- Un `VMTAGREGAR` simulado en el puerto 7791 agrega 2 handles a F57, y un `VMTCELDAS` simulado salta a F57.

La ventana Procesar objetos se probó el 2026-12-18 con una copia del metrado y 10 objetos de prueba del dibujo abierto, en solo lectura. Los objetos eran 3 polilíneas, 2 sombreados, 3 cotas y 2 directrices.

- Los agrupa en 4 tipos, con longitud, área y valor como medida.
- Con el teclado, Espacio desactiva la fila 1 y la fila 3, y Alt+↑ cambia el orden.
- En cm, 40 m da 3999.99 y 0.3765 m² da 3765.45. Las directrices sin unidad no cambian.
- Con SUMA y 1 decimal da `=SUMA(4000.0;3765.5;…)`, con el separador de lista de Excel.
- Enter inserta el texto en el editor de fórmula del panel sin tocar la celda.

Conservación y MCP (v0.3), probados el 2026-12-18 con una copia del metrado y AutoCAD en solo lectura:

- Al abrir, el libro se analiza solo (35 partidas, 2 reglas importadas).
- Por MCP, `vmt_nota` y `vmt_regla_poner` dejan una nota y una regla en F57 y crean sus anclas.
- Al insertar 2 filas encima, las reglas y la nota pasan de F54 y F57 a F56 y F59, y la celda vieja queda vacía.
- Al cortar F59 y pegarla en K59, la regla y la nota van a K59.
- Al renombrar la hoja, los vínculos pasan a la hoja nueva.
- Al guardar queda una sola parte XML y se escribe el `.vmx.json`. Al reabrir, todo sigue en F56 y F59 de la hoja renombrada.

Reporte por secciones (v0.5), 2026-12-24: pasan las 23 comprobaciones de la lógica (columnas, claves, dibujo de cada corredor, cambios, áreas y avance), y con un reporte real de 6747 secciones y 15 corredores todas las claves son únicas y se lee en menos de 0,1 s. En Excel 365, con un libro de prueba y AutoCAD simulado (`tests/Probar-Secciones.ps1`), pasaron 19 comprobaciones: cambios, escritura, respaldo, avance e ir en los dos sentidos. Con AutoCAD 2027 y copias de dibujos y reportes reales (0.5.0 y 0.5.1), pasar marcas cambia solo la fila correcta y conserva longitudes y fórmulas. Falta probar los botones de la cinta.

No probado todavía:

- los clics del usuario en el panel;
- el doble clic de la ventana Procesar hacia AutoCAD (no se probó para no mover la vista del dibujo abierto);
- el envío real desde la cinta de AutoCAD;
- la escritura en el Excel;
- Civil 3D.

## Limitaciones

- Solo Excel de 64 bits.
- Si otro programa abre Excel por automatización (COM) con el complemento cargado y un libro abierto, el proceso queda vivo y oculto después de `Quit`. Abierto y cerrado por el usuario, termina en unos 3 s.
- Un AutoCAD conectado a la vez para el metrado por partidas; el reporte por secciones usa todos los abiertos.
- El análisis lee una copia del libro (`SaveCopyAs`): en libros muy grandes tarda unos segundos.
- La sugerencia de funciones cubre las funciones habituales del metrado, no todo el catálogo de Excel.

## Archivos

| Archivo | Contenido |
|---|---|
| `src/Complemento.cs` | Arranque, eventos de Excel, acciones de la cinta y pedidos de AutoCAD. |
| `src/Cinta.cs` | Pestaña Metrados e iconos. |
| `src/PanelVmt.cs` | Panel lateral WPF dentro del panel de tareas de Excel (pestaña Celda). |
| `src/VistasPanel.cs` | Pestañas Notas (notas desplegables con editor en el lugar) e Índice de partidas. |
| `src/Notas.cs` | Modelo de las notas: entradas, categorías, propiedades y compatibilidad con la nota antigua. |
| `src/NotaUi.cs` | Piezas de las notas: editor con propiedades, visor y fila de la lista. |
| `src/EditorVivo.cs` | Editor de Markdown en vivo. |
| `src/Markdown.cs` | Visor de markdown para las notas, sin dependencias. |
| `src/LibroVmt.cs` | Estado por libro: análisis, reglas, avance, notas, medición y escritura con respaldo. |
| `src/Almacen.cs` | Lectura y escritura de los datos de VMT dentro del libro. |
| `src/Formulas.cs` | Asistente de fórmulas: referencias, explicación, avisos y sugerencias. |
| `src/VentanaProcesar.cs` | Ventana Procesar objetos: tipos, unidad común, concatenar y formato. |
| `src/EditorFormula.cs` | Editor de la fórmula final: funciones rápidas, parte de objetos que se actualiza sola y referencias tomadas en Excel. |
| `src/Anclas.cs` | Nombres ocultos que hacen que reglas, notas y avance sigan a su celda. |
| `src/HerramientasVmx.cs` | Herramientas MCP para Claude sobre el libro abierto. |
| `src/Funciones.cs` | Funciones de hoja `VMT.*` y macros `VMX.*`. |
| `src/Escucha.cs` | Recibe los pedidos de la cinta de AutoCAD (`http://localhost:7791/mcp`). |
| `src/Vmx.cs` | Preferencias, paneles por ventana y ayudas de hilo. |
| `src/VentanaConfig.cs` | Ventana de Configuración. |
| `src/HojaSecciones.cs` | Reporte por secciones: lectura de la hoja, dibujo de cada corredor, comparación y escritura con respaldo. |
| `src/AccionesSecciones.cs` | Ver sección, siguiente por revisar, encuadrar al elegir y pedidos de la paleta `VMTSEC`. |
| `src/VentanaSecciones.cs` | Ventana Cambios y avance. |
| `src/VentanaRevision.cs` | Ventana Revisión: grupos, estados de celda, detalle y notas en la misma ventana; vista completa y compacta. |
| `src/RevisionExcel.cs` | Estados de celda en Excel: color, lectura de valores (Corregida / Por verificar) y avance de la partida. |
| `src/VentanaRangos.cs` | Ventana Rangos de partida. |
| `src/VentanaPartidaManual.cs` | Ventana Perfiles de planilla. |
| `tools/VmxLote/Program.cs` | Utilidad CLI (`VmxLote`) para validar, extraer e inyectar por lotes `urn:coad:vinculosmetrado:1` y `.vmx.json` en archivos `.xlsx` sin abrir Excel COM. |
| `tests/Probar-Secciones.ps1` | Prueba del reporte por secciones en un Excel aparte, con AutoCAD simulado. |
| `tests/Probar-Revision.ps1` | Prueba de los estados de celda y las notas en un libro ficticio, en un Excel aparte. |
| `tests/Probar-Datos.ps1` | Prueba de los datos guardados en el libro (filas insertadas o borradas, cerrar guardando, Guardar como) sobre una copia, en un Excel aparte. |
| `Compilar.ps1`, `Instalar.bat`, `Desinstalar.bat` | Compilación e instalación por usuario. |

El núcleo se enlaza desde `../VinculosMetrado/src/Nucleo`, junto con `ClienteCad.cs` y `Tema.cs` de la aplicación VMT, sin copiar código.

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 0.9.4 | 2027-01-02 | «Observada (error)» pasa a «Error»; combo de grupo sin recorte. |
| 0.9.3 | 2027-01-02 | Fila de la celda con elemento y rótulos ocultables. |
| 0.9.2 | 2027-01-02 | Lista de estados del panel para toda celda; cabecera de celda en una fila; íconos de Windows. |
| 0.9.1 | 2027-01-02 | Estado «Sin estado»; botones de estado sin relleno. |
| 0.9.0 | 2027-01-02 | Pendiente elegible; estado del panel en una lista en la línea de la celda; botones de estado rellenos y compactos. |
| 0.8.9 | 2027-01-02 | Cinta «MLINK»; estado en lista desplegable en el panel; ⋯ Grupos junto al recuadro y resumen sobre el detalle; notas con cabecera fija y ventana de edición; Índice sin alertas de notas. |
| 0.8.8 | 2027-01-01 | Estado de revisión desde el panel lateral; recuadro de grupos encima de la lista con barra y cerradas/total en una línea. |
| 0.8.7 | 2027-01-01 | Avance cerradas/total en la lista de grupos; recuadro de grupos en la vista completa; celda y estados fijos con notas desplazables; botones de estado uniformes. |
| 0.8.6 | 2027-01-01 | Partidas con el código repetido independientes (avance por su rango, etiqueta numerada); barra de avance por estado en la ventana Revisión, el panel y el Índice; filas de dos líneas en la vista completa. |
| 0.8.5 | 2027-01-01 | Color para Pendiente (naranja claro) y Por verificar (lila); al quitar una celda de sus grupos vuelve su color; filtro con los nombres de los botones (Todas, Sin cerrar, Error); `VMT.ESTADO` sin «Propuesta». |
| 0.8.4 | 2027-01-01 | Avance con íconos y cantidades en la vista compacta de Revisión; la etiqueta del panel muestra el estado de revisión de la celda en lugar del de la regla. |
| 0.8.3 | 2027-01-01 | Ventana Revisión: filas chatas de una línea como la 0.7; la compacta conserva todos los filtros y botones, más chicos; editor de notas con formato en vivo en la compacta; se quita la casilla Pintar la celda de la ventana. |
| 0.8.2 | 2027-01-01 | Ventana Revisión: la vista compacta muestra la lista de revisión con la celda debajo (divisor arrastrable, también en la completa); nota rápida en las dos vistas; la última nota se abre sola al entrar a la celda. |
| 0.8.1 | 2027-01-01 | Se retira el sistema de reglas por criterio, el sustento, la pestaña Revisión del panel y las propiedades «Plano o lámina» y «Consultar a». Notas opcionales. Ventana Revisión con seis botones de estado, notas desplegables como en la pestaña Notas y vista compacta. El estado se pone sobre el valor actual de la celda. |
| 0.8.0 | 2027-01-01 | Estados de celda (Pendiente, Por verificar, Observada, Corregida, Aprobada, No aplica) con sustento aparte y un solo estado por celda; solo notas, con propiedades y editor de Markdown en vivo; ventana Revisión rehecha; pestaña Revisión en el panel; ventana Rangos de partida (`VMX.RANGOS`); criterios de regla en pausa; cinta por grupos. `vmt_revision_grupos` y `vmt_revision_marcar` usan los estados nuevos. |
| 0.6.1 | 2026-12-26 | **Editor visual directo de Markdown básico (`RichTextBox` ⇄ Markdown):** las notas se editan viendo directamente el estilo (títulos `H1–H3`, negrita, cursiva, tachado, código, listas `•`/`1.`, casillas clicables `☐`/`☑` y citas) en un solo cuadro con atajos al escribir (`# `, `- `, `1. `, `- [ ] `, `> `, `**...**`, `*...*`, `` `...` ``) y botón discreto `MD` para texto crudo; al guardar serializa a Markdown estándar 100 % compatible. |
| 0.6.0 | 2026-12-26 | **Seguimiento de revisión celda por celda por Grupos (`VentanaRevision`, botón `Revisión celdas`, macro `VMX.REVISION`, MCP `vmt_revision_grupos` / `vmt_revision_marcar`):** independiente de AutoCAD, agrupa celdas por partida (p. ej. `504.A`), marca estados con la paleta oficial de 6 colores (`Aprobada`, `Directo`, `Supuesto`, `Revisar`, `Alerta`, `No aplica` y `Quitar marca` restaurando el color previo), filtra, busca, comenta y exporta CSV; guardado en `DatosInternos.GruposRevision`. **Objetos textuales/compuestos (`MULTILEADER`, `MTEXT`, cotas sobreescritas):** la columna `Valor` admite el valor recortado (numérico o texto, p. ej. `0.15` o `1/2"`) y rellena automáticamente `Comentario` con el texto completo original (`"Acero Z1: 1/2\" @ 0.15"`). **Notas Markdown mejoradas (`Markdown.cs` + `EditorMarkdown`):** barra de formato (`B`, `I`, código, listas, casillas, tabla, plantillas de metrado), atajos `Ctrl+B/I/\` `, auto-continuación de listas, vista previa en vivo (`Escribir` / `Previa` / `Dividida`), casillas `- [ ]` clicables sin abrir editor, doble clic para editar, copiar y editor ampliado. **Utilidad CLI `VmxLote`:** valida, extrae e inyecta `urn:coad:vinculosmetrado:1` + `.vmx.json` por lotes sin abrir Excel COM. |
| 0.5.2 | 2026-12-24 | Si el dibujo no registra una sección como atendida, la hoja queda en **Por atender** en lugar de **Sí**. |
| 0.5.1 | 2026-12-24 | Reportes de varias partidas (210.A y 201.B) sobre los mismos dibujos: cada uno toma solo las marcas de la suya. Necesita el conector 0.4.1 para la 201.B. |
| 0.5.0 | 2026-12-24 | **Reporte por secciones** vinculado a los recuadros de estado de AutoCAD: ir de la fila al dibujo y del dibujo a la fila, con varios DWG por reporte; pasar estados y comentarios al Excel con respaldo; avance por corredor; y tres herramientas MCP `vmt_secciones_…`. Necesita el conector 0.4.0. |
| 0.4.13 | 2026-12-20 | **Versión instalada a la vista:** botón **Versión** en la cinta (grupo Opciones) y fila **Versión** en Configuración: versión + commit de la compilación, fecha de compilación, ruta del .xll cargado y versión del conector de AutoCAD conectado, con botón **Copiar**; avisa si el conector es anterior a 0.2.7. **AutoCAD bloqueado:** si AutoCAD tiene un cuadro de diálogo abierto o está en un comando, Ir a objetos y Designar ya no se quedan esperando: se avisa al momento con el motivo y se ofrece **Cancelar comando en AutoCAD** (Esc Esc, solo con comando), **Traer AutoCAD** (pone el cuadro al frente), **Reintentar** o **Esperar y hacerlo luego** (repite el último pedido cuando AutoCAD queda libre, hasta 3 min). Opción en Configuración: **Reintentar cuando AutoCAD quede libre (sin preguntar)**. Al seguir la celda (Encuadrar/Resaltar al elegir) solo se avisa en el panel, sin ventanas. El cuadro de diálogo se detecta con cualquier conector; el comando en curso y Cancelar comando necesitan el conector 0.2.7. |
| 0.4.12 | 2026-12-20 | **Ventana de Configuración** (botón en la cinta) con todas las opciones. Opciones nuevas: **Pasar a AutoCAD como ventana activa** y **Llevar el puntero al centro de AutoCAD** al ir a los objetos (Designar y Zona siempre traen AutoCAD); **Pasar a Excel como ventana activa** y **Llevar el puntero al centro de Excel** con VMTCELDAS y VMTAGREGAR. **Arreglo:** tras hacer clic en una celda, el cambio de pestaña del panel a veces no respondía (solo la última pestaña usada aceptaba el clic): ahora cambia con el clic, sin depender del foco del teclado. Requiere el conector VinculosMetrado 0.2.6 para no mover el puntero al pasar a Excel. |
| 0.4.11 | 2026-12-20 | **Armado en texto plano:** lo llevado desde el procesamiento ya no queda vinculado a los objetos y se copia con lo editado a mano. Se inserta en el punto exacto donde quedó el cursor del armado (se muestra debajo). Casilla **Entre paréntesis** en el procesamiento. |
| 0.4.10 | 2026-12-20 | **Procesar objetos en tres apartados a la vista a la vez:** objetos CAD de la fuente, procesamiento con la fórmula simple, y armado de la fórmula compleja con sugerencias de funciones y sintaxis como en el panel. **Inserta:** indica qué apartado se inserta. |
| 0.4.9 | 2026-12-20 | **Procesar objetos:** trae los objetos de todos los números de la celda (antes solo del primero, y una celda con varios números podía quedar vacía). Destino y **fuente** separados: **Usar celda activa** cambia solo la fuente. Cabecera compacta y **Tipos y medida** plegable. Abajo, pestañas **Creación rápida** y **Armado**. |
| 0.4.8 | 2026-12-20 | **Fórmula final en Procesar objetos:** abajo se arma la fórmula que se inserta, con la parte de los objetos que se actualiza sola, la fórmula de la celda como punto de partida, botones SUMA, PROMEDIO, REDONDEAR y × n, y celdas o rangos de Excel tomados con el cursor (**⌖ Celdas de Excel**). El panel quita esos botones rápidos y ofrece **Editor avanzado…**. Las ayudas de la ventana y del panel son más cortas y sin ejemplos. |
| 0.4.7 | 2026-12-20 | **Procesar objetos carga más rápido:** un solo pedido a AutoCAD trae clase, capa y las medidas posibles de cada objeto (antes eran dos pedidos, y cada uno recorría el dibujo). Con el conector 0.2.5 las lecturas no esperan a que AutoCAD quede libre para un comando y el dibujo leído se reutiliza mientras no cambie. Los tiempos de carga quedan en `%TEMP%\VinculosMetradoExcel.log`. Las casillas Valor y Comentario se leen bien en modo nocturno. |
| 0.4.6 | 2026-12-20 | **Cualquier cliente IA:** el autor de reglas, notas y marcas es el nombre del cliente MCP que se conectó (`clientInfo.name`), no siempre `claude`; las descripciones de las herramientas ya no suponen Claude. README con cómo conectar Claude, Codex, Gemini CLI, Cursor y VS Code. |
| 0.4.5 | 2026-12-20 | **Corrección:** la columna Valor seguía mostrando un valor escrito antes a mano (p. ej. 1.7) aunque Medir trajera otra medida. Ahora, si el objeto tiene medida, Valor la muestra siempre y no se edita; un valor viejo queda solo en el tooltip. `vmt_objeto` rechaza `valor` en objetos con medida. **Procesar objetos:** nueva Medida **Propiedad** con una lista de las propiedades que tienen número (con un ejemplo de valor) y el botón **Usar esta medida en la regla**, que la guarda en las reglas que usan esos objetos y vuelve a medir. Requiere el conector VinculosMetrado 0.2.4 (`/api/propiedades`). |
| 0.4.4 | 2026-12-19 | Resuelve [MEJORAS_PENDIENTES.md](MEJORAS_PENDIENTES.md) VMX-08 y VMX-09. **Columna única Valor** en **Objetos vinculados**: medida en vivo o, si no se puede medir, la última guardada (gris); un número escrito fija el valor extraído y vacío vuelve a la medida. **Cambios aprobados desde AutoCAD** (con el conector VinculosMetrado 0.2.3): el complemento da al conector un índice handle → celdas. En la pestaña CoAD se elige **Con confirmación** o **Desactivado** y se ve la celda y el estado del objeto seleccionado. Al editar un objeto vinculado, AutoCAD pregunta Aprobar, Pendiente u Omitir (Enter repite la última). La ficha guarda el estado y la medida anterior, y la celda se vuelve a medir. Estado en el panel (columna y menú), en `vmt_estado` (`cambiosAprobados`), en `vmt_celdas` y en `vmt_objeto` (`estadoRevision`). |
| 0.4.3 | 2026-12-19 | Resuelve [MEJORAS_PENDIENTES.md](MEJORAS_PENDIENTES.md) VMX-06 y VMX-07. **Ficha por objeto:** cada objeto vinculado guarda en el libro lo leído del dibujo (objeto, capa, medida y texto visible) y, en la lista **Objetos vinculados**, las columnas editables **Valor** (el que sacas del objeto, p. ej. 3.15 de `Variable 1,3-5`) y **Comentario**. Sin AutoCAD la lista se ve con lo guardado (tooltip con el texto y la fecha). Claude las llena con `vmt_objeto` o con `objetos[]` en `vmt_regla_poner`, y las lee en `vmt_celdas`. **Dibujo distinto:** si AutoCAD tiene abierto otro DWG que el del libro, un aviso lo dice, comprueba una muestra de handles (misma capa y clase = versión del mismo archivo) y ofrece **Usar este dibujo** o **Mantener el original**; mientras tanto se mide en vivo sin pisar lo guardado. El DWG del libro ya no cambia solo al guardar. Requiere el conector VinculosMetrado 0.2.2 para leer el texto de los objetos. |
| 0.4.2 | 2026-12-19 | Resuelve [MEJORAS_PENDIENTES.md](MEJORAS_PENDIENTES.md) VMX-01 a 04. **Toda la celda:** en una celda con varios números el panel abre con un solo listado de los objetos de todos ellos (origen `.1`, `.2`…), estado consolidado e Ir a objetos de todos a la vez; cada número sigue en el desplegable. **Solo referencia:** regla de la celda entera que solo lista sus objetos de sustento (fórmulas complejas), sin comparar ni escribir. Las fórmulas que mezclan números con referencias (`=18.89-0.05*2+2*C405`) se ofrecen por número al seleccionarlas, y escribir cambia el número exacto sin tocar `C405`. Una nota puesta por Claude ya no tapa las reglas de las sub-celdas. Al reanalizar, las reglas de bloques repetidos (estribo izquierdo y derecho) ya no saltan de un bloque al otro. 95 pruebas del núcleo. |
| 0.4.1 | 2026-12-19 | **Ventana Procesar objetos:** se abre al instante y luego lee AutoCAD, con el aviso "Leyendo…"; antes esperaba la respuesta de AutoCAD (hasta 3 min si había un comando o un cuadro abierto) y a veces no se abría. Un segundo clic mientras se abre ya no abre otra ventana; si falla, sale un aviso en vez de nada; ya no se congela con Excel ocupado. **Conexión con AutoCAD:** si AutoCAD se cerró, se detecta y se reconecta solo; los pedidos de la ventana esperan 30–60 s como máximo con un mensaje claro (pulsa Esc en AutoCAD); la búsqueda de AutoCAD consulta los cuatro puertos a la vez. Procesar e **Ir a objetos** solo toman la celda si está en la hoja analizada (en otra hoja tomaban la misma fila y columna del metrado). Sin mensajes del análisis tapando la ventana. Las herramientas MCP que escriben esperan a que Excel esté libre. |
| 0.4.0 | 2026-12-19 | Panel con tres pestañas. **Notas con historial** por celda (una entrada por revisión, con tipo, título, markdown, resuelta y valor de la celda) y **Índice de partidas** (resumen, filtros, orden, doble clic para ir). Se quitó la lista de partidas de la pestaña Celda: calculaba todo en cada cambio de celda. `vmt_nota` agrega entradas. **Compatibilidad:** un libro guardado con 0.4.0 y vuelto a guardar con 0.3.x conserva solo la nota más reciente de cada celda; instala 0.4.0 en todos los equipos antes de usarlo. |
| 0.3.1 | 2026-12-19 | Ventana Procesar objetos: **Insertar en la celda** (Ctrl+Enter). La fórmula recupera el `=` sola: al aplicar, si el texto es una operación sin `=`, se le pone; al insertar con la fórmula seleccionada, ya no se pierde. Busca AutoCAD 2024 (puerto 7794). Cambio de ventana: **Ir a objetos**, doble clic en un objeto y **Designar** ponen AutoCAD al frente con la vista centrada, los objetos seleccionados y el cursor en el centro. Desde la cinta de AutoCAD (**Agregar a la celda**, **Celdas del objeto**) Excel pasa al frente con la celda seleccionada y el cursor en el centro; los objetos van a la celda activa. El pedido de AutoCAD va primero a Excel y solo si no responde a la aplicación VMT. Requiere el conector 0.2.1. |
| 0.3.0 | 2026-12-18 | Anclas para reglas, notas y avance (siguen a su celda y a la hoja renombrada). Análisis automático al abrir y al cambiar filas o columnas. Guardado seguro y espejo `.vmx.json`. Servidor MCP con herramientas para que Claude proponga vínculos. |
| 0.2.0 | 2026-12-18 | Ventana Procesar objetos. Un `excel.json` junto al `.xll` tiene prioridad (uso portátil y pruebas). |
| 0.1.0 | 2026-12-16 | Primera versión: cinta, panel lateral, datos en el libro, asistente de fórmulas, funciones de hoja y enlace bilateral con AutoCAD. |
