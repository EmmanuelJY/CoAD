;;; =====================================================================
;;; PrepMetradoAlc.lsp  -  Comando: PMA  (otros: PMACAPAS, PMADIBUJA, PMAMETRADO, PMACAMBIA, PMACONTROL, PMABORRAMET, PMABORRA, PMAINFO, PMAAYUDA)
;;; ---------------------------------------------------------------------
;;; @herramienta PrepMetradoAlc
;;; @version     2.3 2026-12-28
;;; @prefijo     PMA
;;; @comandos    PMA, PMACAPAS, PMADIBUJA, PMAMETRADO, PMACAMBIA, PMACONTROL, PMABORRAMET, PMABORRA, PMAINFO, PMAAYUDA
;;; @requiere    (nada)
;;; @datos-dwg   XDATA "PMA" en cada objeto creado; lee las marcas del diccionario VMT_REVISION
;;; @probado     Civil 3D 2026 (2026-12-23), funciones y un solo U; comandos interactivos sin probar
;;; ---------------------------------------------------------------------
;;; Prepara un DWG de secciones de alcantarillas para metrar corte y
;;; relleno: crea las capas de las 12 areas de tierras y las 2 de emboquillado
;;; de piedra, 613.B (TMC y MC) segun la norma de
;;; capas, el estilo de texto, el bloque de rotulo y los estados de capas,
;;; y dibuja desde un archivo de datos el fondo y el techo de excavacion,
;;; los limites de zona y las observaciones de cada seccion.
;;; No cambia ni borra nada de lo que ya existe en el dibujo.
;;; Con PMAMETRADO dibuja las areas cerradas por zona, sus rotulos, el
;;; sombreado asociativo de las areas de corte y de relleno y un
;;; recuadro de estado por seccion (CONFORME, REVISAR, ERROR o NO APLICA). PMACONTROL
;;; vuelve a medir las areas dibujadas y las compara con sus rotulos.
;;; El limite superior del relleno en cada alero o caja sale de un bloque
;;; dinamico (*PMA:BLOQUES-REL*) que se ajusta a la seccion y se explota.
;;; Si el dibujo no tiene el bloque, se copia de otro dibujo abierto; si
;;; tampoco esta alli, se dibuja la misma linea sin bloque.
;;; Tambien pone la cota de longitud de cada alcantarilla (cota alineada
;;; sobre la linea de fondo) y los codigos del elemento de entrada y salida.
;;; PMACAMBIA aplica un archivo de cambios sobre lo ya dibujado: quita solo
;;; los objetos que ese archivo nombra y dibuja los nuevos.
;;; Si el usuario marco una seccion (paleta VMTSEC), su recuadro se dibuja
;;; con su estado, y PMACAMBIA no la toca mientras la marca este pendiente
;;; (salvo una fila R;alc;ATENDER en el archivo de cambios).
;;; Los cierres (terreno completado, subrasante y encauzamiento
;;; prolongados) van en las capas de esas lineas, como objetos nuevos.
;;; Antes de dibujar comprueba que cada seccion siga igual a los datos.
;;; Uso: APPLOAD -> PrepMetradoAlc.lsp -> PMA
;;; =====================================================================
(vl-load-com)
(setq *PMA:VERSION* "2.3")
;;; ---------------- CONFIGURACION ----------------
(setq *PMA:TOL-AREA* 0.02)              ; diferencia admitida entre area y rotulo (m2)
(setq *PMA:TOL* 0.002)                 ; tolerancia al comparar la seccion (m)
(setq *PMA:CAPAS-SEC* "DATOS,AIR.A3-TN,_Subrasante") ; objetos que se comprueban
(setq *PMA:BLOQUE-SEC* "00-TIT-ALC-SEC")             ; titulo de cada seccion
(setq *PMA:ESTILO* "MTR-ALC")
(setq *PMA:BLOQUE* "MTR_ALC_AREA")
(setq *PMA:COTA* "MTR-ALC-LONG")         ; estilo de cota de la longitud
(setq *PMA:ESC-ROTULO* 0.5)            ; escala del rotulo de area y partida (1 = texto de 0.25 m)
(setq *PMA:BLOQUES-REL* '("RELL-ALC-CAB-TMC" "RELL-ALC-CAB-MC" "RELL-ALC-CAJ")) ; limite superior del relleno
(setq *PMA:CAPA-REL* "00-RELLENO")
(setq *PMA:CAPAS-CIERRE* '("_Subrasante" "AIR.A3-TN" "A03_EMBO")) ; capas del dibujo donde van los cierres
;;; zona, concepto, color
(setq *PMA:ZONAS*
  '(("01_ENC_ENT" "ENC" 150) ("02_EMB_ENT" "EXC" 30) ("03_ALE_ENT" "EXC" 32)
    ("04_CENTRO" "EXC" 30) ("05_ALE_SAL" "EXC" 32) ("06_EMB_SAL" "EXC" 30)
    ("07_ENC_SAL" "ENC" 150) ("08_EMB_ENT" "RELL" 52) ("09_ALE_ENT" "RELL" 54)
    ("10_CENTRO" "RELL" 52) ("11_ALE_SAL" "RELL" 54) ("12_EMB_SAL" "RELL" 52)
    ("14_EMB_ENT" "EMBO" 140) ("15_EMB_SAL" "EMBO" 140)))   ; 13 no se usa: fue el relleno bajo la base
(setq *PMA:DESC*
  '(("01_ENC_ENT" . "Encauzamiento de entrada") ("02_EMB_ENT" . "Emboquillado de entrada, corte")
    ("03_ALE_ENT" . "Alero o caja de entrada, corte") ("04_CENTRO" . "Centro, corte")
    ("05_ALE_SAL" . "Alero de salida, corte") ("06_EMB_SAL" . "Emboquillado de salida, corte")
    ("07_ENC_SAL" . "Encauzamiento de salida") ("08_EMB_ENT" . "Emboquillado de entrada, relleno")
    ("09_ALE_ENT" . "Alero o caja de entrada, relleno") ("10_CENTRO" . "Centro, relleno")
    ("11_ALE_SAL" . "Alero de salida, relleno") ("12_EMB_SAL" . "Emboquillado de salida, relleno")
    ("14_EMB_ENT" . "Emboquillado de piedra de entrada") ("15_EMB_SAL" . "Emboquillado de piedra de salida")))
;;; capas de apoyo: nombre, color, tipo de linea, grosor, descripcion
(setq *PMA:APOYO*
  '(("00-BSUP" 4 "Continuous" 18 "Techo del corte: menor entre terreno y subrasante")
    ("00-BINF" 4 "DASHED" 18 "Fondo de excavacion")
    ("00-MTR" 1 "Continuous" 18 "Guias de corte: limites de zona")
    ("00-RELLENO" 2 "Continuous" -3 "Limite superior del relleno en alero o caja")
    ("90-ETQ" 7 "Continuous" 13 "Rotulos de area")
    ("90-CMET" 7 "Continuous" 18 "Cuadros de metrado")
    ("90-LONG" 1 "Continuous" 13 "Cota de longitud de la alcantarilla")
    ("90-ELEM" 5 "Continuous" 18 "Codigos del elemento de entrada y salida")
    ("95-OBS-ABIERTA" 1 "Continuous" 18 "Observaciones abiertas")
    ("95-OBS-POSPUESTA" 8 "Continuous" 18 "Observaciones pospuestas: no cuentan en el estado")
    ("00-CORTE-01_ENC_ENT" 150 "Continuous" -3 "Sombreado: encauzamiento de entrada")
    ("00-CORTE-02_EMB_ENT" 30 "Continuous" -3 "Sombreado: emboquillado de entrada")
    ("00-CORTE-03_ALE_ENT" 200 "Continuous" -3 "Sombreado: alero o caja de entrada")
    ("00-CORTE-04_CENTRO" 42 "Continuous" -3 "Sombreado: centro")
    ("00-CORTE-05_ALE_SAL" 200 "Continuous" -3 "Sombreado: alero, caja o poza de salida")
    ("00-CORTE-06_EMB_SAL" 30 "Continuous" -3 "Sombreado: emboquillado de salida")
    ("00-CORTE-07_ENC_SAL" 150 "Continuous" -3 "Sombreado: encauzamiento de salida")
    ("00-CORTE-06_EMB_SAL_MURO" 220 "Continuous" -3 "Sombreado: emboquillado de salida que va en muros")
    ("00-RELLENO-08_EMB_ENT" 72 "Continuous" -3 "Sombreado de relleno: bajo el emboquillado de entrada")
    ("00-RELLENO-09_ALE_ENT" 94 "Continuous" -3 "Sombreado de relleno: alero o caja de entrada")
    ("00-RELLENO-10_CENTRO" 82 "Continuous" -3 "Sombreado de relleno: centro")
    ("00-RELLENO-11_ALE_SAL" 94 "Continuous" -3 "Sombreado de relleno: alero de salida")
    ("00-RELLENO-12_EMB_SAL" 72 "Continuous" -3 "Sombreado de relleno: bajo el emboquillado de salida")
    ("00-RELLENO-12_EMB_SAL_MURO" 132 "Continuous" -3 "Sombreado de relleno: emboquillado de salida que va en muros")
    ("05-MCA-EXC-06_EMB_SAL" 220 "Continuous" -3 "Muro: emboquillado de salida, corte")
    ("05-MCA-RELL-12_EMB_SAL" 52 "Continuous" -3 "Muro: emboquillado de salida, relleno")
    ("00-EMBO-SARD" 5 "Continuous" 50 "Sardineles: trazo superior del emboquillado y su longitud")
    ("00-EMBO-14_EMB_ENT" 140 "Continuous" -3 "Sombreado: emboquillado de piedra de entrada")
    ("00-EMBO-15_EMB_SAL" 140 "Continuous" -3 "Sombreado: emboquillado de piedra de salida")
    ("00-EMBO-15_EMB_SAL_MURO" 160 "Continuous" -3 "Sombreado: emboquillado escalonado de poza, va en muros")
    ("00-EMBO-16_PARED_MURO" 180 "Continuous" -3 "Sombreado: paredes del emboquillado de poza, va en muros")
    ("05-MCA-EMBO-15_EMB_SAL" 160 "Continuous" -3 "Muro: emboquillado escalonado de poza")
    ("05-MCA-EMBO-16_PARED" 180 "Continuous" -3 "Muro: paredes del emboquillado de poza")
    ("95-EMET-CONF" 3 "Continuous" 18 "Estado del metrado: conforme")
    ("95-EMET-REV" 30 "Continuous" 18 "Estado del metrado: revisar")
    ("95-EMET-ERR" 1 "Continuous" 18 "Estado del metrado: error")
    ("95-EMET-NA" 8 "Continuous" 18 "Estado del metrado: no aplica")))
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
  (PMA:traer-bloques)                     ; antes que las capas: el bloque trae la suya con sus propiedades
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
  (setq lst (append lst '("05-MCA-EXC-06_EMB_SAL" "05-MCA-RELL-12_EMB_SAL")))
  (PMA:estado "MTR-1-CORTE" (append (vl-remove-if-not '(lambda (x) (wcmatch x "*-RELL-*,*-EMBO-*")) lst)
                                    (vl-remove-if-not '(lambda (x) (wcmatch x (strcat *PMA:CAPA-REL* "*,00-EMBO-*,05-MCA-EMBO-*"))) (mapcar 'car *PMA:APOYO*))))
  (PMA:estado "MTR-2-RELLENO" (append (vl-remove-if '(lambda (x) (wcmatch x "*-RELL-*")) lst)
                                      (vl-remove-if-not '(lambda (x) (wcmatch x "00-CORTE-*,00-MTR,00-EMBO-*,05-MCA-EMBO-*")) (mapcar 'car *PMA:APOYO*))))
  (PMA:estado "MTR-3-EMBOQUILLADO" (append (vl-remove-if '(lambda (x) (wcmatch x "*-EMBO-*")) lst)
                                           (vl-remove-if-not '(lambda (x) (wcmatch x (strcat *PMA:CAPA-REL* "*,00-CORTE-*,00-MTR"))) (mapcar 'car *PMA:APOYO*))))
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
(defun PMA:atributo (tag val y inv p)
  (entmake (list '(0 . "ATTRIB") '(100 . "AcDbEntity") '(410 . "Model") '(8 . "90-ETQ") '(100 . "AcDbText")
                 (list 10 (car p) (+ (cadr p) (* y *PMA:ESC-ROTULO*)) 0.0) (cons 40 (* 0.25 *PMA:ESC-ROTULO*)) (cons 1 val) (cons 7 *PMA:ESTILO*) '(72 . 1)
                 (list 11 (car p) (+ (cadr p) (* y *PMA:ESC-ROTULO*)) 0.0) '(100 . "AcDbAttribute") (cons 2 tag) (cons 70 (if inv 1 0)) '(74 . 2))))
(defun PMA:rotulo (d / p)
  ;; fila B;alc;etiqueta;x,y;area;partida;ancho
  (setq p (PMA:num (nth 3 d)))
  (if (entmake (list '(0 . "INSERT") '(100 . "AcDbEntity") '(410 . "Model") '(8 . "90-ETQ") '(100 . "AcDbBlockReference")
                     '(66 . 1) (cons 2 *PMA:BLOQUE*) (list 10 (car p) (cadr p) 0.0)
                     (cons 41 *PMA:ESC-ROTULO*) (cons 42 *PMA:ESC-ROTULO*) (cons 43 *PMA:ESC-ROTULO*) (PMA:xd (cadr d) (nth 2 d))))
    (progn (PMA:atributo "AREA" (nth 4 d) 0.2 nil p) (PMA:atributo "PARTIDA" (nth 5 d) -0.2 nil p)
      (PMA:atributo "ALC" (cadr d) -0.6 T p) (PMA:atributo "ANCHO" (nth 6 d) -1.0 T p)
      (entmake '((0 . "SEQEND") (100 . "AcDbEntity") (8 . "90-ETQ"))))))
(defun PMA:sombra (d rec / o a)
  ;; fila H;alc;capa;etiqueta;etiqueta del recinto;patron;escala;angulo
  (if (setq o (vla-addhatch (vla-get-modelspace (vla-get-activedocument (vlax-get-acad-object))) 0 (nth 5 d) :vlax-true))
    (progn
      (foreach e rec
        (setq a (vlax-make-safearray vlax-vbobject '(0 . 0)))
        (vlax-safearray-put-element a 0 (vlax-ename->vla-object e))
        (vla-appendouterloop o a))
      (vla-put-patternscale o (atof (nth 6 d)))
      (vla-put-patternangle o (* pi (/ (atof (nth 7 d)) 180.0)))
      (vla-put-layer o (nth 2 d))
      (vla-put-color o 256)
      (vla-evaluate o)
      (setq a (entget (vlax-vla-object->ename o)))
      (entmod (append a (list (PMA:xd (cadr d) (nth 3 d)))))
      o)))
(defun PMA:traer-bloques (/ doc bs falta c a)
  ;; copia de otro dibujo abierto los bloques del limite superior que falten en este
  (setq doc (vla-get-activedocument (vlax-get-acad-object)) bs (vla-get-blocks doc))
  (foreach n *PMA:BLOQUES-REL*
    (if (not (tblsearch "BLOCK" n))
      (progn
        (setq a nil)
        (vlax-for d (vla-get-documents (vlax-get-acad-object))
          (if (and (null a) (/= (vla-get-name d) (vla-get-name doc))
                   (not (vl-catch-all-error-p (setq c (vl-catch-all-apply 'vla-item (list (vla-get-blocks d) n))))))
            (progn
              (setq a (vlax-make-safearray vlax-vbobject '(0 . 0)))
              (vlax-safearray-put-element a 0 c)
              (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-copyobjects (list d a bs))) (setq a nil)))))
        (if (not (tblsearch "BLOCK" n)) (setq falta (cons n falta))))))
  falta)
(defun PMA:prop (o n v / r)
  ;; pone una propiedad dinamica; devuelve T si existe
  (foreach p (vlax-invoke o 'getdynamicblockproperties)
    (if (= (vla-get-propertyname p) n)
      (progn (vla-put-value p (vlax-make-variant v (if (= n "Flip state1") vlax-vbinteger vlax-vbdouble))) (setq r T))))
  r)
(defun PMA:bloque-rel (d / o p k v r)
  ;; fila K;alc;bloque;etiqueta;x,y;volteo;T=x,y P=x,y R=x,y;vertices;entero. Ajusta, explota y rotula las piezas
  ;; con entero = 1 el bloque queda ajustado y sin explotar (modelos)
  (setq v (PMA:pts (nth 7 d)))
  (if (tblsearch "BLOCK" (nth 2 d))
    (progn
      (setq p (PMA:num (nth 4 d)))
      (setq o (vla-insertblock (vla-get-modelspace (vla-get-activedocument (vlax-get-acad-object)))
                (vlax-3d-point (list (car p) (cadr p) 0.0)) (nth 2 d) 1.0 1.0 1.0 0.0))
      (vla-put-layer o *PMA:CAPA-REL*)
      (foreach s (PMA:split (nth 6 d) " ")
        (setq k (substr s 1 1) p (PMA:num (substr s 3)))
        (PMA:prop o (strcat k " X") (car p)) (PMA:prop o (strcat k " Y") (cadr p)))
      (if (= (nth 5 d) "1") (PMA:prop o "Flip state1" 1))
      (if (= (nth 8 d) "1") (setq r (list o)) (setq r (vlax-invoke o 'explode)))
      (if (/= (nth 8 d) "1") (vla-delete o))
      (foreach x r
        (if (and (/= (nth 8 d) "1") (= (vla-get-layer x) *PMA:CAPA-REL*) (= (length (vlax-get x 'coordinates)) (* 2 (length v))))
          (vlax-put x 'coordinates (apply 'append v)))      ; ajuste fino a la seccion (milimetros)
        (setq p (vlax-vla-object->ename x))
        (entmod (append (entget p) (list (PMA:xd (cadr d) (nth 3 d))))))
      (length r))
    (if (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 *PMA:CAPA-REL*)
                                '(100 . "AcDbPolyline") (cons 90 (length v)) '(70 . 0))
                          (mapcar '(lambda (q) (cons 10 q)) v) (list (PMA:xd (cadr d) (nth 3 d))))) 1 0)))
(defun PMA:cota (d / doc p s nu o)
  ;; fila D;alc;capa;etiqueta;x1,y1 x2,y2 x3,y3;altura;texto   cota alineada; <> es la medida
  (setq doc (vla-get-activedocument (vlax-get-acad-object))
        p (mapcar '(lambda (q) (vlax-3d-point (list (car q) (cadr q) 0.0))) (PMA:pts (nth 4 d)))
        nu (not (tblsearch "DIMSTYLE" *PMA:COTA*))
        s (vla-add (vla-get-dimstyles doc) *PMA:COTA*))
  (if (setq o (vla-adddimaligned (vla-get-modelspace doc) (car p) (cadr p) (caddr p)))
    (progn
      (vla-put-stylename o *PMA:COTA*)
      (if nu
        (progn
          (foreach v (list (list 'TextStyle *PMA:ESTILO*) (list 'ScaleFactor 1.0) (list 'TextHeight (atof (nth 5 d)))
                           (list 'ArrowheadSize (* 0.7 (atof (nth 5 d)))) (list 'TextGap 0.1) (list 'ExtensionLineExtend 0.15)
                           (list 'ExtensionLineOffset 0.1) (list 'UnitsFormat 2) (list 'PrimaryUnitsPrecision 2) (list 'LinearScaleFactor 1.0)
                           (list 'DecimalSeparator ".") (list 'VerticalTextPosition 1) (list 'TextInsideAlign :vlax-false)
                           (list 'SuppressTrailingZeros :vlax-false))
            (vl-catch-all-apply 'vlax-put-property (cons o v)))
          (vla-copyfrom s o)))
      (vla-put-layer o (nth 2 d)) (vla-put-color o 256) (vla-put-textoverride o (nth 6 d))
      (setq p (entget (vlax-vla-object->ename o)))
      (entmod (append p (list (PMA:xd (cadr d) (nth 3 d)))))
      o)))
;;; ---------------- MARCAS DEL USUARIO (paleta VMTSEC de VinculosMetrado) ----------------
(defun PMA:marcas (doc / d ty va i r l)
  ;; diccionario VMT_REVISION del dibujo: ((seccion estado-del-usuario pendiente xrecord) ...)
  (setq d (vl-catch-all-apply 'vla-Item (list (vla-get-Dictionaries doc) "VMT_REVISION")))
  (if (not (vl-catch-all-error-p d))
    (vlax-for x d
      (setq ty nil va nil)
      (vl-catch-all-apply 'vla-GetXRecordData (list x 'ty 'va))
      (if (and ty va)
        (progn
          (setq l (mapcar '(lambda (a b) (cons a (vlax-variant-value b))) (vlax-safearray->list ty) (vlax-safearray->list va)))
          (if (= (cdr (assoc 1 l)) "PMA")
            (setq r (cons (list (cdr (assoc 2 l)) (cond ((cdr (assoc 3 l))) ("")) (/= (cond ((cdr (assoc 70 l))) (0)) 0) x) r)))))))
  r)
(defun PMA:calculado (x est / ty va i)
  ;; anota en la marca el estado que dan los controles, sin tocar el que decidio el usuario
  (vla-GetXRecordData x 'ty 'va)
  (setq i (vl-position 4 (vlax-safearray->list ty)))
  (if i (progn (vlax-safearray-put-element va i (vlax-make-variant est vlax-vbString)) (vla-SetXRecordData x ty va))))
(defun PMA:doc () (vla-get-activedocument (vlax-get-acad-object)))
(defun PMA:poner (l i v) (if (= i 0) (cons v (cdr l)) (cons (car l) (PMA:poner (cdr l) (1- i) v))))
(defun PMA:estado-en (s / r)
  ;; estado escrito en un texto o en una capa de estado
  (foreach e '(("CONFORME" . "95-EMET-CONF") ("REVISAR" . "95-EMET-REV") ("ERROR" . "95-EMET-ERR") ("NO APLICA" . "95-EMET-NA"))
    (if (or (= (strcase s) (cdr e)) (vl-string-search (car e) s)) (setq r e)))
  r)
(defun PMA:con-marca (d marcas / m a n)
  ;; el estado del usuario manda en el recuadro y en el rotulo principal; los de cada partida no cambian
  (if (and (setq m (assoc (cadr d) marcas)) (/= (cadr m) ""))
    (cond
      ((and (= (car d) "A") (= (nth 3 d) "MET-ESTADO") (setq a (PMA:estado-en (nth 2 d))))
       (PMA:calculado (cadddr m) (car a))
       (PMA:poner d 2 (cdr (PMA:estado-en (cadr m)))))
      ((and (= (car d) "E") (member (nth 6 d) '(nil "" "MET-ESTADO")) (= (vl-string-search (strcat (cadr d) " ") (nth 5 d)) 0)
            (setq a (PMA:estado-en (nth 5 d))))
       (PMA:poner (PMA:poner d 2 (cdr (PMA:estado-en (cadr m)))) 5 (vl-string-subst (cadr m) (car a) (nth 5 d))))
      (T d))
    d))
(defun PMA:retocadas (/ x r e tx a v)
  ;; secciones cuyo recuadro se cambio a mano: su capa no dice lo mismo que el rotulo principal
  (foreach o (PMA:met)
    (setq x (PMA:etiqueta o) v (entget o))
    (if (= (cadr x) "MET-ESTADO")
      (cond
        ((= (cdr (assoc 0 v)) "LWPOLYLINE") (setq e (cons (cons (car x) (cdr (assoc 8 v))) e)))
        ((and (= (cdr (assoc 0 v)) "TEXT") (= (vl-string-search (strcat (car x) " ") (cdr (assoc 1 v))) 0))
         (setq tx (cons (cons (car x) (cdr (assoc 1 v))) tx))))))
  (foreach s e
    (if (and (setq a (cdr (assoc (car s) tx))) (not (equal (PMA:estado-en (cdr s)) (PMA:estado-en a)))) (setq r (cons (car s) r))))
  r)
(defun PMA:dibujar (dat ok / n p k ult rec marcas)
  (regapp "PMA") (setq n 0 marcas (PMA:marcas (PMA:doc)))
  (if marcas (setq dat (mapcar '(lambda (d) (if (member (cadr d) ok) (PMA:con-marca d marcas) d)) dat)))
  (if (assoc "K" dat) (PMA:traer-bloques))
  (foreach d dat
    (cond
      ((not (member (cadr d) ok)) nil)
      ((= (car d) "P")
       ;; polilinea abierta; el campo 6, si existe, es el ancho de linea
       (setq p (PMA:pts (nth 4 d)))
       (if (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d))
                                   '(100 . "AcDbPolyline") (cons 90 (length p)) '(70 . 0) (cons 43 (atof (cond ((nth 5 d)) ("0")))))
                             (mapcar '(lambda (q) (cons 10 q)) p) (list (PMA:xd (cadr d) (nth 3 d)))))
         (setq n (1+ n))))
      ((= (car d) "A")
       ;; recinto cerrado; el campo 6 es el ancho de linea (recuadros)
       (setq p (PMA:pts (nth 4 d)))
       (if (/= (setq k (strcat (cadr d) "|" (nth 3 d))) ult) (setq ult k rec nil))
       (if (setq k (entmakex (append (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d))
                                   '(100 . "AcDbPolyline") (cons 90 (length p)) '(70 . 1) (cons 43 (atof (cond ((nth 5 d)) ("0")))))
                             (mapcar '(lambda (q) (cons 10 q)) p) (list (PMA:xd (cadr d) (nth 3 d))))))
         (setq n (1+ n) rec (cons k rec))))
      ((= (car d) "H")
       ;; sombreado asociativo de los recintos A que van justo antes con la misma etiqueta
       (if (and rec (= ult (strcat (cadr d) "|" (nth 4 d))) (PMA:sombra d rec)) (setq n (1+ n))))
      ((= (car d) "K") (setq n (+ n (PMA:bloque-rel d))))
      ((= (car d) "D") (if (PMA:cota d) (setq n (1+ n))))
      ((= (car d) "B") (if (PMA:rotulo d) (setq n (1+ n))))
      ((= (car d) "E")
       ;; texto de una linea: capa, x,y, altura, texto; el campo 7, si existe, es la etiqueta
       (setq p (PMA:num (nth 3 d)))
       (if (entmakex (list '(0 . "TEXT") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d)) '(100 . "AcDbText")
                           (list 10 (car p) (cadr p) 0.0) (cons 40 (atof (nth 4 d))) (cons 1 (nth 5 d)) (cons 7 *PMA:ESTILO*)
                           '(100 . "AcDbText") (PMA:xd (cadr d) (cond ((nth 6 d)) ("MET-ESTADO")))))
         (setq n (1+ n))))
      ((= (car d) "T")
       (setq p (PMA:num (nth 3 d)))
       (if (entmakex (append (list '(0 . "MTEXT") '(100 . "AcDbEntity") '(410 . "Model") (cons 8 (nth 2 d)) '(100 . "AcDbMText")
                                   (list 10 (car p) (cadr p) 0.0) '(40 . 0.25) '(41 . 30.6) '(71 . 1) (cons 7 *PMA:ESTILO*))
                             (PMA:trocear (nth 4 d)) (list (PMA:xd (cadr d) (cond ((nth 5 d)) ("OBS"))))))
         (setq n (1+ n))))))
  n)
(defun PMA:cambiar (dat / k a ss i e x v l s mal n ok at)
  ;; filas X;alc;etiqueta;area: objetos que se reemplazan. Etiqueta * = todos los de ese alc.
  ;; Si el area de los recintos no es la esperada, fueron editados a mano: esa alc se omite completa.
  ;; Devuelve (borrados dibujados omitidas)
  (foreach d dat
    (if (= (car d) "X")
      (setq a (assoc (cadr d) k) v (cons (nth 2 d) (atof (cond ((nth 3 d)) ("0"))))
            k (if a (subst (cons (car a) (cons v (cdr a))) a k) (cons (list (cadr d) v) k)))))
  (if (setq ss (PMA:mio))
    (repeat (setq i (sslength ss))
      (setq e (ssname ss (setq i (1- i))) x (PMA:etiqueta e))
      (if (and (setq a (assoc (car x) k)) (or (setq v (assoc (cadr x) (cdr a))) (assoc "*" (cdr a))))
        (progn
          (setq l (cons (cons (car x) e) l))
          (if (and v (> (cdr v) 0.0) (= (cdr (assoc 0 (entget e))) "LWPOLYLINE"))
            (setq n (strcat (car x) "|" (cadr x)) a (assoc n s) v (+ (if a (cadr a) 0.0) (vla-get-area (vlax-ename->vla-object e)))
                  s (if a (subst (list n v) a s) (cons (list n v) s))))))))
  (foreach a k
    (foreach v (cdr a)
      (if (and (> (cdr v) 0.0) (not (member (car a) mal))
               (> (abs (- (cdr v) (cond ((cadr (assoc (strcat (car a) "|" (car v)) s))) (0.0)))) *PMA:TOL-AREA*))
        (setq mal (cons (car a) mal)))))
  ;; recuadros cambiados a mano y marcas del usuario pendientes: no se tocan
  (foreach d dat (if (and (= (car d) "R") (= (nth 2 d) "ATENDER")) (setq at (cons (cadr d) at))))
  (foreach a (PMA:retocadas) (if (not (member a mal)) (setq mal (cons a mal))))
  (foreach a (PMA:marcas (PMA:doc)) (if (and (caddr a) (not (member (car a) at)) (not (member (car a) mal))) (setq mal (cons (car a) mal))))
  (if (assoc "C" dat) (foreach a (cadr (PMA:comprobar dat)) (if (not (member a mal)) (setq mal (cons a mal)))))
  (foreach d dat (if (and (not (member (car d) '("C" "X" "R"))) (not (member (cadr d) ok)) (not (member (cadr d) mal))) (setq ok (cons (cadr d) ok))))
  (setq n 0)
  (foreach a l (if (and (not (member (car a) mal)) (entdel (cdr a))) (setq n (1+ n))))
  (list n (PMA:dibujar dat ok) mal))
(defun PMA:borrar (/ ss i n o)
  ;; los cierres van en capas del dibujo que pueden estar bloqueadas: se desbloquean solo mientras se borra
  (setq n 0 o (mapcar '(lambda (c) (setq c (vla-item (vla-get-layers (vla-get-activedocument (vlax-get-acad-object))) c)) (cons c (vla-get-lock c)))
                      (vl-remove-if-not '(lambda (c) (tblsearch "LAYER" c)) *PMA:CAPAS-CIERRE*)))
  (foreach c o (vla-put-lock (car c) :vlax-false))
  (if (setq ss (PMA:mio)) (repeat (setq i (sslength ss)) (if (entdel (ssname ss (setq i (1- i)))) (setq n (1+ n)))))
  (foreach c o (vla-put-lock (car c) (cdr c)))
  n)
;;; ---------------- METRADO: AREAS, ROTULOS Y ESTADO ----------------
(defun PMA:etiqueta (e / x) (if (setq x (cdr (assoc -3 (entget e '("PMA"))))) (mapcar 'cdr (cdr (car x)))))
(defun PMA:met (/ ss i e r)
  ;; objetos del metrado: etiqueta que empieza con MET-
  (if (setq ss (PMA:mio))
    (repeat (setq i (sslength ss))
      (setq e (ssname ss (setq i (1- i))))
      (if (wcmatch (cond ((cadr (PMA:etiqueta e))) ("")) "MET-*") (setq r (cons e r)))))
  r)
(defun PMA:medir (/ x k a r e)
  ;; ((alc zona area-medida area-rotulo) ...) con el area de cada recinto y el valor de su rotulo
  (foreach e (PMA:met)
    (setq x (PMA:etiqueta e))
    (if (wcmatch (cadr x) "MET-A##")
      (progn
        (setq k (strcat (car x) "|" (substr (cadr x) 5)))
        (if (not (setq a (assoc k r))) (setq r (cons (setq a (list k 0.0 nil)) r)))
        (setq r (subst (if (= (cdr (assoc 0 (entget e))) "INSERT")
                         (list k (cadr a) (atof (cadr (PMA:split (cdr (assoc 1 (entget (entnext e)))) "="))))
                         (list k (+ (cadr a) (vla-get-area (vlax-ename->vla-object e))) (caddr a))) a r)))))
  r)
(defun PMA:medir-sombra (/ x k a r e v)
  ;; ((alc|zona area-recintos area-sombreado) ...) solo de las zonas con sombreado
  (setq a (PMA:medir))
  (foreach e (PMA:met)
    (setq x (PMA:etiqueta e))
    (if (wcmatch (cadr x) "MET-H##")
      (progn
        (setq k (strcat (car x) "|A" (substr (cadr x) 6)) v (vl-catch-all-apply 'vla-get-area (list (vlax-ename->vla-object e))))
        (setq r (cons (list k (cadr (assoc k a)) (if (vl-catch-all-error-p v) nil v)) r)))))
  r)
(defun PMA:difieren (lst)
  (vl-remove-if '(lambda (a) (and (caddr a) (<= (abs (- (cadr a) (caddr a))) *PMA:TOL-AREA*))) lst))
;;; ---------------- COMANDOS ----------------
(defun PMA:con-undo (pma-f / *error* pma-ce pma-r)
  ;; locales con prefijo: pma-f se evalua aqui y debe ver las variables de quien llama
  (defun *error* (m)
    (command-s "_.UNDO" "_End") (setvar "CMDECHO" pma-ce)
    (if (not (wcmatch (strcase m) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*ABORT*")) (princ (strcat "\nError: " m))) (princ))
  (setq pma-ce (getvar "CMDECHO")) (setvar "CMDECHO" 0)
  (command "_.UNDO" "_Begin") (setq pma-r (eval pma-f)) (command "_.UNDO" "_End") (setvar "CMDECHO" pma-ce) pma-r)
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
(defun c:PMAMETRADO (/ f dat r k)
  (setq f (getfiled "Datos del metrado" "" "txt;csv" 0))
  (if (and f (setq dat (PMA:leer f)))
    (if (PMA:met) (princ "\nYa hay areas o recuadros del metrado. Use PMABORRAMET antes de volver a dibujar.")
      (progn
        (setq r (PMA:comprobar dat))
        (princ (strcat "\nSecciones iguales a los datos: " (itoa (length (car r))) ". Cambiadas o ausentes (se omiten): " (itoa (length (cadr r))) "."))
        (foreach x (cadr r) (princ (strcat " " x)))
        (initget "Si No") (setq k (getkword "\nDibujar areas, rotulos y recuadros de estado? [Si/No] <Si>: "))
        (if (/= k "No")
          (princ (strcat "\n" (itoa (PMA:con-undo '(progn (PMA:preparar) (PMA:dibujar dat (car r))))) " objetos creados."))))))
  (princ))
(defun c:PMACAMBIA (/ f dat r)
  (setq f (getfiled "Archivo de cambios" "" "txt" 0))
  (if (and f (setq dat (PMA:leer f)))
    (progn
      (setq r (PMA:con-undo '(progn (PMA:preparar) (PMA:cambiar dat))))
      (princ (strcat "\nObjetos reemplazados: " (itoa (car r)) ". Dibujados: " (itoa (cadr r)) ". Omitidas (editadas a mano, otros datos o marca pendiente): " (itoa (length (caddr r))) "."))
      (foreach x (caddr r) (princ (strcat " " x)))))
  (princ))
(defun c:PMACONTROL (/ m d)
  (setq m (PMA:medir) d (PMA:difieren m))
  (princ (strcat "\nZonas medidas: " (itoa (length m)) ". Con diferencia o sin rotulo: " (itoa (length d)) "."))
  (foreach a d (princ (strcat "\n" (car a) "  medida " (rtos (cadr a) 2 2) "  rotulo " (if (caddr a) (rtos (caddr a) 2 2) "falta"))))
  (setq m (PMA:medir-sombra) d (PMA:difieren m))
  (princ (strcat "\nSombreados: " (itoa (length m)) ". Con diferencia: " (itoa (length d)) "."))
  (foreach a d (princ (strcat "\n" (car a))))
  (princ))
(defun c:PMABORRAMET (/ l k)
  (if (setq l (PMA:met))
    (progn (initget "Si No") (setq k (getkword (strcat "\nBorrar " (itoa (length l)) " objetos del metrado (areas, rotulos y recuadros)? [Si/No] <No>: ")))
      (if (= k "Si") (progn (PMA:con-undo '(foreach e l (entdel e))) (princ "\nBorrados."))))
    (princ "\nNo hay objetos del metrado."))
  (princ))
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
  (princ "\nPMA capas y dibujo | PMACAPAS solo capas, estilo, bloque y estados | PMADIBUJA lineas y observaciones | PMAMETRADO areas, rotulos y recuadros de estado | PMACAMBIA reemplaza solo lo que cambio | PMACONTROL compara areas y rotulos | PMABORRAMET quita solo el metrado | PMABORRA quita todo lo dibujado | PMAINFO conteo por capa") (princ))
(princ (strcat "\nPrepMetradoAlc " *PMA:VERSION* " cargado. PMA prepara el metrado de alcantarillas; PMAAYUDA lista los comandos."))
(princ)
