;;; ==========================================================================
;;; GirarTextos.lsp
;;; Comando: GIRTXT
;;;   1. Selecciona objetos TEXT.
;;;   2. Gira cada texto -90 grados (90 grados a la derecha, sentido horario)
;;;      respecto a su propio centro.
;;;   3. Fija la altura del texto en 2.5 unidades.
;;;   4. Sube el objeto 6 unidades en Y.
;;; ==========================================================================

(vl-load-com)

;;; Parametros
(setq *GT:ALTURA* 2.5)
(setq *GT:DY*     12.0)
(setq *GT:GIRO*   (- (/ 3.14159265358979 2.0)))   ; -90 grados (horario)

;;; --------------------------------------------------------------------------
;;; Rota el punto p alrededor del punto c un angulo a (radianes, antihorario +)
;;; --------------------------------------------------------------------------
(defun gt:rot (p c a / dx dy)
  (setq dx (- (car p) (car c))
        dy (- (cadr p) (cadr c)))
  (list (+ (car c) (- (* dx (cos a)) (* dy (sin a))))
        (+ (cadr c) (+ (* dx (sin a)) (* dy (cos a))))
        (caddr p))
)

;;; --------------------------------------------------------------------------
;;; Centro geometrico del texto (WCS).
;;; Se obtiene el cuadro envolvente con el texto sin girar y luego se
;;; devuelve el punto medio a su rotacion original alrededor del punto
;;; de insercion.
;;; --------------------------------------------------------------------------
(defun gt:centro (obj rot ins / p1 p2 a b mid)
  (vla-put-rotation obj 0.0)
  (vla-getboundingbox obj 'p1 'p2)
  (setq a (vlax-safearray->list (vlax-variant-value p1))
        b (vlax-safearray->list (vlax-variant-value p2)))
  (vla-put-rotation obj rot)
  (setq mid (list (/ (+ (car a) (car b)) 2.0)
                  (/ (+ (cadr a) (cadr b)) 2.0)
                  0.0))
  (gt:rot mid ins rot)
)

;;; --------------------------------------------------------------------------
;;; Comando principal
;;; --------------------------------------------------------------------------
(defun c:GIRTXT (/ doc ss i n e ed obj ins al rot c np1 np2 nr)
  (setq doc (vla-get-activedocument (vlax-get-acad-object)))
  (princ "\nSeleccione los textos a girar, ajustar y subir: ")
  (setq ss (ssget '((0 . "TEXT"))))
  (if (null ss)
    (princ "\nNo se seleccionaron textos.")
    (progn
      (vla-startundomark doc)
      (setq i 0 n 0)
      (repeat (sslength ss)
        (setq e   (ssname ss i)
              ed  (entget e)
              ins (cdr (assoc 10 ed))
              al  (cdr (assoc 11 ed))            ; solo existe si hay justificacion
              rot (cdr (assoc 50 ed)))
        (if (null rot) (setq rot 0.0))
        (setq obj (vlax-ename->vla-object e)
              c   (gt:centro obj rot ins)

              ;; Giro -90 respecto al centro y subida en Y
              np1 (gt:rot ins c *GT:GIRO*)
              np1 (list (car np1) (+ (cadr np1) *GT:DY*) (caddr ins))
              np2 (if al
                    (let ((p (gt:rot al c *GT:GIRO*)))
                      (list (car p) (+ (cadr p) *GT:DY*) (caddr al)))
                    nil)
              nr  (+ rot *GT:GIRO*))

        ;; Aplicar cambios: rotacion, altura y posicion
        (vla-put-rotation obj nr)
        (vla-put-height obj *GT:ALTURA*)
        (vla-put-insertionpoint obj (vlax-3d-point np1))
        (if np2 (vla-put-textalignmentpoint obj (vlax-3d-point np2)))

        (setq n (1+ n)
              i (1+ i))
      )
      (vla-endundomark doc)
      (princ (strcat "\n" (itoa n) " texto(s) girado(s) 90 grados a la derecha, "
                     "altura " (rtos *GT:ALTURA* 2 1) " y subido(s) "
                     (rtos *GT:DY* 2 1) " unidades en Y."))
    )
  )
  (princ)
)

(princ "\nGirarTextos cargado. Comando: GIRTXT")
(princ)
