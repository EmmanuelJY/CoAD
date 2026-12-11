;;; ============================================================
;;; TrimPolyline.lsp
;;; Comando: TPL
;;; 1) Se selecciona la polilínea.
;;; 2) Se indica el punto de corte sobre ella.
;;; 3) Se indica un segundo punto hacia el lado que se eliminará.
;;; La polilínea se parte en el punto de corte y se borra el
;;; tramo del lado indicado. Conserva anchos, arcos y propiedades.
;;; Funciona con LWPOLYLINE y POLYLINE (2D/3D) abiertas.
;;; ============================================================

(vl-load-com)

(defun c:TPL (/ *error* doc oldOs oldCe sel ent ed tipo vdir
                         pt p1 par1 p2 pc2 par2 ultimo entNew d1 d2 seguir)

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (if oldOs (setvar "OSMODE" oldOs))
    (if oldCe (setvar "CMDECHO" oldCe))
    (vla-EndUndoMark doc)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*,*CANCELAR*")))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  (vla-StartUndoMark doc)
  (setq oldOs  (getvar "OSMODE")
        oldCe  (getvar "CMDECHO")
        vdir   (trans (getvar "VIEWDIR") 1 0 T)
        seguir T
  )
  (setvar "CMDECHO" 0)

  ;; ---------- 1. Seleccionar la polilínea ----------
  (while (and seguir (not ent))
    (setq sel (entsel "\nSeleccione la polilínea: "))
    (cond
      ((null sel)
       (if (= (getvar "ERRNO") 7)
         (princ "\nNo se seleccionó ningún objeto, intente de nuevo.")
         (setq seguir nil)            ; Enter / Esc -> salir
       )
      )
      ((not (wcmatch (setq tipo (cdr (assoc 0 (setq ed (entget (car sel))))))
                     "LWPOLYLINE,POLYLINE"))
       (princ "\nEl objeto no es una polilínea.")
      )
      ((and (= tipo "POLYLINE") (> (logand (cdr (assoc 70 ed)) 80) 0))
       (princ "\nLas mallas no son compatibles.")
      )
      ((vlax-curve-isClosed (car sel))
       (princ "\nLa polilínea es cerrada; un solo corte no la divide en dos partes.")
      )
      ((= 4 (logand 4 (cdr (assoc 70 (tblsearch "LAYER" (cdr (assoc 8 ed)))))))
       (princ "\nLa polilínea está en una capa bloqueada.")
      )
      (T (setq ent (car sel)))
    )
  )

  ;; ---------- 2. Punto de corte ----------
  (if ent
    (progn
      (redraw ent 3)                  ; resaltar la polilínea elegida
      (while (and seguir (not p1))
        (setq pt (getpoint "\nIndique el punto de corte sobre la polilínea: "))
        (if (null pt)
          (setq seguir nil)
          (progn
            ;; Punto exacto sobre la polilínea (proyectado según la vista)
            (setq p1   (vlax-curve-getClosestPointToProjection ent (trans pt 1 0) vdir)
                  par1 (vlax-curve-getParamAtPoint ent p1))
            (if (or (equal par1 (vlax-curve-getStartParam ent) 1e-8)
                    (equal par1 (vlax-curve-getEndParam ent) 1e-8))
              (progn
                (princ "\nEl punto coincide con un extremo; indique un punto intermedio.")
                (setq p1 nil)
              )
            )
          )
        )
      )
    )
  )

  ;; ---------- 3. Lado a eliminar ----------
  (if p1
    (while (and seguir (not par2))
      (setq p2 (getpoint (trans p1 0 1) "\nIndique un punto en el lado a eliminar: "))
      (if (null p2)
        (setq seguir nil)
        (progn
          (setq pc2  (vlax-curve-getClosestPointToProjection ent (trans p2 1 0) vdir)
                par2 (vlax-curve-getParamAtPoint ent pc2))
          (if (equal par1 par2 1e-8)
            (progn
              (princ "\nEl punto coincide con el punto de corte, indique otro.")
              (setq par2 nil)
            )
          )
        )
      )
    )
  )

  (if ent (redraw ent 4))             ; quitar resaltado

  ;; ---------- 4. Partir y borrar ----------
  (if par2
    (progn
      (setvar "OSMODE" 0)
      (setq ultimo (entlast))
      (command "_.BREAK" (list ent (trans p1 0 1)) "_F" (trans p1 0 1) "@")
      (setq entNew (entlast))
      (if (eq entNew ultimo)
        (princ "\nNo se pudo partir la polilínea.")
        (progn
          ;; Se borra el tramo que contiene el punto indicado
          (setq d1 (distance pc2 (vlax-curve-getClosestPointTo ent pc2))
                d2 (distance pc2 (vlax-curve-getClosestPointTo entNew pc2)))
          (entdel (if (< d1 d2) ent entNew))
          (princ "\nTramo eliminado.")
        )
      )
    )
  )

  (*error* nil)
)

(princ "\nTrimPolyline cargado. Escriba TPL para ejecutar.")
(princ)
