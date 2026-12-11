;;; ===========================================================================
;;;  Observacion.lsp  (v2)
;;;  Comandos: OBSNUEVA  OBSESTADO  OBSVINCULAR  OBSACTUALIZAR  OBSESCALA
;;;            OBSCONTADOR  OBSIR  OBSLISTA
;;;
;;;  Crea y gestiona un bloque con atributos para senalar el HALLAZGO de una
;;;  observacion, vincularlo a un objeto del dibujo y senalarlo con una flecha.
;;;
;;;      .--------------------------------------.
;;;     |  OBS-001                     ABIERTA   |   <- Codigo  /  Estado
;;;     |  Nombre de la observacion              |-------> objeto observado
;;;      '--------------------------------------'
;;;
;;;  Atributos y valores por defecto:
;;;    VISIBLES   1. CODIGO       OBS-000; al crear toma el correlativo del
;;;                               dibujo (contador guardado en el archivo)
;;;               2. ESTADO       siempre empieza en ABIERTA
;;;               3. NOMBRE       vacio
;;;    OCULTOS    4. REFERENCIA   vacio
;;;               5. FECHA        fecha y hora, automatica al crear
;;;               6. DESCRIPCION  vacio
;;;    Los textos se completan despues con doble clic sobre el bloque o en
;;;    Propiedades (o ponga *OBS-PREGUNTAR* en T para que OBSNUEVA los pida).
;;;
;;;  Apariencia: rectangulo de esquinas redondeadas en capa 0 y color PorCapa;
;;;  el contorno y la flecha toman el color de la capa del bloque, y la capa
;;;  depende del ESTADO (ver *OBS-ESTADOS*).
;;;
;;;  Comandos:
;;;    OBSNUEVA       crea una observacion; si se elige un objeto, queda
;;;                   vinculada y con flecha hacia el punto donde se hizo clic
;;;    OBSESTADO      pasa las observaciones seleccionadas al SIGUIENTE estado
;;;                   de la lista; despues del ultimo vuelve al primero
;;;    OBSVINCULAR    vincula (o cambia el vinculo de) una observacion
;;;    OBSACTUALIZAR  redibuja las flechas y reajusta los textos; usar despues
;;;                   de mover, girar o escalar bloques u objetos
;;;    OBSESCALA      define la escala de las observaciones de este dibujo y,
;;;                   si se quiere, la aplica a las existentes
;;;    OBSCONTADOR    muestra o cambia el contador de codigos del dibujo
;;;    OBSIR          zoom al objeto vinculado, que queda seleccionado
;;;    OBSLISTA       lista todas las observaciones del dibujo
;;;
;;;  Escala: el bloque es una referencia normal, asi que tambien se puede
;;;  escalar con ESCALA (SCALE) o desde Propiedades; despues ejecute
;;;  OBSACTUALIZAR para que la flecha y los textos se acomoden.
;;;
;;;  Nota: los textos del programa van sin tildes para evitar problemas de
;;;  codificacion al cargar el archivo; en los valores puede escribirlas.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuracion --------------------------------------------------------
(setq *OBS-BLOQUE*    "OBS_HALLAZGO")  ; nombre del bloque
(setq *OBS-ESCALA*    1.0)             ; escala inicial en un dibujo nuevo
                                       ; (el bloque mide 40 x 12); luego OBSESCALA
(setq *OBS-PREFIJO*   "OBS")           ; prefijo del codigo: OBS-001
(setq *OBS-PREGUNTAR* nil)             ; T = OBSNUEVA pide nombre, descripcion
                                       ;     y referencia; nil = quedan vacios
(setq *OBS-FLECHA*    T)               ; T = dibuja flecha hacia el objeto
(setq *OBS-APP*       "OBS_VINCULO")   ; aplicacion XDATA (vinculo y flecha)
(setq *OBS-DIC*       "OBS_HALLAZGO")  ; diccionario del dibujo (contador, escala)
;; Estados, en el orden en que rota OBSESTADO: (texto  capa  color)
;; El primero es el estado inicial.
(setq *OBS-ESTADOS*
  '(("ABIERTA"    "OBS-ABIERTA" 1)
    ("EN PROCESO" "OBS-PROCESO" 2)
    ("CERRADA"    "OBS-CERRADA" 3)))

;; Geometria del bloque (unidades de dibujo, antes de aplicar la escala)
(setq *OBS-W* 40.0  *OBS-H* 12.0  *OBS-R* 2.0  *OBS-M* 2.5)
;; Punta de la flecha (se multiplica por la escala del bloque)
(setq *OBS-FL-LARGO* 3.0  *OBS-FL-ANCHO* 1.0)

;; ---- Definicion del bloque ------------------------------------------------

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
      (_obs-attdef "ESTADO" "Estado" (car (car *OBS-ESTADOS*))
                   (list (- w m) 7.6 0.0) 1.8 nil 256 T)
      (_obs-attdef "NOMBRE" "Nombre" ""
                   (list m 2.6 0.0) 2.0 nil 7 nil)
      ;; Ocultos
      (_obs-attdef "REFERENCIA"  "Referencia"   "" (list m -2.5 0.0) 1.5 T 7 nil)
      (_obs-attdef "FECHA"       "Fecha y hora" "" (list m -5.0 0.0) 1.5 T 7 nil)
      (_obs-attdef "DESCRIPCION" "Descripcion"  "" (list m -7.5 0.0) 1.5 T 7 nil)
      (entmake '((0 . "ENDBLK")))))
)

;; ---- Atributos ------------------------------------------------------------

(defun _obs-getatt (obj tag / r)
  (foreach a (vlax-invoke obj 'GetAttributes)
    (if (= (strcase (vla-get-TagString a)) tag)
      (setq r (vla-get-TextString a))))
  (if r r "")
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

;; Solo con el bloque sin girar (el ancho se mide en horizontal)
(defun _obs-ajustar-todo (obj / esc)
  (if (equal (vla-get-Rotation obj) 0.0 1e-6)
    (progn
      (setq esc (abs (vla-get-XScaleFactor obj)))
      (_obs-ajustar obj "CODIGO" (* esc 21.0))
      (_obs-ajustar obj "ESTADO" (* esc 12.0))
      (_obs-ajustar obj "NOMBRE" (* esc (- *OBS-W* (* 2.0 *OBS-M*))))))
)

(defun _obs-fecha ()
  (menucmd "M=$(edtime,$(getvar,date),DD/MO/YYYY HH:MM)")
)

;; ---- Variables guardadas en el dibujo (contador y escala) -----------------

(defun _obs-todas ()
  (ssget "_X" (list '(0 . "INSERT") (cons 2 *OBS-BLOQUE*)))
)

;; Mayor numero de codigo entre las observaciones existentes
(defun _obs-max-codigo ( / ss i c mx pre)
  (setq mx 0 pre (strcat *OBS-PREFIJO* "-"))
  (if (setq ss (_obs-todas))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq c (_obs-getatt (vlax-ename->vla-object (ssname ss i)) "CODIGO"))
        (if (wcmatch (strcase c) (strcat (strcase pre) "#*"))
          (setq mx (max mx (atoi (substr c (1+ (strlen pre)))))))
        (setq i (1+ i)))))
  mx
)

;; Ultimo numero usado en este dibujo. Si el dibujo aun no tiene contador,
;; parte del mayor codigo existente (0 en un dibujo sin observaciones).
(defun _obs-contador ( / n)
  (if (numberp (setq n (vlax-ldata-get *OBS-DIC* "CONTADOR")))
    (fix n)
    (_obs-max-codigo))
)

(defun _obs-formato (n / s)
  (setq s (itoa n))
  (while (< (strlen s) 3) (setq s (strcat "0" s)))
  (strcat *OBS-PREFIJO* "-" s)
)

;; Avanza el contador del dibujo y devuelve el codigo nuevo
(defun _obs-sig-codigo ( / n)
  (setq n (1+ (_obs-contador)))
  (vlax-ldata-put *OBS-DIC* "CONTADOR" n)
  (_obs-formato n)
)

(defun _obs-escala ( / s)
  (if (and (numberp (setq s (vlax-ldata-get *OBS-DIC* "ESCALA"))) (> s 0.0))
    s
    *OBS-ESCALA*)
)

;; ---- Estados --------------------------------------------------------------

;; Aplica el estado d = (texto capa color): atributo + capa
(defun _obs-aplicar-estado (obj d)
  (_obs-capa (cadr d) (caddr d))
  (vla-put-Layer obj (cadr d))
  (_obs-setatt obj "ESTADO" (car d))
)

;; Estado que sigue al actual; despues del ultimo vuelve al primero
(defun _obs-sig-estado (obj / act i idx)
  (setq act (strcase (_obs-getatt obj "ESTADO")) i 0)
  (foreach d *OBS-ESTADOS*
    (if (= (strcase (car d)) act) (setq idx i))
    (setq i (1+ i)))
  (nth (if idx (rem (1+ idx) (length *OBS-ESTADOS*)) 0) *OBS-ESTADOS*)
)

;; ---- Vinculo (XDATA) ------------------------------------------------------
;; En el bloque:   "OBJ" handle del objeto, "PUNTO" punto senalado (WCS),
;;                 "FLECHA" handle de la flecha
;; En la flecha:   "DUENO" handle del bloque

(defun _obs-xdata (e)
  (cdar (cdr (assoc -3 (entget e (list *OBS-APP*)))))
)

(defun _obs-xval (xd etq / m)
  (if (setq m (member (cons 1000 etq) xd)) (cdadr m))
)

;; Entidad viva a partir de un handle (nil si no existe o fue borrada)
(defun _obs-ent (h / e)
  (if (and h (setq e (handent h)) (entget e)) e)
)

(defun _obs-guardar (blk oh pt fh)
  (regapp *OBS-APP*)
  (entmod
    (append (entget blk)
      (list (list -3
        (cons *OBS-APP*
          (append
            (if oh (list '(1000 . "OBJ") (cons 1005 oh)))
            (if pt (list '(1000 . "PUNTO") (cons 1010 pt)))
            (if fh (list '(1000 . "FLECHA") (cons 1005 fh)))
            (list '(1000 . "FIN"))))))))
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

;; Objeto vinculado al bloque (o nil)
(defun _obs-vinculado (blk)
  (_obs-ent (_obs-xval (_obs-xdata blk) "OBJ"))
)

;; ---- Flecha ---------------------------------------------------------------

;; Punto del objeto mas cercano al punto senalado (si el objeto es una curva)
(defun _obs-destino (obj pt / r)
  (setq r (vl-catch-all-apply 'vlax-curve-getClosestPointTo (list obj pt)))
  (if (or (vl-catch-all-error-p r) (null r)) pt r)
)

;; Borra la flecha anterior del bloque y dibuja la nueva: sale del borde del
;; rectangulo y llega al objeto vinculado. Devuelve la flecha o nil.
(defun _obs-flecha (blk / ed xd oh pt obj old ins s rot tgt vx vy lx ly cx cy
                          dx dy k ix iy ini dist lh base new)
  (setq ed  (entget blk)
        xd  (_obs-xdata blk)
        oh  (_obs-xval xd "OBJ")
        pt  (_obs-xval xd "PUNTO")
        obj (_obs-ent oh))
  ;; flecha anterior (solo si pertenece a este bloque: evita borrar la del
  ;; original cuando el bloque fue copiado)
  (if (and (setq old (_obs-ent (_obs-xval xd "FLECHA")))
           (= (_obs-xval (_obs-xdata old) "DUENO") (cdr (assoc 5 ed))))
    (entdel old))
  (if (and *OBS-FLECHA* obj pt)
    (progn
      (setq tgt (_obs-destino obj pt)
            ins (cdr (assoc 10 ed))
            s   (abs (cdr (assoc 41 ed)))
            rot (cdr (assoc 50 ed))
            ;; destino en coordenadas del bloque
            vx  (- (car tgt) (car ins))
            vy  (- (cadr tgt) (cadr ins))
            lx  (/ (+ (* vx (cos rot)) (* vy (sin rot))) s)
            ly  (/ (- (* vy (cos rot)) (* vx (sin rot))) s)
            cx  (/ *OBS-W* 2.0)
            cy  (/ *OBS-H* 2.0)
            dx  (- lx cx)
            dy  (- ly cy)
            k   (min (if (> (abs dx) 1e-9) (/ cx (abs dx)) 1e9)
                     (if (> (abs dy) 1e-9) (/ cy (abs dy)) 1e9)))
      (if (< k 1.0)                         ; el destino esta fuera del rectangulo
        (progn
          (setq ix   (+ cx (* dx k))
                iy   (+ cy (* dy k))
                ;; inicio (borde del rectangulo) de vuelta a coordenadas del dibujo
                ini  (list (+ (car ins)  (* s (- (* ix (cos rot)) (* iy (sin rot)))))
                           (+ (cadr ins) (* s (+ (* ix (sin rot)) (* iy (cos rot))))))
                tgt  (list (car tgt) (cadr tgt))
                dist (distance ini tgt)
                lh   (min (* s *OBS-FL-LARGO*) (* 0.5 dist))
                base (polar tgt (angle tgt ini) lh))
          (regapp *OBS-APP*)
          (setq new
            (entmakex
              (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
                    (cons 410 (cdr (assoc 410 ed)))
                    (cons 8 (cdr (assoc 8 ed))) '(62 . 256)
                    '(100 . "AcDbPolyline") '(90 . 3) '(70 . 0)
                    (cons 38 (caddr ins))
                    (cons 10 ini)  '(40 . 0.0) '(41 . 0.0)
                    (cons 10 base) (cons 40 (* lh (/ *OBS-FL-ANCHO* *OBS-FL-LARGO*)))
                                   '(41 . 0.0)
                    (cons 10 tgt)  '(40 . 0.0) '(41 . 0.0)
                    (list -3 (list *OBS-APP* '(1000 . "DUENO")
                                   (cons 1005 (cdr (assoc 5 ed))))))))))))
  (_obs-guardar blk oh pt (if new (cdr (assoc 5 (entget new)))))
  new
)

;; Reajusta textos y flecha de una observacion
(defun _obs-refrescar (blk)
  (_obs-ajustar-todo (vlax-ename->vla-object blk))
  (_obs-flecha blk)
)

;; Borra flechas cuyo bloque ya no existe o ya no las reconoce
(defun _obs-limpiar-flechas ( / ss i e d n)
  (setq n 0)
  (regapp *OBS-APP*)
  (if (setq ss (ssget "_X" (list '(0 . "LWPOLYLINE") (list -3 (list *OBS-APP*)))))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq e (ssname ss i)
              d (_obs-ent (_obs-xval (_obs-xdata e) "DUENO")))
        (if (not (and d
                      (= (_obs-xval (_obs-xdata d) "FLECHA")
                         (cdr (assoc 5 (entget e))))))
          (progn (entdel e) (setq n (1+ n))))
        (setq i (1+ i)))))
  n
)

(defun _obs-error (doc msg)
  (if doc (vla-EndUndoMark doc))
  (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
    (princ (strcat "\nError: " msg)))
  (princ)
)

;; ---- OBSNUEVA -------------------------------------------------------------
(defun c:OBSNUEVA ( / *error* doc sel obj pk pt nom des ref esc esp blk ent cod)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (setq sel (entsel "\nSeleccione el objeto observado, en el punto a senalar <Enter para omitir>: "))
  (if (and sel (not (_obs-es-obs (car sel))))
    (setq obj (car sel)
          pk  (trans (cadr sel) 1 0)))

  (if (setq pt (getpoint "\nPunto de insercion del bloque (esquina inferior izquierda): "))
    (progn
      (setq nom "" des "" ref "")
      (if *OBS-PREGUNTAR*
        (setq nom (getstring T "\nNombre <vacio>: ")
              des (getstring T "\nDescripcion <vacio>: ")
              ref (getstring T "\nReferencia <vacio>: ")))

      (vla-StartUndoMark doc)
      (_obs-definir)
      (setq esc (_obs-escala)
            cod (_obs-sig-codigo)
            esp (if (= 1 (getvar "CVPORT"))
                  (vla-get-PaperSpace doc)
                  (vla-get-ModelSpace doc))
            blk (vla-InsertBlock esp (vlax-3d-point (trans pt 1 0)) *OBS-BLOQUE*
                                 esc esc esc 0.0)
            ent (vlax-vla-object->ename blk))
      (_obs-setatt blk "CODIGO" cod)
      (_obs-setatt blk "NOMBRE" nom)
      (_obs-setatt blk "DESCRIPCION" des)
      (_obs-setatt blk "REFERENCIA" ref)
      (_obs-setatt blk "FECHA" (_obs-fecha))
      (_obs-aplicar-estado blk (car *OBS-ESTADOS*))
      (if obj
        (_obs-guardar ent (cdr (assoc 5 (entget obj))) (_obs-destino obj pk) nil))
      (_obs-refrescar ent)
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- " cod " creada  |  "
                     (if obj "vinculada al objeto" "sin vinculo (use OBSVINCULAR)")
                     " ---"))
    )
  )
  (princ)
)

;; ---- OBSESTADO ------------------------------------------------------------
;; Cada observacion seleccionada pasa a su siguiente estado.
(defun c:OBSESTADO ( / *error* doc ss i e o d ant)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (princ "\nSeleccione las observaciones a pasar al siguiente estado: ")
  (if (setq ss (ssget (list '(0 . "INSERT") (cons 2 *OBS-BLOQUE*))))
    (progn
      (vla-StartUndoMark doc)
      (setq i 0)
      (repeat (sslength ss)
        (setq e   (ssname ss i)
              o   (vlax-ename->vla-object e)
              ant (_obs-getatt o "ESTADO")
              d   (_obs-sig-estado o))
        (_obs-aplicar-estado o d)
        (_obs-refrescar e)
        (princ (strcat "\n  " (_obs-getatt o "CODIGO") ": " ant " -> " (car d)))
        (setq i (1+ i)))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- Observaciones actualizadas: " (itoa (sslength ss)) " ---")))
    (princ "\nNo se selecciono ninguna observacion."))
  (princ)
)

;; ---- OBSVINCULAR ----------------------------------------------------------
(defun c:OBSVINCULAR ( / *error* doc blk sel obj)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (if (and (setq blk (_obs-pedir-obs "\nSeleccione la observacion: "))
           (setq sel (entsel "\nSeleccione el objeto a vincular, en el punto a senalar: ")))
    (if (_obs-es-obs (setq obj (car sel)))
      (princ "\nNo se puede vincular a otro bloque de observacion.")
      (progn
        (vla-StartUndoMark doc)
        ;; conserva el handle de la flecha actual para que _obs-flecha la borre
        (_obs-guardar blk (cdr (assoc 5 (entget obj)))
                      (_obs-destino obj (trans (cadr sel) 1 0))
                      (_obs-xval (_obs-xdata blk) "FLECHA"))
        (_obs-flecha blk)
        (vla-EndUndoMark doc)
        (princ (strcat "\n--- "
                       (_obs-getatt (vlax-ename->vla-object blk) "CODIGO")
                       " vinculada ---")))))
  (princ)
)

;; ---- OBSACTUALIZAR --------------------------------------------------------
(defun c:OBSACTUALIZAR ( / *error* doc ss i n)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (vla-StartUndoMark doc)
  (if (setq ss (_obs-todas))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (_obs-refrescar (ssname ss i))
        (setq i (1+ i)))))
  (setq n (_obs-limpiar-flechas))
  (vla-EndUndoMark doc)
  (princ (strcat "\n--- Observaciones actualizadas: " (itoa (if ss (sslength ss) 0))
                 "  |  Flechas sueltas borradas: " (itoa n) " ---"))
  (princ)
)

;; ---- OBSESCALA ------------------------------------------------------------
(defun c:OBSESCALA ( / *error* doc act nva ss k i o)

  (defun *error* (msg) (_obs-error doc msg))

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object))
        act (_obs-escala))
  (initget 6)
  (setq nva (getreal (strcat "\nEscala de las observaciones en este dibujo <"
                             (rtos act 2 3) ">: ")))
  (if (null nva) (setq nva act))
  (vla-StartUndoMark doc)
  (vlax-ldata-put *OBS-DIC* "ESCALA" nva)
  (if (setq ss (_obs-todas))
    (progn
      (initget "Si No")
      (setq k (getkword (strcat "\nAplicar tambien a las " (itoa (sslength ss))
                                " observaciones existentes? [Si/No] <Si>: ")))
      (if (/= k "No")
        (progn
          (setq i 0)
          (repeat (sslength ss)
            (setq o (vlax-ename->vla-object (ssname ss i)))
            (vla-put-XScaleFactor o nva)
            (vla-put-YScaleFactor o nva)
            (vla-put-ZScaleFactor o nva)
            (_obs-refrescar (ssname ss i))
            (setq i (1+ i)))))))
  (vla-EndUndoMark doc)
  (princ (strcat "\n--- Escala de observaciones: " (rtos nva 2 3) " ---"))
  (princ)
)

;; ---- OBSCONTADOR ----------------------------------------------------------
(defun c:OBSCONTADOR ( / act nvo)
  (setq act (_obs-contador))
  (princ (strcat "\nUltimo codigo usado: " (_obs-formato act)
                 "  |  Siguiente: " (_obs-formato (1+ act))))
  (initget 4)
  (setq nvo (getint (strcat "\nNuevo valor del ultimo numero usado <" (itoa act) ">: ")))
  (if nvo
    (progn
      (vlax-ldata-put *OBS-DIC* "CONTADOR" nvo)
      (princ (strcat "\n--- La siguiente observacion sera " (_obs-formato (1+ nvo)) " ---"))))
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

(princ (strcat "\nObservacion v2 cargado. Comandos: OBSNUEVA, OBSESTADO, OBSVINCULAR, "
               "OBSACTUALIZAR, OBSESCALA, OBSCONTADOR, OBSIR, OBSLISTA."))
(princ)
