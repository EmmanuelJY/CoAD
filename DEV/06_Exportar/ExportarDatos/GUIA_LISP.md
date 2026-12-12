# Guía: funciones LISP de transformación para ExportarDatos

ExportarDatos puede llamar a funciones AutoLISP propias después de exportar, una vez por cada fila principal del resultado. Sirven para **modificar los objetos exportados** (colores, capas, textos, bloques) o para **calcular un valor nuevo** que se agrega como columna al archivo.

Ejemplos listos en la carpeta `LISP/`:

| Archivo | Función | Qué hace |
|---|---|---|
| `EXD_Colores.lsp` | `EXD-COLORES` | Alterna el color de los objetos por fila: rojo, amarillo, verde (o los colores que se indiquen). |
| `EXD_Multileader.lsp` | `EXD-MLEADER` | Agrega un multileader con el dato exportado, apuntando al primer objeto de la columna. |
| `EXD_Calculos.lsp` | `EXD-CLASIFICAR` | No modifica nada: devuelve `OK` o `SUPERA` según un límite, para una columna nueva. |
| `EXD_Maestro.lsp` | comando `EXDMARCOS` | LISP maestro: un lote por cada marco (polilínea cerrada) de una capa. |

## 1. Cómo se conecta una función

1. Escriba la función en un `.lsp` (ver la plantilla de abajo) y regístrela con `(vl-acad-defun 'NOMBRE)`. Sin ese registro el plugin no la encuentra.
2. Cárguela: `APPLOAD`, o en la paleta **EXD → LISP → Agregar…** y **Cargar ahora** (`EXDCARGARLISP`). Los archivos de esa lista se guardan con la plantilla.
3. En **EXD → Acciones**, agregue una acción de tipo **LISP**:
   - **Parámetro**: `NOMBRE` o `NOMBRE texto`. La primera palabra es la función; el resto llega a la función como `PARAM`. Ejemplo: `EXD-COLORES 30,150,200`.
   - **Objetos de**: la columna cuyos objetos recibe la función en `OBJETOS` y cuyo valor llega en `VALOR`. `(todas)` = todos los objetos de la fila.
   - **Resultado en columna** (opcional): si la función devuelve un texto o un número, se escribe en esa columna nueva del archivo.
4. Las acciones se ejecutan **en orden**, después de la vista previa y antes de escribir el archivo. Todo el comando se deshace con un solo `U`.

## 2. Qué recibe la función

Un solo argumento: una lista de asociación con estas claves.

| Clave | Tipo | Contenido |
|---|---|---|
| `"FILA"` | entero | Número de fila principal (1, 2, 3…). Útil para alternar. |
| `"LOTE"` | entero | Número de lote. En modo Conjunto con «una fila por elemento guía», varias filas comparten lote. |
| `"PARAM"` | texto | Lo que se escribió después del nombre de la función en el parámetro. |
| `"COLUMNA"` | texto | Nombre de la columna elegida en «Objetos de» (`""` = todas). |
| `"VALOR"` | texto | Valor exportado de esa columna en esta fila (ya procesado: suma, lista, etc.). |
| `"OBJETOS"` | lista de ename | Objetos de esa columna en esta fila (o todos los de la fila). |
| `"DATOS"` | lista de pares | `(("Columna" . "valor") …)` con todas las columnas de la plantilla. |
| `"COLUMNAS"` | lista | `(("Columna" "valor" ename1 ename2 …) …)`: valor y objetos de cada columna. |

Ejemplo de lo que llega:

```lisp
(("FILA" . 2) ("LOTE" . 2) ("PARAM" . "") ("COLUMNA" . "Area") ("VALOR" . "60.00")
 ("OBJETOS" <Entity name: 1f2a0> <Entity name: 1f2b0>)
 ("DATOS" ("Nombre" . "M-2") ("Area" . "60.00") ("Cantidad" . "2"))
 ("COLUMNAS" ("Nombre" "M-2" <Entity name: 1f290>) ("Area" "60.00" <Entity name: 1f2a0> <Entity name: 1f2b0>) ("Cantidad" "2" …)))
```

Los valores llegan como **texto** (con el formato de la columna: decimales, prefijo, sufijo). Para operar, conviértalos con `distof` o `atof`, reemplazando la coma decimal si la plantilla la usa.

## 3. Qué puede devolver

- Un **texto** o un **número**: si la acción tiene «Resultado en columna», se escribe en esa columna.
- Cualquier otra cosa (`nil`, `T`, una lista): se ignora.

## 4. Plantilla para una función nueva

```lisp
;;; =====================================================================
;;; EXD_MiFuncion.lsp  -  Funcion de transformacion para ExportarDatos: EXD-MIFUNCION
;;; ---------------------------------------------------------------------
;;; @herramienta ExportarDatos (funcion LISP)
;;; @version     1.0 2026-12-11
;;; @prefijo     EXD
;;; @comandos    (ninguno) funcion EXD-MIFUNCION
;;; @requiere    ExportarDatos (plugin .NET)
;;; @datos-dwg   (nada)
;;; @probado     sin probar
;;; ---------------------------------------------------------------------
;;; Que hace con los objetos de cada fila y que devuelve.
;;; Uso: cargar y agregar en EXD > Acciones una accion LISP: EXD-MIFUNCION [param]
;;; =====================================================================
(vl-load-com)

(defun EXD:dato (fila clave) (cdr (assoc clave fila)))
(defun EXD:objetos (fila) (cdr (assoc "OBJETOS" fila)))

(defun EXD-MIFUNCION (fila / valor obj)
  (setq valor (EXD:dato fila "VALOR"))
  (foreach e (EXD:objetos fila)
    (setq obj (vlax-ename->vla-object e))
    ;; ... modificar obj con vla-put-* dentro de vl-catch-all-apply
    )
  valor)                          ; texto o numero para "Resultado en columna", o nil

(vl-acad-defun 'EXD-MIFUNCION)    ; obligatorio
(princ)
```

## 5. Reglas para que funcione bien

- **Nombre**: `EXD-` + verbo o descripción en mayúsculas, sin tildes ni ñ (`EXD-CAPA-POR-ESTADO`). Debe ser único.
- **Sin interacción**: no use `getpoint`, `ssget` interactivo, `command` con pausas ni diálogos. La función corre dentro del comando de exportación.
- **Prefiera `vla-*` a `command`**: es más rápido y no depende de las variables del usuario. Si usa `command`, use `(command-s …)`.
- **Errores**: envuelva cada cambio con `vl-catch-all-apply`. Un error no controlado detiene la acción para las filas siguientes (el plugin lo avisa en la línea de comandos).
- **Capas bloqueadas**: compruebe `(vla-get-Lock (vla-Item (vla-get-Layers doc) capa))` si va a modificar objetos; el plugin no lo hace por usted en las acciones LISP.
- **No borre objetos** que el usuario no pidió borrar. Si crea objetos (textos, multileaders, bloques), créelos en el mismo espacio que el objeto (ver `EXD:espacio` en `EXD_Multileader.lsp`).
- **Variables de configuración** globales con el prefijo `*EXD:…*` (por ejemplo `*EXD:LIMITE*`), definidas al cargar el archivo.
- **Sin tildes ni ñ** dentro del `.lsp` (regla 7.1 de las directivas CoAD).

## 6. LISP maestro: ejecutar la exportación por lotes desde LISP

El plugin publica estas funciones:

| Función | Qué hace | Devuelve |
|---|---|---|
| `(exd-plantilla ["nombre"])` | Activa una plantilla (sin argumento, solo consulta). | nombre o nil |
| `(exd-lista)` | Plantillas disponibles. | lista de nombres |
| `(exd-exportar ss [ruta])` | Exporta un conjunto (modo Conjunto). | número de filas o nil |
| `(exd-exportar (list ss1 ss2 …) [ruta])` | Cada conjunto es un lote. | número de filas o nil |
| `(exd-iniciar ["plantilla"])` | Empieza una exportación por lotes. | T o nil |
| `(exd-agregar ss)` | Agrega un lote (también acepta una lista de enames). | valores de la fila del lote |
| `(exd-terminar [ruta])` | Arma el archivo con los lotes agregados y ejecuta las acciones. | ruta o nil |
| `(exd-valores ss)` | Solo calcula, sin escribir ni modificar. | `((encabezados…) (fila…) …)` |

Si `ruta` termina en `.xlsx`, `.csv`, `.txt` o `.json`, ese formato manda sobre el de la plantilla. Sin `ruta` se usa la de la plantilla (`{DWGDIR}\{DWG}_{PLANTILLA}`). Desde LISP no hay vista previa ni preguntas.

Ejemplo mínimo:

```lisp
(exd-iniciar "Ejemplo - Lotes texto y areas")
(foreach marco (list ss1 ss2 ss3) (exd-agregar marco))
(exd-terminar (strcat (getvar "DWGPREFIX") "resumen.xlsx"))
```

Para varios dibujos, combine el LISP maestro con un script (`.scr`) que abra cada DWG, cargue el `.lsp` y llame al comando; con la opción **Agregar al archivo si existe** (CSV/TXT) todos los dibujos escriben en el mismo archivo.

También existe `-EXD` (sin diálogos) para scripts: pide plantilla y modo en la línea de comandos.
