;;; =====================================================================
;;; EXD_Colores.lsp  -  Funcion de transformacion para ExportarDatos: EXD-COLORES
;;; ---------------------------------------------------------------------
;;; @herramienta ExportarDatos (ejemplo LISP)
;;; @version     1.0 2026-12-11
;;; @prefijo     EXD
;;; @comandos    (ninguno) funcion EXD-COLORES
;;; @requiere    ExportarDatos (plugin .NET)
;;; @datos-dwg   (nada)
;;; @probado     Civil 3D 2026 (2026-12-11)
;;; ---------------------------------------------------------------------
;;; Alterna el color de los objetos exportados por fila: rojo, amarillo,
;;; verde, rojo... Los colores ACI se pueden dar en la misma accion,
;;; despues del nombre: "EXD-COLORES 1,2,3" o "EXD-COLORES 30,150".
;;; Uso: cargar este archivo y, en la paleta EXD > Acciones, agregar una
;;; accion de tipo LISP con parametro EXD-COLORES (o EXD-COLORES 1,2,3).
;;; =====================================================================
(vl-load-com)

;;; Colores por defecto (ACI): 1 rojo, 2 amarillo, 3 verde
(setq *EXD:COLORES* '(1 2 3))

;;; ---------------- AYUDANTES (iguales en todos los ejemplos) ----------------
(defun EXD:dato (fila clave) (cdr (assoc clave fila)))
(defun EXD:objetos (fila) (cdr (assoc "OBJETOS" fila)))

;;; "1,2,3" -> (1 2 3); nil si no hay numeros
(defun EXD:lista-enteros (txt / l n)
  (foreach s (EXD:partir (if txt txt "") ",")
    (if (setq n (atoi s)) (if (> n 0) (setq l (cons n l)))))
  (reverse l))

(defun EXD:partir (txt sep / p l)
  (while (setq p (vl-string-search sep txt))
    (setq l (cons (substr txt 1 p) l) txt (substr txt (+ p 2))))
  (reverse (cons txt l)))

;;; ---------------- FUNCION DE TRANSFORMACION ----------------
(defun EXD-COLORES (fila / n colores color obj)
  (setq colores (cond ((EXD:lista-enteros (EXD:dato fila "PARAM"))) (*EXD:COLORES*))
        n       (EXD:dato fila "FILA")
        color   (nth (rem (1- n) (length colores)) colores))
  (foreach e (EXD:objetos fila)
    (setq obj (vlax-ename->vla-object e))
    (vl-catch-all-apply 'vla-put-Color (list obj color)))
  color)                                ; devuelve el color usado (puede ir a una columna)

;;; Registro obligatorio para que el plugin pueda llamarla
(vl-acad-defun 'EXD-COLORES)
(princ "\nEXD_Colores cargado: accion LISP EXD-COLORES [colores ACI, p. ej. 1,2,3].")
(princ)
