;;; =====================================================================
;;; MetradoPerfilado.lsp  -  Comando: MPF  (otros: MPFLOTE, MPFCAMBIA, MPFCONTROL, MPFBORRA, MPFMEJ, MPFMEJBORRA, MPFAYUDA)
;;; ---------------------------------------------------------------------
;;; @herramienta MetradoPerfilado
;;; @version     1.4 2026-12-29
;;; @prefijo     MPF
;;; @comandos    MPF, MPFLOTE, MPFCAMBIA, MPFCONTROL, MPFBORRA, MPFMEJ, MPFMEJBORRA, MPFAYUDA
;;; @requiere    (nada)
;;; @datos-dwg   XDATA "MPF" y "MCM" en los objetos creados; lee las marcas del diccionario VMT_REVISION
;;; @probado     ver README.md
;;; ---------------------------------------------------------------------
;;; Dibuja el metrado de la partida 210.A (perfilado y compactado en zona
;;; de corte) en secciones transversales, desde un archivo de datos:
;;;   - los trazos de subrasante en corte, en la capa 02-PERF
;;;   - un recuadro por seccion con su estado: CONFORME, REVISAR, ERROR o NO APLICA
;;;   - la longitud, el motivo y las notas debajo del recuadro
;;;   - con MPFMEJ, el corte entre la subrasante y el fondo del mejoramiento,
;;;     sombreado y con su area
;;; No modifica ni borra objetos que no haya creado la rutina.
;;; Si el usuario marco una seccion (paleta VMTSEC), se dibuja con su estado.
;;;
;;; Uso: APPLOAD -> MetradoPerfilado.lsp -> MPF (dibujo abierto)
;;;      o MPFLOTE (carpeta completa, sobre copias *_MTR.dwg)
;;; =====================================================================
(vl-load-com)
(setq *MPF:VERSION* "1.4 2026-12-29")
;;; ---------------- CONFIGURACION ----------------
(setq *MPF:CAPA* "02-PERF")            ; trazos de la partida 210.A
(setq *MPF:CAPA-MARCO* "LOTE_MARCOS")  ; marcos de seccion del dibujo
(setq *MPF:CAPA-TITULO* "O-SECC-TXT-VISTA-TIT") ; titulo de seccion, si el dibujo no tiene marcos
(setq *MPF:MARGEN* 0.60)               ; separacion entre el marco y el recuadro
(setq *MPF:ALTO-ROTULO* 0.50)          ; altura del rotulo del recuadro
(setq *MPF:ALTO* 0.40)                 ; altura del motivo y de la nota
(setq *MPF:AIRE* 0.25)                 ; separacion entre textos
(setq *MPF:TOL* 0.002)                 ; tolerancia de posicion del marco
(setq *MPF:TOL-L* 0.01)                ; tolerancia de longitud en MPFCONTROL
(setq *MPF:CAPAS*                      ; nombre, color, grosor
  '(("02-PERF" 6 40) ("95-EMET-CONF" 3 50) ("95-EMET-REV" 30 50)
    ("95-EMET-ERR" 1 50) ("95-EMET-NA" 8 50) ("95-OBS-ABIERTA" 1 18) ("90-ETQ" 7 13)))
(setq *MPF:ESTADOS* '(("CONFORME" . "95-EMET-CONF") ("REVISAR" . "95-EMET-REV") ("ERROR" . "95-EMET-ERR") ("NO APLICA" . "95-EMET-NA")))
;;; Corte por mejoramiento bajo la subrasante (MPFMEJ)
(setq *MPF:MEJ-APP* "MCM")             ; XDATA propia: MPFCAMBIA y MPFBORRA no tocan estos objetos
(setq *MPF:MEJ-CAPA* "02-EXC-MEJ")     ; sombreado que se mide
(setq *MPF:MEJ-CAPA-TXT* "90-ETQ-EXC-MEJ") ; flecha y texto
(setq *MPF:MEJ-COLOR* 30)              ; color de la capa del sombreado
(setq *MPF:MEJ-PATRON* "ANSI31")       ; patron del sombreado
(setq *MPF:MEJ-ESCALA* 0.08)           ; escala del patron
(setq *MPF:MEJ-ALTO* 0.40)             ; altura del texto
(setq *MPF:MEJ-ANCHO* 8.0)             ; ancho del texto
(setq *MPF:MEJ-FLECHA* 0.30)           ; largo de la punta de la flecha
(setq *MPF:MEJ-TEXTO* "Corte por mejoramiento")
(setq *MPF:MEJ-TOL-A* 0.02)            ; tolerancia de area al volver a medir (m2)
;;; ---------------- UTILIDADES ----------------
(defun MPF:partir (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r) s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))
(defun MPF:nums (s) (mapcar 'atof (MPF:partir s ",")))
(defun MPF:2dec (v / z r)
  ;; siempre con dos decimales: rtos quita los ceros finales segun DIMZIN
  (setq z (getvar "DIMZIN")) (setvar "DIMZIN" 0)
  (setq r (rtos v 2 2)) (setvar "DIMZIN" z)
  r)
(defun MPF:doc () (vla-get-ActiveDocument (vlax-get-acad-object)))
(defun MPF:arr (l) (vlax-make-variant (vlax-safearray-fill (vlax-make-safearray vlax-vbDouble (cons 0 (1- (length l)))) l)))
(defun MPF:leer (f / h l r c)
  ;; ((prog estado handle (x0 y0 x1 y1) long (trazo ...) motivo nota long-anterior atender) ...)
  (if (setq h (open f "r"))
    (progn
      (while (setq l (read-line h))
        (setq c (MPF:partir l ";"))
        (if (and (= (car c) "S") (>= (length c) 9))
          (setq r (cons (list (nth 1 c) (nth 2 c) (nth 3 c) (MPF:nums (nth 4 c)) (atof (nth 5 c))
                              (if (= (nth 6 c) "") nil
                                (mapcar '(lambda (tr) (apply 'append (mapcar 'MPF:nums (MPF:partir tr " ")))) (MPF:partir (nth 6 c) "|")))
                              (nth 7 c) (nth 8 c) (if (and (nth 9 c) (/= (nth 9 c) "")) (atof (nth 9 c))) (nth 10 c)) r))))
      (close h)))
  (reverse r))
(defun MPF:capas (doc / ls o)
  (setq ls (vla-get-Layers doc))
  (foreach c *MPF:CAPAS*
    (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-Item (list ls (car c))))
      (progn
        (setq o (vla-Add ls (car c)))
        (vla-put-Color o (cadr c))
        (vla-put-LineWeight o (caddr c))
        (vla-put-Plottable o :vlax-false))))
  (vl-catch-all-apply 'vla-Add (list (vla-get-RegisteredApplications doc) "MPF")))
(defun MPF:marca (o prog tag / ty va)
  (setq ty (vlax-make-safearray vlax-vbInteger '(0 . 2)) va (vlax-make-safearray vlax-vbVariant '(0 . 2)))
  (vlax-safearray-fill ty '(1001 1000 1000))
  (vlax-safearray-fill va (list "MPF" prog tag))
  (vla-SetXData o ty va) o)
(defun MPF:xd (o / ty va)
  (vla-GetXData o "MPF" 'ty 'va)
  (if va (mapcar 'vlax-variant-value (vlax-safearray->list va))))
(defun MPF:mios (doc / r)
  (vlax-for o (vla-get-ModelSpace doc)
    (if (and (or (= (vla-get-Layer o) *MPF:CAPA*) (wcmatch (vla-get-Layer o) "95-EMET-*,95-OBS-ABIERTA,90-ETQ")) (MPF:xd o))
      (setq r (cons o r))))
  r)
(defun MPF:marco-igual (doc s / o c x y b)
  ;; la seccion existe y esta donde dicen los datos: por su marco o, si el dibujo no los tiene, por su titulo
  (setq o (vl-catch-all-apply 'vla-HandleToObject (list doc (nth 2 s))) b (nth 3 s))
  (cond
    ((vl-catch-all-error-p o) nil)
    ((and (= (vla-get-ObjectName o) "AcDbText") (= (strcase (vla-get-Layer o)) (strcase *MPF:CAPA-TITULO*)))
      ;; el texto es la progresiva y se inserta entre xmin y xmax, a menos de 1 m de ymax
      (setq c (vlax-safearray->list (vlax-variant-value (vla-get-InsertionPoint o))))
      (and (= (vl-string-trim " " (vla-get-TextString o)) (car s))
           (<= (nth 0 b) (car c) (nth 2 b)) (< (abs (- (cadr c) (nth 3 b))) 1.0)))
    ((and (= (vla-get-ObjectName o) "AcDbPolyline") (= (vla-get-Layer o) *MPF:CAPA-MARCO*))
      (setq c (vlax-safearray->list (vlax-variant-value (vla-get-Coordinates o))))
      (while c (setq x (cons (car c) x) y (cons (cadr c) y) c (cddr c)))
      (vl-every '(lambda (a z) (<= (abs (- a z)) *MPF:TOL*))
                (list (apply 'min x) (apply 'min y) (apply 'max x) (apply 'max y)) b))))
(defun MPF:texto (ms x y txt ancho alto capa prog tag / o a b)
  ;; devuelve la y donde puede empezar el texto siguiente
  (setq o (vla-AddMText ms (vlax-3d-point (list x y 0.0)) ancho txt))
  (vla-put-Layer o capa) (vla-put-Height o alto) (vla-put-LineWeight o 13)
  (MPF:marca o prog tag)
  (vla-GetBoundingBox o 'a 'b)
  (- (cadr (vlax-safearray->list a)) *MPF:AIRE*))
(defun MPF:seccion (ms s / b g o capa n x y w)
  (setq b (nth 3 s) g *MPF:MARGEN* capa (cdr (assoc (cadr s) *MPF:ESTADOS*)) n 0)
  (foreach tr (nth 5 s)
    (setq o (vla-AddLightWeightPolyline ms (MPF:arr tr)) n (1+ n))
    (vla-put-Layer o *MPF:CAPA*) (MPF:marca o (car s) "TRAZO"))
  (setq o (vla-AddLightWeightPolyline ms
            (MPF:arr (list (- (nth 0 b) g) (- (nth 1 b) g) (+ (nth 2 b) g) (- (nth 1 b) g)
                           (+ (nth 2 b) g) (+ (nth 3 b) g) (- (nth 0 b) g) (+ (nth 3 b) g)))))
  (vla-put-Closed o :vlax-true) (vla-put-Layer o capa) (vla-put-ConstantWidth o 0.15)
  (MPF:marca o (car s) "ESTADO")
  (setq x (- (nth 0 b) g) w (- (nth 2 b) (nth 0 b)) n (+ n 2)
        y (MPF:texto ms x (- (nth 1 b) g 0.3) (strcat (car s) "   " (cadr s) "   210.A  L=" (MPF:2dec (nth 4 s)) " m") w *MPF:ALTO-ROTULO* capa (car s) "ROTULO"))
  (if (/= (nth 6 s) "") (setq y (MPF:texto ms x y (nth 6 s) w *MPF:ALTO* "95-OBS-ABIERTA" (car s) "MOTIVO") n (1+ n)))
  (if (/= (nth 7 s) "") (setq y (MPF:texto ms x y (nth 7 s) w *MPF:ALTO* "90-ETQ" (car s) "NOTA") n (1+ n)))
  n)
;;; ---------------- MARCAS DEL USUARIO (paleta VMTSEC de VinculosMetrado) ----------------
(defun MPF:marcas (doc / d ty va i r l)
  ;; diccionario VMT_REVISION del dibujo: ((seccion estado-del-usuario pendiente xrecord) ...)
  (setq d (vl-catch-all-apply 'vla-Item (list (vla-get-Dictionaries doc) "VMT_REVISION")))
  (if (not (vl-catch-all-error-p d))
    (vlax-for x d
      (setq ty nil va nil)
      (vl-catch-all-apply 'vla-GetXRecordData (list x 'ty 'va))
      (if (and ty va)
        (progn
          (setq l (mapcar '(lambda (a b) (cons a (vlax-variant-value b))) (vlax-safearray->list ty) (vlax-safearray->list va)))
          (if (= (cdr (assoc 1 l)) "MPF")
            (setq r (cons (list (cdr (assoc 2 l)) (cond ((cdr (assoc 3 l))) ("")) (/= (cond ((cdr (assoc 70 l))) (0)) 0) x) r)))))))
  r)
(defun MPF:calculado (x est / ty va i)
  ;; anota en la marca el estado que dan los controles, sin tocar el que decidio el usuario
  (vla-GetXRecordData x 'ty 'va)
  (setq i (vl-position 4 (vlax-safearray->list ty)))
  (if i (progn (vlax-safearray-put-element va i (vlax-make-variant est vlax-vbString)) (vla-SetXRecordData x ty va))))
(defun MPF:con-marca (s ms / m)
  ;; el estado del usuario manda; el calculado queda anotado en su marca
  (if (and (setq m (assoc (car s) ms)) (/= (cadr m) ""))
    (progn (MPF:calculado (cadddr m) (cadr s)) (cons (car s) (cons (cadr m) (cddr s))))
    s))
(defun MPF:retocadas (doc / x r e t1)
  ;; secciones cuyo recuadro se cambio a mano: su capa no dice lo mismo que el rotulo
  (foreach o (MPF:mios doc)
    (setq x (MPF:xd o))
    (cond
      ((= (caddr x) "ESTADO") (setq e (cons (cons (cadr x) (strcase (vla-get-Layer o))) e)))
      ((= (caddr x) "ROTULO") (setq t1 (cons (cons (cadr x) (vla-get-TextString o)) t1)))))
  (foreach a e
    (if (and (setq x (car (vl-remove-if-not '(lambda (z) (= (cdr z) (cdr a))) *MPF:ESTADOS*))) (assoc (car a) t1))
      (if (not (vl-string-search (strcat " " (car x) " ") (cdr (assoc (car a) t1)))) (setq r (cons (car a) r)))
      (setq r (cons (car a) r))))
  r)
(defun MPF:dibujar (doc dat / ms n mal marcas)
  ;; devuelve (objetos (progresivas omitidas))
  (setq ms (vla-get-ModelSpace doc) n 0 marcas (MPF:marcas doc))
  (MPF:capas doc)
  (foreach s dat
    (if (MPF:marco-igual doc s) (setq n (+ n (MPF:seccion ms (MPF:con-marca s marcas)))) (setq mal (cons (car s) mal))))
  (list n (reverse mal)))
(defun MPF:medir (doc / r a x)
  ;; ((progresiva . suma de trazos) ...)
  (foreach o (MPF:mios doc)
    (setq x (MPF:xd o))
    (if (not (assoc (cadr x) r)) (setq r (cons (cons (cadr x) 0.0) r)))
    (if (= (caddr x) "TRAZO")
      (setq a (assoc (cadr x) r) r (subst (cons (car a) (+ (cdr a) (vla-get-Length o))) a r))))
  r)
(defun MPF:difieren (dat med / a r)
  (foreach s dat
    (setq a (assoc (car s) med))
    (if (or (null a) (> (abs (- (cdr a) (nth 4 s))) *MPF:TOL-L*)) (setq r (cons (list (car s) (nth 4 s) (cdr a)) r))))
  (reverse r))
(defun MPF:conteo (dat)
  (apply 'strcat (mapcar '(lambda (e) (strcat " " (car e) ": " (itoa (length (vl-remove-if-not '(lambda (s) (= (cadr s) (car e))) dat))) ".")) *MPF:ESTADOS*)))
(defun MPF:confirmar (msg) (initget "Si No") (/= (getkword (strcat msg " [Si/No] <Si>: ")) "No"))
(defun MPF:con-undo (mpf-f / *error* mpf-d mpf-r)
  (setq mpf-d (MPF:doc))
  (defun *error* (m)
    (vla-EndUndoMark mpf-d)
    (if (not (wcmatch (strcase m) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*")) (princ (strcat "\nError: " m)))
    (princ))
  (vla-StartUndoMark mpf-d) (setq mpf-r (eval mpf-f)) (vla-EndUndoMark mpf-d) mpf-r)
;;; ---------------- LOTE: copias sin abrirlas en pantalla ----------------
(defun MPF:copia (dwg dir dat / dbx r out med)
  ;; lee dwg y guarda el resultado en dir\*_MTR.dwg. El original solo se lee.
  ;; No se copia primero: un programa de sincronizacion puede bloquear la copia recien creada
  (setq out (strcat dir "\\" (vl-filename-base dwg) "_MTR.dwg"))
  (cond
    ((findfile out) "ya existe la copia _MTR, no se toca")
    (T
      (setq dbx (vla-GetInterfaceObject (vlax-get-acad-object) (strcat "ObjectDBX.AxDbDocument." (substr (getvar "ACADVER") 1 2)))
            r (vl-catch-all-apply
                '(lambda ()
                   (vla-Open dbx dwg)
                   (setq r (MPF:dibujar dbx dat) med (MPF:difieren dat (MPF:medir dbx)))
                   (vla-SaveAs dbx out)
                   (strcat (itoa (car r)) " objetos, " (itoa (length (cadr r))) " secciones omitidas, "
                           (itoa (length med)) " longitudes distintas"))))
      (vlax-release-object dbx) (gc)
      (if (vl-catch-all-error-p r)
        (progn (if (findfile out) (vl-file-delete out)) (strcat "ERROR, sin copia: " (vl-catch-all-error-message r)))
        r))))
;;; ---------------- CAMBIOS: reemplaza solo las secciones que trae el archivo ----------------
(defun MPF:cambiar (doc dat / l med a mano faltan bien r marcas pend ret)
  ;; el campo 10 de los datos es la longitud anterior: si el dibujo mide otra cosa, la seccion
  ;; se edito a mano y no se toca. Tampoco si el usuario la marco y sigue pendiente, salvo que
  ;; el campo 11 sea ATENDER. Devuelve (objetos (sin marco) (editadas a mano) (con marca pendiente))
  (setq l (MPF:mios doc) med (MPF:medir doc) marcas (MPF:marcas doc) ret (MPF:retocadas doc))
  (foreach s dat
    (setq a (cdr (assoc (car s) med)))
    (cond
      ((not (MPF:marco-igual doc s)) (setq faltan (cons (car s) faltan)))
      ((and a (nth 8 s) (> (abs (- a (nth 8 s))) *MPF:TOL-L*)) (setq mano (cons (car s) mano)))
      ((member (car s) ret) (setq mano (cons (car s) mano)))
      ((and (caddr (assoc (car s) marcas)) (/= (nth 9 s) "ATENDER")) (setq pend (cons (car s) pend)))
      (T (setq bien (cons s bien)))))
  (foreach o l (if (assoc (cadr (MPF:xd o)) bien) (vla-Delete o)))
  (setq r (MPF:dibujar doc (reverse bien)))
  (list (car r) (reverse faltan) (reverse mano) (reverse pend)))
(defun MPF:cambia-lote (dwg dat / dbx r tmp med ok)
  ;; aplica los cambios en un _MTR.dwg que no esta abierto. Guarda aparte y solo entonces reemplaza
  (setq tmp (strcat (vl-filename-directory dwg) "\\" (vl-filename-base dwg) "_nuevo.dwg"))
  (cond
    ((not (findfile dwg)) "no se encontro el dibujo")
    ((findfile (strcat (substr dwg 1 (- (strlen dwg) 3)) "dwl")) "el dibujo esta abierto: use MPFCAMBIA")
    ((findfile tmp) "hay un _nuevo.dwg de un intento anterior: reviselo primero")
    (T
      (setq dbx (vla-GetInterfaceObject (vlax-get-acad-object) (strcat "ObjectDBX.AxDbDocument." (substr (getvar "ACADVER") 1 2)))
            r (vl-catch-all-apply
                '(lambda ()
                   (vla-Open dbx dwg)
                   (setq r (MPF:cambiar dbx dat) med (length (MPF:difieren dat (MPF:medir dbx))))
                   (vla-SaveAs dbx tmp) (setq ok T) r)))
      (vlax-release-object dbx) (gc)
      (cond
        ((not ok) (if (findfile tmp) (vl-file-delete tmp))
          (strcat "ERROR, sin cambios: " (if (vl-catch-all-error-p r) (vl-catch-all-error-message r) "")))
        ((not (vl-file-delete dwg)) (strcat "no se pudo reemplazar; el resultado quedo en " tmp))
        ((not (vl-file-rename tmp dwg)) (strcat "no se pudo renombrar " tmp))
        (T (strcat (itoa (length dat)) " secciones, " (itoa (car r)) " objetos, " (itoa (length (cadr r))) " sin marco, "
                   (itoa (length (caddr r))) " editadas a mano sin tocar, " (itoa (length (cadddr r))) " con marca pendiente sin tocar, " (itoa med) " longitudes distintas"))))))
;;; ---------------- CORTE POR MEJORAMIENTO: sombreado, flecha y texto con el area ----------------
(defun MPF:mej-leer (f / h l r c)
  (if (setq h (open f "r"))
    (progn
      (while (setq l (read-line h))
        (setq c (MPF:partir l ";"))
        (if (and (= (car c) "M") (>= (length c) 9))
          (setq r (cons (list (nth 1 c) (nth 2 c) (nth 2 c) (MPF:nums (nth 3 c)) (atof (nth 4 c))
                              (mapcar '(lambda (p) (apply 'append (mapcar 'MPF:nums (MPF:partir p " ")))) (MPF:partir (nth 5 c) "|"))
                              (MPF:nums (nth 6 c)) (MPF:nums (nth 7 c)) (nth 8 c)) r))))
      (close h)))
  (reverse r))
(defun MPF:mej-capas (doc / ls o)
  (setq ls (vla-get-Layers doc))
  (foreach c (list (list *MPF:MEJ-CAPA* *MPF:MEJ-COLOR* 18) (list *MPF:MEJ-CAPA-TXT* 7 13))
    (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-Item (list ls (car c))))
      (progn (setq o (vla-Add ls (car c))) (vla-put-Color o (cadr c)) (vla-put-LineWeight o (caddr c)) (vla-put-Plottable o :vlax-false))))
  (vl-catch-all-apply 'vla-Add (list (vla-get-RegisteredApplications doc) *MPF:MEJ-APP*)))
(defun MPF:mej-marca (o prog tag / ty va)
  (setq ty (vlax-make-safearray vlax-vbInteger '(0 . 2)) va (vlax-make-safearray vlax-vbVariant '(0 . 2)))
  (vlax-safearray-fill ty '(1001 1000 1000)) (vlax-safearray-fill va (list *MPF:MEJ-APP* prog tag))
  (vla-SetXData o ty va) o)
(defun MPF:mej-xd (o / ty va)
  (vla-GetXData o *MPF:MEJ-APP* 'ty 'va)
  (if va (mapcar 'vlax-variant-value (vlax-safearray->list va))))
(defun MPF:mej-mios (doc / r)
  (vlax-for o (vla-get-ModelSpace doc)
    (if (and (member (vla-get-Layer o) (list *MPF:MEJ-CAPA* *MPF:MEJ-CAPA-TXT*)) (MPF:mej-xd o)) (setq r (cons o r))))
  r)
(defun MPF:mej-seccion (ms s / h p q o c d a l u)
  (setq h (vla-AddHatch ms acHatchPatternTypePreDefined *MPF:MEJ-PATRON* :vlax-false))
  (foreach q (nth 5 s)
    (setq p (vla-AddLightWeightPolyline ms (MPF:arr q))) (vla-put-Closed p :vlax-true)
    (vla-AppendOuterLoop h (vlax-make-variant (vlax-safearray-fill (vlax-make-safearray vlax-vbObject '(0 . 0)) (list p))))
    (vla-Delete p))
  (vla-put-PatternScale h *MPF:MEJ-ESCALA*) (vla-Evaluate h)
  (vla-put-Layer h *MPF:MEJ-CAPA*) (MPF:mej-marca h (car s) "AREA")
  (setq p (nth 6 s) c (nth 7 s) d (= (nth 8 s) "D") a (list (+ (car c) (if d -0.10 0.10)) (- (cadr c) (/ *MPF:MEJ-ALTO* 2.0)))
        l (distance p a) u (list (+ (car p) (* (/ *MPF:MEJ-FLECHA* l) (- (car a) (car p)))) (+ (cadr p) (* (/ *MPF:MEJ-FLECHA* l) (- (cadr a) (cadr p))))))
  (setq o (vla-AddLightWeightPolyline ms (MPF:arr (append p u a))))
  (vla-SetWidth o 0 0.0 (* 0.4 *MPF:MEJ-FLECHA*)) (vla-put-Layer o *MPF:MEJ-CAPA-TXT*) (MPF:mej-marca o (car s) "FLECHA")
  (setq o (vla-AddMText ms (vlax-3d-point (list (car c) (cadr c) 0.0)) *MPF:MEJ-ANCHO* (strcat *MPF:MEJ-TEXTO* "\\PA=" (MPF:2dec (nth 4 s)) " m\\U+00B2")))
  (vla-put-Height o *MPF:MEJ-ALTO*) (vla-put-Layer o *MPF:MEJ-CAPA-TXT*)
  (if (not d) (progn (vla-put-AttachmentPoint o 3) (vla-put-InsertionPoint o (vlax-3d-point (list (car c) (cadr c) 0.0)))))
  (MPF:mej-marca o (car s) "TEXTO")
  3)
(defun MPF:mej-dibujar (doc dat / ms n mal)
  (setq ms (vla-get-ModelSpace doc) n 0) (MPF:mej-capas doc)
  (foreach s dat (if (MPF:marco-igual doc s) (setq n (+ n (MPF:mej-seccion ms s))) (setq mal (cons (car s) mal))))
  (list n (reverse mal)))
(defun MPF:mej-medir (doc / r x)
  (foreach o (MPF:mej-mios doc) (if (= (caddr (setq x (MPF:mej-xd o))) "AREA") (setq r (cons (cons (cadr x) (vla-get-Area o)) r)))) r)
(defun MPF:mej-difieren (dat med / a r)
  (foreach s dat (setq a (assoc (car s) med)) (if (or (null a) (> (abs (- (cdr a) (nth 4 s))) *MPF:MEJ-TOL-A*)) (setq r (cons (list (car s) (nth 4 s) (cdr a)) r)))) (reverse r))
;;; ---------------- COMANDOS ----------------
(defun c:MPF (/ f dat r)
  (if (and (setq f (getfiled "Datos de perfilado" "" "txt" 0)) (setq dat (MPF:leer f)))
    (if (MPF:mios (MPF:doc)) (princ "\nYa hay objetos MPF. Use MPFBORRA antes de volver a dibujar.")
      (progn
        (princ (strcat "\nSecciones: " (itoa (length dat)) "." (MPF:conteo dat)))
        (if (MPF:confirmar "\nDibujar?")
          (progn
            (setq r (MPF:con-undo '(MPF:dibujar (MPF:doc) dat)))
            (princ (strcat "\n" (itoa (car r)) " objetos creados. Secciones omitidas porque el marco cambio: " (itoa (length (cadr r))) "."))
            (foreach x (cadr r) (princ (strcat " " x))))))))
  (princ))
(defun c:MPFLOTE (/ f dir l dwg)
  (princ "\nLos datos <dibujo>_PERF.txt van en la carpeta de los DWG o en una subcarpeta. Ahi se guardan las copias.")
  (if (setq f (getfiled "Elija uno de los archivos _PERF.txt" "" "txt" 0))
    (progn
      (setq dir (vl-filename-directory f) l (vl-directory-files dir "*_PERF.txt" 1))
      (princ (strcat "\nPlan: " (itoa (length l)) " dibujos. Se crea una copia _MTR.dwg de cada uno; los originales no cambian."))
      (if (MPF:confirmar "\nContinuar?")
        (foreach x l
          (setq dwg (strcat "\\" (substr x 1 (- (strlen x) 9)) ".dwg")
                dwg (cond ((findfile (strcat dir dwg))) ((findfile (strcat (vl-filename-directory dir) dwg)))))
          (princ (strcat "\n" x ": " (if dwg (MPF:copia dwg dir (MPF:leer (strcat dir "\\" x))) "no se encontro su DWG")))))))
  (princ))
(defun c:MPFCAMBIA (/ f dat r)
  (if (and (setq f (getfiled "Cambios de perfilado" "" "txt" 0)) (setq dat (MPF:leer f)))
    (if (MPF:confirmar (strcat "\nReemplazar " (itoa (length dat)) " secciones?" ))
      (progn
        (setq r (MPF:con-undo '(MPF:cambiar (MPF:doc) dat)))
        (princ (strcat "\n" (itoa (car r)) " objetos creados. Sin marco: " (itoa (length (cadr r))) ". Editadas a mano, sin tocar: " (itoa (length (caddr r))) ". Con marca pendiente, sin tocar: " (itoa (length (cadddr r))) "."))
        (foreach x (append (cadr r) (caddr r) (cadddr r)) (princ (strcat " " x))))))
  (princ))
(defun c:MPFCONTROL (/ f dat r)
  (if (and (setq f (getfiled "Datos de perfilado" "" "txt" 0)) (setq dat (MPF:leer f)))
    (progn
      (setq r (MPF:difieren dat (MPF:medir (MPF:doc))))
      (princ (strcat "\nSecciones con longitud distinta a los datos: " (itoa (length r)) " de " (itoa (length dat)) "."))
      (foreach x r (princ (strcat "\n  " (car x) "  datos " (rtos (cadr x) 2 2) "  dibujo " (if (caddr x) (rtos (caddr x) 2 2) "sin dibujar"))))))
  (princ))
(defun c:MPFBORRA (/ l)
  (if (setq l (MPF:mios (MPF:doc)))
    (if (MPF:confirmar (strcat "\nBorrar " (itoa (length l)) " objetos creados por MPF?"))
      (progn (MPF:con-undo '(foreach o l (vla-Delete o))) (princ "\nBorrados.")))
    (princ "\nNo hay objetos MPF."))
  (princ))
(defun c:MPFMEJ (/ f dat r)
  (if (and (setq f (getfiled "Datos del corte por mejoramiento" "" "txt" 0)) (setq dat (MPF:mej-leer f)))
    (if (MPF:mej-mios (MPF:doc)) (princ "\nYa hay cortes por mejoramiento. Use MPFMEJBORRA antes de volver a dibujar.")
      (if (MPF:confirmar (strcat "\nDibujar el corte por mejoramiento de " (itoa (length dat)) " secciones?"))
        (progn
          (setq r (MPF:con-undo '(MPF:mej-dibujar (MPF:doc) dat)))
          (princ (strcat "\n" (itoa (car r)) " objetos creados. Secciones omitidas porque el marco cambio: " (itoa (length (cadr r))) "."))
          (setq r (MPF:mej-difieren dat (MPF:mej-medir (MPF:doc))))
          (princ (strcat "\nAreas distintas a los datos: " (itoa (length r)) "."))
          (foreach x r (princ (strcat " " (car x))))))))
  (princ))
(defun c:MPFMEJBORRA (/ l)
  (if (setq l (MPF:mej-mios (MPF:doc)))
    (if (MPF:confirmar (strcat "\nBorrar " (itoa (length l)) " objetos del corte por mejoramiento?"))
      (progn (MPF:con-undo '(foreach o l (vla-Delete o))) (princ "\nBorrados.")))
    (princ "\nNo hay cortes por mejoramiento de esta rutina."))
  (princ))
(defun c:MPFAYUDA ()
  (princ (strcat "\n--- MetradoPerfilado " *MPF:VERSION* " ---"
    "\nMPF         Dibuja trazos y recuadros de estado en el dibujo activo"
    "\nMPFLOTE     Lo mismo en una carpeta, sobre copias _MTR.dwg"
    "\nMPFCAMBIA   Reemplaza solo las secciones de un archivo de cambios"
    "\nMPFCONTROL  Vuelve a medir y compara con los datos"
    "\nMPFBORRA    Borra solo lo creado por la rutina"
    "\nMPFMEJ      Sombrea el corte por mejoramiento bajo la subrasante y anota su area"
    "\nMPFMEJBORRA Borra solo ese sombreado, sus flechas y sus textos"
    "\nMPFAYUDA    Esta lista"))
  (princ))
(princ (strcat "\nMetradoPerfilado " *MPF:VERSION* " cargado. MPF dibuja - MPFAYUDA lista los comandos."))
(princ)
