;;; ==========================================================================
;;; LoteRegiones.lsp  v1.0
;;; Ejecuta cualquier comando LISP de selección por ventana sobre una serie
;;; de MARCOS (recuadros o polígonos cerrados) dibujados en el plano.
;;; Cada marco equivale a "una selección" = una ejecución del comando.
;;;
;;; COMANDOS
;;;   MARCOS  Dibuja recuadros (2 esquinas) en la capa LOTE_MARCOS
;;;           (capa no imprimible). También sirve cualquier polilínea
;;;           CERRADA de lados rectos que dibuje usted en esa capa.
;;;   LOTE    Pide el nombre del comando (ej. HTN), los marcos, y ejecuta
;;;           el comando una vez por marco, usando como selección lo que
;;;           cae dentro de cada marco (con el mismo filtro del comando).
;;;           Al terminar colorea cada marco:
;;;              verde    = ejecutado
;;;              amarillo = el comando terminó sin hacer nada (exit)
;;;              rojo     = error (el mensaje se muestra en la línea)
;;;           ESC en cualquier momento cancela el lote completo.
;;;           Para deshacer TODO el lote:  UNDO -> Atrás (Back).
;;;
;;; PREPARAR UN LISP PARA TRABAJAR EN LOTE (cambio mínimo, 2 pasos)
;;;   1. Al inicio del archivo agregue esta línea (fallback, para que el
;;;      LISP siga funcionando aunque LoteRegiones no esté cargado):
;;;        (if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))
;;;   2. Reemplace la selección interactiva
;;;        (ssget filtro)        ->  (LOTE:ssget filtro)
;;;        (ssget)               ->  (LOTE:ssget nil)
;;;   Uso normal (sin LOTE): pide la selección como siempre.
;;;   Dentro de LOTE: devuelve lo que hay en el marco actual; si el comando
;;;   pide una segunda selección (bucles tipo CPL) devuelve nil y el bucle
;;;   termina solo.
;;; ==========================================================================

(vl-load-com)

(setq *LOTE:CAPA*  "LOTE_MARCOS"
      *LOTE:PTS*   nil
      *LOTE:USADO* nil)
(if (not *LOTE:MODO*)  (setq *LOTE:MODO*  "Dentro")) ; Dentro = _WP | Cruce = _CP
(if (not *LOTE:ORDEN*) (setq *LOTE:ORDEN* "X"))      ; X = izq->der | Y = arriba->abajo

;;; --------------------------------------------------------------------------
;;; Sustituto de ssget que usan los LISP preparados
;;; --------------------------------------------------------------------------
(defun LOTE:ssget (flt)
  (cond
    ((null *LOTE:PTS*) (if flt (ssget flt) (ssget)))   ; uso normal
    (*LOTE:USADO* nil)                                  ; 2da selección en lote
    (T
     (setq *LOTE:USADO* T)
     (ssget (if (= *LOTE:MODO* "Cruce") "_CP" "_WP")
            *LOTE:PTS*
            (append '((-4 . "<AND"))
                    flt
                    (list '(-4 . "<NOT") (cons 8 *LOTE:CAPA*) '(-4 . "NOT>"))
                    '((-4 . "AND>")))))
  )
)

;;; --------------------------------------------------------------------------
;;; Utilidades
;;; --------------------------------------------------------------------------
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
;;; LOTE: ejecuta un comando sobre cada marco
;;; --------------------------------------------------------------------------
(defun c:LOTE (/ *error* doc nom fn op k flt ss i e pts lst vc vs ce
                 res msg nok nnada nerr cancelado total)

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (setq *LOTE:PTS* nil *LOTE:USADO* nil)
    (if vc (command-s "_.ZOOM" "_C" vc vs))
    (if ce (setvar "CMDECHO" ce))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  ;; 1. Comando a ejecutar
  (setq nom (getstring (strcat "\nComando a ejecutar en cada marco"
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
                   (if (= *LOTE:MODO* "Cruce") " (captura)" " (totalmente dentro)")
                   "  |  Orden: "
                   (if (= *LOTE:ORDEN* "Y") "arriba->abajo" "izquierda->derecha")))
    (initget "Modo Orden Seleccionar Todos")
    (setq op (getkword "\nMarcos [Modo/Orden/Seleccionar/Todos] <Todos>: "))
    (cond
      ((= op "Modo")
       (initget "Dentro Cruce")
       (setq k (getkword "\nObjetos a tomar de cada marco [Dentro/Cruce] <Dentro>: ")
             *LOTE:MODO* (if k k "Dentro")))
      ((= op "Orden")
       (initget "X Y")
       (setq k (getkword "\nOrden de ejecución: X = izq->der, Y = arriba->abajo [X/Y] <X>: ")
             *LOTE:ORDEN* (if k k "X")))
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
  (setq i 0 nok 0 nnada 0 nerr 0)

  (while (and lst (not cancelado))
    (setq i   (1+ i)
          pts (cadr (car lst))
          e   (caddr (car lst))
          lst (cdr lst))
    (princ (strcat "\n========== " nom ": marco " (itoa i) " de " (itoa total) " =========="))
    (LOTE:zoom pts)
    (setq *LOTE:PTS* pts *LOTE:USADO* nil
          res (vl-catch-all-apply fn nil)
          *LOTE:PTS* nil)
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

  ;; 5. Cierre
  (command "_.ZOOM" "_C" vc vs)
  (setvar "CMDECHO" ce)
  (setq vc nil ce nil)
  (princ (strcat "\n---- LOTE " nom (if cancelado " CANCELADO" "") " ----"
                 "\n  Ejecutados: " (itoa nok)
                 "   Sin resultado: " (itoa nnada)
                 "   Con error: " (itoa nerr)
                 "   (de " (itoa total) " marcos)"
                 "\n  Para deshacer todo el lote: UNDO -> Atrás"))
  (princ)
)

(princ "\nLoteRegiones v1.0 cargado. Comandos: MARCOS (dibujar recuadros), LOTE (ejecutar por marco).")
(princ)
