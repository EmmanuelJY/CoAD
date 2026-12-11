;;; ==========================================================================
;;;  UNIRPOL.LSP  -  Une polilíneas cuyos extremos están "casi" juntos
;;; --------------------------------------------------------------------------
;;;  Comando:  UNIRPOL
;;;
;;;  Funcionamiento:
;;;   1. Pide la tolerancia (por defecto 0.01).
;;;   2. Seleccionas las polilíneas (LWPOLYLINE) a procesar.
;;;   3. Compara los vértices inicial y final de todas las polilíneas
;;;      abiertas. Si dos extremos cumplen
;;;            |X1 - X2| <= tol   Y   |Y1 - Y2| <= tol
;;;      se consideran el MISMO vértice y se mueven al mismo punto exacto.
;;;   4. Une las polilíneas con PEDIT > Múltiple > Juntar (fuzz 0), así que
;;;      no se agregan segmentos de relleno: la unión sale del propio vértice.
;;;
;;;  Notas:
;;;   - Las polilíneas cerradas se ignoran para el ajuste de extremos.
;;;   - Pensado para polilíneas en el plano XY universal (SCU/WCS).
;;;   - Todo el proceso se deshace con un solo "U".
;;; ==========================================================================

(vl-load-com)

;; ¿Dos puntos coinciden dentro de la tolerancia en X y en Y?
(defun upl:cerca (a b tol)
  (and (<= (abs (- (car a) (car b))) tol)
       (<= (abs (- (cadr a) (cadr b))) tol))
)

;; Reemplaza solo el PRIMER código 10 encontrado en la lista DXF
(defun upl:repl1 (lst pt / res hecho)
  (foreach x lst
    (if (and (not hecho) (= (car x) 10))
      (setq res (cons (cons 10 pt) res) hecho T)
      (setq res (cons x res))
    )
  )
  (reverse res)
)

;; Mueve el vértice inicial (cual = 0) o final (cual = 1) de una LWPOLYLINE
(defun upl:setvtx (e cual pt / ed)
  (setq ed (entget e)
        pt (list (car pt) (cadr pt)))
  (if (= cual 0)
    (setq ed (upl:repl1 ed pt))
    (setq ed (reverse (upl:repl1 (reverse ed) pt)))
  )
  (entmod ed)
  (entupd e)
)

;; Primer y último vértice (código 10) de una LWPOLYLINE
(defun upl:extremos (e / vts)
  (foreach x (entget e)
    (if (= (car x) 10) (setq vts (cons (cdr x) vts)))
  )
  (list (last vts) (car vts))   ; (inicio fin)
)

(defun c:UNIRPOL (/ *error* doc tol ss i e ext lst reps rep
                    nAjust nAntes oldEcho oldAcc res)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (if oldEcho (setvar "CMDECHO" oldEcho))
    (if oldAcc  (setvar "PEDITACCEPT" oldAcc))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  ;; --- Tolerancia ---
  (if (not *upl:tol*) (setq *upl:tol* 0.01))
  (initget 6) ; no cero, no negativo
  (setq res (getreal (strcat "\nTolerancia en X e Y <" (rtos *upl:tol* 2 4) ">: ")))
  (if res (setq *upl:tol* res))
  (setq tol *upl:tol*)

  ;; --- Selección ---
  (princ "\nSeleccione las polilíneas a unir: ")
  (if (setq ss (ssget '((0 . "LWPOLYLINE"))))
    (progn
      (vla-StartUndoMark doc)
      (setq oldEcho (getvar "CMDECHO")
            oldAcc  (getvar "PEDITACCEPT")
            nAntes  (sslength ss)
            nAjust  0)
      (setvar "CMDECHO" 0)
      (setvar "PEDITACCEPT" 1)

      ;; Lista de extremos: (ename cual punto) solo de polilíneas abiertas
      (setq i 0)
      (repeat nAntes
        (setq e (ssname ss i))
        (if (zerop (logand 1 (cdr (assoc 70 (entget e)))))
          (progn
            (setq ext (upl:extremos e))
            (setq lst (cons (list e 0 (car ext)) lst)
                  lst (cons (list e 1 (cadr ext)) lst))
          )
        )
        (setq i (1+ i))
      )
      (setq lst (reverse lst))

      ;; Agrupar extremos cercanos y llevarlos al mismo punto exacto
      (foreach r lst
        (setq rep nil)
        (foreach p reps
          (if (and (not rep) (upl:cerca p (caddr r) tol)) (setq rep p))
        )
        (if rep
          (if (not (equal (list (car rep) (cadr rep))
                          (list (car (caddr r)) (cadr (caddr r))) 1e-12))
            (progn
              (upl:setvtx (car r) (cadr r) rep)
              (setq nAjust (1+ nAjust))
            )
          )
          (setq reps (cons (caddr r) reps))
        )
      )

      ;; Unir con PEDIT múltiple, fuzz 0 (los extremos ya coinciden)
      (command "_.PEDIT" "_M" ss "" "_J" "0" "")

      (setvar "CMDECHO" oldEcho)
      (setvar "PEDITACCEPT" oldAcc)
      (vla-EndUndoMark doc)
      (princ (strcat "\nPolilíneas procesadas: " (itoa nAntes)
                     "   |   Vértices ajustados: " (itoa nAjust)
                     "   |   Tolerancia: " (rtos tol 2 4)))
    )
    (princ "\nNo se seleccionaron polilíneas.")
  )
  (princ)
)

(princ "\nUNIRPOL cargado. Escriba UNIRPOL para ejecutar.")
(princ)
