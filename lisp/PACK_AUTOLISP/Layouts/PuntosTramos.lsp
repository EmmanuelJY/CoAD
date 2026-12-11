;;; =====================================================================
;;; PuntosTramos.lsp  -  Comando: PCT
;;; ---------------------------------------------------------------------
;;; Lee la tabla de tramos (Excel o CSV ubicado en la carpeta del DWG):
;;;     TRAMO | INICIO | FINAL | DESCRIPTION
;;; y crea puntos COGO de Civil 3D en las progresivas limite de cada
;;; viewport de cada lamina, a lo largo de un ALINEAMIENTO de Civil 3D
;;; o de una LINEA/POLILINEA que representa el eje completo.
;;;
;;; Descripcion del punto:   TRAMO-LAYOUT-VIEWPORT-SERIE
;;;     ej.  001-01-1-A
;;; Nombre del punto:        descripcion + -I (inicio) / -F (final)
;;;     ej.  001-01-1-A-I   /   001-01-1-A-F
;;;
;;; Logica por lamina con inicio s:
;;;   VP1 : [s , s+380]
;;;   VP2 : [s+360 , s+610]        (solape 20 m)
;;;   Siguiente lamina: s+590       (solape 20 m)
;;;   Primer VP1 arranca 20 m antes del INICIO, salvo si INICIO = 0.
;;;   Fin: si el final de VP1 >= FINAL -> sin VP2, termina;
;;;        si el final de VP2 >= FINAL -> termina.
;;;   Progresivas fuera del eje se proyectan sobre la tangente del extremo.
;;;
;;; MODO VERIFICAR (opcional, se elige al inicio):
;;;   Se selecciona una 2da polilinea que avanza en paralelo al eje
;;;   (ej. terreno o rasante en el perfil). Para cada viewport se arma un
;;;   recuadro con base en el segmento INICIO-FINAL y altura *PT:REC_ALTO*
;;;   hacia arriba o hacia abajo. Si la 2da polilinea sale del recuadro,
;;;   ambos puntos del viewport se desplazan en Y en pasos de *PT:REC_PASO*
;;;   (el mismo desfase para INICIO y FINAL) hasta que quede dentro.
;;;   Ajuste alternativo "Margen": desplaza lo justo para que el borde
;;;   superior del recuadro quede al menos *PT:REC_MARGEN* (10%) de su
;;;   altura por encima del punto mas alto de la polilinea.
;;; =====================================================================

(vl-load-com)

;;; ---------------- Configuracion ----------------
(setq *PT:ANCHO1*    380.0)        ; m del Viewport 1 (1:1000)
(setq *PT:ANCHO2*    250.0)        ; m del Viewport 2 (1:1000)
(setq *PT:SOLAPE*     20.0)        ; margen / solape en m
(setq *PT:CAPA*      "PT-LAYOUTS") ; capa de los puntos COGO
(setq *PT:SEP*       "-")          ; separador en la descripcion
(setq *PT:DIGTRAMO*   3)           ; digitos del tramo   (1 -> 001)
(setq *PT:DIGLAYOUT*  2)           ; digitos del layout  (1 -> 01)
(setq *PT:TOL*        0.001)

;; Modo Verificar
(setq *PT:REC_ALTO*    100.0)      ; altura del recuadro de verificacion
(setq *PT:REC_PASO*     40.0)      ; paso de desplazamiento en Y
(setq *PT:REC_MAXPASOS*   50)      ; limite de pasos (seguridad)
(setq *PT:REC_MARGEN*   0.10)      ; ajuste Margen: fraccion de la altura libre sobre el punto mas alto
(setq *PT:MUESTREO*      1.0)      ; paso de muestreo para splines / curvas no polilinea

;;; ---------------- Civil 3D ----------------
(defun PT:CivilApp (/ app res)
  (foreach ver '("14.0" "13.9" "13.8" "13.7" "13.6" "13.5" "13.4" "13.3" "13.2" "13.0")
    (if (not app)
      (progn
        (setq res (vl-catch-all-apply
                    'vla-GetInterfaceObject
                    (list (vlax-get-acad-object)
                          (strcat "AeccXUiLand.AeccApplication." ver))))
        (if (not (vl-catch-all-error-p res)) (setq app res)))))
  app)

;;; ---------------- Utilidades de texto ----------------
(defun PT:Pad (s n) (while (< (strlen s) n) (setq s (strcat "0" s))) s)

(defun PT:Trim (s) (vl-string-trim " \t\"" s))

(defun PT:Split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))

(defun PT:VarVal (v) (if (= (type v) 'VARIANT) (vlax-variant-value v) v))

(defun PT:Num (v)
  (setq v (PT:VarVal v))
  (cond ((numberp v) (float v))
        ((= (type v) 'STR) (distof (vl-string-translate "," "." (PT:Trim v)) 2))))

(defun PT:Txt (v)
  (setq v (PT:VarVal v))
  (cond ((null v) "")
        ((= (type v) 'STR) v)
        (T (vl-princ-to-string v))))

;; Progresiva K+MMM.MM
(defun PT:Prog (st / km m)
  (setq st (/ (fix (+ (* st 100.0) 0.5)) 100.0))
  (setq km (fix (/ (+ st 1e-6) 1000.0)))
  (setq m  (- st (* km 1000.0)))
  (if (< m 0.0) (setq m 0.0))
  (strcat (itoa km) "+" (PT:Pad (rtos m 2 2) 6)))

;; "1,4,10-12" -> (1 4 10 11 12)
(defun PT:Lista (s / res a b par)
  (foreach tok (PT:Split s ",")
    (setq tok (PT:Trim tok))
    (if (vl-string-search "-" tok)
      (progn
        (setq par (PT:Split tok "-")
              a   (atoi (car par))
              b   (atoi (cadr par)))
        (while (<= a b) (setq res (cons a res) a (1+ a))))
      (if (/= tok "") (setq res (cons (atoi tok) res)))))
  res)

;;; ---------------- Lectura de la tabla ----------------
(defun PT:BuscarArchivo (/ dir lst)
  (setq dir (getvar "DWGPREFIX"))
  (setq lst (vl-remove-if
              '(lambda (x) (= (substr x 1 2) "~$"))
              (append (vl-directory-files dir "*.xls*" 1)
                      (vl-directory-files dir "*.csv" 1))))
  (if (= (length lst) 1)
    (strcat dir (car lst))
    (getfiled "Seleccione la tabla de tramos" dir "xlsx;xlsm;xls;csv" 0)))

(defun PT:LeerExcel (ruta / xl nuevo wb abierto sh arr filas)
  (setq xl (vlax-get-object "Excel.Application"))
  (if (null xl)
    (setq xl (vlax-create-object "Excel.Application") nuevo T))
  (if (null xl)
    (princ "\nNo se pudo iniciar Excel. Guarde la tabla como CSV y vuelva a intentar.")
    (progn
      ;; Si el libro ya esta abierto en Excel, se usa sin cerrarlo
      (vlax-for w (vlax-get-property xl 'Workbooks)
        (if (= (strcase (vlax-get-property w 'FullName)) (strcase ruta))
          (setq wb w abierto T)))
      (if (null wb)
        (setq wb (vl-catch-all-apply
                   'vlax-invoke-method
                   (list (vlax-get-property xl 'Workbooks) 'Open ruta 0 :vlax-true))))
      (if (or (null wb) (vl-catch-all-error-p wb))
        (princ "\nNo se pudo abrir el archivo Excel.")
        (progn
          (setq sh  (vlax-get-property (vlax-get-property wb 'Worksheets) 'Item 1)
                arr (PT:VarVal (vlax-get-property (vlax-get-property sh 'UsedRange) 'Value2)))
          (if (= (type arr) 'SAFEARRAY)
            (setq filas (mapcar '(lambda (f) (mapcar 'PT:VarVal f))
                                (vlax-safearray->list arr))))
          (if (not abierto) (vlax-invoke-method wb 'Close :vlax-false))))
      (if nuevo (vlax-invoke-method xl 'Quit))
      (vlax-release-object xl)))
  filas)

(defun PT:LeerCSV (ruta / f l filas)
  (if (setq f (open ruta "r"))
    (progn
      (while (setq l (read-line f))
        (setq filas (cons (mapcar 'PT:Trim
                                  (PT:Split l (if (vl-string-search ";" l) ";" ",")))
                          filas)))
      (close f)))
  (reverse filas))

;; filas -> ((tramo inicio final descripcion) ...)   (salta encabezados)
(defun PT:Tramos (filas / tr ini fin res)
  (foreach f filas
    (if (and (>= (length f) 3)
             (setq tr  (PT:Num (nth 0 f)))
             (setq ini (PT:Num (nth 1 f)))
             (setq fin (PT:Num (nth 2 f)))
             (> fin ini))
      (setq res (cons (list (fix (+ tr 0.5)) ini fin (PT:Txt (nth 3 f))) res))))
  (reverse res))

;;; ---------------- Geometria ----------------
(defun PT:Unit (v / l)
  (setq l (distance '(0.0 0.0 0.0) v))
  (mapcar '(lambda (x) (/ x l)) v))

;; p1 = extremo, p2 = punto interior, d = distancia hacia afuera
(defun PT:Extrap (p1 p2 d)
  (mapcar '(lambda (a b) (+ a (* b d))) p1 (PT:Unit (mapcar '- p1 p2))))

(defun PT:PtPoly (cur d len)
  (cond
    ((< d 0.0)
     (PT:Extrap (vlax-curve-getStartPoint cur)
                (vlax-curve-getPointAtDist cur (min len 1.0)) (- d)))
    ((> d len)
     (PT:Extrap (vlax-curve-getEndPoint cur)
                (vlax-curve-getPointAtDist cur (max 0.0 (- len 1.0))) (- d len)))
    (T (vlax-curve-getPointAtDist cur d))))

(defun PT:AliXY (al st / e n)
  (vlax-invoke-method al 'PointLocation st 0.0 'e 'n)
  (list e n 0.0))

(defun PT:PtAli (al st / s0 s1)
  (setq s0 (vlax-get-property al 'StartingStation)
        s1 (vlax-get-property al 'EndingStation))
  (cond
    ((< st s0) (PT:Extrap (PT:AliXY al s0) (PT:AliXY al (min s1 (+ s0 1.0))) (- s0 st)))
    ((> st s1) (PT:Extrap (PT:AliXY al s1) (PT:AliXY al (max s0 (- s1 1.0))) (- st s1)))
    (T (PT:AliXY al st))))

;; Punto en progresiva st, segun el eje seleccionado
(defun PT:PtSta (st)
  (if *PT:ESALI*
    (PT:PtAli *PT:OBJ* st)
    (PT:PtPoly *PT:OBJ* (- st *PT:PI0*) *PT:LEN*)))

;;; ---------------- Modo Verificar ----------------
(defun PT:Floor (x) (if (and (< x 0.0) (not (equal x (fix x) 1e-9))) (1- (fix x)) (fix x)))
(defun PT:Ceil  (x) (- (PT:Floor (- x))))
(defun PT:Round (x) (PT:Floor (+ x 0.5)))

;; Lista de puntos (x y) a lo largo de la curva de verificacion.
;; Polilineas: vertices + subdivision de tramos en arco. Otras: muestreo por distancia.
(defun PT:Muestras (ent / tipo ep i k p pm pb res len d)
  (setq tipo (cdr (assoc 0 (entget ent))))
  (if (member tipo '("LWPOLYLINE" "POLYLINE"))
    (progn
      (setq ep (vlax-curve-getEndParam ent) i 0)
      (while (< i ep)
        (setq p  (vlax-curve-getPointAtParam ent i)
              pb (vlax-curve-getPointAtParam ent (min ep (1+ i)))
              pm (vlax-curve-getPointAtParam ent (min ep (+ i 0.5)))
              res (cons p res))
        ;; Tramo en arco: subdividir
        (if (> (distance pm (mapcar '(lambda (a b) (/ (+ a b) 2.0)) p pb)) 1e-6)
          (progn
            (setq k 1)
            (while (< k 16)
              (setq res (cons (vlax-curve-getPointAtParam ent (+ i (/ k 16.0))) res)
                    k   (1+ k)))))
        (setq i (1+ i)))
      (setq res (cons (vlax-curve-getEndPoint ent) res)))
    (progn
      (setq len (vlax-curve-getDistAtParam ent (vlax-curve-getEndParam ent)) d 0.0)
      (while (< d len)
        (setq res (cons (vlax-curve-getPointAtDist ent d) res)
              d   (+ d *PT:MUESTREO*)))
      (setq res (cons (vlax-curve-getEndPoint ent) res))))
  (mapcar '(lambda (q) (list (car q) (cadr q))) (reverse res)))

;; Y de un segmento a-b en la abscisa x
(defun PT:YenX (a b x)
  (if (equal (car a) (car b) 1e-9)
    (cadr a)
    (+ (cadr a) (* (- x (car a)) (/ (- (cadr b) (cadr a)) (- (car b) (car a)))))))

;; Rango (rmin rmax) de la altura de la 2da polilinea respecto a la base
;; del recuadro (segmento pI-pF), dentro de las X del viewport. nil si no la cubre.
(defun PT:RangoRel (pI pF / x1 x2 a b lo hi rmin rmax ys)
  (setq x1 (min (car pI) (car pF))
        x2 (max (car pI) (car pF))
        a  (car *PT:MUESTRAS*))
  (foreach b (cdr *PT:MUESTRAS*)
    (setq lo (max (min (car a) (car b)) x1)
          hi (min (max (car a) (car b)) x2))
    (if (<= lo hi)
      (progn
        (setq ys (if (equal (car a) (car b) 1e-9)
                   (list (list lo (cadr a)) (list lo (cadr b)))
                   (list (list lo (PT:YenX a b lo)) (list hi (PT:YenX a b hi)))))
        (foreach q ys
          (setq q (- (cadr q) (PT:YenX pI pF (car q))))
          (if (or (null rmin) (< q rmin)) (setq rmin q))
          (if (or (null rmax) (> q rmax)) (setq rmax q)))))
    (setq a b))
  (if rmin (list rmin rmax)))

;; Pasos k (desfase = k * paso) para que el rango quede dentro del recuadro.
;; Devuelve (k cabe)
(defun PT:Pasos (rng / rmin rmax h s lo hi k cabe)
  (setq rmin (car rng) rmax (cadr rng) h *PT:REC_ALTO* s *PT:REC_PASO*)
  (if (= *PT:REC_DIR* "Arriba")
    (setq lo (PT:Ceil  (/ (- rmax h) s))
          hi (PT:Floor (/ rmin s)))
    (setq lo (PT:Ceil  (/ rmax s))
          hi (PT:Floor (/ (+ rmin h) s))))
  (if (<= lo hi)
    (setq cabe T
          k    (cond ((<= lo 0 hi) 0) ((> lo 0) lo) (T hi)))
    (setq cabe nil
          k    (PT:Round (/ (if (= *PT:REC_DIR* "Arriba")
                              (- (/ (+ rmin rmax) 2.0) (/ h 2.0))
                              (+ (/ (+ rmin rmax) 2.0) (/ h 2.0)))
                            s))))
  (if (> (abs k) *PT:REC_MAXPASOS*)
    (setq k (* (if (< k 0) -1 1) *PT:REC_MAXPASOS*) cabe nil))
  (list k cabe))

;; Ajuste "Margen": desfase continuo para dejar *PT:REC_MARGEN* de la altura
;; libre sobre el punto mas alto. Sin desfase si ya esta dentro y con margen.
;; Devuelve (dy cabe)
(defun PT:Margen (rng / rmin rmax h top bot lim dy)
  (setq rmin (car rng) rmax (cadr rng) h *PT:REC_ALTO*
        top  (if (= *PT:REC_DIR* "Arriba") h 0.0)
        bot  (- top h)
        lim  (- top (* *PT:REC_MARGEN* h)))
  (if (and (<= rmax (+ lim 1e-6)) (>= rmin (- bot 1e-6)))
    (setq dy 0.0)
    (setq dy (/ (PT:Ceil (* (- rmax lim) 100.0)) 100.0)))   ; redondeo a 0.01 hacia el lado seguro
  (list dy (>= (- rmin dy) (- bot 0.01))))

;;; ---------------- Puntos COGO ----------------
(defun PT:AddCogo (pts pt desc nom / p)
  (setq p (vlax-invoke-method pts 'Add (vlax-3d-point pt)))
  (vlax-put-property p 'RawDescription desc)
  (vl-catch-all-apply 'vlax-put-property (list p 'Name nom))
  (vl-catch-all-apply 'vlax-put-property (list p 'Layer *PT:CAPA*))
  p)

(defun PT:ParVP (pts trs n vp serie ini fin / desc pI pF rng res dy tag)
  (setq desc (strcat trs *PT:SEP* (PT:Pad (itoa n) *PT:DIGLAYOUT*)
                     *PT:SEP* vp *PT:SEP* serie)
        pI   (PT:PtSta ini)
        pF   (PT:PtSta fin))
  ;; Modo Verificar: mismo desfase vertical para INICIO y FINAL
  (if *PT:VERIF*
    (progn
      (setq tag (strcat "L" (PT:Pad (itoa n) *PT:DIGLAYOUT*) " VP" vp))
      (if (setq rng (PT:RangoRel pI pF))
        (progn
          (if (= *PT:REC_AJUSTE* "Margen")
            (setq res (PT:Margen rng)
                  dy  (car res))
            (setq res (PT:Pasos rng)
                  dy  (* (car res) *PT:REC_PASO*)))
          (if (not (equal dy 0.0 1e-6))
            (setq pI (list (car pI) (+ (cadr pI) dy) (caddr pI))
                  pF (list (car pF) (+ (cadr pF) dy) (caddr pF))
                  *PT:AJUSTES* (1+ *PT:AJUSTES*)))
          (if (or (not (equal dy 0.0 1e-6)) (not (cadr res)))
            (setq *PT:MSG* (cons (strcat "\n     " tag ": desfase Y "
                                         (if (>= dy 0) "+" "") (rtos dy 2 2)
                                         (if (= *PT:REC_AJUSTE* "Margen")
                                           ""
                                           (strcat " (" (itoa (car res)) " paso(s))"))
                                         (if (cadr res) "" "  AVISO: la polilinea no cabe en el recuadro"))
                                 *PT:MSG*))))
        (setq *PT:MSG* (cons (strcat "\n     " tag ": AVISO la polilinea de verificacion no cubre este viewport")
                             *PT:MSG*)))))
  (PT:AddCogo pts pI desc (strcat desc *PT:SEP* "I"))
  (PT:AddCogo pts pF desc (strcat desc *PT:SEP* "F")))

;; Genera los puntos de un tramo. Devuelve (laminas puntos)
(defun PT:Tramo (pts tr ini fin serie / trs s n np listo v1f v2i v2f)
  (setq trs (PT:Pad (itoa tr) *PT:DIGTRAMO*)
        s   (if (equal ini 0.0 *PT:TOL*) ini (max 0.0 (- ini *PT:SOLAPE*)))
        n   1
        np  0)
  (while (not listo)
    (setq v1f (+ s *PT:ANCHO1*))
    (PT:ParVP pts trs n "1" serie s v1f)
    (setq np (+ np 2))
    (if (>= (+ v1f *PT:TOL*) fin)
      (setq listo T)
      (progn
        (setq v2i (- v1f *PT:SOLAPE*)
              v2f (+ v2i *PT:ANCHO2*))
        (PT:ParVP pts trs n "2" serie v2i v2f)
        (setq np (+ np 2))
        (if (>= (+ v2f *PT:TOL*) fin)
          (setq listo T)
          (setq s (- v2f *PT:SOLAPE*)
                n (1+ n))))))
  (list n np))

;;; ---------------- Comando principal ----------------
(defun c:PCT (/ *error* doc civ pts ruta filas tramos ss ent sel serie
                oldDz res totL totP cnt modo ss2)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (if oldDz (setvar "DIMZIN" oldDz))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  ;; Civil 3D
  (setq civ (PT:CivilApp))
  (if (null civ)
    (progn (princ "\nNo se pudo conectar con Civil 3D.") (exit)))
  (setq pts (vlax-get-property (vlax-get-property civ 'ActiveDocument) 'Points))

  ;; Tabla de tramos
  (setq ruta (PT:BuscarArchivo))
  (if (null ruta) (progn (princ "\nNo se eligio archivo.") (exit)))
  (princ (strcat "\nLeyendo: " ruta))
  (setq filas  (if (wcmatch (strcase ruta) "*.CSV") (PT:LeerCSV ruta) (PT:LeerExcel ruta))
        tramos (PT:Tramos filas))
  (if (null tramos) (progn (princ "\nNo se encontraron tramos en la tabla.") (exit)))
  (princ (strcat "\n" (itoa (length tramos)) " tramos encontrados."))

  ;; Eje: alineamiento o linea/polilinea
  (princ "\nSeleccione el alineamiento o la linea/polilinea del eje: ")
  (setq ss (ssget "_:S:E" '((0 . "AECC_ALIGNMENT,LINE,LWPOLYLINE,POLYLINE,ARC,SPLINE"))))
  (if (null ss) (progn (princ "\nNada seleccionado.") (exit)))
  (setq ent        (ssname ss 0)
        *PT:ESALI* (= (cdr (assoc 0 (entget ent))) "AECC_ALIGNMENT"))
  (if *PT:ESALI*
    (setq *PT:OBJ* (vlax-ename->vla-object ent))
    (progn
      (setq *PT:OBJ* ent
            *PT:LEN* (vlax-curve-getDistAtParam ent (vlax-curve-getEndParam ent))
            *PT:PI0* (getreal "\nProgresiva en el inicio de la polilinea <0.00>: "))
      (if (null *PT:PI0*) (setq *PT:PI0* 0.0))))

  ;; Modo (entrada dinamica)
  (setq *PT:VERIF* nil *PT:MUESTRAS* nil *PT:AJUSTES* 0)
  (initget "Normal Verificar")
  (setq modo (getkword "\nModo [Normal/Verificar] <Normal>: "))
  (if (= modo "Verificar")
    (progn
      (princ "\nSeleccione la polilinea de verificacion (paralela al eje): ")
      (setq ss2 (ssget "_:S:E" '((0 . "LWPOLYLINE,POLYLINE,LINE,SPLINE"))))
      (if (null ss2) (progn (princ "\nNada seleccionado.") (exit)))
      (setq *PT:VERIF*    (ssname ss2 0)
            *PT:MUESTRAS* (PT:Muestras *PT:VERIF*))
      (initget "Arriba aBajo")
      (setq *PT:REC_DIR* (getkword (strcat "\nRecuadro de " (rtos *PT:REC_ALTO* 2 2)
                                           " hacia [Arriba/aBajo] <Arriba>: ")))
      (setq *PT:REC_DIR* (if (= *PT:REC_DIR* "aBajo") "Abajo" "Arriba"))
      (initget "Pasos Margen")
      (princ (strcat "\n  Pasos  = desplazar en pasos de " (rtos *PT:REC_PASO* 2 2)
                     "\n  Margen = dejar " (rtos (* 100 *PT:REC_MARGEN*) 2 0)
                     "% del recuadro libre sobre el punto mas alto"))
      (setq *PT:REC_AJUSTE* (getkword "\nAjuste [Pasos/Margen] <Pasos>: "))
      (if (null *PT:REC_AJUSTE*) (setq *PT:REC_AJUSTE* "Pasos"))
      (princ (strcat "\nVerificacion: recuadro " (rtos *PT:REC_ALTO* 2 2) " hacia "
                     *PT:REC_DIR* ", ajuste "
                     (if (= *PT:REC_AJUSTE* "Margen")
                       (strcat "margen " (rtos (* 100 *PT:REC_MARGEN*) 2 0) "% superior")
                       (strcat "pasos de " (rtos *PT:REC_PASO* 2 2)))
                     " (" (itoa (length *PT:MUESTRAS*)) " puntos de muestreo)."))))

  ;; Tramos a procesar
  (setq sel (getstring "\nTramos a procesar (ej. 1,4,10-12) <Todos>: "))
  (if (/= (PT:Trim sel) "")
    (progn
      (setq sel (PT:Lista sel))
      (setq tramos (vl-remove-if-not '(lambda (t1) (member (car t1) sel)) tramos))))
  (if (null tramos) (progn (princ "\nNingun tramo coincide.") (exit)))

  ;; Serie
  (setq serie (strcase (PT:Trim (getstring "\nSerie <A>: "))))
  (if (= serie "") (setq serie "A"))

  (setq oldDz (getvar "DIMZIN"))
  (setvar "DIMZIN" 0)
  (vla-StartUndoMark doc)
  (if (not (tblsearch "LAYER" *PT:CAPA*))
    (vla-Add (vla-get-Layers doc) *PT:CAPA*))

  (setq totL 0 totP 0 cnt 0)
  (foreach t1 tramos
    (setq *PT:MSG* nil)
    (setq res  (PT:Tramo pts (nth 0 t1) (nth 1 t1) (nth 2 t1) serie)
          totL (+ totL (car res))
          totP (+ totP (cadr res))
          cnt  (1+ cnt))
    (princ (strcat "\nTramo " (PT:Pad (itoa (nth 0 t1)) *PT:DIGTRAMO*)
                   "  " (nth 3 t1)
                   "  [" (PT:Prog (nth 1 t1)) " - " (PT:Prog (nth 2 t1)) "]  -> "
                   (itoa (car res)) " lamina(s)"))
    (foreach m (reverse *PT:MSG*) (princ m)))

  (vla-EndUndoMark doc)
  (setvar "DIMZIN" oldDz)
  (princ (strcat "\n\nListo: " (itoa cnt) " tramo(s), " (itoa totL) " lamina(s), "
                 (itoa totP) " puntos COGO en la capa " *PT:CAPA* "."
                 (if *PT:VERIF*
                   (strcat "\nModo Verificar: " (itoa *PT:AJUSTES*) " viewport(s) con desfase vertical.")
                   "")))
  (princ))

(princ "\nPuntosTramos cargado. Comando: PCT")
(princ)
