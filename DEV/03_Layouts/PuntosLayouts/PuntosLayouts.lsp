;;; =====================================================================
;;; PuntosLayouts.lsp  -  Comando: PCL
;;; ---------------------------------------------------------------------
;;; Crea puntos COGO de Civil 3D a lo largo de una linea/polilinea que
;;; representa la longitud total de un tramo. En cada progresiva limite
;;; de los viewports de cada lamina se coloca un punto cuya descripcion
;;; indica: layout, viewport (VP1/VP2), INICIO/FINAL y la progresiva.
;;;
;;; Ejemplo de descripcion:
;;;   FLM-I03-GEG-VID-P-PP-001-01 VP1 INICIO 0+000.00
;;;
;;; Logica (por lamina con inicio s):
;;;   VP1 : [s , s+380]
;;;   VP2 : [s+360 , s+610]        (solape 20 m)
;;;   Siguiente lamina: s+590       (solape 20 m)
;;;   Primer VP1 arranca 20 m antes del inicio, salvo si el inicio es 0.
;;;   Fin: si el final de VP1 >= final del tramo -> no hay VP2 y termina;
;;;        si el final de VP2 >= final del tramo -> termina.
;;;   Puntos fuera de la polilinea se proyectan sobre la tangente
;;;   del extremo correspondiente.
;;;
;;; La progresiva crece en el sentido de dibujo de la polilinea.
;;; =====================================================================

(vl-load-com)

;;; ---------------- Configuracion ----------------
(setq *PL:PREFIJO* "FLM-I03-GEG-VID-P-PP-")
(setq *PL:ANCHO1*  380.0)        ; m que muestra el Viewport 1 (1:1000)
(setq *PL:ANCHO2*  250.0)        ; m que muestra el Viewport 2 (1:1000)
(setq *PL:SOLAPE*   20.0)        ; margen / solape en m
(setq *PL:CAPA*    "PT-LAYOUTS") ; capa de los puntos COGO
(setq *PL:TOL*      0.001)

;;; ---------------- Conexion con Civil 3D ----------------
(defun PL:CivilApp (/ app res)
  (foreach ver '("14.0" "13.9" "13.8" "13.7" "13.6" "13.5" "13.4" "13.3" "13.2" "13.0")
    (if (not app)
      (progn
        (setq res (vl-catch-all-apply
                    'vla-GetInterfaceObject
                    (list (vlax-get-acad-object)
                          (strcat "AeccXUiLand.AeccApplication." ver))))
        (if (not (vl-catch-all-error-p res)) (setq app res)))))
  app)

;;; ---------------- Utilidades ----------------
(defun PL:Pad (s n) (while (< (strlen s) n) (setq s (strcat "0" s))) s)

;; Progresiva con formato  K+MMM.MM
(defun PL:Prog (st / km m)
  (setq st (/ (fix (+ (* st 100.0) 0.5)) 100.0))
  (setq km (fix (/ (+ st 1e-6) 1000.0)))
  (setq m  (- st (* km 1000.0)))
  (if (< m 0.0) (setq m 0.0))
  (strcat (itoa km) "+" (PL:Pad (rtos m 2 2) 6)))

(defun PL:Unit (v / l)
  (setq l (distance '(0.0 0.0 0.0) v))
  (mapcar '(lambda (x) (/ x l)) v))

;; Punto a distancia d desde el inicio de la curva (extrapola en extremos)
(defun PL:PtEnDist (cur d len / p u)
  (cond
    ((< d 0.0)
     (setq p (vlax-curve-getStartPoint cur)
           u (PL:Unit (vlax-curve-getFirstDeriv cur (vlax-curve-getStartParam cur))))
     (mapcar '(lambda (a b) (+ a (* b d))) p u))
    ((> d len)
     (setq p (vlax-curve-getEndPoint cur)
           u (PL:Unit (vlax-curve-getFirstDeriv cur (vlax-curve-getEndParam cur))))
     (mapcar '(lambda (a b) (+ a (* b (- d len)))) p u))
    (T (vlax-curve-getPointAtDist cur d))))

;; Crea un punto COGO con descripcion
(defun PL:AddCogo (pts pt desc / p)
  (setq p (vlax-invoke-method pts 'Add (vlax-3d-point pt)))
  (vlax-put-property p 'RawDescription desc)
  (vl-catch-all-apply 'vlax-put-property (list p 'Layer *PL:CAPA*))
  p)

;; Crea los puntos INICIO y FINAL de un viewport
(defun PL:ParVP (pts cur len pi0 lay vp ini fin)
  (PL:AddCogo pts (PL:PtEnDist cur (- ini pi0) len)
              (strcat lay " VP" vp " INICIO " (PL:Prog ini)))
  (PL:AddCogo pts (PL:PtEnDist cur (- fin pi0) len)
              (strcat lay " VP" vp " FINAL " (PL:Prog fin)))
  (princ (strcat "\n   VP" vp ": " (PL:Prog ini) " - " (PL:Prog fin))))

;;; ---------------- Comando principal ----------------
(defun c:PCL (/ *error* doc civ cdoc pts ss cur len tramo pi0 pfin
                s n v1i v1f v2i v2f listo oldDz lay npts)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (if oldDz (setvar "DIMZIN" oldDz))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  ;; Civil 3D
  (setq civ (PL:CivilApp))
  (if (null civ)
    (progn (princ "\nNo se pudo conectar con Civil 3D. Ejecute el comando en Civil 3D.") (exit)))
  (setq cdoc (vlax-get-property civ 'ActiveDocument)
        pts  (vlax-get-property cdoc 'Points))

  ;; Seleccion de la curva
  (princ "\nSeleccione la linea o polilinea que representa el tramo: ")
  (setq ss (ssget "_:S:E" '((0 . "LINE,LWPOLYLINE,POLYLINE,ARC,SPLINE"))))
  (if (null ss) (progn (princ "\nNada seleccionado.") (exit)))
  (setq cur (ssname ss 0)
        len (vlax-curve-getDistAtParam cur (vlax-curve-getEndParam cur)))
  (if (<= len *PL:TOL*) (progn (princ "\nLa curva no tiene longitud.") (exit)))

  ;; Datos
  (setq tramo (getstring "\nNumero de tramo <001>: "))
  (if (= tramo "") (setq tramo "001"))
  (setq tramo (PL:Pad tramo 3))
  (setq pi0 (getreal "\nProgresiva inicial del tramo <0.00>: "))
  (if (null pi0) (setq pi0 0.0))
  (setq pfin (+ pi0 len))

  (setq oldDz (getvar "DIMZIN"))
  (setvar "DIMZIN" 0)
  (vla-StartUndoMark doc)

  ;; Capa de puntos
  (if (not (tblsearch "LAYER" *PL:CAPA*))
    (vla-Add (vla-get-Layers doc) *PL:CAPA*))

  (princ (strcat "\nTramo " tramo ": " (PL:Prog pi0) " - " (PL:Prog pfin)
                 "  (L = " (rtos len 2 2) " m)"))

  ;; Inicio del primer VP1
  (setq s (if (equal pi0 0.0 *PL:TOL*) pi0 (max 0.0 (- pi0 *PL:SOLAPE*)))
        n 1
        npts 0
        listo nil)

  (while (not listo)
    (setq lay (strcat *PL:PREFIJO* tramo "-" (PL:Pad (itoa n) 2)))
    (princ (strcat "\n" lay))
    ;; Viewport 1
    (setq v1i s
          v1f (+ s *PL:ANCHO1*))
    (PL:ParVP pts cur len pi0 lay "1" v1i v1f)
    (setq npts (+ npts 2))
    (if (>= (+ v1f *PL:TOL*) pfin)
      (progn (princ "\n   VP2: no requerido (eliminar)") (setq listo T))
      (progn
        ;; Viewport 2
        (setq v2i (- v1f *PL:SOLAPE*)
              v2f (+ v2i *PL:ANCHO2*))
        (PL:ParVP pts cur len pi0 lay "2" v2i v2f)
        (setq npts (+ npts 2))
        (if (>= (+ v2f *PL:TOL*) pfin)
          (setq listo T)
          (setq s (- v2f *PL:SOLAPE*)
                n (1+ n))))))

  (vla-EndUndoMark doc)
  (setvar "DIMZIN" oldDz)
  (princ (strcat "\n\nListo: " (itoa n) " lamina(s), "
                 (itoa npts) " puntos COGO en la capa " *PL:CAPA* "."))
  (princ))

(princ "\nPuntosLayouts cargado. Comando: PCL")
(princ)
