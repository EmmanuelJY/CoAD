;;; ===========================================================================
;;;  GuiaLados.lsp  (v1)
;;;  Comando: GUIALADOS
;;;
;;;  Agrega lineas guia a los lados izquierdo y derecho de cada polilinea:
;;;
;;;    1. Ubica los puntos colineales que forman el lado IZQUIERDO y el lado
;;;       DERECHO de la polilinea (tramos exteriores con pendiente mayor a 45°,
;;;       verticales o inclinados, tomados del contorno exterior).
;;;    2. De cada lado elige el punto de MENOR ordenada (Y).
;;;    3. Desde ese punto traza hacia afuera una horizontal de 0.50 unidades y
;;;       luego una vertical de 10 unidades hacia arriba (una sola polilinea).
;;;
;;;         Izquierda                         Derecha
;;;          |                                      |
;;;          | 10.00                          10.00 |
;;;          |                                      |
;;;          +----* (punto mas bajo)  (punto mas bajo) *----+
;;;           0.50                                    0.50
;;;
;;;  Los escalones internos (como el pie de los perfiles) no influyen, porque
;;;  solo se consideran los tramos del contorno exterior.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuracion --------------------------------------------------------
(setq *GL-HORIZ* 0.50)     ; longitud de la horizontal hacia afuera
(setq *GL-VERT*  10.0)     ; longitud de la vertical hacia arriba
(setq *GL-CAPA*  "00-MTR") ; capa de las guias (se crea si no existe);
                           ; use nil para dibujar en la capa actual
(setq *GL-TOL*   1e-4)     ; tolerancia para puntos colineales

;; ---- Utilidades -----------------------------------------------------------

;; Vertices de la polilinea (2D, en coordenadas del objeto / WCS)
(defun _gl-vertices (ent / ep i p lst)
  (setq ep (fix (+ (vlax-curve-getEndParam ent) 0.5))
        i  0)
  (while (<= i ep)
    (if (setq p (vlax-curve-getPointAtParam ent i))
      (setq lst (cons (list (car p) (cadr p)) lst)))
    (setq i (1+ i)))
  (reverse lst)
)

;; Producto cruz (o->a) x (o->b)
(defun _gl-cruz (o a b)
  (- (* (- (car a) (car o)) (- (cadr b) (cadr o)))
     (* (- (cadr a) (cadr o)) (- (car b) (car o))))
)

;; Quita duplicados de una lista de puntos ya ordenada
(defun _gl-unicos (pts / r)
  (foreach p pts
    (if (not (and r (equal p (car r) *GL-TOL*)))
      (setq r (cons p r))))
  (reverse r)
)

;; Una cadena del casco convexo (algoritmo "monotone chain")
(defun _gl-cadena (pts / st)
  (foreach p pts
    (while (and (cdr st) (<= (_gl-cruz (cadr st) (car st) p) 1e-12))
      (setq st (cdr st)))
    (setq st (cons p st)))
  (reverse st)
)

(defun _gl-sin-ultimo (l) (reverse (cdr (reverse l))))

;; Contorno exterior (casco convexo) en sentido antihorario
(defun _gl-casco (pts / inf sup)
  (setq pts (_gl-unicos
              (vl-sort pts
                '(lambda (a b)
                   (if (equal (car a) (car b) *GL-TOL*)
                     (< (cadr a) (cadr b))
                     (< (car a) (car b)))))))
  (if (< (length pts) 3)
    nil
    (progn
      (setq inf (_gl-cadena pts)
            sup (_gl-cadena (reverse pts)))
      (append (_gl-sin-ultimo inf) (_gl-sin-ultimo sup))))
)

;; T si p esta sobre el segmento a-b (colineal y dentro del tramo)
(defun _gl-en-tramo (p a b / len t0)
  (setq len (distance a b))
  (and (> len *GL-TOL*)
       (< (/ (abs (_gl-cruz a b p)) len) *GL-TOL*)
       (setq t0 (/ (+ (* (- (car p) (car a)) (- (car b) (car a)))
                      (* (- (cadr p) (cadr a)) (- (cadr b) (cadr a))))
                   (* len len)))
       (>= t0 (- *GL-TOL*))
       (<= t0 (+ 1.0 *GL-TOL*)))
)

;; Elige el punto mas bajo; si empatan, el mas exterior (lado -1 izq, 1 der)
(defun _gl-mas-bajo (pts lado / best)
  (foreach p pts
    (if (or (null best)
            (< (cadr p) (- (cadr best) *GL-TOL*))
            (and (equal (cadr p) (cadr best) *GL-TOL*)
                 (if (= lado -1) (< (car p) (car best)) (> (car p) (car best)))))
      (setq best p)))
  best
)

;; Devuelve (PuntoIzq PuntoDer) de una polilinea (cualquiera puede ser nil)
(defun _gl-puntos-lados (ent / verts casco n i a b dx dy izq der)
  (setq verts (_gl-vertices ent)
        casco (_gl-casco verts))
  (if casco
    (progn
      (setq n (length casco) i 0)
      (while (< i n)
        (setq a  (nth i casco)
              b  (nth (rem (1+ i) n) casco)
              dx (- (car b) (car a))
              dy (- (cadr b) (cadr a)))
        (if (> (abs dy) (abs dx))          ; tramo lateral (pendiente > 45°)
          ;; Puntos colineales: todos los vertices que caen sobre el tramo
          (foreach p verts
            (if (_gl-en-tramo p a b)
              (if (< dy 0.0)               ; antihorario: baja = lado izquierdo
                (setq izq (cons p izq))
                (setq der (cons p der))))))
        (setq i (1+ i)))
      (list (_gl-mas-bajo izq -1) (_gl-mas-bajo der 1)))
  )
)

(defun _gl-capa (nom)
  (if (and nom (not (tblsearch "LAYER" nom)))
    (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord") (cons 2 nom)
                   '(70 . 0) '(62 . 7) '(6 . "Continuous"))))
)

;; Dibuja la guia: p -> horizontal hacia afuera -> vertical hacia arriba
(defun _gl-guia (p lado elev / x1 p2 p3)
  (setq x1 (+ (car p) (* lado *GL-HORIZ*))
        p2 (list x1 (cadr p))
        p3 (list x1 (+ (cadr p) *GL-VERT*)))
  (entmakex
    (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
          (cons 8 (if *GL-CAPA* *GL-CAPA* (getvar "CLAYER")))
          '(100 . "AcDbPolyline") '(90 . 3) '(70 . 0) (cons 38 elev)
          (cons 10 p) (cons 10 p2) (cons 10 p3)))
)

;; ---- Comando principal ----------------------------------------------------
(defun c:GUIALADOS ( / *error* doc filtro ss i ent res elev nOk)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  ;; No seleccionar las guias ya dibujadas (si tienen capa propia)
  (setq filtro '((0 . "LWPOLYLINE,POLYLINE")))
  (if *GL-CAPA*
    (setq filtro (append filtro
                         (list '(-4 . "<NOT") (cons 8 *GL-CAPA*) '(-4 . "NOT>")))))

  (princ "\nSeleccione las polilineas: ")
  (if (setq ss (ssget filtro))
    (progn
      (vla-StartUndoMark doc)
      (_gl-capa *GL-CAPA*)
      (setq i 0 nOk 0)
      (repeat (sslength ss)
        (setq ent  (ssname ss i)
              elev (caddr (vlax-curve-getStartPoint ent))
              res  (_gl-puntos-lados ent))
        (if (car res)  (progn (_gl-guia (car res)  -1 elev) (setq nOk (1+ nOk))))
        (if (cadr res) (progn (_gl-guia (cadr res)  1 elev) (setq nOk (1+ nOk))))
        (setq i (1+ i)))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- Polilineas: " (itoa (sslength ss))
                     "  |  Guias creadas: " (itoa nOk) " ---"))
    )
    (princ "\nNo se selecciono nada.")
  )
  (princ)
)

(princ "\nGuiaLados v1 cargado. Escriba GUIALADOS para ejecutar.")
(princ)
