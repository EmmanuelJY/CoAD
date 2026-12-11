;;; ==========================================================================
;;; ExportarImagen.lsp  (v1, basado en ExportarSVG v8)
;;; Comandos:
;;;   EXPIMG        marco / captura (sin marco lo pide; con marco captura)
;;;   EXPIMGMARCO   marco nuevo (reemplaza al anterior)
;;;   EXPIMGCFG     cuadro de configuracion   (-EXPIMGCFG: por linea de comandos)
;;;   EXPIMGEXCEL   reenvia la ultima imagen a Excel
;;;   EXPIMGDIAG    informe de objetos para depurar
;;;
;;;   Exporta lo que se ve dentro de un marco en UN SOLO formato, el elegido
;;;   en la configuracion: ese mismo archivo es el que se guarda y el que se
;;;   inserta en Excel (directo o por macro). Formatos:
;;;     SVG  vectorial (Office 365 / 2019+)
;;;     EMF  metaarchivo mejorado, vectorial: Excel, Word, PowerPoint (todas
;;;          las versiones) y otros programas. EMF+ conserva transparencias;
;;;          "clasico" es solo GDI, para programas antiguos.
;;;     PNG  alta resolucion, fondo transparente
;;;     JPG  alta resolucion, fondo blanco, liviano
;;;   El SVG intermedio (para EMF/PNG/JPG) se crea en %TEMP% y se borra.
;;;   EMF/PNG/JPG se generan con el conversor PowerShell incluido al final de
;;;   este archivo (no hace falta ningun otro archivo).
;;;
;;;   Flujo:  EXPIMG -> dos esquinas -> [editar el marco] -> ENTER = captura
;;;     izquierda -> derecha = VENTANA (marco azul): objetos completos dentro
;;;     derecha -> izquierda = CRUCE   (marco verde): dentro o que tocan
;;;   El marco es una polilinea en la capa EXPIMG-MARCO (no se imprime),
;;;   editable con pinzamientos; se borra despues de capturar.
;;;   Tamano = el del marco en pantalla con el zoom actual.
;;;   Archivo: junto al DWG (o en la carpeta configurada) como
;;;   <dwg>_cap_01.<ext>, _02...
;;;
;;;   Excel: Insertar = en la celda activa de la hoja activa.
;;;          Macro    = Application.Run <macro> (ruta, ancho_px, alto_px, dwg)
;;;                     (por defecto RecibirImagen, de modInsertarSVG.bas).
;;;          No       = solo se guarda el archivo.
;;;
;;;   Color: Original / Contraste (oscurece los colores muy claros) / Negro.
;;;   Respeta color, tipo de linea, grosor, transparencia y orden de dibujo.
;;;   El dibujo NO se modifica (bloques, cotas, MTEXT... se descomponen en
;;;   copias temporales).
;;;
;;; Puede cargarse junto a ExportarSVG.lsp: usa nombres, opciones y capa propios.
;;; ==========================================================================

(vl-load-com)

;;; --- Parametros ----------------------------------------------------------
(setq *EIM:PPP*       96.0)    ; px por pulgada con que Office lee el SVG
(setq *EIM:LW_MIN*    0.10)    ; grosor minimo de linea (mm)
(setq *EIM:LW_UNIF*   0.18)    ; grosor de linea en modo "Uniforme" (mm)
(setq *EIM:LUM_LIM*   0.60)    ; Contraste: trazos/textos con luminancia > esto...
(setq *EIM:LUM_OBJ*   0.40)    ;   ...se oscurecen hasta esta luminancia (0-1)
(setq *EIM:LUMR_LIM*  0.85)    ; Contraste: rellenos con luminancia > esto...
(setq *EIM:LUMR_OBJ*  0.70)    ;   ...se oscurecen hasta esta (rellenos suaves)
(setq *EIM:FUENTE*    "Arial") ; fuente para estilos SHX (romans, simplex...)
(setq *EIM:FUENTE_K*  1.40)    ; tamano de letra SVG = altura del texto x K
(setq *EIM:PASO*      1.0)     ; precision de curvas (px entre puntos)
(setq *EIM:DEC*       2)       ; decimales de las coordenadas (px)
(setq *EIM:PROF_MAX*  15)      ; profundidad maxima de bloques anidados
(setq *EIM:CAPA_MARCO* "EXPIMG-MARCO") ; capa del marco de recorte (no se imprime)

;;; ==========================================================================
;;; Utilidades generales
;;; ==========================================================================

;;; Numero -> texto corto (sin ceros sobrantes)
(defun eim:num (v / s)
  (setq s (rtos v 2 *EIM:DEC*))
  (if (vl-string-search "." s)
    (setq s (vl-string-right-trim "." (vl-string-right-trim "0" s))))
  (if (member s '("" "-" "-0")) (setq s "0"))
  s
)

;;; Coordenadas: WCS -> pantalla (DCS) -> px del SVG (Y hacia abajo).
;;; *EIM:X0* / *EIM:Y1* = esquina superior izquierda del marco en DCS,
;;; *EIM:K* = px por unidad de dibujo (zoom actual).
(defun eim:dcs (p) (trans (if (caddr p) p (list (car p) (cadr p) 0.0)) 0 2))
(defun eim:x (x) (* (- x *EIM:X0*) *EIM:K*))
(defun eim:y (y) (* (- *EIM:Y1* y) *EIM:K*))
(defun eim:p (p / d)
  (setq d (eim:dcs p))
  (strcat (eim:num (eim:x (car d))) "," (eim:num (eim:y (cadr d))))
)
;;; mm -> px
(defun eim:mm (v) (* v (/ *EIM:PPP* 25.4)))

;;; Une una lista larga de textos (por tramos, sin desbordar apply)
(defun eim:une (lst / r tmp n)
  (setq r "")
  (while lst
    (setq tmp nil n 0)
    (while (and lst (< n 200))
      (setq tmp (cons (car lst) tmp) lst (cdr lst) n (1+ n)))
    (setq r (strcat r (apply 'strcat (reverse tmp)))))
  r
)

;;; Punto OCS (2D) de la entidad e -> WCS
(defun eim:ocs (p e elev)
  (if (and p (numberp (car p)) (numberp (cadr p)))
    (trans (list (car p) (cadr p) elev) e 0))
)

;;; T si la extrusion de la entidad apunta a -Z (objeto "espejado")
(defun eim:flip (ed / n)
  (setq n (cdr (assoc 210 ed)))
  (and n (< (caddr n) 0.0))
)

;;; T si la entidad esta en un plano paralelo a XY
(defun eim:plano-p (ed / n)
  (setq n (cdr (assoc 210 ed)))
  (or (null n) (and (< (abs (car n)) 1e-9) (< (abs (cadr n)) 1e-9)))
)

;;; Cuenta objetos omitidos por tipo
(defun eim:omite (tipo / a)
  (if (setq a (assoc tipo *EIM:OMIT*))
    (setq *EIM:OMIT* (subst (cons tipo (1+ (cdr a))) a *EIM:OMIT*))
    (setq *EIM:OMIT* (cons (cons tipo 1) *EIM:OMIT*)))
)

;;; Salida: una sola lista en el orden en que se procesan los objetos, que es
;;; el orden de visualizacion de AutoCAD (DRAWORDER). Asi un sombreado traido
;;; al frente queda encima en el SVG.
(defun eim:add-rel (s) (setq *EIM:L_TR* (cons s *EIM:L_TR*)))
(defun eim:add-tr  (s) (setq *EIM:L_TR* (cons s *EIM:L_TR*)))
(defun eim:add-tx  (s) (setq *EIM:L_TR* (cons s *EIM:L_TR*)))

;;; ==========================================================================
;;; Colores
;;; ==========================================================================

(defun eim:hsv (h s v / i f p q tt)
  (setq h (/ h 60.0) i (fix h) f (- h i) i (rem i 6)
        p (* v (- 1 s)) q (* v (- 1 (* s f))) tt (* v (- 1 (* s (- 1 f)))))
  (mapcar 'fix
    (cond ((= i 0) (list v tt p)) ((= i 1) (list q v p)) ((= i 2) (list p v tt))
          ((= i 3) (list p q v))  ((= i 4) (list tt p v)) (T (list v p q))))
)

;;; Color indice AutoCAD (ACI) -> (R G B). El 7 se toma como negro (papel).
(defun eim:aci->rgb (c / k)
  (cond
    ((= c 1) '(255 0 0))   ((= c 2) '(255 255 0)) ((= c 3) '(0 255 0))
    ((= c 4) '(0 255 255)) ((= c 5) '(0 0 255))   ((= c 6) '(255 0 255))
    ((= c 8) '(128 128 128)) ((= c 9) '(192 192 192))
    ((and (>= c 10) (<= c 249))
     (setq k (- c 10))
     (eim:hsv (* (/ k 10) 15.0)
              (if (= 0 (rem (rem k 10) 2)) 1.0 0.5)
              (nth (/ (rem k 10) 2) '(255.0 204.0 153.0 127.0 76.0))))
    ((and (>= c 250) (<= c 255))
     (setq k (nth (- c 250) '(51 91 132 173 214 255))) (list k k k))
    (T '(0 0 0)))
)

;;; Color verdadero (codigo 420) -> (R G B)
(defun eim:tc->rgb (c)
  (list (logand (lsh c -16) 255) (logand (lsh c -8) 255) (logand c 255))
)

(defun eim:hex2 (n / d)
  (setq d "0123456789abcdef" n (max 0 (min 255 (fix n))))
  (strcat (substr d (1+ (/ n 16)) 1) (substr d (1+ (rem n 16)) 1))
)
(defun eim:hex (rgb) (strcat "#" (eim:hex2 (car rgb)) (eim:hex2 (cadr rgb)) (eim:hex2 (caddr rgb))))

;;; Aplica el modo de color. relleno = T para rellenos de sombreado.
(defun eim:ajusta (rgb relleno / r g b l lim obj f)
  (setq r (car rgb) g (cadr rgb) b (caddr rgb)
        l (/ (+ (* 0.2126 r) (* 0.7152 g) (* 0.0722 b)) 255.0))
  (cond
    ((= *EIM:MODO* "Original") rgb)
    ((= *EIM:MODO* "Negro")
     (if relleno
       (progn (setq l (fix (+ 0.5 (* l 255.0)))) (list l l l))
       '(0 0 0)))
    (T                                            ; Contraste
     (setq lim (if relleno *EIM:LUMR_LIM* *EIM:LUM_LIM*)
           obj (if relleno *EIM:LUMR_OBJ* *EIM:LUM_OBJ*))
     (cond
       ((<= l lim) rgb)
       ;; blanco / casi blanco en lineas y textos -> negro
       ((and (not relleno) (> l 0.95) (< (- (max r g b) (min r g b)) 20)) '(0 0 0))
       (T (setq f (/ obj l))
          (mapcar '(lambda (c) (fix (+ 0.5 (* c f)))) rgb)))))
)

;;; ==========================================================================
;;; Propiedades: capa, color, tipo de linea, grosor, transparencia
;;; ==========================================================================

(defun eim:lwdef () (/ (getvar "LWDEFAULT") 100.0))

;;; Datos de capa (cacheados): (rgb tipolinea grosor opacidad visible)
(defun eim:capa (nom / r en ed c tc lw x tr)
  (cond
    ((cdr (assoc (strcase nom) *EIM:CAPAS*)))
    (T
     (if (setq en (tblobjname "LAYER" nom))
       (progn
         (setq ed (entget en '("AcCmTransparency"))
               c  (cond ((cdr (assoc 62 ed))) (7))
               tc (cdr (assoc 420 ed))
               lw (cdr (assoc 370 ed))
               x  (cdr (assoc "AcCmTransparency" (cdr (assoc -3 ed))))
               tr (cdr (assoc 1071 x)))
         (setq r (list (if tc (eim:tc->rgb tc) (eim:aci->rgb (abs c)))
                       (cond ((cdr (assoc 6 ed))) ("CONTINUOUS"))
                       (if (or (null lw) (< lw 0)) (eim:lwdef) (/ lw 100.0))
                       (if (and (numberp tr) (/= 0 (logand tr 33554432)))
                         (max 0.05 (/ (logand tr 255) 255.0)) 1.0)
                       (and (> c 0) (= 0 (logand (cdr (assoc 70 ed)) 1))))))
       (setq r (list '(0 0 0) "CONTINUOUS" (eim:lwdef) 1.0 T)))
     (setq *EIM:CAPAS* (cons (cons (strcase nom) r) *EIM:CAPAS*))
     r))
)

;;; Propiedades efectivas de una entidad:
;;; (capa rgb tipolinea grosor_mm opacidad escala_tipolinea)
;;; ctx = propiedades del bloque padre (nil en el nivel superior)
(defun eim:props (ed ctx capa efl / c62 c420 rgb lt lw v op)
  (setq c62 (cdr (assoc 62 ed)) c420 (cdr (assoc 420 ed)))
  (setq rgb (cond (c420 (eim:tc->rgb c420))
                  ((or (null c62) (= c62 256)) (car capa))
                  ((= c62 0) (if ctx (nth 1 ctx) '(0 0 0)))
                  (T (eim:aci->rgb (abs c62)))))
  (setq lt (cdr (assoc 6 ed)))
  (setq lt (cond ((or (null lt) (= (strcase lt) "BYLAYER")) (cadr capa))
                 ((= (strcase lt) "BYBLOCK") (if ctx (nth 2 ctx) "CONTINUOUS"))
                 (T lt)))
  (setq v (cond ((cdr (assoc 370 ed))) (-1)))
  (setq lw (cond ((= v -1) (nth 2 capa))
                 ((= v -2) (if ctx (nth 3 ctx) (eim:lwdef)))
                 ((= v -3) (eim:lwdef))
                 (T (/ v 100.0))))
  (setq v (cdr (assoc 440 ed)))
  (setq op (cond ((and v (/= 0 (logand v 33554432)))          ; valor explicito
                  (max 0.05 (/ (logand v 255) 255.0)))
                 ((and v (/= 0 (logand v 16777216)))          ; ByBlock
                  (if ctx (nth 4 ctx) 1.0))
                 (T (nth 3 capa))))                           ; ByLayer
  (list efl rgb lt lw op (cond ((cdr (assoc 48 ed))) (1.0)))
)

;;; Patron de tipo de linea (lista de longitudes, cacheado)
(defun eim:ltpat (lt / a ed)
  (if (setq a (assoc (strcase lt) *EIM:LTS*))
    (cdr a)
    (progn
      (setq ed (tblsearch "LTYPE" lt)
            a  (mapcar 'cdr (vl-remove-if-not '(lambda (x) (= (car x) 49)) ed)))
      (setq *EIM:LTS* (cons (cons (strcase lt) a) *EIM:LTS*))
      a))
)

;;; stroke-dasharray en mm (nil = continua)
(defun eim:dash (lt ltsc lw / pat f tot lst)
  (if (or (null lt) (wcmatch (strcase lt) "CONTINUOUS,BYLAYER,BYBLOCK"))
    nil
    (progn
      (setq pat (eim:ltpat lt))
      (if (and pat (< (car pat) 0.0) (vl-some '(lambda (v) (>= v 0.0)) pat))
        (setq pat (append (cdr pat) (list (car pat)))))     ; empezar en trazo
      (setq f (* (getvar "LTSCALE") ltsc *EIM:K*) tot 0.0)
      (foreach v pat
        (setq v (* v f) tot (+ tot (abs v)))
        ;; compensa los extremos redondeados de cada trazo
        (setq lst (cons (eim:num (cond ((> v 0.0) (max 0.01 (- v lw)))
                                       ((< v 0.0) (+ (- v) lw))
                                       (T 0.01)))
                        lst)))
      (if (and lst (> tot (* 4.0 lw)))
        (eim:une (cdr (apply 'append (mapcar '(lambda (s) (list " " s)) (reverse lst)))))
        nil)))
)

(defun eim:at-opac (props / o)
  (if (< (nth 4 props) 0.995)
    (progn
      (setq o (rtos (nth 4 props) 2 3))
      (strcat " fill-opacity=\"" o "\" stroke-opacity=\"" o "\""))
    "")
)

;;; Atributos SVG de trazo. ancho = ancho de polilinea en mm (o nil)
(defun eim:at-trazo (props ancho / lw s dash)
  (setq lw (eim:mm (if (= *EIM:GROSOR* "Uniforme") *EIM:LW_UNIF* (max *EIM:LW_MIN* (nth 3 props)))))
  (if (and ancho (> ancho lw)) (setq lw ancho))
  (setq s (strcat " stroke=\"" (eim:hex (eim:ajusta (nth 1 props) nil))
                  "\" stroke-width=\"" (eim:num lw) "\""))
  (if (setq dash (eim:dash (nth 2 props) (nth 5 props) lw))
    (setq s (strcat s " stroke-dasharray=\"" dash "\"")))
  (strcat s (eim:at-opac props))
)

(defun eim:trazo (d props ancho)
  (if (and d (/= d ""))
    (eim:add-tr (strcat "<path d=\"" d "\"" (eim:at-trazo props ancho) "/>")))
)

;;; ==========================================================================
;;; Construccion de trayectorias
;;; ==========================================================================

;;; Polilinea de puntos WCS -> "M..L..[Z]"
(defun eim:d-pts (pts cerr / l)
  (setq l (list (strcat "M" (eim:p (car pts)))))
  (foreach p (cdr pts) (setq l (cons (strcat "L" (eim:p p)) l)))
  (if cerr (setq l (cons "Z" l)))
  (eim:une (reverse l))
)

;;; Polilinea con curvaturas (bulge) -> trayectoria con arcos SVG reales
(defun eim:seg-bulge (p q b flip / ch r)
  (setq ch (distance (list (car p) (cadr p)) (list (car q) (cadr q))))
  (if (or (< (abs b) 1e-9) (< ch 1e-9))
    (strcat "L" (eim:p q))
    (progn
      (setq r (eim:num (/ (* ch (+ 1.0 (* b b)) *EIM:K*) (* 4.0 (abs b)))))
      (strcat "A" r "," r " 0 " (if (> (abs b) 1.0) "1" "0") ","
              (if (eq (> b 0.0) (not flip)) "0" "1") " " (eim:p q))))
)

(defun eim:d-bulge (pts bul cerr flip / l ps bs)
  (setq l (list (strcat "M" (eim:p (car pts)))) ps pts bs bul)
  (while (cdr ps)
    (setq l  (cons (eim:seg-bulge (car ps) (cadr ps) (car bs) flip) l)
          ps (cdr ps) bs (cdr bs)))
  (if cerr
    (setq l (cons "Z" (cons (eim:seg-bulge (car ps) (car pts) (car bs) flip) l))))
  (eim:une (reverse l))
)

;;; Cualquier curva: muestreo por distancia (ELLIPSE, SPLINE, curvas 3D...)
(defun eim:curva (e props / ini fin lon n i l p)
  (setq fin (vlax-curve-getEndParam e)
        lon (vlax-curve-getDistAtParam e fin))
  (if (and lon (> lon 0.0))
    (progn
      (setq n (max 12 (min 1500 (fix (/ (* lon *EIM:K*) *EIM:PASO*)))) i 0)
      (while (<= i n)
        (setq p (if (= i n) (vlax-curve-getEndPoint e)
                    (vlax-curve-getPointAtDist e (* lon (/ i (float n))))))
        (if p (setq l (cons (strcat (if l "L" "M") (eim:p p)) l)))
        (setq i (1+ i)))
      (if (vlax-curve-isClosed e) (setq l (cons "Z" l)))
      (if l (eim:trazo (eim:une (reverse l)) props nil))))
)

;;; ==========================================================================
;;; Entidades simples
;;; ==========================================================================

(defun eim:linea (ed props)
  (eim:trazo (strcat "M" (eim:p (cdr (assoc 10 ed))) "L" (eim:p (cdr (assoc 11 ed)))) props nil)
)

(defun eim:circulo (e ed props / c)
  (setq c (eim:dcs (trans (cdr (assoc 10 ed)) e 0)))
  (eim:add-tr (strcat "<circle cx=\"" (eim:num (eim:x (car c)))
                      "\" cy=\"" (eim:num (eim:y (cadr c)))
                      "\" r=\"" (eim:num (* (cdr (assoc 40 ed)) *EIM:K*)) "\""
                      (eim:at-trazo props nil) "/>"))
)

(defun eim:arco (e ed props / r ang)
  (setq r   (eim:num (* (cdr (assoc 40 ed)) *EIM:K*))
        ang (- (cdr (assoc 51 ed)) (cdr (assoc 50 ed))))
  (while (<= ang 0.0) (setq ang (+ ang (* 2.0 pi))))
  (eim:trazo (strcat "M" (eim:p (vlax-curve-getStartPoint e))
                     "A" r "," r " 0 " (if (> ang pi) "1" "0") "," (if (eim:flip ed) "1" "0")
                     " " (eim:p (vlax-curve-getEndPoint e)))
             props nil)
)

(defun eim:lwpoly (e ed props / elev pts bul w anchos)
  (setq elev (cond ((cdr (assoc 38 ed))) (0.0)))
  (foreach x ed
    (cond
      ((= (car x) 10)
       (setq pts (cons (eim:ocs (cdr x) e elev) pts) bul (cons 0.0 bul)))
      ((= (car x) 42) (setq bul (cons (cdr x) (cdr bul))))
      ((member (car x) '(40 41)) (setq anchos (cons (cdr x) anchos)))))
  ;; ancho: constante (43) o uniforme en todos los vertices
  (setq w (cond ((cdr (assoc 43 ed))) (0.0)))
  (if (and (<= w 0.0) anchos (vl-every '(lambda (a) (equal a (car anchos) 1e-9)) anchos))
    (setq w (car anchos)))
  (if pts
    (eim:trazo (eim:d-bulge (reverse pts) (reverse bul) (= 1 (logand 1 (cdr (assoc 70 ed)))) (eim:flip ed))
               props (if (> w 0.0) (* w *EIM:K*))))
)

(defun eim:poly (e ed props / f v vd pts bul es3d)
  (setq f (cdr (assoc 70 ed)) es3d (/= 0 (logand f 8)))
  (cond
    ((/= 0 (logand f 80))                       ; mallas: descomponer
     (if (null (eim:hijos e props)) (eim:omite "POLYLINE (malla)")))
    ((/= 0 (logand f 6)) (eim:curva e props))   ; polilinea suavizada
    (T
     (setq v (entnext e))
     (while (and v (= "VERTEX" (cdr (assoc 0 (setq vd (entget v))))))
       (if (= 0 (logand (cdr (assoc 70 vd)) 16))
         (setq pts (cons (if es3d (cdr (assoc 10 vd)) (trans (cdr (assoc 10 vd)) e 0)) pts)
               bul (cons (if es3d 0.0 (cond ((cdr (assoc 42 vd))) (0.0))) bul)))
       (setq v (entnext v)))
     (if pts
       (eim:trazo (eim:d-bulge (reverse pts) (reverse bul) (= 1 (logand f 1))
                               (and (not es3d) (eim:flip ed)))
                  props nil))))
)

;;; SOLID / TRACE (puntas de flecha de cotas, rellenos antiguos)
(defun eim:solido (e ed props / pts)
  (setq pts (mapcar '(lambda (c) (trans (cdr (assoc c ed)) e 0)) '(10 11 13 12)))
  (eim:add-tr (strcat "<path d=\"" (eim:d-pts pts T) "\" fill=\""
                      (eim:hex (eim:ajusta (nth 1 props) nil)) "\"" (eim:at-opac props) "/>"))
)

(defun eim:cara3d (ed props)
  (eim:trazo (eim:d-pts (mapcar '(lambda (c) (cdr (assoc c ed))) '(10 11 12 13)) T) props nil)
)

;;; ==========================================================================
;;; Textos
;;; ==========================================================================

;;; Texto AutoCAD -> texto XML (solo ASCII, el resto como &#NNN;)
(defun eim:xml (s / i n c a l t3)
  (setq i 1 n (strlen s))
  (while (<= i n)
    (setq c (substr s i 1) t3 (strcase (substr s i 3)))
    (cond
      ((= t3 "%%D") (setq l (cons "&#176;" l) i (+ i 3)))
      ((= t3 "%%C") (setq l (cons "&#216;" l) i (+ i 3)))
      ((= t3 "%%P") (setq l (cons "&#177;" l) i (+ i 3)))
      ((= t3 "%%%") (setq l (cons "%" l) i (+ i 3)))
      ((member t3 '("%%U" "%%O" "%%K")) (setq i (+ i 3)))
      ((and (= (substr s i 2) "%%") (wcmatch (substr s (+ i 2) 3) "###"))
       (setq l (cons (strcat "&#" (itoa (atoi (substr s (+ i 2) 3))) ";") l) i (+ i 5)))
      ((and (= c "\\") (= (strcase (substr s (1+ i) 2)) "U+"))
       (setq l (cons (strcat "&#x" (substr s (+ i 3) 4) ";") l) i (+ i 7)))
      ((and (= c "\\") (= (strcase (substr s (1+ i) 1)) "P"))
       (setq l (cons " " l) i (+ i 2)))
      (T
       (setq a (ascii c))
       (setq l (cons (cond ((= c "&") "&amp;") ((= c "<") "&lt;") ((= c ">") "&gt;")
                           ((= c "\"") "&quot;")
                           ((< a 32) "")
                           ((> a 126) (strcat "&#" (itoa a) ";"))
                           (T c))
                     l)
             i (1+ i)))))
  (eim:une (reverse l))
)

;;; Fuente de un estilo de texto: (familia negrita cursiva), cacheada
(defun eim:fuente (est / r o tf b it cs pf ed f)
  (cond
    ((cdr (assoc (strcase est) *EIM:FUENTES*)))
    (T
     (setq tf "" b :vlax-false it :vlax-false)
     (setq o (vl-catch-all-apply 'vla-item (list (vla-get-textstyles *EIM:DOC*) est)))
     (if (not (vl-catch-all-error-p o))
       (vl-catch-all-apply '(lambda () (vla-getfont o 'tf 'b 'it 'cs 'pf))))
     (if (or (/= (type tf) 'STR) (= tf ""))
       (setq ed (tblsearch "STYLE" est)
             f  (cdr (assoc 3 ed))
             tf (if (and f (wcmatch (strcase f) "*.TTF,*.OTF")) (vl-filename-base f) *EIM:FUENTE*)))
     (setq r (list tf (eq b :vlax-true) (eq it :vlax-true)))
     (setq *EIM:FUENTES* (cons (cons (strcase est) r) *EIM:FUENTES*))
     r))
)

;;; TEXT / ATTRIB
(defun eim:texto (e ed tipo props / s h wf rot obl gen hj p10 p11 dir pr pa anc fnt tr extra)
  (setq s (cdr (assoc 1 ed)))
  (if (and s (/= s "")
           (not (and (= tipo "ATTRIB") (= 1 (logand 1 (cond ((cdr (assoc 70 ed))) (0)))))))
    (progn
      (setq h   (cdr (assoc 40 ed))
            wf  (cond ((cdr (assoc 41 ed))) (1.0))
            rot (cond ((cdr (assoc 50 ed))) (0.0))
            obl (cond ((cdr (assoc 51 ed))) (0.0))
            gen (cond ((cdr (assoc 71 ed))) (0))
            hj  (cond ((cdr (assoc 72 ed))) (0))
            p10 (trans (cdr (assoc 10 ed)) e 0)
            p11 (if (assoc 11 ed) (trans (cdr (assoc 11 ed)) e 0) p10)
            dir (list (cos rot) (sin rot))
            anc "start" pa p10 extra "")
      ;; La linea base sale del punto 10 (AutoCAD ya lo calcula); el anclaje
      ;; horizontal del punto de justificacion (centro / derecha).
      (cond
        ((member hj '(1 2 4))
         (setq pr  (+ (* (- (car p11) (car p10)) (car dir)) (* (- (cadr p11) (cadr p10)) (cadr dir)))
               pa  (list (+ (car p10) (* pr (car dir))) (+ (cadr p10) (* pr (cadr dir))))
               anc (if (= hj 2) "end" "middle")))
        ((member hj '(3 5))                         ; Alineado / Ajustado
         (setq extra (strcat " textLength=\"" (eim:num (* (distance p10 p11) *EIM:K*))
                             "\" lengthAdjust=\"spacingAndGlyphs\""))))
      (setq fnt (eim:fuente (cond ((cdr (assoc 7 ed))) ("Standard"))))
      (setq tr (strcat "translate(" (eim:p pa) ")"))
      ;; giro en pantalla (incluye el giro de la vista / SCP)
      (setq rot (angle '(0.0 0.0) (trans (list (car dir) (cadr dir) 0.0) 0 2 T)))
      (if (and (> rot 1e-9) (< rot (- (* 2.0 pi) 1e-9)))
        (setq tr (strcat tr " rotate(" (eim:num (- (* 180.0 (/ rot pi)))) ")")))
      (if (> (abs obl) 1e-9)
        (setq tr (strcat tr " skewX(" (eim:num (- (* 180.0 (/ obl pi)))) ")")))
      (if (or (not (equal wf 1.0 1e-6)) (/= 0 (logand gen 6)))
        (setq tr (strcat tr " scale(" (eim:num (* wf (if (/= 0 (logand gen 2)) -1.0 1.0)))
                         "," (if (/= 0 (logand gen 4)) "-1" "1") ")")))
      (eim:add-tx
        (strcat "<text transform=\"" tr "\" font-family=\"" (eim:xml (car fnt))
                "\" font-size=\"" (eim:num (* h *EIM:K* *EIM:FUENTE_K*))
                "\" fill=\"" (eim:hex (eim:ajusta (nth 1 props) nil)) "\""
                (if (/= anc "start") (strcat " text-anchor=\"" anc "\"") "")
                (if (cadr fnt) " font-weight=\"bold\"" "")
                (if (caddr fnt) " font-style=\"italic\"" "")
                extra (eim:at-opac props) ">" (eim:xml s) "</text>"))))
)

;;; ==========================================================================
;;; Sombreados (HATCH)
;;; ==========================================================================

;;; Lector secuencial de la lista DXF del sombreado
(defun eim:toma (cod / r)
  (while (and *EIM:CUR* (/= (caar *EIM:CUR*) cod)) (setq *EIM:CUR* (cdr *EIM:CUR*)))
  (setq r (cdar *EIM:CUR*) *EIM:CUR* (cdr *EIM:CUR*))
  r
)
(defun eim:mira () (caar *EIM:CUR*))
;;; Toma el codigo solo si es el siguiente (codigos opcionales)
(defun eim:opc (cod def) (if (= (eim:mira) cod) (eim:toma cod) def))

;;; Angulos (rad) de un arco de borde; los bordes horarios guardan 2pi-angulo.
;;; entget ya devuelve 50/51 en radianes (en el archivo DXF van en grados).
(defun eim:angs (s en ccw rmm / a1 a2 n i l)
  (if (= ccw 0) (setq a1 (- s) a2 (- en)) (setq a1 s a2 en))
  (if (= ccw 0)
    (while (>= a2 a1) (setq a2 (- a2 (* 2.0 pi))))
    (while (<= a2 a1) (setq a2 (+ a2 (* 2.0 pi)))))
  (setq n  (max 6 (min 720 (fix (/ (* (abs (- a2 a1)) rmm) *EIM:PASO*)))) i 0)
  (repeat (1+ n)
    (setq l (cons (+ a1 (* (- a2 a1) (/ i (float n)))) l) i (1+ i)))
  (reverse l)
)

(defun eim:setnth (i lst v / j)
  (setq j -1)
  (mapcar '(lambda (x) (setq j (1+ j)) (if (= j i) v x)) lst)
)

;;; Punto de B-spline (de Boor). cp = puntos homogeneos (x*w y*w w)
(defun eim:deboor (deg kn cp u / k n j r d a i0 den p)
  (setq n (length cp) k deg)
  (while (and (< k (1- n)) (<= (nth (1+ k) kn) u)) (setq k (1+ k)))
  (setq j 0)
  (repeat (1+ deg) (setq d (cons (nth (+ j (- k deg)) cp) d) j (1+ j)))
  (setq d (reverse d) r 1)
  (repeat deg
    (setq j deg)
    (while (>= j r)
      (setq i0  (+ j (- k deg))
            den (- (nth (+ i0 (- deg r) 1) kn) (nth i0 kn))
            a   (if (> (abs den) 1e-12) (/ (- u (nth i0 kn)) den) 0.0))
      (setq d (eim:setnth j d (mapcar '(lambda (p0 p1) (+ (* (- 1.0 a) p0) (* a p1)))
                                      (nth (1- j) d) (nth j d))))
      (setq j (1- j)))
    (setq r (1+ r)))
  (setq p (nth deg d))
  (if (> (abs (caddr p)) 1e-12) (list (/ (car p) (caddr p)) (/ (cadr p) (caddr p))))
)

;;; Lee un borde (72 = tipo) y devuelve sus puntos WCS
(defun eim:borde (tipo e elev / c r m ratio mn s en ccw deg nk nc kn cp p w u0 u1 ns i l)
  (cond
    ((= tipo 1)                                     ; linea
     (list (eim:ocs (eim:toma 10) e elev) (eim:ocs (eim:toma 11) e elev)))
    ((= tipo 2)                                     ; arco
     (setq c (eim:toma 10) r (eim:toma 40) s (eim:toma 50) en (eim:toma 51) ccw (eim:opc 73 1))
     (mapcar '(lambda (a) (eim:ocs (list (+ (car c) (* r (cos a))) (+ (cadr c) (* r (sin a)))) e elev))
             (eim:angs s en ccw (* r *EIM:K*))))
    ((= tipo 3)                                     ; arco eliptico
     (setq c (eim:toma 10) m (eim:toma 11) ratio (eim:toma 40)
           s (eim:toma 50) en (eim:toma 51) ccw (eim:opc 73 1)
           mn (list (* ratio (- (cadr m))) (* ratio (car m))))
     (mapcar '(lambda (a)
                (eim:ocs (list (+ (car c) (* (car m) (cos a)) (* (car mn) (sin a)))
                               (+ (cadr c) (* (cadr m) (cos a)) (* (cadr mn) (sin a))))
                         e elev))
             (eim:angs s en ccw (* (distance '(0 0) (list (car m) (cadr m))) *EIM:K*))))
    ((= tipo 4)                                     ; spline
     (setq deg (cond ((eim:toma 94)) (3))) (eim:opc 73 0) (eim:opc 74 0)
     (setq nk (cond ((eim:toma 95)) (0)) nc (cond ((eim:toma 96)) (0)))
     (repeat nk (setq kn (cons (eim:toma 40) kn)))
     (repeat nc
       (setq p (eim:toma 10) w (eim:opc 42 1.0))
       (setq cp (cons (list (* (car p) w) (* (cadr p) w) w) cp)))
     (setq kn (reverse kn) cp (reverse cp))
     (if (and (> deg 0) (>= (length kn) (+ nc deg 1)))
       (progn
         (setq u0 (nth deg kn) u1 (nth nc kn) ns (max 16 (min 600 (* nc 12))) i 0)
         (repeat (1+ ns)
           (setq l (cons (eim:ocs (eim:deboor deg kn cp (+ u0 (* (- u1 u0) (/ i (float ns))))) e elev) l)
                 i (1+ i)))
         (reverse l))
       (mapcar '(lambda (q) (eim:ocs (list (/ (car q) (caddr q)) (/ (cadr q) (caddr q))) e elev)) cp)))
    (T nil))
)

;;; Contornos del sombreado -> trayectoria SVG (con islas)
(defun eim:hatch-d (e ed / elev nl flag nv ne pts bul out p)
  (setq elev (cond ((caddr (cdr (assoc 10 ed)))) (0.0))
        nl   (cond ((cdr (assoc 91 ed))) (0))
        *EIM:CUR* (cdr (member (assoc 91 ed) ed)))
  (repeat nl
    (setq flag (cond ((eim:toma 92)) (0)) pts nil bul nil)
    (if (/= 0 (logand flag 2))
      (progn                                         ; contorno tipo polilinea
        (eim:opc 72 0) (eim:opc 73 1)
        (setq nv (cond ((eim:toma 93)) (0)))
        (repeat nv
          (if (setq p (eim:ocs (eim:toma 10) e elev))
            (setq pts (cons p pts)
                  bul (cons (eim:opc 42 0.0) bul)))))  ; bulge solo si viene
      (progn                                         ; contorno por bordes
        (setq ne (cond ((eim:toma 93)) (0)))
        (repeat ne
          (setq pts (append (reverse (vl-remove nil (eim:borde (eim:toma 72) e elev))) pts)))
        (setq bul nil)))
    (if (> (length pts) 1)
      (setq out (cons (if bul
                        (eim:d-bulge (reverse pts) (reverse bul) T (eim:flip ed))
                        (eim:d-pts (reverse pts) T))
                      out))))
  (eim:une (reverse out))
)

(defun eim:hatch-relleno (e ed props / d rgb)
  (setq d (eim:hatch-d e ed))
  (if (/= d "")
    (progn
      (setq rgb (if (and (= 1 (cdr (assoc 450 ed))) (assoc 421 ed))
                  (eim:tc->rgb (cdr (assoc 421 ed)))
                  (nth 1 props)))
      (eim:add-rel (strcat "<path d=\"" d "\" fill=\"" (eim:hex (eim:ajusta rgb T))
                           "\" fill-rule=\"evenodd\"" (eim:at-opac props) "/>"))
      T))
)

(defun eim:hatch (e ed props)
  (cond
    ((or (= 1 (cdr (assoc 70 ed))) (= 1 (cdr (assoc 450 ed))))
     (eim:hatch-relleno e ed props))                 ; solido o degradado
    ((eim:hijos e props))                            ; patron: en lineas
    ;; patron que no genera lineas (area pequena): AutoCAD lo muestra solido
    ((eim:hatch-relleno e ed props))
    (T (eim:omite "HATCH")))
)

;;; ==========================================================================
;;; Descomposicion temporal (bloques, cotas, MTEXT, Civil 3D...)
;;; ==========================================================================

;;; Devuelve la lista de entidades temporales que resultan de descomponer e.
;;; El original no se toca: Explode de ActiveX crea copias; si no se puede,
;;; se copia el objeto y se descompone la copia con el comando EXPLODE.
(defun eim:explota (e / obj res marca copia ce n ed lst)
  (setq obj (vlax-ename->vla-object e)
        res (vl-catch-all-apply 'vlax-invoke (list obj 'Explode)))
  (if (and res (not (vl-catch-all-error-p res)) (listp res))
    (mapcar 'vlax-vla-object->ename res)
    (progn
      (setq marca (entlast)
            copia (vl-catch-all-apply 'vla-copy (list obj)))
      (if (not (vl-catch-all-error-p copia))
        (progn
          (setq ce (vlax-vla-object->ename copia))
          (vl-catch-all-apply 'vl-cmdf (list "_.EXPLODE" ce))
          (setq n 0)
          (while (and (> (getvar "CMDACTIVE") 0) (< n 5)) (command "") (setq n (1+ n)))
          (if (> (getvar "CMDACTIVE") 0) (command))          ; cancelar si sigue activo
          (if (entget ce)
            (progn (eim:borra ce) nil)                ; no se pudo descomponer
            (progn
              (setq n (if marca (entnext marca) (entnext)))
              (while n
                (setq ed (entget n))
                (if (and ed (not (eq n ce))
                         (not (member (cdr (assoc 0 ed)) '("VERTEX" "SEQEND" "ATTRIB"))))
                  (setq lst (cons n lst)))
                (setq n (entnext n)))
              (reverse lst)))))))
)

(defun eim:borra (e)
  (vl-catch-all-apply 'vla-delete (list (vlax-ename->vla-object e)))
)

;;; Procesa el contenido descompuesto de e (props = propiedades de e)
(defun eim:hijos (e props / lst)
  (if (< *EIM:PROF* *EIM:PROF_MAX*)
    (progn
      (setq *EIM:PROF* (1+ *EIM:PROF*)
            lst (eim:explota e))
      (foreach x lst
        (eim:procesa x props)
        (eim:borra x))
      (setq *EIM:PROF* (1- *EIM:PROF*))
      (if lst T nil)))
)

;;; Procesa una entidad capturando cualquier error (se anota y se sigue)
(defun eim:procesa (e ctx / r tipo)
  (setq r (vl-catch-all-apply 'eim:ent (list e ctx)))
  (if (vl-catch-all-error-p r)
    (progn
      (setq tipo (cond ((cdr (assoc 0 (entget e)))) ("?"))
            *EIM:ERR* (1+ *EIM:ERR*))
      (if (< (length *EIM:ERRS*) 8)
        (setq *EIM:ERRS* (cons (strcat tipo ": " (vl-catch-all-error-message r)) *EIM:ERRS*)))))
)

;;; Atributos visibles de un bloque
(defun eim:atributos (e props / n ed)
  (setq n (entnext e))
  (while (and n (= "ATTRIB" (cdr (assoc 0 (setq ed (entget n))))))
    (eim:procesa n props)
    (setq n (entnext n)))
)

;;; ==========================================================================
;;; Despachador
;;; ==========================================================================

(defun eim:ent (e ctx / ed tipo lay efl capa props)
  (setq ed   (entget e)
        tipo (cdr (assoc 0 ed))
        lay  (cdr (assoc 8 ed))
        efl  (if (and ctx (= lay "0")) (car ctx) lay)   ; capa 0 en bloque = capa del bloque
        capa (eim:capa efl))
  (if (and (nth 4 capa) (/= 1 (cdr (assoc 60 ed)))
           (/= (strcase lay) *EIM:CAPA_MARCO*))             ; el marco no se exporta
    (progn
      (setq props (eim:props ed ctx capa efl))
      (cond
        ((= tipo "LINE") (eim:linea ed props))
        ((and (member tipo '("ARC" "CIRCLE" "LWPOLYLINE")) (not (eim:plano-p ed)))
         (eim:curva e props))                           ; inclinado en 3D
        ((= tipo "LWPOLYLINE") (eim:lwpoly e ed props))
        ((= tipo "CIRCLE") (eim:circulo e ed props))
        ((= tipo "ARC") (eim:arco e ed props))
        ((member tipo '("ELLIPSE" "SPLINE")) (eim:curva e props))
        ((= tipo "POLYLINE") (eim:poly e ed props))
        ((member tipo '("TEXT" "ATTRIB")) (eim:texto e ed tipo props))
        ((= tipo "HATCH") (eim:hatch e ed props))
        ((member tipo '("SOLID" "TRACE")) (eim:solido e ed props))
        ((= tipo "3DFACE") (eim:cara3d ed props))
        ((= tipo "INSERT")
         (if (= 1 (cdr (assoc 66 ed))) (eim:atributos e props))
         (if (null (eim:hijos e props)) (eim:omite "INSERT (xref/minsert)")))
        ((member tipo '("ATTDEF" "SEQEND" "VERTEX")) nil)
        ((member tipo '("POINT" "XLINE" "RAY" "IMAGE" "WIPEOUT" "OLE2FRAME" "VIEWPORT"
                        "3DSOLID" "BODY" "SURFACE" "PLANESURFACE" "MESH" "LIGHT"))
         (eim:omite tipo))
        (T                                              ; MTEXT, cotas, tablas, Civil 3D...
         (if (null (eim:hijos e props)) (eim:omite tipo))))))
)

;;; ==========================================================================
;;; Opciones guardadas entre sesiones
;;; ==========================================================================

(defun eim:opt (clave def / v)
  (if (and (setq v (getenv (strcat "EIM_" clave))) (/= v "")) v def)
)
(defun eim:guarda-opt ()
  (setenv "EIM_MODO" *EIM:MODO*)
  (setenv "EIM_FONDO" *EIM:FONDO*)
  (setenv "EIM_GROSOR" *EIM:GROSOR*)
  (setenv "EIM_EXCEL" *EIM:EXCEL*)
  (setenv "EIM_MACRO" *EIM:MACRO*)
  (setenv "EIM_FORMATO" *EIM:FORMATO*)
  (setenv "EIM_DPI" (itoa *EIM:DPI*))
  (setenv "EIM_CALIDAD" (itoa *EIM:CALIDAD*))
  (setenv "EIM_EMFTIPO" *EIM:EMFTIPO*)
  (setenv "EIM_EMFTEXTO" *EIM:EMFTEXTO*)
  (setenv "EIM_SEGUNDOPLANO" *EIM:SEGUNDO*)
  (setenv "EIM_MOTOR" *EIM:MOTOR*)
  (setenv "EIM_CARPETA" (if (= *EIM:CARPETA* "") " " *EIM:CARPETA*))
)

;;; ==========================================================================
;;; Marco de recorte (polilinea editable en la capa SVG-MARCO)
;;;   azul  (color 5) = VENTANA: solo objetos completamente dentro
;;;   verde (color 3) = CRUCE:   objetos dentro o que tocan el marco
;;; ==========================================================================

;;; Dibuja el marco elastico. Azul continuo = ventana, verde discontinuo = cruce.
;;; Devuelve T si es de cruce (de derecha a izquierda en pantalla).
(defun eim:dibuja-marco (p1 p2 / d1 d2 z cr c)
  (setq d1 (trans p1 1 2) d2 (trans p2 1 2) z (caddr d1)
        cr (< (car d2) (car d1))
        c  (mapcar '(lambda (q) (trans q 2 1))
                   (list (list (car d1) (cadr d1) z) (list (car d2) (cadr d1) z)
                         (list (car d2) (cadr d2) z) (list (car d1) (cadr d2) z))))
  (redraw)
  (mapcar '(lambda (a b) (grdraw a b (if cr 3 5) (if cr 1 0)))
          c (append (cdr c) (list (car c))))
  cr
)

;;; Pide la esquina opuesta mostrando el marco. nil si se cancela.
(defun eim:esquina2 (p1 / g p2 fin)
  (princ "\nEsquina opuesta: ")
  (while (not fin)
    (setq g (grread T 15 0))
    (cond
      ((= (car g) 5) (eim:dibuja-marco p1 (cadr g)))
      ((= (car g) 3) (setq p2 (cadr g) fin T))
      ((member (car g) '(11 12 25)) (setq fin T))                    ; boton derecho
      ((and (= (car g) 2) (member (cadr g) '(13 27 32))) (setq fin T))))
  (redraw)
  p2
)

;;; Nombre de espacio (codigo 410) donde se dibuja ahora
(defun eim:espacio ()
  (if (and (= (getvar "TILEMODE") 0) (= (getvar "CVPORT") 1)) (getvar "CTAB") "Model")
)

;;; Marcos existentes en el espacio actual (seleccion) o nil
(defun eim:marcos ()
  (ssget "_X" (list '(0 . "LWPOLYLINE") (cons 8 *EIM:CAPA_MARCO*) (cons 410 (eim:espacio))))
)

;;; Borra todos los marcos del espacio actual
(defun eim:borrar-marcos (/ ss i)
  (if (setq ss (eim:marcos))
    (progn (setq i 0)
           (repeat (sslength ss) (entdel (ssname ss i)) (setq i (1+ i)))))
)

;;; Ultimo marco creado (el mas reciente) o nil
(defun eim:marco (/ ss)
  (if (setq ss (eim:marcos)) (ssname ss (1- (sslength ss))))
)

(defun eim:capa-marco (/ l)
  (setq l (vl-catch-all-apply 'vla-add (list (vla-get-layers *EIM:DOC*) *EIM:CAPA_MARCO*)))
  (if (not (vl-catch-all-error-p l))
    (progn
      (vl-catch-all-apply 'vla-put-plottable (list l :vlax-false))
      (if (= (vla-get-color l) 7) (vla-put-color l 6))))
)

;;; Crea el marco rectangular (alineado con la pantalla) como LWPOLYLINE
(defun eim:crear-marco (p1 p2 cruce / d1 d2 z w)
  (eim:capa-marco)
  (setq d1 (trans p1 1 2) d2 (trans p2 1 2) z (caddr d1)
        w  (mapcar '(lambda (q) (trans q 2 0))
                   (list (list (car d1) (cadr d1) z) (list (car d2) (cadr d1) z)
                         (list (car d2) (cadr d2) z) (list (car d1) (cadr d2) z))))
  (entmakex
    (append
      (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 *EIM:CAPA_MARCO*)
            (cons 62 (if cruce 3 5)) '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1)
            (cons 38 (caddr (car w))))
      (mapcar '(lambda (q) (list 10 (car q) (cadr q))) w)
      (list '(210 0.0 0.0 1.0))))
)

;;; Pide el marco al usuario (con opciones) y lo crea. Devuelve el ename o nil.
(defun eim:pedir-marco (/ op fin p1 p2 cr e ss i)
  (while (not fin)
    (princ (eim:txt-ajustes))
    (initget "Configurar Formato Modo Fondo Grosor Excel")
    (setq op (getpoint "\nPrimera esquina del marco o [Configurar]: "))
    (cond
      ((null op) (setq fin T))
      ((listp op) (setq p1 op fin T))
      ((= op "Configurar") (eim:configurar))
      (T (eim:opcion op))))
  (eim:guarda-opt)
  (if (and p1 (setq p2 (eim:esquina2 p1)))
    (progn
      (setq cr (< (car (trans p2 1 2)) (car (trans p1 1 2))))
      ;; un solo marco por espacio: se borran los anteriores
      (if (setq ss (eim:marcos))
        (progn (setq i 0)
               (repeat (sslength ss) (entdel (ssname ss i)) (setq i (1+ i)))))
      (setq e (eim:crear-marco p1 p2 cr))
      (setq *EIM:SELMARCO* e)               ; queda seleccionado al terminar
      (princ (strcat "\nMarco creado (" (if cr "CRUCE, verde" "VENTANA, azul") ") y seleccionado."
                     "\nEditelo con sus pinzamientos (verde = cruce, azul = ventana)."
                     " Pulse ENTER para capturar."))
      e))
)

(defun eim:txt-ajustes ()
  (strcat "\nAjustes: Formato=" *EIM:FORMATO*
          (if (member *EIM:FORMATO* '("PNG" "JPG")) (strcat " " (itoa *EIM:DPI*) "ppp") "")
          (if (= *EIM:FORMATO* "JPG") (strcat " q" (itoa *EIM:CALIDAD*)) "")
          (if (= *EIM:FORMATO* "EMF")
            (strcat " " (if (= *EIM:EMFTIPO* "Plus") "EMF+" "clasico")
                    (if (= *EIM:EMFTEXTO* "Curvas") " textos-curvas" "")) "")
          "  Modo=" *EIM:MODO* "  Fondo=" *EIM:FONDO* "  Grosor=" *EIM:GROSOR*
          (if (and (member *EIM:FORMATO* '("PNG" "JPG")) (= *EIM:MOTOR* "Navegador")) " (Edge)" "")
          "  Excel=" *EIM:EXCEL* (if (= *EIM:EXCEL* "Macro") (strcat " (" *EIM:MACRO* ")") "")
          (if (and (/= *EIM:FORMATO* "SVG") (= *EIM:SEGUNDO* "Si")) "  [segundo plano]" ""))
)

(defun eim:opcion (op / n)
  (cond
    ((= op "Formato")
     (initget "SVG EMF PNG JPG")
     (setq *EIM:FORMATO* (cond ((getkword (strcat "\nFormato [SVG/EMF/PNG/JPG] <" *EIM:FORMATO* ">: ")))
                               (*EIM:FORMATO*)))
     (if (= *EIM:FORMATO* "JPG") (setq *EIM:FONDO* "Blanco"))
     (if (= *EIM:FORMATO* "EMF")
       (progn
         (initget "Plus Clasico")
         (setq *EIM:EMFTIPO* (cond ((getkword (strcat "\nTipo de EMF [Plus (transparencias, Office)/Clasico (GDI)] <"
                                                      *EIM:EMFTIPO* ">: ")))
                                   (*EIM:EMFTIPO*)))
         (initget "Texto Curvas")
         (setq *EIM:EMFTEXTO* (cond ((getkword (strcat "\nTextos del EMF [Texto (editable)/Curvas (aspecto exacto)] <"
                                                       *EIM:EMFTEXTO* ">: ")))
                                    (*EIM:EMFTEXTO*)))))
     (if (member *EIM:FORMATO* '("PNG" "JPG"))
       (progn
         (initget 6)
         (if (setq n (getint (strcat "\nResolucion en ppp (150 pantalla, 300 impresion, 600 alta) <"
                                     (itoa *EIM:DPI*) ">: ")))
           (setq *EIM:DPI* (max 96 (min 1200 n)))))))
    ((= op "Excel")
     (initget "Insertar Macro No")
     (setq *EIM:EXCEL* (cond ((getkword (strcat "\nEnvio a Excel [Insertar/Macro/No] <"
                                                *EIM:EXCEL* ">: ")))
                             (*EIM:EXCEL*)))
     (if (= *EIM:EXCEL* "Macro")
       (setq *EIM:MACRO*
              (cond ((/= "" (setq op (getstring T (strcat "\nNombre de la macro de Excel"
                                                         " (ej. RecibirSVG o PERSONAL.XLSB!RecibirSVG) <"
                                                         *EIM:MACRO* ">: "))))
                     op)
                    (*EIM:MACRO*)))))
    ((= op "Modo")
     (initget "Original Contraste Negro")
     (setq *EIM:MODO* (cond ((getkword (strcat "\nModo de color [Original/Contraste/Negro] <"
                                               *EIM:MODO* ">: ")))
                            (*EIM:MODO*))))
    ((= op "Fondo")
     (initget "Transparente Blanco")
     (setq *EIM:FONDO* (cond ((getkword (strcat "\nFondo [Transparente/Blanco] <"
                                                *EIM:FONDO* ">: ")))
                             (*EIM:FONDO*))))
    ((= op "Grosor")
     (initget "Reales Uniforme")
     (setq *EIM:GROSOR* (cond ((getkword (strcat "\nGrosor de linea [Reales/Uniforme] <"
                                                 *EIM:GROSOR* ">: ")))
                              (*EIM:GROSOR*)))))
)

;;; ==========================================================================
;;; Captura
;;; ==========================================================================

(defun eim:iniciar ()
  (setq *EIM:DOC* (vla-get-activedocument (vlax-get-acad-object))
        *EIM:MODO*   (eim:opt "MODO" "Contraste")
        *EIM:FONDO*  (eim:opt "FONDO" "Transparente")
        *EIM:GROSOR* (eim:opt "GROSOR" "Reales")
        *EIM:EXCEL*  (eim:opt "EXCEL" "Insertar")
        *EIM:MACRO*  (eim:opt "MACRO" "RecibirImagen")
        *EIM:FORMATO* (eim:opt "FORMATO" "PNG")
        *EIM:DPI*    (atoi (eim:opt "DPI" "300"))
        *EIM:CALIDAD* (atoi (eim:opt "CALIDAD" "92"))
        *EIM:EMFTIPO*  (eim:opt "EMFTIPO" "Plus")
        *EIM:EMFTEXTO* (eim:opt "EMFTEXTO" "Texto")
        *EIM:SEGUNDO* (eim:opt "SEGUNDOPLANO" "Si")
        *EIM:MOTOR*   (eim:opt "MOTOR" "Rapido")
        *EIM:CARPETA* (eim:opt "CARPETA" " "))
  (if (= *EIM:CARPETA* " ") (setq *EIM:CARPETA* ""))
  (if (not (member *EIM:FORMATO* '("SVG" "EMF" "PNG" "JPG"))) (setq *EIM:FORMATO* "PNG"))
  (if (not (member *EIM:EMFTIPO* '("Plus" "Clasico"))) (setq *EIM:EMFTIPO* "Plus"))
  (if (not (member *EIM:EMFTEXTO* '("Texto" "Curvas"))) (setq *EIM:EMFTEXTO* "Texto"))
  (if (= *EIM:FORMATO* "JPG") (setq *EIM:FONDO* "Blanco"))
  (if (< *EIM:DPI* 96) (setq *EIM:DPI* 300))
  (if (or (< *EIM:CALIDAD* 30) (> *EIM:CALIDAD* 100)) (setq *EIM:CALIDAD* 92))
)

(defun eim:reset-salida ()
  (setq *EIM:L_REL* nil *EIM:L_TR* nil *EIM:L_TX* nil *EIM:OMIT* nil *EIM:ERRS* nil
        *EIM:CAPAS* nil *EIM:LTS* nil *EIM:FUENTES* nil *EIM:PROF* 0 *EIM:ERR* 0)
)

;;; Procesa todos los objetos de ss (desbloquea capas mientras tanto)
;;; Clave de orden de visualizacion: (ename . handle_de_orden), sacada de la
;;; tabla ACAD_SORTENTS del espacio (si no hay entrada, cuenta su propio handle)
(defun eim:tabla-orden (e / br xd st r ed par)
  (setq br (cdr (assoc 330 (entget e))))
  (if (and br (setq xd (cdr (assoc 360 (entget br))))
           (setq st (dictsearch xd "ACAD_SORTENTS")))
    (foreach x st
      (cond ((= (car x) 331) (setq par (cdr x)))
            ((and par (= (car x) 5)) (setq r (cons (cons par (cdr x)) r) par nil)))))
  r
)

;;; a antes que b (handles hexadecimales)
(defun eim:hex< (a b)
  (if (= (strlen a) (strlen b)) (< a b) (< (strlen a) (strlen b)))
)

;;; Lista de enames de ss ordenada como AutoCAD los dibuja (de atras al frente)
(defun eim:ordenar (ss / i e tab l)
  (if (> (sslength ss) 0) (setq tab (eim:tabla-orden (ssname ss 0))))
  (setq i 0)
  (repeat (sslength ss)
    (setq e (ssname ss i)
          l (cons (cons (cond ((cdr (assoc e tab))) ((cdr (assoc 5 (entget e))))) e) l)
          i (1+ i)))
  (mapcar 'cdr (vl-sort l '(lambda (a b) (eim:hex< (car a) (car b)))))
)

(defun eim:procesar-ss (ss / i bloq cmde)
  (setq cmde (getvar "CMDECHO"))
  (setvar "CMDECHO" 0)
  (vlax-for l (vla-get-layers *EIM:DOC*)
    (if (= (vla-get-lock l) :vlax-true)
      (progn (setq bloq (cons l bloq)) (vla-put-lock l :vlax-false))))
  (setq *EIM:BLOQ* bloq *EIM:CMDE* cmde)
  (foreach e (eim:ordenar ss) (eim:procesa e nil))
  (eim:restaurar)
)

(defun eim:restaurar ()
  (foreach l *EIM:BLOQ* (vl-catch-all-apply 'vla-put-lock (list l :vlax-true)))
  (setq *EIM:BLOQ* nil)
  (if *EIM:CMDE* (setvar "CMDECHO" *EIM:CMDE*))
  (setq *EIM:CMDE* nil)
)

;;; Escribe el SVG. clip = trayectoria del marco (px). Devuelve T si se escribio.
(defun eim:escribir (ruta w h clip / f)
  (if (setq f (open ruta "w"))
    (progn
      (write-line "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" f)
      (write-line (strcat "<svg xmlns=\"http://www.w3.org/2000/svg\" version=\"1.1\""
                          " width=\"" (eim:num w) "\" height=\"" (eim:num h) "\""
                          " viewBox=\"0 0 " (eim:num w) " " (eim:num h) "\">") f)
      (write-line (strcat "<defs><clipPath id=\"marco\"><path d=\"" clip "\"/></clipPath></defs>") f)
      (if (= *EIM:FONDO* "Blanco")
        (write-line (strcat "<path d=\"" clip "\" fill=\"#ffffff\"/>") f))
      (write-line "<g clip-path=\"url(#marco)\">" f)
      (write-line "<g id=\"rellenos\" stroke=\"none\">" f)
      (foreach s (reverse *EIM:L_REL*) (write-line s f))
      (write-line "</g>" f)
      (write-line "<g id=\"lineas\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\">" f)
      (foreach s (reverse *EIM:L_TR*) (write-line s f))
      (write-line "</g>" f)
      (write-line "<g id=\"textos\" stroke=\"none\">" f)
      (foreach s (reverse *EIM:L_TX*) (write-line s f))
      (write-line "</g>" f)
      (write-line "</g>" f)
      (write-line "</svg>" f)
      (close f)
      T))
)

;;; Siguiente nombre libre para la extension ext: <dwg>_cap_01.<ext>, _02...
(defun eim:ruta-auto (ext / dir base i r)
  (setq dir (if (and (/= *EIM:CARPETA* "") (vl-file-directory-p *EIM:CARPETA*))
              (strcat (vl-string-right-trim "\\" *EIM:CARPETA*) "\\")
              (getvar "DWGPREFIX"))
        base (strcat dir (vl-filename-base (getvar "DWGNAME")) "_cap_") i 1)
  (while (findfile (setq r (strcat base (if (< i 10) "0" "") (itoa i) "." ext)))
    (setq i (1+ i)))
  r
)

(defun eim:ext () (strcase *EIM:FORMATO* T))

;;; ==========================================================================
;;; EMF / PNG / JPG: el SVG intermedio se convierte con ConvertirImagen.ps1
;;; (incluido al final de este archivo). EMF = metaarchivo vectorial con GDI+; PNG/JPG = Edge/Chrome.
;;; ==========================================================================

;;; El conversor va incluido en este LISP: se escribe (una vez por sesion) en
;;; %LOCALAPPDATA%\ExportarImagen\ConvertirImagen.ps1, asi no depende de
;;; donde este guardado el LISP ni de las rutas de soporte.
(defun eim:ps1 (/ dir ruta f)
  (if (and *EIM:PS1* (findfile *EIM:PS1*))
    *EIM:PS1*
    (progn
      (setq dir (strcat (cond ((getenv "LOCALAPPDATA")) ((getenv "TEMP"))) "\\ExportarImagen"))
      (if (not (vl-file-directory-p dir)) (vl-mkdir dir))
      (setq ruta (strcat dir "\\ConvertirImagen.ps1"))
      (if (setq f (open ruta "w"))
        (progn
          (foreach l *EIM:PS1-LINEAS* (write-line l f))
          (close f)
          (setq *EIM:PS1* ruta))
        (progn
          (princ (strcat "\n  No se pudo escribir " ruta))
          nil))))
)

;;; Convierte svg -> sal en el formato actual y, si corresponde, lo envia a
;;; Excel (lo hace el propio conversor). Con "segundo plano" AutoCAD no espera:
;;; queda libre al instante y, si algo falla, Windows muestra un aviso.
;;; Devuelve T si la imagen se creo (o se lanzo en segundo plano).
(defun eim:q (s) (strcat "\"" s "\""))
(defun eim:convertir (svg sal w h / ps wsh cmd r fmt txt fondo est f l ok)
  (setq fmt *EIM:FORMATO*
        txt (cond ((= fmt "EMF") "EMF") ((= fmt "JPG") "JPEG") (T "PNG"))
        fondo (= *EIM:SEGUNDO* "Si")
        est (strcat (getenv "TEMP") "\\ExportarImagen_estado.txt"))
  (if (setq ps (eim:ps1))
    (progn
      (if (findfile sal) (vl-file-delete sal))
      (if (findfile est) (vl-file-delete est))
      (setq wsh (vlax-create-object "WScript.Shell")
            cmd (strcat "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " (eim:q ps)
                        " -svg " (eim:q svg) " -out " (eim:q sal)
                        " -w " (itoa (fix (+ w 0.999))) " -h " (itoa (fix (+ h 0.999)))
                        " -dpi " (itoa *EIM:DPI*) " -fmt " (strcase fmt T) " -q " (itoa *EIM:CALIDAD*)
                        " -emfTipo " (if (= *EIM:EMFTIPO* "Plus") "plus" "clasico")
                        " -emfTexto " (if (= *EIM:EMFTEXTO* "Curvas") "curvas" "texto")
                        " -motor " (if (= *EIM:MOTOR* "Navegador") "navegador" "gdi")
                        " -excel " *EIM:EXCEL* " -macro " (eim:q *EIM:MACRO*)
                        " -dwg " (eim:q (getvar "DWGNAME"))
                        " -tmp 1 -aviso " (if fondo "1" "0"))
            r   (vl-catch-all-apply 'vlax-invoke-method
                  (list wsh 'Run cmd 0 (if fondo :vlax-false :vlax-true))))
      (vlax-release-object wsh)
      (cond
        ((vl-catch-all-error-p r)
         (princ (strcat "\n  " txt ": no se pudo iniciar PowerShell (" (vl-catch-all-error-message r) ")."))
         nil)
        (fondo
         (princ (strcat "\n  " txt " y envio a Excel en segundo plano -> " sal
                        "\n  (si algo falla, Windows mostrara un aviso)"))
         T)
        (T
         ;; espera terminada: se muestra el resultado del conversor
         (if (setq f (open est "r"))
           (progn
             (while (setq l (read-line f))
               (cond ((wcmatch l "OK *") (setq ok T) (princ (strcat "\n  " txt " creado: " (substr l 4))))
                     (T (princ (strcat "\n  " l)))))
             (close f)))
         (or ok (findfile sal))))))
)

;;; Captura usando el marco m (LWPOLYLINE). Devuelve la ruta o nil.
(defun eim:capturar (m ruta / ed elev pts bul flip cruce dl ucs ss i w h clip)
  (setq ed (entget m) elev (cond ((cdr (assoc 38 ed))) (0.0)) flip (eim:flip ed))
  (foreach x ed
    (cond ((= (car x) 10) (setq pts (cons (eim:ocs (cdr x) m elev) pts) bul (cons 0.0 bul)))
          ((= (car x) 42) (setq bul (cons (cdr x) (cdr bul))))))
  (setq pts (reverse pts) bul (reverse bul)
        cruce (= 3 (cdr (assoc 62 ed))))
  ;; marco en pantalla (DCS) y escala actual
  (setq dl (mapcar '(lambda (p) (trans p 0 2)) pts)
        *EIM:X0* (apply 'min (mapcar 'car dl))
        *EIM:Y1* (apply 'max (mapcar 'cadr dl))
        *EIM:K*  (/ (cadr (getvar "SCREENSIZE")) (getvar "VIEWSIZE"))
        w (* (- (apply 'max (mapcar 'car dl)) *EIM:X0*) *EIM:K*)
        h (* (- *EIM:Y1* (apply 'min (mapcar 'cadr dl))) *EIM:K*))
  (cond
    ((< (length pts) 3) (princ "\nEl marco necesita al menos 3 vertices.") nil)
    ((or (< w 2.0) (< h 2.0)) (princ "\nEl marco es demasiado pequeno en pantalla (haga zoom).") nil)
    (T
     ;; seleccion por poligono = la forma del marco (ventana o cruce)
     (setq ucs (mapcar '(lambda (p) (trans p 0 1)) pts)
           ss  (ssget (if cruce "_CP" "_WP") ucs))
     (if ss (progn (setq i 0)                 ; sacar el marco de la seleccion
                   (ssdel m ss)))
     (if (or (null ss) (= 0 (sslength ss)))
       (progn (princ "\nNo hay objetos en el marco (debe estar visible en pantalla).") nil)
       (progn
         (setq clip (eim:d-bulge pts bul T flip))
         (vla-startundomark *EIM:DOC*)
         (eim:reset-salida)
         (princ (strcat "\nProcesando " (itoa (sslength ss)) " objetos..."))
         (setq *EIM:T0* (getvar "MILLISECS"))
         (eim:procesar-ss ss)
         (vla-endundomark *EIM:DOC*)
         (if (eim:escribir ruta w h clip)
           (progn (eim:resumen ruta w h cruce)
                  (setq *EIM:ULT_W* w *EIM:ULT_H* h)
                  ruta)
           (progn (princ (strcat "\nNo se pudo escribir (abierto en otro programa?): " ruta)) nil))))))
)

(defun eim:resumen (ruta w h cruce / sal n)
  (setq n (+ (length *EIM:L_REL*) (length *EIM:L_TR*) (length *EIM:L_TX*)))
  (if (= *EIM:FORMATO* "SVG") (princ (strcat "\nSVG creado: " ruta)))
  (princ (strcat "\n  Marco: " (if cruce "CRUCE" "VENTANA")
                 "   Tamano: " (rtos w 2 0) " x " (rtos h 2 0) " px"
                 "   Elementos: " (itoa n) "   Modo: " *EIM:MODO* "   Fondo: " *EIM:FONDO*
                 (if *EIM:T0* (strcat "   Geometria: " (rtos (/ (- (getvar "MILLISECS") *EIM:T0*) 1000.0) 2 1) " s") "")))
  (if *EIM:OMIT*
    (progn
      (setq sal "")
      (foreach x *EIM:OMIT* (setq sal (strcat sal " " (car x) "=" (itoa (cdr x)))))
      (princ (strcat "\n  Omitidos:" sal))))
  (if (> *EIM:ERR* 0)
    (progn
      (princ (strcat "\n  Objetos con error (no exportados): " (itoa *EIM:ERR*)))
      (foreach x (reverse *EIM:ERRS*) (princ (strcat "\n    " x)))))
)

(defun eim:error (msg)
  (redraw)
  (eim:restaurar)
  (vla-endundomark *EIM:DOC*)
  (if (not (wcmatch (strcase msg) "*BREAK*,*CANCEL*,*EXIT*"))
    (princ (strcat "\nError: " msg)))
  (princ)
)

;;; ==========================================================================
;;; Envio a Excel (sin macros: COM directo con el Excel que este abierto)
;;; Inserta el SVG en la hoja activa, con la esquina en la celda activa.
;;; ==========================================================================

(defun eim:v (x) (if (= (type x) 'VARIANT) (vlax-variant-value x) x))

(defun eim:insertar-xl (xl ruta / hoja celda shp)
  (setq hoja  (eim:v (vlax-get-property xl 'ActiveSheet))
        celda (eim:v (vlax-get-property xl 'ActiveCell)))
  (setq shp (vlax-invoke-method (eim:v (vlax-get-property hoja 'Shapes)) 'AddPicture
              ruta 0 -1                                   ; sin vinculo, guardar en el libro
              (eim:v (vlax-get-property celda 'Left))
              (eim:v (vlax-get-property celda 'Top))
              -1 -1))                                     ; tamano original
  (vl-catch-all-apply 'vlax-put-property (list (eim:v shp) 'Name (vl-filename-base ruta)))
  (strcat (eim:v (vlax-get-property (eim:v (vlax-get-property hoja 'Parent)) 'Name))
          " > " (eim:v (vlax-get-property hoja 'Name))
          " > " (vl-string-subst "" "$" (vl-string-subst "" "$" (eim:v (vlax-get-property celda 'Address)))))
)

;;; Modo Macro: llama a una macro de Excel con Application.Run y le pasa
;;;   (ruta, ancho_px, alto_px, dwg). Si la macro es una Function, el texto
;;;   que devuelve se muestra en AutoCAD como confirmacion.
(defun eim:macro-xl (xl ruta / r)
  (setq r (eim:v (vlax-invoke-method xl 'Run *EIM:MACRO* ruta
                   (cond (*EIM:ULT_W*) (0.0)) (cond (*EIM:ULT_H*) (0.0))
                   (getvar "DWGNAME"))))
  (strcat "macro " *EIM:MACRO* (if (and (= (type r) 'STR) (/= r "")) (strcat ": " r) " ejecutada"))
)

(defun eim:a-excel (ruta / xl r)
  (setq xl (vl-catch-all-apply 'vlax-get-object (list "Excel.Application")))
  (if (or (null xl) (vl-catch-all-error-p xl))
    (princ "\n  Excel: no esta abierto; la imagen solo se guardo como archivo.")
    (progn
      (setq r (vl-catch-all-apply (if (= *EIM:EXCEL* "Macro") 'eim:macro-xl 'eim:insertar-xl)
                                  (list xl ruta)))
      (if (vl-catch-all-error-p r)
        (princ (strcat "\n  Excel: no se pudo insertar (" (vl-catch-all-error-message r)
                       "). Si esta escribiendo en una celda, pulse Esc en Excel y repita con EXPIMGEXCEL."))
        (princ (strcat "\n  Excel: " (if (= *EIM:EXCEL* "Macro") "" "imagen insertada en ") r)))
      (vl-catch-all-apply 'vlax-release-object (list xl))))
  (setq *EIM:ULTIMO* ruta)
)

;;; EXPIMGEXCEL: vuelve a enviar la ultima imagen a Excel
(defun c:EXPIMGEXCEL ()
  (eim:iniciar)
  (if (= *EIM:EXCEL* "No") (setq *EIM:EXCEL* "Insertar"))
  (if (and *EIM:ULTIMO* (findfile *EIM:ULTIMO*))
    (eim:a-excel *EIM:ULTIMO*)
    (princ "\nTodavia no hay ninguna captura en esta sesion."))
  (princ)
)

;;; ==========================================================================
;;; Cuadro de configuracion (DCL generado al vuelo)
;;; ==========================================================================

(setq *EIM:DPIS* '("96" "150" "200" "300" "400" "600" "1200"))

(defun eim:dcl-texto ()
  '("eim_config : dialog {"
    "  label = \"Exportar imagen - configuracion\";"
    "  : row {"
    "    : boxed_radio_column { label = \"Formato (guardar e insertar)\"; key = \"fmt\";"
    "      : radio_button { key = \"SVG\"; label = \"SVG  (vectorial, Office 365)\"; }"
    "      : radio_button { key = \"EMF\"; label = \"EMF  (vectorial, todo Office)\"; }"
    "      : radio_button { key = \"PNG\"; label = \"PNG  (transparente)\"; }"
    "      : radio_button { key = \"JPG\"; label = \"JPEG (fondo blanco, liviano)\"; }"
    "    }"
    "    : column {"
    "      : boxed_column { label = \"PNG / JPEG\";"
    "        : popup_list { key = \"dpi\"; label = \"Resolucion (ppp):\"; edit_width = 8; }"
    "        : edit_box { key = \"cal\"; label = \"Calidad JPEG (30-100):\"; edit_width = 5; }"
    "        : toggle { key = \"nav\"; label = \"Generar con Edge (mas lento)\"; }"
    "      }"
    "      : boxed_column { label = \"EMF\";"
    "        : radio_row { key = \"emftipo\";"
    "          : radio_button { key = \"Plus\"; label = \"EMF+ (transparencia)\"; }"
    "          : radio_button { key = \"Clasico\"; label = \"Clasico (GDI)\"; }"
    "        }"
    "        : toggle { key = \"emfcurvas\"; label = \"Textos como curvas (aspecto exacto)\"; }"
    "      }"
    "    }"
    "  }"
    "  : row {"
    "    : boxed_radio_column { label = \"Color\"; key = \"modo\";"
    "      : radio_button { key = \"Original\"; label = \"Original\"; }"
    "      : radio_button { key = \"Contraste\"; label = \"Contraste (oscurece claros)\"; }"
    "      : radio_button { key = \"Negro\"; label = \"Negro (monocromo)\"; }"
    "    }"
    "    : column {"
    "      : boxed_radio_row { label = \"Fondo\"; key = \"fondo\";"
    "        : radio_button { key = \"Transparente\"; label = \"Transparente\"; }"
    "        : radio_button { key = \"Blanco\"; label = \"Blanco\"; }"
    "      }"
    "      : boxed_radio_row { label = \"Grosor de linea\"; key = \"grosor\";"
    "        : radio_button { key = \"Reales\"; label = \"Reales\"; }"
    "        : radio_button { key = \"Uniforme\"; label = \"Uniforme\"; }"
    "      }"
    "    }"
    "  }"
    "  : boxed_column { label = \"Excel\";"
    "    : radio_row { key = \"excel\";"
    "      : radio_button { key = \"No\"; label = \"No enviar\"; }"
    "      : radio_button { key = \"Insertar\"; label = \"Insertar en la celda activa\"; }"
    "      : radio_button { key = \"Macro\"; label = \"Enviar a macro\"; }"
    "    }"
    "    : edit_box { key = \"macro\"; label = \"Macro:\"; edit_width = 42; }"
    "    : toggle { key = \"segundo\"; label = \"Convertir y enviar en segundo plano (AutoCAD queda libre al instante)\"; }"
    "  }"
    "  : boxed_row { label = \"Carpeta de salida (vacio = junto al dibujo)\";"
    "    : edit_box { key = \"dir\"; edit_width = 48; }"
    "    : button { key = \"examinar\"; label = \"...\"; width = 5; fixed_width = true; }"
    "  }"
    "  ok_cancel;"
    "  errtile;"
    "}")
)

;;; Habilita / deshabilita segun lo elegido
(defun eim:dlg-estado (/ f)
  (setq f (get_tile "fmt"))
  (mode_tile "dpi"  (if (member f '("PNG" "JPG")) 0 1))
  (mode_tile "emftipo" (if (= f "EMF") 0 1))
  (mode_tile "Plus" (if (= f "EMF") 0 1))
  (mode_tile "Clasico" (if (= f "EMF") 0 1))
  (mode_tile "emfcurvas" (if (= f "EMF") 0 1))
  (mode_tile "cal"  (if (= f "JPG") 0 1))
  (mode_tile "nav"  (if (member f '("PNG" "JPG")) 0 1))
  (mode_tile "segundo" (if (= f "SVG") 1 0))
  (if (= f "JPG") (set_tile "fondo" "Blanco"))
  (mode_tile "fondo" (if (= f "JPG") 1 0))
  (mode_tile "Transparente" (if (= f "JPG") 1 0))
  (mode_tile "macro" (if (= (get_tile "excel") "Macro") 0 1))
)

(defun eim:dlg-carpeta (/ sh fo r)
  (setq sh (vlax-create-object "Shell.Application")
        fo (vl-catch-all-apply 'vlax-invoke-method
             (list sh 'BrowseForFolder 0 "Carpeta de salida de las imagenes" 81)))
  (if (and fo (not (vl-catch-all-error-p fo)))
    (progn
      (setq r (vl-catch-all-apply '(lambda () (vlax-get-property (vlax-get-property fo 'Self) 'Path))))
      (if (and (= (type r) 'STR) (vl-file-directory-p r)) (set_tile "dir" r))))
  (vlax-release-object sh)
)

(defun eim:dlg-aceptar (/ cal dir)
  (setq cal (atoi (get_tile "cal"))
        dir (vl-string-trim " \"" (get_tile "dir")))
  (cond
    ((and (= (get_tile "fmt") "JPG") (or (< cal 30) (> cal 100)))
     (set_tile "error" "La calidad JPEG debe estar entre 30 y 100."))
    ((and (/= dir "") (not (vl-file-directory-p dir)))
     (set_tile "error" "La carpeta de salida no existe."))
    ((and (= (get_tile "excel") "Macro") (= (vl-string-trim " " (get_tile "macro")) ""))
     (set_tile "error" "Escriba el nombre de la macro."))
    (T
     (setq *EIM:FORMATO*   (get_tile "fmt")
           *EIM:DPI*       (atoi (nth (atoi (get_tile "dpi")) *EIM:DPIS*))
           *EIM:CALIDAD*   (if (and (>= cal 30) (<= cal 100)) cal *EIM:CALIDAD*)
           *EIM:EMFTIPO*   (get_tile "emftipo")
           *EIM:EMFTEXTO*  (if (= (get_tile "emfcurvas") "1") "Curvas" "Texto")
           *EIM:MODO*      (get_tile "modo")
           *EIM:FONDO*     (get_tile "fondo")
           *EIM:GROSOR*    (get_tile "grosor")
           *EIM:EXCEL*     (get_tile "excel")
           *EIM:MACRO*     (vl-string-trim " " (get_tile "macro"))
           *EIM:MOTOR*     (if (= (get_tile "nav") "1") "Navegador" "Rapido")
           *EIM:SEGUNDO*   (if (= (get_tile "segundo") "1") "Si" "No")
           *EIM:CARPETA*   dir)
     (if (= *EIM:FORMATO* "JPG") (setq *EIM:FONDO* "Blanco"))
     (done_dialog 1)))
)

;;; Abre el cuadro. Devuelve T si se acepto. Si DCL no esta disponible, usa
;;; las preguntas por linea de comandos.
(defun eim:configurar (/ dcl f id r d)
  (setq d (itoa *EIM:DPI*))
  (if (not (member d *EIM:DPIS*))
    (setq *EIM:DPIS* (vl-sort (cons d *EIM:DPIS*) '(lambda (a b) (< (atoi a) (atoi b))))))
  (setq dcl (vl-filename-mktemp "eim" nil ".dcl")
        f   (open dcl "w"))
  (foreach l (eim:dcl-texto) (write-line l f))
  (close f)
  (setq id (load_dialog dcl))
  (if (and (>= id 0) (new_dialog "eim_config" id))
    (progn
      (set_tile "fmt" *EIM:FORMATO*)
      (start_list "dpi") (mapcar 'add_list *EIM:DPIS*) (end_list)
      (set_tile "dpi" (itoa (vl-position d *EIM:DPIS*)))
      (set_tile "cal" (itoa *EIM:CALIDAD*))
      (set_tile "emftipo" *EIM:EMFTIPO*)
      (set_tile "emfcurvas" (if (= *EIM:EMFTEXTO* "Curvas") "1" "0"))
      (set_tile "modo" *EIM:MODO*)
      (set_tile "fondo" *EIM:FONDO*)
      (set_tile "grosor" *EIM:GROSOR*)
      (set_tile "excel" *EIM:EXCEL*)
      (set_tile "macro" *EIM:MACRO*)
      (set_tile "dir" *EIM:CARPETA*)
      (set_tile "nav" (if (= *EIM:MOTOR* "Navegador") "1" "0"))
      (set_tile "segundo" (if (= *EIM:SEGUNDO* "Si") "1" "0"))
      (action_tile "fmt" "(eim:dlg-estado)")
      (action_tile "excel" "(eim:dlg-estado)")
      (action_tile "examinar" "(eim:dlg-carpeta)")
      (action_tile "accept" "(eim:dlg-aceptar)")
      (eim:dlg-estado)
      (setq r (start_dialog))
      (unload_dialog id)
      (vl-file-delete dcl)
      (if (= r 1) (progn (eim:guarda-opt) T)))
    (progn
      (if (>= id 0) (unload_dialog id))
      (vl-file-delete dcl)
      (princ "\nNo se pudo abrir el cuadro de dialogo; use -EXPIMGCFG.")
      nil))
)

;;; ==========================================================================
;;; Comandos
;;; ==========================================================================

;;; Deja el marco recien creado seleccionado y con pinzamientos (PICKFIRST)
(defun eim:dejar-seleccionado ()
  (if (and *EIM:SELMARCO* (entget *EIM:SELMARCO*))
    (progn
      (if (= 0 (getvar "PICKFIRST")) (setvar "PICKFIRST" 1))
      (sssetfirst nil (ssadd *EIM:SELMARCO*))))
  (setq *EIM:SELMARCO* nil)
)

;;; EXPIMG: si no hay marco, lo pide y lo crea (editable). Si ya hay marco,
;;; captura directamente: EXPIMG, dos clics, [editar], ENTER = captura.
;;; Todo el flujo usa el formato configurado: se guarda y se envia a Excel
;;; ese mismo archivo (el SVG intermedio, si hace falta, va a %TEMP%).
(defun c:EXPIMG (/ *error* m sal svg fin tmp)
  (setq *error* eim:error)
  (eim:iniciar)
  (setq *EIM:SELMARCO* nil)
  (if (setq m (eim:marco))
    (progn
      (sssetfirst nil nil)
      (setq sal (eim:ruta-auto (eim:ext))
            tmp (/= *EIM:FORMATO* "SVG")
            svg (if tmp
                  (strcat (getenv "TEMP") "\\eim_" (vl-filename-base sal) ".svg")
                  sal))
      ;; tras exportar, el marco se borra: el siguiente EXPIMG pide uno nuevo
      (if (eim:capturar m svg)
        (progn
          (setq fin (if tmp
                      (if (eim:convertir svg sal *EIM:ULT_W* *EIM:ULT_H*) sal)
                      svg))
          (if (and tmp (/= *EIM:SEGUNDO* "Si") (findfile svg)) (vl-file-delete svg))
          (if fin
            (progn
              (setq *EIM:ULTIMO* fin)
              (if (and (not tmp) (/= *EIM:EXCEL* "No")) (eim:a-excel fin)))
            (princ "\n  No se guardo ninguna imagen; el marco se conserva para reintentar."))
          (if fin (eim:borrar-marcos)))))
    (eim:pedir-marco))
  (eim:dejar-seleccionado)
  (princ)
)

;;; EXPIMGMARCO: dibuja un marco nuevo (reemplaza al anterior)
(defun c:EXPIMGMARCO (/ *error*)
  (setq *error* eim:error)
  (eim:iniciar)
  (setq *EIM:SELMARCO* nil)
  (eim:pedir-marco)
  (eim:dejar-seleccionado)
  (princ)
)

;;; EXPIMGCFG: cuadro de configuracion (no toca el marco)
(defun c:EXPIMGCFG ()
  (eim:iniciar)
  (eim:configurar)
  (princ (eim:txt-ajustes))
  (princ)
)

;;; Configuracion por linea de comandos (por si el cuadro de dialogo no carga)
(defun c:-EXPIMGCFG (/ op)
  (eim:iniciar)
  (while (progn
           (princ (eim:txt-ajustes))
           (initget "Formato Modo Fondo Grosor Excel")
           (setq op (getkword "\nOpcion [Formato/Modo/Fondo/Grosor/Excel] <salir>: ")))
    (eim:opcion op))
  (eim:guarda-opt)
  (princ)
)

;;; EXPIMGDIAG: escribe un informe de los objetos seleccionados (datos DXF y el
;;; SVG que genera cada uno) en ExportarImagen_diag.txt, junto al LISP.
(defun c:EXPIMGDIAG (/ *error* ss i e ed f ruta dir vc vs ss1)
  (setq *error* eim:error)
  (eim:iniciar)
  (princ "\nSeleccione los objetos a diagnosticar: ")
  (if (setq ss (ssget))
    (progn
      (setq dir (if (findfile "ExportarImagen.lsp")
                  (vl-filename-directory (findfile "ExportarImagen.lsp"))
                  (vl-string-right-trim "\\" (getvar "DWGPREFIX")))
            ruta (strcat dir "\\ExportarImagen_diag.txt")
            ;; marco = vista actual
            vc (trans (getvar "VIEWCTR") 1 2) vs (getvar "VIEWSIZE")
            *EIM:K* (/ (cadr (getvar "SCREENSIZE")) vs)
            *EIM:X0* (- (car vc) (/ (/ (car (getvar "SCREENSIZE")) *EIM:K*) 2.0))
            *EIM:Y1* (+ (cadr vc) (/ vs 2.0)))
      (setq f (open ruta "w"))
      (write-line (strcat "ExportarImagen diag  ACADVER=" (getvar "ACADVER") "  DWG=" (getvar "DWGNAME")
                          "  Modo=" *EIM:MODO*) f)
      (setq i 0)
      (repeat (sslength ss)
        (setq e (ssname ss i) ed (entget e '("*")))
        (write-line (strcat "\n=== " (cdr (assoc 0 ed)) "  handle " (cdr (assoc 5 ed))) f)
        (foreach x ed (if (not (member (car x) '(-1 330 360))) (write-line (vl-prin1-to-string x) f)))
        (eim:reset-salida)
        (setq ss1 (ssadd e))
        (vla-startundomark *EIM:DOC*)
        (eim:procesar-ss ss1)
        (vla-endundomark *EIM:DOC*)
        (write-line "--- SVG generado:" f)
        (foreach s (append (reverse *EIM:L_REL*) (reverse *EIM:L_TR*) (reverse *EIM:L_TX*))
          (write-line (if (> (strlen s) 600) (strcat (substr s 1 600) " ...") s) f))
        (foreach x *EIM:OMIT* (write-line (strcat "--- omitido: " (car x)) f))
        (foreach x *EIM:ERRS* (write-line (strcat "--- ERROR: " x) f))
        (setq i (1+ i)))
      (close f)
      (princ (strcat "\nInforme escrito en: " ruta))))
  (princ)
)

;;; Uso sin dialogos (pruebas / MCP): exporta las entidades de la lista de
;;; handles usando la vista actual como marco. Devuelve la ruta o el error.
(defun eim:prueba (handles ruta / ss e vc vs w h clip)
  (eim:iniciar)
  (setq ss (ssadd))
  (foreach hd handles (if (setq e (handent hd)) (ssadd e ss)))
  (setq vc (trans (getvar "VIEWCTR") 1 2) vs (getvar "VIEWSIZE")
        *EIM:K* (/ (cadr (getvar "SCREENSIZE")) vs)
        w (car (getvar "SCREENSIZE")) h (cadr (getvar "SCREENSIZE"))
        *EIM:X0* (- (car vc) (/ (/ w *EIM:K*) 2.0))
        *EIM:Y1* (+ (cadr vc) (/ vs 2.0))
        clip (strcat "M0,0L" (eim:num w) ",0L" (eim:num w) "," (eim:num h) "L0," (eim:num h) "Z"))
  (eim:reset-salida)
  (eim:procesar-ss ss)
  (eim:escribir ruta w h clip)
  (list ruta (length *EIM:L_REL*) (length *EIM:L_TR*) (length *EIM:L_TX*) *EIM:OMIT* *EIM:ERRS*)
)


;;; ==========================================================================
;;; ConvertirImagen.ps1 incluido (lo escribe eim:ps1)
;;; ==========================================================================
(setq *EIM:PS1-LINEAS*
  '(
    "# ConvertirImagen.ps1 - Convierte el SVG intermedio de ExportarImagen.lsp al formato final"
    "# y (opcional) lo envia a Excel. ExportarImagen.lsp lo lleva incluido y lo escribe en"
    "# %LOCALAPPDATA%\\ExportarImagen."
    "# Parametros (con nombre):"
    "#   -svg -out -w -h      SVG de entrada, archivo final, tamano en px a 96 ppp"
    "#   -fmt png|jpg|emf     formato final;  -dpi / -q: resolucion y calidad JPEG"
    "#   -emfTipo plus|clasico   -emfTexto texto|curvas"
    "#   -motor gdi|navegador    PNG/JPEG con GDI+ (rapido) o con Edge/Chrome"
    "#   -excel No|Insertar|Macro  -macro <nombre> -dwg <nombre>   envio a Excel"
    "#   -tmp 1               borrar el SVG al terminar"
    "#   -aviso 1             (segundo plano) mostrar un aviso si algo falla"
    "# Codigos de salida: 0 ok, 2 sin navegador, 3 sin imagen, 4 error, 5 imagen ok pero Excel fallo"
    "# Resultado (lineas de texto) en %TEMP%\\ExportarImagen_estado.txt"
    "param([string]$svg, [string]$out, [int]$w, [int]$h, [int]$dpi = 300,"
    "      [string]$fmt = 'png', [int]$q = 92, [string]$emfTipo = 'plus', [string]$emfTexto = 'texto',"
    "      [string]$motor = 'gdi', [string]$excel = 'No', [string]$macro = 'RecibirImagen',"
    "      [string]$dwg = '', [int]$tmp = 0, [int]$aviso = 0)"
    "$ErrorActionPreference = 'Stop'"
    "$estado = Join-Path $env:TEMP 'ExportarImagen_estado.txt'"
    "$reloj = [Diagnostics.Stopwatch]::StartNew()"
    "$msgs = New-Object Collections.Generic.List[string]"
    ""
    "$cs = @'"
    "using System;"
    "using System.Collections.Generic;"
    "using System.Drawing;"
    "using System.Drawing.Drawing2D;"
    "using System.Drawing.Imaging;"
    "using System.Drawing.Text;"
    "using System.Globalization;"
    "using System.Text.RegularExpressions;"
    "using System.Xml;"
    ""
    "public static class SvgAEmf"
    "{"
    "    static readonly CultureInfo IC = CultureInfo.InvariantCulture;"
    "    static bool curvas;"
    "    static Dictionary<string, GraphicsPath> clips;"
    ""
    "    class Estilo"
    "    {"
    "        public string Fill = \"#000000\", Stroke = \"none\", FillRule = \"nonzero\", Dash = \"none\";"
    "        public float StrokeWidth = 1f, FillOp = 1f, StrokeOp = 1f, FontSize = 16f;"
    "        public string Font = \"Arial\", Weight = \"normal\", Style = \"normal\", Anchor = \"start\";"
    "        public string Cap = \"butt\", Join = \"miter\";"
    ""
    "        public Estilo Con(XmlElement e)"
    "        {"
    "            Estilo s = (Estilo)MemberwiseClone();"
    "            string v;"
    "            if ((v = A(e, \"fill\")) != null) s.Fill = v;"
    "            if ((v = A(e, \"stroke\")) != null) s.Stroke = v;"
    "            if ((v = A(e, \"fill-rule\")) != null) s.FillRule = v;"
    "            if ((v = A(e, \"stroke-dasharray\")) != null) s.Dash = v;"
    "            if ((v = A(e, \"stroke-width\")) != null) s.StrokeWidth = Num(v);"
    "            if ((v = A(e, \"fill-opacity\")) != null) s.FillOp = Num(v);"
    "            if ((v = A(e, \"stroke-opacity\")) != null) s.StrokeOp = Num(v);"
    "            if ((v = A(e, \"opacity\")) != null) { s.FillOp *= Num(v); s.StrokeOp *= Num(v); }"
    "            if ((v = A(e, \"font-size\")) != null) s.FontSize = Num(v);"
    "            if ((v = A(e, \"font-family\")) != null) s.Font = v.Split(',')[0].Trim().Trim('\\'', '\"');"
    "            if ((v = A(e, \"font-weight\")) != null) s.Weight = v;"
    "            if ((v = A(e, \"font-style\")) != null) s.Style = v;"
    "            if ((v = A(e, \"text-anchor\")) != null) s.Anchor = v;"
    "            if ((v = A(e, \"stroke-linecap\")) != null) s.Cap = v;"
    "            if ((v = A(e, \"stroke-linejoin\")) != null) s.Join = v;"
    "            return s;"
    "        }"
    "    }"
    ""
    "    static string A(XmlElement e, string n)"
    "    {"
    "        return e.HasAttribute(n) ? e.GetAttribute(n).Trim() : null;"
    "    }"
    ""
    "    static float Num(string s)"
    "    {"
    "        if (string.IsNullOrEmpty(s)) return 0f;"
    "        Match m = Regex.Match(s, @\"^[-+]?(\\d+\\.?\\d*|\\.\\d+)([eE][-+]?\\d+)?\");"
    "        return m.Success ? float.Parse(m.Value, IC) : 0f;"
    "    }"
    ""
    "    public static string Convertir(string svg, string emf, bool plus, bool textoCurvas)"
    "    {"
    "        curvas = textoCurvas;"
    "        clips = new Dictionary<string, GraphicsPath>();"
    "        XmlDocument doc = new XmlDocument();"
    "        doc.XmlResolver = null;"
    "        doc.Load(svg);"
    "        XmlElement root = doc.DocumentElement;"
    "        float w = Num(root.GetAttribute(\"width\")), h = Num(root.GetAttribute(\"height\"));"
    "        if (w <= 0 || h <= 0) return \"SVG sin tamano\";"
    ""
    "        Metafile mf;"
    "        float kx = 1f, ky = 1f;"
    "        // marco en mm: Office lo inserta al mismo tamano que el SVG (96 px = 1 pulgada)"
    "        RectangleF marco = new RectangleF(0f, 0f, w * 25.4f / 96f, h * 25.4f / 96f);"
    "        EmfType tipo = plus ? EmfType.EmfPlusDual : EmfType.EmfOnly;"
    "        using (Bitmap bmp = new Bitmap(16, 16))"
    "        using (Graphics rg = Graphics.FromImage(bmp))"
    "        {"
    "            IntPtr hdc = rg.GetHdc();"
    "            try"
    "            {"
    "                // GDI+ convierte mm con los ppp logicos (96/120...) pero el EMF guarda los"
    "                // limites con los ppp fisicos del monitor (con escalado de Windows difieren):"
    "                // se mide la relacion con un metaarchivo de prueba y se corrige la escala."
    "                float gx, gy;"
    "                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())"
    "                {"
    "                    using (Metafile p = new Metafile(ms, hdc, marco, MetafileFrameUnit.Millimeter, tipo))"
    "                    using (Graphics pg = Graphics.FromImage(p)) { gx = pg.DpiX; gy = pg.DpiY; }"
    "                    ms.Position = 0;"
    "                    using (Metafile p2 = new Metafile(ms))"
    "                    {"
    "                        MetafileHeader hd = p2.GetMetafileHeader();"
    "                        if (gx > 0 && gy > 0 && hd.DpiX > 0 && hd.DpiY > 0) { kx = hd.DpiX / gx; ky = hd.DpiY / gy; }"
    "                    }"
    "                }"
    "                mf = new Metafile(emf, hdc, marco, MetafileFrameUnit.Millimeter, tipo, \"ExportarImagen\");"
    "            }"
    "            finally { rg.ReleaseHdc(hdc); }"
    "        }"
    "        using (mf)"
    "        using (Graphics g = Graphics.FromImage(mf))"
    "        {"
    "            g.PageUnit = GraphicsUnit.Millimeter;"
    "            g.ScaleTransform(25.4f / 96f * kx, 25.4f / 96f * ky);  // unidades de dibujo = px del SVG"
    "            g.SmoothingMode = SmoothingMode.AntiAlias;"
    "            g.PixelOffsetMode = PixelOffsetMode.HighQuality;"
    "            g.TextRenderingHint = TextRenderingHint.AntiAlias;"
    "            Dibujar(root, g, new Estilo());"
    "        }"
    "        return \"\";"
    "    }"
    ""
    "    // PNG / JPEG directo con GDI+ (sin navegador): mismo dibujo que el EMF"
    "    public static string Rasterizar(string svg, string sal, int dpi, bool jpg, int calidad)"
    "    {"
    "        curvas = false;"
    "        clips = new Dictionary<string, GraphicsPath>();"
    "        XmlDocument doc = new XmlDocument();"
    "        doc.XmlResolver = null;"
    "        doc.Load(svg);"
    "        XmlElement root = doc.DocumentElement;"
    "        float w = Num(root.GetAttribute(\"width\")), h = Num(root.GetAttribute(\"height\"));"
    "        if (w <= 0 || h <= 0) return \"SVG sin tamano\";"
    "        if (dpi < 96) dpi = 96;"
    "        float k = dpi / 96f;"
    "        int pw = (int)Math.Ceiling(w * k), ph = (int)Math.Ceiling(h * k);"
    "        if ((long)pw * ph > 250000000L) return \"imagen demasiado grande (baje la resolucion)\";"
    "        using (Bitmap bmp = new Bitmap(pw, ph, PixelFormat.Format32bppArgb))"
    "        {"
    "            bmp.SetResolution(dpi, dpi);"
    "            using (Graphics g = Graphics.FromImage(bmp))"
    "            {"
    "                g.Clear(jpg ? Color.White : Color.Transparent);"
    "                g.PageUnit = GraphicsUnit.Pixel;"
    "                g.ScaleTransform(k, k);"
    "                g.SmoothingMode = SmoothingMode.AntiAlias;"
    "                g.PixelOffsetMode = PixelOffsetMode.HighQuality;"
    "                g.CompositingQuality = CompositingQuality.HighQuality;"
    "                g.TextRenderingHint = TextRenderingHint.AntiAlias;"
    "                Dibujar(root, g, new Estilo());"
    "            }"
    "            if (jpg)"
    "            {"
    "                ImageCodecInfo enc = null;"
    "                foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())"
    "                    if (c.MimeType == \"image/jpeg\") enc = c;"
    "                using (EncoderParameters ep = new EncoderParameters(1))"
    "                {"
    "                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Max(30, Math.Min(100, calidad)));"
    "                    using (Bitmap b24 = new Bitmap(pw, ph, PixelFormat.Format24bppRgb))"
    "                    {"
    "                        b24.SetResolution(dpi, dpi);"
    "                        using (Graphics g2 = Graphics.FromImage(b24)) { g2.Clear(Color.White); g2.DrawImageUnscaled(bmp, 0, 0); }"
    "                        b24.Save(sal, enc, ep);"
    "                    }"
    "                }"
    "            }"
    "            else"
    "                bmp.Save(sal, ImageFormat.Png);"
    "        }"
    "        return \"\";"
    "    }"
    ""
    "    static void Dibujar(XmlElement padre, Graphics g, Estilo st)"
    "    {"
    "        foreach (XmlNode n in padre.ChildNodes)"
    "        {"
    "            XmlElement e = n as XmlElement;"
    "            if (e == null) continue;"
    "            Estilo s = st.Con(e);"
    "            switch (e.LocalName)"
    "            {"
    "                case \"defs\":"
    "                    foreach (XmlNode cn in e.ChildNodes)"
    "                    {"
    "                        XmlElement cp = cn as XmlElement;"
    "                        if (cp == null || cp.LocalName != \"clipPath\") continue;"
    "                        GraphicsPath gp = new GraphicsPath(FillMode.Winding);"
    "                        foreach (XmlNode pn in cp.ChildNodes)"
    "                        {"
    "                            XmlElement pe = pn as XmlElement;"
    "                            if (pe != null && pe.LocalName == \"path\")"
    "                                gp.AddPath(Trayectoria(pe.GetAttribute(\"d\")), false);"
    "                        }"
    "                        clips[cp.GetAttribute(\"id\")] = gp;"
    "                    }"
    "                    break;"
    "                case \"g\":"
    "                case \"svg\":"
    "                    {"
    "                        GraphicsState gs = g.Save();"
    "                        string cl = A(e, \"clip-path\");"
    "                        if (cl != null)"
    "                        {"
    "                            Match m = Regex.Match(cl, @\"url\\(\\s*#([^)\\s]+)\\s*\\)\");"
    "                            if (m.Success && clips.ContainsKey(m.Groups[1].Value))"
    "                                g.SetClip(clips[m.Groups[1].Value], CombineMode.Intersect);"
    "                        }"
    "                        Dibujar(e, g, s);"
    "                        g.Restore(gs);"
    "                    }"
    "                    break;"
    "                case \"path\":"
    "                    using (GraphicsPath p = Trayectoria(e.GetAttribute(\"d\"))) Pintar(g, p, s);"
    "                    break;"
    "                case \"circle\":"
    "                    {"
    "                        float cx = Num(e.GetAttribute(\"cx\")), cy = Num(e.GetAttribute(\"cy\")), r = Num(e.GetAttribute(\"r\"));"
    "                        if (r > 0)"
    "                            using (GraphicsPath p = new GraphicsPath())"
    "                            {"
    "                                p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);"
    "                                Pintar(g, p, s);"
    "                            }"
    "                    }"
    "                    break;"
    "                case \"text\":"
    "                    Texto(g, e, s);"
    "                    break;"
    "            }"
    "        }"
    "    }"
    ""
    "    static Color Col(string c, float op)"
    "    {"
    "        int a = (int)Math.Round(Math.Max(0f, Math.Min(1f, op)) * 255);"
    "        c = c.Trim();"
    "        if (c.StartsWith(\"#\"))"
    "        {"
    "            string hx = c.Substring(1);"
    "            if (hx.Length == 3) hx = \"\" + hx[0] + hx[0] + hx[1] + hx[1] + hx[2] + hx[2];"
    "            int v = int.Parse(hx.Substring(0, 6), NumberStyles.HexNumber);"
    "            return Color.FromArgb(a, (v >> 16) & 255, (v >> 8) & 255, v & 255);"
    "        }"
    "        Color k = Color.FromName(c);"
    "        return Color.FromArgb(a, k.R, k.G, k.B);"
    "    }"
    ""
    "    static bool Hay(string c) { return c != null && c != \"none\" && c != \"transparent\"; }"
    ""
    "    static void Pintar(Graphics g, GraphicsPath p, Estilo s)"
    "    {"
    "        if (p.PointCount == 0) return;"
    "        if (Hay(s.Fill) && s.FillOp > 0)"
    "        {"
    "            p.FillMode = s.FillRule == \"evenodd\" ? FillMode.Alternate : FillMode.Winding;"
    "            using (SolidBrush b = new SolidBrush(Col(s.Fill, s.FillOp))) g.FillPath(b, p);"
    "        }"
    "        if (Hay(s.Stroke) && s.StrokeOp > 0 && s.StrokeWidth > 0)"
    "        {"
    "            using (Pen pen = new Pen(Col(s.Stroke, s.StrokeOp), s.StrokeWidth))"
    "            {"
    "                LineCap lc = s.Cap == \"round\" ? LineCap.Round : (s.Cap == \"square\" ? LineCap.Square : LineCap.Flat);"
    "                pen.StartCap = lc; pen.EndCap = lc;"
    "                pen.LineJoin = s.Join == \"round\" ? LineJoin.Round : (s.Join == \"bevel\" ? LineJoin.Bevel : LineJoin.MiterClipped);"
    "                if (s.Dash != \"none\")"
    "                {"
    "                    List<float> d = new List<float>();"
    "                    foreach (string t in s.Dash.Split(new char[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))"
    "                        d.Add(Math.Max(0.01f, Num(t) / s.StrokeWidth));"
    "                    if (d.Count % 2 == 1) d.AddRange(d.ToArray());"
    "                    if (d.Count >= 2)"
    "                    {"
    "                        pen.DashPattern = d.ToArray();"
    "                        pen.DashCap = s.Cap == \"round\" ? DashCap.Round : DashCap.Flat;"
    "                    }"
    "                }"
    "                g.DrawPath(pen, p);"
    "            }"
    "        }"
    "    }"
    ""
    "    // ---- trayectorias: M L H V C A Z (absolutos y relativos)"
    "    static GraphicsPath Trayectoria(string d)"
    "    {"
    "        GraphicsPath p = new GraphicsPath(FillMode.Winding);"
    "        if (string.IsNullOrEmpty(d)) return p;"
    "        MatchCollection tk = Regex.Matches(d, @\"[A-Za-z]|[-+]?(\\d+\\.?\\d*|\\.\\d+)([eE][-+]?\\d+)?\");"
    "        int i = 0;"
    "        char cmd = ' ';"
    "        PointF cur = new PointF(0, 0), ini = cur;"
    "        bool abierta = false;"
    "        while (i < tk.Count)"
    "        {"
    "            string t = tk[i].Value;"
    "            if (char.IsLetter(t[0])) { cmd = t[0]; i++; if (cmd == 'Z' || cmd == 'z') { if (abierta) p.CloseFigure(); cur = ini; abierta = false; } continue; }"
    "            bool rel = char.IsLower(cmd);"
    "            float ox = rel ? cur.X : 0f, oy = rel ? cur.Y : 0f;"
    "            switch (char.ToUpper(cmd))"
    "            {"
    "                case 'M':"
    "                    {"
    "                        PointF q = new PointF(ox + F(tk, i), oy + F(tk, i + 1)); i += 2;"
    "                        p.StartFigure(); cur = ini = q; abierta = true;"
    "                        cmd = rel ? 'l' : 'L';          // pares siguientes = lineas"
    "                    }"
    "                    break;"
    "                case 'L':"
    "                    {"
    "                        PointF q = new PointF(ox + F(tk, i), oy + F(tk, i + 1)); i += 2;"
    "                        p.AddLine(cur, q); cur = q;"
    "                    }"
    "                    break;"
    "                case 'H':"
    "                    { PointF q = new PointF(ox + F(tk, i), cur.Y); i += 1; p.AddLine(cur, q); cur = q; }"
    "                    break;"
    "                case 'V':"
    "                    { PointF q = new PointF(cur.X, oy + F(tk, i)); i += 1; p.AddLine(cur, q); cur = q; }"
    "                    break;"
    "                case 'C':"
    "                    {"
    "                        PointF c1 = new PointF(ox + F(tk, i), oy + F(tk, i + 1));"
    "                        PointF c2 = new PointF(ox + F(tk, i + 2), oy + F(tk, i + 3));"
    "                        PointF q = new PointF(ox + F(tk, i + 4), oy + F(tk, i + 5)); i += 6;"
    "                        p.AddBezier(cur, c1, c2, q); cur = q;"
    "                    }"
    "                    break;"
    "                case 'A':"
    "                    {"
    "                        float rx = F(tk, i), ry = F(tk, i + 1), fi = F(tk, i + 2);"
    "                        bool grande = F(tk, i + 3) != 0, horario = F(tk, i + 4) != 0;"
    "                        PointF q = new PointF(ox + F(tk, i + 5), oy + F(tk, i + 6)); i += 7;"
    "                        Arco(p, cur, q, rx, ry, fi, grande, horario); cur = q;"
    "                    }"
    "                    break;"
    "                default:"
    "                    i++;"
    "                    break;"
    "            }"
    "        }"
    "        return p;"
    "    }"
    ""
    "    static float F(MatchCollection tk, int i)"
    "    {"
    "        return i < tk.Count ? float.Parse(tk[i].Value, IC) : 0f;"
    "    }"
    ""
    "    // Arco SVG (forma de extremos) -> curvas de Bezier (SVG 1.1, apendice F.6.5)"
    "    static void Arco(GraphicsPath p, PointF a, PointF b, double rx, double ry, double fiGrados, bool grande, bool horario)"
    "    {"
    "        rx = Math.Abs(rx); ry = Math.Abs(ry);"
    "        if (rx < 1e-9 || ry < 1e-9 || (Math.Abs(a.X - b.X) < 1e-6 && Math.Abs(a.Y - b.Y) < 1e-6))"
    "        { p.AddLine(a, b); return; }"
    "        double fi = fiGrados * Math.PI / 180, cf = Math.Cos(fi), sf = Math.Sin(fi);"
    "        double dx = (a.X - b.X) / 2.0, dy = (a.Y - b.Y) / 2.0;"
    "        double x1 = cf * dx + sf * dy, y1 = -sf * dx + cf * dy;"
    "        double lam = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);"
    "        if (lam > 1) { double k = Math.Sqrt(lam); rx *= k; ry *= k; }"
    "        double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;"
    "        double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;"
    "        double co = den > 0 ? Math.Sqrt(Math.Max(0, num / den)) : 0;"
    "        if (grande == horario) co = -co;"
    "        double cx1 = co * rx * y1 / ry, cy1 = -co * ry * x1 / rx;"
    "        double cx = cf * cx1 - sf * cy1 + (a.X + b.X) / 2.0, cy = sf * cx1 + cf * cy1 + (a.Y + b.Y) / 2.0;"
    "        double t1 = Math.Atan2((y1 - cy1) / ry, (x1 - cx1) / rx);"
    "        double t2 = Math.Atan2((-y1 - cy1) / ry, (-x1 - cx1) / rx);"
    "        double dt = t2 - t1;"
    "        if (horario && dt < 0) dt += 2 * Math.PI;"
    "        else if (!horario && dt > 0) dt -= 2 * Math.PI;"
    "        int n = (int)Math.Ceiling(Math.Abs(dt) / (Math.PI / 2) - 1e-9);"
    "        if (n < 1) n = 1;"
    "        double paso = dt / n, k4 = 4.0 / 3.0 * Math.Tan(paso / 4);"
    "        PointF ant = a;"
    "        for (int j = 0; j < n; j++)"
    "        {"
    "            double ta = t1 + j * paso, tb = ta + paso;"
    "            double ca = Math.Cos(ta), sa = Math.Sin(ta), cb = Math.Cos(tb), sb = Math.Sin(tb);"
    "            PointF c1 = Pt(cx, cy, rx, ry, cf, sf, ca - k4 * sa, sa + k4 * ca);"
    "            PointF c2 = Pt(cx, cy, rx, ry, cf, sf, cb + k4 * sb, sb - k4 * cb);"
    "            PointF fin = (j == n - 1) ? b : Pt(cx, cy, rx, ry, cf, sf, cb, sb);"
    "            p.AddBezier(ant, c1, c2, fin);"
    "            ant = fin;"
    "        }"
    "    }"
    ""
    "    static PointF Pt(double cx, double cy, double rx, double ry, double cf, double sf, double u, double v)"
    "    {"
    "        double x = rx * u, y = ry * v;"
    "        return new PointF((float)(cx + cf * x - sf * y), (float)(cy + sf * x + cf * y));"
    "    }"
    ""
    "    // ---- textos: transform (translate rotate skewX scale), anclaje, textLength"
    "    static Matrix Transformacion(string t)"
    "    {"
    "        Matrix m = new Matrix();"
    "        if (string.IsNullOrEmpty(t)) return m;"
    "        foreach (Match f in Regex.Matches(t, @\"(\\w+)\\s*\\(([^)]*)\\)\"))"
    "        {"
    "            List<float> a = new List<float>();"
    "            foreach (Match nm in Regex.Matches(f.Groups[2].Value, @\"[-+]?(\\d+\\.?\\d*|\\.\\d+)([eE][-+]?\\d+)?\"))"
    "                a.Add(float.Parse(nm.Value, IC));"
    "            switch (f.Groups[1].Value)"
    "            {"
    "                case \"translate\": m.Translate(a.Count > 0 ? a[0] : 0, a.Count > 1 ? a[1] : 0); break;"
    "                case \"rotate\": if (a.Count > 0) m.Rotate(a[0]); break;"
    "                case \"skewX\": if (a.Count > 0) m.Shear((float)Math.Tan(a[0] * Math.PI / 180), 0); break;"
    "                case \"skewY\": if (a.Count > 0) m.Shear(0, (float)Math.Tan(a[0] * Math.PI / 180)); break;"
    "                case \"scale\": if (a.Count > 0) m.Scale(a[0], a.Count > 1 ? a[1] : a[0]); break;"
    "                case \"matrix\": if (a.Count == 6) m.Multiply(new Matrix(a[0], a[1], a[2], a[3], a[4], a[5])); break;"
    "            }"
    "        }"
    "        return m;"
    "    }"
    ""
    "    static void Texto(Graphics g, XmlElement e, Estilo s)"
    "    {"
    "        string txt = e.InnerText;"
    "        if (string.IsNullOrEmpty(txt) || !Hay(s.Fill) || s.FontSize <= 0) return;"
    "        FontStyle fs = FontStyle.Regular;"
    "        if (s.Weight == \"bold\" || Num(s.Weight) >= 600) fs |= FontStyle.Bold;"
    "        if (s.Style == \"italic\" || s.Style == \"oblique\") fs |= FontStyle.Italic;"
    "        FontFamily ff;"
    "        try { ff = new FontFamily(s.Font); } catch { ff = new FontFamily(\"Arial\"); }"
    "        if (!ff.IsStyleAvailable(fs)) fs = FontStyle.Regular;"
    "        float asc = s.FontSize * ff.GetCellAscent(fs) / ff.GetEmHeight(fs);"
    "        float x = Num(e.GetAttribute(\"x\")), y = Num(e.GetAttribute(\"y\"));"
    ""
    "        using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())"
    "        using (Font fuente = new Font(ff, s.FontSize, fs, GraphicsUnit.World))"
    "        using (SolidBrush br = new SolidBrush(Col(s.Fill, s.FillOp)))"
    "        using (Matrix m = Transformacion(A(e, \"transform\")))"
    "        {"
    "            sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;"
    "            GraphicsState gs = g.Save();"
    "            g.MultiplyTransform(m);"
    "            float ancho = g.MeasureString(txt, fuente, PointF.Empty, sf).Width;"
    "            float sx = 1f, dx = 0f;"
    "            float largo = Num(A(e, \"textLength\"));"
    "            if (largo > 0 && ancho > 0) sx = largo / ancho;"
    "            else if (s.Anchor == \"middle\") dx = -ancho / 2;"
    "            else if (s.Anchor == \"end\") dx = -ancho;"
    "            g.TranslateTransform(x, y);"
    "            if (sx != 1f) g.ScaleTransform(sx, 1f);"
    "            PointF o = new PointF(dx, -asc);"
    "            if (curvas)"
    "                using (GraphicsPath gp = new GraphicsPath())"
    "                {"
    "                    gp.AddString(txt, ff, (int)fs, s.FontSize, o, sf);"
    "                    g.FillPath(br, gp);"
    "                }"
    "            else"
    "                g.DrawString(txt, fuente, br, o, sf);"
    "            g.Restore(gs);"
    "        }"
    "        ff.Dispose();"
    "    }"
    "}"
    "'@"
    ""
    "function Cargar-Conversor {"
    "    if ('SvgAEmf' -as [type]) { return }"
    "    $dir = Join-Path $env:LOCALAPPDATA 'ExportarImagen'"
    "    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }"
    "    # se compila una vez y se reutiliza (el hash del codigo va en el nombre)"
    "    $sha = [Security.Cryptography.SHA1]::Create()"
    "    $hash = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($cs)))).Replace('-', '').Substring(0, 12)"
    "    $dll = Join-Path $dir \"SvgAEmf_$hash.dll\""
    "    if (-not (Test-Path $dll)) {"
    "        Get-ChildItem $dir -Filter 'SvgAEmf_*.dll' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue"
    "        Add-Type -TypeDefinition $cs -ReferencedAssemblies System.Drawing, System.Xml -OutputAssembly $dll -OutputType Library"
    "    }"
    "    Add-Type -Path $dll"
    "}"
    ""
    "function Con-Navegador {"
    "    $nav = @(\"${env:ProgramFiles(x86)}\\Microsoft\\Edge\\Application\\msedge.exe\","
    "             \"$env:ProgramFiles\\Microsoft\\Edge\\Application\\msedge.exe\","
    "             \"$env:ProgramFiles\\Google\\Chrome\\Application\\chrome.exe\","
    "             \"${env:ProgramFiles(x86)}\\Google\\Chrome\\Application\\chrome.exe\","
    "             \"$env:LOCALAPPDATA\\Google\\Chrome\\Application\\chrome.exe\") |"
    "           Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1"
    "    if (-not $nav) { throw 'no se encontro Microsoft Edge ni Google Chrome' }"
    "    $inv = [Globalization.CultureInfo]::InvariantCulture"
    "    $f = [string]::Format($inv, \"{0:0.####}\", $dpi / 96.0)"
    "    $tmpDir = Join-Path $env:TEMP (\"eim_\" + [guid]::NewGuid().ToString(\"N\"))"
    "    $jpg = ($fmt -eq 'jpg')"
    "    if ($jpg) { $png = \"$tmpDir.png\" } else { $png = $out }"
    "    $uri = ([uri]$svg).AbsoluteUri"
    "    $a = @(\"--headless=new\", \"--disable-gpu\", \"--hide-scrollbars\", \"--no-first-run\","
    "           \"--no-default-browser-check\", \"--disable-extensions\","
    "           \"--user-data-dir=`\"$tmpDir`\"\", \"--default-background-color=00000000\","
    "           \"--force-device-scale-factor=$f\", \"--window-size=$w,$h\","
    "           \"--screenshot=`\"$png`\"\", \"`\"$uri`\"\")"
    "    $p = Start-Process -FilePath $nav -ArgumentList $a -PassThru -WindowStyle Hidden"
    "    if (-not $p.WaitForExit(60000)) { try { $p.Kill() } catch {} }"
    "    for ($i = 0; $i -lt 40 -and -not (Test-Path $png); $i++) { Start-Sleep -Milliseconds 250 }"
    "    Remove-Item $tmpDir -Recurse -Force -ErrorAction SilentlyContinue"
    "    if (-not (Test-Path $png)) { throw 'el navegador no genero la imagen' }"
    "    Add-Type -AssemblyName System.Drawing"
    "    $bytes = [IO.File]::ReadAllBytes($png)"
    "    $ms = New-Object IO.MemoryStream(, $bytes)"
    "    $img = [Drawing.Image]::FromStream($ms)"
    "    if ($jpg) {"
    "        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)"
    "        $g = [Drawing.Graphics]::FromImage($bmp); $g.Clear([Drawing.Color]::White)"
    "    } else {"
    "        $bmp = New-Object Drawing.Bitmap($img.Width, $img.Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)"
    "        $g = [Drawing.Graphics]::FromImage($bmp)"
    "    }"
    "    $g.DrawImage($img, 0, 0, $img.Width, $img.Height)"
    "    $g.Dispose(); $img.Dispose(); $ms.Dispose()"
    "    $bmp.SetResolution($dpi, $dpi)"
    "    if ($jpg) {"
    "        $enc = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq 'image/jpeg' }"
    "        $ep = New-Object Drawing.Imaging.EncoderParameters(1)"
    "        $ep.Param[0] = New-Object Drawing.Imaging.EncoderParameter([Drawing.Imaging.Encoder]::Quality, [long][Math]::Max(30, [Math]::Min(100, $q)))"
    "        $bmp.Save($out, $enc, $ep)"
    "        Remove-Item $png -Force -ErrorAction SilentlyContinue"
    "    } else {"
    "        $bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)"
    "    }"
    "    $bmp.Dispose()"
    "}"
    ""
    "# Envia la imagen al Excel abierto. Reintenta unos segundos si Excel esta ocupado."
    "function Enviar-Excel {"
    "    try { $xl = [Runtime.InteropServices.Marshal]::GetActiveObject('Excel.Application') }"
    "    catch { return 'Excel: no esta abierto; la imagen solo se guardo como archivo.' }"
    "    try {"
    "        for ($i = 0; $i -lt 40; $i++) {"
    "            try {"
    "                if ($excel -eq 'Macro') {"
    "                    $r = $xl.Run($macro, $out, [double]$w, [double]$h, $dwg)"
    "                    if ($r) { return \"Excel: macro ${macro}: $r\" } else { return \"Excel: macro $macro ejecutada\" }"
    "                } else {"
    "                    $hoja = $xl.ActiveSheet; $c = $xl.ActiveCell"
    "                    $s = $hoja.Shapes.AddPicture($out, 0, -1, $c.Left, $c.Top, -1, -1)"
    "                    try { $s.Name = [IO.Path]::GetFileNameWithoutExtension($out) } catch {}"
    "                    return ('Excel: imagen insertada en ' + $hoja.Name + ' > ' + ($c.Address() -replace '\\$', ''))"
    "                }"
    "            } catch [Runtime.InteropServices.COMException] {"
    "                # ocupado: editando una celda, cuadro abierto u otra macro en curso"
    "                $hr = $_.Exception.HResult"
    "                if ($hr -eq -2147418111 -or $hr -eq -2147417846 -or $hr -eq -2146777998) {"
    "                    Start-Sleep -Milliseconds 250; continue"
    "                }"
    "                throw"
    "            }"
    "        }"
    "        throw 'Excel esta ocupado (pulse Esc en Excel y use EXPIMGEXCEL)'"
    "    } finally {"
    "        [void][Runtime.InteropServices.Marshal]::ReleaseComObject($xl)"
    "    }"
    "}"
    ""
    "$codigo = 0"
    "try {"
    "    if (Test-Path $out) { Remove-Item $out -Force }"
    "    if ($fmt -eq 'emf') {"
    "        Cargar-Conversor"
    "        $r = [SvgAEmf]::Convertir($svg, $out, ($emfTipo -ne 'clasico'), ($emfTexto -eq 'curvas'))"
    "        if ($r) { throw $r }"
    "    } elseif ($motor -eq 'navegador') {"
    "        Con-Navegador"
    "    } else {"
    "        Cargar-Conversor"
    "        $r = [SvgAEmf]::Rasterizar($svg, $out, $dpi, ($fmt -eq 'jpg'), $q)"
    "        if ($r) { throw $r }"
    "    }"
    "    if (-not (Test-Path $out)) { $codigo = 3; throw 'no se genero la imagen' }"
    "    $msgs.Add(\"OK $out\")"
    "    $msgs.Add((\"Conversion: {0:0.0} s\" -f $reloj.Elapsed.TotalSeconds))"
    "    if ($tmp -eq 1) { Remove-Item $svg -Force -ErrorAction SilentlyContinue }"
    "} catch {"
    "    if ($codigo -eq 0) { $codigo = 4 }"
    "    if ($tmp -eq 1) { Remove-Item $svg -Force -ErrorAction SilentlyContinue }"
    "    $msgs.Add(\"ERROR $($_.Exception.Message)\")"
    "    try { (\"{0}  {1}`r`n{2}\" -f (Get-Date), $fmt, ($_ | Out-String)) | Set-Content -Path (Join-Path $env:TEMP 'ExportarImagen_error.txt') -Encoding ASCII } catch {}"
    "}"
    ""
    "if ($codigo -eq 0 -and $excel -ne 'No') {"
    "    $t = $reloj.Elapsed.TotalSeconds"
    "    try { $msgs.Add((Enviar-Excel)) }"
    "    catch { $codigo = 5; $msgs.Add(\"ERROR Excel: $($_.Exception.Message)\") }"
    "    $msgs.Add((\"Excel: {0:0.0} s\" -f ($reloj.Elapsed.TotalSeconds - $t)))"
    "}"
    "try { $msgs | Set-Content -Path $estado -Encoding Default } catch {}"
    "if ($codigo -ne 0 -and $aviso -eq 1) {"
    "    try {"
    "        $txt = ($msgs | Where-Object { $_ -like 'ERROR*' }) -join \"`r`n\""
    "        [void](New-Object -ComObject WScript.Shell).Popup(\"No se completo la exportacion:`r`n`r`n$txt`r`n`r`n$out\", 15, 'ExportarImagen', 48)"
    "    } catch {}"
    "}"
    "exit $codigo"
   ))

(setq *EIM:PS1* nil)   ; al recargar se vuelve a escribir el conversor
(princ "\nExportarImagen v1.2 cargado. EXPIMG = marco / captura, EXPIMGMARCO = marco nuevo, EXPIMGCFG = configurar, EXPIMGEXCEL = reenviar a Excel, EXPIMGDIAG = diagnostico")
(princ)
