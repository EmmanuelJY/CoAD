;;; =====================================================================
;;; PrepMetradoAlc.lsp  -  Comando: PMA  (otros: PMACAPAS, PMADIBUJA, PMABORRA, PMAINFO, PMAAYUDA)
;;; ---------------------------------------------------------------------
;;; @herramienta PrepMetradoAlc
;;; @version     1.0 2026-12-22
;;; @prefijo     PMA
;;; @comandos    PMA, PMACAPAS, PMADIBUJA, PMABORRA, PMAINFO, PMAAYUDA
;;; @requiere    (nada)
;;; @datos-dwg   XDATA "PMA" en cada objeto creado
;;; @probado     Civil 3D 2026 (2026-12-22), funciones; comandos sin probar
;;; ---------------------------------------------------------------------
;;; Prepara un DWG de secciones de alcantarillas para metrar corte y
;;; relleno: crea las capas de las 12 areas (TMC y MC) segun la norma de
;;; capas, el estilo de texto, el bloque de rotulo y los estados de capas,
;;; y dibuja desde un archivo de datos el fondo y el techo de excavacion,
;;; los limites de zona y las observaciones de cada seccion.
;;; No cambia ni borra nada de lo que ya existe en el dibujo.
;;; Antes de dibujar comprueba que cada seccion siga igual a los datos.
;;; Uso: APPLOAD -> PrepMetradoAlc.lsp -> PMA
;;; =====================================================================
(vl-load-com)
(setq *PMA:VERSION* "1.0")
;;; ---------------- CONFIGURACION ----------------
(setq *PMA:TOL* 0.002)                 ; tolerancia al comparar la seccion (m)
(setq *PMA:CAPAS-SEC* "DATOS,AIR.A3-TN,_Subrasante") ; objetos que se comprueban
(setq *PMA:BLOQUE-SEC* "00-TIT-ALC-SEC")             ; titulo de cada seccion
(setq *PMA:ESTILO* "MTR-ALC")
(setq *PMA:BLOQUE* "MTR_ALC_AREA")
;;; zona, concepto, color
(setq *PMA:ZONAS*
  '(("01_ENC_ENT" "ENC" 150) ("02_EMB_ENT" "EXC" 30) ("03_ALE_ENT" "EXC" 32)
    ("04_CENTRO" "EXC" 30) ("05_ALE_SAL" "EXC" 32) ("06_EMB_SAL" "EXC" 30)
    ("07_ENC_SAL" "ENC" 150) ("08_EMB_ENT" "RELL" 52) ("09_ALE_ENT" "RELL" 54)
    ("10_CENTRO" "RELL" 52) ("11_ALE_SAL" "RELL" 54) ("12_EMB_SAL" "RELL" 52)))
(setq *PMA:DESC*
  '(("01_ENC_ENT" . "Encauzamiento de entrada") ("02_EMB_ENT" . "Emboquillado de entrada, corte")
    ("03_ALE_ENT" . "Alero o caja de entrada, corte") ("04_CENTRO" . "Centro, corte")
    ("05_ALE_SAL" . "Alero de salida, corte") ("06_EMB_SAL" . "Emboquillado de salida, corte")
    ("07_ENC_SAL" . "Encauzamiento de salida") ("08_EMB_ENT" . "Emboquillado de entrada, relleno")
    ("09_ALE_ENT" . "Alero o caja de entrada, relleno") ("10_CENTRO" . "Centro, relleno")
    ("11_ALE_SAL" . "Alero de salida, relleno") ("12_EMB_SAL" . "Emboquillado de salida, relleno")))
;;; capas de apoyo: nombre, color, tipo de linea, grosor, descripcion
(setq *PMA:APOYO*
  '(("00-BSUP" 4 "Continuous" 18 "Techo del corte: menor entre terreno y subrasante")
    ("00-BINF" 4 "DASHED" 18 "Fondo de excavacion")
    ("00-MTR" 1 "Continuous" 18 "Limites de zona para metrado")
    ("90-ETQ" 7 "Continuous" 13 "Rotulos de area")
    ("90-CMET" 7 "Continuous" 18 "Cuadros de metrado")
    ("95-OBS-ABIERTA" 1 "Continuous" 18 "Observaciones abiertas")))
;;; ---------------- UTILIDADES ----------------
(defun PMA:split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r) s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))
(defun PMA:num (s) (mapcar 'atof (PMA:split s ",")))
(defun PMA:pts (s) (mapcar 'PMA:num (PMA:split s " ")))
(defun PMA:capas-area (/ r)
  (foreach o '("05-ATMC" "05-AMC")
    (foreach z *PMA:ZONAS*
      (setq r (cons (list (strcat o "-" (cadr z) "-" (car z)) (caddr z) "Continuous" -3
                          (strcat (if (= o "05-ATMC") "TMC: " "MC: ") (cdr (assoc (car z) *PMA:DESC*)))) r))))
  (reverse r))
(defun PMA:capa (d / n)
  ;; crea la capa solo si no existe; no imprime (290 = 0)
  (setq n (car d))
  (if (tblsearch "LAYER" n) nil
    (progn
      (regapp "AcAecLayerStandard")
      (entmake (list '(0 . "LAYER") '(100 . "AcDbSymbolTableRecord") '(100 . "AcDbLayerTableRecord")
                     (cons 2 n) '(70 . 0) (cons 62 (cadr d))
                     (cons 6 (if (tblsearch "LTYPE" (caddr d)) (caddr d) "Continuous"))
                     '(290 . 0) (cons 370 (cadddr d))
                     (list -3 (list "AcAecLayerStandard" '(1000 . "") (cons 1000 (nth 4 d)))))))))
(defun PMA:onoff (n on / e d c)
  (if (setq e (tblobjname "LAYER" n))
    (progn (setq d (entget e) c (abs (cdr (assoc 62 d))))
      (entmod (subst (cons 62 (if on c (- c))) (assoc 62 d) d)))))
(defun PMA:estado (nom apagar / lst)
  (if (and layerstate-getnames (not (vl-catch-all-error-p (setq lst (vl-catch-all-apply 'layerstate-getnames '()))))
           (not (member nom lst)))
    (progn
      (foreach n apagar (PMA:onoff n nil))
      (vl-catch-all-apply 'layerstate-save (list nom 1 nil))
      (foreach n apagar (PMA:onoff n T)))))
(defun PMA:attdef (tag pr y inv)
  (entmake (list '(0 . "ATTDEF") '(100 . "AcDbEntity") '(8 . "0") '(100 . "AcDbText")
                 (list 10 0.0 y 0.0) '(40 . 0.25) '(1 . "") (cons 7 *PMA:ESTILO*) '(72 . 1) (list 11 0.0 y 0.0)
                 '(100 . "AcDbAttributeDefinition") (cons 3 pr) (cons 2 tag) (cons 70 (if inv 1 0)) '(74 . 2))))
(defun PMA:preparar (/ n c lst)
  ;; capas, estilo, bloque y estados. Devuelve el numero de capas creadas
  (setq n 0 lst (append (PMA:capas-area) *PMA:APOYO*))
  (if (and layerstate-getnames (not (vl-catch-all-error-p (setq c (vl-catch-all-apply 'layerstate-getnames '())))))
    (if (not (member "MTR-0-ORIGINAL" c)) (vl-catch-all-apply 'layerstate-save (list "MTR-0-ORIGINAL" 255 nil))))
  (foreach d lst (if (PMA:capa d) (setq n (1+ n))))
  (if (not (tblsearch "STYLE" *PMA:ESTILO*))
    (entmake (list '(0 . "STYLE") '(100 . "AcDbSymbolTableRecord") '(100 . "AcDbTextStyleTableRecord")
                   (cons 2 *PMA:ESTILO*) '(70 . 0) '(40 . 0.0) '(41 . 0.9) '(50 . 0.0) '(71 . 0) '(42 . 0.25) '(3 . "arial.ttf") '(4 . ""))))
  (if (not (tblsearch "BLOCK" *PMA:BLOQUE*))
    (progn
      (entmake (list '(0 . "BLOCK") '(100 . "AcDbEntity") '(8 . "0") '(100 . "AcDbBlockBegin") (cons 2 *PMA:BLOQUE*) '(70 . 2) '(10 0.0 0.0 0.0)))
      (PMA:attdef "AREA" "Zona y area (m2), ej. A04=22.72" 0.2 nil)
      (PMA:attdef "PARTIDA" "Partida" -0.2 nil)
      (PMA:attdef "ALC" "Alcantarilla" -0.6 T)
      (PMA:attdef "ANCHO" "Ancho de excavacion (m)" -1.0 T)
      (entmake '((0 . "ENDBLK") (100 . "AcDbEntity") (8 . "0") (100 . "AcDbBlockEnd")))))
  (setq lst (mapcar 'car (PMA:capas-area)))
  (PMA:estado "MTR-1-CORTE" (vl-remove-if-not '(lambda (x) (wcmatch x "*-RELL-*")) lst))
  (PMA:estado "MTR-2-RELLENO" (vl-remove-if '(lambda (x) (wcmatch x "*-RELL-*")) lst))
  n)
;;; ---------------- COMPROBAR SECCIONES ----------------
(defun PMA:actual (/ ss i d r)
  ;; (capa x y nvertices) de los objetos base, y los titulos
  (if (setq ss (ssget "_X" (list '(0 . "LWPOLYLINE") (cons 8 *PMA:CAPAS-SEC*) '(410 . "Model"))))
    (repeat (setq i (sslength ss))
      (setq d (entget (ssname ss (setq i (1- i)))))
      (setq r (cons (list (strcase (cdr (assoc 8 d))) (cadr (assoc 10 d)) (caddr (assoc 10 d)) (cdr (assoc 90 d))) r))))
  (if (setq ss (ssget "_X" (list '(0 . "INSERT") (cons 2 *PMA:BLOQUE-SEC*) '(410 . "Model"))))
    (repeat (setq i (sslength ss))
      (setq d (entget (ssname ss (setq i (1- i)))))
      (setq r (cons (list "TITULO" (cadr (assoc 10 d)) (caddr (assoc 10 d)) 0) r))))
  r)
(defun PMA:hay (cap p act)
  (vl-some '(lambda (a) (and (= (car a) cap) (equal (cadr a) (car p) *PMA:TOL*) (equal (caddr a) (cadr p) *PMA:TOL*)
                             (or (null (caddr p)) (= (cadddr a) (fix (caddr p)))))) act))
(defun PMA:igual (c act)
  (and (PMA:hay "TITULO" (PMA:num (nth 2 c)) act) (PMA:hay "DATOS" (PMA:num (nth 3 c)) act)
       (vl-every '(lambda (p) (PMA:hay "AIR.A3-TN" p act)) (PMA:pts (nth 4 c)))
       (vl-every '(lambda (p) (PMA:hay "_SUBRASANTE" p act)) (PMA:pts (nth 5 c)))))
(defun PMA:leer (f / h l r)
  (if (setq h (open f "r"))
    (progn (while (setq l (read-line h)) (setq l (vl-string-right-trim "\r" l))
             (if (/= l "") (setq r (cons (PMA:split l ";") r)))) (close h) (reverse r))))
(defun PMA:comprobar (dat / act bien mal)
  (setq act (PMA:actual))
  (foreach d dat
    (if (= (car d) "C")
      (if (PMA:igual d act) (setq bien (cons (cadr d) bien)) (setq mal (cons (cadr d) mal)))))
  (list (reverse bien) (reverse mal)))
;;; ---------------- DIBUJAR ----------------
(defun PMA:xd (alc tag) (list -3 (list "PMA" (cons 1000 alc) (cons 1000 tag))))
(defun PMA:trocear (s / r)
  (while (> (strlen s) 240) (setq r (cons (cons 3 (substr s 1 240)) r) s (substr s 241)))
  (reverse (cons (cons 1 s) r)))
(defun PMA:mio () (ssget "_X" '((-3 ("PMA")))))
(defun PMA:dibujar (dat ok / n p)
  (regapp "PMA") (setq n 0)
  (foreach d dat
    (cond
      ((not (member (cadr d) ok)) nil)
      ((= (car d) "P")
       (setq p (PMA:pts (nth 4 d)))
       (if (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d))
                                   '(100 . "AcDbPolyline") (cons 90 (length p)) '(70 . 0))
                             (mapcar '(lambda (q) (cons 10 q)) p) (list (PMA:xd (cadr d) (nth 3 d)))))
         (setq n (1+ n))))
      ((= (car d) "T")
       (setq p (PMA:num (nth 3 d)))
       (if (entmakex (append (list '(0 . "MTEXT") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d)) '(100 . "AcDbMText")
                                   (list 10 (car p) (cadr p) 0.0) '(40 . 0.25) '(41 . 30.6) '(71 . 1) (cons 7 *PMA:ESTILO*))
                             (PMA:trocear (nth 4 d)) (list (PMA:xd (cadr d) "OBS"))))
         (setq n (1+ n))))))
  n)
(defun PMA:borrar (/ ss i n)
  (setq n 0)
  (if (setq ss (PMA:mio)) (repeat (setq i (sslength ss)) (if (entdel (ssname ss (setq i (1- i)))) (setq n (1+ n)))))
  n)
;;; ---------------- COMANDOS ----------------
(defun PMA:con-undo (f / *error* ce r)
  (defun *error* (m)
    (command-s "_.UNDO" "_End") (setvar "CMDECHO" ce)
    (if (not (wcmatch (strcase m) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*ABORT*")) (princ (strcat "\nError: " m))) (princ))
  (setq ce (getvar "CMDECHO")) (setvar "CMDECHO" 0)
  (command "_.UNDO" "_Begin") (setq r (eval f)) (command "_.UNDO" "_End") (setvar "CMDECHO" ce) r)
(defun c:PMACAPAS () (princ (strcat "\n" (itoa (PMA:con-undo '(PMA:preparar))) " capas creadas.")) (princ))
(defun c:PMADIBUJA (/ f dat r k)
  (setq f (getfiled "Datos de secciones" "" "txt;csv" 0))
  (if (and f (setq dat (PMA:leer f)))
    (if (PMA:mio) (princ "\nYa hay objetos PMA. Use PMABORRA antes de volver a dibujar.")
      (progn
        (setq r (PMA:comprobar dat))
        (princ (strcat "\nSecciones iguales a los datos: " (itoa (length (car r))) ". Cambiadas o ausentes (se omiten): " (itoa (length (cadr r))) "."))
        (foreach x (cadr r) (princ (strcat " " x)))
        (initget "Si No") (setq k (getkword "\nDibujar? [Si/No] <Si>: "))
        (if (/= k "No")
          (princ (strcat "\n" (itoa (PMA:con-undo '(progn (PMA:preparar) (PMA:dibujar dat (car r))))) " objetos creados."))))))
  (princ))
(defun c:PMA () (c:PMACAPAS) (c:PMADIBUJA))
(defun c:PMABORRA (/ ss k)
  (if (setq ss (PMA:mio))
    (progn (initget "Si No") (setq k (getkword (strcat "\nBorrar " (itoa (sslength ss)) " objetos creados por PMA? [Si/No] <No>: ")))
      (if (= k "Si") (princ (strcat "\n" (itoa (PMA:con-undo '(PMA:borrar))) " objetos borrados."))))
    (princ "\nNo hay objetos PMA."))
  (princ))
(defun PMA:conteo (/ ss i c a r)
  (if (setq ss (PMA:mio))
    (repeat (setq i (sslength ss)) (setq c (cdr (assoc 8 (entget (ssname ss (setq i (1- i)))))))
      (if (setq a (assoc c r)) (setq r (subst (cons c (1+ (cdr a))) a r)) (setq r (cons (cons c 1) r))))) r)
(defun c:PMAINFO () (foreach x (PMA:conteo) (princ (strcat "\n" (car x) ": " (itoa (cdr x))))) (princ))
(defun c:PMAAYUDA ()
  (princ "\nPMA capas y dibujo | PMACAPAS solo capas, estilo, bloque y estados | PMADIBUJA lineas y observaciones | PMABORRA quita lo dibujado | PMAINFO conteo por capa") (princ))
(princ (strcat "\nPrepMetradoAlc " *PMA:VERSION* " cargado. PMA prepara el metrado de alcantarillas; PMAAYUDA lista los comandos."))
(princ)
