;;; ===========================================================================
;;;  LineaGuia.lsp  (v4)
;;;  Comando: GUIAV
;;;
;;;  Agrega una línea guía VERTICAL de 12 unidades (capa 00-MTR) en el punto de
;;;  giro de cada polilínea: el extremo SUPERIOR del tramo vertical que sirve de
;;;  giro para llegar al punto final.
;;;
;;;  Cómo reconoce el tramo de giro (sin depender de izquierda/derecha):
;;;    El tramo de giro es el borde cerrado de la "U": en su extremo superior la
;;;    polilínea sale hacia un lado y en su extremo inferior también sale hacia
;;;    el MISMO lado. Si es hacia la derecha, el perfil es normal; si es hacia
;;;    la izquierda, el perfil está reflejado. Ambos casos funcionan igual.
;;;
;;;  Se excluyen:
;;;    - Tramos cuyos vecinos salen hacia lados opuestos (escalones internos).
;;;    - Verticales de remate: el punto superior es inicio/fin de la polilínea.
;;;    - Polilíneas sin tramo vertical (solo horizontales o inclinadas).
;;;
;;;  Otras líneas o polilíneas cercanas (guías existentes, líneas largas que
;;;  llegan al perfil, etc.) NO influyen en la ubicación de la guía, y la guía
;;;  se coloca aunque ya exista otra entidad en ese lugar.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuración --------------------------------------------------------
(setq *GUIAV-LONG*  12.0)     ; longitud de la guía
(setq *GUIAV-CAPA*  "00-MTR") ; capa de la guía (se crea si no existe)
(setq *GUIAV-TOL*   1e-4)     ; tolerancia general
(setq *GUIAV-TOLV*  1e-3)     ; tolerancia de verticalidad (dx / longitud)

;; ---- Utilidades -----------------------------------------------------------

(defun _guiav-mid (a b)
  (mapcar '(lambda (x y) (/ (+ x y) 2.0)) a b)
)

(defun _guiav-bbox (ent / o mn mx)
  (setq o (vlax-ename->vla-object ent))
  (vla-GetBoundingBox o 'mn 'mx)
  (setq mn (vlax-safearray->list mn) mx (vlax-safearray->list mx))
  (list (car mn) (cadr mn) (car mx) (cadr mx))
)

(defun _guiav-solapa (a b / tol)
  (setq tol *GUIAV-TOL*)
  (and (<= (car a) (+ (caddr b) tol)) (<= (car b) (+ (caddr a) tol))
       (<= (cadr a) (+ (cadddr b) tol)) (<= (cadr b) (+ (cadddr a) tol)))
)

;; Lado hacia el que sale la polilínea desde el vértice v, mirando el punto
;; medio del segmento vecino (param pm). Devuelve 1 (derecha), -1 (izquierda),
;; 0 (vertical) o nil (no hay segmento vecino).
(defun _guiav-lado (ent v pm / q dx)
  (if (and pm (setq q (vlax-curve-getPointAtParam ent pm)))
    (progn
      (setq dx (- (car q) (car v)))
      (cond ((> dx *GUIAV-TOL*) 1) ((< dx (- *GUIAV-TOL*)) -1) (T 0))))
)

;; Parámetro medio del segmento vecino antes / después del segmento i
(defun _guiav-pm-antes (ent i n)
  (cond ((> i 0) (- i 0.5))
        ((vlax-curve-isClosed ent) (- n 0.5))
        (T nil))
)
(defun _guiav-pm-despues (ent i n)
  (cond ((< (1+ i) n) (+ i 1.5))
        ((vlax-curve-isClosed ent) 0.5)
        (T nil))
)

;; Lados hacia los que salen OTRAS polilíneas seleccionadas que pasan por p.
;; (Para perfiles donde el tramo superior es otra polilínea distinta.)
(defun _guiav-lados-ajenos (p ents self / r cp prm ep q dx)
  (foreach e ents
    (if (and (not (eq e self))
             (setq cp (vlax-curve-getClosestPointTo e p))
             (< (distance (list (car cp) (cadr cp)) (list (car p) (cadr p))) *GUIAV-TOL*)
             (setq prm (vlax-curve-getParamAtPoint e cp)))
      (progn
        (setq ep (vlax-curve-getEndParam e))
        (foreach s (list (- prm 0.25) (+ prm 0.25))
          (if (and (>= s 0.0) (<= s ep)
                   (setq q (vlax-curve-getPointAtParam e s)))
            (progn
              (setq dx (- (car q) (car p)))
              (cond ((> dx *GUIAV-TOL*)      (setq r (cons 1 r)))
                    ((< dx (- *GUIAV-TOL*)) (setq r (cons -1 r))))))))))
  r
)

;; Candidatos de giro de una polilínea.
;; Devuelve lista de (PuntoSuperior Fuerte bbox)
;;   Fuerte = T   -> los dos vecinos salen al mismo lado (giro seguro)
;;   Fuerte = nil -> el extremo inferior es inicio/fin de la polilínea
;;                   (perfil dibujado con dos polilíneas)
(defun _guiav-candidatos (ent ents / ep n i p1 p2 pm dx len arriba ladoTop ladoBot
                                 pmTop pmBot box r)
  (setq ep  (vlax-curve-getEndParam ent)
        n   (fix (+ ep 0.5))
        box (_guiav-bbox ent)
        i   0)
  (while (< i n)
    (setq p1 (vlax-curve-getPointAtParam ent i)
          p2 (vlax-curve-getPointAtParam ent (1+ i))
          pm (vlax-curve-getPointAtParam ent (+ i 0.5)))
    (if (and p1 p2 pm)
      (progn
        (setq dx  (abs (- (car p2) (car p1)))
              len (distance p1 p2))
        (if (and (> len *GUIAV-TOL*)
                 (<= dx (* len *GUIAV-TOLV*))                       ; vertical
                 (< (distance pm (_guiav-mid p1 p2)) *GUIAV-TOL*))  ; recto
          (progn
            (setq arriba (> (cadr p1) (cadr p2)))   ; T si p1 es el superior
            (if arriba
              (setq pmTop (_guiav-pm-antes ent i n)   pmBot (_guiav-pm-despues ent i n))
              (setq pmTop (_guiav-pm-despues ent i n) pmBot (_guiav-pm-antes ent i n)))
            (setq ladoTop (_guiav-lado ent (if arriba p1 p2) pmTop)
                  ladoBot (_guiav-lado ent (if arriba p2 p1) pmBot))
            (cond
              ;; Arriba termina la polilínea, pero otra polilínea seleccionada
              ;; continúa desde ese punto hacia el mismo lado que abajo -> giro
              ((and (null ladoTop) ladoBot (/= ladoBot 0)
                    (member ladoBot (_guiav-lados-ajenos (if arriba p1 p2) ents ent)))
               (setq r (cons (list (if arriba p1 p2) T box) r)))
              ((or (null ladoTop) (= ladoTop 0)))          ; remate / no es giro
              ((null ladoBot)                              ; abajo termina suelto
               (setq r (cons (list (if arriba p1 p2) nil box) r)))
              ((= ladoTop ladoBot)                         ; borde de la "U"
               (setq r (cons (list (if arriba p1 p2) T box) r)))
              ;; lados opuestos -> escalón interno, se descarta
            )))))
    (setq i (1+ i))
  )
  r
)

(defun _guiav-capa (nom)
  (if (and nom (not (tblsearch "LAYER" nom)))
    (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord")
                   '(100 . "AcDbLayerTableRecord") (cons 2 nom)
                   '(70 . 0) '(62 . 7) '(6 . "Continuous"))))
)

(defun _guiav-linea (p / q)
  (setq q (list (car p) (+ (cadr p) *GUIAV-LONG*) (caddr p)))
  (entmakex (list '(0 . "LINE") (cons 8 *GUIAV-CAPA*) (cons 10 p) (cons 11 q)))
)

(defun _guiav-ya-en (p lst)
  (vl-some '(lambda (q) (equal (list (car p) (cadr p)) (list (car q) (cadr q)) *GUIAV-TOL*))
           lst)
)

;; ---- Comando principal ----------------------------------------------------
(defun c:GUIAV ( / *error* doc ss i ents cands fuertes debiles puntos p nOk)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ)
  )

  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (princ "\nSeleccione las polilíneas: ")
  (if (setq ss (ssget '((0 . "LWPOLYLINE,POLYLINE"))))
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (setq ents (cons (ssname ss i) ents) i (1+ i)))
      (foreach e ents
        (setq cands (append (_guiav-candidatos e ents) cands)))
      (foreach c cands
        (if (cadr c)
          (setq fuertes (cons c fuertes))
          (setq debiles (cons c debiles))))

      ;; Débiles: solo si en su misma zona no hay un giro seguro
      (foreach d debiles
        (if (not (vl-some '(lambda (f) (_guiav-solapa (caddr d) (caddr f))) fuertes))
          (setq fuertes (cons d fuertes))))

      (vla-StartUndoMark doc)
      (_guiav-capa *GUIAV-CAPA*)
      (setq nOk 0)
      (foreach c fuertes
        (setq p (car c))
        (if (not (_guiav-ya-en p puntos))      ; evita duplicar en esta corrida
          (progn
            (_guiav-linea p)
            (setq puntos (cons p puntos) nOk (1+ nOk)))))
      (vla-EndUndoMark doc)
      (princ (strcat "\n--- Polilíneas: " (itoa (sslength ss))
                     "  |  Guías creadas: " (itoa nOk) " ---"))
    )
    (princ "\nNo se seleccionó nada.")
  )
  (princ)
)

(princ "\nLineaGuia v4 cargado. Escriba GUIAV para ejecutar.")
(princ)
