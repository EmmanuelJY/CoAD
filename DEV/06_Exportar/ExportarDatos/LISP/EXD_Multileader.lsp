;;; =====================================================================
;;; EXD_Multileader.lsp  -  Funcion de transformacion para ExportarDatos: EXD-MLEADER
;;; ---------------------------------------------------------------------
;;; @herramienta ExportarDatos (ejemplo LISP)
;;; @version     1.0 2026-12-11
;;; @prefijo     EXD
;;; @comandos    (ninguno) funcion EXD-MLEADER
;;; @requiere    ExportarDatos (plugin .NET)
;;; @datos-dwg   (nada)
;;; @probado     Civil 3D 2026 (2026-12-11)
;;; ---------------------------------------------------------------------
;;; Agrega un multileader con el dato exportado. La flecha apunta al
;;; centro del primer objeto de la columna elegida en "Objetos de" y el
;;; texto queda desplazado *EXD:ML-DESFASE* (dx dy). El texto es el VALOR
;;; de esa columna; para otro texto, cambie EXD:texto-ml.
;;; Uso: cargar y agregar en EXD > Acciones una accion LISP con
;;; parametro EXD-MLEADER.
;;; =====================================================================
(vl-load-com)

(if (not *EXD:ML-DESFASE*) (setq *EXD:ML-DESFASE* '(5.0 5.0)))

;;; ---------------- AYUDANTES ----------------
(defun EXD:dato (fila clave) (cdr (assoc clave fila)))
(defun EXD:objetos (fila) (cdr (assoc "OBJETOS" fila)))

(defun EXD:centro (e / obj mn mx r)
  (setq obj (vlax-ename->vla-object e)
        r   (vl-catch-all-apply 'vla-GetBoundingBox (list obj 'mn 'mx)))
  (if (vl-catch-all-error-p r)
    (cdr (assoc 10 (entget e)))
    (mapcar '(lambda (a b) (/ (+ a b) 2.0)) (vlax-safearray->list mn) (vlax-safearray->list mx))))

(defun EXD:texto-ml (fila) (EXD:dato fila "VALOR"))

;;; Espacio (modelo o presentacion) donde esta el objeto
(defun EXD:espacio (e / doc dueno)
  (setq doc   (vla-get-ActiveDocument (vlax-get-acad-object))
        dueno (vla-ObjectIDToObject doc (vla-get-OwnerID (vlax-ename->vla-object e))))
  dueno)

;;; ---------------- FUNCION DE TRANSFORMACION ----------------
(defun EXD-MLEADER (fila / objs p q pts ml)
  (setq objs (EXD:objetos fila))
  (if (and objs (EXD:texto-ml fila) (/= (EXD:texto-ml fila) ""))
    (progn
      (setq p   (EXD:centro (car objs))
            q   (list (+ (car p) (car *EXD:ML-DESFASE*)) (+ (cadr p) (cadr *EXD:ML-DESFASE*)) (caddr p))
            pts (vlax-make-safearray vlax-vbDouble '(0 . 5)))
      (vlax-safearray-fill pts (append p q))
      (setq ml (vl-catch-all-apply 'vla-AddMLeader (list (EXD:espacio (car objs)) pts 0)))
      (if (not (vl-catch-all-error-p ml))
        (progn (vla-put-TextString ml (EXD:texto-ml fila)) "ok")
        nil))
    nil))

(vl-acad-defun 'EXD-MLEADER)
(princ "\nEXD_Multileader cargado: accion LISP EXD-MLEADER.")
(princ)
