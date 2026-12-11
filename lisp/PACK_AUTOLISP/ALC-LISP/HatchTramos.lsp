;;; ======================================================================
;;;  HatchTramos.lsp  -  Comando: HTN
;;; ----------------------------------------------------------------------
;;;  Crea sombreados (HATCH) entre un borde superior y uno inferior,
;;;  partidos en tramos por lineas de corte verticales u oblicuas.
;;;
;;;   - Borde superior : polilineas/lineas en capa AIR.A3-TN
;;;                      (una o varias; se encadenan de izquierda a derecha)
;;;   - Borde inferior : polilineas/lineas en capa BORDE_INFERIOR
;;;   - Limites laterales: X minima y X maxima del borde superior
;;;   - Cortes          : lineas/polilineas de las capas 00-MTR y MUROS
;;;       * Segmentos verticales u oblicuos (inclinacion >= *HTN:ANG-MIN*):
;;;         se prolongan sobre su propia direccion hasta los bordes del area,
;;;         asi que basta con que "toquen" o apunten al area (marcas cortas).
;;;       * Segmentos casi horizontales de MUROS: se usan tal como estan
;;;         dibujados (p.ej. corona o base de un muro).
;;;       * Segmentos casi horizontales de 00-MTR: se ignoran.
;;;   - Interior de muros: si un muro es una polilinea cerrada, su interior
;;;     no se sombrea (ver *HTN:OMITIR-MUROS*).
;;;
;;;  Uso: APPLOAD -> HatchTramos.lsp  ->  escribir HTN
;;;  Supuesto: dibujo en el SCU Universal. Arcos aproximados con 16 tramos.
;;; ======================================================================

(vl-load-com)

;;; ---------------- CONFIGURACION ----------------
(setq *HTN:CAPA-SUP*     "BORDE_SUPERIOR")
(setq *HTN:CAPA-INF*     "BORDE_INFERIOR")
(setq *HTN:CAPA-MTR*     "00-MTR")
(setq *HTN:CAPA-MUROS*   "MUROS")
(setq *HTN:CAPA-HATCH*   "00-CORTE")    ; nil = capa actual, o p.ej. "HATCH-AREAS"
(setq *HTN:ANG-MIN*      15.0)   ; inclinacion minima (grados sobre la horizontal)
                                 ; para que un segmento se use como corte prolongado
(setq *HTN:EXT-MAX*      5.0)    ; distancia maxima de una marca al area, en
                                 ; multiplos de su propia longitud
(setq *HTN:OMITIR-MUROS* T)      ; T = no sombrear el interior de muros cerrados
(setq *HTN:TOL*          1e-6)   ; tolerancia para cadenas
(setq *HTN:TOLG*         1e-5)   ; tolerancia para fusionar nodos/intersecciones
(setq *HTN:KEEP*         nil)    ; nil = no conservar contornos (polilineas)
                                 ; T   = conservarlos
;;; El patron, escala y angulo se toman de los valores por defecto de AutoCAD
;;; (variables HPNAME, HPSCALE, HPANG: los mismos que usa el comando HATCH).

;;; ---------------- PATRON / HATCH ----------------
(defun HTN:patron-def (/ p)
  (setq p (strcase (getvar "HPNAME")))
  (if (or (= p "") (= p ".") (= (substr p 1 1) "_")) "ANSI31" p)
)

(defun HTN:nuevo-hatch (spc pat asoc / h)
  (setq h (vl-catch-all-apply 'vla-AddHatch
            (list spc acHatchPatternTypePreDefined pat asoc)))
  (if (vl-catch-all-error-p h)
    (setq h (vla-AddHatch spc acHatchPatternTypeCustomDefined pat asoc))
  )
  h
)

;;; ---------------- UTILIDADES ----------------
(defun HTN:esc (s / r)
  (setq r "")
  (foreach c (vl-string->list s)
    (if (member c (vl-string->list "#@.*?~[]-,`"))
      (setq r (strcat r "`"))
    )
    (setq r (strcat r (chr c)))
  )
  r
)

(defun HTN:v- (a b) (list (- (car a) (car b)) (- (cadr a) (cadr b))))
(defun HTN:cr (a b) (- (* (car a) (cadr b)) (* (cadr a) (car b))))
(defun HTN:dot (a b) (+ (* (car a) (car b)) (* (cadr a) (cadr b))))
(defun HTN:en (a d s) (list (+ (car a) (* s (car d))) (+ (cadr a) (* s (cadr d)))))

;;; Ordena numeros y elimina repetidos dentro de tolerancia
(defun HTN:unicos (l tol / res)
  (foreach x (vl-sort l '<)
    (if (or (null res) (> (- x (car res)) tol))
      (setq res (cons x res))
    )
  )
  (reverse res)
)

;;; Quita el elemento i de una lista
(defun HTN:quitar (l i / k)
  (setq k -1)
  (vl-remove-if '(lambda (x) (= (setq k (1+ k)) i)) l)
)

;;; Lista de puntos de una curva (LINE / LWPOLYLINE / POLYLINE), densificando arcos
(defun HTN:pts (e / ed ps pe i j pa pb pm pts k n)
  (setq ed (entget e))
  (if (= (cdr (assoc 0 ed)) "LINE")
    (list (cdr (assoc 10 ed)) (cdr (assoc 11 ed)))
    (progn
      (setq ps (vlax-curve-getStartParam e)
            pe (vlax-curve-getEndParam e)
            i  ps
      )
      (while (< i (- pe 1e-9))
        (setq j  (min pe (1+ i))
              pa (vlax-curve-getPointAtParam e i)
              pb (vlax-curve-getPointAtParam e j)
              pm (vlax-curve-getPointAtParam e (/ (+ i j) 2.0))
              pts (cons pa pts)
        )
        (if (> (distance pm (mapcar '(lambda (u v) (/ (+ u v) 2.0)) pa pb)) 1e-6)
          (progn
            (setq n 16 k 1)
            (repeat (1- n)
              (setq pts (cons (vlax-curve-getPointAtParam e (+ i (* k (/ (- j i) (float n))))) pts)
                    k   (1+ k)
              )
            )
          )
        )
        (setq i j)
      )
      (reverse (cons (vlax-curve-getEndPoint e) pts))
    )
  )
)

(defun HTN:pts2d (e) (mapcar '(lambda (p) (list (car p) (cadr p))) (HTN:pts e)))

;;; Une varias curvas en una cadena 2D de izquierda a derecha.
;;; Devuelve (lista-de-puntos . traslape-maximo)
(defun HTN:cadena (ents / tr pts res ov)
  (foreach e ents
    (setq pts (HTN:pts2d e))
    (if (> (car (car pts)) (car (last pts))) (setq pts (reverse pts)))
    (setq tr (cons pts tr))
  )
  (setq tr (vl-sort tr '(lambda (u v) (< (caar u) (caar v)))))
  (setq ov 0.0)
  (foreach pts tr
    (if res (setq ov (max ov (- (car (car res)) (car (car pts))))))
    (foreach p pts
      (if (or (null res) (> (distance p (car res)) *HTN:TOL*))
        (setq res (cons p res))
      )
    )
  )
  (cons (reverse res) ov)
)

;;; Interseccion del segmento p1-p2 con la vertical X=xc
(defun HTN:inter (p1 p2 xc / dx)
  (setq dx (- (car p2) (car p1)))
  (if (< (abs dx) 1e-12)
    (list xc (cadr p2))
    (list xc (+ (cadr p1) (* (- xc (car p1)) (/ (- (cadr p2) (cadr p1)) dx))))
  )
)

;;; Recorte de un poligono contra el semiplano X>=xc (s=1) o X<=xc (s=-1)
(defun HTN:clip (poly xc s / out prev inP inC)
  (setq prev (last poly))
  (foreach cur poly
    (setq inC (>= (* s (- (car cur) xc)) -1e-9)
          inP (>= (* s (- (car prev) xc)) -1e-9)
    )
    (cond
      ((and inC inP) (setq out (cons cur out)))
      (inC (setq out (cons cur (cons (HTN:inter prev cur xc) out))))
      (inP (setq out (cons (HTN:inter prev cur xc) out)))
    )
    (setq prev cur)
  )
  (reverse out)
)

;;; Elimina vertices repetidos y colineales de un poligono cerrado
(defun HTN:limpiar (poly / res i n p0 p1 p2 d1 d2)
  (foreach p poly
    (if (or (null res) (> (distance p (car res)) 1e-6)) (setq res (cons p res)))
  )
  (setq res (reverse res))
  (if (and (cdr res) (< (distance (car res) (last res)) 1e-6)) (setq res (cdr res)))
  (setq i 0)
  (while (and (> (length res) 3) (< i (length res)))
    (setq n  (length res)
          p0 (nth (rem (+ i n -1) n) res)
          p1 (nth i res)
          p2 (nth (rem (1+ i) n) res)
          d1 (distance p0 p1)
          d2 (distance p1 p2)
    )
    (if (or (< d1 1e-6) (< d2 1e-6)
            (<= (abs (- (* (- (car p1) (car p0)) (- (cadr p2) (cadr p1)))
                        (* (- (cadr p1) (cadr p0)) (- (car p2) (car p1)))))
                (* 1e-9 d1 d2)))
      (setq res (HTN:quitar res i)
            i   (max 0 (1- i)))
      (setq i (1+ i))
    )
  )
  res
)

;;; Area con signo (positiva = antihoraria)
(defun HTN:area (pl / s prev)
  (setq s 0.0 prev (last pl))
  (foreach p pl
    (setq s (+ s (- (* (car prev) (cadr p)) (* (car p) (cadr prev))))
          prev p)
  )
  (/ s 2.0)
)

;;; Punto dentro de poligono (rayo)
(defun HTN:dentro (p poly / c prev x y)
  (setq x (car p) y (cadr p) prev (last poly))
  (foreach cur poly
    (if (/= (> (cadr cur) y) (> (cadr prev) y))
      (if (< x (+ (car cur) (/ (* (- y (cadr cur)) (- (car prev) (car cur)))
                               (- (cadr prev) (cadr cur)))))
        (setq c (not c))
      )
    )
    (setq prev cur)
  )
  c
)

;;; Segmentos consecutivos de una lista de puntos
(defun HTN:segs (pts / res)
  (while (cadr pts)
    (if (> (distance (car pts) (cadr pts)) *HTN:TOLG*)
      (setq res (cons (list (car pts) (cadr pts)) res))
    )
    (setq pts (cdr pts))
  )
  (reverse res)
)

;;; ---------------- CORTES ----------------
;;; Prolonga el segmento a-b sobre su recta hasta los bordes del area R.
;;; Devuelve la(s) porcion(es) de la recta dentro de R que se traslapan con
;;; el segmento, o la mas cercana si el segmento queda fuera (marca corta).
(defun HTN:prolongar (a b R / d1 L c d2 den w s u lst iv res e best bg gap s0 s1)
  (setq d1 (HTN:v- b a) L (distance a b) e (/ *HTN:TOLG* L) c (last R))
  (foreach d R
    (setq d2 (HTN:v- d c) den (HTN:cr d1 d2))
    (if (> (abs den) (* 1e-12 L (max (distance c d) 1e-12)))
      (progn
        (setq w (HTN:v- c a)
              s (/ (HTN:cr w d2) den)
              u (/ (HTN:cr w d1) den))
        (if (and (>= u -1e-9) (<= u (+ 1 1e-9))) (setq lst (cons s lst)))
      )
    )
    (setq c d)
  )
  (setq lst (HTN:unicos lst e))
  (while (cadr lst)
    (setq s0 (car lst) s1 (cadr lst))
    (if (HTN:dentro (HTN:en a d1 (/ (+ s0 s1) 2.0)) R)
      (setq iv (cons (list s0 s1) iv))
    )
    (setq lst (cdr lst))
  )
  (foreach i iv
    (if (and (< (car i) (- 1 e)) (> (cadr i) e)) (setq res (cons i res)))
  )
  (if (null res)
    (foreach i iv
      (setq gap (max (- (car i) 1.0) (- (cadr i))))
      (if (or (null bg) (< gap bg)) (setq bg gap best i))
    )
  )
  (if (and (null res) best (<= bg *HTN:EXT-MAX*)) (setq res (list best)))
  (mapcar '(lambda (i) (list (HTN:en a d1 (car i)) (HTN:en a d1 (cadr i)))) res)
)

;;; ---------------- GRAFO PLANO ----------------
;;; Parametros (0..1) sobre p1-p2 donde lo corta / toca el segmento p3-p4
(defun HTN:ts (p1 p2 p3 p4 / d1 d2 L1 L2 den w tt uu e1 e2 res)
  (setq d1 (HTN:v- p2 p1) d2 (HTN:v- p4 p3) L1 (distance p1 p2) L2 (distance p3 p4))
  (if (and (> L1 *HTN:TOLG*) (> L2 *HTN:TOLG*))
    (progn
      (setq den (HTN:cr d1 d2) w (HTN:v- p3 p1) e1 (/ *HTN:TOLG* L1) e2 (/ *HTN:TOLG* L2))
      (if (> (abs den) (* 1e-9 L1 L2))
        (progn
          (setq tt (/ (HTN:cr w d2) den) uu (/ (HTN:cr w d1) den))
          (if (and (>= tt (- e1)) (<= tt (+ 1 e1)) (>= uu (- e2)) (<= uu (+ 1 e2)))
            (setq res (list (max 0.0 (min 1.0 tt))))
          )
        )
        ;; paralelos: si son colineales, proyectar extremos
        (if (< (abs (/ (HTN:cr w d1) L1)) *HTN:TOLG*)
          (foreach q (list p3 p4)
            (setq tt (/ (HTN:dot (HTN:v- q p1) d1) (* L1 L1)))
            (if (and (> tt (- e1)) (< tt (+ 1 e1)))
              (setq res (cons (max 0.0 (min 1.0 tt)) res))
            )
          )
        )
      )
    )
  )
  res
)

(defun HTN:pt (i) (cdr (assoc i *HTN:N*)))

(defun HTN:nodo (p / r)
  (foreach nd *HTN:N*
    (if (and (null r) (< (distance p (cdr nd)) *HTN:TOLG*)) (setq r (car nd)))
  )
  (if (null r)
    (setq r (setq *HTN:NC* (1+ *HTN:NC*))
          *HTN:N* (cons (cons r p) *HTN:N*))
  )
  r
)

(defun HTN:enlazar (i j / a)
  (setq a (assoc i *HTN:ADJ*))
  (cond
    ((null a) (setq *HTN:ADJ* (cons (list i j) *HTN:ADJ*)))
    ((not (member j (cdr a)))
     (setq *HTN:ADJ* (subst (cons i (cons j (cdr a))) a *HTN:ADJ*)))
  )
)

(defun HTN:arista (i j)
  (if (/= i j) (progn (HTN:enlazar i j) (HTN:enlazar j i)))
)

;;; Construye el grafo partiendo cada segmento en todas sus intersecciones
(defun HTN:grafo (segs / bbs s o ts L prev k tg)
  (setq *HTN:N* nil *HTN:NC* 0 *HTN:ADJ* nil tg *HTN:TOLG*)
  (setq bbs
    (mapcar
      '(lambda (s)
         (list s
               (- (min (caar s) (caadr s)) tg) (- (min (cadar s) (cadadr s)) tg)
               (+ (max (caar s) (caadr s)) tg) (+ (max (cadar s) (cadadr s)) tg)))
      segs))
  (foreach bs bbs
    (setq s (car bs) ts (list 0.0 1.0) L (distance (car s) (cadr s)))
    (foreach bo bbs
      (if (and (not (eq bs bo))
               (<= (nth 1 bs) (nth 3 bo)) (<= (nth 1 bo) (nth 3 bs))
               (<= (nth 2 bs) (nth 4 bo)) (<= (nth 2 bo) (nth 4 bs)))
        (setq o (car bo) ts (append (HTN:ts (car s) (cadr s) (car o) (cadr o)) ts))
      )
    )
    (setq prev nil)
    (foreach tt (HTN:unicos ts (/ *HTN:TOLG* L))
      (setq k (HTN:nodo (HTN:en (car s) (HTN:v- (cadr s) (car s)) tt)))
      (if prev (HTN:arista prev k))
      (setq prev k)
    )
  )
)

;;; Elimina ramas sueltas (nodos con una sola conexion)
(defun HTN:podar (/ cambio a b)
  (setq cambio T)
  (while cambio
    (setq cambio nil)
    (foreach k (mapcar 'car *HTN:ADJ*)
      (setq a (assoc k *HTN:ADJ*))
      (if (and a (< (length (cdr a)) 2))
        (progn
          (setq cambio T *HTN:ADJ* (vl-remove a *HTN:ADJ*))
          (foreach m (cdr a)
            (setq b (assoc m *HTN:ADJ*))
            (if b (setq *HTN:ADJ* (subst (cons m (vl-remove k (cdr b))) b *HTN:ADJ*)))
          )
        )
      )
    )
  )
)

;;; Siguiente nodo al recorrer una cara (giro mas cerrado a la izquierda)
(defun HTN:sig (u v / pv ain bd best d)
  (setq pv (HTN:pt v) ain (angle pv (HTN:pt u)))
  (foreach w (cdr (assoc v *HTN:ADJ*))
    (setq d (- ain (angle pv (HTN:pt w))))
    (if (<= d 1e-12) (setq d (+ d (* 2 pi))))
    (if (or (null bd) (< d bd)) (setq bd d best w))
  )
  best
)

(defun HTN:visto (u v) (member v (cdr (assoc u *HTN:VIS*))))
(defun HTN:marcar (u v / a)
  (setq a (assoc u *HTN:VIS*))
  (if a
    (setq *HTN:VIS* (subst (cons u (cons v (cdr a))) a *HTN:VIS*))
    (setq *HTN:VIS* (cons (list u v) *HTN:VIS*))
  )
)

;;; Recorre todas las caras cerradas del grafo (solo las antihorarias)
(defun HTN:caras (/ caras u v u0 cara w k)
  (setq *HTN:VIS* nil)
  (foreach a *HTN:ADJ*
    (setq u0 (car a))
    (foreach v0 (cdr a)
      (if (not (HTN:visto u0 v0))
        (progn
          (setq u u0 v v0 cara nil k 0)
          (while (and (or (= k 0) (not (and (= u u0) (= v v0)))) (< k 100000))
            (HTN:marcar u v)
            (setq cara (cons (HTN:pt u) cara)
                  w    (HTN:sig u v)
                  u    v
                  v    w
                  k    (1+ k))
          )
          (setq cara (reverse cara))
          (if (> (HTN:area cara) 1e-8) (setq caras (cons cara caras)))
        )
      )
    )
  )
  caras
)

;;; Punto interior de una cara antihoraria (junto a su lado mas largo)
(defun HTN:pto-int (cara / prev bl a b l)
  (setq prev (last cara) bl 0.0)
  (foreach p cara
    (if (> (setq l (distance prev p)) bl) (setq bl l a prev b p))
    (setq prev p)
  )
  (HTN:en (mapcar '(lambda (x y) (/ (+ x y) 2.0)) a b)
          (list (- (/ (- (cadr b) (cadr a)) bl)) (/ (- (car b) (car a)) bl))
          (min 1e-3 (* 1e-3 bl)))
)

(defun HTN:centro-x (cara) (/ (apply '+ (mapcar 'car cara)) (length cara)))

;;; Crea LWPOLYLINE cerrada
(defun HTN:lwpoly (pts lay)
  (entmakex
    (append
      (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 lay)
            '(100 . "AcDbPolyline") (cons 90 (length pts)) '(70 . 1))
      (mapcar '(lambda (p) (cons 10 p)) pts)
    )
  )
)

;;; ======================================================================
(defun c:HTN (/ *error* doc spc ss i e lay sup inf cor muros psup pinf xmin xmax
                R poly segs ncor pts p1 p2 ang caras pi0 pl obj h res lay-h keep
                n atot ar pat esc ang0 tmp)

  (defun *error* (msg)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*")))
      (princ (strcat "\nError: " msg))
    )
    (if doc (vla-EndUndoMark doc))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (setq spc (if (= (vla-get-ActiveSpace doc) acModelSpace)
              (vla-get-ModelSpace doc)
              (vla-get-PaperSpace doc)
            )
  )

  (princ (strcat "\nSeleccione bordes (" *HTN:CAPA-SUP* ", " *HTN:CAPA-INF*
                 ") y cortes (" *HTN:CAPA-MTR* ", " *HTN:CAPA-MUROS* "):"))
  (setq ss (ssget (list '(0 . "LINE,LWPOLYLINE,POLYLINE")
                        (cons 8 (strcat (HTN:esc *HTN:CAPA-SUP*) ","
                                        (HTN:esc *HTN:CAPA-INF*) ","
                                        (HTN:esc *HTN:CAPA-MTR*) ","
                                        (HTN:esc *HTN:CAPA-MUROS*))))))
  (setq keep *HTN:KEEP*)
  (if (null ss) (progn (princ "\nNada seleccionado.") (exit)))

  ;; Clasificar por capa
  (setq i 0)
  (repeat (sslength ss)
    (setq e   (ssname ss i)
          lay (strcase (cdr (assoc 8 (entget e))))
          i   (1+ i)
    )
    (cond
      ((= lay (strcase *HTN:CAPA-SUP*)) (setq sup (cons e sup)))
      ((= lay (strcase *HTN:CAPA-INF*)) (setq inf (cons e inf)))
      ((= lay (strcase *HTN:CAPA-MTR*)) (setq cor (cons (cons e nil) cor)))
      ((= lay (strcase *HTN:CAPA-MUROS*)) (setq cor (cons (cons e T) cor)))
    )
  )
  (if (null sup) (progn (princ (strcat "\nNo hay borde superior en capa " *HTN:CAPA-SUP* ".")) (exit)))
  (if (null inf) (progn (princ (strcat "\nNo hay borde inferior en capa " *HTN:CAPA-INF* ".")) (exit)))

  ;; Cadenas reales de los bordes
  (setq tmp (HTN:cadena sup) psup (car tmp))
  (if (> (cdr tmp) 1e-3)
    (princ (strcat "\nAviso: hay polilineas de " *HTN:CAPA-SUP* " que se traslapan en X ("
                   (rtos (cdr tmp) 2 3) "). Revise que no haya elementos duplicados."))
  )
  (setq tmp (HTN:cadena inf) pinf (car tmp))
  (if (> (cdr tmp) 1e-3)
    (princ (strcat "\nAviso: hay polilineas de " *HTN:CAPA-INF* " que se traslapan en X ("
                   (rtos (cdr tmp) 2 3) "). Revise que no haya elementos duplicados."))
  )
  (setq xmin (apply 'min (mapcar 'car psup))
        xmax (apply 'max (mapcar 'car psup))
  )
  (if (< (- xmax xmin) *HTN:TOL*)
    (progn (princ "\nEl borde superior no tiene desarrollo horizontal.") (exit))
  )
  (if (> (car (car pinf)) xmin)
    (progn
      (setq pinf (cons (list xmin (cadr (car pinf))) pinf))
      (princ "\nAviso: el borde inferior no llega al limite izquierdo; se prolonga horizontalmente.")
    )
  )
  (if (< (car (last pinf)) xmax)
    (progn
      (setq pinf (append pinf (list (list xmax (cadr (last pinf))))))
      (princ "\nAviso: el borde inferior no llega al limite derecho; se prolonga horizontalmente.")
    )
  )

  ;; Area total R: superior (izq->der) + inferior (der->izq), recortada lateralmente
  (setq poly (append psup (reverse pinf))
        R    (HTN:limpiar (HTN:clip (HTN:clip poly xmin 1) xmax -1))
  )
  (if (< (HTN:area R) 0) (setq R (reverse R)))
  (setq segs (HTN:segs (append R (list (car R)))))

  ;; Cortes: verticales/oblicuos prolongados; horizontales de MUROS tal cual
  (setq ncor 0)
  (foreach c cor
    (foreach sg (HTN:segs (HTN:pts2d (car c)))
      (setq p1  (car sg) p2 (cadr sg)
            ang (* (/ 180.0 pi) (atan (abs (- (cadr p2) (cadr p1))) (abs (- (car p2) (car p1))))))
      (cond
        ((>= ang *HTN:ANG-MIN*)
         (setq tmp (HTN:prolongar p1 p2 R))
         (if tmp (setq segs (append segs tmp) ncor (1+ ncor))))
        ((cdr c)
         (setq segs (append segs (list sg))))
      )
    )
    ;; muros cerrados: guardar contorno para no sombrear su interior
    (if (cdr c)
      (progn
        (setq tmp (HTN:pts2d (car c)))
        (if (and (> (length tmp) 3) (< (distance (car tmp) (last tmp)) *HTN:TOLG*))
          (setq muros (cons tmp muros))
        )
      )
    )
  )

  ;; Grafo plano -> caras
  (princ "\nCalculando tramos...")
  (HTN:grafo segs)
  (HTN:podar)
  (setq caras
    (vl-remove-if-not
      (function
        (lambda (cf / q)
          (setq q (HTN:pto-int cf))
          (and (HTN:dentro q R)
               (not (and *HTN:OMITIR-MUROS*
                         (vl-some (function (lambda (m) (HTN:dentro q m))) muros))))))
      (HTN:caras)))
  (setq caras (vl-sort caras (function (lambda (a b) (< (HTN:centro-x a) (HTN:centro-x b))))))

  ;; Opciones
  (setq pat  (HTN:patron-def)
        esc  (getvar "HPSCALE")
        ang0 (getvar "HPANG")
  )
  (princ (strcat "\n" (itoa ncor) " corte(s) usados -> " (itoa (length caras)) " tramo(s)."
                 "  Patron: " pat
                 (if (= pat "SOLID") ""
                   (strcat "  Escala=" (rtos esc 2 3) "  Angulo=" (angtos ang0 0 2)))))

  (setq lay-h (if *HTN:CAPA-HATCH* *HTN:CAPA-HATCH* (getvar "CLAYER")))
  (if (not (tblsearch "LAYER" lay-h))
    (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord") '(100 . "AcDbLayerTableRecord")
                   (cons 2 lay-h) '(70 . 0)))
  )

  (vla-StartUndoMark doc)
  (setq n 0 atot 0.0)
  (foreach cf caras
    (setq pts (HTN:limpiar cf))
    (if (> (length pts) 2)
      (progn
        (setq pl  (HTN:lwpoly pts lay-h)
              obj (vlax-ename->vla-object pl)
              h   nil
        )
        (setq res
          (vl-catch-all-apply
            (function
              (lambda ()
                (setq h (HTN:nuevo-hatch spc pat (if keep :vlax-true :vlax-false)))
                (if (/= pat "SOLID")
                  (progn
                    (vla-put-PatternScale h esc)
                    (vla-put-PatternAngle h ang0)
                  )
                )
                (vla-AppendOuterLoop h
                  (vlax-make-variant
                    (vlax-safearray-fill (vlax-make-safearray vlax-vbObject '(0 . 0)) (list obj))))
                (vla-put-Layer h lay-h)
                (vla-Evaluate h)
              )
            )
          )
        )
        (if (vl-catch-all-error-p res)
          (progn
            (if (and h (= (type h) 'VLA-OBJECT) (not (vlax-erased-p h)))
              (vl-catch-all-apply 'vla-Delete (list h)))
            (princ (strcat "\n  Tramo cerca de X=" (rtos (HTN:centro-x cf) 2 3)
                           ": no se pudo sombrear (" (vl-catch-all-error-message res) ")"))
          )
          (progn
            (setq n    (1+ n)
                  ar   (vla-get-Area h)
                  atot (+ atot ar)
            )
            (princ (strcat "\n  Tramo " (itoa n) ": X=" (rtos (apply 'min (mapcar 'car pts)) 2 3)
                           " a " (rtos (apply 'max (mapcar 'car pts)) 2 3)
                           "  Area=" (rtos ar 2 3)))
          )
        )
        (if (not keep) (vla-Delete obj))
      )
    )
  )
  (princ (strcat "\nListo: " (itoa n) " sombreado(s) creados. Area total = " (rtos atot 2 3)))
  (vla-EndUndoMark doc)
  (princ)
)

(princ "\nHatchTramos cargado. Escriba HTN para ejecutar.")
(princ)
