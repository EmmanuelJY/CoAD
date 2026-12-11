;;; ======================================================================
;;;  EditarHatch.lsp  -  Comando: EDH  (atajos: EDHC, EDHU, EDHS)
;;; ----------------------------------------------------------------------
;;;  Edicion de sombreados (HATCH) en AutoCAD / Civil 3D. Tres modos:
;;;
;;;   1) Cortar  (EDHC): corta uno o varios HATCH con una polilinea
;;;      existente (LWPOLYLINE, POLYLINE, LINE, ARC, SPLINE, CIRCLE,
;;;      ELLIPSE) o con una polilinea trazada en el momento.
;;;       - Polilinea abierta: se prolonga por la tangente de sus extremos
;;;         hasta salir del hatch, y divide en "un lado / otro lado".
;;;       - Polilinea cerrada: separa "dentro / fuera" de la polilinea.
;;;       - Cada trozo resultante queda como un HATCH independiente con las
;;;         mismas propiedades del original.
;;;
;;;   2) Unir    (EDHU): une dos o mas HATCH en uno solo. Primero se pide
;;;      el HATCH principal: su patron, escala, angulo, origen, color,
;;;      capa, tipo de linea, grosor y transparencia prevalecen. Las zonas
;;;      que se tocan o solapan se funden sin costuras internas; las zonas
;;;      separadas quedan como areas del mismo HATCH.
;;;
;;;   3) Separar (EDHS): un HATCH formado por varias areas aisladas se
;;;      divide en un HATCH por area (cada uno con sus huecos/islas).
;;;
;;;  - Todo el comando es una sola operacion de deshacer (U la revierte).
;;;  - El original solo se borra si los nuevos HATCH se crean bien.
;;;  - Los HATCH nuevos no son asociativos y se colocan en el mismo orden
;;;    de dibujo que el original.
;;;  - Supuesto: HATCH en el plano XY (SCU Universal o paralelo).
;;;
;;;  Uso: APPLOAD -> EditarHatch.lsp  ->  escribir EDH
;;; ======================================================================

(vl-load-com)

;;; ---------------- CONFIGURACION ----------------
(setq *EDH:BORRAR-TRAZO* T)   ; T = borrar la polilinea trazada a mano tras cortar
(setq *EDH:SUBDIV*      32)   ; muestras por curva (solo para tests de posicion)

(if (null *EDH:ULT*) (setq *EDH:ULT* "Cortar"))

;;; ---------------- UTILIDADES ----------------
(defun EDH:2d (p) (list (car p) (cadr p)))

(defun EDH:arr (objs)
  (vlax-make-variant
    (vlax-safearray-fill
      (vlax-make-safearray vlax-vbObject (cons 0 (1- (length objs))))
      objs))
)

(defun EDH:var->lst (v)
  (if (= (type v) 'variant) (setq v (vlax-variant-value v)))
  (if (and (= (type v) 'safearray) (>= (vlax-safearray-get-u-bound v 1) 0))
    (vlax-safearray->list v)
  )
)

;;; Objetos temporales (se borran al terminar o si hay error)
(defun EDH:tmp (o) (if o (setq *EDH:TMP* (cons o *EDH:TMP*))) o)

(defun EDH:limpiar-tmp ()
  (foreach o *EDH:TMP*
    (if (and (= (type o) 'VLA-OBJECT) (not (vlax-erased-p o)))
      (vl-catch-all-apply 'vla-Delete (list o)))
  )
  (setq *EDH:TMP* nil)
)

(defun EDH:borrar (o)
  (if (and (= (type o) 'VLA-OBJECT) (not (vlax-erased-p o)))
    (vl-catch-all-apply 'vla-Delete (list o)))
)

;;; Bloque (espacio) que contiene la entidad
(defun EDH:bloque (o / r)
  (setq r (vl-catch-all-apply 'vlax-ename->vla-object
            (list (cdr (assoc 330 (entget (vlax-vla-object->ename o)))))))
  (if (or (vl-catch-all-error-p r) (null r))
    (vla-get-ModelSpace (vla-get-ActiveDocument (vlax-get-acad-object)))
    r)
)

(defun EDH:area-obj (o / r)
  (setq r (vl-catch-all-apply 'vla-get-Area (list o)))
  (if (vl-catch-all-error-p r) 0.0 r)
)

;;; Caja envolvente (pmin pmax) 2D
(defun EDH:caja (o / mn mx)
  (vla-GetBoundingBox o 'mn 'mx)
  (list (EDH:2d (vlax-safearray->list mn)) (EDH:2d (vlax-safearray->list mx)))
)

(defun EDH:capa-bloqueada (e / l)
  (setq l (tblsearch "LAYER" (cdr (assoc 8 (entget e)))))
  (and l (= 4 (logand 4 (cdr (assoc 70 l)))))
)

;;; Area con signo (shoelace)
(defun EDH:area (pl / s prev)
  (setq s 0.0 prev (last pl))
  (foreach p pl
    (setq s (+ s (- (* (car prev) (cadr p)) (* (car p) (cadr prev))))
          prev p))
  (/ s 2.0)
)

;;; Punto dentro de poligono (rayo)
(defun EDH:dentro (q poly / c prev x y)
  (setq prev (last poly) x (car q) y (cadr q))
  (foreach p poly
    (if (and (/= (> (cadr p) y) (> (cadr prev) y))
             (< x (+ (car p) (/ (* (- (car prev) (car p)) (- y (cadr p)))
                                (- (cadr prev) (cadr p))))))
      (setq c (not c)))
    (setq prev p))
  c
)

;;; Quita puntos consecutivos repetidos
(defun EDH:sin-dup (pl / res)
  (foreach p pl
    (if (or (null res) (> (distance p (car res)) 1e-9)) (setq res (cons p res))))
  (setq res (reverse res))
  (if (and (cdr res) (< (distance (car res) (last res)) 1e-9)) (setq res (cdr res)))
  res
)

;;; Puntos 2D a lo largo de una curva (para tests de posicion)
(defun EDH:muestrear (o / nm ps pe i j k res n)
  (setq nm (vla-get-ObjectName o)
        ps (vlax-curve-getStartParam o)
        pe (vlax-curve-getEndParam o))
  (cond
    ((= nm "AcDbLine")
     (setq res (list (vlax-curve-getStartPoint o) (vlax-curve-getEndPoint o))))
    ((wcmatch nm "AcDbPolyline,AcDb2dPolyline")
     (setq i ps)
     (while (< i (- pe 1e-9))
       (setq j (min pe (1+ i)) k 0)
       (repeat 6
         (setq res (cons (vlax-curve-getPointAtParam o (+ i (* (- j i) (/ k 6.0)))) res)
               k   (1+ k)))
       (setq i j))
     (setq res (reverse (cons (vlax-curve-getEndPoint o) res))))
    (T
     (setq n *EDH:SUBDIV* k 0)
     (repeat (1+ n)
       (setq res (cons (vlax-curve-getPointAtParam o (+ ps (* (- pe ps) (/ k (float n))))) res)
             k   (1+ k)))
     (setq res (reverse res))))
  (mapcar 'EDH:2d res)
)

;;; ---------------- LAZOS Y PIEZAS ----------------
;;; Lazo = (elementos puntos area)   elemento = (objeto . invertido?)
(defun EDH:lazo (elems / pts s)
  (foreach el elems
    (setq s (EDH:muestrear (car el)))
    (if (cdr el) (setq s (reverse s)))
    (setq pts (append pts s)))
  (setq pts (EDH:sin-dup pts))
  (list elems pts (abs (EDH:area pts)))
)

;;; Encadena curvas sueltas en lazos cerrados
(defun EDH:encadenar (objs tol / items it elems st en x found loops)
  (setq items (mapcar '(lambda (o) (list o (vlax-curve-getStartPoint o) (vlax-curve-getEndPoint o)))
                      objs))
  (while items
    (setq it    (car items)
          items (cdr items)
          elems (list (cons (car it) nil))
          st    (cadr it)
          en    (caddr it)
          found T)
    (while (and found (> (distance st en) tol))
      (setq found nil)
      (foreach x items
        (if (not found)
          (cond
            ((< (distance (cadr x) en) tol)
             (setq found x elems (cons (cons (car x) nil) elems) en (caddr x)))
            ((< (distance (caddr x) en) tol)
             (setq found x elems (cons (cons (car x) T) elems) en (cadr x))))))
      (if found (setq items (vl-remove found items))))
    (if (<= (distance st en) tol)
      (setq loops (cons (EDH:lazo (reverse elems)) loops)))
  )
  (vl-remove-if '(lambda (l) (< (length (cadr l)) 3)) loops)
)

;;; Lazo A contiene a lazo B? (mayoria de puntos de B dentro de A)
(defun EDH:contiene (A B / pts n k step in tot)
  (setq pts (cadr B) n (length pts) step (max 1 (/ n 9)) k 0 in 0 tot 0)
  (while (< k n)
    (setq tot (1+ tot))
    (if (EDH:dentro (nth k pts) (cadr A)) (setq in (1+ in)))
    (setq k (+ k step)))
  (> (* 2 in) tot)
)

;;; Agrupa lazos en piezas: ((exterior hueco hueco ...) ...)
;;; Profundidad par = area rellena, impar = hueco de su padre inmediato.
(defun EDH:piezas (loops / info cont res)
  (setq loops (vl-sort loops '(lambda (a b) (> (caddr a) (caddr b)))))
  (foreach li loops
    (setq cont nil)
    (foreach lj loops
      (if (and (not (eq li lj)) (> (caddr lj) (caddr li)) (EDH:contiene lj li))
        (setq cont (cons lj cont))))
    ;; cont queda de menor a mayor area: (car cont) = padre inmediato
    (setq info (cons (list li (length cont) (car cont)) info)))
  (setq info (reverse info))
  (foreach x info
    (if (= 0 (rem (cadr x) 2))
      (setq res
        (cons
          (cons (car x)
                (mapcar 'car
                  (vl-remove-if-not
                    '(lambda (y) (and (eq (caddr y) (car x)) (= (cadr y) (1+ (cadr x)))))
                    info)))
          res))))
  (reverse res)
)

;;; ---------------- CONTORNOS DE UN HATCH ----------------
;;; Respaldo: lee los lazos del DXF y crea LWPOLYLINE temporales
(defun EDH:arco-pts (cen r a1 a2 ccw / sw k res)
  (setq a1 (* pi (/ a1 180.0)) a2 (* pi (/ a2 180.0)))
  (if (= ccw 0) (setq a1 (- a1) a2 (- a2)))
  (setq sw (- a2 a1))
  (if (= ccw 0)
    (while (>= sw 0) (setq sw (- sw (* 2 pi))))
    (while (<= sw 0) (setq sw (+ sw (* 2 pi)))))
  (setq k 0)
  (repeat 33
    (setq res (cons (EDH:2d (polar cen (+ a1 (* sw (/ k 32.0))) r)) res) k (1+ k)))
  (reverse res)
)

(defun EDH:elipse-pts (cen maj rat a1 a2 ccw / mn sw k t0 res)
  (setq mn (list (* -1 rat (cadr maj)) (* rat (car maj))))
  (if (= ccw 0) (setq a1 (- 360.0 a1) a2 (- 360.0 a2)))
  (setq a1 (* pi (/ a1 180.0)) a2 (* pi (/ a2 180.0)) sw (- a2 a1))
  (if (= ccw 0)
    (while (>= sw 0) (setq sw (- sw (* 2 pi))))
    (while (<= sw 0) (setq sw (+ sw (* 2 pi)))))
  (setq k 0)
  (repeat 33
    (setq t0  (+ a1 (* sw (/ k 32.0)))
          res (cons (list (+ (car cen) (* (car maj) (cos t0)) (* (car mn) (sin t0)))
                          (+ (cadr cen) (* (cadr maj) (cos t0)) (* (cadr mn) (sin t0))))
                    res)
          k   (1+ k)))
  (reverse res)
)

(defun EDH:lwpoly (vs z cerrada / )
  (entmakex
    (append
      (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 (getvar "CLAYER"))
            '(100 . "AcDbPolyline") (cons 90 (length vs)) (cons 70 (if cerrada 1 0))
            (cons 38 z))
      (apply 'append (mapcar '(lambda (v) (list (cons 10 (EDH:2d (car v))) (cons 42 (cadr v)))) vs))))
)

(defun EDH:lazos-dxf (e / ed0 ed nl flag n p b vs typ ncp z res e2)
  (setq ed0 (entget e)
        z   (cadddr (assoc 10 ed0))
        nl  (cdr (assoc 91 ed0))
        ed  (cdr (member (assoc 91 ed0) ed0)))
  (repeat nl
    (setq ed (member (assoc 92 ed) ed) flag (cdar ed) ed (cdr ed) vs nil)
    (if (= 2 (logand flag 2))
      (progn                                         ; lazo tipo polilinea
        (setq n  (cdr (assoc 93 ed))
              ed (cdr (member (assoc 93 ed) ed)))
        (repeat n
          (setq p (cdar ed) ed (cdr ed) b 0.0)
          (if (and ed (= (caar ed) 42)) (setq b (cdar ed) ed (cdr ed)))
          (setq vs (cons (list (EDH:2d p) b) vs))))
      (progn                                         ; lazo por aristas
        (setq n  (cdr (assoc 93 ed))
              ed (cdr (member (assoc 93 ed) ed)))
        (repeat n
          (setq typ (cdar ed) ed (cdr ed))
          (cond
            ((= typ 1)
             (setq vs (cons (list (EDH:2d (cdr (assoc 10 ed))) 0.0) vs)
                   ed (cdr (member (assoc 11 ed) ed))))
            ((= typ 2)
             (foreach q (EDH:arco-pts (cdr (assoc 10 ed)) (cdr (assoc 40 ed))
                                      (cdr (assoc 50 ed)) (cdr (assoc 51 ed)) (cdr (assoc 73 ed)))
               (setq vs (cons (list q 0.0) vs)))
             (setq ed (cdr (member (assoc 73 ed) ed))))
            ((= typ 3)
             (foreach q (EDH:elipse-pts (cdr (assoc 10 ed)) (cdr (assoc 11 ed)) (cdr (assoc 40 ed))
                                        (cdr (assoc 50 ed)) (cdr (assoc 51 ed)) (cdr (assoc 73 ed)))
               (setq vs (cons (list q 0.0) vs)))
             (setq ed (cdr (member (assoc 73 ed) ed))))
            ((= typ 4)                               ; spline: puntos de control (aprox.)
             (setq ncp (cdr (assoc 96 ed)) ed (cdr (member (assoc 96 ed) ed)))
             (while (and ed (= (caar ed) 40)) (setq ed (cdr ed)))
             (repeat ncp
               (setq vs (cons (list (EDH:2d (cdar ed)) 0.0) vs) ed (cdr ed))
               (if (and ed (= (caar ed) 42)) (setq ed (cdr ed))))
             (if (and ed (= (caar ed) 97) (cdr ed) (= (caadr ed) 11))
               (progn (setq ed (cdr ed)) (while (and ed (= (caar ed) 11)) (setq ed (cdr ed)))))
             (while (and ed (member (caar ed) '(12 13))) (setq ed (cdr ed))))))))
    (setq vs (reverse vs))
    (if (> (length vs) 2)
      (if (setq e2 (EDH:lwpoly vs z T))
        (setq res (cons (EDH:tmp (vlax-ename->vla-object e2)) res))))
  )
  res
)

;;; Curvas de contorno de un HATCH (temporales). Usa -HATCHEDIT > Contorno;
;;; si no genera nada, lee los lazos del DXF.
(defun EDH:curvas-hatch (e / ult x res)
  (setq ult (entlast))
  (command "_.-HATCHEDIT" e "_B" "_P" "_N")
  (if (> (getvar "CMDACTIVE") 0) (command))
  (setq x (entnext ult))
  (while x
    (if (wcmatch (cdr (assoc 0 (entget x))) "LWPOLYLINE,POLYLINE,LINE,ARC,CIRCLE,ELLIPSE,SPLINE")
      (setq res (cons (EDH:tmp (vlax-ename->vla-object x)) res))
      (if (not (wcmatch (cdr (assoc 0 (entget x))) "VERTEX,SEQEND"))
        (entdel x)))
    (setq x (entnext x)))
  (if (null res) (setq res (EDH:lazos-dxf e)))
  res
)

(defun EDH:tol (o / c)
  (setq c (EDH:caja o))
  (max 1e-8 (* 1e-6 (distance (car c) (cadr c))))
)

;;; Piezas de un HATCH (lista de (exterior huecos...))
(defun EDH:piezas-hatch (e)
  (EDH:piezas (EDH:encadenar (EDH:curvas-hatch e) (EDH:tol (vlax-ename->vla-object e))))
)

;;; ---------------- REGIONES ----------------
(defun EDH:region-lazo (blk lazo / r)
  (setq r (vl-catch-all-apply 'vla-AddRegion (list blk (EDH:arr (mapcar 'car (car lazo))))))
  (if (not (vl-catch-all-error-p r))
    (progn
      (setq r (EDH:var->lst r))
      (foreach x r (EDH:tmp x))
      (car r)))
)

(defun EDH:boolean (a op b / r)
  (setq r (vl-catch-all-apply 'vla-Boolean (list a op b)))
  (not (vl-catch-all-error-p r))
)

;;; Region (temporal) equivalente al area de un HATCH
(defun EDH:region-hatch (e / blk r rh res)
  (setq blk (EDH:bloque (vlax-ename->vla-object e)))
  (foreach pz (EDH:piezas-hatch e)
    (if (setq r (EDH:region-lazo blk (car pz)))
      (progn
        (foreach hl (cdr pz)
          (if (setq rh (EDH:region-lazo blk hl)) (EDH:boolean r 2 rh)))   ; resta
        (if res (EDH:boolean res 0 r) (setq res r)))))                     ; union
  res
)

;;; Explota una region (recursivo) en curvas temporales
(defun EDH:explotar (reg / l res)
  (setq l (vl-catch-all-apply 'vla-Explode (list reg)))
  (if (not (vl-catch-all-error-p l))
    (foreach o (EDH:var->lst l)
      (EDH:tmp o)
      (if (= (vla-get-ObjectName o) "AcDbRegion")
        (setq res (append res (EDH:explotar o)))
        (setq res (cons o res)))))
  (EDH:borrar reg)
  res
)

(defun EDH:piezas-region (reg / tol)
  (setq tol (EDH:tol reg))
  (EDH:piezas (EDH:encadenar (EDH:explotar reg) tol))
)

;;; ---------------- CREAR HATCH ----------------
(defun EDH:copiar-props (h src props)
  (foreach p props
    (vl-catch-all-apply 'vlax-put-property (list h p (vlax-get-property src p))))
)

;;; Crea un HATCH con las propiedades de src y las piezas dadas.
;;; Devuelve el objeto o nil si falla (sin dejar restos).
(defun EDH:nuevo-hatch (src piezas / blk h r tr)
  (setq blk (EDH:bloque src))
  (setq r
    (vl-catch-all-apply
      (function
        (lambda ()
          (if (= (vla-get-HatchObjectType src) 1)          ; degradado
            (progn
              (setq h (vla-AddHatch blk 0 (vla-get-GradientName src) :vlax-false 1))
              (EDH:copiar-props h src '(GradientAngle GradientCentered GradientColor1 GradientColor2)))
            (progn
              (setq h (vla-AddHatch blk (vla-get-PatternType src) (vla-get-PatternName src) :vlax-false))
              (EDH:copiar-props h src '(PatternSpace PatternDouble PatternScale PatternAngle ISOPenWidth))))
          (EDH:copiar-props h src '(Elevation))
          (foreach pz piezas
            (vla-AppendOuterLoop h (EDH:arr (mapcar 'car (car (car pz))))))
          (foreach pz piezas
            (foreach hl (cdr pz)
              (vla-AppendInnerLoop h (EDH:arr (mapcar 'car (car hl))))))
          (EDH:copiar-props h src '(HatchStyle Origin Layer TrueColor Linetype LinetypeScale
                                    Lineweight PlotStyleName EntityTransparency BackgroundColor))
          (vla-Evaluate h)))))
  (cond
    ((vl-catch-all-error-p r)
     (EDH:borrar h)
     (princ (strcat "\n  No se pudo crear el hatch: " (vl-catch-all-error-message r)))
     nil)
    ((< (EDH:area-obj h) 1e-12) (EDH:borrar h) nil)
    (T
     ;; transparencia (versiones sin EntityTransparency)
     (if (and (setq tr (assoc 440 (entget (vlax-vla-object->ename src))))
              (null (assoc 440 (entget (vlax-vla-object->ename h)))))
       (vl-catch-all-apply 'entmod (list (append (entget (vlax-vla-object->ename h)) (list tr)))))
     h))
)

;;; Coloca los nuevos en el orden de dibujo del original
(defun EDH:orden (nuevos src / dic tbl)
  (setq dic (vl-catch-all-apply 'vla-GetExtensionDictionary (list (EDH:bloque src))))
  (if (not (vl-catch-all-error-p dic))
    (progn
      (setq tbl (vl-catch-all-apply 'vla-GetObject (list dic "ACAD_SORTENTS")))
      (if (vl-catch-all-error-p tbl)
        (setq tbl (vl-catch-all-apply 'vla-AddObject (list dic "ACAD_SORTENTS" "AcDbSortentsTable"))))
      (if (not (vl-catch-all-error-p tbl))
        (vl-catch-all-apply 'vla-MoveAbove (list tbl (EDH:arr nuevos) src)))))
)

;;; Reemplaza src por un hatch por pieza. T si todo fue bien.
(defun EDH:reemplazar (src grupos / nuevos h ok)
  ;; grupos: lista de listas de piezas; cada grupo -> un hatch
  (setq ok T)
  (foreach g grupos
    (if ok
      (if (setq h (EDH:nuevo-hatch src g))
        (setq nuevos (cons h nuevos))
        (setq ok nil))))
  (if (and ok nuevos)
    (progn (EDH:orden nuevos src) (length nuevos))
    (progn (foreach h nuevos (EDH:borrar h)) nil))
)

;;; ---------------- SELECCION ----------------
(defun EDH:sel-hatch (msg / ss i e res nb)
  (princ msg)
  (setq ss (ssget '((0 . "HATCH"))) i 0 nb 0)
  (if ss
    (repeat (sslength ss)
      (setq e (ssname ss i) i (1+ i))
      (if (EDH:capa-bloqueada e) (setq nb (1+ nb)) (setq res (cons e res)))))
  (if (> nb 0) (princ (strcat "\n" (itoa nb) " hatch en capa bloqueada (se ignoran).")))
  (reverse res)
)

(defun EDH:entsel-tipo (msg filtro / s e r)
  (while (null r)
    (setq s (entsel msg))
    (cond
      ((and (null s) (= (getvar "ERRNO") 52)) (setq r 'salir))
      ((null s) (princ "\nNo se selecciono nada."))
      ((wcmatch (cdr (assoc 0 (entget (setq e (car s))))) filtro) (setq r e))
      (T (princ "\nObjeto no valido."))))
  (if (= r 'salir) nil r)
)

;;; ---------------- MODO 1: CORTAR ----------------
(defun EDH:unit (v / l)
  (setq l (distance '(0 0) v))
  (if (> l 1e-12) (list (/ (car v) l) (/ (cadr v) l)))
)

;;; Vertices (punto bulge) del objeto de corte
(defun EDH:verts-corte (e / ed res)
  (setq ed (entget e))
  (if (= (cdr (assoc 0 ed)) "LWPOLYLINE")
    (progn
      (foreach x ed
        (cond
          ((= (car x) 10) (setq res (cons (list (EDH:2d (cdr x)) 0.0) res)))
          ((and (= (car x) 42) res) (setq res (cons (list (car (car res)) (cdr x)) (cdr res))))))
      (setq res (reverse res))
      (if (= 1 (logand 1 (cdr (assoc 70 ed))))
        (setq res (append res (list (list (car (car res)) 0.0))))))
    (setq res (mapcar '(lambda (p) (list p 0.0)) (EDH:muestrear (vlax-ename->vla-object e)))))
  ;; quitar vertices repetidos
  (setq ed nil)
  (foreach v res
    (if (or (null ed) (> (distance (car v) (car (car ed))) 1e-9)) (setq ed (cons v ed))))
  (reverse ed)
)

;;; Vertices del poligono de corte (cerrado). C, R: centro y radio del area de trabajo
(defun EDH:poligono-corte (e C R / o vs cerr d0 dn pS pE L aS aE sw n k arco)
  (setq o  (vlax-ename->vla-object e)
        vs (EDH:verts-corte e))
  (setq cerr (or (vlax-curve-isClosed o)
                 (< (distance (car (car vs)) (car (last vs))) 1e-9)))
  (if cerr
    (progn
      (if (< (distance (car (car vs)) (car (last vs))) 1e-9) (setq vs (reverse (cdr (reverse vs)))))
      vs)
    (progn
      (setq d0 (EDH:unit (EDH:2d (vlax-curve-getFirstDeriv o (vlax-curve-getStartParam o))))
            dn (EDH:unit (EDH:2d (vlax-curve-getFirstDeriv o (vlax-curve-getEndParam o)))))
      (if (null d0) (setq d0 (EDH:unit (mapcar '- (car (cadr vs)) (car (car vs))))))
      (if (null dn) (setq dn (EDH:unit (mapcar '- (car (last vs)) (car (nth (- (length vs) 2) vs))))))
      (setq L  (* 4.0 R)
            pS (mapcar '- (car (car vs)) (mapcar '(lambda (x) (* L x)) d0))
            pE (mapcar '+ (car (last vs)) (mapcar '(lambda (x) (* L x)) dn))
            aS (angle C pS)
            aE (angle C pE)
            sw (- aS aE))
      (while (<= sw 0) (setq sw (+ sw (* 2 pi))))
      (setq n (max 2 (1+ (fix (/ sw (/ pi 18.0))))) k 0)
      (repeat (1+ n)
        (setq arco (cons (list (polar C (+ aE (* sw (/ k (float n)))) (* 6.0 R)) 0.0) arco) k (1+ k)))
      (append (list (list pS 0.0))
              (reverse (cons (list (car (last vs)) 0.0) (cdr (reverse vs))))
              (list (list pE 0.0))
              (reverse arco))))
)

(defun EDH:trazar (/ ult e)
  (setq ult (entlast))
  (setvar "CMDECHO" 1)
  (princ "\nTrace la polilinea de corte (Intro para terminar):")
  (command "_.PLINE")
  (while (> (getvar "CMDACTIVE") 0) (command pause))
  (setvar "CMDECHO" 0)
  (setq e (entlast))
  (if (and e (not (eq e ult)) (= (cdr (assoc 0 (entget e))) "LWPOLYLINE")) e)
)

(defun EDH:cortar (/ hts op cur trazo cajas c1 c2 C R vs exacto src reg reg2 A A2 a0 a1 a2 p1 p2 k n nc ns)
  (if (null (setq hts (EDH:sel-hatch "\nSeleccione los HATCH a cortar:")))
    (progn (princ "\nNo hay hatch.") (exit)))
  (initget "Seleccionar Trazar")
  (setq op (getkword "\nPolilinea de corte [Seleccionar/Trazar] <Seleccionar>: "))
  (if (= op "Trazar")
    (setq cur (EDH:trazar) trazo T)
    (setq cur (EDH:entsel-tipo "\nSeleccione la polilinea/linea de corte: "
                               "LWPOLYLINE,POLYLINE,LINE,ARC,CIRCLE,ELLIPSE,SPLINE")))
  (if (null cur) (progn (princ "\nSin polilinea de corte.") (exit)))
  (if (member cur hts) (setq hts (vl-remove cur hts)))
  ;; area de trabajo
  (setq cajas (cons (EDH:caja (vlax-ename->vla-object cur))
                    (mapcar '(lambda (e) (EDH:caja (vlax-ename->vla-object e))) hts))
        c1 (list (apply 'min (mapcar 'caar cajas)) (apply 'min (mapcar 'cadar cajas)))
        c2 (list (apply 'max (mapcar 'caadr cajas)) (apply 'max (mapcar '(lambda (b) (cadadr b)) cajas)))
        C  (mapcar '(lambda (a b) (/ (+ a b) 2.0)) c1 c2)
        R  (max 1.0 (/ (distance c1 c2) 2.0))
        vs (EDH:poligono-corte cur C R)
        ;; curva cerrada que no es LWPOLYLINE (circulo, elipse, spline...): se usa una copia exacta
        exacto (and (vlax-curve-isClosed (vlax-ename->vla-object cur))
                    (/= (cdr (assoc 0 (entget cur))) "LWPOLYLINE"))
        n 0 nc 0 ns 0)
  (foreach e hts
    (setq src (vlax-ename->vla-object e)
          a0  (EDH:area-obj src)
          reg (EDH:region-hatch e))
    (setq A nil)
    (if reg
      (setq A (if (and exacto (equal (caddr (vlax-curve-getStartPoint cur)) (vla-get-Elevation src) 1e-6))
                (EDH:tmp (vla-Copy (vlax-ename->vla-object cur)))
                (if (setq A (EDH:lwpoly vs (vla-get-Elevation src) T))
                  (EDH:tmp (vlax-ename->vla-object A))))))
    (if A
      (progn
        (setq A  (EDH:region-lazo (EDH:bloque src) (list (list (cons A nil))))
              A2 (if A (EDH:tmp (vla-Copy A)))
              reg2 (EDH:tmp (vla-Copy reg)))
        (if (and A A2 (EDH:boolean reg2 1 A) (EDH:boolean reg 2 A2))
          (progn
            (setq a1 (EDH:area-obj reg2) a2 (EDH:area-obj reg))
            (if (and (> a1 (* 1e-9 a0)) (> a2 (* 1e-9 a0)))
              (progn
                (setq p1 (EDH:piezas-region reg2) p2 (EDH:piezas-region reg))
                (if (setq k (EDH:reemplazar src (mapcar 'list (append p1 p2))))
                  (progn
                    (EDH:borrar src)
                    (setq n (1+ n) nc (+ nc k))
                    (princ (strcat "\n  Hatch cortado en " (itoa k) " partes."
                                   "  Area antes=" (rtos a0 2 3) "  despues=" (rtos (+ a1 a2) 2 3))))
                  (setq ns (1+ ns))))
              (setq ns (1+ ns))))
          (setq ns (1+ ns))))
      (setq ns (1+ ns)))
    (EDH:limpiar-tmp))
  (if (and trazo *EDH:BORRAR-TRAZO*) (entdel cur))
  (princ (strcat "\nListo: " (itoa n) " hatch cortado(s) -> " (itoa nc) " hatch."
                 (if (> ns 0) (strcat "\n" (itoa ns) " hatch sin cambios (la polilinea no los corta).") "")))
)

;;; ---------------- MODO 2: UNIR ----------------
(defun EDH:unir (/ e0 otros src reg r a0 pz n h)
  (if (null (setq e0 (EDH:entsel-tipo "\nSeleccione el HATCH principal (sus propiedades prevalecen): " "HATCH")))
    (exit))
  (if (EDH:capa-bloqueada e0) (progn (princ "\nEl hatch principal esta en una capa bloqueada.") (exit)))
  (setq otros (vl-remove e0 (EDH:sel-hatch "\nSeleccione los demas HATCH a unir:")))
  (if (null otros) (progn (princ "\nSe necesita al menos otro hatch.") (exit)))
  (setq src (vlax-ename->vla-object e0)
        a0  (EDH:area-obj src)
        reg (EDH:region-hatch e0)
        n   1)
  (if (null reg) (progn (princ "\nNo se pudo leer el contorno del hatch principal.") (exit)))
  (foreach e otros
    (setq a0 (+ a0 (EDH:area-obj (vlax-ename->vla-object e))))
    (if (and (setq r (EDH:region-hatch e)) (EDH:boolean reg 0 r))
      (setq n (1+ n))
      (progn (princ "\n  Un hatch no se pudo unir y se deja como estaba.")
             (setq otros (vl-remove e otros)))))
  (setq pz (EDH:piezas-region reg))
  (if (and pz (setq h (EDH:reemplazar src (list pz))))
    (progn
      (EDH:borrar src)
      (foreach e otros (entdel e))
      (princ (strcat "\nListo: " (itoa n) " hatch unidos -> 1"
                     (if (cdr pz) (strcat " (" (itoa (length pz)) " areas separadas)") "")
                     ".  Suma de areas antes=" (rtos a0 2 3))))
    (princ "\nNo se pudo crear el hatch unido. No se modifico nada."))
)

;;; ---------------- MODO 3: SEPARAR ----------------
(defun EDH:separar (/ hts src pz k n nn)
  (if (null (setq hts (EDH:sel-hatch "\nSeleccione los HATCH a separar:")))
    (progn (princ "\nNo hay hatch.") (exit)))
  (setq n 0 nn 0)
  (foreach e hts
    (setq src (vlax-ename->vla-object e)
          pz  (EDH:piezas-hatch e))
    (if (cdr pz)
      (if (setq k (EDH:reemplazar src (mapcar 'list pz)))
        (progn (EDH:borrar src) (setq n (1+ n) nn (+ nn k)))))
    (EDH:limpiar-tmp))
  (princ (strcat "\nListo: " (itoa n) " hatch separado(s) en " (itoa nn) " hatch."
                 (if (< n (length hts))
                   (strcat "\n" (itoa (- (length hts) n)) " hatch ya eran de una sola area (sin cambios).")
                   "")))
)

;;; ---------------- EJECUCION ----------------
(defun EDH:ejecutar (fn / *error* doc eco)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (defun *error* (msg)
    (EDH:limpiar-tmp)
    (if eco (setvar "CMDECHO" eco))
    (vla-EndUndoMark doc)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq eco (getvar "CMDECHO") *EDH:TMP* nil)
  (vla-StartUndoMark doc)
  (setvar "CMDECHO" 0)
  (apply fn nil)
  (EDH:limpiar-tmp)
  (setvar "CMDECHO" eco)
  (vla-EndUndoMark doc)
  (princ)
)

(defun c:EDH (/ op)
  (initget "Cortar Unir Separar")
  (setq op (getkword (strcat "\nEditar hatch [Cortar/Unir/Separar] <" *EDH:ULT* ">: ")))
  (if (null op) (setq op *EDH:ULT*))
  (setq *EDH:ULT* op)
  (cond
    ((= op "Cortar")  (EDH:ejecutar 'EDH:cortar))
    ((= op "Unir")    (EDH:ejecutar 'EDH:unir))
    ((= op "Separar") (EDH:ejecutar 'EDH:separar)))
  (princ)
)

(defun c:EDHC () (setq *EDH:ULT* "Cortar")  (EDH:ejecutar 'EDH:cortar))
(defun c:EDHU () (setq *EDH:ULT* "Unir")    (EDH:ejecutar 'EDH:unir))
(defun c:EDHS () (setq *EDH:ULT* "Separar") (EDH:ejecutar 'EDH:separar))

(princ "\nEditarHatch cargado. Comandos: EDH (menu), EDHC cortar, EDHU unir, EDHS separar.")
(princ)
