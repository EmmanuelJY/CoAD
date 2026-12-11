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

;;; Analiza UNA entidad; todas las variables geometricas son locales.
;;; Resultado: (T izquierda derecha centro) o (nil motivo).
(defun tad:analizar (ent tol / datos tipo flags puntos fin i p xmin xmax centro izq der)
  (setq datos (entget ent) tipo (cdr (assoc 0 datos))
        flags (cond ((cdr (assoc 70 datos))) (0)))
  (cond
    ((not (member tipo '("LWPOLYLINE" "POLYLINE")))
     (list nil "El objeto no es una polilinea."))
    ((and (= tipo "POLYLINE") (/= 0 (logand flags 80)))
     (list nil "Malla o polimalla no compatible."))
    ((and (= tipo "POLYLINE") (/= 0 (logand flags 6)))
     (list nil "Polilinea con ajuste: conviertala primero a una sin ajuste."))
    (T
     (setq fin (fix (+ 1e-9 (vlax-curve-getEndParam ent))) i 0)
     (if (vlax-curve-isClosed ent) (setq fin (1- fin)))
     (while (<= i fin)
       (setq p (vlax-curve-getPointAtParam ent i)
             puntos (cons p puntos) i (1+ i)))
     (if (< (length puntos) 2)
       (list nil "Se requieren al menos dos vertices.")
       (progn
         (setq xmin (apply 'min (mapcar 'car puntos))
               xmax (apply 'max (mapcar 'car puntos))
               centro (+ xmin (/ (- xmax xmin) 2.0)))
         (if (<= (- xmax xmin) (* 2.0 tol))
           (list nil "Separacion horizontal insuficiente.")
           (progn
             (foreach p puntos
               (cond
                 ((< (car p) (- centro tol))
                  (setq izq (tad:elegir p izq centro tol)))
                 ((> (car p) (+ centro tol))
                  (setq der (tad:elegir p der centro tol)))))
             (if (and izq der)
               (list T izq der centro)
               (list nil "No hay vertices en ambos lados del centro.")))))))))

(defun c:TRAZAD (/ *error* doc marcado creadas ss ent datos resultado
                   tol nueva e item i procesadas omitidas motivo mensaje capa)
  (defun *error* (msg)
    (foreach e creadas (if (entget e) (entdel e)))
    (if marcado (vla-EndUndoMark doc))
    (if mensaje (setq msg mensaje))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq tol 1e-8 i 0 procesadas 0 omitidas 0)
  (prompt "\nSeleccione las polilineas a procesar por separado: ")
  (setq ss (ssget '((0 . "LWPOLYLINE,POLYLINE"))))
  (if ss
    (progn
      (setq capa (tblsearch "LAYER" (getvar "CLAYER")))
      (if (/= 0 (logand 4 (cdr (assoc 70 capa))))
        (progn (setq mensaje "Desbloquee la capa actual antes de ejecutar.") (exit)))
      (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
      (vla-StartUndoMark doc)
      (setq marcado T)
      (while (< i (sslength ss))
        (setq ent (ssname ss i) i (1+ i)
              resultado (vl-catch-all-apply 'tad:analizar (list ent tol)))
        (if (vl-catch-all-error-p resultado)
          (setq resultado (list nil (vl-catch-all-error-message resultado))))
        (if (car resultado)
          (progn
            (foreach item (list (list (cadr resultado) -1.0)
                                (list (caddr resultado) 1.0))
              (setq nueva (tad:crear (car item) (cadr item)))
              (if nueva
                (setq creadas (cons nueva creadas))
                (progn
                  (setq mensaje "No se pudo crear un trazo. Se revierten los trazos de esta ejecucion.")
                  (exit))))
            (setq procesadas (1+ procesadas)))
          (progn
            (setq omitidas (1+ omitidas))
            (princ (strcat "\nOmitida [handle " (cdr (assoc 5 (entget ent)))
                           "]: " (cadr resultado))))))
      (vla-EndUndoMark doc)
      (setq marcado nil creadas nil)
      (princ (strcat "\nFinalizado. Polilineas procesadas: " (itoa procesadas)
                     "; omitidas: " (itoa omitidas)
                     "; trazos creados: " (itoa (* 2 procesadas))
                     ". Horizontal: 0.50; ascenso: 10.00."))))
  (princ))

(princ "\nTRAZAD v2 cargado: seleccion multiple, proceso independiente por polilinea.")
(princ)