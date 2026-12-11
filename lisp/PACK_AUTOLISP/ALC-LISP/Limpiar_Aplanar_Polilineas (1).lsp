;;; Comando: LIMPAPLAN
;;; Pendiente = dy/dx en WCS XY. 5% = diferencia absoluta < 0.05.
;;; LWPOLYLINE: edita el objeto original y conserva handle y XData.
;;; POLYLINE antigua: convierte a ligera solo si no tiene datos asociados.
(vl-load-com)

(defun lap:flat (p) (list (car p) (cadr p) 0.0))

(defun lap:remove-p (a b c tol / ux uy vx vy lu lv)
  (setq ux (- (car b) (car a)) uy (- (cadr b) (cadr a))
        vx (- (car c) (car b)) vy (- (cadr c) (cadr b))
        lu (sqrt (+ (* ux ux) (* uy uy)))
        lv (sqrt (+ (* vx vx) (* vy vy))))
  (cond
    ((or (< lu 1e-10) (< lv 1e-10)) T)
    ;; No borrar retornos ni cambios de sentido.
    ((<= (+ (* ux vx) (* uy vy)) 0.0) nil)
    ((and (< (abs ux) 1e-12) (< (abs vx) 1e-12)) T)
    ((or (< (abs ux) 1e-12) (< (abs vx) 1e-12)) nil)
    (T (< (abs (- (/ uy ux) (/ vy vx))) tol))))

(defun lap:simplify (pts closed tol / changed i n a b c j kept p)
  ;; Reevalua tras cada eliminacion, incluidos los vertices del cierre.
  (setq changed T)
  (while changed
    (setq changed nil n (length pts) i (if closed 0 1))
    (while (and (not changed) (> n (if closed 3 2))
                (< i (if closed n (1- n))))
      (setq a (nth (rem (+ i n -1) n) pts)
            b (nth i pts) c (nth (rem (1+ i) n) pts))
      (if (lap:remove-p a b c tol)
        (progn
          (setq j 0 kept nil)
          (foreach p pts
            (if (/= j i) (setq kept (cons p kept)))
            (setq j (1+ j)))
          (setq pts (reverse kept) changed T)))
      (setq i (1+ i))))
  pts)

(defun lap:read (e / d typ flags pts bad elev v q p)
  (setq d (entget e) typ (cdr (assoc 0 d)) flags (cdr (assoc 70 d)))
  (setq bad (or (= 4 (logand flags 4)) (= 2 (logand flags 2))
                (/= 0 (logand flags 80))))
  (if (= typ "LWPOLYLINE")
    (progn
      (setq elev (cond ((cdr (assoc 38 d))) (0.0)))
      (foreach q d
        (cond
          ((= (car q) 10)
            (setq p (cdr q) pts (cons (lap:flat (trans (list (car p) (cadr p) elev) e 0)) pts)))
          ((and (member (car q) '(40 41 42)) (/= (cdr q) 0.0)) (setq bad T)))))
    (progn
      (setq v (entnext e) elev (caddr (cdr (assoc 10 d))))
      (while (and v (/= "SEQEND" (cdr (assoc 0 (setq q (entget v))))))
        (setq p (cdr (assoc 10 q)))
        (if (= 0 (logand flags 8))
          (setq p (trans (list (car p) (cadr p) elev) e 0)))
        (setq pts (cons (lap:flat p) pts))
        (foreach p '(40 41 42)
          (if (and (assoc p q) (/= 0.0 (cdr (assoc p q)))) (setq bad T)))
        (setq v (entnext v)))
      (foreach p '(40 41)
        (if (and (assoc p d) (/= 0.0 (cdr (assoc p d)))) (setq bad T)))))
  ;; No reemplazar objetos con datos XData o diccionarios asociados.
  (if (and (/= typ "LWPOLYLINE")
           (or (assoc -3 (entget e '("*"))) (assoc 102 d))) (setq bad T))
  (if (not bad) (list (reverse pts) (= 1 (logand flags 1)) d)))

(defun lap:edit-light (e pts / d result item inserted p)
  ;; Mantiene todos los datos no geometricos, incluyendo referencias y XData.
  (setq d (entget e '("*")))
  (foreach item d
    (cond
      ((= (car item) 90)
        (setq result (cons (cons 90 (length pts)) result)))
      ((= (car item) 38) (setq result (cons '(38 . 0.0) result)))
      ((= (car item) 210) (setq result (cons '(210 0.0 0.0 1.0) result)))
      ((= (car item) 10)
        (if (not inserted)
          (progn
            (if (not (assoc 38 d)) (setq result (cons '(38 . 0.0) result)))
            (foreach p pts
              (setq result (cons (cons 10 (list (car p) (cadr p))) result)))
            (setq inserted T))))
      ((member (car item) '(40 41 42 91)) nil)
      (T (setq result (cons item result)))))
  (if (entmod (reverse result)) (progn (entupd e) T)))

(defun lap:process (e tol / data pts out d props new closed)
  (if (setq data (lap:read e))
    (progn
      (setq pts (car data) closed (cadr data) d (caddr data) lap:index -1
            out (lap:simplify pts closed tol))
      (if (= (cdr (assoc 0 d)) "LWPOLYLINE")
        (if (>= (length out) (if closed 3 2))
          (if (lap:edit-light e out) (- (length pts) (length out))
            "AutoCAD no permitio modificar la polilinea.")
          "Cantidad insuficiente de vertices.")
      (if (>= (length out) (if closed 3 2))
        (progn
          (foreach code '(8 6 62 420 430 48 60 370 440 43)
            (if (assoc code d) (setq props (append props (list (assoc code d))))))
          (setq new (entmakex
            (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity"))
              (vl-remove-if '(lambda (x) (= 43 (car x))) props)
              (list '(100 . "AcDbPolyline") (cons 90 (length out))
                    (cons 70 (+ (if closed 1 0) (logand 128 (cdr (assoc 70 d)))))
                    '(38 . 0.0) '(210 0.0 0.0 1.0))
              (if (assoc 43 props) (list (assoc 43 props)))
              (mapcar '(lambda (p) (cons 10 (list (car p) (cadr p)))) out))))
          (if new
            (if (entdel e) (- (length pts) (length out))
              (progn (entdel new) nil)))))))
    "Contiene arcos, anchos por vertice, ajuste, malla o datos asociados de POLYLINE antigua."))

(defun c:LIMPAPLAN (/ *error* doc ss pct i result changed skipped removed code lap:index)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (initget 6)
  (setq pct (getreal "\nDiferencia maxima de pendientes en % <5>: "))
  (if (not pct) (setq pct 5.0))
  (prompt "\nSeleccione polilineas rectas para limpiar y aplanar: ")
  (if (setq ss (ssget '((0 . "LWPOLYLINE,POLYLINE"))))
    (progn
      (vla-StartUndoMark doc)
      (setq i 0 changed 0 skipped 0 removed 0)
      (repeat (sslength ss)
        (setq result (vl-catch-all-apply 'lap:process (list (ssname ss i) (/ pct 100.0))))
        (if (and (not (vl-catch-all-error-p result)) (numberp result))
          (setq changed (1+ changed) removed (+ removed result))
          (progn
            (setq skipped (1+ skipped))
            (princ (strcat "\nOmitida [handle " (cdr (assoc 5 (entget (ssname ss i)))) "]: "
              (cond ((vl-catch-all-error-p result) (vl-catch-all-error-message result))
                    ((= (type result) 'STR) result)
                    (T "No se pudo crear o modificar el objeto; revise la capa y sus permisos."))))))
        (setq i (1+ i)))
      (vla-EndUndoMark doc)
      (princ (strcat "\nPolilineas aplanadas: " (itoa changed)
        "; vertices eliminados: " (itoa removed) "; omitidas: " (itoa skipped) "."))
      (prompt "\nPuede revertir la operacion completa con UNDO.")))
  (princ))
(princ "\nRutina cargada. Ejecute LIMPAPLAN.")
(princ)
