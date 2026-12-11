;;; ======================================================================
;;;  SyncPlantilla.lsp  -  Comandos: SPL, SPLREV, SPLAVISO, SPLMODO, SPLCAJA,
;;;                                   SPLRUTA, SPLINFO, SPLLOTE, SPLDESVINCULAR
;;; ----------------------------------------------------------------------
;;;  Mantiene las CAPAS y ESTILOS del dibujo actual sincronizados con un
;;;  DWG plantilla (maestro) y AVISA cuando la plantilla tiene cambios.
;;;  Capas y estilos siempre. Objetos: solo los que estan dentro del
;;;  RECUADRO DE SINCRONIZACION (polilinea cerrada, unica, en la capa
;;;  _LAYSINC) cuando el dibujo tiene uno. Ver seccion 7.
;;;  Modos (SPLMODO, solo capas y estilos): ACTUALIZAR (defecto), AGREGAR,
;;;  EXISTENTES. El recuadro es siempre FIEL a la plantilla: su contenido
;;;  traido se reemplaza completo (incluye borrados) cuando algo cambio.
;;;
;;;  Que sincroniza SPL (la plantilla manda, por nombre):
;;;   1. Tipos de linea   : crea los que faltan
;;;   2. Capas            : color (ACI/RGB/libro), tipo de linea, grosor,
;;;                         transparencia, imprimible, descripcion,
;;;                         estilo de trazado (opcional On/Inutil./Bloqueo)
;;;   3. Estilos de texto : fuente SHX/TrueType, altura, anchura,
;;;                         oblicuidad, reflejado
;;;   4. Estilos de cota  : toda la definicion (variables DIM*)
;;;   5. Estilos de multileader : propiedades del estilo
;;;   6. Estilos de tabla : margenes, titulo/encabezado y, por fila
;;;                         (titulo, encabezado, datos): estilo de texto,
;;;                         altura, alineacion, color y fondo
;;;   7. Objetos del recuadro _LAYSINC (si el dibujo tiene recuadro): copia
;;;      FIEL. Si la plantilla o los recuadros cambiaron, se borra todo lo
;;;      traido antes y se copia la version actual completa (los borrados de
;;;      la plantilla tambien se reflejan). Los objetos propios del dibujo
;;;      (sin marca) no se tocan.
;;;  Capas/estilos en modo ACTUALIZAR: lo del mismo nombre se actualiza, lo
;;;  que falta se agrega y no se borra nada.
;;;
;;;  AVISO DE CAMBIOS (ligero):
;;;   - El dibujo guarda la ruta de su plantilla, su fecha y una "firma"
;;;     (huella) de cada capa/estilo tomada en la ultima sincronizacion.
;;;   - Al abrir el dibujo y luego cada *SP:INTERVALO* segundos (solo al
;;;     terminar un comando, sin temporizadores) se mira la FECHA del
;;;     archivo plantilla: es una sola consulta al disco.
;;;   - Solo si la fecha cambio se lee la plantilla (ObjectDBX, sin
;;;     abrirla) para saber QUE cambio. La lectura se guarda en memoria y
;;;     la comparten todos los dibujos abiertos: una lectura por version.
;;;   - Si hay cambios: un aviso con la lista (una vez por version) y un
;;;     recordatorio en la linea de comandos cada *SP:RECORDATORIO* s
;;;     hasta que ejecute SPL.
;;;
;;;  Comandos:
;;;    SPL            sincroniza con la plantilla vinculada (la pide la 1a vez)
;;;    SPLREV         revisa ahora si la plantilla tiene cambios
;;;    SPLAVISO       activa / desactiva los avisos en esta sesion
;;;    SPLMODO        elige el modo de sincronizacion de este dibujo
;;;    SPLCAJA        dibuja el recuadro de sincronizacion en _LAYSINC
;;;    SPLSOLTAR      libera objetos traidos para que SPL ya no los actualice
;;;    SPLOBJETOS     cambia la decision de pegar (Si/No) el contenido del recuadro
;;;    SPLRECARGA     vuelve a copiar el recuadro completo aunque no haya cambios
;;;    SPLRUTA        elige / cambia la plantilla vinculada y sincroniza
;;;    SPLINFO        plantilla vinculada y ultima sincronizacion
;;;    SPLLOTE        sincroniza todos los DWG de una carpeta (script)
;;;    SPLDESVINCULAR quita el vinculo del dibujo actual
;;;
;;;  Para avisos automaticos, en acaddoc.lsp (ver README):
;;;    (load "SyncPlantilla.lsp")
;;;    (defun-q SP-INICIO () (SP:ACTIVAR-AVISOS))
;;;    (setq S::STARTUP (append S::STARTUP SP-INICIO))
;;; ======================================================================

(vl-load-com)
(setq *SP:VERSION* "v6 2026-12-08")

;;; ---------------- CONFIGURACION ----------------
;; Categorias a sincronizar/vigilar y filtro de nombres (WCMATCH).
;; Quitar una linea la desactiva. Ej.: ("CAPAS" . "MET-*,AIR*")
(setq *SP:CATEGORIAS*
  '(("TIPOSLINEA" . "*")
    ("CAPAS"      . "*")
    ("TEXTOS"     . "*")
    ("COTAS"      . "*")
    ("MLEADER"    . "*")
    ("TABLAS"     . "*")
    ("OBJETOS"    . "*")))  ; objetos dentro del recuadro (filtro = capas de los objetos)
;; Modo por defecto (cada dibujo puede tener el suyo con SPLMODO):
;; (Los modos se aplican a capas y estilos. Nunca se borran capas ni estilos.)
;;   "ACTUALIZAR" : respeta el dibujo. Lo que tiene el mismo nombre se
;;                  actualiza; lo que falta se agrega.
;;   "AGREGAR"    : solo agrega lo que falta; lo existente no se toca.
;;   "EXISTENTES" : solo actualiza lo que ya existe; no agrega nada.
;; El RECUADRO no usa modos: es siempre fiel a la plantilla (ver seccion 7).
(setq *SP:MODO-DEF*        "ACTUALIZAR")
;; Recuadro de sincronizacion de objetos
(setq *SP:CAPA-CAJA*       "_LAYSINC") ; capa del recuadro (polilinea cerrada, unica)
(setq *SP:CAJA-CRITERIO*   "DENTRO")   ; "DENTRO" = objeto completamente dentro
                                       ; "CRUCE"  = basta con que toque el recuadro
(setq *SP:CAJA-ESTRICTA*   T)          ; T   = el recuadro del dibujo queda IDENTICO al de la
                                       ;       plantilla: se borra TODO lo que esta dentro
                                       ;       (aunque se haya pegado o dibujado a mano)
                                       ; nil = solo se reemplaza lo traido por SPL (marcado)
(setq *SP:ESTADOS-CAPA*    nil) ; T = copiar tambien Activada/Inutilizada/Bloqueada
(setq *SP:ESCRIBIR-LOG*    T)   ; T = <dibujo>_SyncPlantilla.log junto al DWG
;; Avisos
(setq *SP:INTERVALO*       60)  ; segundos minimos entre revisiones de la fecha
(setq *SP:RECORDATORIO*    600) ; segundos entre recordatorios en la linea de comandos
(setq *SP:ALERTA*          T)   ; T = ventana de aviso | nil = solo linea de comandos
(if (null *SP:AVISOS*) (setq *SP:AVISOS* T))
(setq *SP:DICC* "SYNCPLANTILLA")
(setq *SP:APP*  "SYNCPLANTILLA")   ; xdata que marca los objetos traidos del recuadro

;;; ---------------- UTILIDADES ----------------
(defun SP:err (r) (vl-catch-all-error-p r))

(defun SP:item (col nom / r)
  (if (and col nom)
    (progn
      (setq r (vl-catch-all-apply 'vla-Item (list col nom)))
      (if (SP:err r) nil r))))

(defun SP:prop (o p / r)
  (setq r (vl-catch-all-apply 'vlax-get-property (list o p)))
  (if (SP:err r) nil r))

(defun SP:metodo (o m args / r)
  (setq r (vl-catch-all-apply 'vlax-invoke-method (append (list o m) args)))
  (if (SP:err r) '*SP:ERR* r))

(defun SP:filtro (cat) (cdr (assoc cat *SP:CATEGORIAS*)))

(defun SP:nombre-ok (nom filtro)
  (and filtro (= (type nom) 'STR) (/= nom "")
       (not (wcmatch nom "`**,*|*"))
       (not (wcmatch (strcase nom) "SPLTMP_*"))
       (wcmatch (strcase nom) (strcase filtro))))

(defun SP:log (cat nom acc)
  (setq *SP:LOG* (cons (list cat nom acc) *SP:LOG*)))

(defun SP:ahora ()
  (menucmd "M=$(edtime,$(getvar,date),YYYY-MO-DD HH:MM:SS)"))

(defun SP:seg () (* 86400.0 (getvar "DATE")))

(defun SP:ver () (substr (getvar "ACADVER") 1 2))

(defun SP:modo (/ m)
  (setq m (cond ((vlax-ldata-get *SP:DICC* "MODO")) (*SP:MODO-DEF*)))
  (if (member m '("ACTUALIZAR" "AGREGAR" "EXISTENTES")) m "ACTUALIZAR"))
(defun SP:crear-p () (/= *SP:MODO-ACT* "EXISTENTES"))
(defun SP:actualizar-p () (/= *SP:MODO-ACT* "AGREGAR"))

;; Escapa caracteres especiales para filtros de SSGET / WCMATCH
(defun SP:esc (s / r)
  (setq r "")
  (foreach c (vl-string->list s)
    (if (member c (vl-string->list "#@.*?~[]-,`"))
      (setq r (strcat r "`")))
    (setq r (strcat r (chr c))))
  r)

(defun SP:clonar (fuente objs owner)
  (not (SP:err (vl-catch-all-apply 'vlax-invoke (list fuente 'CopyObjects objs owner)))))

;; Copia propiedades simples; devuelve cuantas cambiaron
(defun SP:copiar-props (src dst props / v n)
  (setq n 0)
  (foreach p props
    (setq v (vl-catch-all-apply 'vlax-get-property (list src p)))
    (if (and (not (SP:err v))
             (not (equal v (SP:prop dst p) 1e-9))
             (not (SP:err (vl-catch-all-apply 'vlax-put-property (list dst p v)))))
      (setq n (1+ n))))
  n)

;; Texto que representa un valor (para firmas y comparaciones)
(defun SP:txt (v / r)
  (cond
    ((null v) "nil")
    ((= (type v) 'VARIANT) (SP:txt (vlax-variant-value v)))
    ((= (type v) 'SAFEARRAY)
     (setq r (vl-catch-all-apply 'vlax-safearray->list (list v)))
     (if (SP:err r) "[]" (vl-princ-to-string (mapcar 'SP:txt r))))
    ((= (type v) 'VLA-OBJECT)
     (if (SP:prop v 'ColorMethod)
       (strcat (itoa (vla-get-ColorMethod v)) "," (itoa (vla-get-ColorIndex v)) ","
               (itoa (vla-get-Red v)) "," (itoa (vla-get-Green v)) "," (itoa (vla-get-Blue v)) ","
               (vla-get-BookName v) "," (vla-get-ColorName v))
       "obj"))
    ((= (type v) 'REAL) (rtos v 2 8))
    (T (vl-princ-to-string v))))

(defun SP:firma-props (o props)
  (apply 'strcat
    (mapcar '(lambda (p / r)
               (setq r (vl-catch-all-apply 'vlax-get-property (list o p)))
               (strcat (if (SP:err r) "?" (SP:txt r)) "|"))
            props)))

;; Hash numerico corto de un texto
(defun SP:hash (s / h)
  (setq h 7)
  (foreach c (vl-string->list s) (setq h (rem (+ (* h 31) c) 16777213)))
  h)

;; Color nuevo (del dibujo actual) con los valores de otro color
(defun SP:color-nuevo (cs / c)
  (setq c (vla-GetInterfaceObject (vlax-get-acad-object) (strcat "AutoCAD.AcCmColor." (SP:ver))))
  (if (= (vla-get-ColorMethod cs) acColorMethodByRGB)
    (vla-SetRGB c (vla-get-Red cs) (vla-get-Green cs) (vla-get-Blue cs))
    (vla-put-ColorIndex c (vla-get-ColorIndex cs)))
  (if (/= (vla-get-BookName cs) "")
    (vl-catch-all-apply 'vla-SetColorBookColor (list c (vla-get-BookName cs) (vla-get-ColorName cs))))
  c)

;; Copia una propiedad de color; T si cambio
(defun SP:copiar-color (src dst prop / cs)
  (setq cs (SP:prop src prop))
  (if (and (= (type cs) 'VLA-OBJECT)
           (/= (SP:txt cs) (SP:txt (SP:prop dst prop))))
    (not (SP:err (vl-catch-all-apply 'vlax-put-property (list dst prop (SP:color-nuevo cs)))))))

;; Transparencia de capa (xdata AcCmTransparency)
(defun SP:transp (o / xt xv)
  (vl-catch-all-apply 'vla-GetXData (list o "AcCmTransparency" 'xt 'xv))
  (if (and xv (= (type xv) 'VARIANT) (> (vlax-variant-type xv) 8192))
    (cadr (mapcar 'vlax-variant-value (vlax-safearray->list (vlax-variant-value xv))))))

(defun SP:copiar-transp (sl dl / a)
  (setq a (SP:transp sl))
  (if (not (equal a (SP:transp dl)))
    (if a
      (progn
        (regapp "AcCmTransparency")
        (not (SP:err (vl-catch-all-apply 'vla-SetXData
          (list dl
                (vlax-safearray-fill (vlax-make-safearray vlax-vbInteger '(0 . 1)) '(1001 1071))
                (vlax-safearray-fill (vlax-make-safearray vlax-vbVariant '(0 . 1))
                  (list (vlax-make-variant "AcCmTransparency")
                        (vlax-make-variant a vlax-vbLong))))))))
      (if (entmod (append (entget (vlax-vla-object->ename dl)) '((-3 ("AcCmTransparency"))))) T))))

;;; ---------------- ABRIR / CERRAR PLANTILLA ----------------
;; Prefiere ObjectDBX (lectura sin abrir). Si falla y la plantilla esta
;; abierta en AutoCAD, usa ese documento (modo limitado).
(defun SP:abrir-plantilla (ruta / acad r dbx)
  (setq acad (vlax-get-acad-object) *SP:PROPIA* nil)
  (setq dbx (vl-catch-all-apply 'vla-GetInterfaceObject
              (list acad (strcat "ObjectDBX.AxDbDocument." (SP:ver)))))
  (cond
    ((SP:err dbx) (setq dbx nil))
    ((SP:err (vl-catch-all-apply 'vla-Open (list dbx ruta)))
     (vlax-release-object dbx)
     (setq dbx nil))
    (T (setq *SP:PROPIA* T)))
  (if (null dbx)
    (vlax-for d (vla-get-Documents acad)
      (if (= (strcase (vla-get-FullName d)) (strcase ruta)) (setq r d))))
  (cond (dbx) (r)))

(defun SP:cerrar-plantilla ()
  (if (and *SP:FUENTE* *SP:PROPIA*)
    (vl-catch-all-apply 'vlax-release-object (list *SP:FUENTE*)))
  (setq *SP:FUENTE* nil *SP:PROPIA* nil))

;;; ---------------- LISTAS DE PROPIEDADES ----------------
(setq *SP:PROPS-CAPA*  '(TrueColor Linetype Lineweight Plottable Description PlotStyleName))
(setq *SP:PROPS-TEXTO* '(FontFile BigFontFile Height Width ObliqueAngle TextGenerationFlag))
(setq *SP:PROPS-ML*
  '(AlignSpace ArrowSize ArrowSymbol BitFlags Block BlockConnectionType BlockRotation
    BlockScale BreakSize ContentType Description DoglegLength DrawLeaderOrderType
    DrawMLeaderOrderType EnableBlockRotation EnableBlockScale EnableDogleg
    EnableFrameText EnableLanding FirstSegmentAngleConstraint LandingGap
    LeaderLineType LeaderLineTypeId LeaderLineWeight MaxLeaderSegmentsPoints
    ScaleFactor SecondSegmentAngleConstraint TextAlignmentType TextAngleType
    TextAttachmentDirection TextBottomAttachmentType TextHeight
    TextLeftAttachmentType TextRightAttachmentType TextString TextStyle
    TextTopAttachmentType))
(setq *SP:COLORES-ML*  '(BlockColor LeaderLineColor TextColor))
(setq *SP:PROPS-TABLA* '(Description HorzCellMargin VertCellMargin TitleSuppressed
                         HeaderSuppressed FlowDirection BitFlags))
(setq *SP:FILAS-TABLA* '(1 2 4)) ; datos, titulo, encabezado
(setq *SP:METODOS-TABLA*
  '((GetTextStyle . SetTextStyle) (GetTextHeight . SetTextHeight)
    (GetAlignment . SetAlignment) (GetBackgroundColorNone . SetBackgroundColorNone)))
(setq *SP:COLORES-TABLA* '((GetColor . SetColor) (GetBackgroundColor . SetBackgroundColor)))
;; Propiedades de una cota que reflejan su estilo (para la firma)
(setq *SP:PROPS-COTA*
  '(Arrowhead1Block Arrowhead1Type Arrowhead2Block Arrowhead2Type ArrowheadSize
    CenterMarkSize CenterType DecimalSeparator DimensionLineColor DimensionLineExtend
    DimensionLineWeight DimensionLinetype DimLine1Suppress DimLine2Suppress DimLineInside
    DimTxtDirection ExtensionLineColor ExtensionLineExtend ExtensionLineOffset
    ExtensionLineWeight ExtLine1Linetype ExtLine2Linetype ExtLine1Suppress ExtLine2Suppress
    ExtLineFixedLen ExtLineFixedLenSuppress Fit ForceLineInside FractionFormat
    HorizontalTextPosition LinearScaleFactor PrimaryUnitsPrecision RoundDistance
    ScaleFactor SuppressLeadingZeros SuppressTrailingZeros TextColor TextFill
    TextFillColor TextGap TextHeight TextInside TextInsideAlign TextMovement
    TextOutsideAlign TextPrefix TextSuffix TextStyle ToleranceDisplay UnitsFormat
    VerticalTextPosition))

;;; ---------------- FIRMA DE LA PLANTILLA ----------------
(defun SP:nombre-dict (d o / r)
  (setq r (vl-catch-all-apply 'vla-GetName (list d o)))
  (if (SP:err r) (SP:prop o 'Name) r))

(defun SP:firma+ (cat nom txt)
  (setq *SP:FIRMA* (cons (cons (strcat cat "|" (strcase nom)) (SP:hash txt)) *SP:FIRMA*)))

;; Devuelve una lista (("CAT|NOMBRE" . hash) ...) de todo lo vigilado
(defun SP:firma-plantilla (f / f1 d nom tf b i cs pf s dic)
  (setq *SP:FIRMA* nil)
  ;; tipos de linea
  (if (setq f1 (SP:filtro "TIPOSLINEA"))
    (vlax-for o (vla-get-Linetypes f)
      (if (SP:nombre-ok (setq nom (vla-get-Name o)) f1)
        (SP:firma+ "TIPOLINEA" nom (SP:firma-props o '(Description))))))
  ;; capas
  (if (setq f1 (SP:filtro "CAPAS"))
    (vlax-for o (vla-get-Layers f)
      (if (SP:nombre-ok (setq nom (vla-get-Name o)) f1)
        (SP:firma+ "CAPA" nom
          (strcat (SP:firma-props o (append *SP:PROPS-CAPA* (if *SP:ESTADOS-CAPA* '(LayerOn Freeze Lock))))
                  (SP:txt (SP:transp o)))))))
  ;; estilos de texto
  (if (setq f1 (SP:filtro "TEXTOS"))
    (vlax-for o (vla-get-TextStyles f)
      (if (SP:nombre-ok (setq nom (vla-get-Name o)) f1)
        (progn
          (setq tf nil b nil i nil)
          (vl-catch-all-apply 'vla-GetFont (list o 'tf 'b 'i 'cs 'pf))
          (SP:firma+ "TEXTO" nom
            (strcat (SP:txt tf) (SP:txt b) (SP:txt i) (SP:firma-props o *SP:PROPS-TEXTO*)))))))
  ;; estilos de cota: se leen con una cota temporal (solo en ObjectDBX, no se guarda)
  (if (setq f1 (SP:filtro "COTAS"))
    (progn
      (if *SP:PROPIA*
        (setq d (vl-catch-all-apply 'vla-AddDimRotated
                  (list (vla-get-ModelSpace f) (vlax-3d-point 0 0 0) (vlax-3d-point 1 0 0)
                        (vlax-3d-point 0 1 0) 0.0))))
      (if (SP:err d) (setq d nil))
      (vlax-for o (vla-get-DimStyles f)
        (setq nom (vla-get-Name o))
        (if (and (SP:nombre-ok nom f1) (not (wcmatch nom "*$#")))
          (SP:firma+ "COTA" nom
            (if (and d (not (SP:err (vl-catch-all-apply 'vla-put-StyleName (list d nom)))))
              (SP:firma-props d *SP:PROPS-COTA*)
              "?"))))
      (if d (vl-catch-all-apply 'vla-Delete (list d)))))
  ;; multileader
  (if (and (setq f1 (SP:filtro "MLEADER"))
           (setq dic (SP:item (vla-get-Dictionaries f) "ACAD_MLEADERSTYLE")))
    (vlax-for o dic
      (if (SP:nombre-ok (setq nom (SP:nombre-dict dic o)) f1)
        (SP:firma+ "MLEADER" nom (SP:firma-props o (append *SP:PROPS-ML* *SP:COLORES-ML*))))))
  ;; tablas
  (if (and (setq f1 (SP:filtro "TABLAS"))
           (setq dic (SP:item (vla-get-Dictionaries f) "ACAD_TABLESTYLE")))
    (vlax-for o dic
      (if (SP:nombre-ok (setq nom (SP:nombre-dict dic o)) f1)
        (progn
          (setq s (SP:firma-props o *SP:PROPS-TABLA*))
          (foreach rt *SP:FILAS-TABLA*
            (foreach m (append *SP:METODOS-TABLA* *SP:COLORES-TABLA*)
              (setq s (strcat s (SP:txt (SP:metodo o (car m) (list rt))) "|"))))
          (SP:firma+ "TABLA" nom s)))))
  ;; objetos del recuadro
  (if (and (setq f1 (SP:filtro "OBJETOS"))
           (= (type (setq d (SP:caja-plantilla f))) 'VLA-OBJECT))
    (progn
      (setq d (SP:bbox d))
      (SP:firma+ "CAJA" *SP:CAPA-CAJA* (vl-princ-to-string d))
      (foreach o (SP:objetos-caja (vla-get-ModelSpace f) d f1)
        (SP:firma+ "OBJETO" (vla-get-Handle o)
          (strcat (SP:firma-props o *SP:PROPS-OBJ*) (SP:firma-atributos o))))))
  *SP:FIRMA*)

;; Firma con cache compartida entre dibujos abiertos (una lectura por version)
(defun SP:firma-cache (ruta fecha / c k firma)
  (setq k (strcase ruta) c (vl-bb-ref '*SP:CACHE*))
  (if (and (assoc k c) (equal (cadr (assoc k c)) fecha))
    (caddr (assoc k c))
    (progn
      (if (setq *SP:FUENTE* (SP:abrir-plantilla ruta))
        (progn
          (setq firma (vl-catch-all-apply 'SP:firma-plantilla (list *SP:FUENTE*)))
          (SP:cerrar-plantilla)
          (if (SP:err firma) (setq firma nil))
          (if firma
            (vl-bb-set '*SP:CACHE* (cons (list k fecha firma) (vl-remove (assoc k c) c))))))
      firma)))

;; Diferencias: ((CAT nombre ...) ...) de lo cambiado o nuevo en la plantilla
(defun SP:diferencias (nueva vieja / r p cat nom g)
  (foreach x nueva
    (if (not (equal (cdr x) (cdr (assoc (car x) vieja))))
      (progn
        (setq p   (vl-string-search "|" (car x))
              cat (substr (car x) 1 p)
              nom (strcat (substr (car x) (+ p 2)) (if (assoc (car x) vieja) "" " (nuevo)")))
        (if (setq g (assoc cat r))
          (setq r (subst (append g (list nom)) g r))
          (setq r (cons (list cat nom) r))))))
  (foreach x vieja
    (if (not (assoc (car x) nueva))
      (progn
        (setq p   (vl-string-search "|" (car x))
              cat (substr (car x) 1 p)
              nom (strcat (substr (car x) (+ p 2)) " (eliminado)"))
        (if (setq g (assoc cat r))
          (setq r (subst (append g (list nom)) g r))
          (setq r (cons (list cat nom) r))))))
  (reverse r))

;; Quita de una firma lo del recuadro (si el dibujo no tiene recuadro)
(defun SP:sin-caja (firma)
  (vl-remove-if '(lambda (x) (wcmatch (car x) "OBJETO|*,CAJA|*")) firma))

;;; ---------------- 1. TIPOS DE LINEA ----------------
(defun SP:sync-tiposlinea (fuente doc / f dcol nom)
  (setq f (SP:filtro "TIPOSLINEA") dcol (vla-get-Linetypes doc))
  (if (and f (SP:crear-p))
    (vlax-for s (vla-get-Linetypes fuente)
      (setq nom (vla-get-Name s))
      (if (and (SP:nombre-ok nom f)
               (not (member (strcase nom) '("BYLAYER" "BYBLOCK" "CONTINUOUS")))
               (not (SP:item dcol nom)))
        (SP:log "TIPOLINEA" nom (if (SP:clonar fuente (list s) dcol) "CREADO" "ERROR"))))))

;;; ---------------- 2. CAPAS ----------------
(defun SP:sync-capas (fuente doc / f dcol nom dl n)
  (setq f (SP:filtro "CAPAS") dcol (vla-get-Layers doc))
  (if f
    (vlax-for sl (vla-get-Layers fuente)
      (setq nom (vla-get-Name sl))
      (if (SP:nombre-ok nom f)
        (cond
          ((and (setq dl (SP:item dcol nom)) (not (SP:actualizar-p))) nil)
          (dl
           (setq n 0)
           (if (SP:copiar-color sl dl 'TrueColor) (setq n (1+ n)))
           (setq n (+ n (SP:copiar-props sl dl
                          (append (cdr *SP:PROPS-CAPA*)
                                  (if *SP:ESTADOS-CAPA* '(LayerOn Freeze Lock))))))
           (if (SP:copiar-transp sl dl) (setq n (1+ n)))
           (if (> n 0) (SP:log "CAPA" nom "ACTUALIZADO")))
          ((SP:crear-p)
           (SP:log "CAPA" nom (if (SP:clonar fuente (list sl) dcol) "CREADO" "ERROR"))))))))

;;; ---------------- 3. ESTILOS DE TEXTO ----------------
(defun SP:sync-texto1 (ss ds / tf b i cs pf tf2 b2 i2 cs2 pf2 n)
  (setq n 0)
  (vla-GetFont ss 'tf 'b 'i 'cs 'pf)
  (vla-GetFont ds 'tf2 'b2 'i2 'cs2 'pf2)
  (if (/= tf "")
    (if (not (and (= (strcase tf) (strcase tf2)) (equal b b2) (equal i i2)))
      (progn (vla-SetFont ds tf b i cs pf) (setq n (1+ n))))
    (progn
      (if (/= tf2 "") (progn (vla-SetFont ds "" :vlax-false :vlax-false 0 0) (setq n (1+ n))))
      (setq n (+ n (SP:copiar-props ss ds '(FontFile BigFontFile))))))
  (+ n (SP:copiar-props ss ds '(Height Width ObliqueAngle TextGenerationFlag))))

(defun SP:sync-textos (fuente doc / f dcol nom ds r)
  (setq f (SP:filtro "TEXTOS") dcol (vla-get-TextStyles doc))
  (if f
    (vlax-for ss (vla-get-TextStyles fuente)
      (setq nom (vla-get-Name ss))
      (if (SP:nombre-ok nom f)
        (cond
          ((and (setq ds (SP:item dcol nom)) (not (SP:actualizar-p))) nil)
          (ds
           (setq r (vl-catch-all-apply 'SP:sync-texto1 (list ss ds)))
           (cond ((SP:err r) (SP:log "TEXTO" nom "ERROR"))
                 ((> r 0) (SP:log "TEXTO" nom "ACTUALIZADO"))))
          ((SP:crear-p)
           (SP:log "TEXTO" nom (if (SP:clonar fuente (list ss) dcol) "CREADO" "ERROR"))))))))

;;; ---------------- 4. ESTILOS DE COTA ----------------
;; Trae una copia SPLTMP_<nom> (renombra un momento en la plantilla, que no se guarda)
(defun SP:copia-temporal (fuente so dcol nom / tmp ok)
  (setq tmp (strcat "SPLTMP_" nom))
  (if (SP:item dcol tmp) (vl-catch-all-apply 'vla-Delete (list (SP:item dcol tmp))))
  (if (not (SP:err (vl-catch-all-apply 'vla-put-Name (list so tmp))))
    (progn
      (setq ok (SP:clonar fuente (list so) dcol))
      (vl-catch-all-apply 'vla-put-Name (list so nom))
      (if ok (SP:item dcol tmp)))))

(defun SP:dxf-sin (o quitar / e)
  (setq e (if o (vl-catch-all-apply 'vlax-vla-object->ename (list o))))
  (if (and e (not (SP:err e)))
    (vl-remove-if '(lambda (g) (member (car g) quitar)) (entget e))))

(defun SP:sync-cotas (fuente doc / f sc dc noms so do to quitar)
  (setq f (SP:filtro "COTAS") sc (vla-get-DimStyles fuente) dc (vla-get-DimStyles doc)
        quitar '(-1 0 105 102 330 360 100 2 70))
  (if f
    (progn
      (vlax-for o sc (setq noms (cons (vla-get-Name o) noms)))
      (foreach nom (reverse noms)
        (if (SP:nombre-ok nom f)
          (progn
            (setq so (SP:item sc nom) do (SP:item dc nom))
            (cond
              ((null do)
               (if (SP:crear-p)
                 (SP:log "COTA" nom (if (SP:clonar fuente (list so) dc) "CREADO" "ERROR"))))
              ((not (SP:actualizar-p)) nil)
              ((null (setq to (SP:copia-temporal fuente so dc nom)))
               (SP:log "COTA" nom "ERROR (cierre la plantilla si esta abierta)"))
              (T
               (if (not (equal (SP:dxf-sin do quitar) (SP:dxf-sin to quitar) 1e-8))
                 (if (entmod (append
                               (vl-remove-if-not '(lambda (g) (member (car g) quitar))
                                                 (entget (vlax-vla-object->ename do)))
                               (SP:dxf-sin to quitar)))
                   (progn
                     (setq *SP:COTAS-CAMB* (cons (strcase nom) *SP:COTAS-CAMB*))
                     (SP:log "COTA" nom "ACTUALIZADO"))
                   (SP:log "COTA" nom "ERROR (entmod)")))
               (vl-catch-all-apply 'vla-Delete (list to))))))))))

;;; ---------------- 5. MULTILEADER ----------------
(defun SP:sync-ml1 (ss ds / n)
  (setq n (SP:copiar-props ss ds *SP:PROPS-ML*))
  (foreach p *SP:COLORES-ML* (if (SP:copiar-color ss ds p) (setq n (1+ n))))
  n)

;;; ---------------- 6. TABLAS ----------------
(defun SP:sync-tabla1 (ss ds / n a)
  (setq n (SP:copiar-props ss ds *SP:PROPS-TABLA*))
  (foreach rt *SP:FILAS-TABLA*
    (foreach m *SP:METODOS-TABLA*
      (setq a (SP:metodo ss (car m) (list rt)))
      (if (and (not (eq a '*SP:ERR*))
               (/= (SP:txt a) (SP:txt (SP:metodo ds (car m) (list rt))))
               (not (eq (SP:metodo ds (cdr m) (list rt a)) '*SP:ERR*)))
        (setq n (1+ n))))
    (foreach m *SP:COLORES-TABLA*
      (setq a (SP:metodo ss (car m) (list rt)))
      (if (and (= (type a) 'VLA-OBJECT)
               (/= (SP:txt a) (SP:txt (SP:metodo ds (car m) (list rt))))
               (not (eq (SP:metodo ds (cdr m) (list rt (SP:color-nuevo a))) '*SP:ERR*)))
        (setq n (1+ n)))))
  n)

;;; Estilos en diccionario: se actualizan EN SU SITIO (los objetos no se tocan)
(defun SP:sync-dict (fuente doc cat clave fn / f sd dd ds r nom)
  (setq f (SP:filtro cat))
  (if (and f
           (setq sd (SP:item (vla-get-Dictionaries fuente) clave))
           (setq dd (SP:item (vla-get-Dictionaries doc) clave)))
    (vlax-for so sd
      (setq nom (SP:nombre-dict sd so))
      (if (SP:nombre-ok nom f)
        (cond
          ((and (setq ds (SP:item dd nom)) (not (SP:actualizar-p))) nil)
          (ds
           (setq r (vl-catch-all-apply fn (list so ds)))
           (cond ((SP:err r) (SP:log cat nom (strcat "ERROR: " (vl-catch-all-error-message r))))
                 ((> r 0) (SP:log cat nom "ACTUALIZADO"))))
          ((SP:crear-p)
           (SP:log cat nom (if (SP:clonar fuente (list so) dd) "CREADO" "ERROR"))))))))

;;; ---------------- 7. OBJETOS DEL RECUADRO (_LAYSINC) ----------------
;;; La plantilla y el dibujo tienen cada uno UN recuadro (polilinea cerrada
;;; en la capa *SP:CAPA-CAJA*) en el espacio modelo. Los objetos que estan
;;; dentro del recuadro de la plantilla se copian dentro del recuadro del
;;; dibujo, alineados por la esquina inferior izquierda. Cada copia lleva
;;; una marca (xdata) con el handle de su origen: asi la siguiente
;;; sincronizacion sabe cual actualizar. Los objetos propios del dibujo
;;; (sin marca) nunca se tocan.
(setq *SP:PROPS-OBJ*
  '(ObjectName Layer TrueColor Linetype LinetypeScale Lineweight Coordinates
    InsertionPoint StartPoint EndPoint Center Radius Normal TextString Height
    Rotation StyleName Name XScaleFactor YScaleFactor PatternName PatternScale
    PatternAngle Area Length Measurement Closed ConstantWidth Elevation Width
    AttachmentPoint TextOverride))

(defun SP:bbox (o / a b r)
  (setq r (vl-catch-all-apply 'vla-GetBoundingBox (list o 'a 'b)))
  (if (not (SP:err r)) (list (vlax-safearray->list a) (vlax-safearray->list b))))

(defun SP:es-caja-p (o)
  (and (= (strcase (cond ((SP:prop o 'Layer)) (""))) (strcase *SP:CAPA-CAJA*))
       (= (SP:prop o 'ObjectName) "AcDbPolyline")
       (= (SP:prop o 'Closed) :vlax-true)))

;; Recuadros en un espacio modelo (plantilla)
(defun SP:cajas-ms (ms / l)
  (vlax-for o ms (if (SP:es-caja-p o) (setq l (cons o l))))
  l)

;; Recuadros en el espacio modelo del dibujo actual (rapido, con SSGET)
(defun SP:cajas-dibujo (/ ss i l)
  (if (setq ss (ssget "_X" (list '(0 . "LWPOLYLINE") (cons 8 (SP:esc *SP:CAPA-CAJA*))
                                 '(410 . "Model") '(-4 . "&=") '(70 . 1))))
    (repeat (setq i (sslength ss))
      (setq l (cons (vlax-ename->vla-object (ssname ss (setq i (1- i)))) l))))
  l)

(defun SP:dentro-p (bb caja / tol)
  (setq tol 1e-6)
  (if (= (strcase *SP:CAJA-CRITERIO*) "CRUCE")
    (and (<= (car (car bb)) (+ (car (cadr caja)) tol)) (>= (car (cadr bb)) (- (car (car caja)) tol))
         (<= (cadr (car bb)) (+ (cadr (cadr caja)) tol)) (>= (cadr (cadr bb)) (- (cadr (car caja)) tol)))
    (and (>= (car (car bb)) (- (car (car caja)) tol)) (>= (cadr (car bb)) (- (cadr (car caja)) tol))
         (<= (car (cadr bb)) (+ (car (cadr caja)) tol)) (<= (cadr (cadr bb)) (+ (cadr (cadr caja)) tol)))))

;; Objetos de la plantilla dentro de su recuadro (filtrados por capa)
(defun SP:objetos-caja (ms caja filtro / l bb)
  (vlax-for o ms
    (if (and (not (SP:es-caja-p o))
             (wcmatch (strcase (cond ((SP:prop o 'Layer)) (""))) (strcase filtro))
             (setq bb (SP:bbox o))
             (SP:dentro-p bb caja))
      (setq l (cons o l))))
  (reverse l))

;; Objetos del dibujo actual dentro de su recuadro (enames), sin el recuadro
;; ni nada de la capa del recuadro
(defun SP:objetos-dentro-dibujo (caja / ss i e o bb l)
  (if (setq ss (ssget "_X" (list '(410 . "Model") '(-4 . "<NOT") (cons 8 (SP:esc *SP:CAPA-CAJA*)) '(-4 . "NOT>"))))
    (repeat (setq i (sslength ss))
      (setq e (ssname ss (setq i (1- i))) o (vlax-ename->vla-object e))
      (if (and (setq bb (SP:bbox o)) (SP:dentro-p bb caja))
        (setq l (cons e l)))))
  l)

;; Unico recuadro de la plantilla, o un texto con el problema
(defun SP:caja-plantilla (fuente / l)
  (setq l (SP:cajas-ms (vla-get-ModelSpace fuente)))
  (cond ((null l) "la plantilla no tiene recuadro")
        ((cdr l) (strcat "la plantilla tiene " (itoa (length l)) " recuadros (debe ser unico)"))
        (T (car l))))

(defun SP:firma-atributos (o)
  (if (= (SP:prop o 'HasAttributes) :vlax-true)
    (apply 'strcat (mapcar '(lambda (a) (strcat (vla-get-TagString a) "=" (vla-get-TextString a) ";"))
                           (vlax-invoke o 'GetAttributes)))
    ""))

;; Identificador de la plantilla en las marcas (nombre del archivo, sin ruta)
(defun SP:id-plantilla (ruta) (strcase (vl-filename-base ruta)))

;; Objetos del dibujo marcados como traidos de ESTA plantilla (enames).
;; Las marcas sin identificador (v3) se aceptan.
(defun SP:marcados (id / ss i e v l)
  (if (setq ss (ssget "_X" (list '(410 . "Model") (list -3 (list *SP:APP*)))))
    (repeat (setq i (sslength ss))
      (setq e (ssname ss (setq i (1- i)))
            v (mapcar 'cdr (vl-remove-if-not '(lambda (g) (= (car g) 1000))
                             (cdr (cadr (assoc -3 (entget e (list *SP:APP*))))))))
      (if (and (car v) (or (null (cadr v)) (= (cadr v) id)))
        (setq l (cons e l)))))
  l)

;; DXF de una entidad (y sus atributos) sin datos que cambian entre copias
(defun SP:limpiar-dxf (ed)
  (vl-remove-if '(lambda (g) (or (member (car g) '(-1 5 330 102 360))
                                 (and (= (car g) 2) (wcmatch (cdr g) "`**"))))
                ed))

(defun SP:dxf-ent (e / l q)
  (setq l (list (SP:limpiar-dxf (entget e))))
  (if (= 1 (cdr (assoc 66 (entget e))))
    (progn
      (setq q (entnext e))
      (while (and q (/= (cdr (assoc 0 (entget q))) "SEQEND"))
        (setq l (cons (SP:limpiar-dxf (entget q)) l) q (entnext q)))))
  l)

(defun SP:borrar (e)
  (not (SP:err (vl-catch-all-apply 'vla-Delete (list (vlax-ename->vla-object e))))))

;; Copia una lista de objetos de la plantilla en un solo paso (conserva las
;; relaciones entre ellos: cotas asociativas, sombreados, grupos). Devuelve
;; ((origen . copia) ...); si la copia en bloque no cuadra, copia uno a uno.
(defun SP:copiar-lista (fuente l ms / r ok)
  (if l
    (progn
      (setq r (vl-catch-all-apply 'vlax-invoke (list fuente 'CopyObjects l ms)))
      (setq ok (and (not (SP:err r)) (= (length r) (length l))
                    (vl-every '(lambda (a b) (= (vla-get-ObjectName a) (vla-get-ObjectName b))) l r)))
      (if (and (not ok) (not (SP:err r)) (listp r))
        (foreach x r (vl-catch-all-apply 'vla-Delete (list x))))
      (if ok
        (mapcar 'cons l r)
        (mapcar '(lambda (o / x)
                   (setq x (vl-catch-all-apply 'vlax-invoke (list fuente 'CopyObjects (list o) ms)))
                   (cons o (if (or (SP:err x) (null x)) nil (car x))))
                l)))))

;; Primera vez: preguntar si se pega el contenido del recuadro.
;; Devuelve T para pegar. La respuesta queda guardada en el dibujo
;; (ldata "OBJETOS" = "SI"/"NO"); SPLOBJETOS la cambia.
(defun SP:confirmar-objetos (n previos actuales / d)
  (setq d (vlax-ldata-get *SP:DICC* "OBJETOS"))
  (cond
    ((= d "SI") T)
    ((= d "NO") nil)
    (previos (vlax-ldata-put *SP:DICC* "OBJETOS" "SI") T) ; ya se habia pegado antes
    ((or *SP:SIN-PREGUNTAR* (/= 0 (logand (getvar "CMDACTIVE") 4))) ; lote / script
     (setq *SP:PENDIENTE* T)
     nil)
    (T
     (initget "Si No")
     (setq d (getkword (strcat "\nEl recuadro " *SP:CAPA-CAJA* " de la plantilla tiene " (itoa n) " objetos."
                               (if (> actuales 0)
                                 (strcat " Se REEMPLAZARA todo el contenido del recuadro de este dibujo ("
                                         (itoa actuales) " objetos actuales).")
                                 "")
                               " Pegar una copia en el recuadro de este dibujo? [Si/No] <Si>: ")))
     (setq d (if (= d "No") "NO" "SI"))
     (vlax-ldata-put *SP:DICC* "OBJETOS" d)
     (= d "SI"))))

(defun SP:sync-objetos (fuente doc / f cs cd caja-s caja-d desp ms id objs marc clave
                                    dentro nuevo nA nB nE)
  (setq f (SP:filtro "OBJETOS") nA 0 nB 0 nE 0 *SP:PENDIENTE* nil)
  (if (and f (setq cd (SP:cajas-dibujo)))   ; sin recuadro en el dibujo: no se hace nada
    (cond
      ((cdr cd)
       (SP:log "OBJETOS" *SP:CAPA-CAJA* (strcat "ERROR: el dibujo tiene " (itoa (length cd)) " recuadros (debe ser unico)")))
      ((= (type (setq cs (SP:caja-plantilla fuente))) 'STR)
       (SP:log "OBJETOS" *SP:CAPA-CAJA* (strcat "OMITIDO: " cs)))
      (T
       (setq caja-s (SP:bbox cs) caja-d (SP:bbox (car cd))
             id     (SP:id-plantilla *SP:RUTA-ACT*)
             marc   (SP:marcados id)
             ;; huella rapida: version de la plantilla + posicion de ambos recuadros
             ;; + cantidad de objetos traidos + filtro de capas
             clave  (list (vl-file-systime *SP:RUTA-ACT*) caja-s caja-d (length marc) f
                          (if *SP:CAJA-ESTRICTA* (vla-get-Count (vla-get-ModelSpace doc)) -1)))
       (cond
         ;; nada cambio: no se toca nada (rapido)
         ((and marc (not *SP:FORZAR*) (equal clave (vlax-ldata-get *SP:DICC* "CAJA-SYNC") 1e-8))
          (SP:log "OBJETOS" "recuadro" (strcat "SIN CAMBIOS: " (itoa (length marc)) " objetos al dia")))
         (T
          (setq objs (SP:objetos-caja (vla-get-ModelSpace fuente) caja-s f))
          (cond
            ((and (null objs) (null marc))
             (SP:log "OBJETOS" *SP:CAPA-CAJA* "OMITIDO: el recuadro de la plantilla esta vacio"))
            ((not (SP:confirmar-objetos (length objs) marc
                    (if *SP:CAJA-ESTRICTA* (length (setq dentro (SP:objetos-dentro-dibujo caja-d))) 0)))
             (SP:log "OBJETOS" *SP:CAPA-CAJA*
               (if *SP:PENDIENTE*
                 "PENDIENTE: abra el dibujo y ejecute SPL para confirmar el pegado"
                 "OMITIDO: se eligio no pegar el contenido (SPLOBJETOS para cambiarlo)")))
            (T
             (if (not (equal (mapcar '- (cadr caja-s) (car caja-s)) (mapcar '- (cadr caja-d) (car caja-d)) 1e-3))
               (SP:log "OBJETOS" *SP:CAPA-CAJA* "AVISO: los recuadros tienen distinto tamano; se alinean por la esquina inferior izquierda"))
             ;; 1. borrar lo anterior: todo lo que esta dentro del recuadro (estricto)
             ;;    y ademas todo lo traido antes (aunque se haya movido fuera)
             (foreach e marc (if (not (member e dentro)) (setq dentro (cons e dentro))))
             (foreach e (if *SP:CAJA-ESTRICTA* dentro marc)
               (if (SP:borrar e) (setq nB (1+ nB)) (setq nE (1+ nE))))
             ;; 2. copiar la version actual completa en un solo paso
             (setq desp (mapcar '- (car caja-d) (car caja-s)) ms (vla-get-ModelSpace doc))
             (regapp *SP:APP*)
             (foreach p (SP:copiar-lista fuente objs ms)
               (if (setq nuevo (cdr p))
                 (progn
                   (vla-Move nuevo (vlax-3d-point 0 0 0) (vlax-3d-point desp))
                   (SP:marcar nuevo (vla-get-Handle (car p)) id)
                   (setq nA (1+ nA)))
                 (setq nE (1+ nE))))
             (if (= nE 0)
               (vlax-ldata-put *SP:DICC* "CAJA-SYNC"
                 (list (car clave) caja-s caja-d nA f
                       (if *SP:CAJA-ESTRICTA* (vla-get-Count (vla-get-ModelSpace doc)) -1))))
             (SP:log "OBJETOS" "recuadro"
               (strcat (if (> nE 0) "ERROR en parte: " "ACTUALIZADO: ")
                       "contenido reemplazado (" (itoa nB) " anteriores borrados, "
                       (itoa nA) " copiados de la plantilla"
                       (if (> nE 0) (strcat ", " (itoa nE) " con error" ) "") ")"))))))))))

;; Capas bloqueadas: desbloquear durante la copia de objetos y restaurar
(defun SP:desbloquear (doc / l)
  (vlax-for c (vla-get-Layers doc)
    (if (and (= (vla-get-Lock c) :vlax-true)
             (not (SP:err (vl-catch-all-apply 'vla-put-Lock (list c :vlax-false)))))
      (setq l (cons c l))))
  l)

(defun SP:rebloquear (l)
  (foreach c l (vl-catch-all-apply 'vla-put-Lock (list c :vlax-true))))

;;; ---------------- REPORTE / LOG ----------------
(defun SP:reporte (ruta / l n f arch)
  (setq l (mapcar '(lambda (x) (strcat "  " (car x) " | " (cadr x) " | " (caddr x)))
                  (reverse *SP:LOG*)))
  (princ (strcat "\n===== SyncPlantilla " *SP:VERSION* " =====\n Plantilla: " ruta
                 "\n Modo: " *SP:MODO-ACT*))
  (if (null l) (princ "\n  Todo estaba al dia."))
  (setq n 0)
  (foreach x l (if (< n 30) (princ (strcat "\n" x))) (setq n (1+ n)))
  (if (> n 30) (princ (strcat "\n  ... y " (itoa (- n 30)) " mas (ver log)")))
  (if (and *SP:ESCRIBIR-LOG* l (= (getvar "DWGTITLED") 1))
    (progn
      (setq arch (strcat (getvar "DWGPREFIX") (vl-filename-base (getvar "DWGNAME")) "_SyncPlantilla.log"))
      (if (setq f (open arch "a"))
        (progn
          (write-line (strcat "===== " (SP:ahora) "  " ruta "  modo " *SP:MODO-ACT*) f)
          (foreach x l (write-line x f))
          (close f)
          (princ (strcat "\n Log: " arch))))))
  (princ "\n=========================================="))

;;; ---------------- NUCLEO ----------------
(defun SP:sync (ruta / *error* doc ce r ok firma)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (defun *error* (m)
    (SP:cerrar-plantilla)
    (vl-catch-all-apply 'vla-EndUndoMark (list doc))
    (if ce (setvar "CMDECHO" ce))
    (if (not (wcmatch (strcase m) "*CANCEL*,*QUIT*,*EXIT*"))
      (princ (strcat "\nSyncPlantilla error: " m)))
    (princ))
  (setq *SP:LOG* nil *SP:COTAS-CAMB* nil *SP:MODO-ACT* (SP:modo) *SP:RUTA-ACT* ruta)
  (cond
    ((not (findfile ruta)) (princ (strcat "\nSyncPlantilla: no existe " ruta)))
    ((= (strcase (vla-get-FullName doc)) (strcase ruta))
     (princ "\nSyncPlantilla: el dibujo actual ES la plantilla."))
    ((null (setq *SP:FUENTE* (SP:abrir-plantilla ruta)))
     (princ (strcat "\nSyncPlantilla: no se pudo leer la plantilla " ruta)))
    (T
     (setq ce (getvar "CMDECHO"))
     (setvar "CMDECHO" 0)
     (vla-StartUndoMark doc)
     (foreach paso
       (list
         (cons "TIPOSLINEA" 'SP:sync-tiposlinea)
         (cons "CAPAS"      'SP:sync-capas)
         (cons "TEXTOS"     'SP:sync-textos)
         (cons "COTAS"      'SP:sync-cotas)
         (cons "MLEADER"    '(lambda (s d) (SP:sync-dict s d "MLEADER" "ACAD_MLEADERSTYLE" 'SP:sync-ml1)))
         (cons "TABLAS"     '(lambda (s d) (SP:sync-dict s d "TABLAS" "ACAD_TABLESTYLE" 'SP:sync-tabla1)))
         (cons "OBJETOS"    '(lambda (s d / bl e)
                               (setq bl (SP:desbloquear d)
                                     e  (vl-catch-all-apply 'SP:sync-objetos (list s d)))
                               (SP:rebloquear bl)
                               (if (SP:err e)
                                 (SP:log "OBJETOS" "(proceso)" (strcat "ERROR: " (vl-catch-all-error-message e)))))))
       (setq r (vl-catch-all-apply (cdr paso) (list *SP:FUENTE* doc)))
       (if (SP:err r)
         (SP:log (car paso) "(proceso)" (strcat "ERROR: " (vl-catch-all-error-message r)))))
     ;; firma de la version sincronizada (base para los avisos)
     (setq firma (vl-catch-all-apply 'SP:firma-plantilla (list *SP:FUENTE*)))
     (SP:cerrar-plantilla)
     (if (member (strcase (getvar "DIMSTYLE")) *SP:COTAS-CAMB*)
       (vl-catch-all-apply 'vla-put-ActiveDimStyle
         (list doc (vla-Item (vla-get-DimStyles doc) (getvar "DIMSTYLE")))))
     (if (vl-some '(lambda (x) (and (member (car x) '("TEXTO" "COTA" "MLEADER" "TABLAS"))
                                    (wcmatch (caddr x) "ACTUALIZADO*")))
                  *SP:LOG*)
       (vla-Regen doc acActiveViewport))
     (vla-EndUndoMark doc)
     (setvar "CMDECHO" ce)
     (vlax-ldata-put *SP:DICC* "RUTA" ruta)
     (vlax-ldata-put *SP:DICC* "FECHA" (vl-file-systime ruta))
     (vlax-ldata-put *SP:DICC* "ULTIMA" (SP:ahora))
     (if (and firma (not (SP:err firma))) (vlax-ldata-put *SP:DICC* "FIRMA" firma))
     (setq *SP:ESTADO* nil)
     (SP:reporte ruta)
     (setq ok T)))
  ok)

;;; ---------------- AVISOS ----------------
(defun SP:primeros (l n / r)
  (repeat (min n (length l)) (setq r (cons (car l) r) l (cdr l)))
  (reverse r))

(defun SP:avisar (ruta dif / msg n)
  (setq msg (strcat "La plantilla vinculada tiene cambios:\n" ruta "\n"))
  (if (listp dif)
    (foreach g dif
      (setq n (length (cdr g)))
      (setq msg (strcat msg "\n"
                  (cond
                    ((= (car g) "OBJETO") (strcat "OBJETOS DEL RECUADRO: " (itoa n) " cambios"))
                    ((= (car g) "CAJA") "RECUADRO de la plantilla: cambio de posicion o tamano")
                    (T (strcat (car g) " (" (itoa n) "): "
                         (apply 'strcat (mapcar '(lambda (s) (strcat s "  "))
                                                (if (> n 8) (append (SP:primeros (cdr g) 8) '("...")) (cdr g))))))))))
    (setq msg (strcat msg "\n(sin detalle: este dibujo no tiene un registro previo de la plantilla)")))
  (setq msg (strcat msg "\n\nEjecute SPL para actualizar este dibujo."))
  (princ (strcat "\n** SyncPlantilla ** " (vl-string-translate "\n" " " msg)))
  (if *SP:ALERTA* (alert msg)))

;; manual = T: siempre informa. nil: solo avisa si hay cambios.
(defun SP:verificar (manual / ruta fecha firma vieja dif)
  (setq ruta (vlax-ldata-get *SP:DICC* "RUTA"))
  (cond
    ((null ruta) (if manual (princ "\nEste dibujo no tiene plantilla vinculada (use SPL).")))
    ((null (setq fecha (vl-file-systime ruta)))
     (if manual (princ (strcat "\nNo se encuentra la plantilla: " ruta))))
    ((equal fecha (vlax-ldata-get *SP:DICC* "FECHA"))
     (if manual (princ "\nEl dibujo esta al dia con la plantilla.")))
    ;; esta version ya se reviso en la sesion: solo recordatorio
    ((and (not manual) (equal fecha (car *SP:ESTADO*)))
     (if (and (cadr *SP:ESTADO*) (> (- (SP:seg) *SP:ULT-REC*) *SP:RECORDATORIO*))
       (progn
         (setq *SP:ULT-REC* (SP:seg))
         (princ "\n** SyncPlantilla: la plantilla tiene cambios pendientes. Ejecute SPL. **"))))
    (T
     (setq firma (SP:firma-cache ruta fecha)
           vieja (vlax-ldata-get *SP:DICC* "FIRMA"))
     (if (or (null (SP:cajas-dibujo)) (= (vlax-ldata-get *SP:DICC* "OBJETOS") "NO"))
       (setq firma (SP:sin-caja firma) vieja (SP:sin-caja vieja)))
     (setq dif (if (and firma vieja) (SP:diferencias firma vieja) 'SINDETALLE))
     (setq *SP:ESTADO* (list fecha dif) *SP:ULT-REC* (SP:seg))
     (cond
       (dif (SP:avisar ruta dif))
       (manual (princ "\nLa plantilla se guardo, pero sin cambios en capas ni estilos.")))))
  (princ))

;; Reactor: al terminar cada comando, como maximo cada *SP:INTERVALO* s
(defun SP:cb-comando (r a)
  (if (and *SP:AVISOS*
           (not (wcmatch (strcase (car a)) "SPL*"))
           (= 0 (logand (getvar "CMDACTIVE") 4))      ; no durante scripts
           (or (null *SP:ULT-REV*) (> (- (SP:seg) *SP:ULT-REV*) *SP:INTERVALO*)))
    (progn
      (setq *SP:ULT-REV* (SP:seg))
      (vl-catch-all-apply 'SP:verificar (list nil)))))

(defun SP:ACTIVAR-AVISOS ()
  (if (null *SP:REACTOR*)
    (setq *SP:REACTOR* (vlr-command-reactor "SyncPlantilla" '((:vlr-commandEnded . SP:cb-comando)))))
  (setq *SP:ULT-REV* (SP:seg))
  (if (and *SP:AVISOS* (= 0 (logand (getvar "CMDACTIVE") 4)))
    (vl-catch-all-apply 'SP:verificar (list nil)))
  (princ))

;;; ---------------- COMANDOS ----------------
(defun SP:pedir-plantilla (def)
  (getfiled "Seleccione el DWG plantilla (maestro)"
            (if def def (getvar "DWGPREFIX")) "dwg;dwt" 0))

(defun c:SPL (/ ruta)
  (setq ruta (vlax-ldata-get *SP:DICC* "RUTA"))
  (if (and ruta (not (findfile ruta)))
    (progn (princ (strcat "\nNo se encuentra la plantilla vinculada: " ruta))
           (setq ruta nil)))
  (if (null ruta) (setq ruta (SP:pedir-plantilla (vlax-ldata-get *SP:DICC* "RUTA"))))
  (if ruta (SP:sync ruta))
  (princ))

(defun c:SPLREV () (SP:verificar T))

;; Modo de sincronizacion de ESTE dibujo (se guarda en el DWG)
(defun c:SPLMODO (/ m)
  (princ (strcat "\nModo actual: " (SP:modo)
    "\n  Actualizar = actualiza lo que tiene el mismo nombre y agrega lo que falta (no borra)"
    "\n  Agregar    = solo agrega lo que falta"
    "\n  Existentes = solo actualiza lo que ya existe"
    "\n  (Los modos son para capas y estilos. El recuadro siempre se copia fiel a la plantilla.)"))
  (initget "Actualizar Agregar Existentes")
  (if (setq m (getkword "\nModo [Actualizar/Agregar/Existentes] <actual>: "))
    (progn
      (vlax-ldata-put *SP:DICC* "MODO" (strcase m))
      (princ (strcat "\nModo de este dibujo: " (strcase m) ". Se aplica en el proximo SPL."))))
  (princ))

;; Fuerza el reemplazo del recuadro aunque nada parezca haber cambiado
;; (por ejemplo, si se editaron o borraron a mano objetos traidos)
(defun c:SPLRECARGA ()
  (setq *SP:FORZAR* T)
  (vl-catch-all-apply 'c:SPL nil)
  (setq *SP:FORZAR* nil)
  (princ))

;; Cambia la decision de pegar (o no) el contenido del recuadro en este dibujo
(defun c:SPLOBJETOS (/ d)
  (princ (strcat "\nPegar objetos del recuadro en este dibujo: "
                 (cond ((vlax-ldata-get *SP:DICC* "OBJETOS")) ("sin decidir (se pregunta en el proximo SPL)"))))
  (initget "Si No Preguntar")
  (if (setq d (getkword "\nPegar el contenido del recuadro? [Si/No/Preguntar] <actual>: "))
    (progn
      (if (= d "Preguntar")
        (vlax-ldata-delete *SP:DICC* "OBJETOS")
        (vlax-ldata-put *SP:DICC* "OBJETOS" (strcase d)))
      (setq *SP:ESTADO* nil)
      (princ (strcat "\nListo: " (if (= d "Preguntar") "se preguntara en el proximo SPL" (strcase d))
                     ". Se aplica en el proximo SPL."))))
  (princ))

;; Quita la marca de origen a los objetos elegidos: dejan de sincronizarse
(defun c:SPLSOLTAR (/ ss i n e)
  (setq n 0)
  (princ "\nSeleccione objetos traidos de la plantilla que ya no deben sincronizarse:")
  (if (setq ss (ssget (list (list -3 (list *SP:APP*)))))
    (repeat (setq i (sslength ss))
      (setq e (ssname ss (setq i (1- i))))
      (if (entmod (append (entget e) (list (list -3 (list *SP:APP*))))) (setq n (1+ n)))))
  (princ (strcat "\n" (itoa n) " objetos liberados (ya no se actualizan con SPL)."))
  (princ))

;; Dibuja el recuadro de sincronizacion (unico) en la capa *SP:CAPA-CAJA*
(defun c:SPLCAJA (/ doc capa p1 p2 pl)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
  (cond
    ((SP:cajas-dibujo)
     (princ (strcat "\nYa existe un recuadro en la capa " *SP:CAPA-CAJA*
                    ". Debe ser unico: muevalo o estirelo en lugar de crear otro.")))
    ((and (setq p1 (getpoint "\nPrimera esquina del recuadro de sincronizacion: "))
          (setq p2 (getcorner p1 "\nEsquina opuesta: ")))
     (setq p1 (trans p1 1 0) p2 (trans p2 1 0))
     (if (null (SP:item (vla-get-Layers doc) *SP:CAPA-CAJA*))
       (progn
         (setq capa (vla-Add (vla-get-Layers doc) *SP:CAPA-CAJA*))
         (vla-put-Color capa 6)
         (vla-put-Plottable capa :vlax-false)
         (vl-catch-all-apply 'vla-put-Description (list capa "Recuadro de SyncPlantilla"))))
     (setq pl (vlax-invoke (vla-get-ModelSpace doc) 'AddLightWeightPolyline
                (list (car p1) (cadr p1) (car p2) (cadr p1) (car p2) (cadr p2) (car p1) (cadr p2))))
     (vla-put-Closed pl :vlax-true)
     (vla-put-Layer pl *SP:CAPA-CAJA*)
     (princ (strcat "\nRecuadro creado en la capa " *SP:CAPA-CAJA* " (no se imprime)."))))
  (princ))

(defun c:SPLAVISO ()
  (setq *SP:AVISOS* (not *SP:AVISOS*))
  (if (and *SP:AVISOS* (null *SP:REACTOR*)) (SP:ACTIVAR-AVISOS))
  (princ (strcat "\nAvisos de SyncPlantilla: " (if *SP:AVISOS* "ACTIVADOS" "DESACTIVADOS")
                 " (este dibujo, esta sesion)."))
  (princ))

(defun c:SPLRUTA (/ ruta)
  (if (setq ruta (SP:pedir-plantilla (vlax-ldata-get *SP:DICC* "RUTA")))
    (SP:sync ruta))
  (princ))

(defun c:SPLINFO (/ ruta)
  (setq ruta (vlax-ldata-get *SP:DICC* "RUTA"))
  (if ruta
    (princ (strcat "\nPlantilla vinculada  : " ruta (if (findfile ruta) "" "  (NO ENCONTRADA)")
                   "\nUltima sincronizacion: " (cond ((vlax-ldata-get *SP:DICC* "ULTIMA")) ("-"))
                   "\nModo                 : " (SP:modo)
                   "\nRecuadro " *SP:CAPA-CAJA* "    : "
                   (cond ((null (SP:cajas-dibujo)) "no hay (solo capas y estilos)")
                         ((cdr (SP:cajas-dibujo)) "HAY MAS DE UNO (debe ser unico)")
                         ((= (vlax-ldata-get *SP:DICC* "OBJETOS") "NO") "si, pero se eligio NO pegar (SPLOBJETOS)")
                         ((= (vlax-ldata-get *SP:DICC* "OBJETOS") "SI") "si (se sincronizan sus objetos)")
                         (T "si (se preguntara en el proximo SPL)"))
                   "\nAvisos               : " (if (and *SP:AVISOS* *SP:REACTOR*) "activos" "inactivos")))
    (princ "\nEste dibujo no tiene plantilla vinculada. Use SPL o SPLRUTA."))
  (princ))

(defun c:SPLDESVINCULAR ()
  (foreach k '("RUTA" "FECHA" "ULTIMA" "FIRMA" "MODO" "OBJETOS" "CAJA-SYNC") (vlax-ldata-delete *SP:DICC* k))
  (setq *SP:ESTADO* nil)
  (princ "\nVinculo con la plantilla eliminado de este dibujo.")
  (princ))

;; Lote: todos los DWG de una carpeta, mediante un script
(defun c:SPLLOTE (/ ruta f dir actual lsp archivos scr fh)
  (setq ruta (SP:pedir-plantilla (vlax-ldata-get *SP:DICC* "RUTA")))
  (if ruta
    (setq f (getfiled "Seleccione CUALQUIER dibujo de la carpeta a procesar"
                      (getvar "DWGPREFIX") "dwg" 0)))
  (if f
    (progn
      (setq dir (vl-filename-directory f)
            actual (strcase (vla-get-FullName (vla-get-ActiveDocument (vlax-get-acad-object)))))
      (setq archivos
        (vl-remove-if
          '(lambda (a / p) (setq p (strcase (strcat dir "\\" a)))
                           (or (= p (strcase ruta)) (= p actual)))
          (vl-directory-files dir "*.dwg" 1)))
      (setq lsp (cond ((findfile "SyncPlantilla.lsp"))
                      ((getfiled "Ubique SyncPlantilla.lsp" "" "lsp" 0))))))
  (cond
    ((or (null f) (null lsp)) (princ "\nCancelado."))
    ((null archivos) (princ "\nNo hay otros DWG en esa carpeta."))
    (T
     (princ (strcat "\nSe procesaran " (itoa (length archivos)) " dibujos de " dir
                    "\n(se abren, sincronizan, guardan y cierran; deben estar cerrados)"))
     (initget "Si No")
     (if (= (getkword "\nContinuar? [Si/No] <No>: ") "Si")
       (progn
         (setq scr (strcat (getvar "TEMPPREFIX") "SyncPlantilla_lote.scr")
               fh (open scr "w"))
         (write-line "_.FILEDIA 0" fh)
         (foreach a archivos
           (write-line (strcat "_.OPEN \"" (vl-string-translate "\\" "/" (strcat dir "\\" a)) "\"") fh)
           (write-line (strcat "(load \"" (vl-string-translate "\\" "/" lsp) "\")") fh)
           (write-line (strcat "(setq *SP:SIN-PREGUNTAR* T)(SP:sync \"" (vl-string-translate "\\" "/" ruta) "\")(setq *SP:SIN-PREGUNTAR* nil)") fh)
           (write-line "_.QSAVE" fh)
           (write-line "_.CLOSE" fh))
         (write-line "_.FILEDIA 1" fh)
         (close fh)
         (command "_.SCRIPT" scr)))))
  (princ))

(princ (strcat "\nSyncPlantilla " *SP:VERSION* " cargado. SPL sincroniza, SPLREV revisa, SPLMODO modo, SPLCAJA recuadro, SPLINFO informa."))
(princ)
