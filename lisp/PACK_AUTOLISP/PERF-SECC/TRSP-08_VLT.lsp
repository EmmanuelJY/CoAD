;;; ============================================================================
;;;  TRSP  -  Recorte de mallas de perfil contra terreno natural      Versión 08
;;; ----------------------------------------------------------------------------
;;;  Capas:
;;;    00-TN        Terreno natural (una o varias curvas)        [obligatoria]
;;;    00-MTR-M     Línea de corte auxiliar (una o varias)       [opcional]
;;;    00-MTR-PERF  Mallas a recortar (LWPOLYLINE, LINE, ARC)
;;;
;;;  Proceso por cada malla:
;;;    0. Descarta mallas menores a LONG_MIN.
;;;    1. DEPURACIÓN DE BORDES. Desde el inicio y luego desde el final, se
;;;       evalúa el segmento del borde y se aplica la primera regla que cumpla:
;;;         a) Pendiente del segmento > PEND_BORDE (8°)        -> se elimina.
;;;         b) Cambio de pendiente con el siguiente segmento
;;;            > ANG_QUIEBRE (15°)                             -> se elimina.
;;;         c) Si es continuo con el siguiente (cambio <= 15°), se forma un
;;;            TRAMO sumando las longitudes de los segmentos continuos. Si el
;;;            tramo no supera LONG_TRAMO (3 m)                -> se elimina
;;;            completo.
;;;         d) Si no se cumple ninguna, el borde es válido y el barrido de
;;;            ese lado termina.
;;;       Si se elimina toda la malla, se borra.
;;;    2. Corta la malla en sus intersecciones con TN y M.
;;;    3. Elimina los tramos cuyo punto medio queda por encima de TN o de M,
;;;       y los tramos menores a LONG_MIN.
;;;    4. Vuelve a unir los tramos contiguos que sobreviven (de la misma malla).
;;;
;;;  Todo el comando se deshace con un solo "U".
;;; ============================================================================

;; 1. Al inicio del archivo (para que siga funcionando aunque LoteRegiones no esté cargado):
(if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))


;;; ============================================================================
;;;  PARÁMETROS AJUSTABLES
;;;  Modifique solo esta sección. Ángulos en grados, longitudes en unidades
;;;  del dibujo (metros).
;;; ============================================================================

;; --- Depuración de bordes (Paso 1) ---
(setq TRSP_PEND_BORDE   8.0)   ; [°] Pendiente máxima admitida en un segmento de
                               ;     borde. Use 90.0 para desactivar este filtro.
(setq TRSP_ANG_QUIEBRE 20.0)   ; [°] Cambio de pendiente máximo entre dos
                               ;     segmentos para considerarlos continuos.
(setq TRSP_LONG_TRAMO   3.0)   ; [m] Longitud mínima de un tramo continuo de
                               ;     borde. Tramos de longitud <= a este valor
                               ;     se eliminan. Use 0.0 para desactivar.

;; --- Corte y purga (Pasos 0, 2 y 3) ---
(setq TRSP_LONG_MIN     0.05)  ; [m] Longitud mínima de una malla o pieza.
(setq TRSP_TOL_COTA     0.001) ; [m] Holgura vertical: una pieza se elimina si
                               ;     su punto medio supera TN o M en más de esto.
(setq TRSP_TOL_PUNTO    1e-4)  ; [m] Tolerancia para ubicar un punto de corte.

;; --- Unión final (Paso 4) ---
(setq TRSP_TOL_UNION    0.005) ; [m] Distancia de unión (fuzz) en PEDIT.


;;; ============================================================================
;;;  COMANDO
;;; ============================================================================
(defun c:TRSP (/ *error* trsp:restaurar trsp:longitud trsp:inters trsp:deflexion
                 trsp:pendiente trsp:long-seg trsp:rango-valido
                 trsp:depurar-extremos trsp:cortar-en trsp:cota-max
                 PEND_BORDE ANG_QUIEBRE LONG_TRAMO LONG_MIN TOL_COTA TOL_PUNTO TOL_UNION
                 doc ms rayo vars-orig candados
                 ss i ent capa tipo lst-tn lst-m lst-perf n-omit
                 objs-tn objs-m objs-ref obj pts piezas nueva vivas len pmed res
                 y-tn y-m ss-union n-mallas n-depur n-cortes n-borr)
  (vl-load-com)

  ;; --- Parámetros a unidades internas (radianes) ---
  (setq PEND_BORDE  (* TRSP_PEND_BORDE  (/ pi 180.0))
        ANG_QUIEBRE (* TRSP_ANG_QUIEBRE (/ pi 180.0))
        LONG_TRAMO  TRSP_LONG_TRAMO
        LONG_MIN    TRSP_LONG_MIN
        TOL_COTA    TRSP_TOL_COTA
        TOL_PUNTO   TRSP_TOL_PUNTO
        TOL_UNION   TRSP_TOL_UNION)

  ;; ---------------------------------------------------------------------------
  ;; RESTAURACIÓN DEL ENTORNO (al final y en caso de error)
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
  ;; UTILIDADES GEOMÉTRICAS
  ;; ---------------------------------------------------------------------------

  ;; Longitud de una curva (nil si no es curva)
  (defun trsp:longitud (e / r)
    (setq r (vl-catch-all-apply
              '(lambda () (vlax-curve-getDistAtParam e (vlax-curve-getEndParam e)))))
    (if (vl-catch-all-error-p r) nil r)
  )

  ;; Puntos de intersección entre dos objetos VLA (sin extender)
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

  ;; Cambio de dirección entre dos segmentos, en [0, pi]
  (defun trsp:deflexion (a b / d)
    (setq d (abs (- a b)))
    (if (> d pi) (- (* 2.0 pi) d) d)
  )

  ;; Pendiente absoluta respecto a la horizontal, en [0, pi/2]
  (defun trsp:pendiente (a)
    (setq a (rem a pi))
    (if (> a (/ pi 2.0)) (- pi a) a)
  )

  ;; Longitud real de un segmento de polilínea (recto o con bulge)
  (defun trsp:long-seg (p1 p2 b / c th)
    (setq c (distance p1 p2))
    (if (or (not b) (equal b 0.0 1e-10))
      c
      (progn
        (setq th (* 4.0 (atan (abs b))))
        (/ (* c th) (* 2.0 (sin (/ th 2.0))))
      )
    )
  )

  ;; Cota Y máxima de una lista de curvas en la X del punto (rayo vertical).
  ;; Reutiliza una única línea auxiliar.
  (defun trsp:cota-max (objs pt / ys)
    (vla-put-StartPoint rayo (vlax-3d-point (list (car pt) (+ (cadr pt) 1.0e6) (caddr pt))))
    (vla-put-EndPoint   rayo (vlax-3d-point (list (car pt) (- (cadr pt) 1.0e6) (caddr pt))))
    (foreach o objs
      (foreach p (trsp:inters o rayo) (setq ys (cons (cadr p) ys)))
    )
    (if ys (apply 'max ys))
  )

  ;; ---------------------------------------------------------------------------
  ;; REGLAS DE BORDE
  ;; angs: dirección de cada segmento | lens: longitud de cada segmento
  ;; Devuelve (k . m) = índices del primer y último segmento conservados,
  ;; o nil si deben eliminarse todos.
  ;; ---------------------------------------------------------------------------
  (defun trsp:rango-valido (angs lens n / k m j L sigue)
    (setq k 0 m (1- n))

    ;; --- Barrido desde el INICIO ---
    (setq sigue T)
    (while (and sigue (<= k m))
      (cond
        ;; a) Segmento de borde demasiado inclinado
        ((> (trsp:pendiente (nth k angs)) PEND_BORDE)
         (setq k (1+ k)))
        ;; b) Quiebre fuerte con el siguiente segmento
        ((and (< k m) (> (trsp:deflexion (nth k angs) (nth (1+ k) angs)) ANG_QUIEBRE))
         (setq k (1+ k)))
        ;; c) Tramo continuo: sumar longitudes mientras el cambio sea <= quiebre
        (t
         (setq j k L (nth k lens))
         (while (and (< j m)
                     (<= (trsp:deflexion (nth j angs) (nth (1+ j) angs)) ANG_QUIEBRE))
           (setq j (1+ j) L (+ L (nth j lens)))
         )
         (if (<= L LONG_TRAMO)
           (setq k (1+ j))        ; tramo corto: eliminar y seguir
           (setq sigue nil)       ; d) borde válido
         )
        )
      )
    )

    ;; --- Barrido desde el FINAL ---
    (setq sigue T)
    (while (and sigue (<= k m))
      (cond
        ((> (trsp:pendiente (nth m angs)) PEND_BORDE)
         (setq m (1- m)))
        ((and (> m k) (> (trsp:deflexion (nth m angs) (nth (1- m) angs)) ANG_QUIEBRE))
         (setq m (1- m)))
        (t
         (setq j m L (nth m lens))
         (while (and (> j k)
                     (<= (trsp:deflexion (nth j angs) (nth (1- j) angs)) ANG_QUIEBRE))
           (setq j (1- j) L (+ L (nth j lens)))
         )
         (if (<= L LONG_TRAMO)
           (setq m (1- j))
           (setq sigue nil)
         )
        )
      )
    )

    (if (<= k m) (cons k m))
  )

  ;; ---------------------------------------------------------------------------
  ;; PASO 1: DEPURACIÓN DE BORDES
  ;; Devuelve: nil = sin cambios | T = modificada | 'BORRAR = eliminar entidad
  ;; ---------------------------------------------------------------------------
  (defun trsp:depurar-extremos (e / ed tipo cab cola verts rec limpio pts angs lens
                                    n j rango k m sel ultv)
    (setq ed (entget e) tipo (cdr (assoc 0 ed)))
    (cond
      ;; --- LINE / ARC: un solo segmento (se mide por su cuerda) ---
      ((member tipo '("LINE" "ARC"))
       (if (trsp:rango-valido
             (list (angle (vlax-curve-getStartPoint e) (vlax-curve-getEndPoint e)))
             (list (trsp:longitud e))
             1)
         nil
         'BORRAR
       )
      )

      ;; --- LWPOLYLINE abierta ---
      ((and (= tipo "LWPOLYLINE") (zerop (logand 1 (cdr (assoc 70 ed)))))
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

       ;; b) Eliminar vértices duplicados consecutivos
       (foreach v verts
         (if (and limpio (equal (cdr (assoc 10 v)) (cdr (assoc 10 (car limpio))) 1e-8))
           (setq limpio (cons (subst (assoc 42 v) (assoc 42 (car limpio)) (car limpio))
                              (cdr limpio)))
           (setq limpio (cons v limpio))
         )
       )
       (setq verts (reverse limpio)
             pts   (mapcar '(lambda (v) (cdr (assoc 10 v))) verts)
             n     (1- (length pts)))

       (if (< n 1)
         'BORRAR
         (progn
           ;; c) Dirección (cuerda) y longitud real de cada segmento
           (setq j 0)
           (repeat n
             (setq angs (cons (angle (nth j pts) (nth (1+ j) pts)) angs)
                   lens (cons (trsp:long-seg (nth j pts) (nth (1+ j) pts)
                                             (cdr (assoc 42 (nth j verts))))
                              lens)
                   j    (1+ j))
           )
           (setq angs (reverse angs) lens (reverse lens))

           ;; d) Aplicar reglas de borde
           (setq rango (trsp:rango-valido angs lens n))
           (cond
             ((not rango) 'BORRAR)
             ((and (= (car rango) 0) (= (cdr rango) (1- n))) nil)   ; sin cambios
             (t
              ;; e) Reconstruir con los segmentos k..m (vértices k..m+1)
              (setq k (car rango) m (cdr rango) sel nil j k)
              (while (<= j (1+ m))
                (setq sel (cons (nth j verts) sel) j (1+ j))
              )
              (setq ultv (car sel)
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
    )
  )

  ;; ---------------------------------------------------------------------------
  ;; PASO 2: CORTE EN UN PUNTO
  ;; Busca la pieza que contiene el punto (sin ser extremo) y la corta.
  ;; Devuelve la entidad nueva o nil.
  ;; ---------------------------------------------------------------------------
  (defun trsp:cortar-en (lst pt / cp obj pc ult)
    (foreach e lst
      (if (and (not obj) (entget e))
        (progn
          (setq cp (vlax-curve-getClosestPointTo e pt))
          (if (and (< (distance cp pt) TOL_PUNTO)
                   (> (distance cp (vlax-curve-getStartPoint e)) TOL_PUNTO)
                   (> (distance cp (vlax-curve-getEndPoint e)) TOL_PUNTO))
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
  (setq ss (LOTE:ssget '((8 . "00-TN,00-MTR-M,00-MTR-PERF"))))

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
           (cond
             ;; PASO 0: malla demasiado corta
             ((or (not len) (< len LONG_MIN))
              (entdel e)
              (setq n-borr (1+ n-borr)))

             ;; PASO 1: depuración de bordes (puede eliminar la malla completa)
             ((eq (setq res (trsp:depurar-extremos e)) 'BORRAR)
              (entdel e)
              (setq n-mallas (1+ n-mallas) n-depur (1+ n-depur) n-borr (1+ n-borr)))

             (t
              (setq n-mallas (1+ n-mallas))
              (if res (setq n-depur (1+ n-depur)))

              ;; PASO 2: corte en intersecciones con TN y M
              (setq obj (vlax-ename->vla-object e) pts nil piezas (list e))
              (foreach r objs-ref (setq pts (append (trsp:inters obj r) pts)))
              (foreach p pts
                (if (setq nueva (trsp:cortar-en piezas p))
                  (setq piezas (cons nueva piezas) n-cortes (1+ n-cortes))
                )
              )

              ;; PASO 3: purga vertical y de piezas cortas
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

              ;; PASO 4: unión de las piezas supervivientes de esta malla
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
                        (itoa n-depur) " con bordes depurados, "
                        (itoa n-cortes) " corte(s), "
                        (itoa n-borr) " elemento(s) eliminado(s)."))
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

(princ (strcat "\nTRSP v08 cargado. Borde: " (rtos TRSP_PEND_BORDE 2 1)
               "° | Quiebre: " (rtos TRSP_ANG_QUIEBRE 2 1)
               "° | Tramo mín.: " (rtos TRSP_LONG_TRAMO 2 2) " m. Escribe TRSP."))
(princ)
