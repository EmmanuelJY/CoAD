;;; Trazo_Fronteras_corregido.lsp - Comando TRAZAFRONTERA
;;; Red recta 2D en XY mundial. Salida a Z=0.
;;; Inicio: proyeccion sobre el segmento mas cercano.
;;; Prioridad: menor Y mundial; empate: menor distancia a X final.
;;; Si no queda otro tramo sin recorrer, admite subir o alejarse de X final.
;;; En callejon prolonga horizontalmente hasta el primer cruce o X final.
(vl-load-com)

(defun tf:sub (a b) (mapcar '- a b))
(defun tf:add (a b) (mapcar '+ a b))
(defun tf:scale (a k) (mapcar '(lambda (v) (* v k)) a))
(defun tf:dot (a b) (+ (* (car a) (car b)) (* (cadr a) (cadr b))))
(defun tf:cross (a b) (- (* (car a) (cadr b)) (* (cadr a) (car b))))
(defun tf:d2 (a b) (tf:dot (tf:sub a b) (tf:sub a b)))
(defun tf:near (a b) (<= (tf:d2 a b) (* *tf-tol* *tf-tol*)))
(defun tf:xy (p) (list (car p) (cadr p)))
(defun tf:project (p a b / v den par)
  (setq v (tf:sub b a) den (tf:dot v v))
  (if (> den 0.0)
    (progn
      (setq par (max 0.0 (min 1.0 (/ (tf:dot (tf:sub p a) v) den))))
      (tf:add a (tf:scale v par)))
    a))
(defun tf:on (p a b) (tf:near p (tf:project p a b)))

;;; Incluye contactos de extremos y extremos de solapes colineales.
(defun tf:intersections (a b c d / r s den par1 par2 out p)
  (setq r (tf:sub b a) s (tf:sub d c) den (tf:cross r s))
  (if (> (abs den) (* 1e-12 (sqrt (* (tf:dot r r) (tf:dot s s)))))
    (progn
      (setq par1 (/ (tf:cross (tf:sub c a) s) den)
            par2 (/ (tf:cross (tf:sub c a) r) den)
            p (tf:add a (tf:scale r par1)))
      (if (and (tf:on p a b) (tf:on p c d)) (list p)))
    (progn
      (foreach p (list a b c d)
        (if (and (tf:on p a b) (tf:on p c d)) (setq out (cons p out))))
      out)))

;;; Rechaza arcos, mallas, 3D y polilineas ajustadas/spline.
(defun tf:segments (en / data flags typ normal ob n i p q out bad item)
  (setq data (entget en) typ (cdr (assoc 0 data))
        flags (cdr (assoc 70 data)) normal (cdr (assoc 210 data)))
  (if (not flags) (setq flags 0))
  (setq bad (or (/= 0 (logand flags 126))
                (and normal (not (equal normal '(0.0 0.0 1.0) 1e-8)))))
  (if (= typ "LWPOLYLINE")
    (foreach item data
      (if (and (= (car item) 42) (/= (cdr item) 0.0)) (setq bad T)))
    (progn
      (setq item (entnext en))
      (while (and item (= "VERTEX" (cdr (assoc 0 (entget item)))))
        (if (and (assoc 42 (entget item))
                 (/= 0.0 (cdr (assoc 42 (entget item))))) (setq bad T))
        (setq item (entnext item)))))
  (if (not bad)
    (progn
      (setq ob (vlax-ename->vla-object en)
            n (fix (vlax-curve-getEndParam ob)) i 0)
      (while (< i n)
        (setq p (tf:xy (vlax-curve-getPointAtParam ob i))
              q (tf:xy (vlax-curve-getPointAtParam ob (1+ i))))
        (if (not (tf:near p q)) (setq out (cons (list p q) out)))
        (setq i (1+ i)))
      (reverse out))))

(defun tf:unique (pts / out p)
  (foreach p pts
    (if (not (vl-some '(lambda (q) (tf:near p q)) out))
      (setq out (cons p out))))
  (reverse out))

;;; Divide cada lado en todos los cruces, solapes e inicio proyectado.
(defun tf:split (segs start / out s other cuts ordered a b)
  (foreach s segs
    (setq cuts (list (car s) (cadr s)))
    (if (tf:on start (car s) (cadr s)) (setq cuts (cons start cuts)))
    (foreach other segs
      (setq cuts (append cuts (tf:intersections
                    (car s) (cadr s) (car other) (cadr other)))))
    (setq ordered (vl-sort (tf:unique cuts)
                    '(lambda (p q) (< (tf:d2 p (car s)) (tf:d2 q (car s))))))
    (while (cdr ordered)
      (setq a (car ordered) b (cadr ordered))
      (if (not (tf:near a b)) (setq out (cons (list a b) out)))
      (setq ordered (cdr ordered))))
  (reverse out))

;;; Un cruce nuevo divide tambien el segmento alcanzado.
(defun tf:insert (p edges / out e)
  (foreach e edges
    (if (and (tf:on p (car e) (cadr e))
             (not (tf:near p (car e))) (not (tf:near p (cadr e))))
      (setq out (cons (list (car e) p) (cons (list p (cadr e)) out)))
      (setq out (cons e out))))
  (reverse out))
(defun tf:used (a b used)
  (vl-some '(lambda (e) (or (and (tf:near a (car e)) (tf:near b (cadr e)))
                                (and (tf:near b (car e)) (tf:near a (cadr e))))) used))
;;; Compara todos los tramos incidentes sin recorrer, sin exigir mejora.
;;; Primero el vertice de menor Y; si empatan en Y, el mas proximo a X final.
(defun tf:best (p end edges used / e q best dx bestdx)
  (foreach e edges
    (setq q nil)
    (cond ((tf:near p (car e)) (setq q (cadr e)))
          ((tf:near p (cadr e)) (setq q (car e))))
    (if (and q (not (tf:used p q used)))
      (progn
        (setq dx (abs (- (car q) (car end))))
        (if (or (not best)
                (< (cadr q) (- (cadr best) *tf-tol*))
                (and (<= (abs (- (cadr q) (cadr best))) *tf-tol*)
                     (< dx (- bestdx *tf-tol*))))
          (setq best q bestdx dx)))))
  best)

;;; Busca sobre el segmento horizontal limitado por X final.
;;; Los solapes horizontales tambien pueden ofrecer un punto de entrada.
(defun tf:ray (p ex edges / target e hits h d bd best)
  (setq target (list ex (cadr p)))
  (foreach e edges
    (setq hits (tf:intersections p target (car e) (cadr e)))
    (foreach h hits
      (setq d (tf:d2 p h))
      (if (and (> d (* *tf-tol* *tf-tol*)) (or (not best) (< d bd)))
        (setq best h bd d))))
  (if best best target))
(defun tf:append-point (pts p)
  ;; AutoLISP LAST devuelve el ultimo elemento, no una sublista.
  ;; Para una lista de puntos, (last pts) ya es el punto (X Y).
  (if (and pts (tf:near (last pts) p)) pts (append pts (list p))))
(defun tf:make (pts / data p)
  (setq data (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
                   (cons 8 (getvar "CLAYER")) '(100 . "AcDbPolyline")
                   (cons 90 (length pts)) '(70 . 0) '(38 . 0.0)))
  (foreach p pts (setq data (append data (list (cons 10 p)))))
  (entmakex data))

(defun c:TRAZAFRONTERA (/ *error* *tf-tol* ss i part segs skipped
                           start end projected bd d s edges p q pts used
                           ex ratio done guard limit result)
  (defun *error* (msg)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq *tf-tol* 1e-6 limit 10000)
  (prompt "\nSeleccione polilineas 2D de segmentos rectos: ")
  (setq ss (ssget '((0 . "LWPOLYLINE,POLYLINE"))))
  (if ss
    (progn
      (setq i 0 skipped 0)
      (while (< i (sslength ss))
        (setq part (tf:segments (ssname ss i)))
        (if part (setq segs (append segs part)) (setq skipped (1+ skipped)))
        (setq i (1+ i)))
      (if (> skipped 0)
        (princ (strcat "\nPolilineas incompatibles o sin lados utiles omitidas: " (itoa skipped))))
      (if segs
        (progn
          (setq start (getpoint "\nIndique el punto inicial sobre la red: "))
          (if start (setq end (getpoint start "\nIndique el punto final: ")))
          (if (and start end)
            (progn
              (setq start (tf:xy (trans start 1 0)) end (tf:xy (trans end 1 0)))
              (foreach s segs
                (setq q (tf:project start (car s) (cadr s)) d (tf:d2 start q))
                (if (or (not bd) (< d bd)) (setq projected q bd d)))
              (if (> bd (* *tf-tol* *tf-tol*))
                (princ "\nInicio ajustado al punto mas cercano de la red."))
              (setq edges (tf:split segs projected) p projected pts (list p)
                    ex (car end) guard 0)
              (while (and (not done) (< guard limit))
                (setq guard (1+ guard))
                (if (<= (abs (- (car p) ex)) *tf-tol*)
                  (setq pts (tf:append-point pts end) done T)
                  (progn
                    (setq q (tf:best p end edges used))
                    (if q
                      (progn
                        (setq used (cons (list p q) used))
                        (if (and (/= (car p) (car q))
                                 (<= (* (- (car p) ex) (- (car q) ex)) 0.0))
                          (progn
                            (setq ratio (/ (- ex (car p)) (- (car q) (car p)))
                                  q (list ex (+ (cadr p) (* ratio (- (cadr q) (cadr p)))))
                                  pts (tf:append-point pts q)
                                  pts (tf:append-point pts end) done T))
                          (setq pts (tf:append-point pts q) p q)))
                      (progn
                        (setq q (tf:ray p ex edges))
                        (if (tf:used p q used)
                          (setq done 'blocked)
                          (setq used (cons (list p q) used)
                                edges (tf:insert q edges)
                                pts (tf:append-point pts q) p q)))))))
              (cond
                ((or (not done) (eq done 'blocked))
                 (prompt "\nRecorrido detenido por ciclo o limite de pasos. No se crea una frontera incompleta."))
                ((< (length pts) 2) (prompt "\nInicio y final coinciden; no hay longitud de trazo."))
                ((setq result (tf:make pts)) (prompt "\nPolilinea de frontera creada."))
                (T (prompt "\nNo se pudo crear la polilinea."))))))
        (prompt "\nLa seleccion no contiene segmentos rectos 2D compatibles.")))
    (prompt "\nNo se seleccionaron polilineas."))
  (princ))
(princ "\nTRAZAFRONTERA cargado. Escriba TRAZAFRONTERA para iniciar.")
(princ)
