;;; ===========================================================================
;;;  GRAB.lsp  (v1.0)
;;;  Grabador de pasos: registra en un log cada comando, capa y objeto
;;;  afectado mientras se trabaja, para luego convertir ese log en un LISP
;;;  final generalizado (lo genera Claude a partir del log).
;;;
;;;  Comandos:
;;;    GRAB        Menu del grabador. La linea de comandos muestra
;;;                  detenido:  [Iniciar/Lista/Archivo] <Iniciar>
;;;                  grabando:  [Lista/Pausa/Detener/Archivo] <Lista>
;;;    GRABPASOS   Abre directamente la lista de pasos.
;;;
;;;  Opciones:
;;;    Iniciar   Instala los reactores y empieza a grabar. Si ya existe un log
;;;              para este dibujo pregunta si Continuar o empezar uno Nuevo
;;;              (el anterior se renombra con la fecha).
;;;    Lista     Cuadro de dialogo con los pasos grabados (ver abajo).
;;;    Pausa     Deja de grabar sin quitar los reactores (Reanudar sigue).
;;;    Detener   Guarda el log y quita los reactores.
;;;    Archivo   Abre el log en el Bloc de notas.
;;;
;;;  Que se graba en cada paso:
;;;    comando (o rutina LISP completa como un solo paso), hora, capa actual,
;;;    objetos creados / modificados (antes y despues) / borrados con sus
;;;    datos DXF, capas usadas y variables de sistema cambiadas.
;;;    AutoLISP NO puede leer lo que se escribe en la linea de comandos
;;;    (puntos, opciones): se guarda el RESULTADO de cada comando.
;;;
;;;  UNDO / U / Ctrl+Z:
;;;    Los pasos deshechos salen del log. Se usa la cantidad que informa
;;;    AutoCAD (U = 1, UNDO n, UNDO Atras hasta la marca) y ademas se verifica
;;;    contra el dibujo (si los objetos creados por un paso ya no existen, el
;;;    paso se deshizo). REDO / MREDO los devuelven al log.
;;;
;;;  Lista de pasos (GRAB > Lista o GRABPASOS):
;;;    Seleccione una o varias filas y pulse "Quitar...":
;;;    - Si son las ultimas filas: aplica UNDO hasta dejar el dibujo como
;;;      estaba despues del paso anterior (o, si prefiere, solo las omite).
;;;    - Si hay un paso intermedio: pregunta si Deshacer hasta ese punto
;;;      (se pierden tambien los pasos posteriores) o Solo omitir (el dibujo
;;;      no cambia y el LISP final no incluye esos pasos). Al omitir se
;;;      revisan dependencias: si un paso posterior modifica o borra un
;;;      objeto creado por el omitido, o usa una capa, bloque o estilo creado
;;;      por el, se ofrece omitirlo tambien. Los que queden marcan DEPENDE.
;;;    - "Restaurar omitidos" vuelve a incluir pasos omitidos.
;;;    Los pasos sin efecto (ZOOM, PAN, consultas) se ocultan, pero se
;;;    conservan en el log para que la cuenta de UNDO no se descuadre.
;;;
;;;  Log: <carpeta del dibujo>\<dibujo>_GRAB.log (si el dibujo no tiene
;;;  nombre, en la carpeta temporal). Una lista AutoLISP por linea; el
;;;  formato se explica en la cabecera del propio archivo.
;;;
;;;  Limitaciones conocidas:
;;;    - Lo que se haga en PAUSA no queda en el log, pero UNDO tambien lo
;;;      deshace: evite deshacer desde la lista pasos anteriores a una pausa.
;;;    - Si el dibujo se cierra, los pasos de sesiones anteriores ya no se
;;;      pueden deshacer desde la lista (solo omitir).
;;;    - Los objetos que existian antes y se borran pueden quedar con datos
;;;      parciales (AutoCAD no deja leerlos una vez borrados).
;;;
;;;  Nota: los textos del programa van sin tildes para evitar problemas de
;;;  codificacion al cargar el archivo.
;;; ===========================================================================

(vl-load-com)

;; ---- Configuracion --------------------------------------------------------
(setq *GRAB-ECO*      T)     ; T = muestra cada paso grabado en la linea de comandos
(setq *GRAB-DEPURAR*  T)     ; T = muestra los errores internos de los reactores
(setq *GRAB-MS-FUSION* 1500) ; cambios fuera de comando que llegan hasta estos
                             ; milisegundos despues de un paso se suman a ese paso
;; Comandos que no se graban (no forman parte del historial de UNDO)
(setq *GRAB-NOREG*
  "QSAVE,SAVE,SAVEAS,SAVEALL,PLOT,PUBLISH,CLOSE,CLOSEALL,QUIT,EXIT,OPEN,NEW,QNEW,HELP,EXPORT,WBLOCK")
;; Variables de sistema que no interesan
(setq *GRAB-VARS-IGNORAR*
  (strcat "LASTPOINT,LASTPROMPT,LASTANGLE,CMDNAMES,CMDACTIVE,DBMOD,ERRNO,DIASTAT,"
          "CDATE,DATE,MILLISECS,TD*,SAVETIME,VIEW*,TARGET,EXTMIN,EXTMAX,VSMIN,VSMAX,"
          "SCREENSIZE,DWGTITLED,DWGNAME,DWGPREFIX,AREA,PERIMETER,DISTANCE,UNDOCTL,"
          "UNDOMARKS,SELECTION*,LOCALE,REFEDITNAME,HPLASTPATTERN"))
;; Tipos de objeto que no se registran (diccionarios y objetos internos)
(setq *GRAB-TIPOS-IGN*
  '("DICTIONARY" "ACDBDICTIONARYWDFLT" "DICTIONARYVAR" "VPORT" "LAYOUT"
    "ACDBPLACEHOLDER" "SORTENTSTABLE" "APPID" "BLOCK" "ENDBLK" "SEQEND"
    "SPATIAL_FILTER" "SPATIAL_INDEX" "LAYER_INDEX" "IDBUFFER" "MATERIAL"
    "VISUALSTYLE" "SCALE" "PLOTSETTINGS" "XRECORD" "VERTEX"))

;; ---- Estado (no se reinicia si el archivo se vuelve a cargar) -------------
(if (null *GRAB-PROF*)  (setq *GRAB-PROF* 0))
(if (null *GRAB-SIG*)   (setq *GRAB-SIG* 1))
(if (null *GRAB-BASE*)  (setq *GRAB-BASE* 0))

;;; ===========================================================================
;;; UTILIDADES
;;; ===========================================================================
(defun grab:v (p k) (cdr (assoc k p)))

;; Pone (o quita, si v es nil) una clave en una lista de asociacion
(defun grab:poner (p k v / x)
  (setq x (assoc k p))
  (cond ((null v) (if x (vl-remove x p) p))
        (x (subst (cons k v) x p))
        (t (append p (list (cons k v))))))

(defun grab:log-set (i p / j r)
  (setq j 0)
  (foreach x *GRAB-LOG* (setq r (cons (if (= j i) p x) r) j (1+ j)))
  (setq *GRAB-LOG* (reverse r)))

(defun grab:unir (l sep / s)
  (foreach x l (setq s (if s (strcat s sep x) x)))
  (if s s ""))

(defun grab:unicos (l / r)
  (foreach x l (if (not (member x r)) (setq r (cons x r))))
  (reverse r))

(defun grab:interseca (a b)
  (grab:unicos (vl-remove-if-not '(lambda (x) (member x b)) a)))

(defun grab:primeros (l n / r)
  (while (and l (> n 0)) (setq r (cons (car l) r) l (cdr l) n (1- n)))
  (reverse r))

(defun grab:corta (s n)
  (if (> (strlen s) n) (strcat (substr s 1 (- n 2)) "..") s))

;; Fecha y hora "AAAA-MM-DD hh:mm:ss"
(defun grab:hora (/ s d h)
  (setq s (rtos (getvar "CDATE") 2 6)
        d (substr s 1 8)
        h (if (vl-string-search "." s) (substr s 10) ""))
  (while (< (strlen h) 6) (setq h (strcat h "0")))
  (strcat (substr d 1 4) "-" (substr d 5 2) "-" (substr d 7 2) " "
          (substr h 1 2) ":" (substr h 3 2) ":" (substr h 5 2)))

(defun grab:entget (e / d)
  (setq d (vl-catch-all-apply 'entget (list e '("*"))))
  (if (vl-catch-all-error-p d) nil d))

(defun grab:existe (h / e)
  (and h (setq e (handent h)) (grab:entget e)))

(defun grab:dx-h (h / e)
  (if (and h (setq e (handent h))) (grab:entget e)))

;; Handle de un ename, como "H:<handle>"
(defun grab:ename-h (e / d)
  (setq d (vl-catch-all-apply 'entget (list e)))
  (strcat "H:" (if (and d (not (vl-catch-all-error-p d)) (cdr (assoc 5 d)))
                 (cdr (assoc 5 d)) "?")))

;; DXF serializable: sin -1 y con las referencias como "H:<handle>"
(defun grab:ser (dx)
  (mapcar
    '(lambda (p)
       (if (and (listp p) (= (type (cdr p)) 'ENAME))
         (cons (car p) (grab:ename-h (cdr p)))
         p))
    (vl-remove-if '(lambda (p) (and (listp p) (equal (car p) -1))) dx)))

(defun grab:btr-valido (n)
  (setq n (strcase n))
  (or (wcmatch n "`*MODEL_SPACE,`*PAPER_SPACE*") (not (wcmatch n "`**"))))

;; Clase de un objeto segun su DXF:
;;   ENT entidad grafica, TAB registro de tabla (capa, estilo...),
;;   BLQ definicion de bloque, OBJ otro objeto con nombre, nil = no se registra
(defun grab:clase (dx / tipo own od ot)
  (setq tipo (cdr (assoc 0 dx)))
  (cond
    ((null tipo) nil)
    ((member tipo *GRAB-TIPOS-IGN*) nil)
    ((member tipo '("LAYER" "LTYPE" "STYLE" "DIMSTYLE" "UCS" "VIEW")) 'TAB)
    ((= tipo "BLOCK_RECORD")
     (if (and (cdr (assoc 2 dx)) (not (wcmatch (cdr (assoc 2 dx)) "`**"))) 'BLQ))
    ((member tipo '("GROUP" "MLEADERSTYLE" "TABLESTYLE" "MLINESTYLE")) 'OBJ)
    ((and (setq own (cdr (assoc 330 dx)))
          (= (type own) 'ENAME)
          (setq od (vl-catch-all-apply 'entget (list own)))
          (not (vl-catch-all-error-p od))
          (setq ot (cdr (assoc 0 od)))
          (or (= ot "INSERT")
              (and (= ot "BLOCK_RECORD") (grab:btr-valido (cdr (assoc 2 od))))))
     'ENT)
    (t nil)))

;; Dueno valido (espacio modelo/papel, bloque con nombre o insercion) via ActiveX
(defun grab:owner-ok-vla (o / doc ow nom)
  (setq doc (vla-get-activedocument (vlax-get-acad-object))
        ow  (vl-catch-all-apply 'vla-objectidtoobject (list doc (vla-get-ownerid o))))
  (cond
    ((vl-catch-all-error-p ow) T)   ; no se pudo saber: se acepta
    ((= (setq nom (vla-get-objectname ow)) "AcDbBlockReference") T)
    ((= nom "AcDbBlockTableRecord")
     (setq nom (vl-catch-all-apply 'vla-get-name (list ow)))
     (or (vl-catch-all-error-p nom) (grab:btr-valido nom)))
    (t nil)))

;; Datos de un objeto al recibir un evento: (handle clase dxf-serializado)
(defun grab:info (e / dx o h nom cl lay ok)
  (if (setq dx (grab:entget e))
    (progn
      (setq cl (grab:clase dx))
      (list (cdr (assoc 5 dx)) cl (if cl (grab:ser dx))))
    ;; objeto abierto o borrado: se intenta por ActiveX
    (progn
      (setq o (vl-catch-all-apply 'vlax-ename->vla-object (list e)))
      (if (and o (not (vl-catch-all-error-p o)))
        (progn
          (setq h   (vl-catch-all-apply 'vla-get-handle (list o))
                nom (vl-catch-all-apply 'vla-get-objectname (list o)))
          (if (vl-catch-all-error-p h) (setq h nil))
          (if (vl-catch-all-error-p nom) (setq nom nil))
          (setq cl
            (cond
              ((null nom) nil)
              ((member nom '("AcDbLayerTableRecord" "AcDbLinetypeTableRecord"
                             "AcDbTextStyleTableRecord" "AcDbDimStyleTableRecord")) 'TAB)
              ((wcmatch nom "AcDbDictionary*,AcDbXrecord,AcDbLayout,AcDbBlockTableRecord") nil)
              ((vlax-property-available-p o 'Layer)
               (setq ok (vl-catch-all-apply 'grab:owner-ok-vla (list o)))
               (if (or (vl-catch-all-error-p ok) ok) 'ENT))))
          (if (and cl (vlax-property-available-p o 'Layer))
            (setq lay (vl-catch-all-apply 'vla-get-layer (list o))))
          (list h cl
                (if nom (append (list (cons 0 nom))
                                (if (= (type lay) 'STR) (list (cons 8 lay)))))))))))

;;; ===========================================================================
;;; ESCRITURA Y LECTURA DEL LOG
;;; ===========================================================================
(defun grab:real (x / s)
  (setq s (rtos x 2 10))
  (cond ((wcmatch s "`.*")  (setq s (strcat "0" s)))
        ((wcmatch s "-`.*") (setq s (strcat "-0" (substr s 2)))))
  (if (not (wcmatch s "*`.*,*E*,*e*")) (setq s (strcat s ".0")))
  s)

(defun grab:atomo (x)
  (cond ((null x) "nil")
        ((= (type x) 'STR)   (vl-prin1-to-string x))
        ((= (type x) 'INT)   (itoa x))
        ((= (type x) 'REAL)  (grab:real x))
        ((= (type x) 'SYM)   (vl-symbol-name x))
        ((= (type x) 'ENAME) (vl-prin1-to-string (grab:ename-h x)))
        (t (vl-prin1-to-string (vl-princ-to-string x)))))

;; Escribe x en el archivo f como texto legible con READ (reales con precision)
(defun grab:w (x f / prim)
  (if (= (type x) 'LIST)
    (progn
      (princ "(" f)
      (if (vl-list-length x)
        (progn
          (setq prim T)
          (foreach y x
            (if prim (setq prim nil) (princ " " f))
            (grab:w y f)))
        (progn (grab:w (car x) f) (princ " . " f) (grab:w (cdr x) f)))
      (princ ")" f))
    (princ (grab:atomo x) f)))

(defun grab:cabecera (f)
  (foreach l
    (list
      ";; GRABADOR DE PASOS (GRAB.lsp v1.0) - log de comandos"
      (strcat ";; Dibujo: " (getvar "DWGPREFIX") (getvar "DWGNAME"))
      ";; Cada linea que empieza con ( es una lista AutoLISP legible con READ:"
      ";;  (PASO (ID . n) (EST . \"OK\"|\"OMITIDO\") (CMD . \"LINE\" o \"(C:RUTINA)\")"
      ";;        (TIPO . \"COMANDO\"|\"LISP\"|\"FUERA\")   FUERA = cambios sin comando (Propiedades, pinzamientos...)"
      ";;        (FIN . \"OK\"|\"CANCELADO\"|\"FALLO\") (HORA . \"AAAA-MM-DD hh:mm:ss\")"
      ";;        (CLAYER . capa actual al empezar el paso)"
      ";;        (INTERNOS cmd ...)            comandos ejecutados dentro del paso"
      ";;        (PREVIAS (var . valor) ...)   variables cambiadas antes del paso, fuera de comandos"
      ";;        (VARS (var . valor) ...)      variables cambiadas durante el paso (valor final)"
      ";;        (CAPAS capa ...)              capas de los objetos afectados"
      ";;        (CREADOS (handle dxf) ...)    objetos creados con su DXF final"
      ";;        (MODIF (handle dxf-antes dxf-despues) ...)  dxf-antes puede ser nil"
      ";;        (BORRADOS (handle dxf-antes) ...)           dxf-antes puede ser parcial o nil"
      ";;        (AVISO . texto))              depende de un paso omitido"
      ";;  En los DXF se omite el codigo -1 y las referencias a objetos se escriben \"H:<handle>\"."
      ";;  Pasos sin CREADOS/MODIF/BORRADOS/VARS (ZOOM, PAN, consultas) no tienen efecto."
      ";;  Los pasos con EST \"OMITIDO\" NO deben incluirse en el LISP final."
      ";;  Limite: no se registra lo escrito en la linea de comandos, solo el resultado."
      "")
    (write-line l f))
  (grab:w (list 'GRAB-INFO (cons 'VERSION "1.0")
                (cons 'DIBUJO (strcat (getvar "DWGPREFIX") (getvar "DWGNAME")))
                (cons 'GUARDADO (grab:hora)))
          f)
  (write-line "" f))

(defun grab:guardar (/ f)
  (if (and *GRAB-ARCHIVO* (setq f (open *GRAB-ARCHIVO* "w")))
    (progn
      (grab:cabecera f)
      (foreach p *GRAB-LOG* (grab:w (cons 'PASO p) f) (write-line "" f))
      (close f))
    (if *GRAB-ARCHIVO* (princ (strcat "\n[GRAB] No se pudo escribir " *GRAB-ARCHIVO*)))))

(defun grab:agregar (p / f)
  (if *GRAB-ARCHIVO*
    (if (and (findfile *GRAB-ARCHIVO*) (setq f (open *GRAB-ARCHIVO* "a")))
      (progn (grab:w (cons 'PASO p) f) (write-line "" f) (close f))
      (grab:guardar))))

(defun grab:cargar (ruta / f l x r)
  (if (setq f (open ruta "r"))
    (progn
      (while (setq l (read-line f))
        (if (and (> (strlen l) 0) (= (substr l 1 1) "("))
          (progn
            (setq x (vl-catch-all-apply 'read (list l)))
            (if (and (not (vl-catch-all-error-p x)) (listp x) (eq (car x) 'PASO))
              (setq r (cons (cdr x) r))))))
      (close f)))
  (setq *GRAB-LOG* (reverse r)
        *GRAB-SIG* (1+ (apply 'max (cons 0 (mapcar '(lambda (p) (grab:v p 'ID)) *GRAB-LOG*))))))

(defun grab:ruta ()
  (strcat (if (= 1 (getvar "DWGTITLED")) (getvar "DWGPREFIX") (getvar "TEMPPREFIX"))
          (vl-filename-base (getvar "DWGNAME")) "_GRAB.log"))

(defun grab:respaldar (ruta / s nuevo)
  (setq s (vl-list->string (vl-remove-if '(lambda (c) (member c '(45 58 32)))
                                         (vl-string->list (grab:hora))))
        nuevo (strcat (vl-filename-directory ruta) "\\" (vl-filename-base ruta) "_" s ".log"))
  (if (vl-file-rename ruta nuevo)
    (princ (strcat "\nLog anterior guardado como " nuevo))))

;;; ===========================================================================
;;; REGISTRO DE EVENTOS Y PASOS
;;; ===========================================================================
;; *GRAB-EV*: ((ename flags handle clase dxf-antes) ...)
;; flags: A agregado, M modificado, E borrado, U recuperado, O abierto para modificar
(defun grab:ev (e flag / it nuevo inf)
  (if (= (type e) 'VLA-OBJECT)
    (setq e (vl-catch-all-apply 'vlax-vla-object->ename (list e))))
  (if (= (type e) 'ENAME)
    (progn
      (if (and (null *GRAB-EV*) (null *GRAB-ABIERTO*))
        (setq *GRAB-T-EV* (getvar "MILLISECS")))
      (setq it (assoc e *GRAB-EV*))
      (cond
        ((null it)
         (if (= flag 'A)
           (setq nuevo (list e (list 'A) nil nil nil))
           (setq inf (grab:info e)
                 nuevo (list e (list flag) (car inf) (cadr inf) (if (= flag 'O) (caddr inf)))))
         (setq *GRAB-EV* (cons nuevo *GRAB-EV*)))
        (t
         (setq nuevo it)
         (if (not (member flag (cadr it)))
           (setq nuevo (list e (cons flag (cadr it)) (nth 2 it) (nth 3 it) (nth 4 it))))
         (if (and (null (nth 2 nuevo)) (not (member 'A (cadr nuevo)))
                  (setq inf (grab:info e)) (car inf))
           (setq nuevo (list e (cadr nuevo) (car inf) (cadr inf) (nth 4 nuevo))))
         (if (not (equal nuevo it))
           (setq *GRAB-EV* (subst nuevo it *GRAB-EV*))))))))

;; Convierte los eventos acumulados en (creados modificados borrados)
(defun grab:construir (/ e fl dx h cl cre mod bor des)
  (foreach it (reverse *GRAB-EV*)
    (setq e (car it) fl (cadr it) dx (grab:entget e))
    (if dx
      (setq h (cdr (assoc 5 dx)) cl (grab:clase dx))
      (setq h (nth 2 it) cl (nth 3 it)))
    (cond
      ((or (null cl) (null h)))
      ((or (member 'A fl) (member 'U fl))
       (if dx (setq cre (cons (list h (grab:ser dx)) cre))))
      ((null dx)
       (setq bor (cons (list h (nth 4 it)) bor)))
      ((eq cl 'BLQ))
      ((or (member 'M fl) (member 'O fl))
       (setq des (grab:ser dx))
       (if (not (equal des (nth 4 it) 1e-9))
         (setq mod (cons (list h (nth 4 it) des) mod))))))
  (list (reverse cre) (reverse mod) (reverse bor)))

(defun grab:capas (cre mod bor / r l)
  (foreach x (append (mapcar 'cadr cre) (mapcar 'caddr mod) (mapcar 'cadr bor))
    (if (and x (= (type (setq l (cdr (assoc 8 x)))) 'STR) (not (member l r)))
      (setq r (cons l r)))
    (if (and x (= (cdr (assoc 0 x)) "LAYER") (setq l (cdr (assoc 2 x))) (not (member l r)))
      (setq r (cons l r))))
  (reverse r))

(defun grab:con-efecto (p)
  (or (grab:v p 'CREADOS) (grab:v p 'MODIF) (grab:v p 'BORRADOS) (grab:v p 'VARS)))

(defun grab:efecto (p / s n)
  (setq s "")
  (foreach par '((CREADOS . "+") (MODIF . "~") (BORRADOS . "-") (VARS . "v"))
    (if (> (setq n (length (grab:v p (car par)))) 0)
      (setq s (strcat s (cdr par) (itoa n) " "))))
  (if (= s "") "-" (vl-string-right-trim " " s)))

(defun grab:abrir-paso (cmd tipo)
  (setq *GRAB-ABIERTO* T
        *GRAB-P-CMD*   cmd
        *GRAB-P-TIPO*  tipo
        *GRAB-P-HORA*  (grab:hora)
        *GRAB-P-CL*    (getvar "CLAYER")
        *GRAB-P-INT*   nil)
  (if (= tipo "FUERA")
    (setq *GRAB-P-PREV* nil)
    (setq *GRAB-P-PREV* *GRAB-VARS* *GRAB-VARS* nil)))

(defun grab:cerrar-paso (fin / r cre mod bor fuera efecto paso av)
  (setq r (grab:construir) *GRAB-EV* nil *GRAB-ABIERTO* nil
        cre (car r) mod (cadr r) bor (caddr r)
        fuera (= *GRAB-P-TIPO* "FUERA")
        efecto (or cre mod bor (and (not fuera) *GRAB-VARS*))
        *GRAB-T-FIN* (getvar "MILLISECS"))
  (if (and (not efecto) (member *GRAB-P-TIPO* '("LISP" "FUERA")) (null *GRAB-P-INT*))
    ;; rutina sin efecto o cambio interno: no se registra
    (setq *GRAB-VARS* (append *GRAB-P-PREV* *GRAB-VARS*))
    (progn
      (setq paso
        (list (cons 'ID *GRAB-SIG*) (cons 'EST "OK")
              (cons 'CMD *GRAB-P-CMD*) (cons 'TIPO *GRAB-P-TIPO*) (cons 'FIN fin)
              (cons 'HORA *GRAB-P-HORA*) (cons 'CLAYER *GRAB-P-CL*)
              (cons 'INTERNOS (reverse *GRAB-P-INT*))
              (cons 'PREVIAS (reverse *GRAB-P-PREV*))
              (cons 'VARS (if fuera nil (reverse *GRAB-VARS*)))
              (cons 'CAPAS (grab:capas cre mod bor))
              (cons 'CREADOS cre) (cons 'MODIF mod) (cons 'BORRADOS bor)))
      (if (not fuera) (setq *GRAB-VARS* nil))
      (if (vl-some '(lambda (p) (= (grab:v p 'EST) "OMITIDO")) *GRAB-LOG*)
        (if (setq av (grab:aviso-paso paso (length *GRAB-LOG*)))
          (setq paso (grab:poner paso 'AVISO av))))
      (setq *GRAB-SIG* (1+ *GRAB-SIG*)
            *GRAB-REDO* nil
            *GRAB-LOG* (append *GRAB-LOG* (list paso)))
      (grab:agregar paso)
      (if (and *GRAB-ECO* (grab:con-efecto paso))
        (princ (strcat "\n[GRAB] " (itoa (length *GRAB-LOG*)) ". "
                       (grab:corta *GRAB-P-CMD* 40) "  " (grab:efecto paso)))))))

;; Suma al ultimo paso cambios llegados justo despues de terminar
(defun grab:fusionar (/ r cre mod bor ult i lc lm lb x)
  (setq r (grab:construir) *GRAB-EV* nil cre (car r) mod (cadr r) bor (caddr r))
  (if (or cre mod bor)
    (progn
      (setq i (1- (length *GRAB-LOG*)) ult (last *GRAB-LOG*)
            lc (grab:v ult 'CREADOS) lm (grab:v ult 'MODIF) lb (grab:v ult 'BORRADOS))
      (foreach c cre (setq lc (append lc (list c))))
      (foreach m mod
        (cond ((setq x (assoc (car m) lc)) (setq lc (subst (list (car m) (caddr m)) x lc)))
              ((setq x (assoc (car m) lm)) (setq lm (subst (list (car m) (cadr x) (caddr m)) x lm)))
              (t (setq lm (append lm (list m))))))
      (foreach b bor
        (cond ((setq x (assoc (car b) lc)) (setq lc (vl-remove x lc)))
              ((setq x (assoc (car b) lm))
               (setq lm (vl-remove x lm) lb (append lb (list (list (car b) (cadr x))))))
              (t (setq lb (append lb (list b))))))
      (setq ult (grab:poner ult 'CREADOS lc)
            ult (grab:poner ult 'MODIF lm)
            ult (grab:poner ult 'BORRADOS lb)
            ult (grab:poner ult 'CAPAS (grab:capas lc lm lb)))
      (grab:log-set i ult)
      (grab:guardar))))

;; Cambios hechos fuera de un comando (Propiedades, pinzamientos...): se
;; suman al paso anterior si llegaron enseguida, si no forman un paso propio
(defun grab:flush-pend ()
  (if (and *GRAB-EV* (= *GRAB-PROF* 0) (member *GRAB-LISP* '(nil PROPIO)) (null *GRAB-ABIERTO*))
    (if (and *GRAB-LOG* *GRAB-T-FIN* *GRAB-T-EV*
             (> (length *GRAB-LOG*) *GRAB-BASE*)
             (< (abs (- *GRAB-T-EV* *GRAB-T-FIN*)) *GRAB-MS-FUSION*))
      (grab:fusionar)
      (progn (grab:abrir-paso "(fuera de comando)" "FUERA") (grab:cerrar-paso "OK")))))

;;; ===========================================================================
;;; UNDO / REDO
;;; ===========================================================================
;; Estado de un paso frente al dibujo actual:
;;   APLICADO, DESHECHO, CAMBIADO (modificados que ya no coinciden), nil (no verificable)
(defun grab:verificar (p / cre bor mod)
  (setq cre (grab:v p 'CREADOS) bor (grab:v p 'BORRADOS) mod (grab:v p 'MODIF))
  (cond
    (cre (if (vl-some '(lambda (c) (grab:existe (car c))) cre) 'APLICADO 'DESHECHO))
    (bor (if (vl-some '(lambda (b) (grab:existe (car b))) bor) 'DESHECHO 'APLICADO))
    (mod (if (vl-every '(lambda (m / d)
                          (setq d (grab:dx-h (car m)))
                          (and d (equal (grab:ser d) (caddr m) 1e-6)))
                       mod)
           'APLICADO 'CAMBIADO))
    (t nil)))

;; Quita del final del log los pasos deshechos. n = cantidad informada por
;; AutoCAD; forzar = no verificar (solo contar). Devuelve los pasos quitados
;; en orden cronologico.
(defun grab:retirar (n forzar / p st sigue quit)
  (setq sigue T)
  (while (and sigue (> (length *GRAB-LOG*) *GRAB-BASE*))
    (setq p (last *GRAB-LOG*) st (if forzar nil (grab:verificar p)))
    (cond
      ((or (eq st 'DESHECHO) (and (not (eq st 'APLICADO)) (> n 0)))
       (setq quit (cons p quit)
             *GRAB-LOG* (reverse (cdr (reverse *GRAB-LOG*)))
             n (1- n)))
      (t (setq sigue nil))))
  quit)

(defun grab:procesar-undo (/ n pos quit)
  (setq n *GRAB-UNDO-N*)
  (if *GRAB-UNDO-BACK*
    (setq pos (if *GRAB-MARCAS* (car *GRAB-MARCAS*) 0)
          *GRAB-MARCAS* (cdr *GRAB-MARCAS*)
          n (max 0 (- (length *GRAB-LOG*) pos))))
  (if n
    (progn
      (setq quit (grab:retirar n *GRAB-UNDO-BACK*))
      (setq *GRAB-MARCAS*
        (vl-remove-if '(lambda (m) (> m (length *GRAB-LOG*))) *GRAB-MARCAS*))
      (if quit
        (progn
          (setq *GRAB-REDO* (cons quit *GRAB-REDO*))
          (grab:guardar)
          (if *GRAB-ECO*
            (princ (strcat "\n[GRAB] Deshecho(s) " (itoa (length quit))
                           " paso(s); quedan " (itoa (length *GRAB-LOG*)) ".")))))))
  (setq *GRAB-UNDO-N* nil *GRAB-UNDO-BACK* nil))

;; Estado de un lote de pasos quitados: el del primer paso verificable
(defun grab:verificar-lote (b / st)
  (while (and b (null st))
    (setq st (grab:verificar (car b)) b (cdr b))
    (if (eq st 'CAMBIADO) (setq st nil)))
  st)

(defun grab:procesar-redo (cmd / b st sigue n)
  (setq sigue T n 0)
  (while (and sigue *GRAB-REDO*)
    (setq b (car *GRAB-REDO*) st (grab:verificar-lote b))
    (if (or (eq st 'APLICADO) (and (null st) (= cmd "REDO")))
      (setq *GRAB-LOG* (append *GRAB-LOG* b)
            *GRAB-REDO* (cdr *GRAB-REDO*)
            n (+ n (length b)))
      (setq sigue nil))
    (if (= cmd "REDO") (setq sigue nil)))
  (if (> n 0)
    (progn
      (grab:guardar)
      (if *GRAB-ECO* (princ (strcat "\n[GRAB] Rehecho(s) " (itoa n) " paso(s).")))))
  (if (and (= cmd "MREDO") *GRAB-REDO*)
    (princ "\n[GRAB] Revise la lista (GRABPASOS): MREDO pudo rehacer pasos que el log no recupero.")))

;;; ===========================================================================
;;; REACTORES
;;; ===========================================================================
(defun grab:escuchando ()
  (and *GRAB-ON* (not *GRAB-PAUSA*)
       (not (member *GRAB-MODO* '(UNDO REDO IGNORAR)))
       (not (member *GRAB-LISP* '(PROPIO PAUSA)))))

(defun grab:cmd-ini (a / cmd)
  (setq cmd (strcase (car a)) *GRAB-PROF* (1+ *GRAB-PROF*))
  (if (= *GRAB-PROF* 1)
    (cond
      ((and (member cmd '("U" "UNDO")) (not (eq *GRAB-LISP* 'PASO)))
       (grab:flush-pend)
       (setq *GRAB-MODO* 'UNDO *GRAB-UNDO-N* (if (= cmd "U") 1) *GRAB-UNDO-BACK* nil))
      ((and (member cmd '("REDO" "MREDO")) (not (eq *GRAB-LISP* 'PASO)))
       (setq *GRAB-MODO* 'REDO *GRAB-REDO-CMD* cmd))
      ((wcmatch cmd *GRAB-NOREG*) (setq *GRAB-MODO* 'IGNORAR))
      (*GRAB-LISP*
       (setq *GRAB-MODO* 'LISP)
       (if *GRAB-ABIERTO* (setq *GRAB-P-INT* (cons cmd *GRAB-P-INT*))))
      (*GRAB-PAUSA* (setq *GRAB-MODO* nil))
      (t (grab:flush-pend) (grab:abrir-paso cmd "COMANDO") (setq *GRAB-MODO* 'PASO)))
    (if *GRAB-ABIERTO* (setq *GRAB-P-INT* (cons cmd *GRAB-P-INT*)))))

(defun grab:cmd-fin (fin)
  (if (= *GRAB-PROF* 1)
    (progn
      (cond
        ((eq *GRAB-MODO* 'UNDO) (grab:procesar-undo))
        ((eq *GRAB-MODO* 'REDO) (grab:procesar-redo *GRAB-REDO-CMD*))
        ((and (eq *GRAB-MODO* 'PASO) *GRAB-ABIERTO*) (grab:cerrar-paso fin)))
      (setq *GRAB-MODO* nil)))
  (setq *GRAB-PROF* (max 0 (1- *GRAB-PROF*)))
  ;; rutina LISP que termino dejando un comando activo
  (if (and (= *GRAB-PROF* 0) *GRAB-LISP-FIN*)
    (progn
      (if (and (eq *GRAB-LISP* 'PASO) *GRAB-ABIERTO*) (grab:cerrar-paso *GRAB-LISP-FIN*))
      (setq *GRAB-LISP* nil *GRAB-LISP-FIN* nil))))

(defun grab:lisp-ini (a / x)
  (setq x (strcase (car a)))
  (cond
    ((> *GRAB-PROF* 0) nil)
    (*GRAB-LISP* nil)
    ((wcmatch x "(C:GRAB*") (setq *GRAB-LISP* 'PROPIO))
    (*GRAB-PAUSA* (setq *GRAB-LISP* 'PAUSA))
    (t (grab:flush-pend) (setq *GRAB-LISP* 'PASO) (grab:abrir-paso (car a) "LISP"))))

(defun grab:lisp-fin (fin)
  (if (> *GRAB-PROF* 0)
    (if (eq *GRAB-LISP* 'PASO) (setq *GRAB-LISP-FIN* fin))
    (progn
      (if (and (eq *GRAB-LISP* 'PASO) *GRAB-ABIERTO*) (grab:cerrar-paso fin))
      (setq *GRAB-LISP* nil *GRAB-LISP-FIN* nil))))

(defun grab:db (a flag)
  (if (grab:escuchando) (grab:ev (cadr a) flag)))

(defun grab:var (a / v)
  (setq v (strcase (car a)))
  (if (and (grab:escuchando) (not (wcmatch v *GRAB-VARS-IGNORAR*)))
    (setq *GRAB-VARS*
      (cons (cons v (getvar v)) (vl-remove-if '(lambda (x) (= (car x) v)) *GRAB-VARS*)))))

(defun grab:seguro (f args / x)
  (setq x (vl-catch-all-apply f args))
  (if (and (vl-catch-all-error-p x) *GRAB-DEPURAR*)
    (princ (strcat "\n[GRAB] Error en " (vl-princ-to-string f) ": "
                   (vl-catch-all-error-message x))))
  nil)

(defun grab:r-cmd-ini  (r a) (grab:seguro 'grab:cmd-ini (list a)))
(defun grab:r-cmd-fin  (r a) (grab:seguro 'grab:cmd-fin (list "OK")))
(defun grab:r-cmd-can  (r a) (grab:seguro 'grab:cmd-fin (list "CANCELADO")))
(defun grab:r-cmd-fal  (r a) (grab:seguro 'grab:cmd-fin (list "FALLO")))
(defun grab:r-lisp-ini (r a) (grab:seguro 'grab:lisp-ini (list a)))
(defun grab:r-lisp-fin (r a) (grab:seguro 'grab:lisp-fin (list "OK")))
(defun grab:r-lisp-can (r a) (grab:seguro 'grab:lisp-fin (list "CANCELADO")))
(defun grab:r-db-a (r a) (grab:seguro 'grab:db (list a 'A)))
(defun grab:r-db-m (r a) (grab:seguro 'grab:db (list a 'M)))
(defun grab:r-db-e (r a) (grab:seguro 'grab:db (list a 'E)))
(defun grab:r-db-u (r a) (grab:seguro 'grab:db (list a 'U)))
(defun grab:r-db-o (r a) (grab:seguro 'grab:db (list a 'O)))
(defun grab:r-var  (r a) (grab:seguro 'grab:var (list a)))
;; UNDO n: el ultimo entero de los argumentos es la cantidad
(defun grab:r-undo-num (r a)
  (if (and (eq *GRAB-MODO* 'UNDO) (= (type (last a)) 'INT))
    (setq *GRAB-UNDO-N* (last a))))
(defun grab:r-undo-mark (r a)
  (if (not (equal (car *GRAB-MARCAS*) (length *GRAB-LOG*)))
    (setq *GRAB-MARCAS* (cons (length *GRAB-LOG*) *GRAB-MARCAS*))))
(defun grab:r-undo-back (r a)
  (if (eq *GRAB-MODO* 'UNDO) (setq *GRAB-UNDO-BACK* T)))

(defun grab:desinstalar ()
  (foreach grupo (vlr-reactors)
    (foreach r (cdr grupo)
      (if (equal (vlr-data r) "GRAB") (vlr-remove r))))
  (setq *GRAB-REACT* nil))

(defun grab:instalar ()
  (grab:desinstalar)
  (setq *GRAB-REACT*
    (list
      (vlr-command-reactor "GRAB"
        '((:vlr-commandWillStart . grab:r-cmd-ini) (:vlr-commandEnded . grab:r-cmd-fin)
          (:vlr-commandCancelled . grab:r-cmd-can) (:vlr-commandFailed . grab:r-cmd-fal)))
      (vlr-lisp-reactor "GRAB"
        '((:vlr-lispWillStart . grab:r-lisp-ini) (:vlr-lispEnded . grab:r-lisp-fin)
          (:vlr-lispCancelled . grab:r-lisp-can)))
      (vlr-acdb-reactor "GRAB"
        '((:vlr-objectAppended . grab:r-db-a) (:vlr-objectModified . grab:r-db-m)
          (:vlr-objectErased . grab:r-db-e) (:vlr-objectUnErased . grab:r-db-u)
          (:vlr-objectOpenedForModify . grab:r-db-o)))
      (vlr-undo-reactor "GRAB"
        '((:vlr-undoSubcommandNumber . grab:r-undo-num)
          (:vlr-undoSubcommandMark . grab:r-undo-mark)
          (:vlr-undoSubcommandBack . grab:r-undo-back)))
      (vlr-sysvar-reactor "GRAB" '((:vlr-sysVarChanged . grab:r-var))))))

(defun grab:reset-estado ()
  (setq *GRAB-PROF* 0 *GRAB-MODO* nil *GRAB-EV* nil *GRAB-ABIERTO* nil
        *GRAB-VARS* nil *GRAB-UNDO-N* nil *GRAB-UNDO-BACK* nil
        *GRAB-LISP* 'PROPIO *GRAB-LISP-FIN* nil *GRAB-MARCAS* nil *GRAB-REDO* nil
        *GRAB-T-EV* nil *GRAB-T-FIN* nil))

;;; ===========================================================================
;;; DEPENDENCIAS ENTRE PASOS
;;; ===========================================================================
;; Lo que un paso crea: "H:<handle>" y nombres "N<codigo>:<NOMBRE>"
(defun grab:provee (p / r dx cod nm)
  (foreach c (grab:v p 'CREADOS)
    (setq r (cons (strcat "H:" (car c)) r) dx (cadr c))
    (if (and (setq cod (cdr (assoc (cdr (assoc 0 dx))
                                   '(("LAYER" . 8) ("LTYPE" . 6) ("STYLE" . 7)
                                     ("DIMSTYLE" . 3) ("BLOCK_RECORD" . 2)))))
             (setq nm (cdr (assoc 2 dx))))
      (setq r (cons (strcat "N" (itoa cod) ":" (strcase nm)) r))))
  r)

;; Referencias de un DXF a otros objetos y nombres
(defun grab:refs (dx / r tipo v)
  (setq tipo (cdr (assoc 0 dx)))
  (foreach par dx
    (if (and (listp par) (= (type (car par)) 'INT) (= (type (setq v (cdr par))) 'STR))
      (cond
        ((wcmatch v "H:*") (setq r (cons v r)))
        ((member (car par) '(8 6 7)) (setq r (cons (strcat "N" (itoa (car par)) ":" (strcase v)) r)))
        ((and (= (car par) 2) (= tipo "INSERT")) (setq r (cons (strcat "N2:" (strcase v)) r)))
        ((and (= (car par) 3) (= tipo "DIMENSION")) (setq r (cons (strcat "N3:" (strcase v)) r))))))
  r)

;; Lo que un paso usa
(defun grab:usos (p / r)
  (foreach m (grab:v p 'MODIF)
    (setq r (append (cons (strcat "H:" (car m)) (grab:refs (caddr m))) r)))
  (foreach b (grab:v p 'BORRADOS) (setq r (cons (strcat "H:" (car b)) r)))
  (foreach c (grab:v p 'CREADOS) (setq r (append (grab:refs (cadr c)) r)))
  r)

(defun grab:describe (c p / x h cre)
  (setq x (car c))
  (strcat
    (cond
      ((wcmatch x "H:*")
       (setq h (substr x 3) cre (assoc h (grab:v p 'CREADOS)))
       (strcat "el objeto " (if cre (strcat (cdr (assoc 0 (cadr cre))) " ") "") h))
      ((wcmatch x "N8:*") (strcat "la capa " (substr x 4)))
      ((wcmatch x "N6:*") (strcat "el tipo de linea " (substr x 4)))
      ((wcmatch x "N7:*") (strcat "el estilo de texto " (substr x 4)))
      ((wcmatch x "N2:*") (strcat "el bloque " (substr x 4)))
      ((wcmatch x "N3:*") (strcat "el estilo de cota " (substr x 4)))
      (t x))
    (if (cdr c) (strcat " (y " (itoa (length (cdr c))) " mas)") "")))

;; Razon por la que el paso j depende del paso i, o nil
(defun grab:razon (i usos-j / c)
  (if (setq c (grab:interseca (grab:provee (nth i *GRAB-LOG*)) usos-j))
    (strcat "usa " (grab:describe c (nth i *GRAB-LOG*)) " creado en el paso " (itoa (1+ i)))))

;; Pasos posteriores (no omitidos) que dependen de los de sel, en cadena
(defun grab:dependientes (sel / usos res cola i j r)
  (setq usos (mapcar 'grab:usos *GRAB-LOG*) cola sel)
  (while cola
    (setq i (car cola) cola (cdr cola) j (1+ i))
    (while (< j (length *GRAB-LOG*))
      (if (and (not (member j sel)) (not (assoc j res))
               (/= (grab:v (nth j *GRAB-LOG*) 'EST) "OMITIDO")
               (setq r (grab:razon i (nth j usos))))
        (setq res (cons (cons j r) res) cola (append cola (list j))))
      (setq j (1+ j))))
  (vl-sort res '(lambda (a b) (< (car a) (car b)))))

(defun grab:aviso-paso (p j / u i av r)
  (setq u (grab:usos p) i 0)
  (while (and (< i j) (null av))
    (if (and (= (grab:v (nth i *GRAB-LOG*) 'EST) "OMITIDO") (setq r (grab:razon i u)))
      (setq av (strcat "Depende del paso omitido " (itoa (1+ i)) ": " r)))
    (setq i (1+ i)))
  av)

(defun grab:recalcular-avisos (/ j r)
  (setq j 0)
  (foreach p *GRAB-LOG*
    (setq r (cons (grab:poner p 'AVISO
                    (if (/= (grab:v p 'EST) "OMITIDO") (grab:aviso-paso p j)))
                  r)
          j (1+ j)))
  (setq *GRAB-LOG* (reverse r)))

;;; ===========================================================================
;;; ACCIONES SOBRE EL LOG
;;; ===========================================================================
(defun grab:omitir (sel / deps r todos)
  (setq sel (vl-remove-if '(lambda (i) (= (grab:v (nth i *GRAB-LOG*) 'EST) "OMITIDO")) sel)
        todos sel)
  (if sel
    (progn
      (if (setq deps (grab:dependientes sel))
        (progn
          (setq r (grab:preguntar "Pasos dependientes"
                    (append
                      (list "Estos pasos posteriores dependen de lo que va a omitir:")
                      (mapcar '(lambda (d)
                                 (strcat "  Paso " (itoa (1+ (car d))) " ("
                                         (grab:corta (grab:v (nth (car d) *GRAB-LOG*) 'CMD) 25)
                                         "): " (cdr d)))
                              (grab:primeros deps 10))
                      (if (> (length deps) 10)
                        (list (strcat "  ... y " (itoa (- (length deps) 10)) " mas.")))
                      (list ""
                            "Si los deja, quedan marcados DEPENDE y el LISP final tendra que"
                            "crear o buscar esos objetos de otra forma."))
                    '("Omitir tambien dependientes" "Omitir solo los seleccionados" "Cancelar")))
          (cond ((= r "Omitir tambien dependientes") (setq todos (append sel (mapcar 'car deps))))
                ((= r "Omitir solo los seleccionados"))
                (t (setq todos nil)))))
      (foreach i todos (grab:log-set i (grab:poner (nth i *GRAB-LOG*) 'EST "OMITIDO")))
      (if todos (progn (grab:recalcular-avisos) (grab:guardar)))))
  todos)

(defun grab:restaurar (sel)
  (foreach i sel (grab:log-set i (grab:poner (nth i *GRAB-LOG*) 'EST "OK")))
  (grab:recalcular-avisos)
  (grab:guardar))

;; Aplica UNDO para dejar el dibujo como despues del paso k (0 = al inicio)
(defun grab:deshacer-desde (k / n quit)
  (setq n (- (length *GRAB-LOG*) k))
  (if (> n 0)
    (progn
      (command "_.UNDO" n)
      ;; si la verificacion no los quito todos, se quitan igual (eran los pedidos)
      (if (> (length *GRAB-LOG*) k)
        (progn
          (setq quit (grab:retirar (- (length *GRAB-LOG*) k) T))
          (if quit (setq *GRAB-REDO* (cons quit *GRAB-REDO*)))
          (grab:guardar)))
      (if (< (length *GRAB-LOG*) k)
        (princ "\n[GRAB] Aviso: la verificacion quito mas pasos de los pedidos; revise la lista."))
      (princ (strcat "\n[GRAB] UNDO " (itoa n) " aplicado. Quedan "
                     (itoa (length *GRAB-LOG*)) " pasos.")))))

;;; ===========================================================================
;;; CUADROS DE DIALOGO
;;; ===========================================================================
;; Pregunta con varias opciones (botones). Devuelve el texto elegido o nil.
(defun grab:preguntar (titulo lineas ops / ruta f id i r)
  (setq ruta (vl-filename-mktemp "grabp" nil ".dcl") f (open ruta "w"))
  (write-line (strcat "grab_preg : dialog { label = \"" titulo "\";") f)
  (setq i 0)
  (foreach l lineas
    (write-line (strcat "  : text { key = \"l" (itoa i) "\"; width = 95; }") f)
    (setq i (1+ i)))
  (write-line "  spacer_1; : row { alignment = centered; fixed_width = true;" f)
  (setq i 0)
  (foreach o ops
    (write-line (strcat "    : button { key = \"b" (itoa i) "\"; label = \"" o "\";"
                        (if (= i 0) " is_default = true;" "")
                        (if (= i (1- (length ops))) " is_cancel = true;" "") " }")
                f)
    (setq i (1+ i)))
  (write-line "  } }" f)
  (close f)
  (setq id (load_dialog ruta))
  (if (and (>= id 0) (new_dialog "grab_preg" id))
    (progn
      (setq i 0)
      (foreach l lineas (set_tile (strcat "l" (itoa i)) l) (setq i (1+ i)))
      (setq i 0)
      (foreach o ops
        (action_tile (strcat "b" (itoa i)) (strcat "(done_dialog " (itoa (+ 10 i)) ")"))
        (setq i (1+ i)))
      (setq r (- (start_dialog) 10))
      (unload_dialog id))
    (if (>= id 0) (unload_dialog id)))
  (vl-file-delete ruta)
  (if (and r (>= r 0)) (nth r ops)))

(defun grab:dcl-principal (/ ruta f)
  (setq ruta (vl-filename-mktemp "grab" nil ".dcl") f (open ruta "w"))
  (foreach l
    '("grab_pasos : dialog { label = \"Grabador de pasos (GRAB)\";"
      "  : text { key = \"estado\"; width = 120; }"
      "  : list_box { key = \"lista\"; multiple_select = true; fixed_width_font = true;"
      "    label = \"#    Hora      Comando                 Capas                          Efecto          Estado\";"
      "    tabs = \"5 15 39 70 86\"; width = 120; height = 22; }"
      "  : text { key = \"d1\"; width = 120; }"
      "  : text { key = \"d2\"; width = 120; }"
      "  : text { key = \"d3\"; width = 120; }"
      "  : text { key = \"d4\"; width = 120; }"
      "  : row {"
      "    : toggle { key = \"todo\"; label = \"Mostrar pasos sin efecto (ZOOM, PAN, consultas)\"; }"
      "    : text { key = \"error\"; width = 60; }"
      "  }"
      "  : row { fixed_width = true; alignment = centered;"
      "    : button { key = \"quitar\"; label = \"Quitar...\"; width = 16; }"
      "    : button { key = \"restaurar\"; label = \"Restaurar omitidos\"; width = 20; }"
      "    : button { key = \"pausa\"; label = \"Pausar grabacion\"; width = 22; }"
      "    : button { key = \"log\"; label = \"Abrir log\"; width = 14; }"
      "    : button { key = \"cancel\"; label = \"Cerrar\"; width = 14; is_cancel = true; }"
      "  }"
      "}")
    (write-line l f))
  (close f)
  ruta)

(defun grab:txt-estado (/ om)
  (setq om (length (vl-remove-if-not '(lambda (p) (= (grab:v p 'EST) "OMITIDO")) *GRAB-LOG*)))
  (strcat (cond ((not *GRAB-ON*) "DETENIDO") (*GRAB-PAUSA* "EN PAUSA") (t "GRABANDO"))
          "   |   " (itoa (length *GRAB-LOG*)) " pasos"
          (if (> om 0) (strcat ", " (itoa om) " omitidos") "")
          "   |   " (if *GRAB-ARCHIVO* *GRAB-ARCHIVO* "(sin archivo)")))

(defun grab:estado-fila (p)
  (cond ((= (grab:v p 'EST) "OMITIDO") "OMITIDO")
        ((grab:v p 'AVISO) "DEPENDE")
        ((/= (grab:v p 'FIN) "OK") (grab:v p 'FIN))
        ((not (grab:con-efecto p)) "sin efecto")
        (t "OK")))

(defun grab:fila (i p)
  (strcat (itoa (1+ i)) "\t" (substr (grab:v p 'HORA) 12 8) "\t"
          (grab:corta (grab:v p 'CMD) 23) "\t"
          (grab:corta (grab:unir (grab:v p 'CAPAS) ", ") 30) "\t"
          (grab:efecto p) "\t" (grab:estado-fila p)))

(defun grab:dlg-llenar (/ i)
  (setq *GRAB-VIS* nil i 0)
  (foreach p *GRAB-LOG*
    (if (or *GRAB-VER-TODO* (grab:con-efecto p) (/= (grab:v p 'EST) "OK"))
      (setq *GRAB-VIS* (cons i *GRAB-VIS*)))
    (setq i (1+ i)))
  (setq *GRAB-VIS* (reverse *GRAB-VIS*))
  (start_list "lista")
  (foreach i *GRAB-VIS* (add_list (grab:fila i (nth i *GRAB-LOG*))))
  (end_list)
  (set_tile "estado" (grab:txt-estado))
  (set_tile "pausa" (if *GRAB-PAUSA* "Reanudar grabacion" "Pausar grabacion"))
  (mode_tile "pausa" (if *GRAB-ON* 0 1))
  (foreach k '("d1" "d2" "d3" "d4" "error") (set_tile k "")))

(defun grab:dlg-sel (/ s)
  (setq s (get_tile "lista"))
  (if (/= s "")
    (vl-sort (mapcar '(lambda (k) (nth k *GRAB-VIS*)) (read (strcat "(" s ")"))) '<)))

(defun grab:resumen (dxs / r a x)
  (foreach d dxs
    (setq x (if d (cdr (assoc 0 d))))
    (if (/= (type x) 'STR) (setq x "?"))
    (if (setq a (assoc x r))
      (setq r (subst (cons x (1+ (cdr a))) a r))
      (setq r (cons (cons x 1) r))))
  (if r
    (strcat (itoa (length dxs)) " ("
            (grab:unir (mapcar '(lambda (a) (if (> (cdr a) 1) (strcat (car a) " x" (itoa (cdr a))) (car a)))
                               (reverse r))
                       ", ")
            ")")
    "0"))

(defun grab:dlg-detalle (/ sel p)
  (setq sel (grab:dlg-sel))
  (foreach k '("d1" "d2" "d3" "d4" "error") (set_tile k ""))
  (cond
    ((null sel))
    ((cdr sel)
     (set_tile "d1" (strcat (itoa (length sel)) " pasos seleccionados (del "
                            (itoa (1+ (car sel))) " al " (itoa (1+ (last sel))) ").")))
    (t
     (setq p (nth (car sel) *GRAB-LOG*))
     (set_tile "d1" (strcat "Paso " (itoa (1+ (car sel))) ": " (grab:v p 'CMD)
                            "   [" (grab:v p 'TIPO)
                            (if (/= (grab:v p 'FIN) "OK") (strcat ", " (grab:v p 'FIN)) "")
                            "]   " (grab:v p 'HORA) "   capa actual: " (grab:v p 'CLAYER)))
     (set_tile "d2" (strcat "Creados: " (grab:resumen (mapcar 'cadr (grab:v p 'CREADOS)))
                            "    Modificados: " (grab:resumen (mapcar 'caddr (grab:v p 'MODIF)))
                            "    Borrados: " (grab:resumen (mapcar 'cadr (grab:v p 'BORRADOS)))))
     (set_tile "d3" (strcat "Capas: " (grab:unir (grab:v p 'CAPAS) ", ")
                            (if (grab:v p 'VARS)
                              (strcat "    Variables: "
                                      (grab:unir (mapcar '(lambda (v) (strcat (car v) "=" (vl-princ-to-string (cdr v))))
                                                         (grab:v p 'VARS))
                                                 ", "))
                              "")))
     (set_tile "d4" (cond ((grab:v p 'AVISO))
                          ((grab:v p 'INTERNOS)
                           (strcat "Comandos internos: " (grab:unir (grab:v p 'INTERNOS) ", ")))
                          (t ""))))))

(defun grab:dlg-quitar (/ sel k n final puede txt r)
  (setq sel (grab:dlg-sel) n (length *GRAB-LOG*))
  (if (null sel)
    (set_tile "error" "Seleccione uno o mas pasos.")
    (progn
      (setq k (car sel)
            final (vl-every '(lambda (v) (or (< v k) (member v sel))) *GRAB-VIS*)
            puede (and *GRAB-ON* (>= k *GRAB-BASE*))
            txt (if (= k 0) "como estaba al iniciar la grabacion"
                  (strcat "como estaba despues del paso " (itoa k))))
      (setq r (grab:preguntar
                (if final "Quitar pasos finales" "Quitar paso intermedio")
                (append
                  (if final
                    (list (strcat "Deshacer: aplica UNDO " (itoa (- n k)) " y deja el dibujo " txt ".")
                          (strcat "Los pasos " (itoa (1+ k)) " a " (itoa n) " salen del log (REDO los recupera)."))
                    (list (strcat "El paso " (itoa (1+ k)) " no es el ultimo de la lista. Elija como quitarlo:")
                          (strcat "Deshacer: aplica UNDO " (itoa (- n k)) " y quita del dibujo y del log los pasos "
                                  (itoa (1+ k)) " a " (itoa n) ",")
                          (strcat "incluidos los que no selecciono; el dibujo queda " txt ".")))
                  (list ""
                        "Solo omitir: el dibujo no cambia; los pasos seleccionados quedan OMITIDO"
                        "y el LISP final no los incluye (se revisan las dependencias).")
                  (cond ((not *GRAB-ON*)
                         (list "" "Deshacer no disponible: el grabador esta detenido."))
                        ((< k *GRAB-BASE*)
                         (list "" "Deshacer no disponible: hay pasos de una sesion anterior del dibujo."))))
                (if puede
                  (list (if final "Deshacer" (strcat "Deshacer hasta el paso " (itoa k)))
                        "Solo omitir" "Cancelar")
                  (list "Solo omitir" "Cancelar"))))
      (cond
        ((and r (wcmatch r "Deshacer*")) (setq *GRAB-ACC* k) (done_dialog 2))
        ((= r "Solo omitir") (grab:omitir sel) (grab:dlg-llenar))))))

(defun grab:dlg-restaurar (/ sel)
  (setq sel (vl-remove-if-not '(lambda (i) (= (grab:v (nth i *GRAB-LOG*) 'EST) "OMITIDO"))
                              (grab:dlg-sel)))
  (if sel
    (progn (grab:restaurar sel) (grab:dlg-llenar))
    (set_tile "error" "Seleccione pasos OMITIDO para restaurarlos.")))

(defun grab:dlg-pausa ()
  (if *GRAB-ON*
    (progn
      (setq *GRAB-PAUSA* (not *GRAB-PAUSA*))
      (set_tile "pausa" (if *GRAB-PAUSA* "Reanudar grabacion" "Pausar grabacion"))
      (set_tile "estado" (grab:txt-estado)))))

(defun grab:abrir-log ()
  (if *GRAB-ARCHIVO*
    (progn
      (if (not (findfile *GRAB-ARCHIVO*)) (grab:guardar))
      (startapp "notepad.exe" (strcat "\"" *GRAB-ARCHIVO* "\"")))
    (princ "\nTodavia no hay log para este dibujo.")))

(defun grab:dialogo (/ ruta id res sigue)
  (setq sigue T)
  (while sigue
    (setq *GRAB-ACC* nil res 0 ruta (grab:dcl-principal) id (load_dialog ruta))
    (if (and (>= id 0) (new_dialog "grab_pasos" id))
      (progn
        (grab:dlg-llenar)
        (set_tile "todo" (if *GRAB-VER-TODO* "1" "0"))
        (action_tile "lista"     "(grab:dlg-detalle)")
        (action_tile "todo"      "(setq *GRAB-VER-TODO* (= $value \"1\")) (grab:dlg-llenar)")
        (action_tile "quitar"    "(grab:dlg-quitar)")
        (action_tile "restaurar" "(grab:dlg-restaurar)")
        (action_tile "pausa"     "(grab:dlg-pausa)")
        (action_tile "log"       "(done_dialog 3)")
        (action_tile "cancel"    "(done_dialog 0)")
        (setq res (start_dialog))
        (unload_dialog id))
      (progn
        (princ "\nNo se pudo cargar el cuadro de dialogo.")
        (if (>= id 0) (unload_dialog id))
        (setq sigue nil)))
    (vl-file-delete ruta)
    (cond
      ((and (= res 2) *GRAB-ACC*) (grab:deshacer-desde *GRAB-ACC*))
      ((= res 3) (grab:abrir-log) (setq sigue nil))
      (t (setq sigue nil)))))

;;; ===========================================================================
;;; COMANDOS
;;; ===========================================================================
(defun grab:iniciar (/ ruta op)
  (setq ruta (grab:ruta))
  (if (not (equal ruta *GRAB-ARCHIVO*)) (setq *GRAB-LOG* nil *GRAB-BASE* 0))
  (if (and (null *GRAB-LOG*) (findfile ruta))
    (progn (grab:cargar ruta) (setq *GRAB-BASE* (length *GRAB-LOG*))))
  (if *GRAB-LOG*
    (progn
      (initget "Continuar Nuevo")
      (setq op (getkword (strcat "\nEl log tiene " (itoa (length *GRAB-LOG*))
                                 " pasos. [Continuar/Nuevo] <Continuar>: ")))
      (if (= op "Nuevo")
        (progn
          (if (findfile ruta) (grab:respaldar ruta))
          (setq *GRAB-LOG* nil *GRAB-SIG* 1 *GRAB-BASE* 0)))))
  (setq *GRAB-ARCHIVO* ruta)
  (if (not (findfile ruta)) (grab:guardar))
  (grab:reset-estado)
  (grab:instalar)
  (setq *GRAB-ON* T *GRAB-PAUSA* nil)
  (princ (strcat "\nGrabando en: " ruta))
  (if (/= 1 (getvar "DWGTITLED"))
    (princ "\nAviso: el dibujo no tiene nombre; el log queda en la carpeta temporal.")))

(defun grab:detener ()
  (grab:flush-pend)
  (grab:guardar)
  (grab:desinstalar)
  (setq *GRAB-ON* nil *GRAB-PAUSA* nil)
  (princ (strcat "\nGrabador detenido. " (itoa (length *GRAB-LOG*)) " pasos en " *GRAB-ARCHIVO*)))

(defun grab:abrir-lista (/ ruta)
  (grab:flush-pend)
  (if (and (null *GRAB-LOG*) (not *GRAB-ON*) (findfile (setq ruta (grab:ruta))))
    (progn (grab:cargar ruta) (setq *GRAB-ARCHIVO* ruta *GRAB-BASE* (length *GRAB-LOG*))))
  (if (or *GRAB-LOG* *GRAB-ON*)
    (grab:dialogo)
    (princ "\nNo hay pasos grabados en este dibujo. Use GRAB > Iniciar.")))

(defun c:GRAB (/ *error* op)
  (defun *error* (msg)
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (if *GRAB-ON*
    (progn
      (initget (if *GRAB-PAUSA* "Lista Reanudar Detener Archivo" "Lista Pausa Detener Archivo"))
      (setq op (getkword (strcat "\nGrabador " (if *GRAB-PAUSA* "EN PAUSA" "GRABANDO")
                                 " (" (itoa (length *GRAB-LOG*)) " pasos) [Lista/"
                                 (if *GRAB-PAUSA* "Reanudar" "Pausa")
                                 "/Detener/Archivo] <Lista>: ")))
      (if (null op) (setq op "Lista")))
    (progn
      (initget "Iniciar Lista Archivo")
      (setq op (getkword "\nGrabador DETENIDO [Iniciar/Lista/Archivo] <Iniciar>: "))
      (if (null op) (setq op "Iniciar"))))
  (cond
    ((= op "Iniciar")  (grab:iniciar))
    ((= op "Lista")    (grab:abrir-lista))
    ((= op "Pausa")    (grab:flush-pend) (setq *GRAB-PAUSA* T) (princ "\nGrabacion en pausa."))
    ((= op "Reanudar") (setq *GRAB-PAUSA* nil) (princ "\nGrabacion reanudada."))
    ((= op "Detener")  (grab:detener))
    ((= op "Archivo")
     (if (and (not *GRAB-ARCHIVO*) (findfile (grab:ruta))) (setq *GRAB-ARCHIVO* (grab:ruta)))
     (grab:flush-pend) (grab:abrir-log)))
  (princ))

(defun c:GRABPASOS () (grab:abrir-lista) (princ))

(princ "\nGRAB.lsp cargado. Comandos: GRAB (iniciar, lista, detener) y GRABPASOS (lista de pasos).")
(princ)
