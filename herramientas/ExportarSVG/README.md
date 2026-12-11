# ExportarImagen.lsp (nuevo): exportar una selección a SVG, EMF, PNG o JPEG

Archivo: solo `ExportarImagen.lsp`. El conversor `ConvertirImagen.ps1` va incluido dentro del LISP y se escribe solo en `%LOCALAPPDATA%\ExportarImagen` (v1.1). Puede cargarse junto al antiguo `ExportarSVG.lsp`, porque usa sus propios comandos, opciones y capa de marco (`EXPIMG-MARCO`).

| Comando | Qué hace |
|---|---|
| `EXPIMG` | Sin marco: pide dos esquinas y crea el marco editable. Con marco (ENTER): captura, guarda, envía a Excel y borra el marco. |
| `EXPIMGMARCO` | Marco nuevo (reemplaza al anterior). |
| `EXPIMGCFG` | Cuadro de configuración. `-EXPIMGCFG` lo hace por línea de comandos. |
| `EXPIMGEXCEL` | Reenvía la última imagen a Excel. |
| `EXPIMGDIAG` | Informe de objetos para depurar. |

**Un solo formato en todo el flujo.** El formato elegido en `EXPIMGCFG` es el que se guarda y el que se inserta en Excel, ya sea directamente o por macro. No quedan SVG sueltos: si hace falta uno intermedio, se crea en `%TEMP%` y se borra. Si la conversión falla, no se guarda nada, se avisa y el marco se conserva para reintentar.

| Formato | Tipo | Para qué |
|---|---|---|
| SVG | vectorial | Office 365 / 2019+. |
| **EMF** | vectorial (metaarchivo mejorado) | Excel, Word y PowerPoint de cualquier versión, y otros programas. **EMF+** conserva las transparencias; **Clásico** (solo GDI) es para programas antiguos. **Textos como curvas** da un aspecto exacto aunque falte la fuente; sin esa opción los textos siguen siendo texto. Se inserta al mismo tamaño que el marco en pantalla. |
| PNG | píxeles, transparente | Resolución configurable (300 ppp por defecto). |
| JPEG | píxeles, fondo blanco | Más liviano; calidad configurable. |

**Rapidez (v1.2)**
- **Segundo plano** (activado por defecto, en `EXPIMGCFG` > Excel): en cuanto se escribe la geometría, AutoCAD queda libre. La conversión y el envío a Excel siguen solos. Si algo falla, Windows muestra un aviso, y si Excel está ocupado se reintenta durante unos 10 s.
- **PNG/JPEG sin navegador**: se dibujan con GDI+ y tardan menos de 1 s, frente a 3–5 s con Edge. Mismo tamaño, transparencia y resolución. La casilla "Generar con Edge" recupera el método anterior.
- La línea de resumen muestra cuánto tardó la geometría.

Los archivos se llaman `<dwg>_cap_01.<ext>`, `_02`… y se guardan junto al DWG o en la carpeta configurada. La macro por defecto es `RecibirImagen`.

---

# ExportarSVG.lsp: exportar una selección a SVG para Excel

**Comando:** `SVGSEL` (alias `EXPSVG`)

## Por qué SVG
| Formato | Vectorial en Excel | Transparencia | Notas |
|---|---|---|---|
| **SVG** | Sí (Excel 365 / 2019 / 2021 / 2024) | Sí, nativa | Se puede escalar sin perder nitidez y además se puede "Convertir en forma" para editarlo en Office. |
| EMF | Sí | Limitada | Office 2016 o anterior. Desde AutoCAD solo sale bien con PLOT y un controlador EMF. |
| PDF | No (Excel lo inserta como objeto o como imagen) | — | No sirve para pegar como imagen. |

El LISP escribe el SVG directamente a partir de la geometría, así que no hace falta PLOT, ni plot styles, ni convertidores externos.

## Uso (v8)
1. `APPLOAD` → `ExportarSVG.lsp`
2. `SVGSEL` → `Primera esquina del marco o [Modo/Fondo/Grosor]:` y luego la esquina opuesta:
   - **de izquierda a derecha** → *Ventana*: marco azul, solo los objetos completamente dentro.
   - **de derecha a izquierda** → *Cruce*: marco verde, los objetos dentro o que tocan el marco.
3. El marco queda **seleccionado con pinzamientos**, listo para editar, como **polilínea editable** en la capa `SVG-MARCO` (no se imprime). Puedes moverle vértices con pinzamientos, agregar vértices o arcos, o cambiarle el color: verde = cruce, azul = ventana.
4. **ENTER**: como repite `SVGSEL` y ya hay un marco, captura directamente.
   - La **forma del marco** recorta la imagen y define qué objetos entran (selección por polígono WP/CP).
   - **Tamaño** = el del marco en pantalla con el zoom actual. Si quieres la imagen más grande, haz zoom antes de pulsar ENTER. El marco debe estar visible en pantalla.
   - Después de exportar, **el marco se borra**, así que el siguiente `SVGSEL` vuelve a pedir uno.
   - Se guarda junto al DWG como `<dwg>_svg_01.svg`, `_02`… sin preguntar.
5. **Envío a Excel** (opción `Excel` en la primera esquina o en `SVGOPC`):
   - `Insertar` (por defecto): la imagen se inserta en el libro activo, en la hoja activa, con la esquina en la celda activa y a su tamaño original. No necesita macros.
   - `Macro`: AutoCAD llama a una macro tuya con `Application.Run` y le pasa `(ruta, anchoPx, altoPx, dwg)`. La macro decide qué hacer. Si es una `Function`, el texto que devuelve aparece en AutoCAD como confirmación. Ver `ModuloSVG.bas`.
   - `No`: solo se guarda el archivo.
   - `SVGEXCEL` repite el envío de la última captura.
   - Si Excel está ocupado (editando una celda, con un cuadro de diálogo abierto u otra macro en curso), no acepta el envío: libéralo y usa `SVGEXCEL`.

### Macro receptora (ModuloSVG.bas)
1. En Excel, Alt+F11 > Archivo > Importar archivo > `ModuloSVG.bas`. Puede ir en tu libro `.xlsm` o en `PERSONAL.XLSB`, para tenerla siempre disponible.
2. En AutoCAD, `SVGOPC` > `Excel` > `Macro`, y luego el nombre de la macro:
   - `RecibirSVG`, si está en el libro activo.
   - `'Libro.xlsm'!RecibirSVG`, si está en otro libro abierto.
   - `PERSONAL.XLSB!RecibirSVG`, si está en el libro de macros personal.
3. En Excel, ejecuta `IniciarRecepcion` (Alt+F8) con la hoja y la celda de destino activas. Para dejar de recibir, ejecuta `DetenerRecepcion`.
4. La macro de ejemplo hace lo siguiente con cada imagen:
   - la inserta en la celda de destino y la ajusta si la celda está combinada;
   - anota el dibujo de origen y la hora en la celda de la derecha;
   - baja a la primera fila libre, de modo que las capturas se apilan una debajo de otra.

   Cambia el bloque `INSTRUCCIONES PROPIAS` con lo que necesites.

VBA no puede quedarse "escuchando" en un bucle: mientras una macro se ejecuta, Excel no atiende a nadie más. Por eso la macro queda **armada** con `IniciarRecepcion` y es AutoCAD quien la dispara en cada captura.

## Configuración (SVGOPC)
`SVGOPC` (o `Configurar` al pedir la primera esquina) abre un cuadro con todas las opciones:
- **Formato**: SVG (vectorial), PNG (admite transparencia) o JPEG (fondo blanco, más liviano).
- **Resolución** en ppp (96 a 1200; 300 por defecto), **calidad JPEG** (30–100, 92 por defecto) y **Guardar también el SVG**.
- **Color**: Original, Contraste o Negro. **Fondo**: Transparente o Blanco (el JPEG siempre es blanco). **Grosor de línea**: Reales o Uniforme.
- **Excel**: No enviar, Insertar en la celda activa, o Enviar a macro (con el nombre de la macro).
- **Carpeta de salida**: vacía = junto al dibujo; con `...` se elige otra.

`-SVGOPC` hace lo mismo por línea de comandos.

## PNG y JPEG
- Salen **del mismo SVG**, así que es el mismo dibujo con los mismos colores, grosores, contraste y transparencia, pero en píxeles. A 300 ppp tienen unas 3 veces más detalle que la pantalla.
- Llevan la resolución grabada, así que en Excel se insertan al **mismo tamaño** que el SVG.
- Se generan con **Microsoft Edge** (viene con Windows) o con Chrome, en modo invisible, mediante `ExportarPNG.ps1`. **Este archivo debe estar en la misma carpeta que `ExportarSVG.lsp`.**
- Si la conversión falla, se guarda el SVG y se avisa.
- Los archivos se llaman `<dwg>_cap_01.png` / `.jpg` / `.svg`, `_02`…

## Macro de Excel (modInsertarImagen.bas, antes modInsertarSVG)
- **Nombres nuevos (v4)**: módulo `modInsertarImagen`, formulario `frmInsertarImagen`, macros `InsertarImagen` (abre el formulario), `InstalarFormularioImagen` y `RecibirImagen` (la que llama AutoCAD). **Quita del libro** el módulo `modInsertarSVG` y el formulario `frmInsertarSVG` antiguos (y `ModuloSVG` si sigue ahí), importa `modInsertarImagen.bas` y ejecuta `InstalarFormularioImagen` una vez. La configuración guardada se conserva.
- Inserta SVG, PNG, JPG, GIF, BMP, TIF, EMF, WMF, ICO y WEBP.
- Con **Excel = Macro**, AutoCAD llama a `RecibirImagen`. **No hace falta abrir el formulario**: si está cerrado, la imagen se inserta al instante en la celda activa con la última configuración guardada (tamaño, medida, margen, bajar, reemplazar, insertar filas). Si está abierto, usa lo que tenga marcado.
- La casilla "Recibir capturas de AutoCAD" (que se guarda) activa o desactiva la recepción.
- **Vista previa rápida (v4)**: las vistas previas se guardan reducidas en `%LOCALAPPDATA%\InsertarImagen\cache` (se borran solas a los 30 días). La segunda vez que ves una imagen, aparece al instante. Las que faltan se generan cuando dejas de moverte por la lista, y las siguientes se precargan en el sentido en que avanzas.
- **Navegación**: con las flechas ↑ ↓ y RePág/AvPág, desde el buscador o desde la lista, y con Enter se inserta. La **rueda del ratón** desplaza la vista de la lista (3 filas por muesca) sin cambiar la imagen seleccionada.
- Antes de editar el código VBA, cierra el formulario, porque la rueda usa un gancho de Windows que se desactiva al cerrarlo.

## Orden de dibujo
Los objetos se escriben en el orden de visualización de AutoCAD (DRAWORDER / TEXTTOFRONT). Lo que está al frente en pantalla queda encima en el SVG, por ejemplo un sombreado traído al frente. Dentro de un bloque se usa el orden de su definición.

## Modo Contraste
Oscurece solo los colores claros (luminancia > 0.60) hasta una luminancia de 0.40, sin cambiar el tono: el amarillo pasa a oliva, el cian a verde azulado y los grises claros a gris medio. El blanco puro pasa a negro. Los rellenos sólidos se tratan con más suavidad (solo los que superan 0.85, y bajan hasta 0.70) para que no tapen el dibujo. Todos los umbrales están en la sección *Parametros* al inicio del archivo.

## Qué exporta
LINE, LWPOLYLINE (con arcos reales y ancho), POLYLINE 2D/3D, ARC, CIRCLE, ELLIPSE, SPLINE, TEXT, MTEXT, atributos, HATCH (sólido, degradado como color plano, y de patrón convertido en líneas), SOLID, 3DFACE, bloques anidados, cotas, directrices, MLEADER, tablas, regiones y cualquier objeto que se pueda descomponer (incluidos varios objetos de Civil 3D).

Respeta el color (ACI y color verdadero), el tipo de línea, el grosor y la transparencia, también cuando son ByLayer o ByBlock dentro de bloques. Las capas apagadas o congeladas dentro de bloques no se exportan. La transparencia de objeto y de capa se exporta como `fill-opacity`/`stroke-opacity`.

**El dibujo no se modifica:** lo que hay que descomponer se descompone en copias temporales que se borran al terminar.

## Límites
- **Textos**: se escriben como texto real. Las fuentes SHX (romans, simplex…) se sustituyen por Arial, así que el ancho puede variar un poco. La posición se mantiene en el punto de justificación.
- No exporta POINT, XLINE, RAY, imágenes raster, WIPEOUT, OLE, sólidos 3D ni xrefs (hay que unirlas al dibujo con BIND primero). Al final se muestra un resumen de lo omitido.
- Degradados: se exportan con el primer color, como relleno plano.
- Sombreados de patrón muy densos generan muchas líneas, y el archivo puede pesar bastante.
- Las anulaciones de propiedades de capa en ventanas gráficas no se tienen en cuenta.
