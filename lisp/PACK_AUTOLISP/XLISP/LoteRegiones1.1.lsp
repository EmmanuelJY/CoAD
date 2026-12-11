;;; ==========================================================================
;;; LoteRegiones.lsp  v1.1
;;; Ejecuta cualquier comando LISP de selección por ventana sobre una serie
;;; de MARCOS (recuadros o polígonos cerrados) dibujados en el plano.
;;;
;;; COMANDOS
;;;   MARCOS  Dibuja recuadros (2 esquinas) en la capa LOTE_MARCOS
;;;           (capa no imprimible). También sirve cualquier polilínea
;;;           CERRADA de lados rectos que dibuje usted en esa capa.
;;;   LOTE    Pide el comando (ej. HTN, TRSP, EXPLI) y los marcos.
;;;           Opciones:
;;;             Modo      Dentro (_WP, totalmente dentro) | Cruce (_CP)
;;;             Orden     X = izquierda->derecha | Y = arriba->abajo
;;;             Ejecucion
;;;               PorMarco  El comando se ejecuta UNA VEZ POR MARCO.
;;;                         Para comandos de una sola selección
;;;                         (HTN, TRSP, GUIALADOS...).
;;;               Unica     El comando se ejecuta UNA SOLA VEZ y cada
;;;                         selección que pide su bucle recibe el
;;;                         siguiente marco; al acabar los marcos recibe
;;;                         nil y el bucle termina. Para comandos con
;;;                         bucle de selección (EXPLI, CPL...): las
;;;                         preguntas iniciales se hacen una sola vez.
;;;                         Un marco vacío entrega una selección vacía
;;;                         (no nil), para no cortar el bucle.
;;;           Colores al terminar:
;;;             verde    = ejecutado / marco con objetos
;;;             amarillo = sin resultado (exit) / marco vacío
;;;             rojo     = error (el mensaje se muestra en la línea)
;;;           ESC cancela el lote. Para deshacer TODO: UNDO -> Atrás.
;;;
;;; PREPARAR UN LISP (cambio mínimo, 2 pasos)
;;;   1. Al inicio del archivo, fuera de cualquier defun:
;;;        (if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))
;;;   2. Reemplazar la selección interactiva:
;;;        (ssget filtro)  ->  (LOTE:ssget filtro)
;;;        (ssget)         ->  (LOTE:ssget nil)
;;; ==========================================================================

(vl-load-com)

(setq *LOTE:CAPA*   "LOTE_MARCOS"
      *LOTE:ACTIVO* nil      ; nil | MARCO | UNICA
      *LOTE:PTS*    nil      ; puntos del marco actual (modo MARCO)
      *LOTE:USADO*  nil
      *LOTE:COLA*   nil      ; marcos pendientes (modo UNICA)
      *LOTE:N*      0
      *LOTE:TOTAL*  0
      *LOTE:CON*    0        ; marcos con objetos (modo UNICA)
      *LOTE:VAC*    0)       ; marcos vacíos     (modo UNICA)
(if (not *LOTE:MODO*)  (setq *LOTE:MODO*  "Dentro"))
(if (not *LOTE:ORDEN*) (setq *LOTE:ORDEN* "X"))
(if (not *LOTE:EJEC*)  (setq *LOTE:EJEC*  "PorMarco"))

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
        (/ (apply '+ (mapcar 'cadr pts)) n))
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

(defun LOTE:ordenar (lst)
  (vl-sort lst
    (if (= *LOTE:ORDEN* "Y")
      '(lambda (a b)
         (if (equal (cadr (car a)) (cadr (car b)) 1e-6)
           (< (car (car a)) (car (car b)))
           (> (cadr (car a)) (cadr (car b)))))
      '(lambda (a b)
         (if (equal (car (car a)) (car (car b)) 1e-6)
           (> (cadr (car a)) (cadr (car b)))
           (< (car (car a)) (car (car b)))))
    )
  )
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
(defun c:LOTE (/ *error* doc nom fn op k flt ss i e pts lst vc vs ce
                 res msg nok nnada nerr cancelado total)

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (LOTE:reset)
    (if vc (command-s "_.ZOOM" "_C" vc vs))
    (if ce (setvar "CMDECHO" ce))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (LOTE:reset)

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
  (setq *LOTE:CMD* nom)

  ;; 2. Opciones y selección de marcos
  (setq flt (list '(0 . "LWPOLYLINE") (cons 8 *LOTE:CAPA*) '(-4 . "&=") '(70 . 1))
        op  T)
  (while op
    (princ (strcat "\n[" nom "]  Modo: " *LOTE:MODO*
                   "  |  Orden: " (if (= *LOTE:ORDEN* "Y") "arriba->abajo" "izq->der")
                   "  |  Ejecución: " (if (= *LOTE:EJEC* "Unica") "única" "por marco")))
    (initget "Modo Orden Ejecucion Seleccionar Todos")
    (setq op (getkword "\nMarcos [Modo/Orden/Ejecucion/Seleccionar/Todos] <Todos>: "))
    (cond
      ((= op "Modo")
       (initget "Dentro Cruce")
       (setq k (getkword "\nObjetos a tomar de cada marco [Dentro/Cruce] <Dentro>: ")
             *LOTE:MODO* (if k k "Dentro")))
      ((= op "Orden")
       (initget "X Y")
       (setq k (getkword "\nOrden: X = izq->der, Y = arriba->abajo [X/Y] <X>: ")
             *LOTE:ORDEN* (if k k "X")))
      ((= op "Ejecucion")
       (initget "PorMarco Unica")
       (setq k (getkword "\nEjecutar el comando [PorMarco/Unica] <PorMarco>: ")
             *LOTE:EJEC* (if k k "PorMarco")))
      ((= op "Seleccionar")
       (princ (strcat "\nSeleccione marcos (capa " *LOTE:CAPA* "): "))
       (setq ss (ssget flt) op nil))
      (T
       (setq ss (ssget "_X" (append flt (list (cons 410 (getvar "CTAB")))))
             op nil))
    )
  )
  (if (null ss)
    (progn (princ (strcat "\nNo hay marcos cerrados en la capa " *LOTE:CAPA* ".")) (exit))
  )

  ;; 3. Lista ordenada (centro vertices ename)
  (setq i 0)
  (repeat (sslength ss)
    (setq e   (ssname ss i)
          pts (LOTE:vertices e)
          lst (cons (list (LOTE:centro pts) pts e) lst)
          i   (1+ i))
    (LOTE:color e 256)                         ; reinicia color a PorCapa
  )
  (setq lst (LOTE:ordenar lst) total (length lst))

  ;; 4. Ejecución
  (setq ce (getvar "CMDECHO")
        vc (getvar "VIEWCTR")
        vs (getvar "VIEWSIZE"))
  (setvar "CMDECHO" 0)
  (command "_.UNDO" "_M")

  (if (= *LOTE:EJEC* "Unica")
    ;; ---- 4a. Una sola ejecución; el bucle del comando consume los marcos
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

    ;; ---- 4b. Una ejecución por marco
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

(princ "\nLoteRegiones v1.1 cargado. Comandos: MARCOS (dibujar recuadros), LOTE (ejecutar con marcos).")
(princ)
