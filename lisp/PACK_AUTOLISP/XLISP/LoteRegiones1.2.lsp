;;; ==========================================================================
;;; LoteRegiones.lsp  v1.2
;;; Ejecuta cualquier comando LISP de selección por ventana sobre una serie
;;; de MARCOS (recuadros o polígonos cerrados) dibujados en el plano.
;;;
;;; COMANDOS
;;;   MARCOS  Dibuja recuadros (2 esquinas) en la capa LOTE_MARCOS
;;;           (capa no imprimible). También sirve cualquier polilínea
;;;           CERRADA de lados rectos que dibuje usted en esa capa.
;;;   LOTE    Pide el comando (ej. HTN, TRSP, EXPLI) y los marcos.
;;;
;;; MENÚ DE LOTE
;;;   Marcos [Modo/Orden/Ejecucion/Vista/Seleccionar/Todos]
;;;     Modo        Dentro (_WP: objetos totalmente dentro del marco)
;;;                 Cruce  (_CP: también los que cruzan el borde)
;;;     Orden       Submenú (ver abajo)
;;;     Ejecucion   PorMarco: el comando se ejecuta una vez por marco
;;;                           (HTN, TRSP, GUIALADOS...).
;;;                 Unica:    el comando se ejecuta una sola vez y cada
;;;                           selección de su bucle recibe el siguiente
;;;                           marco (EXPLI, CPL...).
;;;     Vista       Numera temporalmente TODOS los marcos de la capa en
;;;                 el orden actual, para revisarlo antes de ejecutar.
;;;     Seleccionar Elegir los marcos con una selección normal.
;;;     Todos       Todos los marcos de la capa en la presentación actual.
;;;     (ENTER repite la última opción usada entre Seleccionar/Todos)
;;;
;;;   Orden [Columnas/Filas/Manual/Horizontal/Vertical]
;;;     Columnas    Agrupa los marcos en columnas (marcos que se solapan
;;;                 en X). Recorre columna por columna.
;;;     Filas       Agrupa en filas (solapados en Y). Recorre fila por fila.
;;;     Manual      El orden es el orden en que usted hace clic en cada
;;;                 marco (se numeran mientras los elige).
;;;     Horizontal  Alterna  izq->der  /  der->izq
;;;     Vertical    Alterna  arriba->abajo  /  abajo->arriba
;;;     Ej.: Columnas + izq->der + arriba->abajo = hoja de secciones
;;;          leída columna por columna, cada una de arriba hacia abajo.
;;;
;;; PERSISTENCIA
;;;   Comando, Modo, Orden, sentidos, Ejecucion y Seleccionar/Todos se
;;;   guardan en el registro (setenv) apenas se cambian, y se recuperan
;;;   en cada ejecución y al abrir AutoCAD de nuevo.
;;;
;;; COLORES AL TERMINAR
;;;   verde = ejecutado / marco con objetos
;;;   amarillo = sin resultado (exit) / marco vacío
;;;   rojo = error.   ESC cancela el lote.   Deshacer todo: UNDO -> Atrás.
;;;
;;; PREPARAR UN LISP (cambio mínimo, 2 pasos)
;;;   1. Al inicio del archivo, fuera de cualquier defun:
;;;        (if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))
;;;   2. Reemplazar la selección interactiva:
;;;        (ssget filtro)  ->  (LOTE:ssget filtro)
;;;        (ssget)         ->  (LOTE:ssget nil)
;;; ==========================================================================

(vl-load-com)

;;; --------------------------------------------------------------------------
;;; Configuración persistente (registro)
;;; --------------------------------------------------------------------------
(setq *LOTE:CAPA* "LOTE_MARCOS")

(defun LOTE:cfg-leer (clave def validos / v)
  (setq v (getenv (strcat "LOTE_" clave)))
  (if (and v (/= v "") (or (null validos) (member v validos))) v def)
)

(defun LOTE:cfg-poner (clave valor)
  (setenv (strcat "LOTE_" clave) valor)
  valor
)

(defun LOTE:cfg-cargar ()
  (setq *LOTE:CMD*   (LOTE:cfg-leer "CMD"   nil nil)
        *LOTE:MODO*  (LOTE:cfg-leer "MODO"  "Dentro"   '("Dentro" "Cruce"))
        *LOTE:ORDEN* (LOTE:cfg-leer "ORDEN" "Columnas" '("Columnas" "Filas" "Manual"))
        *LOTE:HORIZ* (LOTE:cfg-leer "HORIZ" "IzqDer"   '("IzqDer" "DerIzq"))
        *LOTE:VERT*  (LOTE:cfg-leer "VERT"  "ArribaAbajo" '("ArribaAbajo" "AbajoArriba"))
        *LOTE:EJEC*  (LOTE:cfg-leer "EJEC"  "PorMarco" '("PorMarco" "Unica"))
        *LOTE:SEL*   (LOTE:cfg-leer "SEL"   "Todos"    '("Todos" "Seleccionar")))
)

(LOTE:cfg-cargar)

;;; Estado interno de una ejecución
(setq *LOTE:ACTIVO* nil      ; nil | MARCO | UNICA
      *LOTE:PTS*    nil
      *LOTE:USADO*  nil
      *LOTE:COLA*   nil
      *LOTE:N*      0
      *LOTE:TOTAL*  0
      *LOTE:CON*    0
      *LOTE:VAC*    0
      *LOTE:TEMP*   nil)     ; etiquetas temporales de numeración

;;; --------------------------------------------------------------------------
;;; Selección dentro de un marco con el filtro del comando (sin los marcos)
;;; --------------------------------------------------------------------------
(defun LOTE:sel-marco (pts flt)
  (ssget (if (= *LOTE:MODO* "Cruce") "_CP" "_WP")
         pts
         (append '((-4 . "<AND"))
                 flt
                 (list '(-4 . "<NOT") (cons 8 *LOTE:CAPA*) '(-4 . "NOT>"))
                 '((-4 . "AND>"))))
)

;;; --------------------------------------------------------------------------
;;; Sustituto de ssget que usan los LISP preparados
;;; --------------------------------------------------------------------------
(defun LOTE:ssget (flt / it ss)
  (cond
    ;; Ejecución única: cada llamada consume el siguiente marco
    ((= *LOTE:ACTIVO* 'UNICA)
     (if *LOTE:COLA*
       (progn
         (setq it          (car *LOTE:COLA*)
               *LOTE:COLA* (cdr *LOTE:COLA*)
               *LOTE:N*    (1+ *LOTE:N*))
         (princ (strcat "\n========== Marco " (itoa *LOTE:N*) " de "
                        (itoa *LOTE:TOTAL*) " =========="))
         (LOTE:zoom (cadr it))
         (setq ss (LOTE:sel-marco (cadr it) flt))
         (if ss
           (progn (setq *LOTE:CON* (1+ *LOTE:CON*)) (LOTE:color (caddr it) 3) ss)
           (progn (setq *LOTE:VAC* (1+ *LOTE:VAC*)) (LOTE:color (caddr it) 2) (ssadd))
         )
       )
       nil                                   ; no quedan marcos: fin del bucle
     )
    )
    ;; Ejecución por marco: solo la primera selección recibe el marco
    ((= *LOTE:ACTIVO* 'MARCO)
     (if *LOTE:USADO*
       nil
       (progn (setq *LOTE:USADO* T) (LOTE:sel-marco *LOTE:PTS* flt))
     )
    )
    ;; Uso normal
    (T (if flt (ssget flt) (ssget)))
  )
)

;;; --------------------------------------------------------------------------
;;; Utilidades
;;; --------------------------------------------------------------------------
(defun LOTE:reset ()
  (setq *LOTE:ACTIVO* nil *LOTE:PTS* nil *LOTE:USADO* nil *LOTE:COLA* nil)
)

(defun LOTE:capa ()
  (if (not (tblsearch "LAYER" *LOTE:CAPA*))
    (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord") (cons 2 *LOTE:CAPA*)
                   '(70 . 0) '(62 . 6) '(6 . "Continuous") '(290 . 0)))
  )
)

(defun LOTE:filtro-marcos ()
  (list '(0 . "LWPOLYLINE") (cons 8 *LOTE:CAPA*) '(-4 . "&=") '(70 . 1))
)

(defun LOTE:es-marco (e / el)
  (setq el (entget e))
  (and (= (cdr (assoc 0 el)) "LWPOLYLINE")
       (= (strcase (cdr (assoc 8 el))) (strcase *LOTE:CAPA*))
       (= 1 (logand 1 (cdr (assoc 70 el)))))
)

;;; Vértices de la polilínea en coordenadas del SCP actual
(defun LOTE:vertices (e / el z r)
  (setq el (entget e)
        z  (cond ((cdr (assoc 38 el))) (0.0)))
  (foreach it el
    (if (= (car it) 10)
      (setq r (cons (trans (list (cadr it) (caddr it) z) e 1) r))
    )
  )
  (reverse r)
)

(defun LOTE:centro (pts / n)
  (setq n (float (length pts)))
  (list (/ (apply '+ (mapcar 'car pts)) n)
        (/ (apply '+ (mapcar 'cadr pts)) n)
        (caddr (car pts)))
)

;;; Elemento de trabajo: (centro vertices ename)
(defun LOTE:item (e / pts)
  (setq pts (LOTE:vertices e))
  (list (LOTE:centro pts) pts e)
)

;;; Máximo de los vértices en el eje (0 = X, 1 = Y)
(defun LOTE:maxeje (pts eje)
  (apply 'max (mapcar '(lambda (p) (nth eje p)) pts))
)

(defun LOTE:lado-min (pts / xs ys)
  (setq xs (mapcar 'car pts) ys (mapcar 'cadr pts))
  (min (- (apply 'max xs) (apply 'min xs))
       (- (apply 'max ys) (apply 'min ys)))
)

(defun LOTE:color (e c / el)
  (setq el (entget e))
  (entmod (if (assoc 62 el)
            (subst (cons 62 c) (assoc 62 el) el)
            (append el (list (cons 62 c)))))
)

;;; Zoom al marco con 5% de margen (WP/CP solo ve lo que está en pantalla)
(defun LOTE:zoom (pts / xs ys x1 x2 y1 y2 m)
  (setq xs (mapcar 'car pts)  ys (mapcar 'cadr pts)
        x1 (apply 'min xs)    x2 (apply 'max xs)
        y1 (apply 'min ys)    y2 (apply 'max ys)
        m  (* 0.05 (max (- x2 x1) (- y2 y1))))
  (command "_.ZOOM" "_W" "_non" (list (- x1 m) (- y1 m))
                         "_non" (list (+ x2 m) (+ y2 m)))
)

;;; --------------------------------------------------------------------------
;;; Etiquetas temporales de numeración (en la capa de marcos)
;;; --------------------------------------------------------------------------
(defun LOTE:etiqueta (it n / c h)
  (setq c (trans (car it) 1 0)
        h (max 1e-3 (* 0.3 (LOTE:lado-min (cadr it)))))
  (setq *LOTE:TEMP*
    (cons (entmakex (list '(0 . "TEXT") (cons 8 *LOTE:CAPA*) '(62 . 1)
                          (cons 10 c) (cons 11 c) (cons 40 h)
                          (cons 1 (itoa n)) '(72 . 1) '(73 . 2)))
          *LOTE:TEMP*))
)

(defun LOTE:borrar-etiquetas ()
  (foreach e *LOTE:TEMP* (if (and e (entget e)) (entdel e)))
  (setq *LOTE:TEMP* nil)
)

;;; --------------------------------------------------------------------------
;;; ORDEN
;;; --------------------------------------------------------------------------
;;; Agrupa en columnas (eje 0) o filas (eje 1): un marco se une al grupo
;;; actual si su centro cae dentro del rango que ya ocupa el grupo.
;;; Devuelve los grupos en sentido ascendente del eje.
(defun LOTE:agrupar (lst eje / g gmax grupos)
  (setq lst (vl-sort lst '(lambda (a b) (< (nth eje (car a)) (nth eje (car b))))))
  (foreach it lst
    (if (and g (<= (nth eje (car it)) gmax))
      (setq g    (cons it g)
            gmax (max gmax (LOTE:maxeje (cadr it) eje)))
      (progn
        (if g (setq grupos (cons (reverse g) grupos)))
        (setq g    (list it)
              gmax (LOTE:maxeje (cadr it) eje))
      )
    )
  )
  (if g (setq grupos (cons (reverse g) grupos)))
  (reverse grupos)
)

(defun LOTE:ordenar (lst / h-asc v-asc eje1 asc1 eje2 asc2 grupos r)
  (if (= *LOTE:ORDEN* "Manual")
    lst                                        ; ya viene en orden de clic
    (progn
      (setq h-asc (= *LOTE:HORIZ* "IzqDer")
            v-asc (= *LOTE:VERT*  "AbajoArriba"))
      (if (= *LOTE:ORDEN* "Filas")
        (setq eje1 1 asc1 v-asc eje2 0 asc2 h-asc)
        (setq eje1 0 asc1 h-asc eje2 1 asc2 v-asc)
      )
      (setq grupos (LOTE:agrupar lst eje1))
      (if (not asc1) (setq grupos (reverse grupos)))
      (foreach g grupos
        (setq g (vl-sort g '(lambda (a b) (< (nth eje2 (car a)) (nth eje2 (car b))))))
        (if (not asc2) (setq g (reverse g)))
        (setq r (append r g))
      )
      r
    )
  )
)

(defun LOTE:txt-h () (if (= *LOTE:HORIZ* "IzqDer") "izq->der" "der->izq"))
(defun LOTE:txt-v () (if (= *LOTE:VERT* "ArribaAbajo") "arriba->abajo" "abajo->arriba"))

(defun LOTE:txt-orden ()
  (cond
    ((= *LOTE:ORDEN* "Manual") "Manual (orden de clic)")
    ((= *LOTE:ORDEN* "Filas")
     (strcat "Filas " (LOTE:txt-v) ", cada fila " (LOTE:txt-h)))
    (T
     (strcat "Columnas " (LOTE:txt-h) ", cada columna " (LOTE:txt-v)))
  )
)

;;; Submenú de orden
(defun LOTE:menu-orden (/ op)
  (setq op T)
  (while op
    (princ (strcat "\n  Orden actual: " (LOTE:txt-orden)))
    (initget "Columnas Filas Manual Horizontal Vertical")
    (setq op (getkword "\n  Orden [Columnas/Filas/Manual/Horizontal/Vertical] <volver>: "))
    (cond
      ((member op '("Columnas" "Filas" "Manual"))
       (setq *LOTE:ORDEN* (LOTE:cfg-poner "ORDEN" op)))
      ((= op "Horizontal")
       (setq *LOTE:HORIZ* (LOTE:cfg-poner "HORIZ"
                            (if (= *LOTE:HORIZ* "IzqDer") "DerIzq" "IzqDer"))))
      ((= op "Vertical")
       (setq *LOTE:VERT* (LOTE:cfg-poner "VERT"
                           (if (= *LOTE:VERT* "ArribaAbajo") "AbajoArriba" "ArribaAbajo"))))
    )
  )
)

;;; Lista de items desde un conjunto de selección
(defun LOTE:items-ss (ss / i r)
  (setq i 0)
  (if ss
    (repeat (sslength ss)
      (setq r (cons (LOTE:item (ssname ss i)) r) i (1+ i))
    )
  )
  r
)

(defun LOTE:ss-todos ()
  (ssget "_X" (append (LOTE:filtro-marcos) (list (cons 410 (getvar "CTAB")))))
)

;;; Vista previa: numera todos los marcos en el orden actual
(defun LOTE:vista (/ lst n)
  (setq lst (LOTE:ordenar (LOTE:items-ss (LOTE:ss-todos))) n 0)
  (if (null lst)
    (princ (strcat "\nNo hay marcos en la capa " *LOTE:CAPA* "."))
    (progn
      (foreach it lst (LOTE:etiqueta it (setq n (1+ n))))
      (princ (strcat "\n  " (itoa n) " marcos numerados en orden: " (LOTE:txt-orden)
                     "  (puede usar la rueda del mouse para revisar)"))
      (getstring "\n  ENTER para volver al menú: ")
      (LOTE:borrar-etiquetas)
    )
  )
)

;;; Orden manual: el usuario hace clic en cada marco
(defun LOTE:elegir-manual (/ s e lst n)
  (setq n 0)
  (setvar "ERRNO" 0)
  (while (or (setq s (entsel (strcat "\nClic en el marco Nº " (itoa (1+ n)) " <terminar>: ")))
             (= (getvar "ERRNO") 7))
    (cond
      ((null s) (setvar "ERRNO" 0))                     ; clic en vacío: seguir
      ((not (LOTE:es-marco (setq e (car s))))
       (princ (strcat "\nNo es un marco cerrado de la capa " *LOTE:CAPA* ".")))
      ((vl-some '(lambda (x) (eq (caddr x) e)) lst)
       (princ "\nEse marco ya fue elegido."))
      (T
       (setq n   (1+ n)
             lst (cons (LOTE:item e) lst))
       (LOTE:etiqueta (car lst) n))
    )
  )
  (LOTE:borrar-etiquetas)
  (reverse lst)
)

;;; --------------------------------------------------------------------------
;;; MARCOS: dibuja recuadros en la capa de marcos
;;; --------------------------------------------------------------------------
(defun c:MARCOS (/ p1 p2 a b c d n)
  (LOTE:capa)
  (setq n 0)
  (while (setq p1 (getpoint "\nPrimera esquina del marco <terminar>: "))
    (if (setq p2 (getcorner p1 "\nEsquina opuesta: "))
      (progn
        (setq a (trans p1 1 0)
              b (trans (list (car p2) (cadr p1) (caddr p1)) 1 0)
              c (trans p2 1 0)
              d (trans (list (car p1) (cadr p2) (caddr p1)) 1 0))
        (entmakex
          (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 *LOTE:CAPA*)
                '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1) (cons 38 (caddr a))
                (list 10 (car a) (cadr a)) (list 10 (car b) (cadr b))
                (list 10 (car c) (cadr c)) (list 10 (car d) (cadr d))))
        (setq n (1+ n))
      )
    )
  )
  (princ (strcat "\nMarcos creados: " (itoa n)))
  (princ)
)

;;; --------------------------------------------------------------------------
;;; LOTE
;;; --------------------------------------------------------------------------
(defun c:LOTE (/ *error* doc nom fn op k ss lst e pts vc vs ce
                 res msg i nok nnada nerr cancelado total)

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (LOTE:reset)
    (LOTE:borrar-etiquetas)
    (if vc (command-s "_.ZOOM" "_C" vc vs))
    (if ce (setvar "CMDECHO" ce))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (LOTE:reset)
  (LOTE:borrar-etiquetas)
  (LOTE:cfg-cargar)                 ; toma lo último guardado en el registro

  ;; 1. Comando a ejecutar
  (setq nom (getstring (strcat "\nComando a ejecutar con los marcos"
                               (if *LOTE:CMD* (strcat " <" *LOTE:CMD* ">") "")
                               ": ")))
  (if (= nom "") (setq nom *LOTE:CMD*))
  (if (null nom) (progn (princ "\nNo se indicó comando.") (exit)))
  (setq nom (strcase nom))
  (if (wcmatch nom "C:*") (setq nom (substr nom 3)))
  (setq fn (read (strcat "C:" nom)))
  (if (not (member (type (eval fn)) '(SUBR USUBR EXRXSUBR)))
    (progn (princ (strcat "\nEl comando " nom " no está cargado (APPLOAD primero).")) (exit))
  )
  (setq *LOTE:CMD* (LOTE:cfg-poner "CMD" nom))

  ;; 2. Menú de opciones y elección de marcos
  (setq op T)
  (while op
    (princ (strcat "\n[" nom "]  Modo: " *LOTE:MODO*
                   "  |  Orden: " (LOTE:txt-orden)
                   "  |  Ejecución: " (if (= *LOTE:EJEC* "Unica") "única" "por marco")))
    (if (= *LOTE:ORDEN* "Manual")
      (progn
        (initget "Modo Orden Ejecucion Elegir")
        (setq op (getkword "\nMarcos [Modo/Orden/Ejecucion/Elegir] <Elegir>: "))
        (if (null op) (setq op "Elegir")))
      (progn
        (initget "Modo Orden Ejecucion Vista Seleccionar Todos")
        (setq op (getkword (strcat "\nMarcos [Modo/Orden/Ejecucion/Vista/Seleccionar/Todos] <"
                                   *LOTE:SEL* ">: ")))
        (if (null op) (setq op *LOTE:SEL*)))
    )
    (cond
      ((= op "Modo")
       (initget "Dentro Cruce")
       (if (setq k (getkword (strcat "\nObjetos a tomar de cada marco [Dentro/Cruce] <"
                                     *LOTE:MODO* ">: ")))
         (setq *LOTE:MODO* (LOTE:cfg-poner "MODO" k))))
      ((= op "Orden") (LOTE:menu-orden))
      ((= op "Ejecucion")
       (initget "PorMarco Unica")
       (if (setq k (getkword (strcat "\nEjecutar el comando [PorMarco/Unica] <"
                                     *LOTE:EJEC* ">: ")))
         (setq *LOTE:EJEC* (LOTE:cfg-poner "EJEC" k))))
      ((= op "Vista") (LOTE:vista))
      ((= op "Elegir")
       (setq lst (LOTE:elegir-manual) op nil))
      ((= op "Seleccionar")
       (setq *LOTE:SEL* (LOTE:cfg-poner "SEL" "Seleccionar"))
       (princ (strcat "\nSeleccione marcos (capa " *LOTE:CAPA* "): "))
       (setq lst (LOTE:ordenar (LOTE:items-ss (ssget (LOTE:filtro-marcos))))
             op  nil))
      (T
       (setq *LOTE:SEL* (LOTE:cfg-poner "SEL" "Todos"))
       (setq lst (LOTE:ordenar (LOTE:items-ss (LOTE:ss-todos)))
             op  nil))
    )
  )
  (if (null lst)
    (progn (princ (strcat "\nNo se eligieron marcos cerrados de la capa " *LOTE:CAPA* ".")) (exit))
  )
  (setq total (length lst))
  (foreach it lst (LOTE:color (caddr it) 256))   ; reinicia color a PorCapa

  ;; 3. Ejecución
  (setq ce (getvar "CMDECHO")
        vc (getvar "VIEWCTR")
        vs (getvar "VIEWSIZE"))
  (setvar "CMDECHO" 0)
  (command "_.UNDO" "_M")

  (if (= *LOTE:EJEC* "Unica")
    ;; ---- 3a. Una sola ejecución; el bucle del comando consume los marcos
    (progn
      (setq *LOTE:ACTIVO* 'UNICA
            *LOTE:COLA*   lst
            *LOTE:N*      0
            *LOTE:TOTAL*  total
            *LOTE:CON*    0
            *LOTE:VAC*    0
            res (vl-catch-all-apply fn nil))
      (setq k (length *LOTE:COLA*))          ; marcos no consumidos
      (LOTE:reset)
      (if (vl-catch-all-error-p res)
        (progn
          (setq msg (vl-catch-all-error-message res))
          (vla-EndUndoMark doc)
          (if (not (wcmatch (strcase msg) "*CANCEL*,*BREAK*,*EXIT*,*QUIT*"))
            (princ (strcat "\nError en " nom ": " msg)))
        )
      )
      (command "_.ZOOM" "_C" vc vs)
      (setvar "CMDECHO" ce)
      (setq vc nil ce nil)
      (princ (strcat "\n---- LOTE " nom " (ejecución única) ----"
                     "\n  Marcos con objetos: " (itoa *LOTE:CON*)
                     "   Vacíos: " (itoa *LOTE:VAC*)
                     "   No procesados: " (itoa k)
                     "   (de " (itoa total) ")"
                     "\n  Para deshacer todo el lote: UNDO -> Atrás"))
    )

    ;; ---- 3b. Una ejecución por marco
    (progn
      (setq i 0 nok 0 nnada 0 nerr 0)
      (while (and lst (not cancelado))
        (setq i   (1+ i)
              pts (cadr (car lst))
              e   (caddr (car lst))
              lst (cdr lst))
        (princ (strcat "\n========== " nom ": marco " (itoa i) " de " (itoa total) " =========="))
        (LOTE:zoom pts)
        (setq *LOTE:ACTIVO* 'MARCO *LOTE:PTS* pts *LOTE:USADO* nil
              res (vl-catch-all-apply fn nil))
        (LOTE:reset)
        (cond
          ((not (vl-catch-all-error-p res))
           (setq nok (1+ nok))
           (LOTE:color e 3))
          ((wcmatch (strcase (setq msg (vl-catch-all-error-message res))) "*CANCEL*,*BREAK*")
           (setq cancelado T)
           (vla-EndUndoMark doc))
          ((wcmatch (strcase msg) "*EXIT*,*QUIT*")
           (setq nnada (1+ nnada))
           (vla-EndUndoMark doc)
           (LOTE:color e 2))
          (T
           (setq nerr (1+ nerr))
           (princ (strcat "\n  Error en marco " (itoa i) ": " msg))
           (vla-EndUndoMark doc)
           (LOTE:color e 1))
        )
      )
      (command "_.ZOOM" "_C" vc vs)
      (setvar "CMDECHO" ce)
      (setq vc nil ce nil)
      (princ (strcat "\n---- LOTE " nom (if cancelado " CANCELADO" "") " ----"
                     "\n  Ejecutados: " (itoa nok)
                     "   Sin resultado: " (itoa nnada)
                     "   Con error: " (itoa nerr)
                     "   (de " (itoa total) " marcos)"
                     "\n  Para deshacer todo el lote: UNDO -> Atrás"))
    )
  )
  (princ)
)

(princ (strcat "\nLoteRegiones v1.2 cargado. MARCOS (dibujar recuadros), LOTE (ejecutar)."
               "  Orden: " (LOTE:txt-orden)))
(princ)
