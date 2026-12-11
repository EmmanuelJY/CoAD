;;; =========================================================================
;;; RellenoAlcantarilla.lsp  (v1)
;;; Comando: RELLALC
;;;
;;; Seleccione en un perfil de alcantarilla:
;;;   - la polilinea de la estructura      (capa A01_CABE)
;;;   - la subrasante                       (capa _Subrasante)
;;;   - la tuberia (lineas / polilineas)    (capa -Tuberia-P1)
;;;
;;; Para cada polilinea A01_CABE:
;;;   1. Obtiene su contorno exterior (ignora los segmentos internos).
;;;   2. La clasifica: Cabezal TMC, Cabezal MC o Caja (normal o reflejada).
;;;   3. Calcula el punto F sobre el lado permitido:
;;;        a) interseccion de _Subrasante con el contorno, o
;;;        b) si no se cortan: talud 1.5H:1V desde el extremo de la
;;;           subrasante mas cercano hasta chocar con el contorno; se dibuja
;;;           esa polilinea con las propiedades de la subrasante.
;;;      Si F cae fuera del lado permitido se lleva al limite del lado.
;;;      Si F queda por debajo de la interseccion mas alta de la tuberia con
;;;      el contorno, se sube a esa cota.
;;;   4. Inserta el bloque dinamico (RELL-ALC-CAB-TMC / RELL-ALC-CAB-MC /
;;;      RELL-ALC-CAJ) en el PUNTO BASE y ajusta sus puntos P, T (=F) y R.
;;;
;;; Trabaja en planta XY del SCU (WCS). Los arcos se toman como cuerdas.
;;; =========================================================================

(vl-load-com)

;; ---- Configuracion -------------------------------------------------------
(setq *RAC-CAPA-CABE*   "A01_CABE"
      *RAC-CAPA-SUB*    "_Subrasante"
      *RAC-CAPA-TUB*    "-Tuberia-P1"
      *RAC-BLQ-TMC*     "RELL-ALC-CAB-TMC"
      *RAC-BLQ-MC*      "RELL-ALC-CAB-MC"
      *RAC-BLQ-CAJ*     "RELL-ALC-CAJ"
      *RAC-TALUD*       1.5        ; horizontal por cada 1 vertical
      *RAC-TOL*         1e-3       ; tolerancia geometrica (unidades del dibujo)
      *RAC-ANG-COL*     1.0        ; grados: tramos con menos quiebre se unen en un solo lado
      *RAC-ESPEJO*      "ESCALA"   ; "ESCALA" = bloque con escala X -1 si esta reflejado
                                   ; "FLIP"   = usa el parametro Flip del bloque
      *RAC-CAPA-BLOQUE* nil        ; nil = capa actual
      *RAC-PARAM-P*     "P"        ; nombres (etiquetas) de los parametros de punto
      *RAC-PARAM-T*     "T"
      *RAC-PARAM-R*     "R"
)

;; ---- Vectores 2D ---------------------------------------------------------
(defun RAC:p2 (p) (list (float (car p)) (float (cadr p))))
(defun RAC:sub (a b) (list (- (car a) (car b)) (- (cadr a) (cadr b))))
(defun RAC:add (a b) (list (+ (car a) (car b)) (+ (cadr a) (cadr b))))
(defun RAC:mul (a k) (list (* k (car a)) (* k (cadr a))))
(defun RAC:cross (a b) (- (* (car a) (cadr b)) (* (cadr a) (car b))))
(defun RAC:dot (a b) (+ (* (car a) (car b)) (* (cadr a) (cadr b))))
(defun RAC:len (v) (sqrt (RAC:dot v v)))
(defun RAC:d (a b) (RAC:len (RAC:sub a b)))
(defun RAC:lerp (a b k) (RAC:add a (RAC:mul (RAC:sub b a) k)))
(defun RAC:clamp (x lo hi) (max lo (min hi x)))

(defun RAC:mod2pi (a)
  (while (< a 0.0) (setq a (+ a (* 2.0 pi))))
  (while (>= a (* 2.0 pi)) (setq a (- a (* 2.0 pi))))
  a
)

;; Diferencia absoluta entre dos direcciones (0..pi)
(defun RAC:dif-ang (a1 a2)
  (abs (- (RAC:mod2pi (+ (- a2 a1) pi)) pi))
)

;; Proyeccion de p sobre el segmento a-b -> (param distancia punto-mas-cercano)
(defun RAC:proy (p a b / d l2 u q)
  (setq d (RAC:sub b a) l2 (RAC:dot d d))
  (if (< l2 1e-24)
    (list 0.0 (RAC:d p a) a)
    (progn
      (setq u (/ (RAC:dot (RAC:sub p a) d) l2)
            q (RAC:lerp a b (RAC:clamp u 0.0 1.0)))
      (list u (RAC:d p q) q)))
)

;; Interseccion de segmentos a-b y c-d -> (u v punto) o nil
(defun RAC:inter (a b c d / r s den qp u v lr ls)
  (setq r (RAC:sub b a) s (RAC:sub d c) den (RAC:cross r s)
        lr (RAC:len r) ls (RAC:len s))
  (if (and (> lr 0.0) (> ls 0.0) (> (abs den) (* 1e-12 lr ls)))
    (progn
      (setq qp (RAC:sub c a)
            u  (/ (RAC:cross qp s) den)
            v  (/ (RAC:cross qp r) den))
      (if (and (>= u (- (/ *RAC-TOL* lr))) (<= u (+ 1.0 (/ *RAC-TOL* lr)))
               (>= v (- (/ *RAC-TOL* ls))) (<= v (+ 1.0 (/ *RAC-TOL* ls))))
        (list u v (RAC:lerp a b u)))))
)

;; Rayo e + k*dir (k>0) contra segmento a-b -> (k punto) o nil
(defun RAC:rayo (e dir a b / s den qp k v ls)
  (setq s (RAC:sub b a) den (RAC:cross dir s) ls (RAC:len s))
  (if (and (> ls 0.0) (> (abs den) (* 1e-12 (RAC:len dir) ls)))
    (progn
      (setq qp (RAC:sub a e)
            k  (/ (RAC:cross qp s) den)
            v  (/ (RAC:cross qp dir) den))
      (if (and (> k 1e-9)
               (>= v (- (/ *RAC-TOL* ls))) (<= v (+ 1.0 (/ *RAC-TOL* ls))))
        (list k (RAC:add e (RAC:mul dir k))))))
)

;; Elemento de lst con mayor valor de fn
(defun RAC:max-por (lst fn / _b _bv _v)
  (foreach _x lst
    (setq _v (apply fn (list _x)))
    (if (or (null _bv) (> _v _bv)) (setq _bv _v _b _x)))
  _b
)

(defun RAC:pt-str (p) (strcat (rtos (car p) 2 3) ", " (rtos (cadr p) 2 3)))

;; Escapa caracteres comodin para filtros de ssget
(defun RAC:esc (s / r i c)
  (setq r "" i 1)
  (while (<= i (strlen s))
    (setq c (substr s i 1)
          r (strcat r (if (vl-string-search c "#@.*?~[]-,`") "`" "") c)
          i (1+ i)))
  r
)

;; ---- Geometria de entidades ---------------------------------------------
;; Lista de segmentos ((p q) ...) de una LINE / LWPOLYLINE / POLYLINE
(defun RAC:segs (e / ed ep n i p q r)
  (setq ed (entget e))
  (if (= (cdr (assoc 0 ed)) "LINE")
    (setq r (list (list (RAC:p2 (cdr (assoc 10 ed))) (RAC:p2 (cdr (assoc 11 ed))))))
    (progn
      (setq ep (vlax-curve-getEndParam e)
            n  (fix (+ ep 0.5))
            i  0
            p  (RAC:p2 (vlax-curve-getPointAtParam e 0)))
      (while (< i n)
        (setq i (1+ i)
              q (RAC:p2 (vlax-curve-getPointAtParam e (min i ep))))
        (if (> (RAC:d p q) *RAC-TOL*) (setq r (cons (list p q) r)))
        (setq p q))
      (setq r (reverse r))))
  r
)

;; Extremos (inicio fin) de una curva
(defun RAC:extremos (e)
  (list (RAC:p2 (vlax-curve-getStartPoint e)) (RAC:p2 (vlax-curve-getEndPoint e)))
)

;; ---- Grafo plano y contorno exterior ------------------------------------
;; Usa la variable 'nodos' del llamador (RAC:grafo)
(defun RAC:nodo (p / i k)
  (setq i 0)
  (foreach q nodos
    (if (and (null k) (<= (RAC:d p q) *RAC-TOL*)) (setq k i))
    (setq i (1+ i)))
  (if k
    k
    (progn (setq nodos (append nodos (list p))) (1- (length nodos))))
)

;; Parte los segmentos en sus cruces y empalmes -> (nodos adyacencias)
(defun RAC:grafo (segs / nodos aris i j a b l us ex pts k u v adj vec par)
  (setq i 0)
  (foreach sg segs
    (setq a (car sg) b (cadr sg) l (RAC:d a b) us (list 0.0 1.0) j 0)
    (foreach sg2 segs
      (if (/= i j)
        (progn
          ;; extremos de otros segmentos que caen sobre este (empalmes en T)
          (foreach e sg2
            (setq ex (RAC:proy e a b))
            (if (and (<= (cadr ex) *RAC-TOL*)
                     (> (car ex) (/ *RAC-TOL* l))
                     (< (car ex) (- 1.0 (/ *RAC-TOL* l))))
              (setq us (cons (car ex) us))))
          ;; cruces
          (setq ex (RAC:inter a b (car sg2) (cadr sg2)))
          (if (and ex
                   (> (car ex) (/ *RAC-TOL* l))
                   (< (car ex) (- 1.0 (/ *RAC-TOL* l))))
            (setq us (cons (car ex) us)))))
      (setq j (1+ j)))
    (setq us  (vl-sort us '<)
          pts (mapcar '(lambda (x) (RAC:lerp a b x)) us)
          k   0)
    (while (< k (1- (length pts)))
      (setq u (RAC:nodo (nth k pts))
            v (RAC:nodo (nth (1+ k) pts)))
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
(defun RAC:contorno (nodos adj / i start back cur best bd d first cont fin guard p0)
  (setq i 0 start 0)
  (foreach p nodos
    (setq p0 (nth start nodos))
    (if (or (< (cadr p) (- (cadr p0) *RAC-TOL*))
            (and (<= (abs (- (cadr p) (cadr p0))) *RAC-TOL*) (< (car p) (car p0))))
      (setq start i))
    (setq i (1+ i)))
  (setq back pi cur start guard (+ 10 (* 4 (length nodos))))
  (while (and (not fin) (> guard 0))
    (setq best nil bd nil)
    (foreach w (nth cur adj)
      (setq d (RAC:mod2pi (- (angle (nth cur nodos) (nth w nodos)) back)))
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
(defun RAC:clasificar (cp / ys xs ymin ymax xmin xmax h w toly cx k g grupos gy m picos typ s ext px gx)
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
(defun RAC:puntos-clave (cp cg typ s box / n cx w h toly my top k a b paso fin nk pk r minx band junc pp base orden)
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
            (> (RAC:dif-ang (angle (nth pk cp) (nth k cp)) (angle (nth k cp) (nth nk cp)))
               (* pi (/ *RAC-ANG-COL* 180.0))))
      (setq fin T)
      (setq k nk)))
  (setq r k)
  ;; franja de la pared opuesta
  (setq minx (apply 'min (mapcar '(lambda (p) (* s (car p))) cp)) k 0)
  (foreach p cp
    (if (<= (* s (car p)) (+ minx (* 0.1 w))) (setq band (cons k band)))
    (setq k (1+ k)))
  (setq junc (vl-remove-if-not '(lambda (i) (>= (nth i cg) 3)) band)
        pp   (RAC:max-por band '(lambda (i) (cadr (nth i cp)))))
  (if (= typ "CAJ")
    (setq base
      (if junc
        (RAC:max-por junc '(lambda (i) (cadr (nth i cp))))
        (progn
          (setq orden (vl-sort band '(lambda (i j) (> (cadr (nth i cp)) (cadr (nth j cp))))))
          (if (cadr orden) (cadr orden) (car orden)))))
    (setq base (RAC:max-por (if junc junc band)
                            '(lambda (i) (- (abs (- (cadr (nth i cp)) (cadr (nth r cp)))))))))
  (list (nth top cp) (nth r cp) (nth pp cp) (nth base cp))
)

;; ---- Punto F -------------------------------------------------------------
;; Punto del lado Top-R a la cota y (limitado al lado)
(defun RAC:en-lado (y top r / dy)
  (setq dy (- (cadr top) (cadr r)))
  (RAC:lerp r top (if (> (abs dy) 1e-12) (RAC:clamp (/ (- y (cadr r)) dy) 0.0 1.0) 1.0))
)

(defun RAC:sobre-lado-p (p top r) (<= (cadr (RAC:proy p top r)) *RAC-TOL*))

;; Intersecciones entre una lista de segmentos y el contorno
(defun RAC:cortes (segs csegs / x r)
  (foreach sg segs
    (foreach cs csegs
      (if (setq x (RAC:inter (car sg) (cadr sg) (car cs) (cadr cs)))
        (setq r (cons (caddr x) r)))))
  r
)

;; Distancia minima de un punto al contorno
(defun RAC:dist-cont (p csegs / dm d)
  (foreach cs csegs
    (setq d (cadr (RAC:proy p (car cs) (cadr cs))))
    (if (or (null dm) (< d dm)) (setq dm d)))
  dm
)

;; Talud desde e hacia el lado permitido -> (F ajustado-p)
(defun RAC:f-talud (e top r csegs / mid dx dy dir x best kmin den q)
  (setq mid (RAC:lerp top r 0.5)
        dx  (if (> (car mid) (car e)) 1.0 -1.0)
        dy  (if (< (cadr e) (cadr r)) 1.0 -1.0)   ; por debajo del lado -> sube (corte)
        dir (list (* dx *RAC-TALUD*) dy))
  (foreach cs csegs
    (if (and (setq x (RAC:rayo e dir (car cs) (cadr cs)))
             (or (null kmin) (< (car x) kmin)))
      (setq kmin (car x) best (cadr x))))
  (cond
    ((and best (RAC:sobre-lado-p best top r)) (list best nil))
    (best (list (RAC:en-lado (cadr best) top r) T))
    (T
     ;; no choca: cruce del rayo con la recta del lado
     (setq den (RAC:cross dir (RAC:sub top r)))
     (if (> (abs den) 1e-12)
       (progn
         (setq q (RAC:add e (RAC:mul dir (/ (RAC:cross (RAC:sub r e) (RAC:sub top r)) den))))
         (list (RAC:en-lado (cadr q) top r) T))
       (list top T))))
)

;; ---- Bloque dinamico -----------------------------------------------------
(defun RAC:prop-buscar (blk nombres / r)
  (setq nombres (mapcar 'strcase nombres))
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (member (strcase (vla-get-PropertyName p)) nombres)
             (= (vla-get-ReadOnly p) :vlax-false))
      (setq r p)))
  r
)

(defun RAC:prop-nombres (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (setq r (cons (vla-get-PropertyName p) r)))
  (reverse r)
)

;; Coloca el parametro de punto 'lab' en el punto w (coordenadas del dibujo)
(defun RAC:set-punto (blk lab w base sx sy / px py)
  (setq px (RAC:prop-buscar blk (list (strcat lab " X") (strcat lab "X")))
        py (RAC:prop-buscar blk (list (strcat lab " Y") (strcat lab "Y"))))
  (if (and px py)
    (progn
      (vla-put-Value px (vlax-make-variant (/ (- (car w) (car base)) sx) vlax-vbDouble))
      (vla-put-Value py (vlax-make-variant (/ (- (cadr w) (cadr base)) sy) vlax-vbDouble))
      T))
)

(defun RAC:flip (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (wcmatch (strcase (vla-get-PropertyName p)) "FLIP*,VOLTE*,INVER*")
             (= (vla-get-ReadOnly p) :vlax-false))
      (progn (vla-put-Value p (vlax-make-variant 1 vlax-vbInteger)) (setq r T))))
  r
)

(defun RAC:insertar (spc nombre base z s puntos / blk modo sx sy falta capa ex ins)
  (setq modo (strcase *RAC-ESPEJO*)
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
      (setq capa *RAC-CAPA-BLOQUE*)
      (if (and capa (tblsearch "LAYER" capa)) (vla-put-Layer blk capa))
      (if (and (= s -1) (= modo "FLIP"))
        (if (not (RAC:flip blk))
          (princ "\n  Aviso: el bloque no tiene parametro Flip modificable.")))
      (setq sx (vla-get-XEffectiveScaleFactor blk)
            sy (vla-get-YEffectiveScaleFactor blk))
      (if (= modo "FLIP") (setq sx (abs sx)))
      ;; dos pasadas por si las acciones de un parametro arrastran a otro
      (repeat 2
        (setq falta nil)
        (foreach pt puntos
          (if (not (RAC:set-punto blk (car pt) (cadr pt) base sx sy))
            (setq falta (cons (car pt) falta)))))
      (if falta
        (progn
          (princ (strcat "\n  Aviso: no se encontraron los parametros de punto: "
                         (apply 'strcat (mapcar '(lambda (x) (strcat x " ")) (reverse falta)))))
          (princ "\n  Propiedades dinamicas del bloque: ")
          (foreach x (RAC:prop-nombres blk) (princ (strcat "[" x "] ")))))))
  blk
)

;; Polilinea de 2 vertices con las propiedades de 'ent'
(defun RAC:linea-como (ent p1 p2 z / ed l)
  (setq ed (entget ent)
        l  (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (assoc 8 ed)))
  (foreach c '(6 62 370 48 420 430 440 60)
    (if (assoc c ed) (setq l (append l (list (assoc c ed))))))
  (setq l (append l (list '(100 . "AcDbPolyline") '(90 . 2)
                          (cons 70 (if (= (cdr (assoc 0 ed)) "LINE") 0
                                     (logand 128 (cond ((cdr (assoc 70 ed))) (0)))))
                          (cons 38 z))))
  (if (and (= (cdr (assoc 0 ed)) "LWPOLYLINE") (assoc 43 ed))
    (setq l (append l (list (assoc 43 ed)))))
  (setq l (append l (list (cons 10 p1) (cons 10 p2))))
  (entmakex l)
)

;; ---- Proceso de una estructura -------------------------------------------
(defun RAC:procesar (spc cab subs tubs idx / segs g nodos adj cont cp cg cl typ s box
                     csegs kp top r pp base subsegs tubsegs cand x lado-x
                     f modo ajust e-sel ent-sel fs ext e pts maxy blq nombre z zs res
                     tipo-txt)
  (setq segs (RAC:segs cab))
  (if (< (length segs) 3)
    (progn (princ (strcat "\n[" (itoa idx) "] Polilinea A01_CABE sin geometria suficiente.")) nil)
    (progn
      (setq g     (RAC:grafo segs)
            nodos (car g)
            adj   (cadr g)
            cont  (RAC:contorno nodos adj)
            cp    (mapcar '(lambda (i) (nth i nodos)) cont)
            cg    (mapcar '(lambda (i) (length (nth i adj))) cont)
            cl    (RAC:clasificar cp)
            typ   (car cl)
            s     (cadr cl)
            box   (caddr cl)
            csegs (mapcar '(lambda (a b) (list a b)) cp (append (cdr cp) (list (car cp))))
            z     (caddr (vlax-curve-getStartPoint cab)))
      (foreach e subs (setq subsegs (append subsegs (RAC:segs e))))
      (foreach e tubs (setq tubsegs (append tubsegs (RAC:segs e))))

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
            (setq cand (RAC:cortes subsegs csegs))
            (foreach sg subsegs (setq cand (append cand sg)))
            (setq x (RAC:max-por cand '(lambda (p) (- (RAC:dist-cont p csegs)))))
            (if (and x (> (abs (- (car x) (nth 4 box))) (* 0.05 (nth 5 box))))
              (setq s (if (> (car x) (nth 4 box)) 1 -1))
              (progn
                (setq s 1)
                (princ (strcat "\n[" (itoa idx) "] Aviso: no se pudo definir el lado de la caja con la subrasante; se usa el derecho.")))))
          ;; cabezal elegido a mano: lado del vertice mas alto
          (setq x (RAC:max-por cp '(lambda (p) (cadr p)))
                s (if (> (car x) (nth 4 box)) 1 -1))))

      (setq kp   (RAC:puntos-clave cp cg typ s box)
            top  (nth 0 kp)
            r    (nth 1 kp)
            pp   (nth 2 kp)
            base (nth 3 kp))

      ;; ---- Punto F
      (setq pts (RAC:cortes subsegs csegs))   ; solo cortes con el contorno exterior
      (cond
        ((null subs)
         (setq modo "sin subrasante: F en el extremo superior del lado" f top ajust T))
        (pts
         ;; a) la subrasante corta el contorno
         (setq x (vl-remove-if-not '(lambda (p) (RAC:sobre-lado-p p top r)) pts))
         (if x
           (setq f (RAC:max-por x '(lambda (p) (cadr p))) ajust nil)
           (setq f (RAC:en-lado (cadr (RAC:max-por pts '(lambda (p) (cadr p)))) top r) ajust T))
         (setq modo "interseccion con la subrasante"))
        (T
         ;; b) talud 1.5H:1V desde el extremo mas cercano de cada subrasante
         (setq cand nil)
         (foreach e subs
           (setq ext (RAC:extremos e)
                 x   (if (<= (RAC:dist-cont (car ext) csegs) (RAC:dist-cont (cadr ext) csegs))
                       (car ext) (cadr ext)))
           (setq cand (cons (cons x e) cand)))
         ;; preferir los que estan del lado permitido
         (setq lado-x (vl-remove-if-not '(lambda (c) (> (* s (- (car (car c)) (nth 4 box))) 0.0)) cand))
         (if lado-x (setq cand lado-x))
         (foreach c cand
           (setq res (RAC:f-talud (car c) top r csegs))
           (if (or (null f) (> (cadr (car res)) (cadr f)))
             (setq f (car res) ajust (cadr res) e-sel (car c) ent-sel (cdr c))))
         (setq modo (strcat "talud " (rtos *RAC-TALUD* 2 2) "H:1V"))))

      ;; Verificacion con la tuberia
      (setq pts (RAC:cortes tubsegs csegs))
      (if pts
        (progn
          (setq maxy (apply 'max (mapcar 'cadr pts)))
          (if (< (cadr f) (- maxy *RAC-TOL*))
            (setq f (RAC:en-lado maxy top r)
                  modo (strcat modo ", elevado a la cota de la tuberia")))))

      ;; Polilinea del talud
      (if e-sel
        (progn
          (setq zs (caddr (vlax-curve-getStartPoint ent-sel)))
          (RAC:linea-como ent-sel e-sel f zs)))

      ;; ---- Bloque
      (setq nombre (cond ((= typ "TMC") *RAC-BLQ-TMC*) ((= typ "MC") *RAC-BLQ-MC*) (T *RAC-BLQ-CAJ*))
            tipo-txt (cond ((= typ "TMC") "Cabezal TMC") ((= typ "MC") "Cabezal MC") (T "Caja")))
      (princ (strcat "\n[" (itoa idx) "] " tipo-txt (if (= s -1) " (reflejado)" "")
                     " | F = " (RAC:pt-str f) " | " modo
                     (if ajust " | ajustado al limite del lado" "")))
      (if (tblsearch "BLOCK" nombre)
        (RAC:insertar spc nombre base z s
          (append
            (list (list *RAC-PARAM-R* r) (list *RAC-PARAM-T* f))
            (if (/= typ "CAJ") (list (list *RAC-PARAM-P* pp)))))
        (princ (strcat "\n  Aviso: el bloque " nombre " no esta definido en el dibujo; no se inserto.")))
      T))
)

;; ---- Comando principal ---------------------------------------------------
(defun c:RELLALC ( / *error* doc spc ss i e lay cabes subs tubs n)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object))
        spc (if (= (getvar "CVPORT") 1) (vla-get-PaperSpace doc) (vla-get-ModelSpace doc)))

  (princ (strcat "\nSeleccione la estructura (" *RAC-CAPA-CABE* "), la subrasante ("
                 *RAC-CAPA-SUB* ") y la tuberia (" *RAC-CAPA-TUB* "): "))
  (setq ss (ssget
             (list '(-4 . "<OR")
                     '(-4 . "<AND")
                       (cons 8 (RAC:esc *RAC-CAPA-CABE*))
                       '(0 . "LWPOLYLINE,POLYLINE")
                     '(-4 . "AND>")
                     '(-4 . "<AND")
                       (cons 8 (strcat (RAC:esc *RAC-CAPA-SUB*) "," (RAC:esc *RAC-CAPA-TUB*)))
                       '(0 . "LINE,LWPOLYLINE,POLYLINE")
                     '(-4 . "AND>")
                   '(-4 . "OR>"))))
  (if (null ss)
    (princ "\nNada seleccionado.")
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq e   (ssname ss i)
              lay (strcase (cdr (assoc 8 (entget e))))
              i   (1+ i))
        (cond
          ((= lay (strcase *RAC-CAPA-CABE*)) (setq cabes (cons e cabes)))
          ((= lay (strcase *RAC-CAPA-SUB*))  (setq subs  (cons e subs)))
          ((= lay (strcase *RAC-CAPA-TUB*))  (setq tubs  (cons e tubs)))))
      (cond
        ((null cabes)
         (princ (strcat "\nNo hay polilineas en la capa " *RAC-CAPA-CABE* ".")))
        (T
         (if (null subs) (princ (strcat "\nAviso: no se selecciono " *RAC-CAPA-SUB* ".")))
         (if (null tubs) (princ (strcat "\nAviso: no se selecciono " *RAC-CAPA-TUB* ".")))
         (vla-StartUndoMark doc)
         (setq n 0 i 0)
         (foreach cab (reverse cabes)
           (setq i (1+ i))
           (if (RAC:procesar spc cab subs tubs i) (setq n (1+ n))))
         (vla-EndUndoMark doc)
         (princ (strcat "\n--- Estructuras procesadas: " (itoa n) " de " (itoa (length cabes)) " ---"))))))
  (princ)
)

(princ "\nRellenoAlcantarilla v1 cargado. Escriba RELLALC para ejecutar.")
(princ)
