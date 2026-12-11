;;; TRAZAD - Dos trazos exteriores desde los vertices inferiores.
;;; APPLOAD, luego TRAZAD. AutoCAD para Windows (Visual LISP).
;;; Coordenadas X/Y del sistema mundial (WCS), incluso con UCS girado.
;;; Division: Xmedio = (Xmin + Xmax) / 2; no se inserta un vertice.
;;; Prioridad: menor Y; empate dentro de tolerancia -> mayor distancia X.
;;; Cada salida: 0.50 horizontal hacia afuera y 10.00 hacia +Y.
;;; Conserva Z del vertice de origen; nuevas entidades en capa actual.
;;; Se consideran vertices existentes, no extremos interiores de arcos.

(vl-load-com)

(defun tad:elegir (p mejor centro tol)
  (if (or (null mejor)
          (< (cadr p) (- (cadr mejor) tol))
          (and (equal (cadr p) (cadr mejor) tol)
               (> (abs (- (car p) centro))
                  (abs (- (car mejor) centro)))))
    p mejor))

(defun tad:crear (p sentido / x y z)
  (setq x (car p) y (cadr p) z (caddr p))
  (entmakex
    (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
          (cons 8 (getvar "CLAYER"))
          '(100 . "AcDbPolyline") '(90 . 3) '(70 . 0)
          (cons 38 z)
          (cons 10 (list x y))
          (cons 10 (list (+ x (* sentido 0.50)) y))
          (cons 10 (list (+ x (* sentido 0.50)) (+ y 10.0)))
    )))

(defun c:TRAZAD (/ *error* doc marcado creadas sel ent datos tipo flags
                   puntos fin i p xmin xmax centro izq der tol nueva e item)
  (defun *error* (msg)
    (foreach e creadas (if (entget e) (entdel e)))
    (if marcado (vla-EndUndoMark doc))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq tol 1e-8
        sel (entsel "\nSeleccione una polilinea: "))
  (if sel
    (progn
      (setq ent (car sel) datos (entget ent)
            tipo (cdr (assoc 0 datos))
            flags (cond ((cdr (assoc 70 datos))) (0)))
      (cond
        ((not (member tipo '("LWPOLYLINE" "POLYLINE")))
         (princ "\nEl objeto seleccionado no es una polilinea."))
        ((and (= tipo "POLYLINE") (/= 0 (logand flags 80)))
         (princ "\nLas mallas y polimallas no son compatibles."))
        ((and (= tipo "POLYLINE") (/= 0 (logand flags 6)))
         (princ "\nConvierta primero la polilinea ajustada a una polilinea sin ajuste."))
        (T
         (setq fin (fix (+ 1e-9 (vlax-curve-getEndParam ent))) i 0)
         (if (vlax-curve-isClosed ent) (setq fin (1- fin)))
         (while (<= i fin)
           (setq p (vlax-curve-getPointAtParam ent i)
                 puntos (cons p puntos) i (1+ i)))
         (if (< (length puntos) 2)
           (princ "\nSe requieren al menos dos vertices.")
           (progn
             (setq xmin (apply 'min (mapcar 'car puntos))
                   xmax (apply 'max (mapcar 'car puntos))
                   centro (+ xmin (/ (- xmax xmin) 2.0)))
             (if (<= (- xmax xmin) (* 2.0 tol))
               (princ "\nNo hay separacion horizontal suficiente para formar dos grupos.")
               (progn
                 (foreach p puntos
                   (cond
                     ((< (car p) (- centro tol))
                      (setq izq (tad:elegir p izq centro tol)))
                     ((> (car p) (+ centro tol))
                      (setq der (tad:elegir p der centro tol)))))
                 (if (and izq der)
                   (progn
                     (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
                     (vla-StartUndoMark doc)
                     (setq marcado T)
                     (foreach item (list (list izq -1.0) (list der 1.0))
                       (setq nueva (tad:crear (car item) (cadr item)))
                       (if nueva
                         (setq creadas (cons nueva creadas))
                         (error "No se pudo crear una polilinea. Revise la capa actual.")))
                     (vla-EndUndoMark doc)
                     (setq marcado nil creadas nil)
                     (princ (strcat "\nDos trazos creados. X central: " (rtos centro 2 6)
                                    ". Horizontal: 0.50; ascenso: 10.00.")))
                   (princ "\nNo se encontraron vertices en ambos lados del centro."))))))))))
  (princ))

(princ "\nRutina cargada. Comando: TRAZAD")
(princ)
