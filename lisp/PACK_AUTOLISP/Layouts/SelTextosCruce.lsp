;;; ==========================================================================
;;; SelTextosCruce.lsp
;;; Comando: SELTXTC
;;;   1. Pides seleccionar una o varias lineas / polilineas (LINE, LWPOLYLINE,
;;;      POLYLINE 2D/3D, ARC, SPLINE).
;;;   2. Selecciona todos los TEXT y MTEXT que CRUZAN esas entidades.
;;;   3. Deja la seleccion activa (resaltada, con grips) para que ejecutes
;;;      directamente otro comando, p.ej. GIRTXT, MOVE, ERASE, PROPERTIES...
;;;      (requiere PICKFIRST = 1, que es el valor por defecto).
;;;
;;; Metodo: se usa una "valla" (fence) cuyos vertices siguen la geometria real
;;; de la entidad. Los tramos curvos (bulge, arcos, splines) se aproximan con
;;; varios segmentos. Funciona en cualquier UCS.
;;; Solo se tienen en cuenta los textos visibles (capas apagadas/congeladas no
;;; se seleccionan, como en cualquier seleccion de AutoCAD).
;;; ==========================================================================

(vl-load-com)

(setq *SC:SUBDIV*  24)   ; subdivisiones por tramo curvo de polilinea
(setq *SC:MUESTRAS* 100) ; muestras para arcos / splines / otras curvas

;;; Punto medio de dos puntos
(defun sc:medio (a b)
  (mapcar '(lambda (x y) (/ (+ x y) 2.0)) a b)
)

;;; Lista de puntos (WCS) que describen la entidad
(defun sc:puntos (e / tipo fin i k p0 p1 pm pts a b n)
  (setq tipo (cdr (assoc 0 (entget e))))
  (cond
    ;; Linea: dos puntos
    ((= tipo "LINE")
     (setq pts (list (vlax-curve-getstartpoint e) (vlax-curve-getendpoint e))))

    ;; Polilineas: se recorre tramo a tramo (parametros enteros = vertices)
    ((member tipo '("LWPOLYLINE" "POLYLINE"))
     (setq fin (fix (+ 0.5 (vlax-curve-getendparam e)))
           i 0)
     (while (< i fin)
       (setq p0 (vlax-curve-getpointatparam e i)
             p1 (vlax-curve-getpointatparam e (1+ i))
             pm (vlax-curve-getpointatparam e (+ i 0.5)))
       (setq pts (cons p0 pts))
       ;; si el punto medio del parametro no esta en la cuerda, el tramo es curvo
       (if (> (distance pm (sc:medio p0 p1)) 1e-6)
         (progn
           (setq k 1)
           (while (< k *SC:SUBDIV*)
             (setq pts (cons (vlax-curve-getpointatparam
                               e (+ i (/ (float k) *SC:SUBDIV*))) pts)
                   k (1+ k)))))
       (setq i (1+ i)))
     (setq pts (cons (vlax-curve-getendpoint e) pts))
     (setq pts (reverse pts)))

    ;; Arcos, splines, etc.: muestreo uniforme por parametro
    (t
     (setq a (vlax-curve-getstartparam e)
           b (vlax-curve-getendparam e)
           k 0)
     (while (<= k *SC:MUESTRAS*)
       (setq pts (cons (vlax-curve-getpointatparam
                         e (+ a (* (- b a) (/ (float k) *SC:MUESTRAS*)))) pts)
             k (1+ k)))
     (setq pts (reverse pts)))
  )
  ;; quitar puntos consecutivos repetidos
  (setq n nil)
  (foreach p pts
    (if (or (null n) (> (distance p (car n)) 1e-9))
      (setq n (cons p n))))
  (reverse n)
)

;;; Comando principal
(defun c:SELTXTC (/ guias i e pts res ss tot f)
  (princ "\nSeleccione la(s) linea(s) o polilinea(s) que cruzan los textos: ")
  (setq guias (ssget '((0 . "LINE,LWPOLYLINE,POLYLINE,ARC,SPLINE"))))
  (if (null guias)
    (princ "\nNo se selecciono ninguna linea/polilinea.")
    (progn
      (setq tot (ssadd) i 0)
      (repeat (sslength guias)
        (setq e   (ssname guias i)
              pts (sc:puntos e))
        (if (>= (length pts) 2)
          (progn
            ;; la valla se define en coordenadas del UCS actual
            (setq pts (mapcar '(lambda (p) (trans p 0 1)) pts))
            (setq res (vl-catch-all-apply
                        'ssget
                        (list "_F" pts '((0 . "TEXT,MTEXT")))))
            (if (and res (not (vl-catch-all-error-p res)))
              (progn
                (setq f 0)
                (repeat (sslength res)
                  (ssadd (ssname res f) tot)
                  (setq f (1+ f)))))))
        (setq i (1+ i)))
      (if (> (sslength tot) 0)
        (progn
          (sssetfirst nil tot)          ; deja la seleccion activa con grips
          (setq *SC:SS* tot)            ; y guardada en variable global
          (princ (strcat "\n" (itoa (sslength tot))
                         " texto(s) cruzan la(s) entidad(es) seleccionada(s). "
                         "Ejecute ahora el comando a aplicar (p.ej. GIRTXT).")))
        (princ "\nNingun TEXT/MTEXT cruza la seleccion."))
    )
  )
  (princ)
)

(princ "\nSelTextosCruce cargado. Comando: SELTXTC")
(princ)
