;;; =====================================================================
;;; EXD_Maestro.lsp  -  LISP maestro de ejemplo para ExportarDatos: EXDMARCOS
;;; ---------------------------------------------------------------------
;;; @herramienta ExportarDatos (ejemplo LISP maestro)
;;; @version     1.0 2026-12-11
;;; @prefijo     EXDM
;;; @comandos    EXDMARCOS
;;; @requiere    ExportarDatos (plugin .NET)
;;; @datos-dwg   (nada)
;;; @probado     Civil 3D 2026 (2026-12-11)
;;; ---------------------------------------------------------------------
;;; Exporta por lotes sin designar a mano: cada polilinea cerrada de la
;;; capa de marcos es un lote; los objetos dentro del marco (ventana
;;; poligonal) forman el lote. Usa la plantilla activa o la que se
;;; indique, y escribe junto al dibujo <dibujo>_marcos.csv (o .xlsx).
;;; El marco no entra en el lote (se quita de la seleccion).
;;; Uso: APPLOAD -> EXD_Maestro.lsp -> EXDMARCOS
;;; =====================================================================
(vl-load-com)

(setq *EXDM:VERSION* "1.0")
(if (not *EXDM:CAPA*) (setq *EXDM:CAPA* "EXD_MARCOS"))

(defun EXDM:vertices (e)
  (mapcar 'cdr (vl-remove-if-not '(lambda (x) (= (car x) 10)) (entget e))))

(defun c:EXDMARCOS (/ *error* marcos i e ss n ruta plantilla res capa)
  (defun *error* (m)
    (if (not (wcmatch (strcase m) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*"))
      (princ (strcat "\nError: " m)))
    (princ))
  (if (not exd-iniciar)
    (progn (princ "\nEXDMARCOS: el plugin ExportarDatos no esta cargado.") (exit)))
  (setq capa (getstring T (strcat "\nCapa de los marcos <" *EXDM:CAPA* ">: ")))
  (if (/= capa "") (setq *EXDM:CAPA* capa))
  (setq plantilla (getstring T (strcat "\nPlantilla <" (exd-plantilla) ">: ")))
  (if (not (exd-iniciar (if (= plantilla "") nil plantilla))) (exit))
  (setq marcos (ssget "_X" (list '(0 . "LWPOLYLINE") '(-4 . "&=") '(70 . 1) (cons 8 *EXDM:CAPA*))))
  (if (not marcos)
    (princ (strcat "\nEXDMARCOS: no hay polilineas cerradas en la capa " *EXDM:CAPA* "."))
    (progn
      (setq i 0 n 0)
      (repeat (sslength marcos)
        (setq e (ssname marcos i) i (1+ i))
        (setq ss (ssget "_WP" (EXDM:vertices e)))
        (if ss
          (progn
            (if (ssmemb e ss) (ssdel e ss))
            (if (> (sslength ss) 0)
              (progn (setq res (exd-agregar ss) n (1+ n))
                     (princ (strcat "\n  Marco " (itoa i) ": " (vl-princ-to-string res))))))))
      (setq ruta (strcat (getvar "DWGPREFIX") (vl-filename-base (getvar "DWGNAME")) "_marcos.csv"))
      (if (> n 0)
        (princ (strcat "\nEXDMARCOS: " (itoa n) " lote(s) -> " (vl-princ-to-string (exd-terminar ruta))))
        (princ "\nEXDMARCOS: ningun marco tenia objetos dentro."))))
  (princ))

(princ "\nEXD_Maestro cargado. EXDMARCOS exporta un lote por cada marco de la capa EXD_MARCOS.")
(princ)
