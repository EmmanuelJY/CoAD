;;; =====================================================================
;;; GraduarViewport.lsp  -  Comando: GVP
;;; ---------------------------------------------------------------------
;;; Dibuja en el espacio papel marcas de division y textos en los lados
;;; de los viewports, con valores medidos en el MODELO respecto a un
;;; PUNTO BASE (origen 0,0) comun a toda la ejecucion.
;;;
;;;   Lados inferior / superior -> abscisas  (X relativa al punto base)
;;;   Lados izquierdo / derecho -> ordenadas (Y relativa al punto base)
;;;
;;; La graduacion empieza en el vertice inferior izquierdo del viewport;
;;; si ese vertice no cae en una marca, empieza en la siguiente marca.
;;; Las marcas son multiplos del espaciado contados desde el punto base,
;;; asi que coinciden entre viewports y laminas.
;;;
;;; Texto:  Valor = Valor inicial + distancia relativa * Factor
;;;   Formato Decimal    -> 0, 5, 10 ...
;;;   Formato Progresiva -> 0+000, 0+020 ...
;;;
;;; Funciona sin activar los viewports ni cambiar de pestana, en el
;;; layout actual o en varios layouts (por patron de nombre).
;;; Cada marca/texto guarda el viewport al que pertenece (XData "GVP"),
;;; para poder reemplazar la graduacion anterior al volver a ejecutar.
;;; =====================================================================

(vl-load-com)

;;; ---------------- Configuracion persistente ----------------
;; (clave  simbolo  valor-por-defecto)
;; Se guarda en el perfil de AutoCAD con SETENV (clave GVP_<clave>) y se
;; mantiene entre sesiones. El punto base se guarda en el propio dibujo.
(setq *GV:DEF*
  '(;; Eje horizontal (abscisas) - unidades de MODELO
    ("xesp"  *gv-xesp*  20.0)
    ("xcada" *gv-xcada* 5)
    ("xini"  *gv-xini*  0.0)
    ("xfac"  *gv-xfac*  1.0)
    ("xfmt"  *gv-xfmt*  "Progresiva")
    ("xdec"  *gv-xdec*  0)
    ("xpre"  *gv-xpre*  "")
    ("xsuf"  *gv-xsuf*  "")
    ;; Eje vertical (ordenadas) - unidades de MODELO
    ("yesp"  *gv-yesp*  5.0)
    ("ycada" *gv-ycada* 2)
    ("yini"  *gv-yini*  0.0)
    ("yfac"  *gv-yfac*  1.0)
    ("yfmt"  *gv-yfmt*  "Decimal")
    ("ydec"  *gv-ydec*  0)
    ("ypre"  *gv-ypre*  "")
    ("ysuf"  *gv-ysuf*  "")
    ;; Marcas y textos - unidades de PAPEL
    ("lmen"  *gv-lmen*  1.5)
    ("lmay"  *gv-lmay*  3.0)
    ("dir"   *gv-dir*   "Afuera")
    ("alt"   *gv-alt*   2.0)
    ("sep"   *gv-sep*   1.0)
    ("lat"   *gv-lat*   "Horizontal")
    ("estilo" *gv-estilo* "")      ; estilo de texto ("" = el actual, TEXTSTYLE)
    ("ancho" *gv-ancho* 0.0)       ; factor de ancho (0 = el del estilo)
    ;; Otros
    ("lados" *gv-lados* ("Inferior" "Izquierdo"))
    ("capa"  *gv-capa*  "GRAD-VIEWPORT")
    ;; Filtro de viewports (papel). 0 = sin limite
    ("anmin" *gv-anmin* 0.0)
    ("anmax" *gv-anmax* 0.0)
    ("almin" *gv-almin* 0.0)
    ("almax" *gv-almax* 0.0)
    ("vpcapa" *gv-vpcapa* "*")      ; capa del viewport (patron, ej. VP-PERFIL,VP-*)
    ("borrar" *gv-borrar* "Si")
    ("excluir" *gv-excluir* "000-00")))   ; layouts que nunca se gradúan (patron, ej. el layout base)

;; Texto guardado -> valor del mismo tipo que el valor por defecto
(defun GV:DeTexto (s def)
  (cond
    ((null s) def)
    ((= (type def) 'REAL) (cond ((distof s 2)) (def)))
    ((= (type def) 'INT)  (if (distof s 2) (atoi s) def))
    ((listp def) (if (= s "-") nil (GV:Split s ",")))
    (T s)))

;; Valor -> texto para guardar
(defun GV:ATexto (v def / dz r)
  (cond
    ((= (type def) 'REAL)
     (setq dz (getvar "DIMZIN")) (setvar "DIMZIN" 8)
     (setq r (rtos v 2 6)) (setvar "DIMZIN" dz) r)
    ((= (type def) 'INT) (itoa v))
    ((listp def) (if v (substr (apply 'strcat (mapcar '(lambda (x) (strcat "," x)) v)) 2) "-"))
    (T v)))

(defun GV:Cargar ()
  (foreach d *GV:DEF*
    (set (cadr d) (GV:DeTexto (getenv (strcat "GVP_" (car d))) (caddr d)))))

(defun GV:Guardar ()
  (foreach d *GV:DEF*
    (setenv (strcat "GVP_" (car d)) (GV:ATexto (eval (cadr d)) (caddr d)))))

;; Punto base: guardado en el dibujo (diccionario LDATA "GVP")
(defun GV:BaseCargar (/ b)
  (if (setq b (vlax-ldata-get "GVP" "BASE")) (setq *gv-base* b)))
(defun GV:BaseGuardar ()
  (if *gv-base* (vlax-ldata-put "GVP" "BASE" *gv-base*)))

(setq *GV:APP* "GVP")

;;; ---------------- Entrada con valor por defecto ----------------
(defun GV:real (msg val bits / r)
  (initget bits)
  (setq r (getreal (strcat "\n" msg " <" (rtos val 2 4) ">: ")))
  (if r r val))

(defun GV:int (msg val bits / r)
  (initget bits)
  (setq r (getint (strcat "\n" msg " <" (itoa val) ">: ")))
  (if r r val))

(defun GV:str (msg val / r)
  (setq r (getstring T (strcat "\n" msg " <" (if (= val "") "ninguno" val) ">: ")))
  (cond ((= r "") val) ((= r ".") "") (T r)))

(defun GV:kw (msg opts val / r)
  (initget opts)
  (setq r (getkword (strcat "\n" msg " [" (vl-string-translate " " "/" opts) "] <" val ">: ")))
  (if r r val))

;;; ---------------- Utilidades ----------------
(defun GV:Floor (x) (if (and (< x 0.0) (not (equal x (fix x) 1e-9))) (1- (fix x)) (fix x)))
(defun GV:Ceil  (x) (- (GV:Floor (- x))))

(defun GV:Split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))

(defun GV:PtTxt (p) (strcat (rtos (car p) 2 3) "," (rtos (cadr p) 2 3)))

(defun GV:LadosTxt ()
  (if *gv-lados*
    (substr (apply 'strcat (mapcar '(lambda (l) (strcat "," l)) *gv-lados*)) 2)
    "ninguno"))

;;; ---------------- Formato de texto ----------------
(defun GV:Pad (s n / p)
  (setq p (vl-string-search "." s))
  (repeat (max 0 (- n (if p p (strlen s)))) (setq s (strcat "0" s)))
  s)

(defun GV:Fmt (v fmt dec pre suf / neg km m s)
  (if (= fmt "Progresiva")
    (setq neg (minusp v)
          v   (atof (rtos (abs v) 2 dec))
          km  (fix (/ v 1000.0))
          m   (- v (* km 1000.0))
          s   (strcat (if neg "-" "") (itoa km) "+" (GV:Pad (rtos m 2 dec) 3)))
    (setq s (rtos v 2 dec)))
  (strcat pre s suf))

;;; ---------------- Configuracion ----------------
(defun GV:ConfEje (eje / p)
  (setq p (if (= eje "X") "*gv-x" "*gv-y"))
  (princ (strcat "\n--- Eje " (if (= eje "X") "horizontal (abscisas)" "vertical (ordenadas)")
                 ", unidades de modelo ---"))
  (set (read (strcat p "esp*"))  (GV:real "Espaciado entre marcas" (eval (read (strcat p "esp*"))) 6))
  (set (read (strcat p "cada*")) (GV:int  "Marca mayor (con texto) cada N marcas" (eval (read (strcat p "cada*"))) 6))
  (set (read (strcat p "ini*"))  (GV:real "Valor inicial en el punto base" (eval (read (strcat p "ini*"))) 0))
  (set (read (strcat p "fac*"))  (GV:real "Factor (valor por unidad de modelo)" (eval (read (strcat p "fac*"))) 2))
  (set (read (strcat p "fmt*"))  (GV:kw   "Formato" "Decimal Progresiva" (eval (read (strcat p "fmt*")))))
  (set (read (strcat p "dec*"))  (GV:int  "Decimales" (eval (read (strcat p "dec*"))) 4))
  (set (read (strcat p "pre*"))  (GV:str  "Prefijo (\".\" = ninguno)" (eval (read (strcat p "pre*")))))
  (set (read (strcat p "suf*"))  (GV:str  "Sufijo (\".\" = ninguno)" (eval (read (strcat p "suf*"))))))

(defun GV:Config (/ op)
  (while (progn
           (initget "Horizontal Vertical Marcas Texto Otros")
           (setq op (getkword "\nConfigurar [Horizontal/Vertical/Marcas/Texto/Otros] <Salir>: ")))
    (cond
      ((= op "Horizontal") (GV:ConfEje "X"))
      ((= op "Vertical")   (GV:ConfEje "Y"))
      ((= op "Marcas")
       (setq *gv-lmen* (GV:real "Longitud marca menor (papel)" *gv-lmen* 6)
             *gv-lmay* (GV:real "Longitud marca mayor (papel)" *gv-lmay* 6)
             *gv-dir*  (GV:kw   "Marcas hacia" "Afuera Adentro" *gv-dir*)))
      ((= op "Texto")
       (setq *gv-alt* (GV:real "Altura de texto (papel)" *gv-alt* 6)
             *gv-sep* (GV:real "Separacion texto-marca (papel)" *gv-sep* 4)
             *gv-lat* (GV:kw   "Texto en lados izquierdo/derecho" "Horizontal Vertical" *gv-lat*)
             *gv-estilo* (GV:str "Estilo de texto (\".\" = el actual)" *gv-estilo*)
             *gv-ancho*  (GV:real "Factor de ancho (0 = el del estilo)" *gv-ancho* 4))
       (if (and (/= *gv-estilo* "") (not (tblsearch "STYLE" *gv-estilo*)))
         (progn (princ (strcat "\nEl estilo " *gv-estilo* " no existe; se usara el actual."))
                (setq *gv-estilo* ""))))
      ((= op "Otros")
       (setq *gv-capa*   (GV:str  "Capa" *gv-capa*)
             *gv-anmin*  (GV:real "Filtro: ancho minimo del viewport en papel (0 = sin limite)" *gv-anmin* 4)
             *gv-anmax*  (GV:real "Filtro: ancho maximo (0 = sin limite)" *gv-anmax* 4)
             *gv-almin*  (GV:real "Filtro: alto minimo (0 = sin limite)" *gv-almin* 4)
             *gv-almax*  (GV:real "Filtro: alto maximo (0 = sin limite)" *gv-almax* 4)
             *gv-vpcapa* (GV:str  "Filtro: capa del viewport (patron, * = todas)" *gv-vpcapa*)
             *gv-excluir* (GV:str "Layouts a excluir siempre (patron, \".\" = ninguno)" *gv-excluir*)
             *gv-borrar* (GV:kw   "Reemplazar graduacion previa" "Si No" *gv-borrar*))
       (if (= *gv-capa* "") (setq *gv-capa* "0"))
       (if (= *gv-vpcapa* "") (setq *gv-vpcapa* "*")))))
  (GV:Guardar)
  (princ "\nConfiguracion guardada."))

;; Menu de lados: alterna cada lado hasta Enter
(defun GV:MenuLados (/ k)
  (while (progn
           (initget "Todos Ninguno Inferior Superior iZquierdo Derecho")
           (setq k (getkword (strcat "\nLados activos: " (GV:LadosTxt)
                                     "\nAlternar lado [Todos/Ninguno/Inferior/Superior/iZquierdo/Derecho] <Listo>: "))))
    (cond
      ((= k "Todos")   (setq *gv-lados* '("Inferior" "Superior" "Izquierdo" "Derecho")))
      ((= k "Ninguno") (setq *gv-lados* nil))
      (T
       (if (= k "iZquierdo") (setq k "Izquierdo"))
       (if (member k *gv-lados*)
         (setq *gv-lados* (vl-remove k *gv-lados*))
         (setq *gv-lados* (append *gv-lados* (list k)))))))
  (GV:Guardar)
  (princ (strcat "\nLados: " (GV:LadosTxt))))

;;; ---------------- Viewports ----------------
;; Datos de un viewport: (cx cy w h vcx vcy esc giro handle)
;;   cx,cy,w,h  : centro y tamano en papel
;;   vcx,vcy    : centro de la vista en el modelo (WCS)
;;   esc        : unidades de papel por unidad de modelo
(defun GV:VPDatos (e / ed c10 c12 c17)
  (setq ed  (entget e)
        c10 (cdr (assoc 10 ed))
        c12 (cdr (assoc 12 ed))
        c17 (cdr (assoc 17 ed)))
  (list (car c10) (cadr c10)
        (cdr (assoc 40 ed)) (cdr (assoc 41 ed))
        (+ (car c12) (car c17)) (+ (cadr c12) (cadr c17))
        (/ (cdr (assoc 41 ed)) (cdr (assoc 45 ed)))
        (cdr (assoc 51 ed))
        (cdr (assoc 5 ed))))

;; Viewport cumple el filtro de ancho, alto (rangos en papel) y capa
(defun GV:Filtro (ed / w h)
  (setq w (cdr (assoc 40 ed))
        h (cdr (assoc 41 ed)))
  (and (or (<= *gv-anmin* 0.0) (>= w (- *gv-anmin* 1e-6)))
       (or (<= *gv-anmax* 0.0) (<= w (+ *gv-anmax* 1e-6)))
       (or (<= *gv-almin* 0.0) (>= h (- *gv-almin* 1e-6)))
       (or (<= *gv-almax* 0.0) (<= h (+ *gv-almax* 1e-6)))
       (wcmatch (strcase (cdr (assoc 8 ed))) (strcase *gv-vpcapa*))))

(defun GV:FiltroTxt ()
  (strcat "ancho " (if (> *gv-anmin* 0) (rtos *gv-anmin* 2 1) "0") "-"
          (if (> *gv-anmax* 0) (rtos *gv-anmax* 2 1) "sin limite")
          ", alto " (if (> *gv-almin* 0) (rtos *gv-almin* 2 1) "0") "-"
          (if (> *gv-almax* 0) (rtos *gv-almax* 2 1) "sin limite")
          ", capa " *gv-vpcapa*))

;; Viewports graduables de un layout (excluye el viewport de papel, id 1)
(defun GV:VPsLayout (lay / res ed)
  (vlax-for o (vla-get-Block lay)
    (if (= (vla-get-ObjectName o) "AcDbViewport")
      (progn
        (setq ed (entget (vlax-vla-object->ename o)))
        (if (and (/= (cdr (assoc 69 ed)) 1) (GV:Filtro ed))
          (setq res (cons (vlax-vla-object->ename o) res))))))
  (reverse res))

;;; ---------------- Dibujo ----------------
;; XData de asociacion: handle del viewport como REFERENCIA (1005).
;; AutoCAD traduce las referencias 1005 al copiar un layout, asi cada copia
;; queda asociada a su propio viewport.
(defun GV:XD (h) (list (list -3 (list *GV:APP* (cons 1005 h)))))

(defun GV:Linea (lay a b h)
  (entmakex (append (list '(0 . "LINE") '(67 . 1) (cons 410 lay) (cons 8 *gv-capa*)
                          (cons 10 a) (cons 11 b))
                    (GV:XD h))))

;; Texto con justificacion (j72 j73) en el punto p
(defun GV:Estilo ()
  (if (and (/= *gv-estilo* "") (tblsearch "STYLE" *gv-estilo*))
    *gv-estilo*
    (getvar "TEXTSTYLE")))

;; Factor de ancho: el configurado, o el del estilo
(defun GV:Ancho (est)
  (if (> *gv-ancho* 0.0)
    *gv-ancho*
    (cond ((cdr (assoc 41 (tblsearch "STYLE" est)))) (1.0))))

(defun GV:Texto (lay p s rot j72 j73 h / est)
  (setq est (GV:Estilo))
  (entmakex (append (list '(0 . "TEXT") '(67 . 1) (cons 410 lay) (cons 8 *gv-capa*)
                          (cons 10 p) (cons 11 p) (cons 40 *gv-alt*) (cons 1 s)
                          (cons 50 rot) (cons 7 est) (cons 41 (GV:Ancho est))
                          (cons 72 j72) (cons 73 j73))
                    (GV:XD h))))

;; Handle del viewport asociado a una entidad de graduacion
;; (1005 = version actual, 1000 = versiones anteriores)
(defun GV:HandleDe (e / xd)
  (setq xd (cdr (assoc *GV:APP* (cdr (assoc -3 (entget e (list *GV:APP*)))))))
  (cond ((cdr (assoc 1005 xd))) ((cdr (assoc 1000 xd)))))

;; Escapa caracteres comodin para usar un nombre literal en filtros ssget/wcmatch
(defun GV:Esc (s / r c)
  (setq r "")
  (foreach c (vl-string->list s)
    (setq r (strcat r (if (member c (vl-string->list "#@.*?~[]-,`")) "`" "") (chr c))))
  r)

;; Normaliza un patron: separa por comas, quita espacios y vacios
(defun GV:Patron (p)
  (setq p (vl-remove "" (mapcar '(lambda (x) (vl-string-trim " \t" x)) (GV:Split p ","))))
  (if p (substr (apply 'strcat (mapcar '(lambda (x) (strcat "," x)) p)) 2) ""))

;; Objeto layout por nombre
(defun GV:LayObj (lay / r)
  (setq r (vl-catch-all-apply 'vla-Item
            (list (vla-get-Layouts (vla-get-ActiveDocument (vlax-get-acad-object))) lay)))
  (if (vl-catch-all-error-p r) nil r))

;; Recorre el espacio papel del layout (funciona aunque la pestana no este activa;
;; ssget "_X" no siempre devuelve objetos de pestanas inactivas).
;; Devuelve la lista de enames que cumplen (pred ename).
(defun GV:Recorrer (lay pred / lo r e)
  (if (setq lo (GV:LayObj lay))
    (vlax-for o (vla-get-Block lo)
      (setq e (vlax-vla-object->ename o))
      (if (apply pred (list e)) (setq r (cons e r)))))
  r)

;; Entidades de graduacion (con XData GVP) de un layout
(defun GV:GradLayout (lay)
  (GV:Recorrer lay '(lambda (e) (assoc -3 (entget e (list *GV:APP*))))))

;; Handles de todos los viewports que existen en un layout (sin filtro)
(defun GV:HandlesVP (lay)
  (mapcar '(lambda (e) (cdr (assoc 5 (entget e))))
          (GV:Recorrer lay '(lambda (e) (= (cdr (assoc 0 (entget e))) "VIEWPORT")))))

;; Cantidad de objetos en la capa de graduacion del layout sin XData GVP
(defun GV:SinAsociar (lay)
  (length (GV:Recorrer lay '(lambda (e / ed)
                              (setq ed (entget e (list *GV:APP*)))
                              (and (= (strcase (cdr (assoc 8 ed))) (strcase *gv-capa*))
                                   (not (assoc -3 ed)))))))

;; Borra una entidad aunque su layout no este activo
(defun GV:Del (e)
  (not (vl-catch-all-error-p
         (vl-catch-all-apply 'vla-Delete (list (vlax-ename->vla-object e))))))

;; Borra la graduacion previa del viewport h en el layout
(defun GV:Borrar (lay h / n)
  (setq n 0)
  (foreach e (GV:GradLayout lay)
    (if (and (= (GV:HandleDe e) h) (GV:Del e))
      (setq n (1+ n))))
  n)

;; Borra la graduacion huerfana del layout: la que apunta a un viewport que
;; ya no existe en esa pestana (viewport borrado, o graduacion heredada de
;; otro layout al copiarlo con versiones anteriores).
(defun GV:Huerfanos (lay / vps n h)
  (setq vps (GV:HandlesVP lay) n 0)
  (foreach e (GV:GradLayout lay)
    (setq h (GV:HandleDe e))
    (if (and (or (null h) (not (member h vps))) (GV:Del e))
      (setq n (1+ n))))
  n)

;; Gradua un lado.
;;   lado : "Inferior" "Superior" "Izquierdo" "Derecho"
;; Devuelve (marcas textos)
(defun GV:Lado (lay d lado / cx cy w h vcx vcy esc hd horiz esp cada ini fac fmt dec pre suf
                          o0 mmin mmax k kf rel m pp mayor lm sgn a b off ptx nm nt rot j72 j73)
  (setq cx (nth 0 d) cy (nth 1 d) w (nth 2 d) h (nth 3 d)
        vcx (nth 4 d) vcy (nth 5 d) esc (nth 6 d) hd (nth 8 d)
        horiz (member lado '("Inferior" "Superior"))
        nm 0 nt 0)
  (if horiz
    (setq esp *gv-xesp* cada *gv-xcada* ini *gv-xini* fac *gv-xfac*
          fmt *gv-xfmt* dec *gv-xdec* pre *gv-xpre* suf *gv-xsuf*
          o0  (car *gv-base*)
          mmin (- vcx (/ w 2.0 esc))           ; X modelo en el borde izquierdo
          mmax (+ vcx (/ w 2.0 esc)))
    (setq esp *gv-yesp* cada *gv-ycada* ini *gv-yini* fac *gv-yfac*
          fmt *gv-yfmt* dec *gv-ydec* pre *gv-ypre* suf *gv-ysuf*
          o0  (cadr *gv-base*)
          mmin (- vcy (/ h 2.0 esc))           ; Y modelo en el borde inferior
          mmax (+ vcy (/ h 2.0 esc))))
  ;; Signo hacia afuera del lado
  (setq sgn (if (member lado '("Inferior" "Izquierdo")) -1.0 1.0))
  ;; Primera y ultima marca (multiplos del espaciado desde el punto base)
  (setq k  (GV:Ceil  (- (/ (- mmin o0) esp) 1e-9))
        kf (GV:Floor (+ (/ (- mmax o0) esp) 1e-9)))
  (while (<= k kf)
    (setq rel   (* k esp)
          m     (+ o0 rel)
          pp    (+ (if horiz cx cy) (* (- m (if horiz vcx vcy)) esc))   ; posicion en papel
          mayor (zerop (rem k cada))
          lm    (if mayor *gv-lmay* *gv-lmen*)
          lm    (if (= *gv-dir* "Afuera") (* sgn lm) (- (* sgn lm))))
    ;; Marca
    (if horiz
      (setq a (list pp (+ cy (* sgn (/ h 2.0))) 0.0)
            b (list pp (+ (cadr a) lm) 0.0))
      (setq a (list (+ cx (* sgn (/ w 2.0))) pp 0.0)
            b (list (+ (car a) lm) pp 0.0)))
    (GV:Linea lay a b hd)
    (setq nm (1+ nm))
    ;; Texto en marcas mayores (siempre por fuera del viewport)
    (if mayor
      (progn
        (setq off (+ (if (= *gv-dir* "Afuera") (abs lm) 0.0) *gv-sep*)
              ptx (if horiz
                    (list pp (+ (cadr a) (* sgn off)) 0.0)
                    (list (+ (car a) (* sgn off)) pp 0.0)))
        (cond
          ((= lado "Inferior")  (setq rot 0.0 j72 1 j73 3))     ; superior-centro
          ((= lado "Superior")  (setq rot 0.0 j72 1 j73 1))     ; inferior-centro
          ((= *gv-lat* "Vertical")
           (setq rot (/ pi 2.0) j72 1 j73 (if (= lado "Izquierdo") 1 3)))
          ((= lado "Izquierdo") (setq rot 0.0 j72 2 j73 2))     ; medio-derecha
          (T                    (setq rot 0.0 j72 0 j73 2)))    ; medio-izquierda
        (GV:Texto lay ptx (GV:Fmt (+ ini (* rel fac)) fmt dec pre suf) rot j72 j73 hd)
        (setq nt (1+ nt))))
    (setq k (1+ k)))
  (list nm nt))

;; Gradua un viewport en su layout. Devuelve (marcas textos)
(defun GV:Viewport (lay e / d r nm nt)
  (setq d (GV:VPDatos e) nm 0 nt 0)
  (if (not (equal (rem (nth 7 d) (* 2.0 pi)) 0.0 1e-6))
    (princ (strcat "\n  Aviso: viewport girado en " lay ", la graduacion no seria valida. Se omite."))
    (progn
      (if (= *gv-borrar* "Si") (GV:Borrar lay (nth 8 d)))
      (foreach l *gv-lados*
        (setq r  (GV:Lado lay d l)
              nm (+ nm (car r))
              nt (+ nt (cadr r))))))
  (list nm nt))

;;; ---------------- Punto base ----------------
;; Convierte un punto de papel a modelo usando el viewport del layout actual que lo contiene
(defun GV:PapelAModelo (p / lay res d)
  (setq lay (vla-get-ActiveLayout (vla-get-ActiveDocument (vlax-get-acad-object))))
  (foreach e (GV:VPsLayout lay)
    (setq d (GV:VPDatos e))
    (if (and (null res)
             (<= (abs (- (car p)  (nth 0 d))) (/ (nth 2 d) 2.0))
             (<= (abs (- (cadr p) (nth 1 d))) (/ (nth 3 d) 2.0)))
      (setq res (list (+ (nth 4 d) (/ (- (car p)  (nth 0 d)) (nth 6 d)))
                      (+ (nth 5 d) (/ (- (cadr p) (nth 1 d)) (nth 6 d)))))))
  res)

(defun GV:PedirBase (/ p s xy)
  (princ (strcat "\nPunto base actual (modelo): " (if *gv-base* (GV:PtTxt *gv-base*) "sin definir")))
  (princ "\n  Puede picarlo en el modelo, dentro de un viewport activo (doble clic) o sobre un viewport en papel.")
  (initget "Coordenadas")
  (setq p (getpoint "\nPunto base (origen 0,0) o [Coordenadas] <actual>: "))
  (cond
    ((= p "Coordenadas")
     (setq s  (getstring "\nCoordenadas de modelo X,Y: ")
           xy (mapcar 'distof (GV:Split s ",")))
     (if (and (= (length xy) 2) (car xy) (cadr xy))
       (setq *gv-base* xy)
       (princ "\nCoordenadas no validas.")))
    ((null p) nil)
    ((or (= (getvar "TILEMODE") 1) (/= (getvar "CVPORT") 1))   ; en modelo
     (setq p (trans p 1 0) *gv-base* (list (car p) (cadr p))))
    (T                                                          ; en papel
     (if (setq xy (GV:PapelAModelo (trans p 1 0)))
       (setq *gv-base* xy)
       (princ "\nEl punto no esta sobre ningun viewport."))))
  (GV:BaseGuardar)
  (if *gv-base* (princ (strcat "\nPunto base: " (GV:PtTxt *gv-base*)))))

;;; ---------------- Cuadro de dialogo ----------------
(setq *GV:FMTS* '("Decimal" "Progresiva")
      *GV:DIRS* '("Afuera" "Adentro")
      *GV:LATS* '("Horizontal" "Vertical")
      *GV:LADOSALL* '("Inferior" "Superior" "Izquierdo" "Derecho"))

;; Escribe el DCL en un archivo temporal y devuelve su ruta
(defun GV:EscribirDCL (/ ruta f eje caja)
  (setq ruta (vl-filename-mktemp "gvp" nil ".dcl")
        f    (open ruta "w"))
  (defun eje (p titulo)
    (strcat ": boxed_column { label = \"" titulo "\";"
            ": edit_box { key = \"" p "esp\";  label = \"Espaciado (modelo)\"; edit_width = 9; }"
            ": edit_box { key = \"" p "cada\"; label = \"Texto cada N marcas\"; edit_width = 9; }"
            ": edit_box { key = \"" p "ini\";  label = \"Valor en el punto base\"; edit_width = 9; }"
            ": edit_box { key = \"" p "fac\";  label = \"Factor\"; edit_width = 9; }"
            ": popup_list { key = \"" p "fmt\"; label = \"Formato\"; edit_width = 12; }"
            ": edit_box { key = \"" p "dec\";  label = \"Decimales\"; edit_width = 9; }"
            ": edit_box { key = \"" p "pre\";  label = \"Prefijo\"; edit_width = 9; }"
            ": edit_box { key = \"" p "suf\";  label = \"Sufijo\"; edit_width = 9; }"
            "}"))
  (foreach l
    (list
      "gvp_dlg : dialog { label = \"Graduar viewports - Configuracion (GVP)\";"
      ": row {"
      (eje "x" "Eje horizontal - abscisas (lados inf./sup.)")
      (eje "y" "Eje vertical - ordenadas (lados izq./der.)")
      ": column {"
      ": boxed_column { label = \"Lados a graduar\";"
      ": toggle { key = \"lInferior\";  label = \"Inferior\"; }"
      ": toggle { key = \"lSuperior\";  label = \"Superior\"; }"
      ": toggle { key = \"lIzquierdo\"; label = \"Izquierdo\"; }"
      ": toggle { key = \"lDerecho\";   label = \"Derecho\"; }"
      ": button { key = \"ltodos\"; label = \"Todos / ninguno\"; }"
      "}"
      ": boxed_column { label = \"Marcas (papel)\";"
      ": edit_box { key = \"lmen\"; label = \"Long. menor\"; edit_width = 7; }"
      ": edit_box { key = \"lmay\"; label = \"Long. mayor\"; edit_width = 7; }"
      ": popup_list { key = \"dir\"; label = \"Hacia\"; edit_width = 10; }"
      "}"
      ": boxed_column { label = \"Texto (papel)\";"
      ": edit_box { key = \"alt\"; label = \"Altura\"; edit_width = 7; }"
      ": edit_box { key = \"sep\"; label = \"Separacion\"; edit_width = 7; }"
      ": popup_list { key = \"lat\"; label = \"Laterales\"; edit_width = 10; }"
      ": popup_list { key = \"estilo\"; label = \"Estilo\"; edit_width = 14; }"
      ": edit_box { key = \"ancho\"; label = \"Factor ancho (0=estilo)\"; edit_width = 7; }"
      "}"
      "}"
      "}"
      ": row {"
      ": boxed_column { label = \"Otros\";"
      ": edit_box { key = \"capa\"; label = \"Capa\"; edit_width = 20; }"
      ": toggle { key = \"borrar\"; label = \"Reemplazar graduacion previa del viewport\"; }"
      ": edit_box { key = \"excluir\"; label = \"Excluir layouts (patron)\"; edit_width = 20; }"
      "}"
      ": boxed_column { label = \"Filtro de viewports (papel, 0 = sin limite)\";"
      ": row { : edit_box { key = \"anmin\"; label = \"Ancho min\"; edit_width = 7; }"
      "        : edit_box { key = \"anmax\"; label = \"max\"; edit_width = 7; } }"
      ": row { : edit_box { key = \"almin\"; label = \"Alto  min\"; edit_width = 7; }"
      "        : edit_box { key = \"almax\"; label = \"max\"; edit_width = 7; } }"
      ": edit_box { key = \"vpcapa\"; label = \"Capa (patron)\"; edit_width = 18; }"
      ": button { key = \"medir\"; label = \"Tomar de un viewport <\"; }"
      "}"
      ": boxed_column { label = \"Punto base / origen 0,0 (modelo, guardado en el dibujo)\";"
      ": edit_box { key = \"basex\"; label = \"X\"; edit_width = 16; }"
      ": edit_box { key = \"basey\"; label = \"Y\"; edit_width = 16; }"
      ": button { key = \"pick\"; label = \"Elegir en el dibujo <\"; }"
      "}"
      "}"
      ": row { : button { key = \"reset\"; label = \"Valores por defecto\"; } ok_cancel; }"
      "errtile;"
      "}")
    (write-line l f))
  (close f)
  ruta)

;; Estilos de texto del dibujo; el primero "(actual: X)" equivale a ""
(defun GV:ListaEstilos (/ r t1)
  (while (setq t1 (tblnext "STYLE" (null t1)))
    (if (/= (cdr (assoc 2 t1)) "")          ; omite estilos de formas sin nombre
      (setq r (cons (cdr (assoc 2 t1)) r))))
  (cons (strcat "(actual: " (getvar "TEXTSTYLE") ")")
        (vl-sort r '<)))

;; Estado del dialogo: lista (clave . texto)
(defun GV:Estado (/ r)
  (foreach d *GV:DEF*
    (if (/= (car d) "lados")
      (setq r (cons (cons (car d) (GV:ATexto (eval (cadr d)) (caddr d))) r))))
  (foreach l *GV:LADOSALL*
    (setq r (cons (cons (strcat "l" l) (if (member l *gv-lados*) "1" "0")) r)))
  (setq r (cons (cons "borrar" (if (= *gv-borrar* "Si") "1" "0"))
                (vl-remove (assoc "borrar" r) r)))
  (setq r (cons (cons "basex" (if *gv-base* (GV:ATexto (car *gv-base*) 0.0) "")) r)
        r (cons (cons "basey" (if *gv-base* (GV:ATexto (cadr *gv-base*) 0.0) "")) r))
  r)

(defun GV:EstadoDefecto (/ r)
  (foreach d *GV:DEF*
    (if (/= (car d) "lados")
      (setq r (cons (cons (car d) (GV:ATexto (caddr d) (caddr d))) r))))
  (foreach l *GV:LADOSALL*
    (setq r (cons (cons (strcat "l" l) (if (member l '("Inferior" "Izquierdo")) "1" "0")) r)))
  (setq r (cons (cons "borrar" "1") (vl-remove (assoc "borrar" r) r)))
  (setq r (cons (assoc "basex" *GV:EST*) (cons (assoc "basey" *GV:EST*) r)))
  r)

(defun GV:Popup (key lst val)
  (start_list key) (mapcar 'add_list lst) (end_list)
  (set_tile key (itoa (cond ((vl-position val lst)) (0)))))

(defun GV:PonerTiles (st)
  (foreach p st
    (cond
      ((member (car p) '("xfmt" "yfmt")) (GV:Popup (car p) *GV:FMTS* (cdr p)))
      ((= (car p) "dir") (GV:Popup "dir" *GV:DIRS* (cdr p)))
      ((= (car p) "lat") (GV:Popup "lat" *GV:LATS* (cdr p)))
      ((= (car p) "estilo")
       (GV:Popup "estilo" *GV:ESTILOS*
                 (if (member (cdr p) (cdr *GV:ESTILOS*)) (cdr p) (car *GV:ESTILOS*))))
      (T (set_tile (car p) (cdr p))))))

(defun GV:LeerTiles (/ r v)
  (foreach p *GV:EST*
    (setq v (get_tile (car p)))
    (cond
      ((member (car p) '("xfmt" "yfmt")) (setq v (nth (atoi v) *GV:FMTS*)))
      ((= (car p) "dir") (setq v (nth (atoi v) *GV:DIRS*)))
      ((= (car p) "lat") (setq v (nth (atoi v) *GV:LATS*)))
      ((= (car p) "estilo") (setq v (if (= v "0") "" (nth (atoi v) *GV:ESTILOS*)))))
    (setq r (cons (cons (car p) v) r)))
  (setq *GV:EST* r))

;; Valida el estado; devuelve mensaje de error o nil
(defun GV:Validar (st / v err num)
  (defun num (k) (distof (cdr (assoc k st)) 2))
  (foreach k '("xesp" "yesp" "lmen" "lmay" "alt")
    (if (and (not err) (not (and (num k) (> (num k) 0.0))))
      (setq err (strcat "Valor no valido en " k " (debe ser > 0)."))))
  (foreach k '("xcada" "ycada")
    (if (and (not err) (not (and (num k) (>= (num k) 1) (equal (num k) (fix (num k)) 1e-9))))
      (setq err (strcat "Valor no valido en " k " (entero >= 1)."))))
  (foreach k '("xdec" "ydec")
    (if (and (not err) (not (and (num k) (<= 0 (num k) 8))))
      (setq err (strcat "Valor no valido en " k " (entero de 0 a 8)."))))
  (foreach k '("anmin" "anmax" "almin" "almax")
    (if (and (not err) (not (and (num k) (>= (num k) 0.0))))
      (setq err (strcat "Valor no valido en " k " (numero >= 0)."))))
  (if (and (not err) (> (num "anmax") 0.0) (< (num "anmax") (num "anmin")))
    (setq err "Filtro: el ancho maximo es menor que el minimo."))
  (if (and (not err) (> (num "almax") 0.0) (< (num "almax") (num "almin")))
    (setq err "Filtro: el alto maximo es menor que el minimo."))
  (if (and (not err) (not (and (num "ancho") (>= (num "ancho") 0.0))))
    (setq err "Factor de ancho no valido (numero >= 0)."))
  (foreach k '("xini" "yini" "xfac" "yfac" "sep")
    (if (and (not err) (not (num k)))
      (setq err (strcat "Valor no valido en " k "."))))
  (if (and (not err)
           (or (/= (cdr (assoc "basex" st)) "") (/= (cdr (assoc "basey" st)) ""))
           (not (and (num "basex") (num "basey"))))
    (setq err "Punto base no valido (deje X e Y vacios o con numeros)."))
  err)

;; Aplica el estado a las variables y guarda
(defun GV:Aplicar (st / v)
  (foreach d *GV:DEF*
    (if (setq v (assoc (car d) st))
      (set (cadr d) (GV:DeTexto (cdr v) (caddr d)))))
  (setq *gv-borrar* (if (= (cdr (assoc "borrar" st)) "1") "Si" "No")
        *gv-lados*  (vl-remove-if-not
                      '(lambda (l) (= (cdr (assoc (strcat "l" l) st)) "1"))
                      *GV:LADOSALL*))
  (if (= *gv-capa* "") (setq *gv-capa* "GRAD-VIEWPORT"))
  (if (= *gv-vpcapa* "") (setq *gv-vpcapa* "*"))
  (if (and (distof (cdr (assoc "basex" st)) 2) (distof (cdr (assoc "basey" st)) 2))
    (setq *gv-base* (list (distof (cdr (assoc "basex" st)) 2)
                          (distof (cdr (assoc "basey" st)) 2))))
  (GV:Guardar)
  (GV:BaseGuardar))

;; Toma ancho, alto y capa de un viewport elegido (tolerancia +-2 mm) para el filtro
(defun GV:MedirVP (/ e ed w h tol)
  (setq tol 2.0)
  (if (= (getvar "TILEMODE") 1)
    (princ "\nPase a un layout para elegir un viewport.")
    (progn
      (if (/= (getvar "CVPORT") 1) (command "_.PSPACE"))
      (setq e (car (entsel "\nSeleccione el borde de un viewport de referencia: ")))
      (if (and e (= (cdr (assoc 0 (setq ed (entget e)))) "VIEWPORT"))
        (progn
          (setq w (cdr (assoc 40 ed)) h (cdr (assoc 41 ed)))
          (setq *GV:EST* (vl-remove-if '(lambda (p) (member (car p) '("anmin" "anmax" "almin" "almax" "vpcapa")))
                                       *GV:EST*))
          (setq *GV:EST* (append (list (cons "anmin" (GV:ATexto (max 0.0 (- w tol)) 0.0))
                                       (cons "anmax" (GV:ATexto (+ w tol) 0.0))
                                       (cons "almin" (GV:ATexto (max 0.0 (- h tol)) 0.0))
                                       (cons "almax" (GV:ATexto (+ h tol) 0.0))
                                       (cons "vpcapa" (cdr (assoc 8 ed))))
                                 *GV:EST*))
          (princ (strcat "\nViewport " (rtos w 2 2) " x " (rtos h 2 2) " en capa " (cdr (assoc 8 ed)))))
        (princ "\nNo es un viewport.")))))

;; Abre el dialogo. Devuelve T si se pudo mostrar (aceptado o cancelado).
(defun GV:Dialogo (/ ruta id res b todos)
  (setq ruta (GV:EscribirDCL)
        *GV:ESTILOS* (GV:ListaEstilos)
        *GV:EST* (GV:Estado)
        res 2)
  (if (< (setq id (load_dialog ruta)) 0)
    (progn (princ "\nNo se pudo cargar el dialogo; se usara la linea de comandos.") nil)
    (progn
      (while (member res '(2 3))
        (if (not (new_dialog "gvp_dlg" id))
          (setq res -1)
          (progn
            (GV:PonerTiles *GV:EST*)
            (action_tile "pick"   "(GV:LeerTiles) (done_dialog 2)")
            (action_tile "medir"  "(GV:LeerTiles) (done_dialog 3)")
            (action_tile "reset"  "(setq *GV:EST* (GV:EstadoDefecto)) (GV:PonerTiles *GV:EST*)")
            (action_tile "ltodos"
              "(setq todos (if (vl-some '(lambda (l) (= (get_tile (strcat \"l\" l)) \"0\")) *GV:LADOSALL*) \"1\" \"0\"))
               (foreach l *GV:LADOSALL* (set_tile (strcat \"l\" l) todos))")
            (action_tile "accept"
              "(GV:LeerTiles)
               (if (setq b (GV:Validar *GV:EST*))
                 (set_tile \"error\" b)
                 (done_dialog 1))")
            (action_tile "cancel" "(done_dialog 0)")
            (setq res (start_dialog))
            ;; Tomar el filtro de un viewport y volver al dialogo
            (if (= res 3) (GV:MedirVP))
            ;; Elegir punto base en el dibujo y volver al dialogo
            (if (= res 2)
              (progn
                (GV:PedirBase)
                (if *gv-base*
                  (setq *GV:EST* (cons (cons "basex" (GV:ATexto (car *gv-base*) 0.0))
                                       (cons (cons "basey" (GV:ATexto (cadr *gv-base*) 0.0))
                                             (vl-remove (assoc "basex" *GV:EST*)
                                                        (vl-remove (assoc "basey" *GV:EST*) *GV:EST*)))))))))))
      (unload_dialog id)
      (vl-file-delete ruta)
      (if (= res 1)
        (progn (GV:Aplicar *GV:EST*) (princ "\nConfiguracion guardada.")))
      T)))

;; Comando directo para la configuracion
(defun c:GVPCFG ()
  (GV:BaseCargar)
  (if (not (GV:Dialogo)) (GV:Config))
  (princ))

;; Lista de layouts con seleccion multiple. Devuelve los nombres elegidos.
(defun GV:ElegirLayouts (nombres / ruta f id res sel)
  (setq ruta (vl-filename-mktemp "gvpl" nil ".dcl") f (open ruta "w"))
  (foreach l (list "gvp_lay : dialog { label = \"GVP - Layouts a graduar\";"
                   ": list_box { key = \"lst\"; multiple_select = true; width = 40; height = 25; }"
                   ": row { : button { key = \"todos\"; label = \"Todos\"; }"
                   "        : button { key = \"ninguno\"; label = \"Ninguno\"; } }"
                   "ok_cancel; }")
    (write-line l f))
  (close f)
  (if (and (>= (setq id (load_dialog ruta)) 0) (new_dialog "gvp_lay" id))
    (progn
      (start_list "lst") (mapcar 'add_list nombres) (end_list)
      (action_tile "todos"
        "(set_tile \"lst\" (substr (apply 'strcat (mapcar '(lambda (i) (strcat \" \" (itoa i))) (GV:Rango (length nombres)))) 2))")
      (action_tile "ninguno" "(set_tile \"lst\" \"\")")
      (action_tile "accept" "(setq sel (get_tile \"lst\")) (done_dialog 1)")
      (action_tile "cancel" "(done_dialog 0)")
      (setq res (start_dialog))
      (unload_dialog id)))
  (vl-file-delete ruta)
  (if (and (= res 1) sel (/= sel ""))
    (mapcar '(lambda (i) (nth i nombres)) (read (strcat "(" sel ")")))))

(defun GV:Rango (n / i r) (setq i n) (while (> i 0) (setq i (1- i) r (cons i r))) r)

;; Resumen corto de nombres: "033-01 ... 033-12"
(defun GV:Resumen (nombres)
  (cond ((null nombres) "")
        ((<= (length nombres) 6) (substr (apply 'strcat (mapcar '(lambda (x) (strcat ", " x)) nombres)) 3))
        (T (strcat (car nombres) ", " (cadr nombres) " ... " (last nombres)))))

;;; ---------------- Comando principal ----------------
(defun c:GVP (/ *error* doc lays op modo ss i lst pat lay nombre r nm nt nv nl nh oldDz
                todos elegidos capaObj bloq ns)
  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        lays (vla-get-Layouts doc))

  (defun *error* (msg)
    (if bloq (vla-put-Lock capaObj :vlax-true))
    (if oldDz (setvar "DIMZIN" oldDz))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  (GV:BaseCargar)
  ;; Menu principal
  (while (not modo)
    (initget "Configurar Lados Base Multiples")
    (setq op (getkword (strcat "\nGVP  Lados: " (GV:LadosTxt)
                               "  |  Base: " (if *gv-base* (GV:PtTxt *gv-base*) "sin definir")
                               "\nFiltro: " (GV:FiltroTxt)
                               "\n[Configurar/Lados/Base/Multiples] <Este layout>: ")))
    (cond
      ((= op "Configurar") (if (not (GV:Dialogo)) (GV:Config)))
      ((= op "Lados")      (GV:MenuLados))
      ((= op "Base")       (GV:PedirBase))
      ((= op "Multiples")  (setq modo "Multiples"))
      (T                   (setq modo "Este"))))

  (if (null *gv-lados*) (progn (princ "\nNo hay lados activos.") (exit)))
  (if (null *gv-base*) (GV:PedirBase))
  (if (null *gv-base*) (progn (princ "\nSe requiere el punto base.") (exit)))

  ;; Lista ((nombre-layout . (viewports...)) ...)
  (if (= modo "Este")
    (progn
      (if (= (getvar "TILEMODE") 1)
        (progn (princ "\nPase a un layout o use la opcion Multiples layouts.") (exit)))
      (if (/= (getvar "CVPORT") 1) (command "_.PSPACE"))
      (setq lay (vla-get-ActiveLayout doc))
      (princ "\nSeleccione viewports (Enter = todos los del layout): ")
      (if (setq ss (ssget '((0 . "VIEWPORT"))))
        (progn
          (setq i 0)
          (while (< i (sslength ss))
            (if (/= (cdr (assoc 69 (entget (ssname ss i)))) 1)
              (setq r (cons (ssname ss i) r)))
            (setq i (1+ i)))
          (setq lst (list (cons (vla-get-Name lay) (reverse r)))))
        (setq lst (list (cons (vla-get-Name lay) (GV:VPsLayout lay))))))
    (progn
      ;; Todos los layouts (menos Model y los excluidos), ordenados
      (setq todos nil)
      (vlax-for l lays
        (if (and (/= (strcase (vla-get-Name l)) "MODEL")
                 (not (and (/= (GV:Patron *gv-excluir*) "")
                           (wcmatch (strcase (vla-get-Name l)) (strcase (GV:Patron *gv-excluir*))))))
          (setq todos (cons (vla-get-Name l) todos))))
      (setq todos (vl-sort todos '<))
      (if (/= (GV:Patron *gv-excluir*) "")
        (princ (strcat "\nExcluidos: " (GV:Patron *gv-excluir*) " (se cambia en Configurar)")))
      (initget "Lista")
      (setq pat (getkword "\nLayouts: [Lista] o Enter para escribir un patron: "))
      (if (= pat "Lista")
        (setq elegidos (GV:ElegirLayouts todos))
        (progn
          (setq pat (GV:Patron (getstring T "\nPatron de layouts (ej. 033-*, 034-*) <*>: ")))
          (if (= pat "") (setq pat "*"))
          (setq elegidos (vl-remove-if-not '(lambda (n) (wcmatch (strcase n) (strcase pat))) todos))))
      (princ (strcat "\n" (itoa (length elegidos)) " layout(s): " (GV:Resumen elegidos)))
      (foreach n elegidos
        (setq lst (cons (cons n (GV:VPsLayout (vla-Item lays n))) lst)))
      (setq lst (vl-sort lst '(lambda (a b) (< (car a) (car b)))))))

  (if (null lst) (progn (princ "\nNingun layout coincide.") (exit)))

  (setq oldDz (getvar "DIMZIN"))
  (setvar "DIMZIN" 0)
  (vla-StartUndoMark doc)
  (if (not (tblsearch "LAYER" *gv-capa*)) (vla-Add (vla-get-Layers doc) *gv-capa*))
  (setq capaObj (vla-Item (vla-get-Layers doc) *gv-capa*)
        bloq    (= (vla-get-Lock capaObj) :vlax-true))
  (if bloq (vla-put-Lock capaObj :vlax-false))
  (if (not (tblsearch "APPID" *GV:APP*)) (regapp *GV:APP*))

  (setq nm 0 nt 0 nv 0 nl 0)
  (setq nh 0 ns 0)
  (foreach par lst
    (setq nombre (car par))
    (if (cdr par) (setq nl (1+ nl)))
    (if (= *gv-borrar* "Si") (setq nh (+ nh (GV:Huerfanos nombre))))
    (setq ns (+ ns (GV:SinAsociar nombre)))
    (foreach e (cdr par)
      (setq r  (GV:Viewport nombre e)
            nm (+ nm (car r))
            nt (+ nt (cadr r))
            nv (1+ nv))))

  (if bloq (vla-put-Lock capaObj :vlax-true))
  (vla-EndUndoMark doc)
  (setvar "DIMZIN" oldDz)
  (if (> ns 0)
    (princ (strcat "\nAVISO: " (itoa ns) " objeto(s) en la capa " *gv-capa*
                   " sin asociacion a un viewport (posible graduacion de otra herramienta, p. ej. LGRAD)."
                   " GVP no los borra; reviselos.")))
  (princ (strcat "\nListo: " (itoa nl) " layout(s), " (itoa nv) " viewport(s), "
                 (itoa nm) " marcas, " (itoa nt) " textos en la capa " *gv-capa* "."
                 (if (> nh 0) (strcat "\nLimpieza: " (itoa nh) " objeto(s) de graduacion huerfana eliminados.") "")))
  (princ))

(GV:Cargar)
(GV:BaseCargar)
(princ "\nGraduarViewport cargado. Comandos: GVP (graduar)  |  GVPCFG (configuracion)")
(princ)
