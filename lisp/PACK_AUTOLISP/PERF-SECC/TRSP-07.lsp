;;; ============================================================================
;;;  TRSP  -  Recorte de mallas de perfil contra terreno natural      Versión 07
;;; ----------------------------------------------------------------------------
;;;  Capas:
;;;    00-TN        Terreno natural (una o varias curvas)        [obligatoria]
;;;    00-MTR-M     Línea de corte auxiliar (una o varias)       [opcional]
;;;    00-MTR-PERF  Mallas a recortar (LWPOLYLINE, LINE, ARC)
;;;
;;;  Proceso por cada malla:
;;;    0. Descarta mallas menores a LONG_MIN.
;;;    1. Depura extremos: desde el inicio y desde el final de la polilínea
;;;       retira los segmentos cuyo cambio de pendiente con el segmento
;;;       siguiente supera ANG_QUIEBRE (15°). Se detiene en cada lado al
;;;       encontrar el primer par de segmentos "continuos".
;;;    2. Corta la malla en sus intersecciones con TN y M.
;;;    3. Elimina los tramos cuyo punto medio queda por encima de TN o de M,
;;;       y los tramos menores a LONG_MIN.
;;;    4. Vuelve a unir los tramos contiguos que sobreviven (solo de la
;;;       misma malla).
;;;
;;;  Todo el comando se deshace con un solo "U".
;;; ============================================================================

(defun c:TRSP (/ *error* trsp:restaurar trsp:longitud trsp:inters trsp:deflexion
                 trsp:depurar-extremos trsp:cortar-en trsp:cota-max
                 ANG_QUIEBRE LONG_MIN TOL_COTA TOL_UNION
                 doc ms rayo vars-orig candados
                 ss i ent capa tipo lst-tn lst-m lst-perf n-omit
                 objs-tn objs-m objs-ref obj pts piezas nueva vivas len pmed
                 y-tn y-m ss-union n-mallas n-depur n-cortes n-borr)
  (vl-load-com)

  ;; ---------------------------------------------------------------------------
  ;; PARÁMETROS
  ;; ---------------------------------------------------------------------------
  (setq ANG_QUIEBRE (* 15.0 (/ pi 180.0)) ; Cambio de pendiente máximo entre segmentos
        LONG_MIN    0.05                  ; Longitud mínima de un tramo
        TOL_COTA    0.001                 ; Holgura vertical sobre TN / M
        TOL_UNION   0.005                 ; Tolerancia de unión en PEDIT
  )

  ;; ---------------------------------------------------------------------------
  ;; RESTAURACIÓN DEL ENTORNO (se usa al final y en caso de error)
  ;; ---------------------------------------------------------------------------
  (defun trsp:restaurar ()
    (if (and rayo (not (vlax-erased-p rayo)))
      (vl-catch-all-apply 'vla-delete (list rayo))
    )
    (setq rayo nil)
    (foreach c candados (vl-catch-all-apply 'vla-put-Lock c))
    (setq candados nil)
    (foreach v vars-orig (vl-catch-all-apply 'setvar (list (car v) (cdr v))))
    (setq vars-orig nil)
    (if doc (vl-catch-all-apply 'vla-EndUndoMark (list doc)))
    (setq doc nil)
  )

  (defun *error* (msg)
    (trsp:restaurar)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*")))
      (princ (strcat "\nError TRSP: " msg))
    )
    (princ)
  )

  ;; ---------------------------------------------------------------------------
  ;; UTILIDADES
  ;; ---------------------------------------------------------------------------

  ;; Longitud de una curva (nil si no es curva)
  (defun trsp:longitud (e / r)
    (setq r (vl-catch-all-apply
              '(lambda () (vlax-curve-getDistAtParam e (vlax-curve-getEndParam e)))))
    (if (vl-catch-all-error-p r) nil r)
  )

  ;; Lista de puntos de intersección entre dos objetos VLA
  (defun trsp:inters (o1 o2 / l r)
    (setq l (vl-catch-all-apply 'vlax-invoke (list o1 'IntersectWith o2 0)))
    (if (not (vl-catch-all-error-p l))
      (while l
        (setq r (cons (list (car l) (cadr l) (caddr l)) r)
              l (cdddr l))
      )
    )
    r
  )

  ;; Ángulo entre dos direcciones, normalizado a [0, pi]
  (defun trsp:deflexion (a b / d)
    (setq d (abs (- a b)))
    (if (> d pi) (- (* 2.0 pi) d) d)
  )

  ;; Cota Y máxima de una lista de curvas en la X del punto (rayo vertical).
  ;; Reutiliza una sola línea auxiliar en lugar de crear/borrar una por consulta.
  (defun trsp:cota-max (objs pt / ys)
    (vla-put-StartPoint rayo (vlax-3d-point (list (car pt) (+ (cadr pt) 1.0e6) (caddr pt))))
    (vla-put-EndPoint   rayo (vlax-3d-point (list (car pt) (- (cadr pt) 1.0e6) (caddr pt))))
    (foreach o objs
      (foreach p (trsp:inters o rayo) (setq ys (cons (cadr p) ys)))
    )
    (if ys (apply 'max ys))
  )

  ;; ---------------------------------------------------------------------------
  ;; PASO 1: DEPURACIÓN DE EXTREMOS POR QUIEBRE DE PENDIENTE
  ;; Devuelve T si la polilínea fue modificada.
  ;; ---------------------------------------------------------------------------
  (defun trsp:depurar-extremos (e / ed cab cola verts rec limpio pts angs n k m j sel ultv)
    (setq ed (entget e))
    (if (and (= (cdr (assoc 0 ed)) "LWPOLYLINE")
             (zerop (logand 1 (cdr (assoc 70 ed)))))   ; solo polilíneas abiertas
      (progn
        ;; a) Separar cabecera, vértices (10 40 41 42 91) y cola de la lista DXF
        (foreach g ed
          (cond
            ((= (car g) 10)
             (if rec (setq verts (cons (reverse rec) verts)))
             (setq rec (list g)))
            ((and rec (not cola) (member (car g) '(40 41 42 91)))
             (setq rec (cons g rec)))
            (rec (setq cola (cons g cola)))
            (t   (setq cab (cons g cab)))
          )
        )
        (if rec (setq verts (cons (reverse rec) verts)))
        (setq verts (reverse verts) cab (reverse cab) cola (reverse cola))

        ;; b) Eliminar vértices duplicados consecutivos (segmentos de longitud 0)
        (foreach v verts
          (if (and limpio (equal (cdr (assoc 10 v)) (cdr (assoc 10 (car limpio))) 1e-8))
            (setq limpio (cons (subst (assoc 42 v) (assoc 42 (car limpio)) (car limpio))
                               (cdr limpio)))
            (setq limpio (cons v limpio))
          )
        )
        (setq verts (reverse limpio)
              pts   (mapcar '(lambda (v) (cdr (assoc 10 v))) verts)
              n     (1- (length pts)))          ; número de segmentos

        ;; c) Dirección de cada segmento (por su cuerda)
        (setq j 0)
        (repeat (max n 0)
          (setq angs (cons (angle (nth j pts) (nth (1+ j) pts)) angs) j (1+ j))
        )
        (setq angs (reverse angs))

        ;; d) Barrido desde el inicio (k) y desde el final (m)
        (setq k 0 m (1- n))
        (if (> n 1)
          (progn
            (while (and (< k m)
                        (> (trsp:deflexion (nth k angs) (nth (1+ k) angs)) ANG_QUIEBRE))
              (setq k (1+ k))
            )
            (while (and (> m k)
                        (> (trsp:deflexion (nth m angs) (nth (1- m) angs)) ANG_QUIEBRE))
              (setq m (1- m))
            )
          )
        )

        ;; e) Reconstruir la polilínea con los segmentos k..m (vértices k..m+1)
        (if (and (> n 1) (or (> k 0) (< m (1- n))))
          (progn
            (setq sel nil j k)
            (while (<= j (1+ m))
              (setq sel (cons (nth j verts) sel) j (1+ j))
            )
            (setq ultv (car sel)                                   ; último vértice: sin bulge
                  sel  (reverse (cons (subst '(42 . 0.0) (assoc 42 ultv) ultv) (cdr sel))))
            (entmod (append (subst (cons 90 (length sel)) (assoc 90 cab) cab)
                            (apply 'append sel)
                            cola))
            (entupd e)
            T
          )
        )
      )
    )
  )

  ;; ---------------------------------------------------------------------------
  ;; PASO 2: CORTE EN UN PUNTO
  ;; Busca entre las piezas actuales la que contiene el punto (sin ser extremo)
  ;; y la corta. Devuelve la entidad nueva o nil. No depende del orden de corte.
  ;; ---------------------------------------------------------------------------
  (defun trsp:cortar-en (lst pt / cp obj pc ult)
    (foreach e lst
      (if (and (not obj) (entget e))
        (progn
          (setq cp (vlax-curve-getClosestPointTo e pt))
          (if (and (< (distance cp pt) 1e-4)
                   (> (distance cp (vlax-curve-getStartPoint e)) 1e-4)
                   (> (distance cp (vlax-curve-getEndPoint e)) 1e-4))
            (setq obj e pc cp)
          )
        )
      )
    )
    (if obj
      (progn
        (setq ult (entlast))
        (command "._BREAK" (list obj pc) "_F" "_non" pc "_non" pc)
        (if (not (eq ult (entlast))) (entlast))
      )
    )
  )

  ;; ===========================================================================
  ;; PROGRAMA PRINCIPAL
  ;; ===========================================================================
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object))
        ms  (vla-get-ModelSpace doc))
  (vla-StartUndoMark doc)
  (setq vars-orig (mapcar '(lambda (v) (cons v (getvar v)))
                          '("CMDECHO" "CLAYER" "PEDITACCEPT")))
  (setvar "CMDECHO" 0)

  (princ "\nSelecciona terreno (00-TN), corte auxiliar (00-MTR-M) y mallas (00-MTR-PERF): ")
  (setq ss (ssget '((8 . "00-TN,00-MTR-M,00-MTR-PERF"))))

  (if (not ss)
    (princ "\nCancelado: selección vacía.")
    (progn
      ;; --- Clasificación de la selección ---
      (setq i 0 n-omit 0)
      (repeat (sslength ss)
        (setq ent  (ssname ss i)
              capa (strcase (cdr (assoc 8 (entget ent))))
              tipo (cdr (assoc 0 (entget ent)))
              i    (1+ i))
        (cond
          ((= capa "00-TN")
           (if (trsp:longitud ent) (setq lst-tn (cons ent lst-tn))))
          ((= capa "00-MTR-M")
           (if (trsp:longitud ent) (setq lst-m (cons ent lst-m))))
          ((= capa "00-MTR-PERF")
           (if (member tipo '("LWPOLYLINE" "LINE" "ARC"))
             (setq lst-perf (cons ent lst-perf))
             (setq n-omit (1+ n-omit))))
        )
      )

      (cond
        ((not lst-tn)
         (princ "\nError: no se encontraron curvas válidas en '00-TN'."))
        ((not lst-perf)
         (princ "\nAlerta: no hay mallas (LWPOLYLINE, LINE o ARC) en '00-MTR-PERF'."))
        (t
         ;; --- Preparación del entorno ---
         (setvar "PEDITACCEPT" 1)
         (vl-catch-all-apply 'setvar (list "CLAYER" "00-MTR-PERF"))
         (foreach par (list (cons "00-TN" :vlax-true)
                            (cons "00-MTR-M" :vlax-true)
                            (cons "00-MTR-PERF" :vlax-false))
           (setq capa (vl-catch-all-apply 'vla-item (list (vla-get-Layers doc) (car par))))
           (if (not (vl-catch-all-error-p capa))
             (progn
               (setq candados (cons (list capa (vla-get-Lock capa)) candados))
               (vla-put-Lock capa (cdr par))
             )
           )
         )
         (setq rayo (vla-AddLine ms (vlax-3d-point '(0.0 0.0 0.0)) (vlax-3d-point '(0.0 1.0 0.0))))
         (vla-put-Layer rayo "00-MTR-PERF")

         (setq objs-tn  (mapcar 'vlax-ename->vla-object lst-tn)
               objs-m   (mapcar 'vlax-ename->vla-object lst-m)
               objs-ref (append objs-tn objs-m)
               n-mallas 0 n-depur 0 n-cortes 0 n-borr 0)

         ;; --- Proceso de cada malla ---
         (foreach e lst-perf
           (setq len (trsp:longitud e))
           (if (or (not len) (< len LONG_MIN))
             ;; PASO 0: malla demasiado corta
             (progn (entdel e) (setq n-borr (1+ n-borr)))
             (progn
               (setq n-mallas (1+ n-mallas))

               ;; PASO 1: depuración de extremos
               (if (trsp:depurar-extremos e) (setq n-depur (1+ n-depur)))

               ;; PASO 2: corte en intersecciones con TN y M
               (setq obj (vlax-ename->vla-object e) pts nil piezas (list e))
               (foreach r objs-ref (setq pts (append (trsp:inters obj r) pts)))
               (foreach p pts
                 (if (setq nueva (trsp:cortar-en piezas p))
                   (setq piezas (cons nueva piezas) n-cortes (1+ n-cortes))
                 )
               )

               ;; PASO 3: purga vertical y de tramos cortos
               (setq vivas nil)
               (foreach p piezas
                 (if (entget p)
                   (progn
                     (setq len (trsp:longitud p))
                     (if (or (not len) (< len LONG_MIN))
                       (progn (entdel p) (setq n-borr (1+ n-borr)))
                       (progn
                         (setq pmed (vlax-curve-getPointAtDist p (/ len 2.0))
                               y-tn (trsp:cota-max objs-tn pmed)
                               y-m  (if objs-m (trsp:cota-max objs-m pmed)))
                         (if (or (and y-tn (> (cadr pmed) (+ y-tn TOL_COTA)))
                                 (and y-m  (> (cadr pmed) (+ y-m  TOL_COTA))))
                           (progn (entdel p) (setq n-borr (1+ n-borr)))
                           (setq vivas (cons p vivas))
                         )
                       )
                     )
                   )
                 )
               )

               ;; PASO 4: unión de los tramos supervivientes de esta malla
               (if (> (length vivas) 1)
                 (progn
                   (setq ss-union (ssadd))
                   (foreach p vivas (ssadd p ss-union))
                   (command "._PEDIT" "_M" ss-union "" "_J" TOL_UNION "")
                 )
               )
             )
           )
         )

         (princ (strcat "\nTRSP terminado: " (itoa n-mallas) " malla(s) procesada(s), "
                        (itoa n-depur) " con extremos depurados, "
                        (itoa n-cortes) " corte(s), "
                        (itoa n-borr) " tramo(s) eliminado(s)."))
         (if (> n-omit 0)
           (princ (strcat "\nAviso: " (itoa n-omit)
                          " objeto(s) de '00-MTR-PERF' omitido(s) por tipo no soportado"
                          " (convierte polilíneas antiguas con CONVERTPOLY).")))
        )
      )
    )
  )

  (trsp:restaurar)
  (princ)
)

(princ "\nTRSP v07 cargado. Escribe TRSP para ejecutar.")
(princ)
