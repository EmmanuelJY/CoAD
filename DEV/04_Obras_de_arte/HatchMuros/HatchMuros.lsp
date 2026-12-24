;;; =====================================================================
;;; HatchMuros.lsp  -  Comando: HMU  (otros: HMUPREP, HMUCAPAS, HMUEXT, HMUHATCH, HMUMARCA, HMUREP, HMUTODO, HMUREV, HMUAYUDA)
;;; ---------------------------------------------------------------------
;;; @herramienta HatchMuros
;;; @version     1.6 2026-12-22
;;; @prefijo     HMU
;;; @comandos    HMU, HMUPREP, HMUCAPAS, HMUEXT, HMUHATCH, HMUMARCA, HMUREP, HMUTODO, HMUREV, HMUAYUDA
;;; @requiere    (nada)
;;; @datos-dwg   xdata "COAD_HMU" en lo que crea, en taludes extendidos y en marcos coloreados
;;; @probado     ver README.md
;;; ---------------------------------------------------------------------
;;; Sombreado de corte y relleno de muros en secciones transversales de
;;; Civil 3D ya convertidas en lineas (LINE, MTEXT, INSERT).
;;; Pasos separados: preparar, mover a capas, extender el corte hasta el
;;; fondo del pavimento, sombrear, marcar los marcos y reportar.
;;; Uso: APPLOAD -> HatchMuros.lsp -> HMU
;;; =====================================================================

(vl-load-com)
(setq *HMU:VERSION* "1.6 2026-12-22")

;;; ---------------- CONFIGURACION ----------------
(setq *HMU:MARCO* "C-ROAD-PROF-TTLB")
(setq *HMU:SECC* "C-ROAD-SCTN")
(setq *HMU:SUPERF* "*SEC*TERR,*SEC_RASANTE,*-TN,C-ROAD-SECT,C-ROAD-SCTN")   ; lineas de terreno y de acabado
(setq *HMU:F-TN* 0.14)     ; el terreno comparte con el trazo del corredor menos de esta fraccion de sus vertices
(setq *HMU:TITULO* "Textos Generales")
(setq *HMU:OCULTAR* '("C-ROAD-SECT-GRID" "A-Ejes Varios" "X_SEC_TERRENO_TEXT" "X_SEC_RASANTE_TEXT"))
(setq *HMU:ANCHOS* '(20.0 120.0) *HMU:ALTOS* '(4.0 100.0))     ; marco: ancho y alto minimo y maximo
(setq *HMU:C-GUIA* 12 *HMU:C-COTA* 162 *HMU:C-LINEA* 8 *HMU:C-ETQ* 7)
(setq *HMU:BLQ-NIVEL* "GSK-BLQ-NIVEL*" *HMU:BLQ-FLECHA* "_FLECHA*")
(setq *HMU:TOL* 0.004 *HMU:AMIN* 0.01)
(setq *HMU:TALUD* 0.2 *HMU:TALUD-C* 0.01)     ; talud de corte: alto normal; alto minimo si su extremo llega al terreno
(setq *HMU:APP* "COAD_HMU")
(setq *HMU:C-MEJ* 34)
(setq *HMU:EJE* "*MU##*CORR*##*" *HMU:EJE-DY* 125.0 *HMU:EJE-DX* 400.0)     ; rotulo de muro y corredor de cada fila de secciones
(setq *HMU:C-REP* "90-REP-MURO" *HMU:C-OBS* "90-OBS-MURO")
(setq *HMU:TOL-OP* 0.015 *HMU:TOL-PROG* 1.0)          ; muro opuesto: tolerancia de trazo y de progresiva
(setq *HMU:Y-LADO* -1.8 *HMU:Y-MOT* -3.6 *HMU:H-TXT* 0.5 *HMU:ANCHO-MARCO* 0.2)
(setq *HMU:COLORES* '(("VERDE" 3 "Completa, sin avisos") ("AMARILLO" 2 "Procesada con un supuesto o aviso por revisar")
                      ("ROJO" 1 "Con muro, no se pudo procesar") ("GRIS" 8 "Sin muro")))

;;; ---------------- UTILIDADES ----------------
;;; accoreconsole no tiene ActiveX: lo que depende de el lleva alternativa
(defun HMU:describir (nom desc) (command "_.-LAYER" "_D" desc nom ""))
(defun HMU:apagar (nom / d)
  (setq d (entget (tblobjname "LAYER" nom)))
  (entmod (subst (cons 62 (- (abs (HMU:dxf 62 d)))) (assoc 62 d) d)))
(defun HMU:area-obj (e)
  (if (vlax-get-acad-object)
    (vl-catch-all-apply 'vla-get-Area (list (vlax-ename->vla-object e)))
    (HMU:area-contornos (entget e))))
;;; Suma de las areas de los contornos leidos del propio sombreado
(defun HMU:area-contornos (d / a v)
  (setq a 0.0 d (cdr (member (assoc 91 d) d)))
  (while (and d (/= (caar d) 75))
    (cond ((= (caar d) 92) (if v (setq a (+ a (HMU:area v)))) (setq v nil))
          ((= (caar d) 10) (setq v (cons (cdar d) v))))
    (setq d (cdr d)))
  (if v (+ a (HMU:area v)) a))
(defun HMU:aviso (s) (setq *HMU:AVISOS* (cons s *HMU:AVISOS*)))
(defun HMU:dxf (k d) (cdr (assoc k d)))
(defun HMU:eq (a b) (equal a b *HMU:TOL*))
(defun HMU:peq (p q) (and (HMU:eq (car p) (car q)) (HMU:eq (cadr p) (cadr q))))
(defun HMU:en (p l) (vl-some '(lambda (q) (HMU:peq p q)) l))
(defun HMU:xmin (l) (min (car (nth 1 l)) (car (nth 2 l))))
(defun HMU:xmax (l) (max (car (nth 1 l)) (car (nth 2 l))))
(defun HMU:ymin (l) (min (cadr (nth 1 l)) (cadr (nth 2 l))))
(defun HMU:ymax (l) (max (cadr (nth 1 l)) (cadr (nth 2 l))))
(defun HMU:hor (l y) (and (HMU:eq (cadr (nth 1 l)) y) (HMU:eq (cadr (nth 2 l)) y)))
(defun HMU:ver (l x) (and (HMU:eq (car (nth 1 l)) x) (HMU:eq (car (nth 2 l)) x)))
(defun HMU:han (d) (HMU:dxf 5 d))
(defun HMU:verts (d) (mapcar 'cdr (vl-remove-if-not '(lambda (p) (= (car p) 10)) d)))

(defun HMU:texto (s / i)
  (while (setq i (vl-string-search ";" s)) (setq s (substr s (+ i 2))))
  (vl-string-right-trim "}" s))

(defun HMU:capa (nom col transp desc)
  (if (null (tblsearch "LAYER" nom))
    (progn
      (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord") '(100 . "AcDbLayerTableRecord")
                     (cons 2 nom) '(70 . 0) (cons 62 col) '(6 . "Continuous")))
      (HMU:describir nom desc)
      (if transp (command "_.-LAYER" "_TR" transp nom ""))
      (setq *HMU:CREADAS* (cons nom *HMU:CREADAS*))))
  nom)

(defun HMU:bloqueada (nom / d)
  (and (setq d (tblsearch "LAYER" nom)) (= 4 (logand 4 (HMU:dxf 70 d)))))

(defun HMU:csv-nombre (suf / b)
  (setq b (vl-filename-base (getvar "DWGNAME")))
  (if (wcmatch (strcase b) "*_HMU") (setq b (substr b 1 (- (strlen b) 4))))
  (strcat (getvar "DWGPREFIX") b "_HMU_" suf ".csv"))

;;; Registro propio: (seccion clave . resto) desde el xdata
(defun HMU:reg (d / x) (if (setq x (cdadr (assoc -3 d))) (cons (cdar x) (cons (cdadr x) (cddr x)))))
;;; Datos con la geometria original si el talud ya fue extendido
(defun HMU:orig (d / x g)
  (setq x (HMU:reg d))
  (if (and x (= (cadr x) "EXT"))
    (progn (setq g (cdr (assoc 1070 (cddr x)))) (subst (cons g (cdr (assoc 1011 (cddr x)))) (assoc g d) d))
    d))
(defun HMU:nprog (s / i) (if (setq i (vl-string-search "+" s)) (+ (* 1000.0 (atof (substr s 1 i))) (atof (substr s (+ i 2)))) -1e9))

;;; ---------------- LECTURA DE SECCIONES ----------------
;;; marco = (handle x0 y0 ancho alto); seccion = (handle x0 y0 progresiva entidades ancho alto)
(defun HMU:rango (v r) (<= (- (car r) 0.05) v (+ (cadr r) 0.05)))
(defun HMU:marcos (/ ss i d v xs ys r x0 y0)
  (setq ss (ssget "_X" (list '(0 . "LWPOLYLINE") (cons 8 *HMU:MARCO*) (cons 410 (getvar "CTAB")))) i 0)
  (if ss
    (repeat (sslength ss)
      (setq d (entget (ssname ss i)) i (1+ i) v (HMU:verts d) xs (mapcar 'car v) ys (mapcar 'cadr v) x0 (apply 'min xs) y0 (apply 'min ys))
      (if (and (<= 4 (length v) 5) (HMU:rango (- (apply 'max xs) x0) *HMU:ANCHOS*) (HMU:rango (- (apply 'max ys) y0) *HMU:ALTOS*))
        (setq r (cons (list (HMU:han d) x0 y0 (- (apply 'max xs) x0) (- (apply 'max ys) y0)) r)))))
  r)

;;; Indice de marcos por celdas de 50 x 50, para no recorrerlos todos con cada objeto
(defun HMU:celda (x y) (+ (* 2000 (- (fix (/ x 50.0)) *HMU:IX*)) (- (fix (/ y 50.0)) *HMU:IY*)))
(defun HMU:indice (ms / r k q ix iy n)
  (setq *HMU:IX* (fix (/ (- (apply 'min (mapcar 'cadr ms)) 60.0) 50.0)) *HMU:IY* (fix (/ (- (apply 'min (mapcar 'caddr ms)) 60.0) 50.0)) n 0)
  (foreach m ms
    (setq ix (fix (/ (- (cadr m) 3.0) 50.0)))
    (while (<= (* 50.0 ix) (+ (cadr m) (nth 3 m) 3.0))
      (setq iy (fix (/ (- (caddr m) 2.0) 50.0)))
      (while (<= (* 50.0 iy) (+ (caddr m) (nth 4 m) 1.5))
        (setq k (+ (* 2000 (- ix *HMU:IX*)) (- iy *HMU:IY*)))
        (if (setq q (assoc k r)) (setq r (subst (cons k (cons (cons n m) (cdr q))) q r)) (setq r (cons (list k (cons n m)) r)))
        (setq iy (1+ iy)))
      (setq ix (1+ ix)))
    (setq n (1+ n)))
  r)
(defun HMU:dentro (p m) (and (<= (- (cadr m) 3.0) (car p) (+ (cadr m) (nth 3 m) 3.0)) (<= (- (caddr m) 2.0) (cadr p) (+ (caddr m) (nth 4 m) 1.5))))

(defun HMU:titulos (ms / ss i d p q r)
  (setq r (mapcar '(lambda (m) (cons (car m) "?")) ms) i 0
        ss (ssget "_X" (list '(0 . "MTEXT,TEXT") (cons 8 *HMU:TITULO*) (cons 410 (getvar "CTAB")) '(1 . "*#+###*"))))
  (if ss
    (repeat (sslength ss)
      (setq d (entget (ssname ss i)) i (1+ i) p (HMU:dxf 10 d))
      (foreach m ms
        (if (and (<= -0.5 (- (cadr p) (caddr m) (nth 4 m)) 1.5) (< (abs (- (car p) (cadr m) (/ (nth 3 m) 2.0))) 5.0))
          (setq q (assoc (car m) r) r (subst (cons (car m) (HMU:texto (HMU:dxf 1 d))) q r))))))
  r)

(defun HMU:secciones (filtro / ms tt ss i d p r ix pt lw n)
  (setq ms (HMU:marcos) tt (HMU:titulos ms) ms (mapcar '(lambda (m) (append m (list (cdr (assoc (car m) tt))))) ms))
  ;; Con filtro se leen tambien los marcos de la misma progresiva (muro opuesto)
  (if filtro
    (progn
      (setq p (vl-some '(lambda (m) (if (or (= (car m) filtro) (= (nth 5 m) filtro)) (HMU:nprog (nth 5 m)))) ms))
      (setq ms (if p (vl-remove-if-not '(lambda (m) (equal (HMU:nprog (nth 5 m)) p *HMU:TOL-PROG*)) ms)))))
  (if ms
    (progn
      (setq ix (HMU:indice ms) i 0 n 0)
      (repeat (length ms) (set (read (strcat "HMU:B" (itoa n))) nil) (setq n (1+ n)))
      (setq ss (ssget "_X" (list (cons 410 (getvar "CTAB")) (cons 8 (strcat *HMU:SECC* "," *HMU:SUPERF* ",05-M*,90-ETQ-MURO,90-COT-MURO," *HMU:C-REP*))
                 '(-4 . "<OR") '(0 . "LINE,ARC,MTEXT,LWPOLYLINE") '(-4 . "<AND") '(0 . "INSERT") (cons 2 (strcat *HMU:BLQ-NIVEL* ",`" *HMU:BLQ-FLECHA*)) '(-4 . "AND>") '(-4 . "OR>"))))
      (if ss
        (repeat (sslength ss)
          (setq d (HMU:orig (entget (ssname ss i) (list *HMU:APP*))) i (1+ i) p (HMU:dxf 10 d) lw (= (HMU:dxf 0 d) "LWPOLYLINE"))
          (foreach m (cdr (assoc (HMU:celda (car p) (cadr p)) ix))
            ;; Marcos altos se solapan con el vecino: una linea de terreno debe caber entera
            (if (and (HMU:dentro p (cdr m)) (or (not lw) (vl-every '(lambda (q) (HMU:dentro q (cdr m))) (HMU:verts d))))
              (set (setq pt (read (strcat "HMU:B" (itoa (car m))))) (cons d (eval pt)))))))
      (setq n 0)
      (foreach m ms
        (setq pt (read (strcat "HMU:B" (itoa n))) r (cons (list (car m) (cadr m) (caddr m) (nth 5 m) (eval pt) (nth 3 m) (nth 4 m)) r) n (1+ n))
        (set pt nil))))
  (vl-sort r '(lambda (a b) (if (= (nth 3 a) (nth 3 b)) (if (equal (caddr a) (caddr b) 1.0) (< (cadr a) (cadr b)) (> (caddr a) (caddr b))) (< (nth 3 a) (nth 3 b))))))

;;; Segmentos no verticales ((xa ya)(xb yb)) de izquierda a derecha
(defun HMU:seg (a b / t1)
  (if (> (car a) (car b)) (setq t1 a a b b t1))
  (if (and (> (- (car b) (car a)) 1e-4) (< (abs (- (cadr b) (cadr a))) (* 20.0 (- (car b) (car a)))))
    (list a b)))
(defun HMU:segs (v / r s)
  (while (cdr v) (if (setq s (HMU:seg (car v) (cadr v))) (setq r (cons s r))) (setq v (cdr v)))
  r)
(defun HMU:ev (s x)
  (+ (cadar s) (* (- (cadadr s) (cadar s)) (/ (- x (caar s)) (- (caadr s) (caar s))))))
(defun HMU:activo (ss x fn / r y b)
  (foreach s ss
    (if (<= (caar s) x (caadr s))
      (progn (setq y (HMU:ev s x)) (if (or (null r) (apply fn (list y b))) (setq r s b y)))))
  r)

;;; ---------------- RECONOCIMIENTO ----------------
;;; Contorno del muro y limite de corte a partir de los puntos de cimentacion y corona
(defun HMU:geom (ln cim cor tn / tc hb x1 x2 q yz yb ysb xl xr tl tr hl hr p1 p2 c1 c2 V fc md wl lx)
      (setq hb (vl-remove-if-not '(lambda (l) (and (HMU:hor l (cadr cim)) (or (HMU:peq (nth 1 l) cim) (HMU:peq (nth 2 l) cim)))) ln))
      (if hb
        (setq x1 (apply 'min (mapcar 'HMU:xmin hb)) x2 (apply 'max (mapcar 'HMU:xmax hb))
              q (vl-remove-if-not '(lambda (l) (or (HMU:ver l x1) (HMU:ver l x2))) ln)
              yz (vl-remove-if-not '(lambda (l) (and (HMU:ver l x1) (<= (HMU:ymin l) (+ (cadr cim) *HMU:TOL*)) (> (HMU:ymax l) (+ (cadr cim) 0.2)))) q)
              yb (vl-remove-if-not '(lambda (l) (and (< (HMU:ymin l) (- (cadr cim) 0.02)) (> (HMU:ymax l) (- (cadr cim) *HMU:TOL*)))) q)))
      (if (and yz yb)
        (progn
          (setq yz (apply 'max (mapcar 'HMU:ymax yz)) yb (apply 'max (mapcar 'HMU:ymin yb)))
          (setq hb (vl-remove-if-not '(lambda (l) (and (HMU:hor l yb) (> (HMU:xmin l) (- x1 3.0)) (< (HMU:xmax l) (+ x2 3.0)))) ln))
          (setq q (vl-remove-if-not '(lambda (l) (and (HMU:eq (HMU:ymin l) (HMU:ymax l)) (< (+ yb *HMU:TOL*) (HMU:ymin l) (- (cadr cim) 0.02))
                                                  (HMU:eq (HMU:xmin l) x1) (HMU:eq (HMU:xmax l) x2))) ln)
                ysb (if q (apply 'max (mapcar 'HMU:ymax q)) yb))))
      (if (and hb yz yb ysb)
        (progn
          (setq xl (apply 'min (mapcar 'HMU:xmin hb)) xr (apply 'max (mapcar 'HMU:xmax hb)))
          (foreach l ln
            (foreach pr (list (list (nth 1 l) (nth 2 l)) (list (nth 2 l) (nth 1 l)))
              (if (and (HMU:eq (cadar pr) yb) (> (cadadr pr) (+ yb *HMU:TALUD*)))
                (cond ((and (HMU:eq (caar pr) xl) (< (caadr pr) (- xl 0.05))) (setq tl (cadr pr) hl (cons (car l) hl)))
                      ((and (HMU:eq (caar pr) xr) (> (caadr pr) (+ xr 0.05))) (setq tr (cadr pr) hr (cons (car l) hr))))))
            (if (HMU:hor l yz)
              (progn (if (HMU:eq (HMU:xmin l) x1) (setq p1 (HMU:xmax l)))
                     (if (HMU:eq (HMU:xmax l) x2) (setq p2 (HMU:xmin l)))))
            (if (and (HMU:hor l (cadr cor)) (< (- (HMU:xmax l) (HMU:xmin l)) 1.0) (or (HMU:peq (nth 1 l) cor) (HMU:peq (nth 2 l) cor)))
              (setq c1 (HMU:xmin l) c2 (HMU:xmax l))))
          ;; Talud mas corto que lo normal: solo si falta el de ese lado y su extremo llega al terreno
          (defun tc (x d / q s)
            (foreach l ln
              (foreach pr (list (list (nth 1 l) (nth 2 l)) (list (nth 2 l) (nth 1 l)))
                (if (and (HMU:eq (caar pr) x) (HMU:eq (cadar pr) yb) (< (+ yb *HMU:TALUD-C*) (cadadr pr) (+ yb *HMU:TALUD* 1e-6))
                         (> (* d (- (caadr pr) x)) *HMU:TOL*) (setq q (HMU:activo tn (caadr pr) '<))
                         (<= (abs (- (cadadr pr) (HMU:ev q (caadr pr)))) 0.01))
                  (setq s (cons (list (cadr pr) (car l)) s)))))
            s)
          (if (and (null tl) (setq q (tc xl -1.0))) (setq tl (caar q) hl (mapcar 'cadr q)))
          (if (and (null tr) (setq q (tc xr 1.0))) (setq tr (caar q) hr (mapcar 'cadr q)))))
      (if (not (and tl tr p1 p2 c1 (= (length hl) 1) (= (length hr) 1)))
        (list (cons "ERR" (cond ((null hb) "zapata no encontrada en la guia de cimentacion (seccion recortada?)")
                                          ((not (and tl tr)) "taludes de corte no encontrados")
                                          (T "contorno del muro incompleto"))))
        (progn
          (setq V (list (list x1 ysb) (list x2 ysb) (list xl yb) (list xr yb) (list x1 yb) (list x2 yb)
                        (list x1 (cadr cim)) (list x2 (cadr cim)) (list x1 yz) (list x2 yz) (list p1 yz) (list p2 yz)
                        (list c1 (cadr cor)) (list c2 (cadr cor))))
          (foreach l ln
            (foreach pr (list (list (nth 1 l) (nth 2 l)) (list (nth 2 l) (nth 1 l)))
              (if (and (HMU:en (car pr) V) (not (HMU:en (cadr pr) V)) (or (HMU:eq (caadr pr) c1) (HMU:eq (caadr pr) c2)) (HMU:eq (caar pr) (caadr pr))
                       (> (cadadr pr) yz) (< (cadadr pr) (cadr cor)))
                (setq fc (cons pr fc)))))
          (foreach f fc
            (if (and (HMU:eq (cadar f) yz) (vl-some '(lambda (g) (and (HMU:eq (cadar g) (cadr cor)) (HMU:peq (cadr f) (cadr g)))) fc))
              (setq md (list (cadr f)))))
          (setq V (append md V))
          (setq wl (mapcar 'car (vl-remove-if-not '(lambda (l) (and (HMU:en (nth 1 l) V) (HMU:en (nth 2 l) V) (not (HMU:hor l yb)))) ln))
                lx (append (mapcar 'car hb) hl hr))
          (list (cons "WL" wl) (cons "LX" lx) (cons "HL" (car hl)) (cons "HR" (car hr))
            (cons "X1" x1) (cons "X2" x2) (cons "YB" yb) (cons "YSB" ysb) (cons "YC" (cadr cim)) (cons "YZ" yz) (cons "YK" (cadr cor))
            (cons "XL" xl) (cons "XR" xr) (cons "TL" tl) (cons "TR" tr) (cons "P1" p1) (cons "P2" p2) (cons "C1" c1) (cons "C2" c2)
            (cons "D" (if (< (abs (- p1 c1)) (abs (- p2 c2))) -1.0 1.0))))))

;;; Devuelve lista asociativa. Si falta algo, "ERR" explica que.
(defun HMU:repetido (e l) (vl-some '(lambda (q) (and (= (car q) (car e)) (= (nth 2 q) (nth 2 e)))) l))
;;; Fraccion de vertices de una linea que coinciden con el trazo del corredor
(defun HMU:comparte (v pts / n)
  (setq n 0)
  (foreach p v (if (vl-some '(lambda (q) (and (< (abs (- (car p) (car q))) 0.015) (< (abs (- (cadr p) (cadr q))) 0.015))) pts) (setq n (1+ n))))
  (/ (float n) (length v)))
;;; Separa las lineas de superficie en (terreno acabado avisos). w2 = medio ancho del marco
(defun HMU:clasificar (sup ln w2 / pts bor res tn ac av q)
  (setq pts (append (mapcar 'cadr ln) (mapcar 'caddr ln)))
  (foreach p sup
    (if (or (equal (caadr p) (- w2) 0.05) (equal (car (last p)) w2 0.05) (equal (caadr p) w2 0.05) (equal (car (last p)) (- w2) 0.05))
      (setq bor (cons p bor)) (setq res (cons p res))))
  (defun q (l) (vl-remove-if-not '(lambda (p) (< (HMU:comparte (cdr p) pts) *HMU:F-TN*)) l))
  (setq tn (q bor))
  (if (null tn) (setq tn (q res)))
  (setq ac (vl-remove-if '(lambda (p) (member p tn)) sup) bor nil)
  ;; Copias iguales: una sola. Otra linea sobre la misma zona: no es terreno
  (foreach p (vl-sort tn '(lambda (a b) (> (abs (- (car (last a)) (caadr a))) (abs (- (car (last b)) (caadr b))))))
    (cond ((vl-some '(lambda (b) (and (= (length b) (length p)) (vl-every '(lambda (a c) (equal a c 0.01)) (cdr b) (cdr p)))) bor))
          ((vl-some '(lambda (b) (< (+ 0.5 (max (min (caadr b) (car (last b))) (min (caadr p) (car (last p))))) (min (max (caadr b) (car (last b))) (max (caadr p) (car (last p)))))) bor)
            (setq av '("Hay una segunda linea de terreno en la seccion: no se uso")))
          (T (setq bor (cons p bor)))))
  (list bor ac av))

(defun HMU:reconocer (s / w2 oy rp ln gu et tt k ins cim cor go wl lx sup tn ac pv av r b ty tx cot etq q fl cl)
  (setq w2 (/ (nth 5 s) 2.0) ox (+ (cadr s) w2) oy (caddr s))
  (defun rp (p) (list (- (car p) ox) (- (cadr p) oy)))
  (foreach d (nth 4 s)
    (setq k (HMU:dxf 0 d) b (HMU:dxf 62 d))
    (cond
      ((and (= k "LINE") (= b *HMU:C-GUIA*)) (setq gu (cons (list d (rp (HMU:dxf 10 d)) (rp (HMU:dxf 11 d))) gu)))
      ((and (= k "LINE") (member b (list *HMU:C-LINEA* *HMU:C-ETQ*)))
        (setq ln (cons (list d (rp (HMU:dxf 10 d)) (rp (HMU:dxf 11 d))) ln)))
      ((and (member k '("LINE" "ARC")) (= b *HMU:C-COTA*)) (setq cot (cons d cot)))
      ((= k "MTEXT") (setq tt (HMU:texto (HMU:dxf 1 d)))
        (cond ((wcmatch tt "M?? H=*,M??  H=*") (setq et (cons (list "MURO" d tt) et)))
              ((wcmatch tt "*COR.=*") (setq et (cons (list "COR" d tt) et) cot (cons d cot)))
              ((wcmatch tt "*CIM*=*") (setq et (cons (list "CIM" d tt) et) cot (cons d cot)))))
      ((and (= k "INSERT") (wcmatch (HMU:dxf 2 d) *HMU:BLQ-NIVEL*)) (setq cot (cons d cot) ins (cons (rp (HMU:dxf 10 d)) ins)))
      ((and (= k "INSERT") (wcmatch (HMU:dxf 2 d) (strcat "`" *HMU:BLQ-FLECHA*))) (setq etq (cons d etq) fl (cons (rp (HMU:dxf 10 d)) fl)))
      ((and (= k "LWPOLYLINE") (wcmatch (HMU:dxf 8 d) *HMU:SUPERF*)) (setq sup (cons (cons d (mapcar 'rp (HMU:verts d))) sup)))))
  ;; Texto repetido encima de si mismo: vale uno
  (setq q nil)
  (foreach e et (if (not (HMU:repetido e q)) (setq q (cons e q))))
  (setq et q)
  (setq r (list (cons "H" (car s)) (cons "PROG" (nth 3 s)) (cons "ETI" et)))
  (cond
    ((null et) (append r '(("ERR" . "sin muro"))))
    ((and (null (assoc "MURO" et)) (assoc "COR" et) (assoc "CIM" et)) (append r '(("ERR" . "Muro con cotas pero sin etiqueta de tipo y altura: sin medir"))))
    ((or (/= (length et) 3) (null (assoc "MURO" et)) (null (assoc "COR" et)) (null (assoc "CIM" et)) (/= (length gu) 2))
      (append r '(("ERR" . "etiquetas o guias de cota incompletas"))))
    (T
      (setq cot (append (mapcar 'car gu) cot))
      (setq gu (vl-sort (mapcar '(lambda (g) (if (HMU:en (nth 1 g) ins) (nth 2 g) (nth 1 g))) gu) '(lambda (a b) (< (cadr a) (cadr b))))
            cim (car gu) cor (cadr gu))
      (setq cl (HMU:clasificar sup ln w2) av (caddr cl))
      (foreach p (car cl) (setq tn (append (HMU:segs (cdr p)) tn)))
      (setq go (HMU:geom ln cim cor tn))
      (if (assoc "ERR" go) (append r go)
        (progn
          (setq wl (cdr (assoc "WL" go)) lx (cdr (assoc "LX" go)))
          (setq q (cadr (assoc "MURO" et)) tx (car (rp (HMU:dxf 10 q))) ty (cadr (rp (HMU:dxf 10 q))) etq (cons q etq))
          (foreach l ln
            (if (and (= (HMU:dxf 62 (car l)) *HMU:C-ETQ*) (< (abs (- (car (nth 1 l)) tx)) 9.0) (< (abs (- (car (nth 2 l)) tx)) 9.0)
                     (or (and (HMU:eq (cadr (nth 1 l)) (cadr (nth 2 l))) (or (HMU:en (nth 1 l) fl) (HMU:en (nth 2 l) fl)))
                         (and (equal (abs (- (cadr (nth 1 l)) ty)) 0.35 0.01) (equal (abs (- (cadr (nth 2 l)) ty)) 0.35 0.01))))
              (setq etq (cons (car l) etq))))
          ;; Una superficie que baja al fondo de la excavacion es el limite de corte, no acabado
          (foreach p (cadr cl)
            (if (not (vl-some '(lambda (v) (or (equal v (list (cdr (assoc "XL" go)) (cdr (assoc "YB" go))) 0.03) (equal v (list (cdr (assoc "XR" go)) (cdr (assoc "YB" go))) 0.03))) (cdr p)))
              (setq ac (append (HMU:segs (cdr p)) ac))))
          (foreach l ln
            (if (and (= (HMU:dxf 62 (car l)) *HMU:C-LINEA*) (not (member (car l) wl)) (not (member (car l) lx)) (setq q (HMU:seg (nth 1 l) (nth 2 l))))
              (setq pv (cons q pv))))
          (foreach p (list (cdr (assoc "TL" go)) (cdr (assoc "TR" go)))
            (setq q (HMU:activo tn (car p) '<))
            (cond ((null q) (setq av (cons "sin terreno en un borde del corte" av)))
                  ((> (abs (- (cadr p) (HMU:ev q (car p)))) 0.01) (setq av (cons "un borde del corte no llega al terreno" av)))))
          (append r go (list (cons "OX" ox) (cons "OY" oy) (cons "TIPO" (substr (nth 2 (assoc "MURO" et)) 1 3))
            (cons "HM" (HMU:num (nth 2 (assoc "MURO" et)))) (cons "ZK" (HMU:num (nth 2 (assoc "COR" et)))) (cons "ZC" (HMU:num (nth 2 (assoc "CIM" et))))
            (cons "COT" cot) (cons "ETQ" etq) (cons "TN" tn) (cons "AC" ac) (cons "PV" pv) (cons "AV" av)
            (cons "LN7" (vl-remove-if '(lambda (l) (or (/= (HMU:dxf 62 (car l)) *HMU:C-ETQ*) (member (car l) wl) (member (car l) lx) (member (car l) etq))) ln)))))))))

;;; Muro opuesto dibujado sin etiqueta en el mismo marco: talud hacia la via y, si es regular, su geometria
(defun HMU:opuesto (r / *HMU:TOL* ln d vs ve w wm cim cor k lo hi q s x0 go)
  (setq *HMU:TOL* *HMU:TOL-OP* ln (cdr (assoc "LN7" r)) d (cdr (assoc "D" r))
        x0 (cdr (assoc (if (< d 0.0) "XL" "XR") r)))
  (foreach l ln
    (setq lo (nth 1 l) hi (nth 2 l))
    (if (> (cadr lo) (cadr hi)) (setq q lo lo hi hi q))
    (if (> (- (cadr hi) (cadr lo)) 0.1)
      (progn (setq q (/ (- (car hi) (car lo)) (- (cadr hi) (cadr lo))))
             (if (and (< 0.2 (abs q) 0.5) (< (* q d) 0.0) (> (* d (- (car lo) x0)) 0.0) (or (null s) (> (cadr hi) (cadr (nth 2 s)))))
               (setq s (list (car l) lo hi))))))
  (if s
    (progn
      (setq vs (vl-remove-if-not '(lambda (l) (HMU:eq (HMU:xmin l) (HMU:xmax l))) ln))
      (defun ve (p) (vl-some '(lambda (v) (and (HMU:eq (car p) (HMU:xmin v)) (<= (- (HMU:ymin v) *HMU:TOL*) (cadr p) (+ (HMU:ymax v) *HMU:TOL*)))) vs))
      (setq wm 0.5)
      (foreach l ln
        (if (HMU:eq (HMU:ymin l) (HMU:ymax l))
          (progn
            (setq w (- (HMU:xmax l) (HMU:xmin l)))
            (if (and (ve (nth 1 l)) (ve (nth 2 l)) (or (> w (+ wm 0.02)) (and (> w (- wm 0.02)) cim (> (HMU:ymin l) (cadr cim)))))
              (setq wm (max w wm) cim (nth 1 l)))
            (if (and (< w 0.6) (or (null cor) (> (HMU:ymin l) (cadr cor)))) (setq cor (nth 1 l))))))
      (if (and cim cor) (setq go (HMU:geom ln cim cor (cdr (assoc "TN" r)))))
      (if (or (null go) (assoc "ERR" go) (< (- (cadr cor) (cadr cim)) 1.0)) (setq go nil))
      (append (list (cons "SL" s) (cons "OK" (if go T))) go
              (vl-remove-if-not '(lambda (q) (member (car q) '("OX" "OY" "TN" "AC" "PV"))) r)
              (if go nil (list (cons "D" (- d))))))))

;;; ---------------- REGIONES ----------------
;;; Franjas entre un perfil inferior (max de infs) y uno superior (min de sups)
(defun HMU:cruces (ss xa xb / r a b d x l)
  (setq l ss)
  (while l
    (setq a (car l) l (cdr l))
    (foreach x (list (caar a) (caadr a)) (if (< xa x xb) (setq r (cons x r))))
    (foreach b l
      (if (< (max (caar a) (caar b) xa) (min (caadr a) (caadr b) xb))
        (progn
          (setq x (max (caar a) (caar b)) d (min (caadr a) (caadr b)))
          (setq x (list x d (- (HMU:ev a x) (HMU:ev b x)) (- (HMU:ev a d) (HMU:ev b d))))
          (if (< (* (nth 2 x) (nth 3 x)) 0.0)
            (progn (setq d (+ (car x) (* (- (cadr x) (car x)) (/ (nth 2 x) (- (nth 2 x) (nth 3 x))))))
                   (if (< xa d xb) (setq r (cons d r)))))))))
  (vl-sort (cons xa (cons xb r)) '<))

;;; Quita vertices repetidos y alineados
(defun HMU:alin (a b c)
  (< (abs (- (* (- (car b) (car a)) (- (cadr c) (cadr a))) (* (- (car c) (car a)) (- (cadr b) (cadr a))))) (* 2e-6 (distance a c))))
(defun HMU:limpiar (v / r p q)
  (setq p (last v))
  (while v
    (setq q (cond ((cadr v)) (r (last r)) (T p)))
    (if (not (HMU:alin p (car v) q)) (setq r (cons (car v) r) p (car v)))
    (setq v (cdr v)))
  (reverse r))

(defun HMU:cerrar (up lo / r p)
  (foreach p (append (reverse up) lo)
    (if (or (null r) (not (equal p (car r) 1e-5))) (setq r (cons p r))))
  (if (equal (car r) (last r) 1e-5) (setq r (cdr r)))
  (HMU:limpiar (reverse r)))

(defun HMU:franjas (infs sups opc xa xb / xs a b m i s o up lo r ia ib ua ub pi1 pu1)
  (setq xs (HMU:cruces (append infs sups opc) xa xb))
  (while (cdr xs)
    (setq a (car xs) b (cadr xs) xs (cdr xs) m (/ (+ a b) 2.0) i nil s nil)
    (if (> (- b a) 1e-6)
      (progn
        (setq i (HMU:activo infs m '>) s (HMU:activo sups m '<) o (HMU:activo opc m '<))
        (if (and s o (< (HMU:ev o m) (HMU:ev s m))) (setq s o))
        (if (and i s (> (- (HMU:ev s m) (HMU:ev i m)) 1e-6))
          (progn
            (setq ia (list a (HMU:ev i a)) ib (list b (HMU:ev i b)) ua (list a (HMU:ev s a)) ub (list b (HMU:ev s b)))
            (if (and up (not (and (equal (car pu1) a 1e-6) (> (- (min (cadr pu1) (cadr ua)) (max (cadr pi1) (cadr ia))) 1e-6))))
              (setq r (cons (HMU:cerrar up lo) r) up nil lo nil))
            (setq up (cons ub (cons ua up)) lo (cons ib (cons ia lo)) pi1 ib pu1 ub))
          (if up (setq r (cons (HMU:cerrar up lo) r) up nil lo nil))))))
  (if up (setq r (cons (HMU:cerrar up lo) r)))
  r)

(defun HMU:area (v / a p)
  (setq a 0.0 p (last v))
  (foreach q v (setq a (+ a (- (* (car p) (cadr q)) (* (car q) (cadr p)))) p q))
  (abs (/ a 2.0)))
(defun HMU:suma (l) (apply '+ (cons 0.0 (mapcar 'HMU:area l))))
(defun HMU:cx (v) (/ (apply '+ (mapcar 'car v)) (length v)))

;;; Cierre del lado de la via: prolonga el talud (b -> p) hasta el fondo del pavimento.
;;; ot = talud opuesto (b p) o nil. Devuelve (estado punto-final tope-vertical)
(defun HMU:cierre (b p sp ot / m y x yh yl k t0 mo xx yy a)
  (setq m (/ (- (car p) (car b)) (- (cadr p) (cadr b))) t0 (HMU:activo sp (car p) '<))
  (foreach s sp
    (setq k (/ (- (cadadr s) (cadar s)) (- (caadr s) (caar s))) a (- 1.0 (* k m)))
    (if (> (abs a) 1e-6)
      (progn (setq y (/ (+ (cadar s) (* k (- (car b) (* m (cadr b)) (caar s)))) a) x (+ (car b) (* m (- y (cadr b)))))
             (if (and (<= (- (caar s) 1e-6) x (+ (caadr s) 1e-6)) (< (cadr b) y (cadr p)) (or (null yl) (< y yl))) (setq yl y))
             (if (and (<= (- (caar s) 1e-6) x (+ (caadr s) 1e-6)) (>= y (- (cadr p) 1e-6)) (or (null yh) (< y yh))) (setq yh y)))))
  (if ot
    (progn (setq mo (/ (- (car (cadr ot)) (car (car ot))) (- (cadr (cadr ot)) (cadr (car ot)))))
           (if (> (abs (- m mo)) 1e-6)
             (setq yy (/ (- (+ (caar ot) (* m (cadr b))) (+ (car b) (* mo (cadar ot)))) (- m mo)) xx (+ (car b) (* m (- yy (cadr b))))))
           (setq a (if (and yy (> yy (cadr b))) (HMU:activo sp xx '<)))
           (if (or (null a) (>= yy (- (HMU:ev a xx) 1e-4)) (and yh (> yy yh))) (setq yy nil))))
  (cond (yy (list "VERTICAL" (list xx yy) (list xx (HMU:ev a xx))))
        ((and t0 (<= (HMU:ev t0 (car p)) (cadr p))) (list "BAJO TERRENO" (if yl (list (+ (car b) (* m (- yl (cadr b)))) yl) p) nil))   ; talud recortado
        (yh (list "TALUD" (list (+ (car b) (* m (- yh (cadr b)))) yh) nil))
        (T (list "SIN PAVIMENTO" p nil))))

(defun HMU:recorta (sg xa xb / r a b)
  (foreach s sg
    (setq a (max xa (caar s)) b (min xb (caadr s)))
    (if (> (- b a) 1e-6) (setq r (cons (list (list a (HMU:ev s a)) (list b (HMU:ev s b))) r))))
  r)

;;; Agrega ("CORTE" . pols) ("RELL" . pols) ("RTN" . pols) y las areas
(defun HMU:regiones (r ot / g d ex wa tl tr xl xr yb yz yk p1 p2 c1 c2 tn sp ci e xa xb xf co re rs f)
  (defun g (k) (cdr (assoc k r)))
  (setq tl (g "TL") tr (g "TR") xl (g "XL") xr (g "XR") yb (g "YB") yz (g "YZ") yk (g "YK") d (g "D")
        p1 (g "P1") p2 (g "P2") c1 (g "C1") c2 (g "C2") tn (g "TN") sp (append (g "AC") (g "PV")))
  (setq ci (HMU:cierre (if (< d 0.0) (list xl yb) (list xr yb)) (if (< d 0.0) tl tr) sp ot) e (if (= (car ci) "BAJO TERRENO") (if (< d 0.0) tl tr) (cadr ci)))
  (setq xf (/ (+ c1 c2) 2.0) xa (if (< d 0.0) (max (car tl) (car e)) (car tl)) xb (if (< d 0.0) (car tr) (min (car tr) (car e))))
  ;; El acabado solo limita del lado de la via; el talud del frente es rezago
  (setq sp (if (< d 0.0) (HMU:recorta sp -1e6 xf) (HMU:recorta sp xf 1e6)))
  (setq ex (list (list (if (< d 0.0) e tl) (list xl yb)) (list (list xl yb) (list xr yb)) (list (list xr yb) (if (< d 0.0) tr e)))
        wa (list (list (list (g "X1") yz) (list (g "X2") yz)) (list (list c1 yk) (list c2 yk))))
  (if (> (- c1 p1) 1e-4) (setq wa (cons (list (list p1 yz) (list c1 yk)) wa)))
  (if (> (- p2 c2) 1e-4) (setq wa (cons (list (list c2 yk) (list p2 yz)) wa)))
  (setq f '(lambda (v) (> (HMU:area v) *HMU:AMIN*)))
  (setq co (vl-remove-if-not f (HMU:franjas ex tn sp xa xb))
        re (vl-remove-if-not f (HMU:franjas (append ex wa) tn sp xa xb))
        rs (if (/= (car ci) "SIN PAVIMENTO")
             (vl-remove-if-not f (HMU:franjas (append tn ex wa) sp nil (if (< d 0.0) (car e) c2) (if (< d 0.0) c1 (car e))))))
  (setq f '(lambda (v) (> (* d (- (HMU:cx v) xf)) 0.0)))
  (append r (list (cons "CORTE" co) (cons "RELL" re) (cons "RTN" rs) (cons "CI" ci)
    (cons "MEJ" (if (> (- (g "YSB") yb) 0.01) (list (list (list (g "X1") yb) (list (g "X2") yb) (list (g "X2") (g "YSB")) (list (g "X1") (g "YSB"))))))
    ;; Corte omitido: sobre el fondo del pavimento (o de su mejoramiento) ya es de explanaciones
    (cons "A-CSP" (- (HMU:suma (HMU:franjas ex tn nil (if (< d 0.0) xa xf) (if (< d 0.0) xf xb)))
                     (HMU:suma (HMU:franjas ex tn sp (if (< d 0.0) xa xf) (if (< d 0.0) xf xb)))))
    (cons "A-CORTE" (HMU:suma co)) (cons "A-RELL" (HMU:suma re)) (cons "A-RTN" (HMU:suma rs))
    (cons "A-RVIA" (HMU:suma (vl-remove-if-not f re)))
    (cons "A-MEJ" (* (- (g "YSB") yb) (- (g "X2") (g "X1")))) (cons "A-SOL" (* (- (g "YC") (g "YSB")) (- (g "X2") (g "X1")))))))

;;; ---------------- ANALISIS DE TODOS LOS MARCOS ----------------
(defun HMU:v (k r) (cdr (assoc k r)))
(defun HMU:lado (d) (if (< d 0.0) "DERECHO" "IZQUIERDO"))   ; via a la izquierda del muro = lado derecho
(defun HMU:talud (r / d) (setq d (HMU:v "D" r))
  (if (HMU:v "SL" r) (cdr (HMU:v "SL" r))
    (if (< d 0.0) (list (list (HMU:v "XL" r) (HMU:v "YB" r)) (HMU:v "TL" r)) (list (list (HMU:v "XR" r) (HMU:v "YB" r)) (HMU:v "TR" r)))))
(defun HMU:cara (r) (HMU:v (if (< (HMU:v "D" r) 0.0) "C1" "C2") r))
(defun HMU:pon (k v r) (cons (cons k v) (vl-remove (assoc k r) r)))

;;; Rotulos: ((x y muro corredor) ...)
(defun HMU:ejes (/ ss i d s a b r)
  (setq ss (ssget "_X" (list '(0 . "TEXT,MTEXT") (cons 1 *HMU:EJE*) (cons 410 (getvar "CTAB")))) i 0)
  (if ss
    (repeat (sslength ss)
      (setq d (entget (ssname ss i)) i (1+ i) s (strcase (HMU:texto (HMU:dxf 1 d))))
      (if (wcmatch s *HMU:EJE*)
        (progn
          (setq a (vl-string-search "MU" s) b (vl-string-search "CORR" s))
          (while (and a (not (wcmatch (substr s (+ a 3) 2) "##"))) (setq a (vl-string-search "MU" s (1+ a))))
          (while (not (wcmatch (substr s (1+ b) 2) "##")) (setq b (1+ b)))
          (if a (setq r (cons (list (cadr (assoc 10 d)) (caddr (assoc 10 d)) (strcat "MU" (substr s (+ a 3) 2)) (strcat "CORR-" (substr s (1+ b) 2))) r)))))))
  r)
;;; Rotulo de un marco: de los que estan a su altura, la columna mas cercana a las secciones; los de planta quedan lejos
(defun HMU:eje (ejes m xm / y q x r)
  (setq y (+ (caddr m) (/ (nth 4 m) 2.0)) q (vl-remove-if-not '(lambda (e) (and (< (abs (- (cadr e) y)) *HMU:EJE-DY*) (< (car e) xm))) ejes))
  (if q
    (progn (setq x (- (apply 'max (mapcar 'car q)) *HMU:EJE-DX*))
      (foreach e q (if (and (> (car e) x) (or (null r) (< (abs (- (cadr e) y)) (abs (- (cadr r) y))))) (setq r e)))))
  r)
;;; ((handle muro corredor aviso) ...). Un rotulo repetido en otra fila se distingue con (2)
(defun HMU:rotulos (/ ms ejes xm r us k n)
  (setq ms (HMU:marcos) ejes (HMU:ejes))
  (if ms (setq xm (apply 'max (mapcar '(lambda (m) (+ (cadr m) (nth 3 m))) ms))))
  (foreach m ms (setq k (HMU:eje ejes m xm) r (cons (cons (car m) k) r)) (if (and k (not (member k us))) (setq us (cons k us))))
  (mapcar '(lambda (q)
      (if (cdr q)
        (progn
          (setq k (vl-remove-if-not '(lambda (u) (and (= (caddr u) (nth 3 q)) (= (nth 3 u) (nth 4 q)))) us)
                n (1+ (length (vl-remove-if-not '(lambda (u) (> (cadr u) (+ (nth 2 q) 0.01))) k))))
          (list (car q) (if (> n 1) (strcat (nth 3 q) "(" (itoa n) ")") (nth 3 q)) (nth 4 q)
                (if (cdr k) (strcat "El rotulo " (nth 3 q) " esta repetido en otra fila de secciones"))))
        (list (car q) "SIN EJE" "SIN EJE" nil))) r))

;;; Marca como repetida la segunda seccion del mismo muro, lado y progresiva
(defun HMU:unicas (res / vis k r c m v)
  (foreach q res
    (setq c nil m nil)
    (foreach w (list (car q) (cadr q))
      (if (and w (= (HMU:v "CUENTA" w) "SI") (assoc "A-CORTE" w) (/= (HMU:v "MURO" w) "SIN EJE"))
        (progn
          (setq k (strcat (HMU:clave w) "|" (HMU:lado (HMU:v "D" w))) v (assoc k vis))
          (if v
            (setq m (cons (if (vl-every '(lambda (a) (equal (HMU:v a w) (HMU:v a (caddr v)) 0.005)) '("A-CORTE" "A-RELL" "A-RTN" "A-MEJ"))
                            "Seccion repetida: se mide en su otro marco" "Seccion repetida con areas distintas: se mide en su otro marco") m)
                  w (HMU:pon "CUENTA" "REPETIDO" (HMU:pon "PAR" (cadr v) w)))
            (setq vis (cons (list k (HMU:v "H" w) w) vis)))))
      (setq c (cons w c)))
    (setq r (cons (if m (list (cadr c) (car c) "AMARILLO" (append m (cadddr q))) q) r)))
  (reverse r))

;;; Devuelve lista de (propio opuesto estado motivos); el propio lleva "ERR" si no se pudo
(defun HMU:analizar (filtro)
  (if (and *HMU:UNA* (null filtro)) (cond (*HMU:MEMO*) ((setq *HMU:MEMO* (HMU:analizar1 filtro)))) (HMU:analizar1 filtro)))
(defun HMU:analizar1 (filtro / ss rr r o par q t1 dx dy ot res est mo b x ejes eje rot)
  (setq ss (HMU:secciones filtro) ejes (HMU:rotulos))
  (foreach s ss
    (setq r (HMU:reconocer s) eje (cdr (assoc (car s) ejes)) r (HMU:pon "MURO" (car eje) (HMU:pon "CORR" (cadr eje) (HMU:pon "AVR" (caddr eje) r))))
    (setq rr (cons (list (HMU:pon "NP" (HMU:nprog (nth 3 s)) r) (if (not (assoc "ERR" r)) (HMU:opuesto r))) rr)))
  (setq rr (reverse rr))
  (foreach q rr
    (setq r (car q) o (cadr q) est nil mo nil par nil ot nil)
    (cond
      ((= (HMU:v "ERR" r) "sin muro")
        ;; Sin etiqueta, pero otro marco de la progresiva dibuja un muro opuesto que nadie etiqueta
        (if (and (vl-some '(lambda (b) (and (cadr b) (equal (HMU:v "NP" (car b)) (HMU:v "NP" r) 0.01))) rr)
                 (< (length (vl-remove-if '(lambda (b) (or (not (equal (HMU:v "NP" (car b)) (HMU:v "NP" r) *HMU:TOL-PROG*)) (= (HMU:v "ERR" (car b)) "sin muro"))) rr)) 2))
          (setq est "ROJO" mo '("Muro sin etiqueta en este marco; posiblemente dibujado fuera de el"))
          (setq est "GRIS")))
      ((assoc "ERR" r) (setq est "ROJO" mo (list (HMU:v "ERR" r))))
      (T
        (if o
          (progn
            ;; Marco par: misma progresiva y lado contrario (o con error, en cuyo caso el opuesto si cuenta)
            (foreach b rr
              (if (and (/= (HMU:v "H" (car b)) (HMU:v "H" r)) (equal (HMU:v "NP" (car b)) (HMU:v "NP" r) *HMU:TOL-PROG*)
                       (/= (HMU:v "ERR" (car b)) "sin muro") (or (assoc "ERR" (car b)) (/= (HMU:v "D" (car b)) (HMU:v "D" r))))
                (setq par (car b))))
            (if (and par (not (assoc "ERR" par)) (HMU:v "OK" o)
                     (or (> (abs (- (HMU:v "ZC" par) (+ (HMU:v "ZC" r) (- (HMU:v "YC" o) (HMU:v "YC" r))))) 0.05)
                         (> (abs (- (- (HMU:v "X2" par) (HMU:v "X1" par)) (- (HMU:v "X2" o) (HMU:v "X1" o)))) 0.05)))
              (setq mo (cons "El muro opuesto no coincide con su marco par" mo)))
            (setq t1 (if par (cadr (cdr (assoc "MURO" (HMU:v "ETI" par))))))
            ;; El muro opuesto lleva el numero de su propio eje, no el del marco donde se mide
            (setq b (cond (par) ((vl-some '(lambda (b) (if (and (/= (HMU:v "H" (car b)) (HMU:v "H" r)) (equal (HMU:v "NP" (car b)) (HMU:v "NP" r) 0.01)) (car b))) rr))))
            (setq o (append (list (cons "MURO" (if b (HMU:v "MURO" b) "SIN EJE")) (cons "CORR" (if b (HMU:v "CORR" b) "SIN EJE")) (cons "H" (HMU:v "H" r)) (cons "PROG" (HMU:v "PROG" r)) (cons "PAR" (if par (HMU:v "H" par) ""))
                                  (cons "TIPO" (if t1 (substr t1 1 3) "SIN")) (cons "HM" (if t1 (HMU:num t1) 0.0))
                                  (cons "CUENTA" (cond ((and par (not (assoc "ERR" par))) "REPETIDO") ((not (HMU:v "OK" o)) "NO PROCESADO") (T "SI")))) o))
            (setq ot (HMU:talud o)))
          ;; Opuesto no dibujado aqui: se trae el talud del marco par
          (foreach b rr
            (setq x (cadr b))
            (if (and x (HMU:v "OK" x) (equal (HMU:v "NP" (car b)) (HMU:v "NP" r) 0.01) (/= (HMU:v "D" (car b)) (HMU:v "D" r)))
              (setq dx (- (HMU:cara r) (HMU:cara x)) dy (- (HMU:v "YC" r) (HMU:v "YC" x))
                    ot (mapcar '(lambda (p) (list (+ dx (car p)) (+ dy (cadr p)))) (HMU:talud (car b)))))))
        (setq r (HMU:regiones r ot) r (HMU:pon "CUENTA" "SI" r))
        (if o
          (if (HMU:v "OK" o)
            (setq o (HMU:regiones o (HMU:talud r)))
            (setq o (append o (list (cons "CI" (HMU:cierre (car (HMU:talud o)) (cadr (HMU:talud o)) (append (HMU:v "AC" o) (HMU:v "PV" o)) (HMU:talud r)))))
                  mo (cons (if (= (HMU:v "CUENTA" o) "REPETIDO") "Muro opuesto irregular: sin sombrear aqui, se mide en su marco" "Muro opuesto incompleto: sin medir") mo))))
        (if (and o (= (HMU:v "CUENTA" o) "SI")) (setq mo (cons "El muro opuesto se mide aqui: su marco no se pudo procesar" mo)))
        (setq x (car (HMU:v "CI" r)))
        (if (= x "SIN PAVIMENTO") (setq mo (cons "El talud no encuentra pavimento: corte sin cerrar" mo)))
        (setq mo (append (HMU:v "AV" r) (if (HMU:v "AVR" r) (list (HMU:v "AVR" r))) mo) est (if mo "AMARILLO" "VERDE"))))
    (setq res (cons (list r o est mo) res)))
  ;; Los dos marcos de una progresiva deben coincidir en si los cortes se cruzan
  (setq rr (mapcar '(lambda (q)
    (if (and (assoc "CI" (car q))
             (vl-some '(lambda (b) (and (assoc "CI" (car b)) (equal (HMU:v "NP" (car b)) (HMU:v "NP" (car q)) 0.01) (/= (HMU:v "D" (car b)) (HMU:v "D" (car q)))
                                        (/= (= (car (HMU:v "CI" (car b))) "VERTICAL") (= (car (HMU:v "CI" (car q))) "VERTICAL")))) res))
      (list (car q) (cadr q) "AMARILLO" (cons "Los dos marcos difieren en si los cortes se cruzan" (cadddr q)))
      q)) (reverse res)) rr (HMU:unicas rr))
  (if filtro (vl-remove-if-not '(lambda (q) (or (= (HMU:v "H" (car q)) filtro) (= (HMU:v "PROG" (car q)) filtro))) rr) rr))

;;; ---------------- PASO 1: PREPARAR ----------------
(defun HMU:preparar (/ ss i d l h v n g lado m a b)
  (foreach c *HMU:OCULTAR*
    (if (and (tblsearch "LAYER" c) (/= (strcase c) (strcase (getvar "CLAYER"))))
      (HMU:apagar c)
      (HMU:aviso (strcat "Capa no ocultada (no existe o es la actual): " c))))
  (setq ss (ssget "_X" (list '(0 . "LINE") (cons 8 *HMU:MARCO*) (cons 410 (getvar "CTAB")))) i 0 n 0)
  ;; h, v = (x0 y0 longitud entidad)
  (if ss
    (repeat (sslength ss)
      (setq d (entget (ssname ss i)) i (1+ i) l (list d (HMU:dxf 10 d) (HMU:dxf 11 d)))
      (cond ((and (equal (HMU:ymin l) (HMU:ymax l) 0.01) (HMU:rango (- (HMU:xmax l) (HMU:xmin l)) *HMU:ANCHOS*)) (setq h (cons (list (HMU:xmin l) (HMU:ymin l) (- (HMU:xmax l) (HMU:xmin l)) (HMU:dxf -1 d)) h)))
            ((and (equal (HMU:xmin l) (HMU:xmax l) 0.01) (HMU:rango (- (HMU:ymax l) (HMU:ymin l)) *HMU:ALTOS*)) (setq v (cons (list (HMU:xmin l) (HMU:ymin l) (- (HMU:ymax l) (HMU:ymin l)) (HMU:dxf -1 d)) v))))))
  (defun lado (ls x y w) (vl-some '(lambda (l) (if (and (equal (car l) x 0.01) (equal (cadr l) y 0.01) (or (null w) (equal (caddr l) w 0.02))) l)) ls))
  (setq m (HMU:marcos))
  ;; Basta una horizontal y las dos verticales: a algun marco le falta un lado. Primero desde la base, luego desde el tope
  (foreach b (append h (mapcar '(lambda (q) (append q '(T))) h))
    (setq a (car b) i (cadr b))
    (if (and (entget (nth 3 b))
             (setq l (if (nth 4 b) (vl-some '(lambda (q) (if (and (equal (car q) a 0.01) (equal (+ (cadr q) (caddr q)) i 0.01)) q)) v) (lado v a i nil)))
             (setq i (cadr l) g (lado v (+ a (caddr b)) i (caddr l)))
             (setq g (vl-remove nil (list (lado h a i (caddr b)) (lado h a (+ i (caddr l)) (caddr b)) l g)))
             (not (vl-some '(lambda (q) (and (equal (cadr q) a 0.05) (equal (caddr q) i 0.05))) m)))
      (progn
        ;; JOIN no sirve en accoreconsole: se crea la polilinea y solo entonces se borran las lineas
        (setq d (entget (nth 3 b)))
        (if (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (assoc 8 d)) (vl-remove nil (mapcar '(lambda (k) (assoc k d)) '(6 48 62 370 420)))
              (list '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1) '(43 . 0.0) (list 10 a i) (list 10 (+ a (caddr b)) i) (list 10 (+ a (caddr b)) (+ i (caddr l))) (list 10 a (+ i (caddr l))))))
          (progn (foreach q g (if (entget (nth 3 q)) (entdel (nth 3 q)))) (setq n (1+ n) m (cons (list "" a i (caddr b) (caddr l)) m)))))))
  (princ (strcat "\nHMUPREP: " (itoa n) " marco(s) unidos; " (itoa (length (HMU:marcos))) " marcos en total."))
  n)

;;; ---------------- PASO 2: CAPAS ----------------
(defun HMU:mover (d capa sec grupo f / old)
  (setq d (entget (HMU:dxf -1 d)) old (HMU:dxf 8 d))
  (cond ((= old capa) 0)
        ((HMU:bloqueada old) (HMU:aviso (strcat "Capa bloqueada, no se movio " (HMU:han d))) 0)
        ((entmod (subst (cons 8 capa) (assoc 8 d) d))
          (write-line (strcat (HMU:han d) ";" (HMU:dxf 0 d) ";" old ";" capa ";" sec ";" grupo) f) 1)
        (T (HMU:aviso (strcat "No se pudo mover " (HMU:han d))) 0)))

;;; Capas (muro limite): el muro repetido va a una capa aparte para no contarlo dos veces
(defun HMU:capas-muro (r / t1)
  (if (= (HMU:v "CUENTA" r) "SI")
    (progn (setq t1 (strcat "05-" (HMU:v "TIPO" r)))
           (list (HMU:capa t1 2 nil "Trazo del muro") (HMU:capa (strcat t1 "-LEXC") 30 nil "Limite de corte del muro")))
    (progn (HMU:capa *HMU:C-REP* 8 nil "Muro opuesto repetido: no se mide aqui") (list *HMU:C-REP* *HMU:C-REP*))))

(defun HMU:capas (filtro / r o f n t1 nuevo res fn sec)
  (setq fn (HMU:csv-nombre "capas") nuevo (null (findfile fn)) f (open fn "a") n 0)
  (if (null f) (progn (princ "\nNo se pudo escribir el CSV de reversion: no se movio nada.") nil)
    (progn
      (if nuevo (write-line "handle;tipo;capa_anterior;capa_nueva;progresiva;grupo" f))
      (foreach a (HMU:analizar filtro)
        (setq r (car a) o (cadr a) sec (HMU:v "PROG" r))
        (if (assoc "ERR" r)
          (if (/= (HMU:v "ERR" r) "sin muro") (HMU:aviso (strcat sec ": " (HMU:v "ERR" r))))
          (progn
            (setq t1 (HMU:capas-muro r))
            (HMU:capa "90-ETQ-MURO" 7 nil "Etiqueta de tipo y altura del muro")
            (HMU:capa "90-COT-MURO" 3 nil "Cotas de corona y cimentacion del muro")
            (foreach q (list (list "WL" (car t1) "muro") (list "LX" (cadr t1) "limite de corte")
                             (list "ETQ" "90-ETQ-MURO" "etiqueta") (list "COT" "90-COT-MURO" "cota"))
              (foreach d (HMU:v (car q) r) (setq n (+ n (HMU:mover d (cadr q) sec (caddr q) f)))))
            (if o
              (progn
                (setq t1 (HMU:capas-muro o))
                (foreach d (HMU:v "WL" o) (setq n (+ n (HMU:mover d (car t1) sec "muro opuesto" f))))
                (foreach d (if (HMU:v "OK" o) (HMU:v "LX" o) (list (car (HMU:v "SL" o)))) (setq n (+ n (HMU:mover d (cadr t1) sec "limite de corte opuesto" f))))))
            (setq res (cons sec res)))))
      (close f)
      (princ (strcat "\nHMUCAPAS: " (itoa (length res)) " secciones, " (itoa n) " objetos movidos. Reversion: " fn))
      (list (length res) n))))

(defun HMU:sinreg (d) (append (vl-remove (assoc -3 d) d) (list (list -3 (list *HMU:APP*)))))
;;; Devuelve taludes extendidos y colores de marco a su estado original (sec nil = todos)
(defun HMU:restaurar (sec / ss i d x n)
  (setq ss (ssget "_X" (list '(0 . "LINE,LWPOLYLINE") (list -3 (list *HMU:APP*)))) i 0 n 0)
  (if ss
    (repeat (sslength ss)
      (setq d (entget (ssname ss i) (list *HMU:APP*)) i (1+ i) x (HMU:reg d))
      (if (or (null sec) (= (car x) sec))
        (cond ((= (cadr x) "EXT") (entmod (HMU:sinreg (HMU:orig d))) (setq n (1+ n)))
              ((= (cadr x) "MARCO") (entmod (HMU:sinreg (HMU:grosor (HMU:color d (cdr (assoc 1070 (cddr x)))) (cdr (assoc 1040 (cddr x)))))) (setq n (1+ n)))))))
  n)
(defun HMU:color (d c) (if (assoc 62 d) (subst (cons 62 c) (assoc 62 d) d) (append d (list (cons 62 c)))))

(defun HMU:grosor (d w) (if (and w (assoc 43 d)) (subst (cons 43 w) (assoc 43 d) d) d))

(defun HMU:revertir (/ fn f l p e d n)
  (setq fn (HMU:csv-nombre "capas") n 0)
  (if (and (findfile fn) (setq f (open fn "r")))
    (progn
      (read-line f)
      (while (setq l (read-line f))
        (setq p nil)
        (while (setq d (vl-string-search ";" l)) (setq p (cons (substr l 1 d) p) l (substr l (+ d 2))))
        (setq p (reverse p) e (handent (car p)))
        (if (and e (setq d (entget e)) (= (HMU:dxf 8 d) (nth 3 p)) (entmod (subst (cons 8 (nth 2 p)) (assoc 8 d) d))) (setq n (1+ n))))
      (close f)))
  (setq l (HMU:restaurar nil))
  (setq p (HMU:borrar-propios nil '("CORTE" "RELL" "RTN" "MEJ" "VERTICAL" "LADO" "MOTIVO" "LEYENDA")))
  (princ (strcat "\nHMUREV: " (itoa n) " objetos devueltos a su capa; " (itoa l) " taludes y marcos restaurados; " (itoa p) " objetos de HMU borrados."))
  n)

;;; ---------------- PASO 3: SOMBREADO ----------------
(defun HMU:hatch (pols capa solido sec tipo ox oy / d)
  (setq d (list '(0 . "HATCH") '(100 . "AcDbEntity") (cons 8 capa) '(100 . "AcDbHatch") '(10 0.0 0.0 0.0) '(210 0.0 0.0 1.0)
                (cons 2 (if solido "SOLID" "ANSI31")) (cons 70 (if solido 1 0)) '(71 . 0) (cons 91 (length pols))))
  (foreach v pols
    (setq d (append d (list '(92 . 3) '(72 . 0) '(73 . 1) (cons 93 (length v)))
                    (mapcar '(lambda (p) (list 10 (+ ox (car p)) (+ oy (cadr p)) 0.0)) v) '((97 . 0)))))
  (setq d (append d '((75 . 0) (76 . 1))
    (if solido nil '((52 . 0.0) (41 . 0.1) (77 . 0) (78 . 1) (53 . 0.785398163) (43 . 0.0) (44 . 0.0) (45 . -0.22450640) (46 . 0.22450640) (79 . 0)))
    '((98 . 1) (10 0.0 0.0 0.0)) (list (list -3 (list *HMU:APP* (cons 1000 sec) (cons 1000 tipo))))))
  (entmakex d))

(defun HMU:borrar-propios (sec tipos / ss i e x n)
  (setq ss (ssget "_X" (list '(0 . "HATCH,TEXT,LWPOLYLINE,SOLID") (list -3 (list *HMU:APP*)))) i 0 n 0)
  (if ss
    (repeat (sslength ss)
      (setq e (ssname ss i) i (1+ i) x (HMU:reg (entget e (list *HMU:APP*))))
      (if (and (member (cadr x) tipos) (or (null sec) (= (car x) sec))) (progn (entdel e) (setq n (1+ n))))))
  n)

;;; ---------------- PASO 3: EXTENDER EL CORTE ----------------
(defun HMU:alargar (d0 p e ox oy sec / g o d)
  (setq g (if (equal (list (- (car (HMU:dxf 10 d0)) ox) (- (cadr (HMU:dxf 10 d0)) oy)) p 0.01) 10 11) o (HMU:dxf g d0) d (entget (HMU:dxf -1 d0)))
  (entmod (append (subst (list g (+ ox (car e)) (+ oy (cadr e)) (caddr o)) (assoc g d) d)
    (list (list -3 (list *HMU:APP* (cons 1000 sec) '(1000 . "EXT") (cons 1070 g) (cons 1011 o)))))))

(defun HMU:extender (filtro / r o ci n nv sec q)
  (regapp *HMU:APP*)
  (setq n 0 nv 0)
  (if (null filtro) (HMU:borrar-propios nil '("VERTICAL")))
  (foreach a (HMU:analizar filtro)
    (setq r (car a) o (cadr a) sec (HMU:v "H" r))
    (if (not (assoc "ERR" r))
      (progn
        (if filtro (HMU:borrar-propios sec '("VERTICAL")))
        (foreach m (list r o)
          (if (and m (setq ci (HMU:v "CI" m)))
            (progn
              (setq q (cond ((car (HMU:v "SL" m))) ((< (HMU:v "D" m) 0.0) (HMU:v "HL" m)) (T (HMU:v "HR" m))))
              (if (/= (car ci) "SIN PAVIMENTO")
                (if (HMU:alargar q (cadr (HMU:talud m)) (cadr ci) (HMU:v "OX" m) (HMU:v "OY" m) sec) (setq n (1+ n))
                  (HMU:aviso (strcat (HMU:v "PROG" r) ": no se pudo extender un talud")))))))
        (setq ci (HMU:v "CI" r))
        (if (= (car ci) "VERTICAL")
          (if (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 (cadr (HMU:capas-muro r))) '(100 . "AcDbPolyline") '(90 . 2) '(70 . 0))
                (mapcar '(lambda (p) (list 10 (+ (HMU:v "OX" r) (car p)) (+ (HMU:v "OY" r) (cadr p)))) (cdr ci))
                (list (list -3 (list *HMU:APP* (cons 1000 sec) '(1000 . "VERTICAL")))))) (setq nv (1+ nv)))))))
  (princ (strcat "\nHMUEXT: " (itoa n) " taludes ajustados, " (itoa nv) " verticales comunes."))
  (list n nv))

;;; ---------------- PASO 4: SOMBREADO ----------------
(defun HMU:sombrear (filtro / r t1 n e a ns sc sr rp)
  (regapp *HMU:APP*)
  (setq sc (ssadd) sr (ssadd) n 0 ns 0)
  (if (null filtro) (HMU:borrar-propios nil '("CORTE" "RELL" "RTN" "MEJ")))
  (foreach an (HMU:analizar filtro)
    (setq r (car an))
    (if filtro (HMU:borrar-propios (HMU:v "H" r) '("CORTE" "RELL" "RTN" "MEJ")))
    (if (assoc "ERR" r)
      (if (/= (HMU:v "ERR" r) "sin muro") (HMU:aviso (strcat (HMU:v "PROG" r) ": " (HMU:v "ERR" r))))
      (progn
        (setq ns (1+ ns))
        (foreach m (list r (cadr an))
          (if (and m (assoc "A-CORTE" m))
            (progn
              (setq t1 (strcat "05-" (HMU:v "TIPO" m)) rp (/= (HMU:v "CUENTA" m) "SI"))
              (if rp (HMU:capas-muro m)
                (progn
                  (HMU:capa (strcat t1 "-EXC") 30 "50" "Excavacion no clasificada para estructuras")
                  (HMU:capa (strcat t1 "-RELL") 52 "50" "Relleno para estructuras, dentro de la excavacion")
                  (HMU:capa (strcat t1 "-RTN") 62 "50" "Relleno del muro sobre el terreno natural, hasta el fondo del pavimento")
                  (if (HMU:v "MEJ" m) (HMU:capa (strcat t1 "-MEJ") *HMU:C-MEJ* "50" "Mejoramiento de suelo bajo el solado"))))
              (foreach q (list (list "CORTE" "-EXC" nil) (list "RELL" "-RELL" T) (list "RTN" "-RTN" T) (list "MEJ" "-MEJ" T))
                (if (and (HMU:v (car q) m) (not (and rp (caddr q))))
                  (if (setq e (HMU:hatch (HMU:v (car q) m) (if rp *HMU:C-REP* (strcat t1 (cadr q))) (caddr q) (HMU:v "H" r) (car q) (HMU:v "OX" m) (HMU:v "OY" m)))
                    (progn
                      (ssadd e (if (= (car q) "CORTE") sc sr))
                      (setq n (1+ n) a (HMU:area-obj e))
                      (if (or (vl-catch-all-error-p a) (> (abs (- a (HMU:v (strcat "A-" (car q)) m))) 0.005))
                        (HMU:aviso (strcat (HMU:v "PROG" r) ": el area del sombreado " (car q) " no coincide con la calculada"))))
                    (HMU:aviso (strcat (HMU:v "PROG" r) ": no se creo el sombreado " (car q))))))))))))
  ;; Detras de las lineas, con el rayado de corte sobre el relleno
  (if (> (sslength sc) 0) (command "_.DRAWORDER" sc "" "_B"))
  (if (> (sslength sr) 0) (command "_.DRAWORDER" sr "" "_B"))
  (princ (strcat "\nHMUHATCH: " (itoa n) " sombreados en " (itoa ns) " secciones."))
  (list ns n))

;;; ---------------- PASO 5: MARCAS ----------------
(defun HMU:nota (txt x y h jus sec clave col / d)
  (setq d (list '(0 . "TEXT") '(100 . "AcDbEntity") (cons 8 (HMU:capa *HMU:C-OBS* 7 nil "Lado del muro, avisos y leyenda de HMU")) (cons 62 col) '(100 . "AcDbText")
                (list 10 x y 0.0) (cons 40 h) (cons 1 txt) (cons 72 jus) (list 11 x y 0.0) '(100 . "AcDbText") '(73 . 0)
                (list -3 (list *HMU:APP* (cons 1000 sec) (cons 1000 clave)))))
  (entmakex d))

(defun HMU:marcar (filtro / r o sec e d x col old n cu xm ox oy k ms q x0 y0 fr an)
  (regapp *HMU:APP*)
  (if (null filtro) (HMU:borrar-propios nil '("LADO" "MOTIVO")))
  (setq n 0 fr (ssadd) ms (HMU:marcos) cu (mapcar '(lambda (c) (cons (car c) 0)) *HMU:COLORES*))
  (foreach a (HMU:analizar filtro)
    (setq r (car a) o (cadr a) sec (HMU:v "H" r) e (handent sec) d (entget e (list *HMU:APP*)) x (HMU:reg d)
          old (cond ((= (cadr x) "MARCO") (cdr (assoc 1070 (cddr x)))) ((HMU:dxf 62 d)) (T 256))
          an (if (= (cadr x) "MARCO") (cdr (assoc 1040 (cddr x))) (HMU:dxf 43 d))
          col (cadr (assoc (caddr a) *HMU:COLORES*)))
    (if filtro (HMU:borrar-propios sec '("LADO" "MOTIVO")))
    (if (entmod (append (HMU:grosor (HMU:color (vl-remove (assoc -3 d) d) col) *HMU:ANCHO-MARCO*)
                  (list (list -3 (append (list *HMU:APP* (cons 1000 sec) '(1000 . "MARCO") (cons 1070 old)) (if an (list (cons 1040 an))))))))
      (progn (ssadd e fr) (setq n (1+ n))) (HMU:aviso (strcat (HMU:v "PROG" r) ": no se pudo colorear el marco")))
    (setq cu (subst (cons (caddr a) (1+ (cdr (assoc (caddr a) cu)))) (assoc (caddr a) cu) cu))
    (setq q (assoc sec ms) ox (+ (cadr q) (/ (nth 3 q) 2.0)) oy (+ (caddr q) (nth 4 q)) x0 (cadr q))
    (if (assoc "D" r)
      (foreach m (list r o)
        (if m
          (progn (setq xm (if (HMU:v "C1" m) (/ (+ (HMU:v "C1" m) (HMU:v "C2" m)) 2.0) (- (car (cadr (HMU:talud m))) (* -4.0 (- (HMU:v "D" m)))))
                       xm (max (- 5.5 (/ (nth 3 q) 2.0)) (min (- (/ (nth 3 q) 2.0) 5.5) xm)))
                 (HMU:nota (strcat "MURO LADO " (HMU:lado (HMU:v "D" m)) (cond ((= (HMU:v "CUENTA" m) "REPETIDO") " (REPETIDO)") ((= (HMU:v "CUENTA" m) "NO PROCESADO") " (SIN MEDIR)") (T "")))
                           (+ ox xm) (+ oy *HMU:Y-LADO* (if (eq m r) 0.0 -0.9)) *HMU:H-TXT* 1 sec "LADO" 256)))))
    (setq k 0)
    (foreach m (cadddr a)
      (HMU:nota m (+ x0 1.5) (+ oy *HMU:Y-MOT* (* k -0.8)) (* 0.8 *HMU:H-TXT*) 0 sec "MOTIVO" col) (setq k (1+ k))))
  (if (> n 0) (command "_.DRAWORDER" fr "" "_F"))
  (if (null filtro)
    (progn
      (HMU:borrar-propios nil '("LEYENDA"))
      (setq x0 (apply 'min (mapcar 'cadr ms)) y0 (+ (apply 'max (mapcar '(lambda (m) (+ (caddr m) (nth 4 m))) ms)) 24.0))
      (HMU:nota "LEYENDA - RESULTADO DEL METRADO DE MUROS POR SECCION" x0 y0 2.0 0 "LEYENDA" "LEYENDA" 256)
      (foreach c *HMU:COLORES*
        (setq y0 (- y0 3.5))
        (entmakex (list '(0 . "SOLID") (cons 8 *HMU:C-OBS*) (cons 62 (cadr c)) (list 10 x0 y0 0.0) (list 11 (+ x0 4.0) y0 0.0) (list 12 x0 (+ y0 1.6) 0.0) (list 13 (+ x0 4.0) (+ y0 1.6) 0.0)
          (list -3 (list *HMU:APP* '(1000 . "LEYENDA") '(1000 . "LEYENDA")))))
        (HMU:nota (strcat (car c) ": " (caddr c) " (" (itoa (cdr (assoc (car c) cu))) ")") (+ x0 6.0) y0 1.5 0 "LEYENDA" "LEYENDA" 256))))
  (princ (strcat "\nHMUMARCA: " (itoa n) " marcos coloreados."))
  cu)

;;; ---------------- PASO 6: REPORTE ----------------
(defun HMU:num (s / i) (if (setq i (vl-string-search "=" s)) (atof (substr s (+ i 2))) 0.0))

(defun HMU:clave (r) (strcat (HMU:v "CORR" r) "|" (HMU:v "MURO" r) "|" (HMU:v "PROG" r)))

(defun HMU:reporte (filtro / fn f r av n k mu fm g va tt lm rs q2 kk fr)
  (setq fn (HMU:csv-nombre "reporte") n 0 k 1)
  (while (findfile fn) (setq k (1+ k) fn (HMU:csv-nombre (strcat "reporte_" (itoa k)))))
  (setq fm (HMU:csv-nombre "metrado") k 1)
  (while (findfile fm) (setq k (1+ k) fm (HMU:csv-nombre (strcat "metrado_" (itoa k)))))
  (setq f (open fn "w") g (open fm "w"))
  (write-line "corredor;muro;progresiva;lado;tipo;H_etiqueta;marco;A_corte_m2;A_relleno_bajo_TN_m2;A_relleno_sobre_TN_m2;A_relleno_total_m2;A_mejoramiento_m2;corte_omitido_explanaciones_m2_INFORMATIVO;avisos" g)
  (write-line "corredor;muro;marco;progresiva;lado;tipo;H_etiqueta;cuenta;marco_par;cota_corona;cota_cimentacion;corona_menos_cimentacion;H_menos_diferencia;A_corte_m2;A_relleno_bajo_TN_m2;A_relleno_sobre_TN_m2;A_relleno_total_m2;A_bajoTN_via_m2;A_bajoTN_frente_m2;A_solado_m2;A_mejoramiento_bajo_solado_m2;A_corte_omitido_explanaciones_m2;cierre_via;estado;avisos" f)
  (foreach a (vl-sort (HMU:analizar filtro) '(lambda (a b) (< (HMU:clave (car a)) (HMU:clave (car b)))))
    (setq r (car a) mu nil)
    (if (= (HMU:v "MURO" r) "SIN EJE") (HMU:aviso (strcat (HMU:v "PROG" r) " (" (HMU:v "H" r) "): marco sin rotulo de muro y corredor")))
    (foreach m (list r (cadr a))
      (if m
        (progn
          (setq av (if (eq m r) (apply 'strcat (mapcar '(lambda (q) (strcat q ". ")) (cadddr a))) ""))
          (if (and (assoc "ZK" m) (> (abs (- (HMU:v "HM" m) (- (HMU:v "ZK" m) (HMU:v "ZC" m)))) 0.05)) (setq av (strcat av "H no coincide con corona menos cimentacion. ")))
          (if (and (assoc "C1" m) (= (HMU:v "TIPO" m) "MSR")) (setq av (strcat av "Etiquetado MSR con trazo de pantalla y zapata. ")))
          (if (and (= (HMU:v "CUENTA" m) "SI") (assoc "A-CORTE" m))
            (progn
              (setq va (list (HMU:v "A-CORTE" m) (HMU:v "A-RELL" m) (HMU:v "A-RTN" m) (+ (HMU:v "A-RELL" m) (HMU:v "A-RTN" m)) (HMU:v "A-MEJ" m) (HMU:v "A-CSP" m))
                    tt (if tt (mapcar '+ tt va) va))
              ;; Resumen por muro: (clave prog-ini prog-fin n tipos Hmin Hmax sumas)
              (setq kk (strcat (HMU:v "CORR" m) ";" (HMU:v "MURO" m) ";" (HMU:lado (HMU:v "D" m))) q2 (assoc kk rs))
              (if (null q2)
                (setq rs (cons (list kk (HMU:v "PROG" m) (HMU:v "PROG" m) 1 (HMU:v "TIPO" m) (HMU:v "HM" m) (HMU:v "HM" m) va) rs))
                (setq rs (subst (list kk (if (< (HMU:nprog (HMU:v "PROG" m)) (HMU:nprog (nth 1 q2))) (HMU:v "PROG" m) (nth 1 q2))
                                         (if (> (HMU:nprog (HMU:v "PROG" m)) (HMU:nprog (nth 2 q2))) (HMU:v "PROG" m) (nth 2 q2))
                                         (1+ (nth 3 q2)) (if (vl-string-search (HMU:v "TIPO" m) (nth 4 q2)) (nth 4 q2) (strcat (nth 4 q2) "+" (HMU:v "TIPO" m)))
                                         (min (nth 5 q2) (HMU:v "HM" m)) (max (nth 6 q2) (HMU:v "HM" m)) (mapcar '+ (nth 7 q2) va)) q2 rs)))
              (setq lm (cons (cons (HMU:clave m) (strcat (HMU:v "CORR" m) ";" (HMU:v "MURO" m) ";" (HMU:v "PROG" m) ";" (HMU:lado (HMU:v "D" m)) ";" (HMU:v "TIPO" m) ";" (rtos (HMU:v "HM" m) 2 2) ";" (HMU:v "H" m)
                (apply 'strcat (mapcar '(lambda (x) (strcat ";" (rtos x 2 3))) va)) ";" av)) lm))))
          (write-line (strcat (HMU:v "CORR" m) ";" (HMU:v "MURO" m) ";" (HMU:v "H" m) ";" (HMU:v "PROG" m) ";" (if (assoc "D" m) (HMU:lado (HMU:v "D" m)) "") ";"
            (cond ((HMU:v "TIPO" m)) ((assoc "MURO" (HMU:v "ETI" m)) (substr (nth 2 (assoc "MURO" (HMU:v "ETI" m))) 1 3)) (T "")) ";"
            (cond ((HMU:v "HM" m) (rtos (HMU:v "HM" m) 2 2)) ((assoc "MURO" (HMU:v "ETI" m)) (rtos (HMU:num (nth 2 (assoc "MURO" (HMU:v "ETI" m)))) 2 2)) (T "")) ";"
            (cond ((HMU:v "CUENTA" m)) ((= (HMU:v "ERR" m) "sin muro") "") (T "NO PROCESADO")) ";" (cond ((HMU:v "PAR" m)) (T "")) ";"
            (if (assoc "ZK" m) (strcat (rtos (HMU:v "ZK" m) 2 3) ";" (rtos (HMU:v "ZC" m) 2 3) ";" (rtos (- (HMU:v "ZK" m) (HMU:v "ZC" m)) 2 3) ";" (rtos (- (HMU:v "HM" m) (- (HMU:v "ZK" m) (HMU:v "ZC" m))) 2 3)) ";;;")
            (if (assoc "A-CORTE" m)
              (progn (setq n (1+ n))
                (apply 'strcat (mapcar '(lambda (x) (strcat ";" (rtos x 2 3)))
                  (list (HMU:v "A-CORTE" m) (HMU:v "A-RELL" m) (HMU:v "A-RTN" m) (+ (HMU:v "A-RELL" m) (HMU:v "A-RTN" m)) (HMU:v "A-RVIA" m)
                        (- (HMU:v "A-RELL" m) (HMU:v "A-RVIA" m)) (HMU:v "A-SOL" m) (HMU:v "A-MEJ" m) (HMU:v "A-CSP" m)))))
              ";;;;;;;;;")
            ";" (cond ((car (HMU:v "CI" m))) (T "")) ";" (if (eq m r) (caddr a) "") ";" av) f)))))
  (foreach q (vl-sort lm '(lambda (a b) (< (car a) (car b)))) (write-line (cdr q) g))
  (if tt (write-line (strcat "TOTAL DE COMPROBACION (suma de areas, no es volumen);;;;;;" (apply 'strcat (mapcar '(lambda (x) (strcat ";" (rtos x 2 3))) tt)) ";") g))
  (close f) (close g)
  (setq fr (HMU:csv-nombre "resumen") k 1)
  (while (findfile fr) (setq k (1+ k) fr (HMU:csv-nombre (strcat "resumen_" (itoa k)))))
  (setq f (open fr "w"))
  (write-line "corredor;muro;lado;progresiva_inicial;progresiva_final;secciones_medidas;tipos;H_min;H_max;CONTROL_suma_A_corte_m2;CONTROL_suma_A_relleno_bajo_TN_m2;CONTROL_suma_A_relleno_sobre_TN_m2;CONTROL_suma_A_relleno_total_m2;CONTROL_suma_A_mejoramiento_m2;CONTROL_suma_corte_omitido_m2" f)
  (foreach q (vl-sort rs '(lambda (a b) (< (car a) (car b))))
    (write-line (strcat (car q) ";" (nth 1 q) ";" (nth 2 q) ";" (itoa (nth 3 q)) ";" (nth 4 q) ";" (rtos (nth 5 q) 2 2) ";" (rtos (nth 6 q) 2 2)
      (apply 'strcat (mapcar '(lambda (x) (strcat ";" (rtos x 2 3))) (nth 7 q)))) f))
  (close f)
  (princ (strcat "\nHMUREP: " (itoa n) " muros con areas. " fn))
  (list n fn fm fr))

;;; ---------------- EJECUCION (un solo U, *error*) ----------------
(defun HMU:ejecutar (fn args / *error* doc eco res)
  (if (setq doc (vlax-get-acad-object)) (setq doc (vla-get-ActiveDocument doc)))
  (defun *error* (msg)
    (if eco (setvar "CMDECHO" eco))
    (setq *HMU:UNA* nil *HMU:MEMO* nil)
    (if doc (vl-catch-all-apply 'vla-EndUndoMark (list doc)))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*"))) (princ (strcat "\nError: " msg)))
    (princ))
  (setq eco (getvar "CMDECHO") *HMU:AVISOS* nil *HMU:CREADAS* nil)
  (if doc (vla-StartUndoMark doc))
  (setvar "CMDECHO" 0)
  (setq res (apply fn args))
  (setvar "CMDECHO" eco)
  (if doc (vla-EndUndoMark doc))
  (setq eco nil)
  (foreach s (reverse *HMU:AVISOS*) (if (not (member s eco)) (progn (princ (strcat "\n  - " s)) (setq eco (cons s eco)))))
  res)

;;; Todos los pasos con una sola lectura del dibujo: el analisis parte siempre de la geometria original
(defun HMU:todo (/ r)
  (HMU:preparar)
  (setq *HMU:UNA* T *HMU:MEMO* nil)
  (foreach f '(HMU:capas HMU:extender HMU:sombrear HMU:marcar HMU:reporte) (setq r (cons (apply f '(nil)) r)))
  (setq *HMU:UNA* nil *HMU:MEMO* nil)
  (reverse r))

;;; ---------------- COMANDOS ----------------
(defun c:HMUTODO ()
  (if (HMU:confirmar "\nSe haran todos los pasos en todas las secciones: preparar, capas, extender, sombrear, marcar y reportar. Continuar?") (HMU:ejecutar 'HMU:todo nil))
  (princ))
(defun HMU:pedir (/ s)
  (setq s (getstring "\nProgresiva o handle del marco <todas>: "))
  (if (= s "") nil s))
(defun HMU:confirmar (msg) (initget "Si No") (/= (getkword (strcat msg " [Si/No] <Si>: ")) "No"))

(defun c:HMUPREP ()
  (if (HMU:confirmar (strcat "\nSe ocultaran " (itoa (length *HMU:OCULTAR*)) " capas y se uniran los marcos. Continuar?"))
    (HMU:ejecutar 'HMU:preparar nil))
  (princ))
(defun c:HMUCAPAS (/ s)
  (setq s (HMU:pedir))
  (if (HMU:confirmar "\nSe moveran a capas de metrado el muro, el corte, la etiqueta y las cotas. Continuar?") (HMU:ejecutar 'HMU:capas (list s)))
  (princ))
(defun c:HMUHATCH (/ s)
  (setq s (HMU:pedir))
  (if (HMU:confirmar "\nSe crearan los sombreados (reemplaza los hechos antes por HMU). Continuar?") (HMU:ejecutar 'HMU:sombrear (list s)))
  (princ))
(defun c:HMUEXT (/ s)
  (setq s (HMU:pedir))
  (if (HMU:confirmar "\nSe extendera el corte del lado de la via hasta el fondo del pavimento. Continuar?") (HMU:ejecutar 'HMU:extender (list s)))
  (princ))
(defun c:HMUMARCA (/ s)
  (setq s (HMU:pedir))
  (if (HMU:confirmar "\nSe colorearan los marcos y se anotara el lado del muro. Continuar?") (HMU:ejecutar 'HMU:marcar (list s)))
  (princ))
(defun c:HMUREP () (HMU:ejecutar 'HMU:reporte (list (HMU:pedir))) (princ))
(defun c:HMUREV () (if (HMU:confirmar "\nDevolver capas, taludes y colores, y borrar lo creado por HMU?") (HMU:ejecutar 'HMU:revertir nil)) (princ))
(defun c:HMU (/ op)
  (initget "Preparar Capas Extender Hatch Marcar Reporte")
  (setq op (getkword "\nHatchMuros [Preparar/Capas/Extender/Hatch/Marcar/Reporte]: "))
  (cond ((= op "Preparar") (c:HMUPREP)) ((= op "Capas") (c:HMUCAPAS)) ((= op "Extender") (c:HMUEXT)) ((= op "Hatch") (c:HMUHATCH)) ((= op "Marcar") (c:HMUMARCA)) ((= op "Reporte") (c:HMUREP)))
  (princ))
(defun c:HMUAYUDA ()
  (princ "\nHMUPREP oculta capas y une marcos | HMUCAPAS mueve a capas | HMUEXT extiende el corte | HMUHATCH sombrea | HMUMARCA colorea y anota | HMUREP reporte CSV | HMUTODO todos los pasos | HMUREV revierte todo")
  (princ))

(princ (strcat "\nHatchMuros v" *HMU:VERSION* " cargado. Comando: HMU (ayuda: HMUAYUDA)."))
(princ)
