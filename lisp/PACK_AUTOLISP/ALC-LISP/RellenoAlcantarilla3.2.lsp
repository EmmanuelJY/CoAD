;;; =========================================================================
;;; RellenoAlcantarilla3.lsp  (v3.2 - punto T en el contacto con la subrasante)
;;; Comando: RELLALC3
;;;
;;; Igual que RELLALC2, pero el punto T del bloque se coloca donde
;;; _Subrasante se encuentra con el contorno exterior de A01_CABE.
;;; Se consideran como contacto:
;;;   - los cruces entre ambas polilineas,
;;;   - un extremo o vertice de la subrasante que toca el contorno
;;;     (o queda a menos de *RA3-TOL-CONTACTO*; se proyecta sobre el lado),
;;;   - un vertice del contorno que cae sobre la subrasante (incluye tramos
;;;     superpuestos).
;;; Reglas:
;;;   - Se prefiere el contacto sobre el lado permitido (el segmento que
;;;     comparte con R); si hay mas de uno ahi, el mas alto.
;;;   - Si ninguno cae en el lado permitido, se usa el contacto mas alto
;;;     y se avisa.
;;;   - Si no hay contacto, T va al extremo superior del lado permitido
;;;     (como en v2) y se avisa.
;;; No calcula talud ni usa tuberia.
;;;
;;; Seleccione SOLO la(s) polilinea(s) de la estructura (capa A01_CABE).
;;; Las polilineas/lineas de _Subrasante que la tocan se buscan solas en
;;; la presentacion actual (cruce, extremo que toca o tramo superpuesto).
;;;
;;; Para cada polilinea A01_CABE:
;;;   1. Obtiene su contorno exterior (ignora los segmentos internos).
;;;   2. La clasifica: Cabezal TMC, Cabezal MC o Caja (normal o reflejada).
;;;   3. Inserta el bloque dinamico (RELL-ALC-CAB-TMC / RELL-ALC-CAB-MC /
;;;      RELL-ALC-CAJ) en el PUNTO BASE y ajusta sus puntos:
;;;        R = extremo inferior del lado permitido
;;;        T = contacto con la subrasante
;;;        P = vertice superior de la pared opuesta (solo cabezales)
;;;
;;; Trabaja en planta XY del SCU (WCS). Los arcos se toman como cuerdas.
;;; Puede cargarse junto con las otras versiones (usa prefijo RA3:).
;;; =========================================================================

(vl-load-com)

;; ---- Configuracion -------------------------------------------------------
(setq *RA3-CAPA-CABE*   "A01_CABE"
      *RA3-CAPA-SUB*    "_Subrasante"
      *RA3-BLQ-TMC*     "RELL-ALC-CAB-TMC"
      *RA3-BLQ-MC*      "RELL-ALC-CAB-MC"
      *RA3-BLQ-CAJ*     "RELL-ALC-CAJ"
      *RA3-TOL*         1e-3       ; tolerancia geometrica (unidades del dibujo)
      *RA3-TOL-CONTACTO* 0.01      ; distancia maxima para considerar que la subrasante
                                   ; "toca" el contorno (extremos que no llegan exacto)
      *RA3-ANG-COL*     1.0        ; grados: tramos con menos quiebre se unen en un solo lado
      *RA3-ESPEJO*      "ESCALA"   ; "ESCALA" = bloque con escala X -1 si esta reflejado
                                   ; "FLIP"   = usa el parametro Flip del bloque
      *RA3-CAJA-LADO*   1          ; lado de la caja si no hay subrasante: 1 derecha, -1 izquierda
      *RA3-CAPA-BLOQUE* nil        ; nil = capa actual
      *RA3-PARAM-P*     "P"        ; nombres (etiquetas) de los parametros de punto
      *RA3-PARAM-T*     "T"
      *RA3-PARAM-R*     "R"
)

;; ---- Vectores 2D ---------------------------------------------------------
(defun RA3:p2 (p) (list (float (car p)) (float (cadr p))))
(defun RA3:sub (a b) (list (- (car a) (car b)) (- (cadr a) (cadr b))))
(defun RA3:add (a b) (list (+ (car a) (car b)) (+ (cadr a) (cadr b))))
(defun RA3:mul (a k) (list (* k (car a)) (* k (cadr a))))
(defun RA3:cross (a b) (- (* (car a) (cadr b)) (* (cadr a) (car b))))
(defun RA3:dot (a b) (+ (* (car a) (car b)) (* (cadr a) (cadr b))))
(defun RA3:len (v) (sqrt (RA3:dot v v)))
(defun RA3:d (a b) (RA3:len (RA3:sub a b)))
(defun RA3:lerp (a b k) (RA3:add a (RA3:mul (RA3:sub b a) k)))
(defun RA3:clamp (x lo hi) (max lo (min hi x)))

(defun RA3:mod2pi (a)
  (while (< a 0.0) (setq a (+ a (* 2.0 pi))))
  (while (>= a (* 2.0 pi)) (setq a (- a (* 2.0 pi))))
  a
)

;; Diferencia absoluta entre dos direcciones (0..pi)
(defun RA3:dif-ang (a1 a2)
  (abs (- (RA3:mod2pi (+ (- a2 a1) pi)) pi))
)

;; Proyeccion de p sobre el segmento a-b -> (param distancia punto-mas-cercano)
(defun RA3:proy (p a b / d l2 u q)
  (setq d (RA3:sub b a) l2 (RA3:dot d d))
  (if (< l2 1e-24)
    (list 0.0 (RA3:d p a) a)
    (progn
      (setq u (/ (RA3:dot (RA3:sub p a) d) l2)
            q (RA3:lerp a b (RA3:clamp u 0.0 1.0)))
      (list u (RA3:d p q) q)))
)

;; Interseccion de segmentos a-b y c-d -> (u v punto) o nil
(defun RA3:inter (a b c d / r s den qp u v lr ls)
  (setq r (RA3:sub b a) s (RA3:sub d c) den (RA3:cross r s)
        lr (RA3:len r) ls (RA3:len s))
  (if (and (> lr 0.0) (> ls 0.0) (> (abs den) (* 1e-12 lr ls)))
    (progn
      (setq qp (RA3:sub c a)
            u  (/ (RA3:cross qp s) den)
            v  (/ (RA3:cross qp r) den))
      (if (and (>= u (- (/ *RA3-TOL* lr))) (<= u (+ 1.0 (/ *RA3-TOL* lr)))
               (>= v (- (/ *RA3-TOL* ls))) (<= v (+ 1.0 (/ *RA3-TOL* ls))))
        (list u v (RA3:lerp a b u)))))
)

;; Elemento de lst con mayor valor de fn
(defun RA3:max-por (lst fn / _b _bv _v)
  (foreach _x lst
    (setq _v (apply fn (list _x)))
    (if (or (null _bv) (> _v _bv)) (setq _bv _v _b _x)))
  _b
)

(defun RA3:pt-str (p) (strcat (rtos (car p) 2 3) ", " (rtos (cadr p) 2 3)))

;; Escapa caracteres comodin para filtros de ssget
(defun RA3:esc (s / r i c)
  (setq r "" i 1)
  (while (<= i (strlen s))
    (setq c (substr s i 1)
          r (strcat r (if (vl-string-search c "#@.*?~[]-,`") "`" "") c)
          i (1+ i)))
  r
)

;; ---- Geometria de entidades ---------------------------------------------
;; Lista de segmentos ((p q) ...) de una LINE / LWPOLYLINE / POLYLINE
(defun RA3:segs (e / ed ep n i p q r)
  (setq ed (entget e))
  (if (= (cdr (assoc 0 ed)) "LINE")
    (setq r (list (list (RA3:p2 (cdr (assoc 10 ed))) (RA3:p2 (cdr (assoc 11 ed))))))
    (progn
      (setq ep (vlax-curve-getEndParam e)
            n  (fix (+ ep 0.5))
            i  0
            p  (RA3:p2 (vlax-curve-getPointAtParam e 0)))
      (while (< i n)
        (setq i (1+ i)
              q (RA3:p2 (vlax-curve-getPointAtParam e (min i ep))))
        (if (> (RA3:d p q) *RA3-TOL*) (setq r (cons (list p q) r)))
        (setq p q))
      (setq r (reverse r))))
  r
)

;; ---- Grafo plano y contorno exterior ------------------------------------
;; Usa la variable 'nodos' del llamador (RA3:grafo)
(defun RA3:nodo (p / i k)
  (setq i 0)
  (foreach q nodos
    (if (and (null k) (<= (RA3:d p q) *RA3-TOL*)) (setq k i))
    (setq i (1+ i)))
  (if k
    k
    (progn (setq nodos (append nodos (list p))) (1- (length nodos))))
)

;; Parte los segmentos en sus cruces y empalmes -> (nodos adyacencias)
(defun RA3:grafo (segs / nodos aris i j a b l us ex pts k u v adj vec par)
  (setq i 0)
  (foreach sg segs
    (setq a (car sg) b (cadr sg) l (RA3:d a b) us (list 0.0 1.0) j 0)
    (foreach sg2 segs
      (if (/= i j)
        (progn
          ;; extremos de otros segmentos que caen sobre este (empalmes en T)
          (foreach e sg2
            (setq ex (RA3:proy e a b))
            (if (and (<= (cadr ex) *RA3-TOL*)
                     (> (car ex) (/ *RA3-TOL* l))
                     (< (car ex) (- 1.0 (/ *RA3-TOL* l))))
              (setq us (cons (car ex) us))))
          ;; cruces
          (setq ex (RA3:inter a b (car sg2) (cadr sg2)))
          (if (and ex
                   (> (car ex) (/ *RA3-TOL* l))
                   (< (car ex) (- 1.0 (/ *RA3-TOL* l))))
            (setq us (cons (car ex) us)))))
      (setq j (1+ j)))
    (setq us  (vl-sort us '<)
          pts (mapcar '(lambda (x) (RA3:lerp a b x)) us)
          k   0)
    (while (< k (1- (length pts)))
      (setq u (RA3:nodo (nth k pts))
            v (RA3:nodo (nth (1+ k) pts)))
      (if (/= u v)
        (progn
          (setq par (if (< u v) (cons u v) (cons v u)))
          (if (not (member par aris)) (setq aris (cons par aris)))))
      (setq k (1+ k)))
    (setq i (1+ i)))
  ;; adyacencias
  (setq i 0)
  (repeat (length nodos)
    (setq vec nil)
    (foreach par aris
      (cond ((= (car par) i) (setq vec (cons (cdr par) vec)))
            ((= (cdr par) i) (setq vec (cons (car par) vec)))))
    (setq adj (append adj (list vec)) i (1+ i)))
  (list nodos adj)
)

;; Recorre el borde exterior (antihorario) girando siempre lo mas a la
;; derecha posible. Devuelve la lista de indices de nodos.
(defun RA3:contorno (nodos adj / i start back cur best bd d first cont fin guard p0)
  (setq i 0 start 0)
  (foreach p nodos
    (setq p0 (nth start nodos))
    (if (or (< (cadr p) (- (cadr p0) *RA3-TOL*))
            (and (<= (abs (- (cadr p) (cadr p0))) *RA3-TOL*) (< (car p) (car p0))))
      (setq start i))
    (setq i (1+ i)))
  (setq back pi cur start guard (+ 10 (* 4 (length nodos))))
  (while (and (not fin) (> guard 0))
    (setq best nil bd nil)
    (foreach w (nth cur adj)
      (setq d (RA3:mod2pi (- (angle (nth cur nodos) (nth w nodos)) back)))
      (if (< d 1e-9) (setq d (* 2.0 pi)))
      (if (or (null bd) (< d bd)) (setq bd d best w)))
    (cond ((null best) (setq fin T))
          ((null first) (setq first best))
          ((and (= cur start) (= best first)) (setq fin T)))
    (if (not fin)
      (setq cont (cons cur cont)
            back (angle (nth best nodos) (nth cur nodos))
            cur  best))
    (setq guard (1- guard)))
  (reverse cont)
)

;; ---- Clasificacion -------------------------------------------------------
;; cp: puntos del contorno -> (tipo signo caja)
;; tipo: "TMC" "MC" "CAJ" o nil ; signo: 1 normal, -1 reflejado, nil = sin definir
(defun RA3:clasificar (cp / ys xs ymin ymax xmin xmax h w toly cx k g grupos gy m picos typ s ext px gx)
  (setq ys (mapcar 'cadr cp) xs (mapcar 'car cp)
        ymin (apply 'min ys) ymax (apply 'max ys)
        xmin (apply 'min xs) xmax (apply 'max xs)
        h (- ymax ymin) w (- xmax xmin) toly (* 0.01 h)
        cx (/ (+ xmin xmax) 2.0))
  ;; grupos de vertices consecutivos a la misma cota
  (setq k 0)
  (foreach y ys
    (if (and g (<= (abs (- y (nth (car g) ys))) toly))
      (setq g (cons k g))
      (progn
        (if g (setq grupos (cons (reverse g) grupos)))
        (setq g (list k))))
    (setq k (1+ k)))
  (if g (setq grupos (cons (reverse g) grupos)))
  (setq grupos (reverse grupos))
  (if (and (> (length grupos) 1)
           (<= (abs (- (nth (car (car grupos)) ys) (nth (last (last grupos)) ys))) toly))
    (setq grupos (cons (append (last grupos) (car grupos))
                       (cdr (reverse (cdr (reverse grupos)))))))
  (setq gy (mapcar '(lambda (g) (/ (apply '+ (mapcar '(lambda (i) (nth i ys)) g)) (float (length g))))
                   grupos)
        m  (length grupos)
        k  0)
  ;; picos: grupos mas altos que sus vecinos y en la mitad superior
  (if (> m 1)
    (repeat m
      (if (and (< (nth (rem (+ k m -1) m) gy) (nth k gy))
               (< (nth (rem (1+ k) m) gy) (nth k gy))
               (> (nth k gy) (+ ymin (* 0.6 h))))
        (setq picos (cons k picos)))
      (setq k (1+ k))))
  (cond
    ((= (length picos) 2) (setq typ "CAJ"))
    ((= (length picos) 1)
     (setq g   (nth (car picos) grupos)
           gx  (mapcar '(lambda (i) (nth i xs)) g)
           ext (- (apply 'max gx) (apply 'min gx))
           px  (/ (apply '+ gx) (float (length gx)))
           typ (if (> ext (* 0.05 w)) "TMC" "MC")
           s   (if (> px cx) 1 -1))))
  (list typ s (list xmin xmax ymin ymax cx w h))
)

;; Puntos clave del contorno -> (Top R P Base)
;;   Top-R : lado permitido (Top arriba, R abajo)
;;   P     : vertice superior de la pared opuesta (cabezales)
;;   Base  : punto base del bloque
(defun RA3:puntos-clave (cp cg typ s box / n cx w h toly my top k a b paso fin nk pk r minx band junc pp base orden)
  (setq n (length cp) cx (nth 4 box) w (nth 5 box) h (nth 6 box) toly (* 0.01 h))
  ;; Top: vertice mas alto del lado permitido (y el mas exterior si hay meseta)
  (foreach p cp
    (if (and (>= (* s (car p)) (- (* s cx) 1e-9))
             (or (null my) (> (cadr p) my)))
      (setq my (cadr p))))
  (setq k 0)
  (foreach p cp
    (if (and (>= (* s (car p)) (- (* s cx) 1e-9))
             (>= (cadr p) (- my toly))
             (or (null top) (> (* s (car p)) (* s (car (nth top cp))))))
      (setq top k))
    (setq k (1+ k)))
  ;; R: bajar por el contorno desde Top hasta un quiebre o un empalme
  (setq a    (rem (+ top n -1) n)
        b    (rem (1+ top) n)
        paso (if (< (cadr (nth a cp)) (cadr (nth b cp))) -1 1)
        k    (rem (+ top paso n) n))
  (while (not fin)
    (setq nk (rem (+ k paso n) n)
          pk (rem (- (+ k n) paso) n))
    (if (or (/= (nth k cg) 2)
            (= nk top)
            (> (RA3:dif-ang (angle (nth pk cp) (nth k cp)) (angle (nth k cp) (nth nk cp)))
               (* pi (/ *RA3-ANG-COL* 180.0))))
      (setq fin T)
      (setq k nk)))
  (setq r k)
  ;; franja de la pared opuesta
  (setq minx (apply 'min (mapcar '(lambda (p) (* s (car p))) cp)) k 0)
  (foreach p cp
    (if (<= (* s (car p)) (+ minx (* 0.1 w))) (setq band (cons k band)))
    (setq k (1+ k)))
  (setq junc (vl-remove-if-not '(lambda (i) (>= (nth i cg) 3)) band)
        pp   (RA3:max-por band '(lambda (i) (cadr (nth i cp)))))
  (if (= typ "CAJ")
    (setq base
      (if junc
        (RA3:max-por junc '(lambda (i) (cadr (nth i cp))))
        (progn
          (setq orden (vl-sort band '(lambda (i j) (> (cadr (nth i cp)) (cadr (nth j cp))))))
          (if (cadr orden) (cadr orden) (car orden)))))
    (setq base (RA3:max-por (if junc junc band)
                            '(lambda (i) (- (abs (- (cadr (nth i cp)) (cadr (nth r cp)))))))))
  (list (nth top cp) (nth r cp) (nth pp cp) (nth base cp))
)

;; ---- Intersecciones con el contorno -------------------------------------
;; Intersecciones entre una lista de segmentos y el contorno
(defun RA3:cortes (segs csegs / x r)
  (foreach sg segs
    (foreach cs csegs
      (if (setq x (RA3:inter (car sg) (cadr sg) (car cs) (cadr cs)))
        (setq r (cons (caddr x) r)))))
  r
)

;; Puntos del contorno donde la subrasante lo cruza o lo toca
(defun RA3:contactos (subsegs csegs / r pr)
  (setq r (RA3:cortes subsegs csegs))
  ;; extremos / vertices de la subrasante sobre el contorno -> punto proyectado
  (foreach sg subsegs
    (foreach e sg
      (foreach cs csegs
        (setq pr (RA3:proy e (car cs) (cadr cs)))
        (if (<= (cadr pr) *RA3-TOL-CONTACTO*) (setq r (cons (caddr pr) r))))))
  ;; vertices del contorno sobre la subrasante (tramos superpuestos)
  (foreach cs csegs
    (foreach sg subsegs
      (if (<= (cadr (RA3:proy (car cs) (car sg) (cadr sg))) *RA3-TOL-CONTACTO*)
        (setq r (cons (car cs) r)))))
  r
)

;; Caja envolvente 2D de una entidad -> ((xmin ymin) (xmax ymax))
(defun RA3:bbox (e / mn mx)
  (vla-GetBoundingBox (vlax-ename->vla-object e) 'mn 'mx)
  (list (RA3:p2 (vlax-safearray->list mn)) (RA3:p2 (vlax-safearray->list mx)))
)

;; Entidades de 'ents' que cruzan o tocan el contorno -> (entidades segmentos)
(defun RA3:subs-en-contacto (ents csegs / xs ys x0 x1 y0 y1 bb sg r rs tol)
  (setq tol (+ *RA3-TOL-CONTACTO* *RA3-TOL*)
        xs  (apply 'append (mapcar '(lambda (c) (list (car (car c)) (car (cadr c)))) csegs))
        ys  (apply 'append (mapcar '(lambda (c) (list (cadr (car c)) (cadr (cadr c)))) csegs))
        x0  (- (apply 'min xs) tol) x1 (+ (apply 'max xs) tol)
        y0  (- (apply 'min ys) tol) y1 (+ (apply 'max ys) tol))
  (foreach e ents
    (setq bb (RA3:bbox e))
    (if (and (<= (car (car bb)) x1) (>= (car (cadr bb)) x0)
             (<= (cadr (car bb)) y1) (>= (cadr (cadr bb)) y0)
             (setq sg (RA3:segs e))
             (RA3:contactos sg csegs))
      (setq r (cons e r) rs (append rs sg))))
  (list r rs)
)

;; T si p esta sobre el segmento a-b
(defun RA3:sobre-seg-p (p a b) (<= (cadr (RA3:proy p a b)) *RA3-TOL*))

;; Distancia minima de un punto al contorno
(defun RA3:dist-cont (p csegs / dm d)
  (foreach cs csegs
    (setq d (cadr (RA3:proy p (car cs) (cadr cs))))
    (if (or (null dm) (< d dm)) (setq dm d)))
  dm
)

;; ---- Bloque dinamico -----------------------------------------------------
(defun RA3:prop-buscar (blk nombres / r)
  (setq nombres (mapcar 'strcase nombres))
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (member (strcase (vla-get-PropertyName p)) nombres)
             (= (vla-get-ReadOnly p) :vlax-false))
      (setq r p)))
  r
)

(defun RA3:prop-nombres (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (setq r (cons (vla-get-PropertyName p) r)))
  (reverse r)
)

;; Coloca el parametro de punto 'lab' en el punto w (coordenadas del dibujo)
(defun RA3:set-punto (blk lab w base sx sy / px py)
  (setq px (RA3:prop-buscar blk (list (strcat lab " X") (strcat lab "X")))
        py (RA3:prop-buscar blk (list (strcat lab " Y") (strcat lab "Y"))))
  (if (and px py)
    (progn
      (vla-put-Value px (vlax-make-variant (/ (- (car w) (car base)) sx) vlax-vbDouble))
      (vla-put-Value py (vlax-make-variant (/ (- (cadr w) (cadr base)) sy) vlax-vbDouble))
      T))
)

(defun RA3:flip (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (wcmatch (strcase (vla-get-PropertyName p)) "FLIP*,VOLTE*,INVER*")
             (= (vla-get-ReadOnly p) :vlax-false))
      (progn (vla-put-Value p (vlax-make-variant 1 vlax-vbInteger)) (setq r T))))
  r
)

(defun RA3:insertar (spc nombre base z s puntos / blk modo sx sy falta capa ex ins)
  (setq modo (strcase *RA3-ESPEJO*)
        ins  (vlax-3d-point (list (car base) (cadr base) z))
        ex   (if (and (= s -1) (/= modo "FLIP")) -1.0 1.0)
        blk  (vl-catch-all-apply 'vla-InsertBlock (list spc ins nombre ex 1.0 1.0 0.0)))
  ;; bloques con escala uniforme no admiten X negativa -> usar Flip
  (if (and (vl-catch-all-error-p blk) (= ex -1.0))
    (progn
      (princ "\n  Aviso: el bloque no admite escala X negativa; se usa su parametro Flip.")
      (setq modo "FLIP"
            blk  (vl-catch-all-apply 'vla-InsertBlock (list spc ins nombre 1.0 1.0 1.0 0.0)))))
  (if (vl-catch-all-error-p blk)
    (progn
      (princ (strcat "\n  Error al insertar " nombre ": " (vl-catch-all-error-message blk)))
      (setq blk nil))
    (progn
      (setq capa *RA3-CAPA-BLOQUE*)
      (if (and capa (tblsearch "LAYER" capa)) (vla-put-Layer blk capa))
      (if (and (= s -1) (= modo "FLIP"))
        (if (not (RA3:flip blk))
          (princ "\n  Aviso: el bloque no tiene parametro Flip modificable.")))
      (setq sx (vla-get-XEffectiveScaleFactor blk)
            sy (vla-get-YEffectiveScaleFactor blk))
      (if (= modo "FLIP") (setq sx (abs sx)))
      ;; dos pasadas por si las acciones de un parametro arrastran a otro
      (repeat 2
        (setq falta nil)
        (foreach pt puntos
          (if (not (RA3:set-punto blk (car pt) (cadr pt) base sx sy))
            (setq falta (cons (car pt) falta)))))
      (if falta
        (progn
          (princ (strcat "\n  Aviso: no se encontraron los parametros de punto: "
                         (apply 'strcat (mapcar '(lambda (x) (strcat x " ")) (reverse falta)))))
          (princ "\n  Propiedades dinamicas del bloque: ")
          (foreach x (RA3:prop-nombres blk) (princ (strcat "[" x "] ")))))))
  blk
)

;; ---- Proceso de una estructura -------------------------------------------
(defun RA3:procesar (spc cab subents idx / segs g nodos adj cont cp cg cl typ s box
                     csegs kp top r pp base cand x nombre z tipo-txt cortes pt nota
                     subsegs sc nsub)
  (setq segs (RA3:segs cab))
  (if (< (length segs) 3)
    (progn (princ (strcat "\n[" (itoa idx) "] Polilinea A01_CABE sin geometria suficiente.")) nil)
    (progn
      (setq g     (RA3:grafo segs)
            nodos (car g)
            adj   (cadr g)
            cont  (RA3:contorno nodos adj)
            cp    (mapcar '(lambda (i) (nth i nodos)) cont)
            cg    (mapcar '(lambda (i) (length (nth i adj))) cont)
            cl    (RA3:clasificar cp)
            typ   (car cl)
            s     (cadr cl)
            box   (caddr cl)
            csegs (mapcar '(lambda (a b) (list a b)) cp (append (cdr cp) (list (car cp))))
            z     (caddr (vlax-curve-getStartPoint cab)))

      ;; Subrasante(s) en contacto con esta estructura
      (setq sc      (RA3:subs-en-contacto subents csegs)
            nsub    (length (car sc))
            subsegs (cadr sc))
      (foreach e (car sc) (redraw e 3))

      ;; Tipo no reconocido -> preguntar
      (if (null typ)
        (progn
          (redraw cab 3)
          (initget 1 "Tmc Mc Caja")
          (setq typ (getkword (strcat "\n[" (itoa idx) "] No se reconoce la forma. Tipo [Tmc/Mc/Caja]: ")))
          (redraw cab 4)
          (setq typ (cond ((= typ "Tmc") "TMC") ((= typ "Mc") "MC") (T "CAJ")))))

      ;; Lado (reflejado o no)
      (if (null s)
        (if (= typ "CAJ")
          (progn
            ;; caja: el lado permitido es el que da hacia la subrasante
            (setq cand (RA3:cortes subsegs csegs))
            (foreach sg subsegs (setq cand (append cand sg)))
            (setq x (RA3:max-por cand '(lambda (p) (- (RA3:dist-cont p csegs)))))
            (if (and x (> (abs (- (car x) (nth 4 box))) (* 0.05 (nth 5 box))))
              (setq s (if (> (car x) (nth 4 box)) 1 -1))
              (progn
                (setq s *RA3-CAJA-LADO*)
                (princ (strcat "\n[" (itoa idx) "] Aviso: sin subrasante en contacto para orientar la caja; se usa el lado "
                               (if (= s 1) "derecho." "izquierdo."))))))
          ;; cabezal elegido a mano: lado del vertice mas alto
          (setq x (RA3:max-por cp '(lambda (p) (cadr p)))
                s (if (> (car x) (nth 4 box)) 1 -1))))

      (setq kp   (RA3:puntos-clave cp cg typ s box)
            top  (nth 0 kp)   ; extremo superior del lado permitido
            r    (nth 1 kp)   ; extremo inferior del lado permitido -> R
            pp   (nth 2 kp)
            base (nth 3 kp))

      ;; ---- Punto T: cruce o contacto con la subrasante
      (setq cortes (RA3:contactos subsegs csegs)
            x      (vl-remove-if-not '(lambda (p) (RA3:sobre-seg-p p top r)) cortes)
            nota   "")
      (cond
        (x (setq pt (RA3:max-por x '(lambda (p) (cadr p)))))
        (cortes
         (setq pt   (RA3:max-por cortes '(lambda (p) (cadr p)))
               nota " | Aviso: la subrasante no toca el lado permitido; se usa el contacto mas alto"))
        (T
         (setq pt   top
               nota " | Aviso: la subrasante no toca la estructura; T en el extremo superior del lado")))

      ;; ---- Bloque
      (setq nombre   (cond ((= typ "TMC") *RA3-BLQ-TMC*) ((= typ "MC") *RA3-BLQ-MC*) (T *RA3-BLQ-CAJ*))
            tipo-txt (cond ((= typ "TMC") "Cabezal TMC") ((= typ "MC") "Cabezal MC") (T "Caja")))
      (princ (strcat "\n[" (itoa idx) "] " tipo-txt (if (= s -1) " (reflejado)" "")
                     " | Subrasantes en contacto: " (itoa nsub)
                     " | T = " (RA3:pt-str pt) " | R = " (RA3:pt-str r) nota))
      (foreach e (car sc) (redraw e 4))
      (if (tblsearch "BLOCK" nombre)
        (RA3:insertar spc nombre base z s
          (append
            (list (list *RA3-PARAM-R* r) (list *RA3-PARAM-T* pt))
            (if (/= typ "CAJ") (list (list *RA3-PARAM-P* pp)))))
        (princ (strcat "\n  Aviso: el bloque " nombre " no esta definido en el dibujo; no se inserto.")))
      T))
)

;; ---- Comando principal ---------------------------------------------------
(defun c:RELLALC3 ( / *error* doc spc ss ssub i cabes subents n)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object))
        spc (if (= (getvar "CVPORT") 1) (vla-get-PaperSpace doc) (vla-get-ModelSpace doc)))

  (princ (strcat "\nSeleccione la(s) estructura(s) (" *RA3-CAPA-CABE* "): "))
  (setq ss (ssget (list (cons 8 (RA3:esc *RA3-CAPA-CABE*))
                        '(0 . "LWPOLYLINE,POLYLINE"))))
  (if (null ss)
    (princ "\nNada seleccionado.")
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq cabes (cons (ssname ss i) cabes) i (1+ i)))
      ;; todas las subrasantes de la presentacion actual
      (if (setq ssub (ssget "_X" (list (cons 8 (RA3:esc *RA3-CAPA-SUB*))
                                       '(0 . "LINE,LWPOLYLINE,POLYLINE")
                                       (cons 410 (getvar "CTAB")))))
        (progn
          (setq i 0)
          (repeat (sslength ssub)
            (setq subents (cons (ssname ssub i) subents) i (1+ i))))
        (princ (strcat "\nAviso: no hay objetos en la capa " *RA3-CAPA-SUB* " en esta presentacion.")))
      (vla-StartUndoMark doc)
      (setq n 0 i 0)
      (foreach cab (reverse cabes)
        (setq i (1+ i))
        (if (RA3:procesar spc cab subents i) (setq n (1+ n))))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- Estructuras procesadas: " (itoa n) " de " (itoa (length cabes)) " ---"))))
  (princ)
)

(princ "\nRellenoAlcantarilla v3.2 cargado. Escriba RELLALC3 para ejecutar.")
(princ)
