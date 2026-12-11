;;; =========================================================================
;;; RellenoAlcantarilla2.lsp  (v2 - punto T por defecto)
;;; Comando: RELLALC2
;;;
;;; Variante de RellenoAlcantarilla (RELLALC) SIN calculo del punto F:
;;; el punto T del bloque se coloca en el extremo superior del lado
;;; permitido, es decir, del segmento que comparte con el punto R.
;;; No usa subrasante para F, ni talud, ni tuberia.
;;;
;;; Seleccione:
;;;   - la(s) polilinea(s) de la estructura   (capa A01_CABE)
;;;   - opcional: la subrasante               (capa _Subrasante)
;;;     solo se usa para saber hacia que lado mira una Caja
;;;     (los cabezales se orientan solos por su forma).
;;;
;;; Para cada polilinea A01_CABE:
;;;   1. Obtiene su contorno exterior (ignora los segmentos internos).
;;;   2. La clasifica: Cabezal TMC, Cabezal MC o Caja (normal o reflejada).
;;;   3. Inserta el bloque dinamico (RELL-ALC-CAB-TMC / RELL-ALC-CAB-MC /
;;;      RELL-ALC-CAJ) en el PUNTO BASE y ajusta sus puntos:
;;;        R = extremo inferior del lado permitido
;;;        T = extremo superior del mismo lado
;;;        P = vertice superior de la pared opuesta (solo cabezales)
;;;
;;; Trabaja en planta XY del SCU (WCS). Los arcos se toman como cuerdas.
;;; Puede cargarse junto con RellenoAlcantarilla.lsp (usa prefijo RA2:).
;;; =========================================================================

(vl-load-com)

;; ---- Configuracion -------------------------------------------------------
(setq *RA2-CAPA-CABE*   "A01_CABE"
      *RA2-CAPA-SUB*    "_Subrasante" ; solo para orientar las cajas
      *RA2-BLQ-TMC*     "RELL-ALC-CAB-TMC"
      *RA2-BLQ-MC*      "RELL-ALC-CAB-MC"
      *RA2-BLQ-CAJ*     "RELL-ALC-CAJ"
      *RA2-TOL*         1e-3       ; tolerancia geometrica (unidades del dibujo)
      *RA2-ANG-COL*     1.0        ; grados: tramos con menos quiebre se unen en un solo lado
      *RA2-ESPEJO*      "ESCALA"   ; "ESCALA" = bloque con escala X -1 si esta reflejado
                                   ; "FLIP"   = usa el parametro Flip del bloque
      *RA2-CAJA-LADO*   1          ; lado de la caja si no hay subrasante: 1 derecha, -1 izquierda
      *RA2-CAPA-BLOQUE* nil        ; nil = capa actual
      *RA2-PARAM-P*     "P"        ; nombres (etiquetas) de los parametros de punto
      *RA2-PARAM-T*     "T"
      *RA2-PARAM-R*     "R"
)

;; ---- Vectores 2D ---------------------------------------------------------
(defun RA2:p2 (p) (list (float (car p)) (float (cadr p))))
(defun RA2:sub (a b) (list (- (car a) (car b)) (- (cadr a) (cadr b))))
(defun RA2:add (a b) (list (+ (car a) (car b)) (+ (cadr a) (cadr b))))
(defun RA2:mul (a k) (list (* k (car a)) (* k (cadr a))))
(defun RA2:cross (a b) (- (* (car a) (cadr b)) (* (cadr a) (car b))))
(defun RA2:dot (a b) (+ (* (car a) (car b)) (* (cadr a) (cadr b))))
(defun RA2:len (v) (sqrt (RA2:dot v v)))
(defun RA2:d (a b) (RA2:len (RA2:sub a b)))
(defun RA2:lerp (a b k) (RA2:add a (RA2:mul (RA2:sub b a) k)))
(defun RA2:clamp (x lo hi) (max lo (min hi x)))

(defun RA2:mod2pi (a)
  (while (< a 0.0) (setq a (+ a (* 2.0 pi))))
  (while (>= a (* 2.0 pi)) (setq a (- a (* 2.0 pi))))
  a
)

;; Diferencia absoluta entre dos direcciones (0..pi)
(defun RA2:dif-ang (a1 a2)
  (abs (- (RA2:mod2pi (+ (- a2 a1) pi)) pi))
)

;; Proyeccion de p sobre el segmento a-b -> (param distancia punto-mas-cercano)
(defun RA2:proy (p a b / d l2 u q)
  (setq d (RA2:sub b a) l2 (RA2:dot d d))
  (if (< l2 1e-24)
    (list 0.0 (RA2:d p a) a)
    (progn
      (setq u (/ (RA2:dot (RA2:sub p a) d) l2)
            q (RA2:lerp a b (RA2:clamp u 0.0 1.0)))
      (list u (RA2:d p q) q)))
)

;; Interseccion de segmentos a-b y c-d -> (u v punto) o nil
(defun RA2:inter (a b c d / r s den qp u v lr ls)
  (setq r (RA2:sub b a) s (RA2:sub d c) den (RA2:cross r s)
        lr (RA2:len r) ls (RA2:len s))
  (if (and (> lr 0.0) (> ls 0.0) (> (abs den) (* 1e-12 lr ls)))
    (progn
      (setq qp (RA2:sub c a)
            u  (/ (RA2:cross qp s) den)
            v  (/ (RA2:cross qp r) den))
      (if (and (>= u (- (/ *RA2-TOL* lr))) (<= u (+ 1.0 (/ *RA2-TOL* lr)))
               (>= v (- (/ *RA2-TOL* ls))) (<= v (+ 1.0 (/ *RA2-TOL* ls))))
        (list u v (RA2:lerp a b u)))))
)

;; Elemento de lst con mayor valor de fn
(defun RA2:max-por (lst fn / _b _bv _v)
  (foreach _x lst
    (setq _v (apply fn (list _x)))
    (if (or (null _bv) (> _v _bv)) (setq _bv _v _b _x)))
  _b
)

(defun RA2:pt-str (p) (strcat (rtos (car p) 2 3) ", " (rtos (cadr p) 2 3)))

;; Escapa caracteres comodin para filtros de ssget
(defun RA2:esc (s / r i c)
  (setq r "" i 1)
  (while (<= i (strlen s))
    (setq c (substr s i 1)
          r (strcat r (if (vl-string-search c "#@.*?~[]-,`") "`" "") c)
          i (1+ i)))
  r
)

;; ---- Geometria de entidades ---------------------------------------------
;; Lista de segmentos ((p q) ...) de una LINE / LWPOLYLINE / POLYLINE
(defun RA2:segs (e / ed ep n i p q r)
  (setq ed (entget e))
  (if (= (cdr (assoc 0 ed)) "LINE")
    (setq r (list (list (RA2:p2 (cdr (assoc 10 ed))) (RA2:p2 (cdr (assoc 11 ed))))))
    (progn
      (setq ep (vlax-curve-getEndParam e)
            n  (fix (+ ep 0.5))
            i  0
            p  (RA2:p2 (vlax-curve-getPointAtParam e 0)))
      (while (< i n)
        (setq i (1+ i)
              q (RA2:p2 (vlax-curve-getPointAtParam e (min i ep))))
        (if (> (RA2:d p q) *RA2-TOL*) (setq r (cons (list p q) r)))
        (setq p q))
      (setq r (reverse r))))
  r
)

;; ---- Grafo plano y contorno exterior ------------------------------------
;; Usa la variable 'nodos' del llamador (RA2:grafo)
(defun RA2:nodo (p / i k)
  (setq i 0)
  (foreach q nodos
    (if (and (null k) (<= (RA2:d p q) *RA2-TOL*)) (setq k i))
    (setq i (1+ i)))
  (if k
    k
    (progn (setq nodos (append nodos (list p))) (1- (length nodos))))
)

;; Parte los segmentos en sus cruces y empalmes -> (nodos adyacencias)
(defun RA2:grafo (segs / nodos aris i j a b l us ex pts k u v adj vec par)
  (setq i 0)
  (foreach sg segs
    (setq a (car sg) b (cadr sg) l (RA2:d a b) us (list 0.0 1.0) j 0)
    (foreach sg2 segs
      (if (/= i j)
        (progn
          ;; extremos de otros segmentos que caen sobre este (empalmes en T)
          (foreach e sg2
            (setq ex (RA2:proy e a b))
            (if (and (<= (cadr ex) *RA2-TOL*)
                     (> (car ex) (/ *RA2-TOL* l))
                     (< (car ex) (- 1.0 (/ *RA2-TOL* l))))
              (setq us (cons (car ex) us))))
          ;; cruces
          (setq ex (RA2:inter a b (car sg2) (cadr sg2)))
          (if (and ex
                   (> (car ex) (/ *RA2-TOL* l))
                   (< (car ex) (- 1.0 (/ *RA2-TOL* l))))
            (setq us (cons (car ex) us)))))
      (setq j (1+ j)))
    (setq us  (vl-sort us '<)
          pts (mapcar '(lambda (x) (RA2:lerp a b x)) us)
          k   0)
    (while (< k (1- (length pts)))
      (setq u (RA2:nodo (nth k pts))
            v (RA2:nodo (nth (1+ k) pts)))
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
(defun RA2:contorno (nodos adj / i start back cur best bd d first cont fin guard p0)
  (setq i 0 start 0)
  (foreach p nodos
    (setq p0 (nth start nodos))
    (if (or (< (cadr p) (- (cadr p0) *RA2-TOL*))
            (and (<= (abs (- (cadr p) (cadr p0))) *RA2-TOL*) (< (car p) (car p0))))
      (setq start i))
    (setq i (1+ i)))
  (setq back pi cur start guard (+ 10 (* 4 (length nodos))))
  (while (and (not fin) (> guard 0))
    (setq best nil bd nil)
    (foreach w (nth cur adj)
      (setq d (RA2:mod2pi (- (angle (nth cur nodos) (nth w nodos)) back)))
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
(defun RA2:clasificar (cp / ys xs ymin ymax xmin xmax h w toly cx k g grupos gy m picos typ s ext px gx)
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
(defun RA2:puntos-clave (cp cg typ s box / n cx w h toly my top k a b paso fin nk pk r minx band junc pp base orden)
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
            (> (RA2:dif-ang (angle (nth pk cp) (nth k cp)) (angle (nth k cp) (nth nk cp)))
               (* pi (/ *RA2-ANG-COL* 180.0))))
      (setq fin T)
      (setq k nk)))
  (setq r k)
  ;; franja de la pared opuesta
  (setq minx (apply 'min (mapcar '(lambda (p) (* s (car p))) cp)) k 0)
  (foreach p cp
    (if (<= (* s (car p)) (+ minx (* 0.1 w))) (setq band (cons k band)))
    (setq k (1+ k)))
  (setq junc (vl-remove-if-not '(lambda (i) (>= (nth i cg) 3)) band)
        pp   (RA2:max-por band '(lambda (i) (cadr (nth i cp)))))
  (if (= typ "CAJ")
    (setq base
      (if junc
        (RA2:max-por junc '(lambda (i) (cadr (nth i cp))))
        (progn
          (setq orden (vl-sort band '(lambda (i j) (> (cadr (nth i cp)) (cadr (nth j cp))))))
          (if (cadr orden) (cadr orden) (car orden)))))
    (setq base (RA2:max-por (if junc junc band)
                            '(lambda (i) (- (abs (- (cadr (nth i cp)) (cadr (nth r cp)))))))))
  (list (nth top cp) (nth r cp) (nth pp cp) (nth base cp))
)

;; ---- Intersecciones con el contorno -------------------------------------
;; Intersecciones entre una lista de segmentos y el contorno
(defun RA2:cortes (segs csegs / x r)
  (foreach sg segs
    (foreach cs csegs
      (if (setq x (RA2:inter (car sg) (cadr sg) (car cs) (cadr cs)))
        (setq r (cons (caddr x) r)))))
  r
)

;; Distancia minima de un punto al contorno
(defun RA2:dist-cont (p csegs / dm d)
  (foreach cs csegs
    (setq d (cadr (RA2:proy p (car cs) (cadr cs))))
    (if (or (null dm) (< d dm)) (setq dm d)))
  dm
)

;; ---- Bloque dinamico -----------------------------------------------------
(defun RA2:prop-buscar (blk nombres / r)
  (setq nombres (mapcar 'strcase nombres))
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (member (strcase (vla-get-PropertyName p)) nombres)
             (= (vla-get-ReadOnly p) :vlax-false))
      (setq r p)))
  r
)

(defun RA2:prop-nombres (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (setq r (cons (vla-get-PropertyName p) r)))
  (reverse r)
)

;; Coloca el parametro de punto 'lab' en el punto w (coordenadas del dibujo)
(defun RA2:set-punto (blk lab w base sx sy / px py)
  (setq px (RA2:prop-buscar blk (list (strcat lab " X") (strcat lab "X")))
        py (RA2:prop-buscar blk (list (strcat lab " Y") (strcat lab "Y"))))
  (if (and px py)
    (progn
      (vla-put-Value px (vlax-make-variant (/ (- (car w) (car base)) sx) vlax-vbDouble))
      (vla-put-Value py (vlax-make-variant (/ (- (cadr w) (cadr base)) sy) vlax-vbDouble))
      T))
)

(defun RA2:flip (blk / r)
  (foreach p (vlax-invoke blk 'GetDynamicBlockProperties)
    (if (and (null r)
             (wcmatch (strcase (vla-get-PropertyName p)) "FLIP*,VOLTE*,INVER*")
             (= (vla-get-ReadOnly p) :vlax-false))
      (progn (vla-put-Value p (vlax-make-variant 1 vlax-vbInteger)) (setq r T))))
  r
)

(defun RA2:insertar (spc nombre base z s puntos / blk modo sx sy falta capa ex ins)
  (setq modo (strcase *RA2-ESPEJO*)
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
      (setq capa *RA2-CAPA-BLOQUE*)
      (if (and capa (tblsearch "LAYER" capa)) (vla-put-Layer blk capa))
      (if (and (= s -1) (= modo "FLIP"))
        (if (not (RA2:flip blk))
          (princ "\n  Aviso: el bloque no tiene parametro Flip modificable.")))
      (setq sx (vla-get-XEffectiveScaleFactor blk)
            sy (vla-get-YEffectiveScaleFactor blk))
      (if (= modo "FLIP") (setq sx (abs sx)))
      ;; dos pasadas por si las acciones de un parametro arrastran a otro
      (repeat 2
        (setq falta nil)
        (foreach pt puntos
          (if (not (RA2:set-punto blk (car pt) (cadr pt) base sx sy))
            (setq falta (cons (car pt) falta)))))
      (if falta
        (progn
          (princ (strcat "\n  Aviso: no se encontraron los parametros de punto: "
                         (apply 'strcat (mapcar '(lambda (x) (strcat x " ")) (reverse falta)))))
          (princ "\n  Propiedades dinamicas del bloque: ")
          (foreach x (RA2:prop-nombres blk) (princ (strcat "[" x "] ")))))))
  blk
)

;; ---- Proceso de una estructura -------------------------------------------
(defun RA2:procesar (spc cab subsegs idx / segs g nodos adj cont cp cg cl typ s box
                     csegs kp top r pp base cand x nombre z tipo-txt)
  (setq segs (RA2:segs cab))
  (if (< (length segs) 3)
    (progn (princ (strcat "\n[" (itoa idx) "] Polilinea A01_CABE sin geometria suficiente.")) nil)
    (progn
      (setq g     (RA2:grafo segs)
            nodos (car g)
            adj   (cadr g)
            cont  (RA2:contorno nodos adj)
            cp    (mapcar '(lambda (i) (nth i nodos)) cont)
            cg    (mapcar '(lambda (i) (length (nth i adj))) cont)
            cl    (RA2:clasificar cp)
            typ   (car cl)
            s     (cadr cl)
            box   (caddr cl)
            csegs (mapcar '(lambda (a b) (list a b)) cp (append (cdr cp) (list (car cp))))
            z     (caddr (vlax-curve-getStartPoint cab)))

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
            (setq cand (RA2:cortes subsegs csegs))
            (foreach sg subsegs (setq cand (append cand sg)))
            (setq x (RA2:max-por cand '(lambda (p) (- (RA2:dist-cont p csegs)))))
            (if (and x (> (abs (- (car x) (nth 4 box))) (* 0.05 (nth 5 box))))
              (setq s (if (> (car x) (nth 4 box)) 1 -1))
              (progn
                (setq s *RA2-CAJA-LADO*)
                (princ (strcat "\n[" (itoa idx) "] Aviso: sin subrasante para orientar la caja; se usa el lado "
                               (if (= s 1) "derecho." "izquierdo."))))))
          ;; cabezal elegido a mano: lado del vertice mas alto
          (setq x (RA2:max-por cp '(lambda (p) (cadr p)))
                s (if (> (car x) (nth 4 box)) 1 -1))))

      (setq kp   (RA2:puntos-clave cp cg typ s box)
            top  (nth 0 kp)   ; extremo superior del lado permitido -> T
            r    (nth 1 kp)   ; extremo inferior del lado permitido -> R
            pp   (nth 2 kp)
            base (nth 3 kp))

      ;; ---- Bloque
      (setq nombre   (cond ((= typ "TMC") *RA2-BLQ-TMC*) ((= typ "MC") *RA2-BLQ-MC*) (T *RA2-BLQ-CAJ*))
            tipo-txt (cond ((= typ "TMC") "Cabezal TMC") ((= typ "MC") "Cabezal MC") (T "Caja")))
      (princ (strcat "\n[" (itoa idx) "] " tipo-txt (if (= s -1) " (reflejado)" "")
                     " | T = " (RA2:pt-str top) " | R = " (RA2:pt-str r)))
      (if (tblsearch "BLOCK" nombre)
        (RA2:insertar spc nombre base z s
          (append
            (list (list *RA2-PARAM-R* r) (list *RA2-PARAM-T* top))
            (if (/= typ "CAJ") (list (list *RA2-PARAM-P* pp)))))
        (princ (strcat "\n  Aviso: el bloque " nombre " no esta definido en el dibujo; no se inserto.")))
      T))
)

;; ---- Comando principal ---------------------------------------------------
(defun c:RELLALC2 ( / *error* doc spc ss i e lay cabes subsegs n)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object))
        spc (if (= (getvar "CVPORT") 1) (vla-get-PaperSpace doc) (vla-get-ModelSpace doc)))

  (princ (strcat "\nSeleccione la estructura (" *RA2-CAPA-CABE* ") y, opcional, la subrasante ("
                 *RA2-CAPA-SUB* ") para orientar cajas: "))
  (setq ss (ssget
             (list '(-4 . "<OR")
                     '(-4 . "<AND")
                       (cons 8 (RA2:esc *RA2-CAPA-CABE*))
                       '(0 . "LWPOLYLINE,POLYLINE")
                     '(-4 . "AND>")
                     '(-4 . "<AND")
                       (cons 8 (RA2:esc *RA2-CAPA-SUB*))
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
          ((= lay (strcase *RA2-CAPA-CABE*)) (setq cabes (cons e cabes)))
          ((= lay (strcase *RA2-CAPA-SUB*))  (setq subsegs (append subsegs (RA2:segs e))))))
      (if (null cabes)
        (princ (strcat "\nNo hay polilineas en la capa " *RA2-CAPA-CABE* "."))
        (progn
          (vla-StartUndoMark doc)
          (setq n 0 i 0)
          (foreach cab (reverse cabes)
            (setq i (1+ i))
            (if (RA2:procesar spc cab subsegs i) (setq n (1+ n))))
          (vla-EndUndoMark doc)
          (princ (strcat "\n--- Estructuras procesadas: " (itoa n) " de " (itoa (length cabes)) " ---"))))))
  (princ)
)

(princ "\nRellenoAlcantarilla v2 cargado. Escriba RELLALC2 para ejecutar.")
(princ)
