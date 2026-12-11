;;; ===========================================================================
;;;  BORDEINF.LSP  -  Borde inferior (envolvente inferior) de un conjunto de
;;;                   LINEAS y POLILINEAS (tambien ARCOS, SPLINES, ELIPSES,
;;;                   que se aproximan por tramos rectos).
;;;
;;;  Comando:  BORDEINF
;;;
;;;  Logica:
;;;   - Todos los objetos se descomponen en segmentos rectos (en planta, X-Y).
;;;   - Se recogen las abscisas X de todos los vertices y de todas las
;;;     intersecciones entre segmentos.
;;;   - Entre dos abscisas consecutivas ningun segmento se cruza, asi que el
;;;     segmento mas bajo en el punto medio es el mas bajo en todo el tramo.
;;;   - Se recorre desde el vertice de menor X hasta el de mayor X tomando
;;;     siempre el elemento que queda por debajo, y se dibuja una LWPOLYLINE
;;;     en la capa "BORDE_INFERIOR".
;;;   - Si hay huecos en X (zonas sin ningun elemento) se generan polilineas
;;;     separadas.
;;;
;;;  Trabaja en el SCU Universal (coordenadas WCS, vista en planta).
;;; ===========================================================================

(if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))

(vl-load-com)

(setq *bi-div* 16)          ; n. de tramos para aproximar cada arco/curva
(setq *bi-capa* "00-MTR-PERF")

;;; --- utilidades -----------------------------------------------------------

(defun bi:2d (p) (list (car p) (cadr p)))

;; segmento ordenado de izquierda a derecha
(defun bi:seg (p q)
  (setq p (bi:2d p) q (bi:2d q))
  (if (> (car p) (car q)) (list q p) (list p q))
)

(defun bi:mid (p q) (mapcar '(lambda (a b) (/ (+ a b) 2.0)) p q))

;; Descompone una entidad en segmentos rectos
(defun bi:segmentos (e / typ ep i j n p q m res len d)
  (setq typ (cdr (assoc 0 (entget e))))
  (cond
    ;; LINEA
    ((= typ "LINE")
     (setq res (list (bi:seg (cdr (assoc 10 (entget e)))
                             (cdr (assoc 11 (entget e))))))
    )
    ;; POLILINEAS (2D ligeras, 2D y 3D)
    ((member typ '("LWPOLYLINE" "POLYLINE"))
     (setq ep (vlax-curve-getEndParam e)
           i  0.0)
     (while (< i (- ep 1e-9))
       (setq j (min (+ i 1.0) ep)
             p (vlax-curve-getPointAtParam e i)
             q (vlax-curve-getPointAtParam e j)
             m (vlax-curve-getPointAtParam e (/ (+ i j) 2.0)))
       (if (and p q m)
         (if (< (distance (bi:2d m) (bi:mid (bi:2d p) (bi:2d q)))
                (* 1e-9 (max 1.0 (distance p q))))
           ;; tramo recto
           (setq res (cons (bi:seg p q) res))
           ;; tramo curvo (bulge): se subdivide
           (progn
             (setq n 1)
             (while (<= n *bi-div*)
               (setq m   (vlax-curve-getPointAtParam
                           e (+ i (* (- j i) (/ (float n) *bi-div*))))
                     res (cons (bi:seg p m) res)
                     p   m
                     n   (1+ n)))
           )
         )
       )
       (setq i j)
     )
    )
    ;; ARC, SPLINE, ELLIPSE ...: muestreo por longitud
    (T
     (setq len (vlax-curve-getDistAtParam e (vlax-curve-getEndParam e))
           d   (* 4 *bi-div*)
           n   1
           p   (vlax-curve-getStartPoint e))
     (while (<= n d)
       (setq q (if (= n d)
                 (vlax-curve-getEndPoint e)
                 (vlax-curve-getPointAtDist e (* len (/ (float n) d)))))
       (if q (setq res (cons (bi:seg p q) res) p q))
       (setq n (1+ n))
     )
    )
  )
  ;; quitar segmentos de longitud nula
  (vl-remove-if '(lambda (s) (< (distance (car s) (cadr s)) 1e-10)) res)
)

;; Y del segmento en la abscisa x (si es vertical devuelve su Y minima)
(defun bi:yat (s x / p q)
  (setq p (car s) q (cadr s))
  (if (< (- (car q) (car p)) *bi-fz*)
    (min (cadr p) (cadr q))
    (+ (cadr p)
       (* (- (cadr q) (cadr p)) (/ (- x (car p)) (- (car q) (car p)))))
  )
)

;; Segmento mas bajo que atraviesa la abscisa xm
(defun bi:masbajo (xm / best yb v)
  (foreach s *bi-segs*
    (if (and (< (caar s) xm) (> (caadr s) xm)
             (> (- (caadr s) (caar s)) *bi-fz*))
      (progn
        (setq v (bi:yat s xm))
        (if (or (null yb) (< v yb)) (setq yb v best s))
      )
    )
  )
  best
)

;; Y minima de todos los elementos que tocan la abscisa x
;; (incluye segmentos verticales que cuelgan por debajo)
(defun bi:ymin-en (x / y v)
  (foreach s *bi-segs*
    (if (and (<= (- (caar s) *bi-fz*) x) (<= x (+ (caadr s) *bi-fz*)))
      (progn
        (setq v (bi:yat s (max (caar s) (min x (caadr s)))))
        (if (or (null y) (< v y)) (setq y v))
      )
    )
  )
  y
)

;; Agrega un punto a la polilinea en curso evitando duplicados
(defun bi:add (pt)
  (if (or (null bi-pts) (> (distance pt (car bi-pts)) *bi-fz*))
    (setq bi-pts (cons pt bi-pts))
  )
)

;; Elimina vertices intermedios colineales (misma direccion)
(defun bi:limpia (l / r a b c)
  (if (< (length l) 3)
    l
    (progn
      (setq r (list (car l)) l (cdr l))
      (while (cadr l)
        (setq a (car r) b (car l) c (cadr l))
        (if (not
              (and
                (< (abs (- (* (- (car b) (car a)) (- (cadr c) (cadr b)))
                           (* (- (cadr b) (cadr a)) (- (car c) (car b)))))
                   (* 1e-9 (distance a b) (distance b c)))
                (> (+ (* (- (car b) (car a)) (- (car c) (car b)))
                      (* (- (cadr b) (cadr a)) (- (cadr c) (cadr b))))
                   0.0)))
          (setq r (cons b r))
        )
        (setq l (cdr l))
      )
      (reverse (cons (car l) r))
    )
  )
)

(defun bi:crea-capa ()
  (if (not (tblsearch "LAYER" *bi-capa*))
    (entmake (list '(0 . "LAYER")
                   '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord")
                   (cons 2 *bi-capa*)
                   '(70 . 0) '(62 . 1) '(6 . "Continuous")))
  )
)

(defun bi:polilinea (pts)
  (entmakex
    (append
      (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
            (cons 8 *bi-capa*)
            '(100 . "AcDbPolyline")
            (cons 90 (length pts)) '(70 . 0))
      (mapcar '(lambda (p) (cons 10 p)) pts)
    )
  )
)

;;; --- comando principal ----------------------------------------------------

(defun c:BORDEINF (/ *error* doc ss i segs xs lst a r s x xa xb xm
                     minx maxx miny maxy lastx bi-pts plines n)

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (defun *error* (msg)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (vla-EndUndoMark doc)
    (princ)
  )

  (princ "\nSeleccione lineas y polilineas: ")
  (if (setq ss (LOTE:ssget '((0 . "LINE,LWPOLYLINE,POLYLINE,ARC,SPLINE,ELLIPSE"))))
    (progn
      (vla-StartUndoMark doc)

      ;; 1. Segmentos
      (setq i 0 segs nil)
      (repeat (sslength ss)
        (setq segs (append (bi:segmentos (ssname ss i)) segs)
              i    (1+ i))
      )

      (if (null segs)
        (princ "\nNo hay segmentos validos.")
        (progn
          ;; tolerancia relativa al tamano del dibujo
          (setq minx (apply 'min (mapcar 'caar segs))
                maxx (apply 'max (mapcar 'caadr segs))
                miny (apply 'min (mapcar '(lambda (s) (min (cadar s) (cadadr s))) segs))
                maxy (apply 'max (mapcar '(lambda (s) (max (cadar s) (cadadr s))) segs)))
          (setq *bi-fz*   (* 1e-9 (max 1.0 (- maxx minx) (- maxy miny)))
                *bi-segs* segs)

          ;; 2. Abscisas de vertices
          (setq xs nil)
          (foreach s segs (setq xs (cons (caar s) (cons (caadr s) xs))))

          ;; 3. Abscisas de intersecciones
          (princ "\nCalculando intersecciones...")
          (setq lst segs)
          (while lst
            (setq a (car lst) lst (cdr lst))
            (foreach b lst
              (if (and
                    ;; descarte rapido por rangos en X e Y
                    (<= (caar b) (+ (caadr a) *bi-fz*))
                    (<= (caar a) (+ (caadr b) *bi-fz*))
                    (<= (min (cadar b) (cadadr b)) (+ (max (cadar a) (cadadr a)) *bi-fz*))
                    (<= (min (cadar a) (cadadr a)) (+ (max (cadar b) (cadadr b)) *bi-fz*))
                    (setq r (inters (car a) (cadr a) (car b) (cadr b) T)))
                (setq xs (cons (car r) xs))
              )
            )
          )

          ;; 4. Ordenar y depurar abscisas
          (setq xs (vl-sort xs '<) lst nil)
          (foreach x xs
            (if (or (null lst) (> (- x (car lst)) *bi-fz*))
              (setq lst (cons x lst)))
          )
          (setq xs (reverse lst))

          ;; 5. Barrido de izquierda (X min) a derecha (X max)
          (setq bi-pts nil plines nil lastx nil)
          (while (cadr xs)
            (setq xa (car xs)
                  xb (cadr xs)
                  xm (/ (+ xa xb) 2.0)
                  xs (cdr xs))
            (if (setq s (bi:masbajo xm))
              (progn
                (bi:add (list xa (bi:ymin-en xa)))
                (bi:add (list xa (bi:yat s xa)))
                (bi:add (list xb (bi:yat s xb)))
                (setq lastx xb)
              )
              ;; hueco: cerrar la polilinea en curso
              (if bi-pts
                (progn
                  (bi:add (list lastx (bi:ymin-en lastx)))
                  (setq plines (cons (reverse bi-pts) plines) bi-pts nil)
                )
              )
            )
          )
          (if bi-pts
            (progn
              (bi:add (list lastx (bi:ymin-en lastx)))
              (setq plines (cons (reverse bi-pts) plines))
            )
          )

          ;; 6. Dibujar
          (bi:crea-capa)
          (setq n 0)
          (foreach pl (reverse plines)
            (setq pl (bi:limpia pl))
            (if (>= (length pl) 2)
              (progn (bi:polilinea pl) (setq n (1+ n)))
            )
          )
          (princ (strcat "\nBorde inferior creado: " (itoa n)
                         " polilinea(s) en la capa \"" *bi-capa* "\"."))
        )
      )
      (vla-EndUndoMark doc)
    )
  )
  (princ)
)

(princ "\nBORDEINF cargado. Escriba BORDEINF para ejecutar.")
(princ)
