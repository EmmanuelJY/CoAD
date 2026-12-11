;;; COMPEMBO - Completar Extension Emboquillado
;;; Seleccionar polilineas A03_EMBO y AIR.A3-TN de UNA seccion.
;;; Extremos por vertices WCS: X minima/maxima; empate -> Y mayor.
;;; Desde cada extremo EMBO: horizontal hacia X del extremo TN.
;;; Primer cruce con cualquier TN seleccionado detiene la horizontal.
;;; Sin cruce: llegar a X del extremo TN y subir/bajar hasta ese vertice.
;;; Extremo libre cuyo segmento cruza TN: mover el vertice original al cruce.
;;; Con varios cruces se elige el primero desde el interior hacia el extremo.
;;; Extremo libre sin cruce: prolongacion integrada en la entidad original.
;;; Solo los vertices con varios segmentos generan trazos independientes.
;;; Si uno de esos vertices esta sobre TN y no hay cruce horizontal, se omite.
;;; Prioridad: si EMBO excede el limite X de TN, conectar vertical-horizontal.
;;; Si ademas excede su Y, mover el vertice sobre un segmento incidente a Ytn.
;;; Admite arcos, polilineas 2D WCS coplanares; no mallas ni ajustes.
(vl-load-com)

(defun ce:fallar (msg)
  (setq ce:mensaje msg)
  (exit))

(defun ce:vertices (e / d tipo fl n i pts normal)
  (setq d (entget e) tipo (cdr (assoc 0 d))
        fl (cond ((cdr (assoc 70 d))) (0))
        normal (cond ((cdr (assoc 210 d))) ('(0.0 0.0 1.0))))
  (if (or (and (= tipo "POLYLINE") (/= 0 (logand fl 94)))
          (> (abs (car normal)) 1e-10)
          (> (abs (cadr normal)) 1e-10))
    (ce:fallar "Use polilineas 2D paralelas al plano XY, sin ajuste ni mallas."))
  (setq n (fix (+ 1e-9 (vlax-curve-getEndParam e))) i 0)
  (if (vlax-curve-isClosed e) (setq n (1- n)))
  (while (<= i n)
    (setq pts (cons (vlax-curve-getPointAtParam e i) pts) i (1+ i)))
  pts)

(defun ce:extremo (p mejor sentido tol)
  (if (or (null mejor)
          (> (* sentido (- (car p) (car mejor))) tol)
          (and (equal (car p) (car mejor) tol) (> (cadr p) (cadr mejor))))
    p mejor))

(defun ce:intersecciones (a b / r)
  (setq r (vl-catch-all-apply 'vlax-invoke
            (list (vlax-ename->vla-object a) 'IntersectWith
                  (vlax-ename->vla-object b) 0)))
  (if (vl-catch-all-error-p r)
    (ce:fallar (strcat "Fallo al calcular intersecciones: " (vl-catch-all-error-message r))))
  r)

(defun ce:salida (pts / d p)
  (setq d (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity")
                '(8 . "A03_EMBO") '(100 . "AcDbPolyline")
                (cons 90 (length pts)) '(70 . 0) (cons 38 (caddr (car pts)))))
  (foreach p pts (setq d (append d (list (cons 10 (list (car p) (cadr p)))))))
  (entmakex d))

;;; Compara con el terreno en la MISMA X, no con el extremo de TN.
;;; Usa intersecciones reales (incluidos arcos). Con varios niveles toma
;;; la Y superior. Sin terreno en esa X no presupone que este por encima.
;;; 'temporal' es local de la orden, para limpiarla tambien ante un error.
(defun ce:encima-tn (p terrenos tol / tn minimo maximo ymin ymax margen datos q ytn)
  (foreach tn terrenos
    (vla-GetBoundingBox (vlax-ename->vla-object tn) 'minimo 'maximo)
    (setq minimo (vlax-safearray->list minimo)
          maximo (vlax-safearray->list maximo)
          ymin (if ymin (min ymin (cadr minimo)) (cadr minimo))
          ymax (if ymax (max ymax (cadr maximo)) (cadr maximo))))
  (setq margen (max 1.0 (- ymax ymin))
        temporal (entmakex (list '(0 . "LINE")
          (cons 10 (list (car p) (- ymin margen) (caddr p)))
          (cons 11 (list (car p) (+ ymax margen) (caddr p))))))
  (if (null temporal) (ce:fallar "No se pudo evaluar la altura del terreno."))
  (foreach tn terrenos
    (setq datos (ce:intersecciones temporal tn))
    (while datos
      (setq q (list (car datos) (cadr datos) (caddr datos)) datos (cdddr datos))
      (if (equal (car p) (car q) tol)
        (setq ytn (if ytn (max ytn (cadr q)) (cadr q))))))
  (entdel temporal)
  (setq temporal nil)
  (and ytn (> (cadr p) (+ ytn tol))))

;;; Numero de segmentos EMBO incidentes, incluyendo otras polilineas.
;;; Resultado: (numero entidad parametro extremo).
(defun ce:incidencia (p entidades tol / total dueno parametro e q u fin)
  (setq total 0)
  (foreach e entidades
    (setq q (vlax-curve-getClosestPointTo e p))
    (if (<= (distance q p) tol)
      (progn
        (setq u (vlax-curve-getParamAtPoint e q)
              fin (vlax-curve-getEndParam e))
        (if (and (not (vlax-curve-isClosed e))
                 (or (equal u 0.0 1e-8) (equal u fin 1e-8)))
          (setq total (1+ total) dueno e parametro u)
          (setq total (+ total 2))))))
  (list total dueno parametro))

;;; Devuelve parametro de interseccion en el segmento terminal, o nil.
(defun ce:interseccion-terminal (e u terrenos tol / fin inicio a b interior datos p v mejor tn)
  (setq fin (vlax-curve-getEndParam e) inicio (equal u 0.0 1e-8)
        a (if inicio 0.0 (1- fin)) b (if inicio 1.0 fin)
        interior (if inicio b a))
  (foreach tn terrenos
    (setq datos (ce:intersecciones e tn))
    (while datos
      (setq p (list (car datos) (cadr datos) (caddr datos)) datos (cdddr datos)
            v (vlax-curve-getParamAtPoint e (vlax-curve-getClosestPointTo e p)))
      (if (and v (>= v (- a 1e-8)) (<= v (+ b 1e-8))
               (or (null mejor) (< (abs (- v interior)) (abs (- mejor interior)))))
        (setq mejor (max a (min b v))))))
  mejor)

(defun ce:poner (codigo valor d)
  (if (assoc codigo d) (subst (cons codigo valor) (assoc codigo d) d)
    (append d (list (cons codigo valor)))))

;;; Mueve exclusivamente el vertice extremo de la entidad original.
;;; Conserva cantidad de vertices, bulges, anchos, capa y handle.
;;; El historial de la orden permite restaurar los datos ante un fallo.
(defun ce:mover-vertice (e u objetivo / d fin p actual n indice nuevo x v vs vd)
  (setq d (entget e) fin (vlax-curve-getEndParam e)
        indice (fix (+ u 1e-8))
        actual (vlax-curve-getPointAtParam e indice)
        p (trans objetivo 0 e))
  (if (<= (distance actual objetivo) 1e-7)
    nil
    (progn
      (if (= (cdr (assoc 0 d)) "LWPOLYLINE")
        (progn
          (setq n -1)
          (foreach x d
            (if (= (car x) 10)
              (progn
                (setq n (1+ n))
                (if (= n indice) (setq x (cons 10 (list (car p) (cadr p)))))))
            (setq nuevo (cons x nuevo)))
          (if (null (entmod (reverse nuevo)))
            (ce:fallar "No se pudo mover el vertice de la polilinea original.")))
        (progn
          (setq v (entnext e))
          (while (= "VERTEX" (cdr (assoc 0 (entget v))))
            (setq vs (cons v vs) v (entnext v)))
          (setq v (nth indice (reverse vs)) vd (entget v))
          ;; La cabecera fue leida antes de editar el VERTEX.
          (if (null (entmod (ce:poner 10 p vd)))
            (ce:fallar "No se pudo mover el vertice de la polilinea original."))))
      (entupd e)
      (if (> (distance objetivo (vlax-curve-getPointAtParam e indice)) 1e-7)
        (ce:fallar "No se pudo verificar la nueva posicion del vertice."))
      T)))

(defun ce:mover-extremo (e u objetivo)
  (ce:mover-vertice e u objetivo))

;;; Lado -1: izquierda; lado +1: derecha. Igualdad no es exceso.
(defun ce:fuera-limite-x (p destino lado tol)
  (> (* lado (- (car p) (car destino))) tol))

(defun ce:ruta-vh (p destino tol / esquina ruta)
  (setq esquina (list (car p) (cadr destino) (caddr p)) ruta (list p))
  (if (> (distance p esquina) tol) (setq ruta (append ruta (list esquina))))
  (if (> (distance (last ruta) destino) tol) (setq ruta (append ruta (list destino))))
  ruta)

;;; Encuentra Y objetivo SOLO en segmentos existentes incidentes al vertice.
;;; Si varios alcanzan la cota, elige el recorrido mas corto desde el vertice.
;;; Resultado: (entidad indice-vertice punto), o nil si no se puede alcanzar.
(defun ce:alcanzar-y (p y entidades tol / e minimo maximo xmin xmax margen
                       datos q v fin cerrada puntos k segmentos seg base
                       recorrido mejor resultado vertice)
  (foreach e entidades
    (vla-GetBoundingBox (vlax-ename->vla-object e) 'minimo 'maximo)
    (setq minimo (vlax-safearray->list minimo) maximo (vlax-safearray->list maximo)
          xmin (if xmin (min xmin (car minimo)) (car minimo))
          xmax (if xmax (max xmax (car maximo)) (car maximo))))
  (setq margen (max 1.0 (- xmax xmin))
        temporal (entmakex (list '(0 . "LINE")
          (cons 10 (list (- xmin margen) y (caddr p)))
          (cons 11 (list (+ xmax margen) y (caddr p))))))
  (if (null temporal) (ce:fallar "No se pudo buscar la cota de ajuste."))
  (foreach e entidades
    (setq datos (ce:intersecciones temporal e)
          fin (vlax-curve-getEndParam e) cerrada (vlax-curve-isClosed e)
          puntos (reverse (ce:vertices e)))
    (while datos
      (setq q (list (car datos) (cadr datos) (caddr datos)) datos (cdddr datos)
            v (vlax-curve-getParamAtPoint e (vlax-curve-getClosestPointTo e q)) k 0)
      (foreach vertice puntos
        (if (<= (distance p vertice) tol)
          (progn
            (setq segmentos nil)
            (if (> k 0) (setq segmentos (cons (1- k) segmentos)))
            (if (< k fin) (setq segmentos (cons k segmentos)))
            (if (and cerrada (= k 0)) (setq segmentos (cons (1- (fix fin)) segmentos)))
            (foreach seg segmentos
              (if (and v (>= v (- seg 1e-8)) (<= v (+ seg 1.0 1e-8)))
                (progn
                  (setq base (if (and cerrada (= k 0) (= seg (1- (fix fin)))) fin k)
                        recorrido (abs (- (vlax-curve-getDistAtParam e base)
                                          (vlax-curve-getDistAtParam e (max 0.0 (min fin v))))))
                  (if (or (null mejor) (< recorrido mejor))
                    (setq mejor recorrido resultado (list e k (list (car q) y (caddr p))))))))))
        (setq k (1+ k)))))
  (entdel temporal)
  (setq temporal nil)
  resultado)

;;; Para un extremo libre SIN cruce previo, integra la ruta en su entidad.
;;; Conserva el punto de arranque y agrega la horizontal y el codo si procede.
(defun ce:integrar-ruta (e u ruta / obj inicio pts nuevos tipo plano coords
                         n i bulges anchos ancho1 ancho2 cambio j p)
    (progn
      (setq obj (vlax-ename->vla-object e) inicio (equal u 0.0 1e-8)
            pts (reverse (ce:vertices e)) n (length pts)
            tipo (cdr (assoc 0 (entget e))) i 0)
      (repeat (1- n)
        (vla-GetWidth obj i 'ancho1 'ancho2)
        (setq bulges (append bulges (list (vla-GetBulge obj i)))
              anchos (append anchos (list (list ancho1 ancho2))) i (1+ i)))
      (setq cambio (length (cdr ruta)))
      (if inicio
        (setq nuevos (append (reverse (cdr ruta)) pts))
        (setq nuevos (append pts (cdr ruta))))
      (foreach p nuevos
        (setq plano (trans p 0 e)
              coords (append coords (if (= tipo "LWPOLYLINE")
                                      (list (car plano) (cadr plano)) plano))))
      (vla-put-Coordinates obj (vlax-make-variant
        (vlax-safearray-fill (vlax-make-safearray vlax-vbDouble (cons 0 (1- (length coords)))) coords)))
      (setq i 0)
      (repeat (1- (length nuevos))
        (setq j (if inicio (- i cambio) i))
        (if (or (< j 0) (>= j (length bulges)))
          (progn (vla-SetBulge obj i 0.0) (vla-SetWidth obj i 0.0 0.0))
          (progn (vla-SetBulge obj i (nth j bulges))
                 (vla-SetWidth obj i (car (nth j anchos)) (cadr (nth j anchos)))))
        (setq i (1+ i)))
      (entupd e)
      T))

(defun ce:guardar-original (e / obj i n bulges anchos ancho1 ancho2)
  (setq obj (vlax-ename->vla-object e) i 0
        n (fix (+ 1e-9 (vlax-curve-getEndParam e))))
  (repeat n
    (vla-GetWidth obj i 'ancho1 'ancho2)
    (setq bulges (append bulges (list (vla-GetBulge obj i)))
          anchos (append anchos (list (list ancho1 ancho2))) i (1+ i)))
  (list e (vla-get-Coordinates obj) bulges anchos))

(defun ce:restaurar-ruta (registro / obj i ancho bul)
  (setq obj (vlax-ename->vla-object (car registro)) i 0)
  (vla-put-Coordinates obj (cadr registro))
  (foreach bul (caddr registro)
    (setq ancho (nth i (cadddr registro)))
    (vla-SetBulge obj i bul)
    (vla-SetWidth obj i (car ancho) (cadr ancho))
    (setq i (1+ i)))
  (entupd (car registro)))
(defun c:COMPEMBO (/ *error* doc marca creadas temporal ss i e capa pts p z
                     emin emax tmin tmax terrenos tol par origen destino
                     esquina datos cruce mejor distancia sentido trazos
                     ruta nueva capaDatos embos inc paramCruce resuelto movidos tn ce:mensaje
                     historial registro descartadas lado ajuste posible actualizado casosLimite sinCota)
  (defun *error* (msg)
    (if ce:mensaje (setq msg ce:mensaje))
    (if (and temporal (entget temporal)) (entdel temporal))
    (foreach e creadas (if (entget e) (entdel e)))
    (foreach registro historial (ce:restaurar-ruta registro))
    (if marca (vla-EndUndoMark doc))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq tol 1e-7)
  (prompt "\nSeleccione EMBO y terreno de una sola seccion: ")
  (setq ss (ssget '((0 . "LWPOLYLINE,POLYLINE") (8 . "A03_EMBO,AIR.A3-TN"))))
  (if ss
    (progn
      (setq i 0)
      (while (< i (sslength ss))
        (setq e (ssname ss i) i (1+ i)
              capa (strcase (cdr (assoc 8 (entget e)))) pts (ce:vertices e))
        (foreach p pts
          (if (null z) (setq z (caddr p)))
          (if (not (equal z (caddr p) tol))
            (ce:fallar "Todas las polilineas deben tener la misma elevacion WCS."))
          (if (= capa "A03_EMBO")
            (setq emin (ce:extremo p emin -1 tol) emax (ce:extremo p emax 1 tol))
            (setq tmin (ce:extremo p tmin -1 tol) tmax (ce:extremo p tmax 1 tol))))
        (if (= capa "AIR.A3-TN") (setq terrenos (cons e terrenos))
          (setq embos (cons e embos))))
      (if (not (and emin emax tmin tmax))
        (ce:fallar "Incluya al menos una polilinea de cada capa en la seleccion."))
      (if (or (equal (car emin) (car emax) tol) (equal (car tmin) (car tmax) tol))
        (ce:fallar "Ambas capas deben tener extremos X diferentes."))
      (setq capaDatos (tblsearch "LAYER" "A03_EMBO"))
      (if (/= 0 (logand 4 (cdr (assoc 70 capaDatos))))
        (ce:fallar "Desbloquee la capa A03_EMBO antes de ejecutar."))
      (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
      (vla-StartUndoMark doc)
      (setq marca T)
      (foreach e embos (setq historial (cons (ce:guardar-original e) historial)))
      (foreach par (list (list emin tmin -1.0) (list emax tmax 1.0))
        (setq origen (car par) destino (cadr par)
              lado (caddr par)
              esquina (list (car destino) (cadr origen) z)
              mejor nil ruta (list origen) resuelto nil
              inc (ce:incidencia origen embos tol))
        ;; Resolver primero el exceso de X; no pasa por la rutina anterior.
        (if (ce:fuera-limite-x origen destino lado tol)
          (progn
            (setq resuelto T posible T actualizado nil
                  casosLimite (1+ (if casosLimite casosLimite 0)))
            (if (> (cadr origen) (+ (cadr destino) tol))
              (progn
                (setq ajuste (ce:alcanzar-y origen (cadr destino) embos tol))
                (if ajuste
                  (progn
                    (ce:mover-vertice (car ajuste) (cadr ajuste) (caddr ajuste))
                    (setq origen (caddr ajuste) actualizado T))
                  (progn
                    (setq posible nil sinCota (1+ (if sinCota sinCota 0)))
                    (princ "\nExceso X omitido: ningun segmento incidente alcanza la Y objetivo.")))))
            (if posible
              (progn
                (setq ruta (ce:ruta-vh origen destino tol))
                (if (> (length ruta) 1)
                  (if (= (car inc) 1)
                    (progn (ce:integrar-ruta (cadr inc) (caddr inc) ruta) (setq actualizado T))
                    (progn
                      (setq nueva (ce:salida ruta))
                      (if (null nueva) (ce:fallar "No se pudo conectar el exceso X con TN."))
                      (setq creadas (cons nueva creadas) trazos (1+ (if trazos trazos 0))))))))
            (if actualizado (setq movidos (1+ (if movidos movidos 0))))))
        (if (and (not resuelto) (= (car inc) 1))
          (progn
            (setq paramCruce (ce:interseccion-terminal (cadr inc) (caddr inc) terrenos tol))
            (if paramCruce
              (progn
                (setq resuelto T)
                (if (ce:mover-extremo (cadr inc) (caddr inc)
                      (vlax-curve-getPointAtParam (cadr inc) paramCruce))
                  (setq movidos (1+ (if movidos movidos 0))))))))
        (if (not resuelto)
        (progn
        (if (> (abs (- (car esquina) (car origen))) tol)
          (progn
            (setq temporal (entmakex (list '(0 . "LINE")
                          (cons 10 origen) (cons 11 esquina))))
            (if (null temporal) (ce:fallar "No se pudo crear la linea auxiliar."))
            (setq sentido (if (> (car esquina) (car origen)) 1.0 -1.0))
            (foreach e terrenos
              (setq datos (ce:intersecciones temporal e))
              (while datos
                (setq cruce (list (car datos) (cadr datos) (caddr datos))
                      datos (cdddr datos)
                      distancia (* sentido (- (car cruce) (car origen))))
                (if (and (>= distancia (- tol))
                         (<= distancia (+ tol (abs (- (car esquina) (car origen)))))
                         (or (null mejor) (< (distance origen cruce) (distance origen mejor))))
                  (setq mejor cruce))))
            (entdel temporal)
            (setq temporal nil)))
        (if mejor
          (if (> (distance origen mejor) tol) (setq ruta (append ruta (list mejor))))
          (if (and (>= (car inc) 2) (ce:encima-tn origen terrenos tol))
            (progn
              (setq descartadas (1+ (if descartadas descartadas 0)))
              (princ "\nProlongacion descartada: vertice sobre TN sin cruce horizontal."))
            (progn
              (if (> (distance origen esquina) tol) (setq ruta (append ruta (list esquina))))
              (if (> (distance (last ruta) destino) tol)
                (setq ruta (append ruta (list destino)))))))
        (if (> (length ruta) 1)
          (progn
            (if (= (car inc) 1)
              (progn
                (ce:integrar-ruta (cadr inc) (caddr inc) ruta)
                (setq movidos (1+ (if movidos movidos 0))))
              (progn
            (setq nueva (ce:salida ruta))
            (if (null nueva) (ce:fallar "No se pudo crear la prolongacion."))
            (setq creadas (cons nueva creadas) trazos (1+ (if trazos trazos 0))))))))))
      (vla-EndUndoMark doc)
      (setq marca nil creadas nil historial nil)
      (princ (strcat "\nProceso terminado. Prolongaciones creadas: " (itoa (if trazos trazos 0))
                     ". Extremos originales actualizados: " (itoa (if movidos movidos 0))
                     ". Descartadas por estar sobre TN sin cruce: " (itoa (if descartadas descartadas 0))
                     ". Casos fuera del limite X: " (itoa (if casosLimite casosLimite 0))
                     "; sin segmento hasta Y objetivo: " (itoa (if sinCota sinCota 0))
                     ". Capa: A03_EMBO."))))
  (princ))

(princ "\nCOMPEMBO v6 cargado: exceso X con ajuste de vertice y conexion vertical-horizontal.")
(princ)
