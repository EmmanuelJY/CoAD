(defun vs_sig (o / mn mx) (vla-GetBoundingBox o 'mn 'mx) (setq mn (vlax-safearray->list mn) mx (vlax-safearray->list mx))
  (list (rtos (vla-get-Area o) 2 2) (/ (length (vlax-get o 'Coordinates)) 2) (rtos (- (car mx) (car mn)) 2 2) (rtos (- (cadr mx) (cadr mn)) 2 2) (/ (+ (car mn) (car mx)) 2.0) (/ (+ (cadr mn) (cadr mx)) 2.0)))
(defun vs_orig (f / d r)
  (setq d (vla-GetInterfaceObject (vlax-get-acad-object) "ObjectDBX.AxDbDocument.26")) (vla-Open d f :vlax-true) (setq r nil)
  (vlax-for o (vla-get-ModelSpace d) (if (and (= (vla-get-ObjectName o) "AcDbPolyline") (> (vla-get-Area o) 0.3)) (setq r (cons (cons (vla-get-Layer o) (vs_sig o)) r))))
  (vlax-release-object d) r)
(defun vs_vps (/ ss i e r c t1 tw h w ang cx cy)
  (setq ss (ssget "X" '((0 . "VIEWPORT"))) i 0 r nil)
  (repeat (sslength ss) (setq e (entget (ssname ss i)) i (1+ i))
    (if (/= (cdr (assoc 69 e)) 1) (progn
      (setq c (cdr (assoc 12 e)) t1 (cdr (assoc 17 e)) tw (cdr (assoc 51 e)) h (cdr (assoc 45 e)) w (* h (/ (cdr (assoc 40 e)) (cdr (assoc 41 e)))))
      (setq ang (- tw) cx (+ (car t1) (- (* (car c) (cos ang)) (* (cadr c) (sin ang)))) cy (+ (cadr t1) (+ (* (car c) (sin ang)) (* (cadr c) (cos ang)))))
      (if (and (< w 400) (/= (cdr (assoc 410 e)) "Model") T) (setq r (cons (list cx cy w h tw (cdr (assoc 410 e))) r))))))
  r)
(defun vs_in (x y v / dx dy a u w) (setq dx (- x (nth 0 v)) dy (- y (nth 1 v)) a (nth 4 v) u (+ (* dx (cos a)) (* dy (sin a))) w (- (* dy (cos a)) (* dx (sin a))))
  (and (<= (abs u) (/ (nth 2 v) 2.0)) (<= (abs w) (/ (nth 3 v) 2.0))))
(defun vs_run (f / bp bx by ss i o g orig vps tot vis hid none lst c lays hidl)
  (setq alt 0 bp (ml_subbox) bx (car bp) by (cadr bp) orig (vs_orig f) vps (vs_vps) tot 0 vis 0 hid 0 none 0 hidl nil)
  (setq ss (ssget "X" '((0 . "LWPOLYLINE") (410 . "Model"))) i 0)
  (repeat (sslength ss) (setq o (vlax-ename->vla-object (ssname ss i)) i (1+ i))
    (if (and (not (wcmatch (strcase (vla-get-Layer o)) "00-*,_*")) (> (vla-get-Area o) 0.3)) (progn
      (setq g (vs_sig o))
      (if (and (> (nth 4 g) bx) (< (nth 4 g) (+ bx 148)) (< (nth 5 g) by) (> (nth 5 g) (- by 105))) (progn
        (setq tot (1+ tot) lst (vl-remove-if-not '(lambda (q) (and (equal (cadr q) (car g)) (= (caddr q) (cadr g)) (equal (nth 3 q) (caddr g)) (equal (nth 4 q) (nth 3 g)))) orig))
        (cond ((null lst) (setq none (1+ none)))
              ((vl-some '(lambda (q) (vl-some '(lambda (v) (vs_in (nth 5 q) (nth 6 q) v)) vps)) lst) (setq vis (1+ vis)) (if (vl-some '(lambda (q) (not (vl-some '(lambda (v) (vs_in (nth 5 q) (nth 6 q) v)) vps))) lst) (setq alt (1+ alt))))
              (T (setq hid (1+ hid) hidl (cons (list (vla-get-Handle o) (car g) (rtos (nth 4 g) 2 1) (rtos (nth 5 g) 2 1) (length lst)) hidl)))))))))
  (list tot vis hid none (length vps) hidl alt))



