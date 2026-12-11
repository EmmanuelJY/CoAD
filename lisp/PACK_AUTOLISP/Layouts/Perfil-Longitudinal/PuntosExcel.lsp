;;; =====================================================================
;;; PuntosExcel.lsp  -  Comando: PEX
;;; ---------------------------------------------------------------------
;;; Coloca puntos COGO de Civil 3D o bloques con atributos a partir de
;;; una lista de Excel con las columnas:
;;;     N | NOMBRE | UBICACION
;;;     1 | MASW-RP-3 | 2178.50
;;; Los datos se leen desde:
;;;   Archivo      : (por defecto) dialogo que se abre en la carpeta del
;;;                  dibujo actual; .xlsx/.xls/.xlsm (Excel por COM, hoja
;;;                  activa) o .csv. Recuerda el ultimo archivo usado.
;;;   Portapapeles : copiar las celdas en Excel (Ctrl+C) y ejecutar PEX.
;;;   Excel        : la seleccion (o la hoja activa) del Excel abierto.
;;; Las columnas se reconocen por su encabezado (NOMBRE, UBIC*/PROG*,
;;; N/ITEM/NRO). Sin encabezado se asume N, NOMBRE, UBICACION (o NOMBRE,
;;; UBICACION si solo hay 2 columnas). Se aceptan ubicaciones 2178.5,
;;; 2178,5 o 2+178.50.
;;;
;;; MODO Directo (modo 1):
;;;   Se elige una polilinea y el punto de inicio (Enter = extremo mas
;;;   cercano al punto donde se selecciono la polilinea). Cada elemento
;;;   se ubica a la distancia UBICACION medida sobre la polilinea desde
;;;   ese inicio.
;;; MODO Proyectar (modo 2):
;;;   Se elige la polilinea DESTINO (donde se colocan los elementos) y
;;;   luego la polilinea de REFERENCIA (donde se mide la UBICACION). En la
;;;   referencia se avanza la UBICACION, desde ese punto se traza la
;;;   perpendicular (en planta) y el elemento se coloca en la interseccion
;;;   con la polilinea destino mas cercana a la referencia.
;;;
;;; En ambos modos se pide la "ubicacion en el punto de inicio" (por
;;; defecto 0): sirve cuando la tabla trae progresivas absolutas y la
;;; polilinea empieza, por ejemplo, en la 2+000.
;;;
;;; Elemento:
;;;   Puntos  : punto COGO (Civil 3D). Nombre, descripcion y numero se
;;;             toman de las columnas que se configuren.
;;;   Bloques : bloque con atributos; se elige el atributo que recibe
;;;             NOMBRE y, opcionalmente, los que reciben N y UBICACION.
;;; Todo se configura en la linea de comandos al ejecutar PEX
;;; (opciones Modo / Elemento / Configurar) y se guarda en el dibujo.
;;;
;;; Soporta LWPOLYLINE, POLYLINE 2D/3D (con arcos), LINE, ARC y SPLINE.
;;; =====================================================================

(vl-load-com)

;;; ---------------- Configuracion (valores por defecto) ----------------
(setq *PE:APP* "PEX")              ; diccionario del dibujo donde se guarda la configuracion
(setq *PE:DEF*
  '(("MODO"     . "Directo")       ; Directo (modo 1) / Proyectar (modo 2)
    ("ELEM"     . "Puntos")        ; Puntos / Bloques
    ("ARCHIVO"  . "")              ; ultimo archivo usado
    ("CAPA"     . "PE-PUNTOS")     ; capa de puntos y bloques
    ("FUERA"    . "Omitir")        ; ubicaciones fuera de la polilinea: Omitir / Extrapolar
    ("LADO"     . "Ambos")         ; proyeccion: Ambos / Izquierda / Derecha
    ("DMAX"     . 0.0)             ; distancia maxima de proyeccion (0 = sin limite)
    ("FMTUB"    . "Decimal")       ; UBICACION en textos: Decimal / Progresiva
    ("DEC"      . 2)               ; decimales de UBICACION en textos
    ("P-NOMBRE" . "Nombre")        ; campo -> nombre del punto COGO
    ("P-DESC"   . "Nombre")        ; campo -> descripcion del punto COGO
    ("P-NUM"    . "Automatica")    ; numero del punto: Automatica / Tabla (N + desfase)
    ("P-DESF"   . 0)
    ("B-NOMBRE" . "")              ; nombre del bloque
    ("B-ATNOM"  . "")              ; atributo que recibe NOMBRE
    ("B-ATN"    . "")              ; atributo que recibe N
    ("B-ATUB"   . "")              ; atributo que recibe UBICACION
    ("B-ESC"    . 1.0)
    ("B-ROT"    . "Cero")))        ; Cero / Tangente (alineado a la polilinea)
(setq *PE:TOL*     1e-6)
(setq *PE:TOLEXT*  0.01)           ; inicio a menos de esto de un extremo = ese extremo
(setq *PE:MUESTREO* 1.0)           ; paso de muestreo para arcos/splines en el modo Proyectar
;; Campos de la tabla (Item = columna N)
(setq *PE:CAMPOS* "Nombre Item Ubicacion Vacio")

;;; ---------------- Configuracion guardada ----------------
(defun PE:Get (k / v)
  (setq v (vlax-ldata-get *PE:APP* k))
  (if (null v) (cdr (assoc k *PE:DEF*)) v))

(defun PE:Set (k v) (vlax-ldata-put *PE:APP* k v) v)

;;; ---------------- Entrada con valor por defecto ----------------
(defun PE:kw (msg opts k / r)
  (initget opts)
  (setq r (getkword (strcat "\n" msg " [" (vl-string-translate " " "/" opts) "] <" (PE:Get k) ">: ")))
  (if r (PE:Set k r) (PE:Get k)))

(defun PE:real (msg k bits / r)
  (initget bits)
  (setq r (getreal (strcat "\n" msg " <" (rtos (PE:Get k) 2 3) ">: ")))
  (if r (PE:Set k (float r)) (PE:Get k)))

(defun PE:int (msg k bits / r)
  (initget bits)
  (setq r (getint (strcat "\n" msg " <" (itoa (PE:Get k)) ">: ")))
  (if r (PE:Set k r) (PE:Get k)))

;; "." = vacio
(defun PE:str (msg k / r v)
  (setq v (PE:Get k)
        r (PE:Trim (getstring T (strcat "\n" msg " <" (if (= v "") "ninguno" v) ">: "))))
  (cond ((= r "") v) ((= r ".") (PE:Set k "")) (T (PE:Set k r))))

;;; ---------------- Utilidades de texto ----------------
(defun PE:Pad (s n) (while (< (strlen s) n) (setq s (strcat "0" s))) s)

(defun PE:Trim (s) (vl-string-trim " \t\r\n\"" s))

(defun PE:Split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))

(defun PE:Quitar (s c) (while (vl-string-search c s) (setq s (vl-string-subst "" c s))) s)

(defun PE:VarVal (v) (if (= (type v) 'VARIANT) (vlax-variant-value v) v))

;; Texto de una celda (numeros enteros sin decimales)
(defun PE:Txt (v)
  (setq v (PE:VarVal v))
  (cond ((null v) "")
        ((= (type v) 'STR) (PE:Trim v))
        ((= (type v) 'INT) (itoa v))
        ((and (= (type v) 'REAL) (equal v (fix v) 1e-9) (< (abs v) 2e9)) (itoa (fix v)))
        (T (vl-princ-to-string v))))

;; Numero de una celda: 2178.5 | 2178,5 | 2,178.50 | 2.178,50 | 2+178.50
(defun PE:Num (v / s p q a b)
  (setq v (PE:VarVal v))
  (cond
    ((numberp v) (float v))
    ((/= (type v) 'STR) nil)
    (T
     (setq s (PE:Quitar (PE:Trim v) " "))
     (if (and (setq p (vl-string-search "+" s)) (> p 0))
       ;; progresiva K+MMM.MM
       (if (and (setq a (PE:Num (substr s 1 p)))
                (setq b (PE:Num (substr s (+ p 2)))))
         (+ (* a 1000.0) b))
       (progn
         (setq p (vl-string-position (ascii ",") s nil T)
               q (vl-string-position (ascii ".") s nil T))
         (cond
           ((and p q (> p q)) (setq s (vl-string-translate "," "." (PE:Quitar s "."))))
           ((and p q)         (setq s (PE:Quitar s ",")))
           (p                 (setq s (vl-string-translate "," "." s))))
         (if (/= s "") (distof s 2)))))))

;; Progresiva K+MMM.MM
(defun PE:Prog (st dec / km m)
  (setq st (atof (rtos st 2 dec))
        km (fix (/ (+ (abs st) 1e-9) 1000.0))
        m  (- (abs st) (* km 1000.0)))
  (strcat (if (minusp st) "-" "") (itoa km) "+"
          (PE:Pad (rtos m 2 dec) (if (> dec 0) (+ 4 dec) 3))))

(defun PE:UbTxt (u)
  (if (= (PE:Get "FMTUB") "Progresiva")
    (PE:Prog u (PE:Get "DEC"))
    (rtos u 2 (PE:Get "DEC"))))

;; Valor de un campo de la fila (n nombre ubicacion)
(defun PE:Campo (fila c)
  (cond ((= c "Nombre")    (cadr fila))
        ((= c "Item")      (itoa (car fila)))
        ((= c "Ubicacion") (PE:UbTxt (caddr fila)))
        (T "")))

;;; ---------------- Lectura de datos ----------------
;; Valor de un rango de Excel -> lista de filas
(defun PE:ArrFilas (val)
  (setq val (PE:VarVal val))
  (if (= (type val) 'SAFEARRAY)
    (mapcar '(lambda (f) (mapcar 'PE:VarVal f)) (vlax-safearray->list val))
    (list (list val))))

;; Texto con tabulaciones/; /, -> lista de filas
(defun PE:TextoFilas (txt) (PE:LineasFilas (PE:Split (PE:Quitar txt "\r") "\n")))

(defun PE:LineasFilas (lineas / filas sep)
  (foreach l lineas
    (if (/= (PE:Trim l) "")
      (progn
        (setq sep (cond ((vl-string-search "\t" l) "\t")
                        ((vl-string-search ";" l) ";")
                        (T ",")))
        (setq filas (cons (mapcar 'PE:Trim (PE:Split l sep)) filas)))))
  (reverse filas))

(defun PE:LeerPortapapeles (/ html txt)
  (setq html (vlax-create-object "htmlfile"))
  (if html
    (progn
      (setq txt (vl-catch-all-apply
                  '(lambda ()
                     (vlax-invoke (vlax-get (vlax-get html 'ParentWindow) 'ClipboardData)
                                  'GetData "Text"))))
      (vlax-release-object html)))
  (if (and txt (not (vl-catch-all-error-p txt)) (= (type txt) 'STR))
    (PE:TextoFilas txt)
    (princ "\nNo se pudo leer texto del portapapeles. Copie las celdas en Excel (Ctrl+C) o use un archivo CSV.")))

(defun PE:LeerCSV (ruta / f l lineas)
  (if (setq f (open ruta "r"))
    (progn
      (while (setq l (read-line f)) (setq lineas (cons l lineas)))
      (close f)
      (PE:LineasFilas (reverse lineas)))))

(defun PE:LeerExcelArchivo (ruta / xl nuevo wb abierto filas r)
  (setq xl (vlax-get-object "Excel.Application"))
  (if (null xl) (setq xl (vlax-create-object "Excel.Application") nuevo T))
  (if (null xl)
    (princ "\nNo se pudo iniciar Excel. Guarde la tabla como CSV o use el portapapeles.")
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
          (setq r (vl-catch-all-apply
                    '(lambda ()
                       (vlax-get-property
                         (vlax-get-property (vlax-get-property wb 'ActiveSheet) 'UsedRange)
                         'Value2))))
          (if (not (vl-catch-all-error-p r)) (setq filas (PE:ArrFilas r)))
          (if (not abierto) (vlax-invoke-method wb 'Close :vlax-false))))
      (if nuevo (vlax-invoke-method xl 'Quit))
      (vlax-release-object xl)))
  filas)

;; Seleccion actual del Excel abierto (si es una sola celda: hoja activa)
(defun PE:LeerExcelAbierto (/ xl r filas)
  (setq xl (vlax-get-object "Excel.Application"))
  (if (null xl)
    (princ "\nNo hay un Excel abierto.")
    (progn
      (setq r (vl-catch-all-apply
                '(lambda (/ ur sel rg)
                   (setq ur  (vlax-get-property (vlax-get-property xl 'ActiveSheet) 'UsedRange)
                         sel (vlax-get-property xl 'Selection)
                         rg  (if (> (vlax-get-property sel 'Count) 1)
                               (vlax-invoke-method xl 'Intersect sel ur)
                               ur))
                   (if (null rg) (setq rg ur))
                   (vlax-get-property rg 'Value2))))
      (if (vl-catch-all-error-p r)
        (princ (strcat "\nNo se pudo leer el Excel abierto: " (vl-catch-all-error-message r)))
        (setq filas (PE:ArrFilas r)))
      (vlax-release-object xl)))
  filas)

;; Indice de la primera celda cuyo texto cumple el patron
(defun PE:Col (f pat / i r)
  (setq i 0)
  (foreach c f
    (if (and (null r) (wcmatch (strcase (PE:Txt c)) pat)) (setq r i))
    (setq i (1+ i)))
  r)

;; filas -> ((n nombre ubicacion) ...)
(defun PE:Datos (filas / pNom pUb pN cab iN iNom iUb res k f n nom ub)
  (setq pNom "*NOMBRE*,NAME,ID,CODIGO*,PUNTO*"
        pUb  "*UBIC*,*PROG*,*DIST*,KM*,ABSCISA*"
        pN   "N,N?,N??,`#,ITEM*,NRO*,NUM*")
  ;; Fila de encabezados
  (foreach f filas
    (if (and (null cab) (PE:Col f pNom) (PE:Col f pUb))
      (setq cab  f
            iNom (PE:Col f pNom)
            iUb  (PE:Col f pUb)
            iN   (PE:Col f pN))))
  (if cab (setq filas (cdr (member cab filas))))
  (setq k 0)
  (foreach f filas
    (if (null cab)
      (if (>= (length f) 3)
        (setq iN 0 iNom 1 iUb 2)
        (setq iN nil iNom 0 iUb 1)))
    (if (and (> (length f) (max iNom iUb))
             (setq ub (PE:Num (nth iUb f)))
             (/= (setq nom (PE:Txt (nth iNom f))) ""))
      (progn
        (setq k (1+ k)
              n (if (and iN (setq n (PE:Num (nth iN f)))) (fix (+ n 0.5)) k)
              res (cons (list n nom ub) res)))))
  (reverse res))

;; Dialogo para elegir el Excel/CSV, abierto en la carpeta del dibujo actual
(defun PE:ElegirArchivo (/ dir ult ruta)
  (setq dir (getvar "DWGPREFIX")
        ult (PE:Get "ARCHIVO"))
  ;; si el ultimo archivo usado esta en la misma carpeta, se propone ese
  (setq ruta (getfiled "Seleccione la tabla (Excel o CSV)"
                       (if (and (/= ult "") (findfile ult)
                                (= (strcase (vl-filename-directory ult))
                                   (strcase (vl-string-right-trim "\\" dir))))
                         ult
                         dir)
                       "xlsx;xlsm;xls;csv;txt" 0))
  (if ruta (PE:Set "ARCHIVO" ruta))
  ruta)

(defun PE:LeerDatos (/ org ruta filas)
  (initget "Archivo Portapapeles Excel")
  (setq org (getkword "\nLeer la tabla desde [Archivo/Portapapeles/Excel] <Archivo>: "))
  (if (null org) (setq org "Archivo"))
  (cond
    ((= org "Portapapeles") (setq filas (PE:LeerPortapapeles)))
    ((= org "Excel")        (setq filas (PE:LeerExcelAbierto)))
    (T
     (setq ruta (PE:ElegirArchivo))
     (if (null ruta) (princ "\nNo se eligio archivo."))
     (if ruta
       (progn
         (princ (strcat "\nLeyendo: " ruta))
         (setq filas (if (wcmatch (strcase ruta) "*.CSV,*.TXT")
                       (PE:LeerCSV ruta)
                       (PE:LeerExcelArchivo ruta)))))))
  (if (= (type filas) 'LIST) (PE:Datos filas)))

;;; ---------------- Geometria ----------------
(defun PE:Len (e) (vlax-curve-getDistAtParam e (vlax-curve-getEndParam e)))

(defun PE:D2 (a b) (distance (list (car a) (cadr a)) (list (car b) (cadr b))))

;; Vector unitario en planta (multiplicado por sg); nil si es vertical
(defun PE:Unit2 (v sg / l)
  (setq l (sqrt (+ (* (car v) (car v)) (* (cadr v) (cadr v)))))
  (if (> l 1e-9) (list (* sg (/ (car v) l)) (* sg (/ (cadr v) l)) 0.0)))

(defun PE:Unit (v / l)
  (setq l (distance '(0.0 0.0 0.0) v))
  (if (> l 1e-12) (mapcar '(lambda (x) (/ x l)) v)))

;; Distancia sobre la curva del punto (WCS) mas cercano a p (en planta)
(defun PE:DistEn (e p / c par)
  (setq c (vl-catch-all-apply 'vlax-curve-getClosestPointToProjection (list e p '(0.0 0.0 1.0))))
  (if (or (null c) (vl-catch-all-error-p c))
    (setq c (vlax-curve-getClosestPointTo e p)))
  (setq par (vlax-curve-getParamAtPoint e c))
  (if par (vlax-curve-getDistAtParam e par) (vlax-curve-getDistAtPoint e c)))

;; Punto, tangente (sentido de dibujo) y parametro a la distancia d.
;; Fuera de la curva: nil, o extrapolado sobre la tangente del extremo.
(defun PE:PtTan (e d len / par p tg dd)
  (cond
    ((and (>= d (- *PE:TOL*)) (<= d (+ len *PE:TOL*)))
     (setq par (cond ((<= d *PE:TOL*) (vlax-curve-getStartParam e))
                     ((>= d (- len *PE:TOL*)) (vlax-curve-getEndParam e))
                     (T (vlax-curve-getParamAtDist e d))))
     (list (vlax-curve-getPointAtParam e par) (vlax-curve-getFirstDeriv e par) par))
    ((= (PE:Get "FUERA") "Extrapolar")
     (if (< d 0.0)
       (setq par (vlax-curve-getStartParam e) p (vlax-curve-getStartPoint e) dd d)
       (setq par (vlax-curve-getEndParam e)   p (vlax-curve-getEndPoint e)   dd (- d len)))
     (setq tg (PE:Unit (vlax-curve-getFirstDeriv e par)))
     (list (mapcar '(lambda (a b) (+ a (* b dd))) p tg) tg nil))))

;; Seleccion de una curva. Devuelve (ename puntoWCS)
(defun PE:SelCurva (msg / s tp ok ed)
  (while (not ok)
    (setvar "ERRNO" 0)
    (setq s (entsel msg))
    (cond
      ((null s)
       (if (= (getvar "ERRNO") 7)
         (princ "\nNo se selecciono nada, intente de nuevo.")
         (exit)))
      ((not (member (setq tp (cdr (assoc 0 (setq ed (entget (car s))))))
                    '("LWPOLYLINE" "POLYLINE" "LINE" "ARC" "SPLINE")))
       (princ (strcat "\nObjeto no valido (" tp "). Seleccione una polilinea, linea, arco o spline.")))
      ((and (= tp "POLYLINE") (/= 0 (logand 80 (cdr (assoc 70 ed)))))
       (princ "\nLas mallas no son validas."))
      (T (setq ok T))))
  (list (car s) (trans (cadr s) 1 0)))

;; Inicio y sentido de medicion sobre la curva. Devuelve (s0 sentido)
(defun PE:Origen (e pk len / pt q s0 sg)
  (setq pt (getpoint "\nPunto de inicio sobre la polilinea <extremo mas cercano a la seleccion>: "))
  (if (null pt)
    (progn
      (if (<= (PE:D2 pk (vlax-curve-getStartPoint e)) (PE:D2 pk (vlax-curve-getEndPoint e)))
        (setq s0 0.0 sg 1)
        (setq s0 len sg -1))
      (princ (strcat "\nInicio: extremo " (if (= sg 1) "inicial" "final") " de la polilinea.")))
    (progn
      (setq s0 (PE:DistEn e (trans pt 1 0)))
      (cond
        ((<= s0 *PE:TOLEXT*) (setq s0 0.0 sg 1))
        ((>= s0 (- len *PE:TOLEXT*)) (setq s0 len sg -1))
        (T
         (setq q (getpoint pt "\nIndique hacia donde avanzar <hacia el extremo mas lejano>: "))
         (setq sg (cond (q (if (> (PE:DistEn e (trans q 1 0)) s0) 1 -1))
                        ((>= (- len s0) s0) 1)
                        (T -1)))))
      (princ (strcat "\nInicio a " (rtos s0 2 2) " del comienzo de la polilinea, avanzando hacia su "
                     (if (= sg 1) "final." "comienzo.")))))
  (list s0 sg))

;;; ---------------- Modo Proyectar ----------------
;; Parametros de muestreo de la curva destino (vertices + subdivision de arcos)
(defun PE:Params (e / tp sp ep i k p pb pm res len n j)
  (setq tp (cdr (assoc 0 (entget e)))
        sp (vlax-curve-getStartParam e)
        ep (vlax-curve-getEndParam e))
  (cond
    ((= tp "LINE") (list sp ep))
    ((member tp '("LWPOLYLINE" "POLYLINE"))
     (setq i sp)
     (while (< i ep)
       (setq res (cons i res)
             p   (vlax-curve-getPointAtParam e i)
             pb  (vlax-curve-getPointAtParam e (min ep (1+ i)))
             pm  (vlax-curve-getPointAtParam e (min ep (+ i 0.5))))
       ;; tramo en arco: subdividir
       (if (> (distance pm (mapcar '(lambda (a b) (/ (+ a b) 2.0)) p pb)) 1e-6)
         (progn
           (setq k 1)
           (while (< k 16)
             (if (< (+ i (/ k 16.0)) ep) (setq res (cons (+ i (/ k 16.0)) res)))
             (setq k (1+ k)))))
       (setq i (1+ i)))
     (reverse (cons ep res)))
    (T
     (setq len (PE:Len e)
           n   (min 5000 (max 64 (fix (/ len *PE:MUESTREO*))))
           j   1
           res (list sp))
     (while (< j n)
       (setq res (cons (vlax-curve-getParamAtDist e (* len (/ (float j) n))) res)
             j   (1+ j)))
     (reverse (cons ep res)))))

;; Posicion de la curva en el parametro, a lo largo de tv desde pr (en planta)
(defun PE:Fx (e par pr tv / q)
  (setq q (vlax-curve-getPointAtParam e par))
  (+ (* (- (car q) (car pr)) (car tv)) (* (- (cadr q) (cadr pr)) (cadr tv))))

;; Intersecciones de la perpendicular por pr (direccion de avance tv) con la curva e.
;; Devuelve ((s punto param) ...) con s = distancia (+ izquierda, - derecha)
(defun PE:Cortes (e prs pr tv / a b fa fb flo lo hi m fm res)
  (setq a (car prs) fa (PE:Fx e a pr tv))
  (if (equal fa 0.0 1e-9) (setq res (list a)))
  (foreach b (cdr prs)
    (setq fb (PE:Fx e b pr tv))
    (cond
      ((equal fb 0.0 1e-9) (setq res (cons b res)))
      ((and (not (equal fa 0.0 1e-9)) (< (* fa fb) 0.0))
       (setq lo a hi b flo fa)
       (repeat 60
         (setq m  (/ (+ lo hi) 2.0)
               fm (PE:Fx e m pr tv))
         (if (< (* flo fm) 0.0) (setq hi m) (setq lo m flo fm)))
       (setq res (cons (/ (+ lo hi) 2.0) res))))
    (setq a b fa fb))
  (mapcar '(lambda (par / q)
             (setq q (vlax-curve-getPointAtParam e par))
             (list (- (* (car tv) (- (cadr q) (cadr pr))) (* (cadr tv) (- (car q) (car pr))))
                   q par))
          res))

;; La interseccion valida mas cercana a la referencia
(defun PE:MasCercano (cs / lado dmax mejor)
  (setq lado (PE:Get "LADO") dmax (PE:Get "DMAX"))
  (foreach c cs
    (if (and (cond ((= lado "Izquierda") (> (car c) -1e-6))
                   ((= lado "Derecha")   (< (car c) 1e-6))
                   (T T))
             (or (<= dmax 0.0) (<= (abs (car c)) dmax))
             (or (null mejor) (< (abs (car c)) (abs (car mejor)))))
      (setq mejor c)))
  mejor)

;;; ---------------- Elementos ----------------
(defun PE:Civil (/ app res)
  (foreach ver '("14.0" "13.9" "13.8" "13.7" "13.6" "13.5" "13.4" "13.3" "13.2" "13.0")
    (if (not app)
      (progn
        (setq res (vl-catch-all-apply
                    'vla-GetInterfaceObject
                    (list (vlax-get-acad-object)
                          (strcat "AeccXUiLand.AeccApplication." ver))))
        (if (not (vl-catch-all-error-p res)) (setq app res)))))
  app)

;; Crea el punto. Devuelve texto con avisos ("" si todo bien) o nil si fallo.
(defun PE:AddPunto (fila pt / p v r av)
  (setq av "")
  (if *PE:PTS*
    (progn
      (setq p (vl-catch-all-apply 'vlax-invoke-method (list *PE:PTS* 'Add (vlax-3d-point pt))))
      (if (vl-catch-all-error-p p)
        (setq av nil)
        (progn
          (vl-catch-all-apply 'vlax-put-property (list p 'Layer (PE:Get "CAPA")))
          (if (/= (setq v (PE:Campo fila (PE:Get "P-DESC"))) "")
            (vl-catch-all-apply 'vlax-put-property (list p 'RawDescription v)))
          (if (/= (setq v (PE:Campo fila (PE:Get "P-NOMBRE"))) "")
            (if (vl-catch-all-error-p (vl-catch-all-apply 'vlax-put-property (list p 'Name v)))
              (setq av (strcat av "  AVISO: nombre \"" v "\" no asignado (duplicado?)"))))
          (if (= (PE:Get "P-NUM") "Tabla")
            (if (vl-catch-all-error-p
                  (vl-catch-all-apply 'vlax-put-property
                                      (list p 'Number (+ (car fila) (PE:Get "P-DESF")))))
              (setq av (strcat av "  AVISO: numero " (itoa (+ (car fila) (PE:Get "P-DESF")))
                               " ocupado, se dejo el " (PE:Txt (vlax-get-property p 'Number))))))
          (setq r (vl-catch-all-apply 'vlax-get-property (list p 'Number)))
          (if (not (vl-catch-all-error-p r))
            (setq av (strcat "  [punto " (PE:Txt r) "]" av))))))
    ;; Sin Civil 3D: punto AutoCAD
    (if (null (entmakex (list '(0 . "POINT") (cons 8 (PE:Get "CAPA")) (cons 10 pt))))
      (setq av nil)))
  av)

(defun PE:AddBloque (fila pt tv / esc ang b r av tg v)
  (setq esc (PE:Get "B-ESC")
        ang (if (and tv (= (PE:Get "B-ROT") "Tangente")) (atan (cadr tv) (car tv)) 0.0)
        av  "")
  (setq b (vl-catch-all-apply 'vla-InsertBlock
                              (list *PE:ESP* (vlax-3d-point pt) *PE:BLQ* esc esc esc ang)))
  (if (vl-catch-all-error-p b)
    (setq av nil)
    (progn
      ;; Insertado desde archivo: en adelante se usa la definicion del dibujo
      (setq *PE:BLQ* (vla-get-EffectiveName b))
      (vl-catch-all-apply 'vla-put-Layer (list b (PE:Get "CAPA")))
      (setq r 0)
      (if (= (vla-get-HasAttributes b) :vlax-true)
        (foreach a (vlax-invoke b 'GetAttributes)
          (setq tg (strcase (vla-get-TagString a)) v nil)
          (cond ((= tg (strcase (PE:Get "B-ATNOM"))) (setq v (cadr fila)))
                ((= tg (strcase (PE:Get "B-ATN")))   (setq v (itoa (car fila))))
                ((= tg (strcase (PE:Get "B-ATUB")))  (setq v (PE:UbTxt (caddr fila)))))
          (if v (progn (vla-put-TextString a v) (setq r (1+ r))))))
      (if (and (= r 0) (/= (PE:Get "B-ATNOM") ""))
        (setq av "  AVISO: el bloque no tiene los atributos configurados"))))
  av)

;;; ---------------- Bloques: definicion y atributos ----------------
;; Nombre (o ruta .dwg) del bloque, o nil si no existe
(defun PE:BloqueOK (n)
  (cond ((= n "") nil)
        ((tblsearch "BLOCK" n) n)
        ((findfile (strcat n ".dwg")))
        ((and (wcmatch (strcase n) "*.DWG") (findfile n)))))

(defun PE:Tags (n / def res)
  (if (tblsearch "BLOCK" n)
    (progn
      (setq def (vla-item (vla-get-Blocks (vla-get-ActiveDocument (vlax-get-acad-object))) n))
      (vlax-for o def
        (if (= (vla-get-ObjectName o) "AcDbAttributeDefinition")
          (setq res (cons (strcase (vla-get-TagString o)) res))))
      (reverse res))))

(defun PE:ConfBloque (/ n ok tags g)
  (while (not ok)
    (setq n (PE:str "Nombre del bloque (o ruta .dwg)" "B-NOMBRE"))
    (cond ((PE:BloqueOK n) (setq ok T))
          ((= n "") (princ "\nIndique un nombre de bloque."))
          (T (princ (strcat "\nEl bloque \"" n "\" no existe en el dibujo ni en las rutas de soporte.")))))
  (setq tags (PE:Tags n))
  (if tags
    (progn
      (princ (strcat "\nAtributos del bloque: "
                     (substr (apply 'strcat (mapcar '(lambda (x) (strcat ", " x)) tags)) 3)))
      ;; Sugerencia para NOMBRE si aun no hay atributo valido
      (if (not (member (strcase (PE:Get "B-ATNOM")) tags))
        (progn
          (foreach x tags (if (and (null g) (wcmatch x "*NOM*,*NAME*,*ID*,*COD*")) (setq g x)))
          (PE:Set "B-ATNOM" (if g g (car tags))))))
    (princ "\nEl bloque no tiene atributos definidos (o se cargara desde archivo)."))
  (PE:str "Atributo que recibe NOMBRE (\".\" = ninguno)" "B-ATNOM")
  (PE:str "Atributo que recibe N (\".\" = ninguno)" "B-ATN")
  (PE:str "Atributo que recibe UBICACION (\".\" = ninguno)" "B-ATUB")
  (foreach k '("B-ATNOM" "B-ATN" "B-ATUB")
    (if (and tags (/= (PE:Get k) "") (not (member (strcase (PE:Get k)) tags)))
      (princ (strcat "\nAVISO: el atributo \"" (PE:Get k) "\" no existe en el bloque."))))
  (PE:real "Escala del bloque" "B-ESC" 6)
  (PE:kw "Rotacion del bloque" "Cero Tangente" "B-ROT"))

(defun PE:ConfPuntos ()
  (princ "\nCampos: Nombre = NOMBRE, Item = N, Ubicacion = UBICACION, Vacio = no asignar.")
  (PE:kw "Nombre del punto COGO desde" *PE:CAMPOS* "P-NOMBRE")
  (PE:kw "Descripcion del punto desde" *PE:CAMPOS* "P-DESC")
  (if (= (PE:kw "Numero del punto" "Automatica Tabla" "P-NUM") "Tabla")
    (PE:int "Desfase (numero = N + desfase)" "P-DESF" 0)))

(defun PE:ConfGeneral ()
  (PE:str "Capa de puntos y bloques" "CAPA")
  (if (= (PE:Get "CAPA") "") (PE:Set "CAPA" "0"))
  (PE:kw "Ubicaciones fuera de la polilinea" "Omitir Extrapolar" "FUERA")
  (PE:kw "Modo Proyectar: buscar interseccion hacia" "Ambos Izquierda Derecha" "LADO")
  (PE:real "Modo Proyectar: distancia maxima de proyeccion (0 = sin limite)" "DMAX" 4)
  (PE:kw "Formato de UBICACION en textos" "Decimal Progresiva" "FMTUB")
  (PE:int "Decimales de UBICACION en textos" "DEC" 4))

(defun PE:Configurar (/ op)
  (while (progn
           (initget "Puntos Bloques Generales")
           (setq op (getkword "\nConfigurar [Puntos/Bloques/Generales] <Volver>: ")))
    (cond ((= op "Puntos")  (PE:ConfPuntos))
          ((= op "Bloques") (PE:ConfBloque))
          (T                (PE:ConfGeneral)))))

(defun PE:Estado ()
  (strcat "\nPEX  Modo: " (PE:Get "MODO")
          (if (= (PE:Get "MODO") "Directo") " (sobre la polilinea)" " (perpendicular desde la referencia)")
          " | Elemento: "
          (if (= (PE:Get "ELEM") "Puntos")
            (strcat "Puntos COGO (nombre: " (PE:Get "P-NOMBRE") ", descripcion: " (PE:Get "P-DESC")
                    ", numero: " (PE:Get "P-NUM") ")")
            (strcat "Bloque " (if (= (PE:Get "B-NOMBRE") "") "(sin definir)" (PE:Get "B-NOMBRE"))
                    " (NOMBRE -> " (if (= (PE:Get "B-ATNOM") "") "-" (PE:Get "B-ATNOM")) ")"))
          " | Capa: " (PE:Get "CAPA")))

;;; ---------------- Comando principal ----------------
(defun c:PEX (/ *error* doc oldDz op datos modo elem e pk eA eB len org s0 sg prs prog0
                 lo hi fila dd r pt tv pr c av msg nOk nOmit lay)
  (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))

  (defun *error* (msg)
    (if oldDz (setvar "DIMZIN" oldDz))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  ;; Menu de opciones
  (while (progn
           (princ (PE:Estado))
           (initget "Modo Elemento Configurar")
           (setq op (getkword "\n[Modo/Elemento/Configurar] <Continuar>: ")))
    (cond
      ((= op "Modo") (PE:kw "Modo" "Directo Proyectar" "MODO"))
      ((= op "Elemento")
       (if (= (PE:kw "Colocar" "Puntos Bloques" "ELEM") "Bloques")
         (PE:ConfBloque)
         (PE:ConfPuntos)))
      (T (PE:Configurar))))
  (setq modo (PE:Get "MODO") elem (PE:Get "ELEM"))

  ;; Elemento
  (setq *PE:PTS* nil *PE:BLQ* nil)
  (if (= elem "Bloques")
    (if (null (setq *PE:BLQ* (PE:BloqueOK (PE:Get "B-NOMBRE"))))
      (progn (princ "\nConfigure un bloque valido (opcion Elemento > Bloques).") (exit))))
  (if (= elem "Puntos")
    (if (setq c (PE:Civil))
      (setq *PE:PTS* (vlax-get-property (vlax-get-property c 'ActiveDocument) 'Points))
      (princ "\nAVISO: no se pudo conectar con Civil 3D; se crearan puntos de AutoCAD sin nombre.")))

  ;; Tabla
  (setq datos (PE:LeerDatos))
  (if (null datos) (progn (princ "\nNo se encontraron filas con NOMBRE y UBICACION validos.") (exit)))
  (princ (strcat "\n" (itoa (length datos)) " fila(s) leidas. Primera: "
                 (itoa (car (car datos))) " " (cadr (car datos)) " " (rtos (caddr (car datos)) 2 2)
                 "  Ultima: " (itoa (car (last datos))) " " (cadr (last datos)) " "
                 (rtos (caddr (last datos)) 2 2)))

  ;; Geometria
  (if (= modo "Directo")
    (progn
      (setq r  (PE:SelCurva "\nSeleccione la polilinea (cerca del extremo de inicio): ")
            e  (car r) pk (cadr r) len (PE:Len e)))
    (progn
      (setq eA (car (PE:SelCurva "\nSeleccione la polilinea DESTINO (donde se colocan los elementos): ")))
      (redraw eA 3)
      (setq r (PE:SelCurva "\nSeleccione la polilinea de REFERENCIA (donde se mide la ubicacion, cerca del inicio): "))
      (redraw eA 4)
      (if (eq (car r) eA)
        (progn (princ "\nLa referencia debe ser distinta de la polilinea destino.") (exit)))
      (setq e (car r) pk (cadr r) len (PE:Len e)
            prs (PE:Params eA))))
  (setq org (PE:Origen e pk len) s0 (car org) sg (cadr org))
  (initget 0)
  (setq prog0 (getreal "\nUbicacion (progresiva) en el punto de inicio <0.00>: "))
  (if (null prog0) (setq prog0 0.0))
  ;; Rango de ubicaciones disponibles sobre la polilinea
  (if (= sg 1)
    (setq lo (- prog0 s0) hi (+ prog0 (- len s0)))
    (setq lo (- prog0 (- len s0)) hi (+ prog0 s0)))
  (princ (strcat "\nLongitud " (rtos len 2 2) " -> ubicaciones de " (rtos lo 2 2) " a " (rtos hi 2 2)))

  ;; Espacio donde se insertan los bloques: el de la polilinea destino
  (setq lay (cdr (assoc 410 (entget (if eA eA e)))))
  (setq *PE:ESP* (if (or (null lay) (= (strcase lay) "MODEL"))
                   (vla-get-ModelSpace doc)
                   (vla-get-Block (vla-item (vla-get-Layouts doc) lay))))

  (setq oldDz (getvar "DIMZIN"))
  (setvar "DIMZIN" 0)
  (vla-StartUndoMark doc)
  (if (not (tblsearch "LAYER" (PE:Get "CAPA")))
    (vla-Add (vla-get-Layers doc) (PE:Get "CAPA")))

  (setq nOk 0 nOmit 0)
  (foreach fila datos
    (setq dd (- (caddr fila) prog0)
          pt nil tv nil msg nil
          r  (PE:PtTan e (+ s0 (* sg dd)) len))
    (cond
      ((null r)
       (setq msg (strcat "OMITIDO: fuera de la polilinea" (if (= modo "Directo") "" " de referencia")
                         " (rango " (rtos lo 2 2) " a " (rtos hi 2 2) ")")))
      ((= modo "Directo")
       (setq pt (car r) tv (PE:Unit2 (cadr r) sg)))
      (T
       (setq pr (car r) tv (PE:Unit2 (cadr r) sg))
       (cond
         ((null tv) (setq msg "OMITIDO: tangente vertical en la referencia"))
         ((null (setq c (PE:MasCercano (PE:Cortes eA prs pr tv))))
          (setq msg (strcat "OMITIDO: la perpendicular no corta la polilinea destino"
                            (if (> (PE:Get "DMAX") 0.0)
                              (strcat " a menos de " (rtos (PE:Get "DMAX") 2 2))
                              "")
                            (if (/= (PE:Get "LADO") "Ambos") (strcat " hacia la " (PE:Get "LADO")) ""))))
         (T
          (setq pt (cadr c))
          (grdraw (trans pr 0 1) (trans pt 0 1) 2 1)
          ;; tangente del destino orientada como la referencia (para la rotacion)
          (if (setq r (PE:Unit2 (vlax-curve-getFirstDeriv eA (caddr c)) 1))
            (setq tv (if (< (+ (* (car r) (car tv)) (* (cadr r) (cadr tv))) 0.0)
                       (PE:Unit2 r -1)
                       r)))
          (setq msg (strcat "proyeccion " (rtos (abs (car c)) 2 2)
                            (if (> (car c) 0) " a la izquierda" " a la derecha")))))))
    (if pt
      (progn
        (if (or (< (caddr fila) (- lo *PE:TOL*)) (> (caddr fila) (+ hi *PE:TOL*)))
          (setq msg (strcat "AVISO: extrapolado, fuera de la polilinea" (if (= modo "Directo") "" " de referencia") (if msg (strcat ", " msg) ""))))
        (setq av (if (= elem "Puntos") (PE:AddPunto fila pt) (PE:AddBloque fila pt tv)))
        (if av
          (setq nOk (1+ nOk) msg (strcat "OK" (if msg (strcat " (" msg ")") "") av))
          (setq nOmit (1+ nOmit) msg "ERROR: no se pudo crear el elemento")))
      (setq nOmit (1+ nOmit)))
    (princ (strcat "\n  " (itoa (car fila)) "  " (cadr fila) "  " (PE:UbTxt (caddr fila)) "  -> " msg)))

  (vla-EndUndoMark doc)
  (setvar "DIMZIN" oldDz)
  (princ (strcat "\n\nListo: " (itoa nOk) " "
                 (if (= elem "Puntos") (if *PE:PTS* "punto(s) COGO" "punto(s)") "bloque(s)")
                 " en la capa " (PE:Get "CAPA")
                 (if (> nOmit 0) (strcat ", " (itoa nOmit) " fila(s) omitida(s) (ver detalle arriba)") "")
                 "."
                 (if (= modo "Proyectar") "\nLas lineas de proyeccion son temporales (REGEN las borra)." "")))
  (princ))

(princ "\nPuntosExcel cargado. Comando: PEX")
(princ)
