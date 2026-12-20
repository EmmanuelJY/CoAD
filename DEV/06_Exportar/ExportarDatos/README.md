# ExportarDatos v1.3.0: exporta datos de objetos a CSV, Excel, JSON o tabla, por conjunto o por lotes

## Qué hace

Plugin .NET para AutoCAD y Civil 3D con pestaña **CoAD** en la cinta y ventana independiente **Exportar datos** (`EXD`). Lee datos de los objetos designados y los escribe en un archivo, una fila por lote. Cada **columna** es un dato: un filtro apilable de reglas decide qué objetos del lote la alimentan y una **propiedad** decide qué se lee (capa, longitud, área, texto, atributo, propiedad de bloque dinámico, propiedad de Civil 3D, etc.). Cuando una columna tiene varios elementos en el lote, se procesan (suma, promedio, lista, únicos, conteo…) y se pueden **desplegar** en filas de detalle bajo la fila del lote. Después de exportar, las **acciones** modifican los objetos exportados (colores alternos, capa, multileader) o llaman a funciones **LISP** propias. Todo se guarda en **plantillas** reutilizables.

**Por qué plugin y no LISP**: la interfaz con listas editables, pestañas, vista previa y la cinta no se pueden hacer bien con DCL; el XLSX se escribe sin Excel; y desde .NET se leen propiedades de Civil 3D por reflexión. La conexión con LISP se mantiene en los dos sentidos: funciones LISP de transformación y funciones `exd-*` para un LISP maestro.

## Requisitos

- AutoCAD o Civil 3D 2026 o 2027 (también compila para 2025).
- Nada más: el XLSX se escribe sin Excel instalado.

## Instalación

1. `Compilar.ps1` (usa el SDK de .NET en `%LOCALAPPDATA%\Microsoft\dotnet` si existe):
   ```
   powershell -ExecutionPolicy Bypass -File Compilar.ps1
   ```
2. `Instalar.bat` copia `ExportarDatos.bundle` a `%APPDATA%\Autodesk\ApplicationPlugins` (sin administrador). Al abrir AutoCAD aparece `ExportarDatos 1.3.0 cargado…` y la pestaña **CoAD** en la cinta. Si sale el aviso de archivo sin firmar, elija **Cargar siempre**.
3. Para probar sin instalar: `NETLOAD` → `build\bin\2026\ExportarDatos.dll`.

## Uso

**Ejecución rápida** (pestaña **CoAD** de la cinta, como el panel de cotas de Anotar): lista de plantillas, modo (Por lotes / Conjunto), formato y los interruptores **Vista previa**, **Abrir archivo** y **Acciones**; **Ejecutar** exporta enseguida. Los cambios hechos ahí valen para la sesión; **Guardar plantilla** (`EXDGUARDAR`) los conserva. **Configurar** abre la ventana.

La ventana independiente (`EXD`, WPF, no acoplada, redimensionable y con tema claro/oscuro según `COLORTHEME`) recuerda su posición y tamaño; **☰ → Restablecer tamaño** la devuelve a su tamaño inicial. Organiza la configuración en una barra lateral (**Plantilla**, **Columnas**, **Salida**, **Acciones**, **LISP**), muestra las columnas arriba con su detalle (**Objetos**, **Dato**, **Varios elementos**) debajo en dos recuadros con desplazamiento, y una **Vista previa** en vivo abajo (estructura en tiempo real o lectura directa del dibujo con **Leer dibujo**).

1. `EXD` (o **CoAD → Exportar datos**) abre la ventana. Elija una plantilla o pulse **Nueva**. Elija el modo: **Por lotes** o **Conjunto**.
2. En **Columnas** agregue los datos; lo más rápido es **+ Desde objeto…** (designe un objeto y elija el dato). Para la columna seleccionada, en el panel derecho:
   - **Objetos**: reglas `Propiedad · Operador · Valor` que se apilan (todas o alguna). **Desde objeto…** crea reglas con los valores de un objeto de muestra.
   - **Dato**: la propiedad a exportar. **Leer de objeto…** lista todas las propiedades de un objeto con su valor (atributos, bloques dinámicos, Civil 3D, .NET).
   - **Varios elementos**: proceso (Lista, Únicos, Suma, Cantidad…, con su explicación), orden, **Desplegar**, **Columna guía** y **Una fila por elemento guía**.
3. En **Salida** elija formato, archivo y opciones. Guarde la plantilla (**Guardar** o Ctrl+S).
4. Opcional: en **Acciones** lo que debe pasar con los objetos exportados, y en **LISP** sus funciones propias.
5. **Leer dibujo** (en la vista previa inferior) muestra datos reales de la selección o el espacio actual sin salir de la ventana; **Probar** (`EXDPROBAR`) designa como al exportar y muestra la tabla sin guardar ni modificar nada.
6. **▶ Exportar** usa el modo de la plantilla. Por lotes: designe el lote 1, Enter, el lote 2, Enter… Enter sin designar termina; `D` (Deshacer) quita el último lote. Conjunto: una sola selección (o la ya hecha); Enter sin designar = todo el espacio actual.
7. Revise la **vista previa** y pulse **Guardar y aplicar acciones**. Todo el comando (acciones incluidas) se deshace con un solo `U`.

## Comandos

| Comando | Qué hace |
|---|---|
| `EXD` | Ventana independiente: plantillas, columnas, filtros, acciones, salida, LISP y vista previa en vivo. |
| `EXDLOTES` | Exporta por lotes con la plantilla activa. |
| `EXDCONJUNTO` | Exporta una sola selección con la plantilla activa. |
| `EXDEXPORTAR` | Exporta con el modo guardado en la plantilla. |
| `-EXD` | Sin diálogos (scripts y macros): pide plantilla y modo; sin vista previa. |
| `EXDPLANTILLA` | Cambia la plantilla activa por número o nombre. |
| `EXDPROBAR` | Designa como al exportar y muestra la tabla, sin guardar archivo ni modificar objetos. |
| `EXDGUARDAR` | Guarda la plantilla activa (por ejemplo, tras cambiar opciones en la cinta). |
| `EXDULTIMO` | Muestra el último resultado: copiar o guardar en otro formato. |
| `EXDDIAG` | Explica cuántos objetos cumplen cada regla de cada columna y cuántos tienen la propiedad. |
| `EXDCARGARLISP` | Carga los archivos LISP de la plantilla. |
| `EXDCINTA` | Vuelve a crear la pestaña CoAD si desapareció. |
| `EXDAYUDA` | Lista de comandos y funciones LISP. |
| `EXDTOMAR` | Uso interno de la ventana (designar un objeto de muestra). |

Funciones LISP para un LISP maestro: `(exd-plantilla "nombre")`, `(exd-lista)`, `(exd-exportar ss [ruta])`, `(exd-exportar (list ss1 ss2) [ruta])`, `(exd-iniciar ["plantilla"])`, `(exd-agregar ss)`, `(exd-terminar [ruta])`, `(exd-valores ss)`. Detalle en [GUIA_LISP.md](GUIA_LISP.md).

## Propiedades disponibles

| Grupo | Claves |
|---|---|
| General | `Tipo` (nombre DXF), `Clase`, `Capa`, `Color`, `TipoLinea`, `Grosor`, `Transparencia`, `Handle`, `Espacio` |
| Geometría | `Longitud`, `Area`, `Perimetro`, `Cerrado`, `Vertices`, `Radio`, `Rotacion` (grados), `Elevacion`, `CentroX/Y/Z`, `InsercionX/Y/Z`, `InicioX/Y`, `FinX/Y`, `MinX/MinY/MaxX/MaxY`, `Ancho`, `Alto` |
| Texto y cotas | `Texto` (TEXT, MTEXT sin formato, multileader, cota), `AlturaTexto`, `Estilo`, `Medida` |
| Bloques | `Bloque` (nombre efectivo), `EscalaX/Y`, `Atributo:ETIQUETA`, `PropDin:Nombre` |
| Sombreado | `Patron` |
| Civil 3D y otros | `Nombre`, `Descripcion`, `EstacionInicial`, `EstacionFinal`, `NET:Ruta.Prop` (cualquier propiedad .NET), `COM:Prop` (ActiveX), `XData:APP` |

Las mismas claves sirven en las reglas del filtro. Operadores: `Coincide` / `No coincide` (sintaxis común CoAD: texto, `*`, `?`, `a,b`, `!x`, `=exacto`, sin distinguir mayúsculas ni tildes), `=`, `<>`, `>`, `>=`, `<`, `<=` (numéricos si el valor es número).

## Configuración

Por plantilla (archivo JSON en `%APPDATA%\CoAD\ExportarDatos\Plantillas`):

| Opción | Por defecto | Notas |
|---|---|---|
| Modo | Lotes | Lotes o Conjunto. |
| Formato | CSV | CSV, XLSX, TXT (tabulado), JSON, Tabla (de AutoCAD), Portapapeles. |
| Archivo | `{DWGDIR}\{DWG}_{PLANTILLA}` | Variables `{DWGDIR}` `{DWG}` `{PLANTILLA}` `{FECHA}` `{HORA}`; la extensión se pone sola. |
| Separador | `;` | `;` `,` `tab` `|`. |
| Coma decimal | No | `12,50` en vez de `12.50`. |
| Encabezados / Columna Lote | Sí / Sí | |
| Agregar si existe | No | CSV/TXT: añade filas sin repetir encabezados (varios dibujos en un archivo). |
| Vista previa | Sí | Solo en uso interactivo. |
| Ordenar por guía | No | Orden natural (M-2 antes que M-10). |
| Resaltar lotes | Sí | Los lotes ya designados quedan resaltados hasta terminar. |
| Dejar seleccionados | No | Al terminar, los objetos exportados quedan seleccionados. |
| Abrir al terminar | Sí | |

Por columna: nombre, visible, reglas (Y/O), propiedad, factor, decimales (-1 = automático), prefijo, sufijo, proceso, separador, orden de elementos (X, Y de arriba abajo, valor), desplegar, guía, una fila por elemento guía, asociación (más cercano / dentro).

## Casos especiales (decisiones tomadas)

| Caso | Qué hace |
|---|---|
| Plugin o LISP | Plugin con pestaña en la cinta; los LISP se conectan como acciones y con las funciones `exd-*`. |
| Columna guía | Va primero en el archivo e identifica la fila. Con «una fila por elemento guía», cada elemento guía del lote es una fila y los demás objetos se reparten al **más cercano** o al contorno que los contiene (**Dentro**, el más pequeño si hay anidados). Un objeto que es a la vez guía y dato de otra columna va siempre con su propia fila. |
| Desplegar | La fila del lote muestra el resultado del proceso (p. ej. la suma) y debajo van las filas de detalle con cada elemento; en Excel quedan en gris y agrupadas (nivel de esquema 1). Con varias columnas desplegadas, la fila de detalle *i* lleva el elemento *i* de cada una. |
| Objeto que cumple el filtro pero no tiene la propiedad | No entra en la columna; se avisa con el número de objetos. |
| Columna sin reglas | Toma todos los objetos del lote. |
| Sumas con textos | Se toma el primer número del texto (`L=12,50 m` → 12.5); los textos sin número se ignoran con aviso. |
| Archivo abierto en Excel | Se guarda como `nombre (2).xlsx` y se avisa. |
| Esc durante los lotes | Pregunta si exporta los lotes ya designados `[Si/No] <Si>`. |
| Objetos en capas bloqueadas | Las acciones de color y capa los omiten y avisan. Las acciones LISP deben comprobarlo ellas. |
| Orden de ejecución | Lectura → vista previa → acciones (en orden) → escritura. Cancelar la vista previa no cambia nada. |
| Acción LISP | Parámetro `NOMBRE resto`: la primera palabra es la función, el resto llega como `PARAM`. La función se registra con `(vl-acad-defun 'NOMBRE)`. Si falla en la primera fila, no se insiste en las demás. |
| Desde LISP (`exd-*`, `-EXD`) | Sin vista previa ni preguntas; la tabla de AutoCAD se inserta en 0,0. |
| Multileader | Estilo actual; texto con `{valor}`, `{lote}`, `{fila}` y `{NombreDeColumna}`; flecha al centro del primer objeto de la columna; desfase DX/DY. |

## Datos en el DWG

El plugin no guarda nada en el dibujo. Las plantillas y la última plantilla usada están en `%APPDATA%\CoAD\ExportarDatos`. Las acciones cambian color o capa de los objetos y crean multileaders (y lo que hagan los LISP del usuario).

## Pruebas

- `tests/Pruebas` (57 pruebas, se ejecutan en `Compilar.ps1`): sintaxis de búsqueda, números en textos, orden natural, armado de filas por lotes con guía y detalle, procesos, asociación Dentro / más cercano, CSV con comillas y agregar, XLSX válido (XML bien formado), archivo bloqueado, JSON, plantillas de ejemplo ida y vuelta, y validación del XAML de la ventana WPF en tema oscuro y claro.
- Compila para AutoCAD 2025, 2026 y 2027 sin advertencias (2026-12-20).
- Prueba en Civil 3D 2026 (2026-12-11, dibujo nuevo): carga del plugin, pestaña CoAD en la cinta, paleta, `-EXD` por lotes con ventana, funciones `exd-iniciar/agregar/terminar`, `exd-exportar`, `exd-valores`, `exd-plantilla`, `exd-lista`; salida CSV, XLSX y JSON; suma con detalle desplegado, únicos, atributo de bloque, Dentro de polilínea; acciones Multileader, Capa y LISP (`EXD-COLORES`, `EXD-CLASIFICAR` con columna de resultado, `EXD-MLEADER`, función propia con parámetro). La lista de argumentos que recibe la función LISP se verificó tal como la documenta GUIA_LISP.md.
- Corregido en esa prueba: los pares de la lista de argumentos a LISP se armaban mal (error «extra :LE element in reslist»); los errores de una función LISP ahora muestran el mensaje real.
- Sin probar: AutoCAD 2025/2027, EXDCONJUNTO y EXDLOTES con selección manual en pantalla, salida Tabla y Portapapeles, maestro `EXDMARCOS`.

## Limitaciones

- No agrupa por valor (una fila por capa, por ejemplo): las filas salen de los lotes o de los elementos guía. Para agrupar, use una columna guía con «una fila por elemento».
- «Agregar si existe» solo para CSV y TXT; el XLSX se reescribe.
- La vista previa muestra hasta 5000 filas (el archivo las lleva todas).
- La Tabla de AutoCAD usa el estilo de tabla actual; con miles de filas es lenta.
- Las propiedades `COM:` dependen de ActiveX y pueden ser lentas en selecciones grandes.

## Archivos

| Archivo | Contenido |
|---|---|
| `src/ExportarDatos/Plugin.cs` | Arranque, versión, mensaje de carga. |
| `src/ExportarDatos/Comandos.cs` | Comandos, flujo de exportación (lotes y conjunto) y funciones LISP `exd-*`. |
| `src/ExportarDatos/Modelo.cs` | Plantilla, reglas, patrones, procesos y armado de filas (sin AutoCAD, probado). |
| `src/ExportarDatos/Salida.cs` | CSV, TXT, JSON y XLSX sin Excel (sin AutoCAD, probado). |
| `src/ExportarDatos/Estado.cs` | Plantilla activa, carpeta de plantillas y plantillas de ejemplo. |
| `src/ExportarDatos/Propiedades.cs` | Lectura de propiedades de AutoCAD y Civil 3D (reflexión) y catálogo para la interfaz. |
| `src/ExportarDatos/Motor.cs` | Lectura de lotes con filtros, acciones, llamada a LISP, tabla y resaltado. |
| `src/ExportarDatos/Ventana.cs` | Ventana independiente WPF (no acoplada), vista previa en vivo y enlace con AutoCAD. |
| `src/ExportarDatos/VentanaXaml.cs` | Diseño XAML moderno (tema claro/oscuro) de la ventana, sin dependencia de AutoCAD. |
| `src/ExportarDatos/Dialogos.cs` | Vista previa, selector de propiedades, cuadro de texto. |
| `src/ExportarDatos/Cinta.cs` | Pestaña CoAD de la cinta (Id `COAD_TAB`, compartible con otros plugins). |
| `src/ExportarDatos/Tema.cs` | Tema claro/oscuro según `COLORTHEME`. |
| `LISP/EXD_Colores.lsp` | Ejemplo: colores alternos rojo, amarillo, verde (`EXD-COLORES`). |
| `LISP/EXD_Multileader.lsp` | Ejemplo: multileader con el dato exportado (`EXD-MLEADER`). |
| `LISP/EXD_Calculos.lsp` | Ejemplo: función que devuelve un valor para una columna nueva (`EXD-CLASIFICAR`). |
| `LISP/EXD_Maestro.lsp` | Ejemplo de LISP maestro: un lote por marco (`EXDMARCOS`). |
| `GUIA_LISP.md` | Cómo escribir funciones LISP de transformación y usar las funciones `exd-*`. |

## Historial

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0.0 | 2026-12-11 | Primera versión. Probada en Civil 3D 2026 (beta); corregido el paso de argumentos a funciones LISP. |
| 1.1.0 | 2026-12-11 | Paleta más guiada: pestañas numeradas, siguiente paso, explicación del modo, un solo botón Exportar, opciones con nombres claros y su explicación, comando EXDPROBAR, tamaño inicial 500 × 900 y «Restablecer tamaño». |
| 1.2.0 | 2026-12-11 | Panel «Ejecución rápida» en la cinta: plantillas, modo, formato, vista previa, abrir archivo y acciones, con Ejecutar, Probar, Guardar plantilla y Configurar. Opción de plantilla «Aplicar las acciones al exportar». Comando EXDGUARDAR. Títulos de la paleta sin forma de pregunta. |
| 1.3.0 | 2026-12-20 | Nueva interfaz independiente en WPF (reemplaza la paleta acoplable WinForms): barra lateral con las secciones (Plantilla, Columnas, Salida, Acciones, LISP), columnas y detalle apilados con desplazamiento, vista previa en vivo abajo con botón «Leer dibujo», y tema claro/oscuro automático según `COLORTHEME`. Conserva los nombres cortos y directos de todas las opciones y el panel de la cinta. |
