;;; =====================================================================
;;; EXD_Calculos.lsp  -  Funcion de transformacion que devuelve un valor: EXD-CLASIFICAR
;;; ---------------------------------------------------------------------
;;; @herramienta ExportarDatos (ejemplo LISP)
;;; @version     1.0 2026-12-11
;;; @prefijo     EXD
;;; @comandos    (ninguno) funcion EXD-CLASIFICAR
;;; @requiere    ExportarDatos (plugin .NET)
;;; @datos-dwg   (nada)
;;; @probado     Civil 3D 2026 (2026-12-11)
;;; ---------------------------------------------------------------------
;;; Ejemplo de funcion que NO modifica objetos: lee el VALOR de la columna
;;; elegida, lo compara con *EXD:LIMITE* y devuelve "SUPERA" o "OK".
;;; En la accion LISP escriba un nombre en "Resultado en columna" (por
;;; ejemplo Estado) y el texto devuelto se exporta en esa columna nueva.
;;; =====================================================================
(vl-load-com)

(if (not *EXD:LIMITE*) (setq *EXD:LIMITE* 50.0))

(defun EXD:dato (fila clave) (cdr (assoc clave fila)))

(defun EXD:numero (txt / n)
  (if (and txt (setq n (distof (vl-string-translate "," "." txt) 2))) n))

(defun EXD-CLASIFICAR (fila / v)
  (setq v (EXD:numero (EXD:dato fila "VALOR")))
  (cond ((null v) "SIN DATO")
        ((> v *EXD:LIMITE*) "SUPERA")
        (T "OK")))

(vl-acad-defun 'EXD-CLASIFICAR)
(princ "\nEXD_Calculos cargado: accion LISP EXD-CLASIFICAR (limite en *EXD:LIMITE*).")
(princ)
