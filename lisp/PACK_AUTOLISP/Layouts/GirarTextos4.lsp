;;; ==========================================================================
;;; GirarTextos.lsp  (v2 - revisado para Civil 3D)
;;; Comando: GIRTXT
;;;   Para cada TEXT / MTEXT seleccionado:
;;;   1. Gira 90 grados a la derecha (horario) respecto a su CENTRO.
;;;   2. Reduce la altura del texto a 2.5.
;;;   3. Mantiene el centro original (la reduccion de altura no lo desplaza).
;;;   4. Sube el objeto 6 unidades en Y.
;;;
;;; Mejoras respecto a v1:
;;;  - Todo se hace con VLA (coordenadas WCS): ya no mezcla OCS con WCS, asi
;;;    funciona bien con cualquier UCS activo (tipico en Civil 3D: UCS por
;;;    alineamiento, vista girada, etc.) y con textos con extrusion distinta.
;;;  - "Subir en Y" se mide en el eje Y del UCS actual (si UCS = WCS, es el
;;;    Y del mundo). Cambiar *GT:USAUCS* a nil para forzar siempre el Y del WCS.
;;;  - Centro calculado con el cuadro delimitador del objeto ya girado.
;;;  - Soporta TEXT y MTEXT (muchas anotaciones de Civil 3D son MTEXT).
;;;  - Ignora capas bloqueadas (ssget "_:L") y captura errores por objeto
;;;    (capa congelada, texto en xref, etc.) sin abortar el comando.
;;;  - Un solo UNDO deshace todo el comando.
;;;  - Funciona con textos anotativos (la altura se aplica al valor de papel).
;;;
;;; Nota: los LABELS propios de Civil 3D (etiquetas de alineamiento, perfil,
;;; superficie, etc.) NO son TEXT/MTEXT; este comando no los modifica.
;;; ==========================================================================

(vl-load-com)

;;; --- Parametros ----------------------------------------------------------
(setq *GT:ALTURA* 2.5)                              ; altura final del texto
(setq *GT:DY*     6.0)                              ; desplazamiento en Y
(setq *GT:GIRO*   (- (/ 3.14159265358979 2.0)))     ; -90 grados (horario)
(setq *GT:USAUCS* T)                                ; T = Y del UCS actual / nil = Y del WCS

;;; --- Auxiliares ----------------------------------------------------------

;;; Ejes X, Y, Z del sistema de trabajo expresados en WCS
(defun gt:ejes (/ o)
  (if *GT:USAUCS*
    (progn
      (setq o (trans '(0.0 0.0 0.0) 1 0))
      (list (mapcar '- (trans '(1.0 0.0 0.0) 1 0) o)
            (mapcar '- (trans '(0.0 1.0 0.0) 1 0) o)
            (mapcar '- (trans '(0.0 0.0 1.0) 1 0) o)))
    '((1.0 0.0 0.0) (0.0 1.0 0.0) (0.0 0.0 1.0))
  )
)

;;; Centro del cuadro delimitador del objeto (WCS)
(defun gt:centro (obj / p1 p2 a b)
  (vla-getboundingbox obj 'p1 'p2)
  ;; segun la version, los argumentos de salida son variant o safearray
  (setq a (vlax-safearray->list (if (= (type p1) 'VARIANT) (vlax-variant-value p1) p1))
        b (vlax-safearray->list (if (= (type p2) 'VARIANT) (vlax-variant-value p2) p2)))
  (mapcar '(lambda (x y) (/ (+ x y) 2.0)) a b)
)

;;; Procesa un objeto. Devuelve T si todo salio bien.
(defun gt:procesa (obj uy uz / c1 c2 destino)
  ;; 1) centro original
  (setq c1 (gt:centro obj))
  ;; 2) giro de -90 grados alrededor del centro (eje paralelo a Z del UCS)
  (vla-rotate3d obj
                (vlax-3d-point c1)
                (vlax-3d-point (mapcar '+ c1 uz))
                *GT:GIRO*)
  ;; 3) altura 2.5
  (vla-put-height obj *GT:ALTURA*)
  ;; 4) un solo movimiento: devolver el centro a su sitio + subir DY en Y
  (setq c2      (gt:centro obj)
        destino (mapcar '+ c1 (mapcar '(lambda (v) (* v *GT:DY*)) uy)))
  (vla-move obj (vlax-3d-point c2) (vlax-3d-point destino))
  T
)

;;; --- Comando -------------------------------------------------------------
(defun c:GIRTXT (/ doc ss i n err ejes uy uz obj res)
  (setq doc (vla-get-activedocument (vlax-get-acad-object)))
  (princ "\nSeleccione los TEXT/MTEXT a girar, reducir y subir: ")
  (setq ss (ssget "_:L" '((0 . "TEXT,MTEXT"))))   ; _:L = omite capas bloqueadas
  (if (null ss)
    (princ "\nNo se seleccionaron textos (o estan en capas bloqueadas).")
    (progn
      (setq ejes (gt:ejes)
            uy   (cadr ejes)
            uz   (caddr ejes)
            n 0 err 0 i 0)
      (vla-startundomark doc)
      (repeat (sslength ss)
        (setq obj (vlax-ename->vla-object (ssname ss i))
              res (vl-catch-all-apply 'gt:procesa (list obj uy uz)))
        (if (vl-catch-all-error-p res)
          (progn
            (setq err (1+ err))
            (princ (strcat "\n  Objeto " (itoa (1+ i)) " omitido: "
                           (vl-catch-all-error-message res))))
          (setq n (1+ n)))
        (setq i (1+ i))
      )
      (vla-endundomark doc)
      (princ (strcat "\n" (itoa n) " texto(s) girado(s) 90 grados a la derecha, "
                     "altura " (rtos *GT:ALTURA* 2 2)
                     ", subido(s) " (rtos *GT:DY* 2 2) " en Y."
                     (if (> err 0) (strcat "  Omitidos con error: " (itoa err)) "")))
    )
  )
  (princ)
)

(princ "\nGirarTextos v2 cargado. Comando: GIRTXT")
(princ)
