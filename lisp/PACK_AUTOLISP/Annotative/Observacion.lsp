;;; ===========================================================================
;;;  Observacion.lsp  (v1)
;;;  Comandos: OBSNUEVA  OBSVINCULAR  OBSIR  OBSESTADO  OBSLISTA
;;;
;;;  Crea y gestiona un bloque con atributos para senalar el HALLAZGO de una
;;;  observacion y vincularlo a un objeto del dibujo.
;;;
;;;      .--------------------------------------.
;;;     |  OBS-001                     ABIERTA   |   <- Codigo  /  Estado
;;;     |  Nombre de la observacion              |   <- Nombre
;;;      '--------------------------------------'
;;;
;;;  Atributos (en orden de lectura):
;;;    VISIBLES   1. CODIGO       automatico y correlativo (OBS-001, OBS-002...)
;;;               2. ESTADO       Abierta / En proceso / Cerrada
;;;               3. NOMBRE       titulo corto de la observacion
;;;    OCULTOS    4. REFERENCIA   por defecto: tipo y handle del objeto vinculado
;;;               5. FECHA        fecha y hora, automatica al crear
;;;               6. DESCRIPCION  texto largo
;;;    (los ocultos se ven en Propiedades, con doble clic o con OBSLISTA)
;;;
;;;  Apariencia: rectangulo de esquinas redondeadas dibujado en capa 0 y color
;;;  PorCapa, asi el contorno toma el color de la capa donde esta el bloque.
;;;  El ESTADO decide la capa, y por tanto el color:
;;;      OBS-ABIERTA (rojo)   OBS-PROCESO (amarillo)   OBS-CERRADA (verde)
;;;
;;;  Vinculo: el handle del objeto observado se guarda en el bloque (XDATA),
;;;  por lo que se conserva al guardar, mover o copiar dentro del dibujo.
;;;
;;;  Comandos:
;;;    OBSNUEVA     crea una observacion (opcionalmente vinculada a un objeto)
;;;    OBSVINCULAR  vincula (o cambia el vinculo de) una observacion existente
;;;    OBSIR        hace zoom al objeto vinculado y lo deja seleccionado
;;;    OBSESTADO    cambia el estado (y el color) de una o varias observaciones
;;;    OBSLISTA     lista todas las observaciones del dibujo
;;;
;;;  Nota: los textos del programa van sin tildes para evitar problemas de
;;;  codificacion al cargar el archivo; en los valores puede escribirlas.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuracion --------------------------------------------------------
(setq *OBS-BLOQUE*  "OBS_HALLAZGO")  ; nombre del bloque
(setq *OBS-ESCALA*  1.0)             ; escala de insercion (el bloque mide 40 x 12)
(setq *OBS-PREFIJO* "OBS")           ; prefijo del codigo: OBS-001
(setq *OBS-APP*     "OBS_VINCULO")   ; aplicacion XDATA del vinculo
;; Estados: (opcion  texto-del-atributo  capa  color)
(setq *OBS-ESTADOS*
  '(("Abierta" "ABIERTA"    "OBS-ABIERTA" 1)
    ("Proceso" "EN PROCESO" "OBS-PROCESO" 2)
    ("Cerrada" "CERRADA"    "OBS-CERRADA" 3)))

;; Geometria del bloque (unidades de dibujo, antes de aplicar la escala)
(setq *OBS-W* 40.0  *OBS-H* 12.0  *OBS-R* 2.0  *OBS-M* 2.5)

;; ---- Utilidades -----------------------------------------------------------

(defun _obs-capa (nom col)
  (if (not (tblsearch "LAYER" nom))
    (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord") (cons 2 nom)
                   '(70 . 0) (cons 62 col) '(6 . "Continuous"))))
)

;; Definicion de atributo. der = T -> justificado a la derecha
(defun _obs-attdef (tag msg def pt alt oculto col der)
  (entmake
    (append
      (list '(0 . "ATTDEF") '(8 . "0") (cons 62 col)
            (cons 10 pt) (cons 40 alt) (cons 1 def)
            (cons 3 msg) (cons 2 tag) (cons 70 (if oculto 1 0)))
      (if der (list '(72 . 2) (cons 11 pt) '(74 . 0)))))
)

;; Crea la definicion del bloque si aun no existe
(defun _obs-definir ( / w h r m b)
  (if (not (tblsearch "BLOCK" *OBS-BLOQUE*))
    (progn
      (setq w *OBS-W* h *OBS-H* r *OBS-R* m *OBS-M*
            b 0.414213562373095)                 ; bulge de un arco de 90 grados
      (entmake (list '(0 . "BLOCK") (cons 2 *OBS-BLOQUE*) '(70 . 2) '(10 0.0 0.0 0.0)))
      ;; Rectangulo de esquinas redondeadas (capa 0, color PorCapa)
      (entmake
        (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(8 . "0") '(62 . 256)
              '(100 . "AcDbPolyline") '(90 . 8) '(70 . 1)
              (list 10 r 0.0)       '(42 . 0.0)  (list 10 (- w r) 0.0) (cons 42 b)
              (list 10 w r)         '(42 . 0.0)  (list 10 w (- h r))   (cons 42 b)
              (list 10 (- w r) h)   '(42 . 0.0)  (list 10 r h)         (cons 42 b)
              (list 10 0.0 (- h r)) '(42 . 0.0)  (list 10 0.0 r)       (cons 42 b)))
      ;; Visibles (maximo 3)
      (_obs-attdef "CODIGO" "Codigo" (strcat *OBS-PREFIJO* "-000")
                   (list m 7.3 0.0) 2.5 nil 7 nil)
      (_obs-attdef "ESTADO" "Estado" "ABIERTA"
                   (list (- w m) 7.6 0.0) 1.8 nil 256 T)
      (_obs-attdef "NOMBRE" "Nombre" ""
                   (list m 2.6 0.0) 2.0 nil 7 nil)
      ;; Ocultos
      (_obs-attdef "REFERENCIA"  "Referencia"   "" (list m -2.5 0.0) 1.5 T 7 nil)
      (_obs-attdef "FECHA"       "Fecha y hora" "" (list m -5.0 0.0) 1.5 T 7 nil)
      (_obs-attdef "DESCRIPCION" "Descripcion"  "" (list m -7.5 0.0) 1.5 T 7 nil)
      (entmake '((0 . "ENDBLK")))))
)

(defun _obs-getatt (obj tag / r)
  (foreach a (vlax-invoke obj 'GetAttributes)
    (if (= (strcase (vla-get-TagString a)) tag)
      (setq r (vla-get-TextString a))))
  r
)

(defun _obs-setatt (obj tag val)
  (foreach a (vlax-invoke obj 'GetAttributes)
    (if (= (strcase (vla-get-TagString a)) tag)
      (vla-put-TextString a val)))
)

;; Comprime el texto del atributo si no cabe en el ancho disponible
(defun _obs-ajustar (obj tag ancho / mn mx w)
  (foreach a (vlax-invoke obj 'GetAttributes)
    (if (= (strcase (vla-get-TagString a)) tag)
      (progn
        (vla-put-ScaleFactor a 1.0)
        (if (not (vl-catch-all-error-p
                   (vl-catch-all-apply 'vla-GetBoundingBox (list a 'mn 'mx))))
          (progn
            (setq w (- (car (vlax-safearray->list mx))
                       (car (vlax-safearray->list mn))))
            (if (> w ancho)
              (vla-put-ScaleFactor a (max 0.5 (/ ancho w)))))))))
)

(defun _obs-ajustar-todo (obj / esc)
  (setq esc (abs (vla-get-XScaleFactor obj)))
  (_obs-ajustar obj "CODIGO" (* esc 21.0))
  (_obs-ajustar obj "ESTADO" (* esc 12.0))
  (_obs-ajustar obj "NOMBRE" (* esc (- *OBS-W* (* 2.0 *OBS-M*))))
)

(defun _obs-fecha ()
  (menucmd "M=$(edtime,$(getvar,date),DD/MO/YYYY HH:MM)")
)

(defun _obs-todas ()
  (ssget "_X" (list '(0 . "INSERT") (cons 2 *OBS-BLOQUE*)))
)

;; Siguiente codigo correlativo segun las observaciones ya existentes
(defun _obs-sig-codigo ( / ss i c n mx pre)
  (setq mx 0 pre (strcat *OBS-PREFIJO* "-"))
  (if (setq ss (_obs-todas))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq c (_obs-getatt (vlax-ename->vla-object (ssname ss i)) "CODIGO"))
        (if (and c (wcmatch (strcase c) (strcat (strcase pre) "#*")))
          (setq mx (max mx (atoi (substr c (1+ (strlen pre)))))))
        (setq i (1+ i)))))
  (setq n (itoa (1+ mx)))
  (while (< (strlen n) 3) (setq n (strcat "0" n)))
  (strcat pre n)
)

(defun _obs-pedir-estado (def / k)
  (initget "Abierta Proceso Cerrada")
  (setq k (getkword (strcat "\nEstado [Abierta/Proceso/Cerrada] <" def ">: ")))
  (if k k def)
)

;; Aplica el estado: atributo + capa (la capa da el color del contorno)
(defun _obs-aplicar-estado (obj clave / d)
  (setq d (assoc clave *OBS-ESTADOS*))
  (_obs-capa (caddr d) (cadddr d))
  (vla-put-Layer obj (caddr d))
  (_obs-setatt obj "ESTADO" (cadr d))
)

(defun _obs-es-obs (e / ed)
  (and e
       (setq ed (entget e))
       (= (cdr (assoc 0 ed)) "INSERT")
       (= (strcase (cdr (assoc 2 ed))) (strcase *OBS-BLOQUE*)))
)

(defun _obs-pedir-obs (msg / e)
  (setq e (car (entsel msg)))
  (cond ((null e) nil)
        ((_obs-es-obs e) e)
        (T (princ "\nEl objeto no es un bloque de observacion.") nil))
)

;; Texto de referencia automatico: "LWPOLYLINE #2F3"
(defun _obs-ref-auto (e / ed)
  (setq ed (entget e))
  (strcat (cdr (assoc 0 ed)) " #" (cdr (assoc 5 ed)))
)

;; Guarda en el bloque el handle del objeto observado
(defun _obs-vincular (blk obj)
  (regapp *OBS-APP*)
  (entmod (append (entget blk)
                  (list (list -3 (list *OBS-APP*
                                       (cons 1005 (cdr (assoc 5 (entget obj)))))))))
)

;; Devuelve el objeto vinculado (o nil si no hay o fue borrado)
(defun _obs-vinculado (blk / xd h e)
  (if (and (setq xd (cdr (assoc -3 (entget blk (list *OBS-APP*)))))
           (setq h (cdr (assoc 1005 (cdar xd))))
           (setq e (handent h))
           (entget e))
    e)
)

(defun _obs-error (doc msg)
  (if doc (vla-EndUndoMark doc))
  (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
    (princ (strcat "\nError: " msg)))
  (princ)
)

;; ---- OBSNUEVA -------------------------------------------------------------
(defun c:OBSNUEVA ( / *error* doc obj pt nom des ref refdef est esp blk cod)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (setq obj (car (entsel "\nSeleccione el objeto observado <Enter para omitir>: ")))
  (if (_obs-es-obs obj) (setq obj nil))

  (if (setq pt (getpoint "\nPunto de insercion del bloque (esquina inferior izquierda): "))
    (progn
      (setq nom    (getstring T "\nNombre: ")
            des    (getstring T "\nDescripcion: ")
            refdef (if obj (_obs-ref-auto obj) "")
            ref    (getstring T (strcat "\nReferencia"
                                        (if obj (strcat " <" refdef ">") "")
                                        ": ")))
      (if (= ref "") (setq ref refdef))
      (setq est (_obs-pedir-estado "Abierta"))

      (vla-StartUndoMark doc)
      (_obs-definir)
      (setq cod (_obs-sig-codigo)
            esp (if (= 1 (getvar "CVPORT"))
                  (vla-get-PaperSpace doc)
                  (vla-get-ModelSpace doc))
            blk (vla-InsertBlock esp (vlax-3d-point (trans pt 1 0)) *OBS-BLOQUE*
                                 *OBS-ESCALA* *OBS-ESCALA* *OBS-ESCALA* 0.0))
      (_obs-setatt blk "CODIGO" cod)
      (_obs-setatt blk "NOMBRE" nom)
      (_obs-setatt blk "DESCRIPCION" des)
      (_obs-setatt blk "REFERENCIA" ref)
      (_obs-setatt blk "FECHA" (_obs-fecha))
      (_obs-aplicar-estado blk est)
      (_obs-ajustar-todo blk)
      (if obj (_obs-vincular (vlax-vla-object->ename blk) obj))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- " cod " creada"
                     (if obj (strcat "  |  vinculada a " (_obs-ref-auto obj))
                             "  |  sin vinculo (use OBSVINCULAR)")
                     " ---"))
    )
  )
  (princ)
)

;; ---- OBSVINCULAR ----------------------------------------------------------
(defun c:OBSVINCULAR ( / *error* doc blk obj o ref)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (if (and (setq blk (_obs-pedir-obs "\nSeleccione la observacion: "))
           (setq obj (car (entsel "\nSeleccione el objeto a vincular: "))))
    (if (_obs-es-obs obj)
      (princ "\nNo se puede vincular a otro bloque de observacion.")
      (progn
        (vla-StartUndoMark doc)
        (_obs-vincular blk obj)
        ;; Actualiza la referencia solo si estaba vacia o era automatica
        (setq o   (vlax-ename->vla-object blk)
              ref (_obs-getatt o "REFERENCIA"))
        (if (or (null ref) (= ref "") (wcmatch ref "* `#*"))
          (_obs-setatt o "REFERENCIA" (_obs-ref-auto obj)))
        (vla-EndUndoMark doc)
        (princ (strcat "\n--- " (_obs-getatt o "CODIGO")
                       " vinculada a " (_obs-ref-auto obj) " ---")))))
  (princ)
)

;; ---- OBSIR ----------------------------------------------------------------
(defun c:OBSIR ( / *error* blk obj o)

  (defun *error* (msg) (_obs-error nil msg))

  (if (setq blk (_obs-pedir-obs "\nSeleccione la observacion: "))
    (progn
      (setq o (vlax-ename->vla-object blk))
      (princ (strcat "\n" (_obs-getatt o "CODIGO") " [" (_obs-getatt o "ESTADO") "] "
                     (_obs-getatt o "NOMBRE")
                     "\n  Referencia  : " (_obs-getatt o "REFERENCIA")
                     "\n  Fecha y hora: " (_obs-getatt o "FECHA")
                     "\n  Descripcion : " (_obs-getatt o "DESCRIPCION")))
      (if (setq obj (_obs-vinculado blk))
        (progn
          (command "_.ZOOM" "_O" obj "")
          (sssetfirst nil (ssadd obj)))
        (princ "\nSin objeto vinculado (o fue borrado). Use OBSVINCULAR."))))
  (princ)
)

;; ---- OBSESTADO ------------------------------------------------------------
(defun c:OBSESTADO ( / *error* doc ss est i o)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (princ "\nSeleccione las observaciones: ")
  (if (setq ss (ssget (list '(0 . "INSERT") (cons 2 *OBS-BLOQUE*))))
    (progn
      (setq est (_obs-pedir-estado "Cerrada"))
      (vla-StartUndoMark doc)
      (setq i 0)
      (repeat (sslength ss)
        (setq o (vlax-ename->vla-object (ssname ss i)))
        (_obs-aplicar-estado o est)
        (_obs-ajustar-todo o)
        (setq i (1+ i)))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- Observaciones actualizadas: " (itoa (sslength ss))
                     "  |  Estado: " (cadr (assoc est *OBS-ESTADOS*)) " ---")))
    (princ "\nNo se selecciono ninguna observacion."))
  (princ)
)

;; ---- OBSLISTA -------------------------------------------------------------
(defun c:OBSLISTA ( / ss i o lst)
  (if (setq ss (_obs-todas))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq o   (vlax-ename->vla-object (ssname ss i))
              lst (cons (list (_obs-getatt o "CODIGO") (_obs-getatt o "ESTADO")
                              (_obs-getatt o "NOMBRE") (_obs-getatt o "REFERENCIA")
                              (_obs-getatt o "FECHA")  (_obs-getatt o "DESCRIPCION")
                              (if (_obs-vinculado (ssname ss i)) "si" "NO"))
                        lst)
              i   (1+ i)))
      (setq lst (vl-sort lst '(lambda (a b) (< (car a) (car b)))))
      (textscr)
      (princ "\nCODIGO | ESTADO | NOMBRE | REFERENCIA | FECHA Y HORA | VINCULO | DESCRIPCION")
      (foreach r lst
        (princ (strcat "\n" (nth 0 r) " | " (nth 1 r) " | " (nth 2 r) " | "
                       (nth 3 r) " | " (nth 4 r) " | " (nth 6 r) " | " (nth 5 r))))
      (princ (strcat "\n--- Total: " (itoa (length lst)) " ---")))
    (princ "\nNo hay observaciones en el dibujo."))
  (princ)
)

(princ "\nObservacion v1 cargado. Comandos: OBSNUEVA, OBSVINCULAR, OBSIR, OBSESTADO, OBSLISTA.")
(princ)
