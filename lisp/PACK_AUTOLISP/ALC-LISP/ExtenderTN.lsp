;;; ===========================================================================
;;;  ExtenderTN.lsp  (v3)
;;;  Comando: EXTTN
;;;
;;;  - Selección de objetos; identifica:
;;;      TN   : LWPOLYLINE en la capa AIR.A3-TN (es la que se modifica)
;;;      EMBO : LINE, LWPOLYLINE o POLYLINE en la capa A03_EMBO (o A3_EMBO)
;;;  - Cada elemento EMBO (línea o polilínea) se asigna a la TN más cercana.
;;;    Los límites de una TN = X mínima y X máxima de TODOS los vértices
;;;    (inicio/fin de líneas, vértices de polilíneas) de sus elementos EMBO.
;;;  - Extremo IZQUIERDO de la TN (menor X): si X > Xmin se prolonga a Xmin.
;;;    Extremo DERECHO  de la TN (mayor X): si X < Xmax se prolonga a Xmax.
;;;  - La prolongación sigue la pendiente del segmento extremo:
;;;      Y = Y0 + m * (Xlim - X0)
;;;    Segmento recto -> se desplaza el vértice extremo sobre la misma recta.
;;;    Segmento arco  -> se agrega un tramo recto tangente al arco.
;;;  - Admite TN dibujadas en cualquier sentido, vértices duplicados en los
;;;    extremos, normal invertida (OCS) y elevación.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuración de capas (se aceptan varios nombres) -------------------
(setq *EXTTN-CAPAS-TN*   '("AIR.A3-TN"))
(setq *EXTTN-CAPAS-EMBO* '("A03_EMBO" "A3_EMBO"))
(setq *EXTTN-TOL*        1e-6)

;; ---- Utilidades -----------------------------------------------------------

(defun _exttn-en-lista (lay lst)
  (member (strcase lay) (mapcar 'strcase lst))
)

(defun _exttn-ang (p q)
  (atan (- (cadr q) (cadr p)) (- (car q) (car p)))
)

(defun _exttn-r (x) (rtos x 2 3))

;; Vértices OCS (x y) de una LWPOLYLINE
(defun _exttn-ocs-pts (ent / r)
  (foreach g (entget ent)
    (if (= (car g) 10)
      (setq r (cons (list (cadr g) (caddr g)) r))))
  (reverse r)
)

(defun _exttn-elev (ent / e)
  (if (setq e (cdr (assoc 38 (entget ent)))) e 0.0)
)

(defun _exttn->w (p ent el)
  (trans (list (car p) (cadr p) el) ent 0)
)

;; Vértices en WCS de una LINE / LWPOLYLINE / POLYLINE
(defun _exttn-vertices (ent / typ ep i r)
  (setq typ (cdr (assoc 0 (entget ent))))
  (if (= typ "LINE")
    (list (vlax-curve-getStartPoint ent) (vlax-curve-getEndPoint ent))
    (progn
      (setq ep (vlax-curve-getEndParam ent) i 0)
      (while (<= i (+ ep 1e-9))
        (setq r (cons (vlax-curve-getPointAtParam ent i) r)
              i (1+ i)))
      (reverse r)
    )
  )
)

;; (xmin ymin xmax ymax)
(defun _exttn-bbox (pts / xs ys)
  (setq xs (mapcar 'car pts) ys (mapcar 'cadr pts))
  (list (apply 'min xs) (apply 'min ys) (apply 'max xs) (apply 'max ys))
)

(defun _exttn-v2d (p)
  (vlax-make-variant
    (vlax-safearray-fill
      (vlax-make-safearray vlax-vbDouble '(0 . 1))
      (list (car p) (cadr p))))
)

(defun _exttn-gap (a b / gx gy)
  (setq gx (max 0.0 (- (max (car a) (car b)) (min (caddr a) (caddr b))))
        gy (max 0.0 (- (max (cadr a) (cadr b)) (min (cadddr a) (cadddr b)))))
  (sqrt (+ (* gx gx) (* gy gy)))
)
(defun _exttn-cen (b)
  (list (/ (+ (car b) (caddr b)) 2.0) (/ (+ (cadr b) (cadddr b)) 2.0))
)

;; TN más cercana a un elemento EMBO. tnBoxes = ((ent box) ...)
(defun _exttn-tn-para (eBox tnBoxes / best bg bc g c)
  (foreach tb tnBoxes
    (setq g (_exttn-gap eBox (cadr tb))
          c (distance (_exttn-cen eBox) (_exttn-cen (cadr tb))))
    (if (or (null best)
            (< g (- bg *EXTTN-TOL*))
            (and (equal g bg *EXTTN-TOL*) (< c bc)))
      (setq best (car tb) bg g bc c))
  )
  best
)

;; Datos de un extremo de la TN: (PuntoWCS AnguloSalidaWCS EsArco)
(defun _exttn-extremo (o ent opts el cual / n j b a angO e q ew qw)
  (setq n (length opts))
  (if (= cual 'INI)
    (progn
      (setq j 1)
      (while (and (< j (1- n))
                  (< (distance (car opts) (nth j opts)) *EXTTN-TOL*))
        (setq j (1+ j)))
      (setq e    (car opts)
            b    (vla-GetBulge o (1- j))
            a    (_exttn-ang (nth (1- j) opts) (nth j opts))
            angO (+ (- a (* 2.0 (atan b))) pi)))
    (progn
      (setq j (- n 2))
      (while (and (> j 0)
                  (< (distance (last opts) (nth j opts)) *EXTTN-TOL*))
        (setq j (1- j)))
      (setq e    (last opts)
            b    (vla-GetBulge o j)
            a    (_exttn-ang (nth j opts) (nth (1+ j) opts))
            angO (+ a (* 2.0 (atan b)))))
  )
  (setq q  (list (+ (car e) (cos angO)) (+ (cadr e) (sin angO)))
        ew (_exttn->w e ent el)
        qw (_exttn->w q ent el))
  (list ew (_exttn-ang ew qw) (not (equal b 0.0 1e-10)))
)

;; Prolongación de un extremo hasta xlim. lado = 'IZQ o 'DER
;; Devuelve (estado PuntoWCS AgregarVertice)
(defun _exttn-calc (info xlim lado / ew a dx d nw)
  (setq ew (car info) a (cadr info) dx (cos a))
  (cond
    ((if (= lado 'IZQ)
       (<= (car ew) (+ xlim *EXTTN-TOL*))
       (>= (car ew) (- xlim *EXTTN-TOL*)))
     (list 'ALCANZA nil nil))
    ((< (abs dx) 1e-9)
     (list 'VERTICAL nil nil))
    (T
     (setq d  (/ (- xlim (car ew)) dx)
           nw (list xlim (+ (cadr ew) (* d (sin a))) (caddr ew)))
     (list 'EXT nw (or (caddr info) (< d 0.0))))
  )
)

(defun _exttn-msg (nombre res)
  (strcat "\n  " nombre ": "
    (cond ((= (car res) 'EXT)      "PROLONGADO")
          ((= (car res) 'ALCANZA)  "ya alcanza el límite")
          ((= (car res) 'VERTICAL) "segmento vertical, no se puede prolongar")))
)

;; ---- Comando principal ----------------------------------------------------
(defun c:EXTTN ( / *error* doc ss i ent typ lay capas nTnHeavy tns tnBoxes
                   embos lims tnE lim o opts el n xmin xmax iniI finI
                   izqEsIni resIni resFin bIni nO nExt nTn nSin)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)) nTnHeavy 0)
  (princ "\nSeleccione los objetos (TN y EMBO): ")
  (if (setq ss (ssget '((0 . "*POLYLINE,LINE"))))
    (progn
      ;; ---- Clasificar ----
      (setq i 0)
      (repeat (sslength ss)
        (setq ent (ssname ss i)
              typ (cdr (assoc 0 (entget ent)))
              lay (vl-string-trim " " (cdr (assoc 8 (entget ent)))))
        (if (not (member (strcase lay) capas))
          (setq capas (cons (strcase lay) capas)))
        (cond
          ((_exttn-en-lista lay *EXTTN-CAPAS-TN*)
           (if (= typ "LWPOLYLINE")
             (setq tns (cons ent tns))
             (setq nTnHeavy (1+ nTnHeavy))))
          ((_exttn-en-lista lay *EXTTN-CAPAS-EMBO*)
           (setq embos (cons (list ent (_exttn-bbox (_exttn-vertices ent))) embos)))
        )
        (setq i (1+ i))
      )

      (if (> nTnHeavy 0)
        (princ (strcat "\nAviso: " (itoa nTnHeavy)
                       " TN no es LWPOLYLINE (polilínea antigua/línea). Conviértala con CONVERTPOLY o PEDIT.")))

      (cond
        ((or (null tns) (null embos))
         (if (null tns)
           (princ "\nNo se encontró ninguna TN (LWPOLYLINE en la capa AIR.A3-TN)."))
         (if (null embos)
           (princ "\nNo se encontró ningún EMBO (línea/polilínea en la capa A03_EMBO)."))
         (princ "\nCapas encontradas en la selección: ")
         (foreach c capas (princ (strcat "[" c "] ")))
        )
        (T
         ;; ---- Cajas de las TN y asignación de cada EMBO a su TN ----
         (foreach tn tns
           (setq tnBoxes
                  (cons (list tn (_exttn-bbox
                                   (mapcar '(lambda (p) (_exttn->w p tn (_exttn-elev tn)))
                                           (_exttn-ocs-pts tn))))
                        tnBoxes)))
         ;; lims = ((tnEnt xmin xmax) ...)
         (foreach em embos
           (setq tnE (_exttn-tn-para (cadr em) tnBoxes)
                 lim (assoc tnE lims))
           (if lim
             (setq lims (subst (list tnE (min (cadr lim) (car (cadr em)))
                                         (max (caddr lim) (caddr (cadr em))))
                               lim lims))
             (setq lims (cons (list tnE (car (cadr em)) (caddr (cadr em))) lims)))
         )

         (vla-StartUndoMark doc)
         (setq nExt 0 nTn 0 nSin 0)
         (foreach ent (reverse tns)
           (setq o    (vlax-ename->vla-object ent)
                 opts (_exttn-ocs-pts ent)
                 n    (length opts)
                 nTn  (1+ nTn)
                 lim  (assoc ent lims))
           (cond
             ((= (vla-get-Closed o) :vlax-true)
              (princ (strcat "\nTN " (itoa nTn) ": cerrada, se omite.")))
             ((< n 2)
              (princ (strcat "\nTN " (itoa nTn) ": sin segmentos, se omite.")))
             ((null lim)
              (setq nSin (1+ nSin))
              (princ (strcat "\nTN " (itoa nTn) ": sin EMBO asociado, se omite.")))
             (T
              (setq el   (_exttn-elev ent)
                    xmin (cadr lim)
                    xmax (caddr lim)
                    iniI (_exttn-extremo o ent opts el 'INI)
                    finI (_exttn-extremo o ent opts el 'FIN)
                    izqEsIni (<= (car (car iniI)) (car (car finI))))
              (if izqEsIni
                (setq resIni (_exttn-calc iniI xmin 'IZQ)
                      resFin (_exttn-calc finI xmax 'DER))
                (setq resIni (_exttn-calc iniI xmax 'DER)
                      resFin (_exttn-calc finI xmin 'IZQ)))

              (princ (strcat "\nTN " (itoa nTn)
                             ": EMBO Xmin=" (_exttn-r xmin)
                             "  Xmax=" (_exttn-r xmax)
                             " | TN X inicio=" (_exttn-r (car (car iniI)))
                             "  X final=" (_exttn-r (car (car finI)))))

              (setq bIni (vla-GetBulge o 0))
              ;; Extremo final primero (no altera índices del inicio)
              (if (= (car resFin) 'EXT)
                (progn
                  (setq nO (trans (cadr resFin) 0 ent))
                  (if (caddr resFin)
                    (progn
                      (vla-AddVertex o n (_exttn-v2d nO))
                      (vla-SetBulge o (1- n) 0.0))
                    (vla-put-Coordinate o (1- n) (_exttn-v2d nO)))
                  (setq nExt (1+ nExt))))
              ;; Extremo inicial
              (if (= (car resIni) 'EXT)
                (progn
                  (setq nO (trans (cadr resIni) 0 ent))
                  (if (caddr resIni)
                    (progn
                      (vla-AddVertex o 0 (_exttn-v2d nO))
                      (vla-SetBulge o 0 0.0)
                      (vla-SetBulge o 1 bIni))
                    (vla-put-Coordinate o 0 (_exttn-v2d nO)))
                  (setq nExt (1+ nExt))))

              (princ (_exttn-msg "Extremo izquierdo" (if izqEsIni resIni resFin)))
              (princ (_exttn-msg "Extremo derecho"   (if izqEsIni resFin resIni)))
             )
           )
         )
         (vla-EndUndoMark doc)
         (princ (strcat "\n--- TN: " (itoa nTn)
                        "  |  Elementos EMBO: " (itoa (length embos))
                        "  |  Extremos prolongados: " (itoa nExt) " ---"))
        )
      )
    )
    (princ "\nNo se seleccionó nada.")
  )
  (princ)
)

(princ "\nExtenderTN v3 cargado. Escriba EXTTN para ejecutar.")
(princ)
