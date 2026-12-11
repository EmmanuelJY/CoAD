;;; =====================================================================
;;; LeyendaGGCOD.lsp  -  Comando: LEYGG
;;; ---------------------------------------------------------------------
;;; Coloca en cada layout de lamina (nombre ...TTT-CC: TTT = tramo,
;;; CC = componente) el bloque LEYENDA y, dentro de el, los bloques
;;; GGCOD-N-XXXX que corresponden a su tramo segun una tabla:
;;;     TRAMO | LEYENDA
;;;     1     | 1,2,3,4
;;;     2     | 10,11,15
;;; N = numero del bloque; XXXX = texto libre (se ignora). Se aceptan
;;; Separador: coma (tambien ; espacio y rangos 3-6). Si Excel convirtio la celda a numero decimal (1,2 -> 1.2) se recupera.
;;;
;;; Ubicacion: la del bloque LEYENDA que ya existe en el layout base
;;; (000-00 por defecto, o el que se indique). Los GGCOD se ubican en
;;; cuadricula (2 columnas por defecto) relativa a la esquina superior
;;; izquierda del LEYENDA:
;;;   punto = LEYENDA + (OFX, OFY) * escLEY + (col*ESPH, -fila*ESPV) * escGG
;;;
;;; Tabla: Excel (.xlsx/.xlsm se leen directo del archivo, sin Excel;
;;; .xls por Excel COM), CSV/TXT o portapapeles. Se elige con dialogo
;;; o se toma el de la carpeta del dibujo.
;;;
;;; Todo se configura en la linea de comandos y se guarda en el dibujo.
;;; Antes de insertar se muestra el plan y se pide confirmacion; todo el
;;; proceso se deshace con un solo U.
;;; =====================================================================

(vl-load-com)
(setq *LG:VERSION* "v1.3 2026-12-09")

;;; ---------------- Configuracion (valores por defecto) ----------------
(setq *LG:APP* "LEYGG")            ; diccionario del dibujo donde se guarda la configuracion
(setq *LG:DEF*
  '(("BASE"     . "000-00")        ; layout base con el LEYENDA de referencia
    ("ARCHIVO"  . "")              ; ultima tabla usada
    ("PATRON"   . "*LEYENDA*")     ; patron de la tabla en la carpeta del dibujo
    ("BLQLEY"   . "LEYENDA")       ; nombre del bloque recuadro
    ("PREFGG"   . "GGCOD")         ; prefijo de los bloques: PREFGG-N[-texto]
    ("ESCLEY"   . 0.0)             ; escala del LEYENDA (0 = la del layout base)
    ("ESCGG"    . 0.0)             ; escala de los GGCOD (0 = igual a la del LEYENDA)
    ("COLS"     . 2)               ; columnas de la cuadricula
    ("FILAS"    . 3)               ; filas que caben en el recuadro (capacidad = COLS x FILAS)
    ("ESPH"     . 105.0)           ; espaciado horizontal (unidades del bloque GGCOD)
    ("ESPV"     . 30.0)            ; espaciado vertical (unidades del bloque GGCOD)
    ("OFX"      . 2.0)             ; desfase del 1er GGCOD respecto al LEYENDA (unid. del LEYENDA)
    ("OFY"      . -16.0)
    ("LLENADO"  . "Filas")         ; Filas: 1 2 / 3 4 / 5 6   Columnas: 1 4 / 2 5 / 3 6
    ("ORDEN"    . "Tabla")         ; Tabla (como esta en el Excel) / Numerico
    ("EXIST"    . "Reemplazar")    ; layouts que ya tienen LEYENDA: Reemplazar / Omitir
    ("DESBORDE" . "Continuar")     ; mas bloques que capacidad: Continuar / Reducir / Recortar
    ("CAPA"     . "")))            ; capa ("" = la del LEYENDA del layout base)

;;; ---------------- Configuracion guardada ----------------
(defun LG:Get (k / v)
  (setq v (vlax-ldata-get *LG:APP* k))
  (if (null v) (cdr (assoc k *LG:DEF*)) v))

(defun LG:Set (k v) (vlax-ldata-put *LG:APP* k v) v)

(defun LG:kw (msg opts k / r)
  (initget opts)
  (setq r (getkword (strcat "\n" msg " [" (vl-string-translate " " "/" opts) "] <" (LG:Get k) ">: ")))
  (if r (LG:Set k r) (LG:Get k)))

(defun LG:real (msg k bits / r)
  (initget bits)
  (setq r (getreal (strcat "\n" msg " <" (rtos (LG:Get k) 2 3) ">: ")))
  (if r (LG:Set k (float r)) (LG:Get k)))

(defun LG:int (msg k bits / r)
  (initget bits)
  (setq r (getint (strcat "\n" msg " <" (itoa (LG:Get k)) ">: ")))
  (if r (LG:Set k r) (LG:Get k)))

;; "." = vacio
(defun LG:str (msg k / r v)
  (setq v (LG:Get k)
        r (LG:Trim (getstring T (strcat "\n" msg " <" (if (= v "") "ninguno" v) ">: "))))
  (cond ((= r "") v) ((= r ".") (LG:Set k "")) (T (LG:Set k r))))

;;; ---------------- Utilidades de texto ----------------
(defun LG:Trim (s) (vl-string-trim " \t\r\n\"" s))

(defun LG:Split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))

(defun LG:Quitar (s c) (while (vl-string-search c s) (setq s (vl-string-subst "" c s))) s)

(defun LG:Join (l d / r)
  (setq r "")
  (foreach x l (setq r (if (= r "") x (strcat r d x))))
  r)

(defun LG:VarVal (v) (if (= (type v) 'VARIANT) (vlax-variant-value v) v))

;; Texto de una celda (numeros enteros sin decimales)
(defun LG:Txt (v)
  (setq v (LG:VarVal v))
  (cond ((null v) "")
        ((= (type v) 'STR) (LG:Trim v))
        ((= (type v) 'INT) (itoa v))
        ((and (= (type v) 'REAL) (equal v (fix v) 1e-9) (< (abs v) 2e9)) (itoa (fix v)))
        (T (vl-princ-to-string v))))

(defun LG:EsEntero (s) (and (= (type s) 'STR) (/= s "") (= (vl-string-trim "0123456789" s) "")))

;; Texto -> entero o nil ("5", "005", "5.0")
(defun LG:NumEnt (s / v)
  (setq s (LG:Trim s))
  (cond ((LG:EsEntero s) (atoi s))
        ((and (setq v (distof s 2)) (equal v (fix v) 1e-9)) (fix v))))

;; Tramo de una celda: "1", "001", "T-001", 1.0 -> 1 (ultimo grupo de digitos)
(defun LG:Tramo (v / s i dig)
  (setq s (LG:Txt v) i (strlen s) dig "")
  (while (and (> i 0) (not (wcmatch (substr s i 1) "#"))) (setq i (1- i)))
  (while (and (> i 0) (wcmatch (substr s i 1) "#"))
    (setq dig (strcat (substr s i 1) dig) i (1- i)))
  (if (/= dig "") (atoi dig)))

(defun LG:Pad (n d / s) (setq s (itoa n)) (while (< (strlen s) d) (setq s (strcat "0" s))) s)

;; "1,2,3-5; 8" -> ((1 2 3 4 5 8) . ("tokens no validos"))
(defun LG:Items (txt / res bad p a b)
  (setq txt (LG:Txt txt))
  (while (vl-string-search " -" txt) (setq txt (vl-string-subst "-" " -" txt)))
  (while (vl-string-search "- " txt) (setq txt (vl-string-subst "-" "- " txt)))
  (setq txt (vl-string-translate ",.\t /|" ";;;;;;" txt))
  (foreach tok (LG:Split txt ";")
    (setq tok (LG:Trim tok))
    (cond
      ((= tok ""))
      ((setq a (LG:NumEnt tok)) (setq res (cons a res)))
      ((and (setq p (vl-string-search "-" tok)) (> p 0)
            (setq a (LG:NumEnt (substr tok 1 p)))
            (setq b (LG:NumEnt (substr tok (+ p 2))))
            (<= a b) (<= (- b a) 500))
       (while (<= a b) (setq res (cons a res) a (1+ a))))
      (T (setq bad (cons tok bad)))))
  (cons (reverse res) (reverse bad)))

(defun LG:Lista (l / r) (LG:Join (mapcar 'itoa l) ","))

;; Lista de enteros compacta: 1,2,3,5 -> "1-3,5"
(defun LG:Compacta (l / r a b)
  (setq l (vl-sort l '<))
  (while l
    (setq a (car l) b a l (cdr l))
    (while (and l (= (car l) (1+ b))) (setq b (car l) l (cdr l)))
    (setq r (cons (if (= a b) (itoa a) (strcat (itoa a) "-" (itoa b))) r)))
  (LG:Join (reverse r) ","))

(defun LG:Aviso (s) (setq *LG:AVISOS* (cons s *LG:AVISOS*)))

;;; ---------------- Lectura de la tabla ----------------
(defun LG:ArrFilas (val)
  (setq val (LG:VarVal val))
  (if (= (type val) 'SAFEARRAY)
    (mapcar '(lambda (f) (mapcar 'LG:VarVal f)) (vlax-safearray->list val))
    (list (list val))))

(defun LG:LineasFilas (lineas / filas sep)
  (foreach l lineas
    (if (/= (LG:Trim l) "")
      (progn
        (setq sep (cond ((vl-string-search "\t" l) "\t")
                        ((vl-string-search ";" l) ";")
                        (T ",")))
        (setq filas (cons (mapcar 'LG:Trim (LG:Split l sep)) filas)))))
  (reverse filas))

(defun LG:LeerCSV (ruta / f l lineas)
  (if (setq f (open ruta "r"))
    (progn
      (while (setq l (read-line f)) (setq lineas (cons l lineas)))
      (close f)
      (LG:LineasFilas (reverse lineas)))))

(defun LG:LeerPortapapeles (/ html txt)
  (setq html (vlax-create-object "htmlfile"))
  (if html
    (progn
      (setq txt (vl-catch-all-apply
                  '(lambda ()
                     (vlax-invoke (vlax-get (vlax-get html 'ParentWindow) 'ClipboardData)
                                  'GetData "Text"))))
      (vlax-release-object html)))
  (if (and txt (not (vl-catch-all-error-p txt)) (= (type txt) 'STR))
    (LG:LineasFilas (LG:Split (LG:Quitar txt "\r") "\n"))
    (princ "\nNo se pudo leer texto del portapapeles. Copie las celdas en Excel (Ctrl+C).")))

;; --- .xlsx/.xlsm sin Excel: se extrae la primera hoja con tar.exe y se lee con MSXML ---
(defun LG:XmlDoc (f / d r)
  (if (findfile f)
    (progn
      (setq d (vlax-create-object "MSXML2.DOMDocument.6.0"))
      (vlax-put-property d 'async :vlax-false)
      (setq r (vl-catch-all-apply 'vlax-invoke-method (list d 'load f)))
      (if (and (not (vl-catch-all-error-p r)) (member (LG:VarVal r) '(:vlax-true T -1)))
        (progn
          (vlax-invoke-method d 'setProperty "SelectionNamespaces"
                              "xmlns:s='http://schemas.openxmlformats.org/spreadsheetml/2006/main'")
          d)))))

(defun LG:Nodos (padre xpath / nl n i res)
  (setq nl (vlax-invoke-method padre 'selectNodes xpath)
        n  (vlax-get-property nl 'length)
        i  0)
  (while (< i n)
    (setq res (cons (vlax-get-property nl 'item i) res) i (1+ i)))
  (reverse res))

(defun LG:Attr (nodo a / v)
  (setq v (vl-catch-all-apply 'vlax-invoke-method (list nodo 'getAttribute a)))
  (if (vl-catch-all-error-p v) nil
    (progn (setq v (LG:VarVal v)) (if (= (type v) 'STR) v))))

(defun LG:Texto (nodo xpath / n)
  (setq n (vlax-invoke-method nodo 'selectSingleNode xpath))
  (if n (vlax-get-property n 'text) ""))

;; "BC12" -> 54 (indice 0)
(defun LG:ColRef (ref / i c n)
  (setq i 1 n 0)
  (while (and (<= i (strlen ref)) (wcmatch (setq c (strcase (substr ref i 1))) "@"))
    (setq n (+ (* n 26) (- (ascii c) 64)) i (1+ i)))
  (1- n))

(defun LG:LeerXlsxXML (ruta / tmp zip wsh r dss dsh comp filas fila col tp v k)
  (setq tmp (strcat (vl-string-right-trim "\\" (getenv "TEMP")) "\\LEYGG_xlsx"))
  (vl-mkdir tmp)
  (foreach f (list "\\libro.zip" "\\xl\\sharedStrings.xml" "\\xl\\worksheets\\sheet1.xml")
    (if (findfile (strcat tmp f)) (vl-file-delete (strcat tmp f))))
  (setq zip (strcat tmp "\\libro.zip"))
  (if (vl-file-copy ruta zip)
    (progn
      (setq wsh (vlax-create-object "WScript.Shell"))
      (setq r (vl-catch-all-apply 'vlax-invoke-method
                (list wsh 'Run
                      (strcat "\"" (getenv "SystemRoot") "\\System32\\tar.exe\" -xf \"" zip
                              "\" -C \"" tmp "\" xl/sharedStrings.xml xl/worksheets/sheet1.xml")
                      0 :vlax-true)))
      (vlax-release-object wsh)
      (if (setq dsh (LG:XmlDoc (strcat tmp "\\xl\\worksheets\\sheet1.xml")))
        (progn
          ;; textos compartidos
          (if (setq dss (LG:XmlDoc (strcat tmp "\\xl\\sharedStrings.xml")))
            (setq comp (mapcar '(lambda (n) (vlax-get-property n 'text)) (LG:Nodos dss "//s:si"))))
          (foreach rw (LG:Nodos dsh "//s:sheetData/s:row")
            (setq fila nil)
            (foreach c (LG:Nodos rw "s:c")
              (setq col (if (LG:Attr c "r") (LG:ColRef (LG:Attr c "r")) (length fila))
                    tp  (LG:Attr c "t")
                    v   (cond ((= tp "inlineStr") (LG:Texto c "s:is"))
                              ((= tp "s") (if (setq k (LG:NumEnt (LG:Texto c "s:v"))) (nth k comp) ""))
                              (T (LG:Texto c "s:v"))))
              (while (< (length fila) col) (setq fila (cons "" fila)))
              (setq fila (cons (if v v "") fila)))
            (if fila (setq filas (cons (reverse fila) filas))))
          (setq filas (reverse filas))))))
  filas)

;; --- Excel por COM (hoja activa) ---
(defun LG:LeerExcelCOM (ruta / xl nuevo wb abierto filas r)
  (setq xl (vlax-get-object "Excel.Application"))
  (if (null xl) (setq xl (vlax-create-object "Excel.Application") nuevo T))
  (if xl
    (progn
      (vlax-for w (vlax-get-property xl 'Workbooks)
        (if (= (strcase (vlax-get-property w 'FullName)) (strcase ruta))
          (setq wb w abierto T)))
      (if (null wb)
        (setq wb (vl-catch-all-apply
                   'vlax-invoke-method
                   (list (vlax-get-property xl 'Workbooks) 'Open ruta 0 :vlax-true))))
      (if (and wb (not (vl-catch-all-error-p wb)))
        (progn
          (setq r (vl-catch-all-apply
                    '(lambda ()
                       (vlax-get-property
                         (vlax-get-property (vlax-get-property wb 'ActiveSheet) 'UsedRange)
                         'Value2))))
          (if (not (vl-catch-all-error-p r)) (setq filas (LG:ArrFilas r)))
          (if (not abierto) (vlax-invoke-method wb 'Close :vlax-false))))
      (if nuevo (vlax-invoke-method xl 'Quit))
      (vlax-release-object xl)))
  filas)

(defun LG:LeerArchivo (ruta / u filas)
  (setq u (strcase ruta))
  (cond
    ((wcmatch u "*.CSV,*.TXT") (setq filas (LG:LeerCSV ruta)))
    ((wcmatch u "*.XLSX,*.XLSM")
     (setq filas (LG:LeerXlsxXML ruta))
     (if (null filas)
       (progn (princ "\nLectura directa no disponible; se intenta con Excel...")
              (setq filas (LG:LeerExcelCOM ruta)))))
    (T (setq filas (LG:LeerExcelCOM ruta))))
  (if (null filas)
    (princ (strcat "\nNo se pudo leer " ruta
                   ". Si es .xls y no hay Excel instalado, guardelo como .xlsx o .csv.")))
  filas)

;; Indice de la primera celda cuyo texto cumple el patron
(defun LG:Col (f pat / i r)
  (setq i 0)
  (foreach c f
    (if (and (null r) (wcmatch (strcase (LG:Txt c)) pat)) (setq r i))
    (setq i (1+ i)))
  r)

;; filas -> ((tramo (n1 n2 ...) texto) ...)
(defun LG:Datos (filas / cab iT iL res tr itm prev txt)
  (foreach f filas
    (if (and (null cab) (LG:Col f "*TRAMO*"))
      (setq cab f
            iT  (LG:Col f "*TRAMO*")
            iL  (LG:Col f "*LEYENDA*,*BLOQUE*,*COD*"))))
  (if cab (setq filas (cdr (member cab filas))))
  (if (null iT) (setq iT 0))
  (if (null iL) (setq iL (1+ iT)))
  (foreach f filas
    (if (and (> (length f) iT) (setq tr (LG:Tramo (nth iT f))))
      (progn
        ;; todo lo que sigue a la columna LEYENDA (CSV separado por ; parte la lista)
        (setq txt (LG:Join (vl-remove "" (mapcar 'LG:Txt (LG:Desde f iL))) ";")
              itm (LG:Items txt))
        (if (cdr itm)
          (LG:Aviso (strcat "Tramo " (itoa tr) ": valores no validos ignorados: " (LG:Join (cdr itm) " "))))
        (if (setq prev (assoc tr res))
          (progn
            (LG:Aviso (strcat "Tramo " (itoa tr) ": aparece en varias filas; se unen sus leyendas."))
            (setq res (subst (list tr (append (cadr prev) (car itm)) (strcat (caddr prev) ";" txt)) prev res)))
          (setq res (cons (list tr (car itm) txt) res))))))
  (reverse res))

(defun LG:Desde (l i) (repeat i (setq l (cdr l))) l)

;; Candidatos en la carpeta del dibujo
(defun LG:EnCarpeta (/ dir res)
  (setq dir (getvar "DWGPREFIX"))
  (foreach ext '("*.xlsx" "*.xlsm" "*.xls" "*.csv")
    (foreach f (vl-directory-files dir ext 1)
      (if (and (/= (substr f 1 2) "~$")   ; temporales de Excel
               (wcmatch (strcase f) (strcase (LG:Get "PATRON")))
               (not (member (strcat dir f) res)))
        (setq res (cons (strcat dir f) res)))))
  (reverse res))

(defun LG:ElegirTabla (/ cands def op ruta ult i n)
  (setq cands (LG:EnCarpeta)
        ult   (LG:Get "ARCHIVO")
        def   (if (= (length cands) 1) "Carpeta" "Dialogo"))
  (if cands
    (princ (strcat "\nEn la carpeta del dibujo (" (LG:Get "PATRON") "): "
                   (LG:Join (mapcar 'vl-filename-base cands) ", "))))
  (initget "Dialogo Carpeta Portapapeles")
  (setq op (getkword (strcat "\nTabla TRAMO|LEYENDA desde [Dialogo/Carpeta/Portapapeles] <" def ">: ")))
  (if (null op) (setq op def))
  (cond
    ((= op "Portapapeles") 'CLIP)
    ((and (= op "Carpeta") (= (length cands) 1)) (car cands))
    ((and (= op "Carpeta") cands)
     (setq i 0)
     (foreach c cands (princ (strcat "\n  " (itoa (setq i (1+ i))) ". " (vl-filename-base c) (vl-filename-extension c))))
     (initget 6)
     (setq n (getint (strcat "\nNumero de archivo <1>: ")))
     (nth (1- (min (length cands) (if n n 1))) cands))
    (T
     (if (= op "Carpeta") (princ (strcat "\nNo hay tablas que cumplan \"" (LG:Get "PATRON") "\" en la carpeta del dibujo.")))
     (getfiled "Seleccione la tabla TRAMO | LEYENDA (Excel o CSV)"
               (if (and (/= ult "") (findfile ult)) ult (getvar "DWGPREFIX"))
               "xlsx;xlsm;xls;csv;txt" 0))))

;;; ---------------- Dibujo ----------------
(defun LG:Doc () (vla-get-ActiveDocument (vlax-get-acad-object)))

;; Layout ...TTT-CC -> (tramo componente) o nil
(defun LG:PartesLayout (nom / p a b)
  (if (setq p (vl-string-position (ascii "-") nom nil T))
    (progn
      (setq b (substr nom (+ p 2))
            a (LG:Tramo (substr nom 1 p)))
      (if (and a (LG:EsEntero b) (wcmatch (substr nom p 1) "#"))
        (list a (atoi b))))))

;; ((nombre tramo comp orden) ...) ordenados por pestana
(defun LG:Layouts (base / res pr)
  (vlax-for l (vla-get-Layouts (LG:Doc))
    (if (and (/= (strcase (vla-get-Name l)) "MODEL")
             (/= (strcase (vla-get-Name l)) (strcase base))
             (setq pr (LG:PartesLayout (vla-get-Name l))))
      (setq res (cons (list (vla-get-Name l) (car pr) (cadr pr) (vla-get-TabOrder l)) res))))
  (vl-sort res '(lambda (a b) (< (cadddr a) (cadddr b)))))

(defun LG:ExisteLayout (n / r)
  (vlax-for l (vla-get-Layouts (LG:Doc))
    (if (= (strcase (vla-get-Name l)) (strcase n)) (setq r (vla-get-Name l))))
  r)

(defun LG:Espacio (lay) (vla-get-Block (vla-item (vla-get-Layouts (LG:Doc)) lay)))

(defun LG:NomEf (o / r)
  (setq r (vl-catch-all-apply 'vla-get-EffectiveName (list o)))
  (if (vl-catch-all-error-p r) (vla-get-Name o) r))

;; Referencias a bloque del layout cuyo nombre efectivo cumple pred
(defun LG:RefsEn (lay pred / res)
  (vlax-for o (LG:Espacio lay)
    (if (and (= (vla-get-ObjectName o) "AcDbBlockReference") (apply pred (list (strcase (LG:NomEf o)))))
      (setq res (cons o res))))
  (reverse res))

;; Mapa N -> nombre del bloque PREFGG-N[-texto]
(defun LG:MapaGG (/ pref n resto p num lst map)
  (setq pref (strcase (strcat (LG:Get "PREFGG") "-")))
  (vlax-for b (vla-get-Blocks (LG:Doc))
    (setq n (vla-get-Name b))
    (if (and (= (vla-get-IsLayout b) :vlax-false)
             (= (vla-get-IsXRef b) :vlax-false)
             (= (strcase (substr n 1 (strlen pref))) pref))
      (progn
        (setq resto (substr n (1+ (strlen pref)))
              p     (vl-string-search "-" resto)
              num   (if p (substr resto 1 p) resto))
        (if (LG:EsEntero num) (setq lst (cons (cons (atoi num) n) lst))))))
  ;; con el mismo N se prefiere el que tiene texto (GGCOD-1-Q-al antes que GGCOD-1)
  (foreach x (vl-sort lst '(lambda (a b) (< (LG:ClaveGG (cdr a)) (LG:ClaveGG (cdr b)))))
    (if (assoc (car x) map)
      (LG:Aviso (strcat "Hay varios bloques para el numero " (itoa (car x)) ": se usa "
                        (cdr (assoc (car x) map)) " (se ignora " (cdr x) ")."))
      (setq map (cons x map))))
  map)

(defun LG:ClaveGG (n / pref resto)
  (setq pref  (strcat (LG:Get "PREFGG") "-")
        resto (substr n (1+ (strlen pref))))
  (strcat (if (vl-string-search "-" resto) "0" "1") (strcase n)))

(defun LG:EsGG (nomU / pref)
  (setq pref (strcase (strcat (LG:Get "PREFGG") "-")))
  (and (= (substr nomU 1 (strlen pref)) pref)
       (wcmatch (substr nomU (1+ (strlen pref))) "#*")))

(defun LG:EsLey (nomU) (= nomU (strcase (LG:Get "BLQLEY"))))

;; LEYENDA del layout base -> (punto escala rotacion capa)
(defun LG:LeyendaBase (base / refs o)
  (setq refs (LG:RefsEn base 'LG:EsLey))
  (if (> (length refs) 1)
    (LG:Aviso (strcat "El layout base " base " tiene " (itoa (length refs))
                      " bloques " (LG:Get "BLQLEY") "; se usa el primero.")))
  (if (setq o (car refs))
    (list (vlax-safearray->list (vlax-variant-value (vla-get-InsertionPoint o)))
          (vla-get-XScaleFactor o)
          (vla-get-Rotation o)
          (vla-get-Layer o))))

;;; ---------------- Plan e insercion ----------------
;; Posiciones (lista de (x y)) en coordenadas locales del LEYENDA, sin rotar
(defun LG:Posiciones (n sL sG / cols filas i c f r res)
  (setq cols (max 1 (LG:Get "COLS"))
        r    (max 1 (if (= (LG:Get "LLENADO") "Columnas") (max (LG:Get "FILAS") (/ (+ n cols -1) cols)) 1))
        i    0)
  (repeat n
    (if (= (LG:Get "LLENADO") "Columnas")
      (setq c (/ i r) f (rem i r))
      (setq c (rem i cols) f (/ i cols)))
    (setq res (cons (list (+ (* (LG:Get "OFX") sL) (* c (LG:Get "ESPH") sG))
                          (- (* (LG:Get "OFY") sL) (* f (LG:Get "ESPV") sG)))
                    res)
          i (1+ i)))
  (reverse res))

(defun LG:Rotar (p0 v ang)
  (list (+ (car p0) (- (* (car v) (cos ang)) (* (cadr v) (sin ang))))
        (+ (cadr p0) (+ (* (car v) (sin ang)) (* (cadr v) (cos ang))))
        (if (caddr p0) (caddr p0) 0.0)))

;; Plan de un tramo: (bloques escalaGG avisoDesborde)
(defun LG:PlanTramo (tr nums mapa sG / vistos dup faltan blqs cap filasNec f msg)
  (foreach n nums
    (if (member n vistos) (setq dup (cons n dup)) (setq vistos (cons n vistos))))
  (setq vistos (reverse vistos))
  (if dup (LG:Aviso (strcat "Tramo " (itoa tr) ": numeros repetidos ignorados: " (LG:Lista (reverse dup)))))
  (if (= (LG:Get "ORDEN") "Numerico") (setq vistos (vl-sort vistos '<)))
  (foreach n vistos
    (if (assoc n mapa) (setq blqs (cons (cdr (assoc n mapa)) blqs)) (setq faltan (cons n faltan))))
  (setq blqs (reverse blqs))
  (if faltan
    (LG:Aviso (strcat "Tramo " (itoa tr) ": no existen en el dibujo los bloques " (LG:Get "PREFGG") "-"
                      (LG:Lista (reverse faltan)) " (se omiten)")))
  (setq cap (* (max 1 (LG:Get "COLS")) (max 1 (LG:Get "FILAS"))))
  (if (> (length blqs) cap)
    (cond
      ((= (LG:Get "DESBORDE") "Recortar")
       (setq msg (strcat "solo se colocan " (itoa cap) " de " (itoa (length blqs))))
       (setq blqs (reverse (LG:Desde (reverse blqs) (- (length blqs) cap)))))
      ((= (LG:Get "DESBORDE") "Reducir")
       (setq filasNec (/ (+ (length blqs) (LG:Get "COLS") -1) (LG:Get "COLS"))
             f        (/ (float (LG:Get "FILAS")) filasNec)
             sG       (* sG f)
             msg      (strcat "escala de GGCOD reducida x" (rtos f 2 3))))
      (T (setq msg (strcat (itoa (length blqs)) " bloques > capacidad " (itoa cap) "; salen del recuadro")))))
  (if msg (LG:Aviso (strcat "Tramo " (itoa tr) ": desborde, " msg ".")))
  (list blqs sG msg))

;; Proceso principal. sel = lista de tramos o nil (todos). ejecutar nil = solo plan.
;; Devuelve (nLayouts nLeyendas nBloques)
(defun LG:Procesar (base datos sel ejecutar / doc lb p0 sL sG rot capa mapa lays tramos
                    trs plan lyt espc nLay nLey nBlq pts o borrar omit d)
  (setq doc  (LG:Doc)
        lb   (LG:LeyendaBase base)
        p0   (car lb)
        sL   (if (> (LG:Get "ESCLEY") 0.0) (LG:Get "ESCLEY") (cadr lb))
        sG   (if (> (LG:Get "ESCGG") 0.0) (LG:Get "ESCGG") sL)
        rot  (caddr lb)
        capa (if (/= (LG:Get "CAPA") "") (LG:Get "CAPA") (cadddr lb))
        mapa (LG:MapaGG)
        lays (LG:Layouts base)
        nLay 0 nLey 0 nBlq 0)
  (if (not (tblsearch "LAYER" capa)) (vla-Add (vla-get-Layers doc) capa))
  ;; tramos a procesar
  (foreach l lays (if (not (member (cadr l) trs)) (setq trs (cons (cadr l) trs))))
  (foreach d datos (if (not (member (car d) trs)) (setq trs (cons (car d) trs))))
  (setq trs (vl-sort trs '<))
  (if sel
    (progn
      (foreach s sel
        (if (not (member s trs)) (LG:Aviso (strcat "Tramo " (itoa s) ": no tiene layouts ni fila en la tabla."))))
      (setq trs (vl-remove-if-not '(lambda (x) (member x sel)) trs))))
  (princ (strcat "\n\nLEYENDA base: layout " base ", escala LEYENDA " (rtos sL 2 3)
                 ", escala GGCOD " (rtos sG 2 3) ", capa " capa
                 "\nBloques " (LG:Get "PREFGG") " en el dibujo: "
                 (if mapa (LG:Compacta (mapcar 'car mapa)) "ninguno")))
  (foreach tr trs
    (setq lyt (vl-remove-if-not '(lambda (l) (= (cadr l) tr)) lays)
          d   (assoc tr datos))
    (cond
      ((null lyt)
       (LG:Aviso (strcat "Tramo " (itoa tr) ": esta en la tabla pero no tiene layouts.")))
      ((null d)
       (LG:Aviso (strcat "Tramo " (itoa tr) ": " (itoa (length lyt)) " layout(s) sin fila en la tabla (no se tocan).")))
      ((null (cadr d))
       (LG:Aviso (strcat "Tramo " (itoa tr) ": la leyenda esta vacia (no se tocan sus layouts).")))
      (T
       (setq plan (LG:PlanTramo tr (cadr d) mapa sG))
       (princ (strcat "\nTramo " (LG:Pad tr 3) ": " (itoa (length lyt)) " layout(s) ["
                      (car (car lyt)) (if (cdr lyt) (strcat " .. " (car (last lyt))) "")
                      "]  ->  " (itoa (length (car plan))) " bloque(s): "
                      (LG:Join (car plan) ", ")))
       (setq pts (mapcar '(lambda (v) (LG:Rotar p0 v rot))
                         (LG:Posiciones (length (car plan)) sL (cadr plan))))
       (foreach l lyt
         (setq borrar (append (LG:RefsEn (car l) 'LG:EsLey) (LG:RefsEn (car l) 'LG:EsGG))
               omit   (and borrar (= (LG:Get "EXIST") "Omitir")))
         (if (and borrar (not ejecutar))
           (princ (strcat "\n    " (car l) ": ya tiene " (itoa (length borrar)) " bloque(s) LEYENDA/GGCOD -> "
                          (if omit "se omite" "se reemplazan"))))
         (if (and ejecutar (not omit))
           (progn
             (foreach o borrar (vla-Delete o))
             (setq espc (LG:Espacio (car l)))
             (setq o (vla-InsertBlock espc (vlax-3d-point p0) (LG:Get "BLQLEY") sL sL sL rot))
             (vla-put-Layer o capa)
             (setq nLey (1+ nLey))
             (mapcar '(lambda (b pt)
                        (setq o (vla-InsertBlock espc (vlax-3d-point pt) b (cadr plan) (cadr plan) (cadr plan) rot))
                        (vla-put-Layer o capa)
                        (setq nBlq (1+ nBlq)))
                     (car plan) pts)))
         (if (not omit) (setq nLay (1+ nLay)))))))
  (list nLay nLey nBlq))

(defun LG:MostrarAvisos ()
  (if *LG:AVISOS*
    (progn
      (princ (strcat "\n\nAvisos (" (itoa (length *LG:AVISOS*)) "):"))
      (foreach a (reverse *LG:AVISOS*) (princ (strcat "\n  - " a))))))

;; "1,3,5-8" -> (1 3 5 6 7 8); "" o "*" o "T" -> nil (todos)
(defun LG:Seleccion (txt / it)
  (setq txt (LG:Trim txt))
  (if (not (member (strcase txt) '("" "*" "T" "TODOS")))
    (progn
      (setq it (LG:Items txt))
      (if (cdr itm) (princ (strcat "\nIgnorado: " (LG:Join (cdr itm) " "))))
      (car it))))

;;; ---------------- Configuracion interactiva ----------------
(defun LG:EscTxt (k) (if (> (LG:Get k) 0.0) (rtos (LG:Get k) 2 3) (if (= k "ESCLEY") "Base" "=LEYENDA")))

(defun LG:Estado ()
  (strcat "\nLEYGG " *LG:VERSION* " | Base: " (LG:Get "BASE")
          " | Escala LEYENDA: " (LG:EscTxt "ESCLEY") ", GGCOD: " (LG:EscTxt "ESCGG")
          "\n  Cuadricula " (itoa (LG:Get "COLS")) "x" (itoa (LG:Get "FILAS"))
          " esp. " (rtos (LG:Get "ESPH") 2 2) " / " (rtos (LG:Get "ESPV") 2 2)
          " desfase (" (rtos (LG:Get "OFX") 2 2) ", " (rtos (LG:Get "OFY") 2 2) ")"
          " | Orden: " (LG:Get "ORDEN") " | Existentes: " (LG:Get "EXIST")
          " | Desborde: " (LG:Get "DESBORDE")))

(defun LG:ConfEscalas ()
  (princ "\n0 = automatico (LEYENDA: la del layout base; GGCOD: la misma del LEYENDA).")
  (LG:real "Escala del LEYENDA" "ESCLEY" 4)
  (LG:real "Escala de los GGCOD" "ESCGG" 4))

;; Toma el desfase designando, en el layout base, la esquina sup. izq. del 1er GGCOD
(defun LG:Calibrar (/ lb p sL v ang)
  (if (/= (strcase (getvar "CTAB")) (strcase (LG:Get "BASE")))
    (princ (strcat "\nActive el layout base " (LG:Get "BASE") " (espacio papel) para designar el punto."))
    (if (setq lb (LG:LeyendaBase (LG:Get "BASE")))
      (if (setq p (getpoint "\nEsquina superior izquierda donde va el primer GGCOD: "))
        (progn
          (setq p   (trans p 1 0)
                sL  (if (> (LG:Get "ESCLEY") 0.0) (LG:Get "ESCLEY") (cadr lb))
                ang (- (caddr lb))
                v   (list (- (car p) (car (car lb))) (- (cadr p) (cadr (car lb)))))
          (setq v (LG:Rotar '(0.0 0.0 0.0) v ang))
          (LG:Set "OFX" (/ (car v) sL))
          (LG:Set "OFY" (/ (cadr v) sL))
          (princ (strcat "\nDesfase = (" (rtos (LG:Get "OFX") 2 3) ", " (rtos (LG:Get "OFY") 2 3) ")"))))
      (princ "\nEl layout base no tiene bloque LEYENDA."))))

(defun LG:ConfCuadricula (/ op)
  (LG:int  "Columnas" "COLS" 6)
  (LG:int  "Filas que caben en el recuadro" "FILAS" 6)
  (LG:real "Espaciado horizontal (unid. del GGCOD)" "ESPH" 0)
  (LG:real "Espaciado vertical (unid. del GGCOD)" "ESPV" 0)
  (initget "Valores Designar")
  (setq op (getkword "\nDesfase del primer GGCOD [Valores/Designar] <Valores>: "))
  (if (= op "Designar")
    (LG:Calibrar)
    (progn
      (LG:real "Desfase X desde la esquina sup. izq. del LEYENDA (unid. del LEYENDA)" "OFX" 0)
      (LG:real "Desfase Y (negativo = hacia abajo)" "OFY" 0)))
  (LG:kw "Llenado" "Filas Columnas" "LLENADO"))

(defun LG:ConfBloques ()
  (LG:str "Nombre del bloque recuadro" "BLQLEY")
  (LG:str "Prefijo de los bloques de codigo (PREFIJO-N-texto)" "PREFGG")
  (LG:str "Capa (\".\" = la del LEYENDA base)" "CAPA")
  (LG:str "Patron de la tabla en la carpeta del dibujo" "PATRON"))

(defun LG:ConfOpciones ()
  (LG:kw "Orden de los bloques" "Tabla Numerico" "ORDEN")
  (LG:kw "Layouts que ya tienen LEYENDA" "Reemplazar Omitir" "EXIST")
  (LG:kw "Si hay mas bloques que capacidad" "Continuar Reducir Recortar" "DESBORDE"))

(defun LG:Configurar (/ op)
  (while (progn
           (initget "Escalas Cuadricula Bloques Opciones")
           (setq op (getkword "\nConfigurar [Escalas/Cuadricula/Bloques/Opciones] <Volver>: ")))
    (cond ((= op "Escalas")    (LG:ConfEscalas))
          ((= op "Cuadricula") (LG:ConfCuadricula))
          ((= op "Bloques")    (LG:ConfBloques))
          (T                   (LG:ConfOpciones)))))

;;; ---------------- Comando principal ----------------
(defun c:LEYGG (/ *error* doc op base ok r ruta filas datos sel res)
  (setq doc (LG:Doc) *LG:AVISOS* nil)
  (defun *error* (msg)
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  (while (progn
           (princ (LG:Estado))
           (initget "Configurar")
           (setq op (getkword "\n[Configurar] <Continuar>: ")))
    (LG:Configurar))

  ;; Layout base
  (while (not ok)
    (setq r (LG:Trim (getstring T (strcat "\nLayout base <" (LG:Get "BASE") ">: "))))
    (if (= r "") (setq r (LG:Get "BASE")))
    (cond ((null (setq base (LG:ExisteLayout r)))
           (princ (strcat "\nNo existe el layout \"" r "\".")))
          ((null (LG:LeyendaBase base))
           (princ (strcat "\nEl layout " base " no tiene un bloque " (LG:Get "BLQLEY") ".")))
          (T (LG:Set "BASE" base) (setq ok T))))
  (setq *LG:AVISOS* nil)

  ;; Tabla
  (setq ruta (LG:ElegirTabla))
  (cond ((= ruta 'CLIP) (setq filas (LG:LeerPortapapeles)))
        (ruta
         (LG:Set "ARCHIVO" ruta)
         (princ (strcat "\nLeyendo: " ruta))
         (setq filas (LG:LeerArchivo ruta)))
        (T (princ "\nNo se eligio tabla.") (exit)))
  (setq datos (LG:Datos filas))
  (if (null datos) (progn (princ "\nLa tabla no tiene filas TRAMO | LEYENDA validas.") (exit)))
  (princ (strcat "\n" (itoa (length datos)) " tramo(s) en la tabla: " (LG:Compacta (mapcar 'car datos))))

  ;; Tramos
  (setq sel (LG:Seleccion (getstring T "\nTramos a procesar (ej. 1,3,5-8) <Todos>: ")))

  ;; Plan
  (setq res (LG:Procesar base datos sel nil))
  (LG:MostrarAvisos)
  (if (= (car res) 0)
    (princ "\n\nNo hay layouts para procesar.")
    (progn
      (initget "Si No")
      (if (/= (getkword (strcat "\n\nSe colocara LEYENDA en " (itoa (car res)) " layout(s). Continuar? [Si/No] <Si>: ")) "No")
        (progn
          (setq *LG:AVISOS* nil)
          (vla-StartUndoMark doc)
          (setq res (LG:Procesar base datos sel T))
          (vla-EndUndoMark doc)
          (princ (strcat "\n\nListo: " (itoa (cadr res)) " LEYENDA y " (itoa (caddr res))
                         " bloque(s) " (LG:Get "PREFGG") " en " (itoa (car res)) " layout(s). (U deshace todo)")))
        (princ "\nCancelado: no se modifico el dibujo."))))
  (princ))

(princ (strcat "\nLeyendaGGCOD " *LG:VERSION* " cargado. Comando: LEYGG"))
(princ)
