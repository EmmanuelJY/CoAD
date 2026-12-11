;;; ==========================================================================
;;; ExportarSVG.lsp  (v8)
;;; Comandos: SVGSEL (alias EXPSVG), SVGMARCO, SVGOPC, SVGDIAG
;;;
;;;   Exporta a SVG vectorial (Excel / Word / PowerPoint: Insertar > Imagenes)
;;;   lo que se ve dentro de un marco.
;;;
;;;   Flujo:  SVGSEL -> dos esquinas -> [editar el marco] -> ENTER = captura
;;;   1. SVGSEL sin marco: se piden dos esquinas, como la seleccion de AutoCAD:
;;;        izquierda -> derecha = VENTANA (marco azul): objetos completos dentro
;;;        derecha -> izquierda = CRUCE   (marco verde): dentro o que tocan
;;;      Queda una polilinea en la capa SVG-MARCO (no se imprime). Se puede
;;;      editar con pinzamientos, agregar vertices o arcos, o cambiarle el
;;;      color (verde = cruce, azul = ventana).
;;;   2. ENTER (repite SVGSEL): con marco existente captura directamente y
;;;      despues BORRA el marco (el siguiente SVGSEL vuelve a pedir uno).
;;;      La forma del marco recorta la imagen y selecciona los objetos.
;;;   3. Tamano = el del marco en pantalla con el zoom actual (1 px = 1 px).
;;;      El archivo se guarda junto al DWG como <dwg>_cap_01.svg/.png, _02...
;;;      Formato SVG, PNG (alta resolucion, transparente) o Ambos. El PNG se
;;;      genera con Edge/Chrome mediante ExportarPNG.ps1 (junto al LISP).
;;;   4. Envio a Excel (si esta abierto), opcion Excel:
;;;        Insertar = en la hoja activa, en la celda activa, del libro activo.
;;;        Macro    = llama a una macro de Excel (Application.Run) con
;;;                   (ruta, ancho_px, alto_px, dwg); ver ModuloSVG.bas.
;;;        No       = solo se guarda el archivo.
;;;      SVGEXCEL repite el envio de la ultima captura.
;;;   SVGMARCO = marco nuevo.  SVGOPC = cambiar Modo/Fondo/Grosor/Excel.
;;;   SVGDIAG  = informe de objetos (datos DXF + SVG generado) para depurar.
;;;
;;;   Opciones (al pedir la primera esquina o con SVGOPC): Modo / Fondo / Grosor
;;;       Modo Original  = colores tal cual (el color 7 sale negro).
;;;       Modo Contraste = oscurece los colores muy claros (amarillo, cian,
;;;                        blanco, grises claros...) conservando el tono.
;;;       Modo Negro     = monocromo: trazos y textos negros, rellenos grises.
;;;       Fondo Transparente / Blanco.
;;;       Grosor Reales (grosores de AutoCAD en mm) / Uniforme.
;;;   Respeta color, tipo de linea, grosor y transparencia (de objeto y de
;;;   capa, ByLayer y ByBlock dentro de bloques).
;;;
;;;   El dibujo NO se modifica: bloques, cotas, MTEXT, sombreados con patron,
;;;   objetos de Civil 3D, etc. se descomponen en COPIAS temporales que se
;;;   borran al terminar. Si un objeto falla, se omite y se informa al final
;;;   (tipo y motivo); el resto se exporta igual.
;;;
;;; Soporta: LINE, LWPOLYLINE (con arcos y ancho), POLYLINE 2D/3D, ARC,
;;;   CIRCLE, ELLIPSE, SPLINE, TEXT, MTEXT, ATTRIB, HATCH (solido, degradado
;;;   y patron), SOLID, TRACE, 3DFACE, INSERT (anidados), DIMENSION, LEADER,
;;;   MLEADER, TABLE, REGION y cualquier objeto que se pueda descomponer.
;;; No exporta: POINT, XLINE, RAY, IMAGE, WIPEOUT, OLE, solidos 3D, xrefs.
;;;
;;; v8: cuadro de configuracion (SVGOPC / opcion Configurar), salida JPEG,
;;;     carpeta de salida, conservar SVG opcional.
;;; v7: formato PNG (o SVG + PNG) a la resolucion elegida, via ExportarPNG.ps1.
;;; v6: modo Macro: envia ruta y tamano a una macro de Excel (Application.Run).
;;; v5: inserta la imagen en la celda activa de Excel (opcion Excel, SVGEXCEL).
;;; v4.1: el marco se borra despues de exportar.
;;; v4: respeta el orden de visualizacion (DRAWORDER); el marco nuevo queda
;;;     seleccionado con pinzamientos.
;;; v3: marco editable (polilinea), captura con ENTER, SVGDIAG.
;;; v2: marco de recorte por ventana/cruce, tamano segun pantalla, lectura
;;;     robusta de sombreados, transparencia ByLayer corregida, errores por
;;;     objeto informados sin detener el comando.
;;; ==========================================================================

(vl-load-com)

;;; --- Parametros ----------------------------------------------------------
(setq *ESV:PPP*       96.0)    ; px por pulgada con que Office lee el SVG
(setq *ESV:LW_MIN*    0.10)    ; grosor minimo de linea (mm)
(setq *ESV:LW_UNIF*   0.18)    ; grosor de linea en modo "Uniforme" (mm)
(setq *ESV:LUM_LIM*   0.60)    ; Contraste: trazos/textos con luminancia > esto...
(setq *ESV:LUM_OBJ*   0.40)    ;   ...se oscurecen hasta esta luminancia (0-1)
(setq *ESV:LUMR_LIM*  0.85)    ; Contraste: rellenos con luminancia > esto...
(setq *ESV:LUMR_OBJ*  0.70)    ;   ...se oscurecen hasta esta (rellenos suaves)
(setq *ESV:FUENTE*    "Arial") ; fuente para estilos SHX (romans, simplex...)
(setq *ESV:FUENTE_K*  1.40)    ; tamano de letra SVG = altura del texto x K
(setq *ESV:PASO*      1.0)     ; precision de curvas (px entre puntos)
(setq *ESV:DEC*       2)       ; decimales de las coordenadas (px)
(setq *ESV:PROF_MAX*  15)      ; profundidad maxima de bloques anidados
(setq *ESV:CAPA_MARCO* "SVG-MARCO") ; capa del marco de recorte (no se imprime)

;;; ==========================================================================
;;; Utilidades generales
;;; ==========================================================================

;;; Numero -> texto corto (sin ceros sobrantes)
(defun esv:num (v / s)
  (setq s (rtos v 2 *ESV:DEC*))
  (if (vl-string-search "." s)
    (setq s (vl-string-right-trim "." (vl-string-right-trim "0" s))))
  (if (member s '("" "-" "-0")) (setq s "0"))
  s
)

;;; Coordenadas: WCS -> pantalla (DCS) -> px del SVG (Y hacia abajo).
;;; *ESV:X0* / *ESV:Y1* = esquina superior izquierda del marco en DCS,
;;; *ESV:K* = px por unidad de dibujo (zoom actual).
(defun esv:dcs (p) (trans (if (caddr p) p (list (car p) (cadr p) 0.0)) 0 2))
(defun esv:x (x) (* (- x *ESV:X0*) *ESV:K*))
(defun esv:y (y) (* (- *ESV:Y1* y) *ESV:K*))
(defun esv:p (p / d)
  (setq d (esv:dcs p))
  (strcat (esv:num (esv:x (car d))) "," (esv:num (esv:y (cadr d))))
)
;;; mm -> px
(defun esv:mm (v) (* v (/ *ESV:PPP* 25.4)))

;;; Une una lista larga de textos (por tramos, sin desbordar apply)
(defun esv:une (lst / r tmp n)
  (setq r "")
  (while lst
    (setq tmp nil n 0)
    (while (and lst (< n 200))
      (setq tmp (cons (car lst) tmp) lst (cdr lst) n (1+ n)))
    (setq r (strcat r (apply 'strcat (reverse tmp)))))
  r
)

;;; Punto OCS (2D) de la entidad e -> WCS
(defun esv:ocs (p e elev)
  (if (and p (numberp (car p)) (numberp (cadr p)))
    (trans (list (car p) (cadr p) elev) e 0))
)

;;; T si la extrusion de la entidad apunta a -Z (objeto "espejado")
(defun esv:flip (ed / n)
  (setq n (cdr (assoc 210 ed)))
  (and n (< (caddr n) 0.0))
)

;;; T si la entidad esta en un plano paralelo a XY
(defun esv:plano-p (ed / n)
  (setq n (cdr (assoc 210 ed)))
  (or (null n) (and (< (abs (car n)) 1e-9) (< (abs (cadr n)) 1e-9)))
)

;;; Cuenta objetos omitidos por tipo
(defun esv:omite (tipo / a)
  (if (setq a (assoc tipo *ESV:OMIT*))
    (setq *ESV:OMIT* (subst (cons tipo (1+ (cdr a))) a *ESV:OMIT*))
    (setq *ESV:OMIT* (cons (cons tipo 1) *ESV:OMIT*)))
)

;;; Salida: una sola lista en el orden en que se procesan los objetos, que es
;;; el orden de visualizacion de AutoCAD (DRAWORDER). Asi un sombreado traido
;;; al frente queda encima en el SVG.
(defun esv:add-rel (s) (setq *ESV:L_TR* (cons s *ESV:L_TR*)))
(defun esv:add-tr  (s) (setq *ESV:L_TR* (cons s *ESV:L_TR*)))
(defun esv:add-tx  (s) (setq *ESV:L_TR* (cons s *ESV:L_TR*)))

;;; ==========================================================================
;;; Colores
;;; ==========================================================================

(defun esv:hsv (h s v / i f p q tt)
  (setq h (/ h 60.0) i (fix h) f (- h i) i (rem i 6)
        p (* v (- 1 s)) q (* v (- 1 (* s f))) tt (* v (- 1 (* s (- 1 f)))))
  (mapcar 'fix
    (cond ((= i 0) (list v tt p)) ((= i 1) (list q v p)) ((= i 2) (list p v tt))
          ((= i 3) (list p q v))  ((= i 4) (list tt p v)) (T (list v p q))))
)

;;; Color indice AutoCAD (ACI) -> (R G B). El 7 se toma como negro (papel).
(defun esv:aci->rgb (c / k)
  (cond
    ((= c 1) '(255 0 0))   ((= c 2) '(255 255 0)) ((= c 3) '(0 255 0))
    ((= c 4) '(0 255 255)) ((= c 5) '(0 0 255))   ((= c 6) '(255 0 255))
    ((= c 8) '(128 128 128)) ((= c 9) '(192 192 192))
    ((and (>= c 10) (<= c 249))
     (setq k (- c 10))
     (esv:hsv (* (/ k 10) 15.0)
              (if (= 0 (rem (rem k 10) 2)) 1.0 0.5)
              (nth (/ (rem k 10) 2) '(255.0 204.0 153.0 127.0 76.0))))
    ((and (>= c 250) (<= c 255))
     (setq k (nth (- c 250) '(51 91 132 173 214 255))) (list k k k))
    (T '(0 0 0)))
)

;;; Color verdadero (codigo 420) -> (R G B)
(defun esv:tc->rgb (c)
  (list (logand (lsh c -16) 255) (logand (lsh c -8) 255) (logand c 255))
)

(defun esv:hex2 (n / d)
  (setq d "0123456789abcdef" n (max 0 (min 255 (fix n))))
  (strcat (substr d (1+ (/ n 16)) 1) (substr d (1+ (rem n 16)) 1))
)
(defun esv:hex (rgb) (strcat "#" (esv:hex2 (car rgb)) (esv:hex2 (cadr rgb)) (esv:hex2 (caddr rgb))))

;;; Aplica el modo de color. relleno = T para rellenos de sombreado.
(defun esv:ajusta (rgb relleno / r g b l lim obj f)
  (setq r (car rgb) g (cadr rgb) b (caddr rgb)
        l (/ (+ (* 0.2126 r) (* 0.7152 g) (* 0.0722 b)) 255.0))
  (cond
    ((= *ESV:MODO* "Original") rgb)
    ((= *ESV:MODO* "Negro")
     (if relleno
       (progn (setq l (fix (+ 0.5 (* l 255.0)))) (list l l l))
       '(0 0 0)))
    (T                                            ; Contraste
     (setq lim (if relleno *ESV:LUMR_LIM* *ESV:LUM_LIM*)
           obj (if relleno *ESV:LUMR_OBJ* *ESV:LUM_OBJ*))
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

(defun esv:lwdef () (/ (getvar "LWDEFAULT") 100.0))

;;; Datos de capa (cacheados): (rgb tipolinea grosor opacidad visible)
(defun esv:capa (nom / r en ed c tc lw x tr)
  (cond
    ((cdr (assoc (strcase nom) *ESV:CAPAS*)))
    (T
     (if (setq en (tblobjname "LAYER" nom))
       (progn
         (setq ed (entget en '("AcCmTransparency"))
               c  (cond ((cdr (assoc 62 ed))) (7))
               tc (cdr (assoc 420 ed))
               lw (cdr (assoc 370 ed))
               x  (cdr (assoc "AcCmTransparency" (cdr (assoc -3 ed))))
               tr (cdr (assoc 1071 x)))
         (setq r (list (if tc (esv:tc->rgb tc) (esv:aci->rgb (abs c)))
                       (cond ((cdr (assoc 6 ed))) ("CONTINUOUS"))
                       (if (or (null lw) (< lw 0)) (esv:lwdef) (/ lw 100.0))
                       (if (and (numberp tr) (/= 0 (logand tr 33554432)))
                         (max 0.05 (/ (logand tr 255) 255.0)) 1.0)
                       (and (> c 0) (= 0 (logand (cdr (assoc 70 ed)) 1))))))
       (setq r (list '(0 0 0) "CONTINUOUS" (esv:lwdef) 1.0 T)))
     (setq *ESV:CAPAS* (cons (cons (strcase nom) r) *ESV:CAPAS*))
     r))
)

;;; Propiedades efectivas de una entidad:
;;; (capa rgb tipolinea grosor_mm opacidad escala_tipolinea)
;;; ctx = propiedades del bloque padre (nil en el nivel superior)
(defun esv:props (ed ctx capa efl / c62 c420 rgb lt lw v op)
  (setq c62 (cdr (assoc 62 ed)) c420 (cdr (assoc 420 ed)))
  (setq rgb (cond (c420 (esv:tc->rgb c420))
                  ((or (null c62) (= c62 256)) (car capa))
                  ((= c62 0) (if ctx (nth 1 ctx) '(0 0 0)))
                  (T (esv:aci->rgb (abs c62)))))
  (setq lt (cdr (assoc 6 ed)))
  (setq lt (cond ((or (null lt) (= (strcase lt) "BYLAYER")) (cadr capa))
                 ((= (strcase lt) "BYBLOCK") (if ctx (nth 2 ctx) "CONTINUOUS"))
                 (T lt)))
  (setq v (cond ((cdr (assoc 370 ed))) (-1)))
  (setq lw (cond ((= v -1) (nth 2 capa))
                 ((= v -2) (if ctx (nth 3 ctx) (esv:lwdef)))
                 ((= v -3) (esv:lwdef))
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
(defun esv:ltpat (lt / a ed)
  (if (setq a (assoc (strcase lt) *ESV:LTS*))
    (cdr a)
    (progn
      (setq ed (tblsearch "LTYPE" lt)
            a  (mapcar 'cdr (vl-remove-if-not '(lambda (x) (= (car x) 49)) ed)))
      (setq *ESV:LTS* (cons (cons (strcase lt) a) *ESV:LTS*))
      a))
)

;;; stroke-dasharray en mm (nil = continua)
(defun esv:dash (lt ltsc lw / pat f tot lst)
  (if (or (null lt) (wcmatch (strcase lt) "CONTINUOUS,BYLAYER,BYBLOCK"))
    nil
    (progn
      (setq pat (esv:ltpat lt))
      (if (and pat (< (car pat) 0.0) (vl-some '(lambda (v) (>= v 0.0)) pat))
        (setq pat (append (cdr pat) (list (car pat)))))     ; empezar en trazo
      (setq f (* (getvar "LTSCALE") ltsc *ESV:K*) tot 0.0)
      (foreach v pat
        (setq v (* v f) tot (+ tot (abs v)))
        ;; compensa los extremos redondeados de cada trazo
        (setq lst (cons (esv:num (cond ((> v 0.0) (max 0.01 (- v lw)))
                                       ((< v 0.0) (+ (- v) lw))
                                       (T 0.01)))
                        lst)))
      (if (and lst (> tot (* 4.0 lw)))
        (esv:une (cdr (apply 'append (mapcar '(lambda (s) (list " " s)) (reverse lst)))))
        nil)))
)

(defun esv:at-opac (props / o)
  (if (< (nth 4 props) 0.995)
    (progn
      (setq o (rtos (nth 4 props) 2 3))
      (strcat " fill-opacity=\"" o "\" stroke-opacity=\"" o "\""))
    "")
)

;;; Atributos SVG de trazo. ancho = ancho de polilinea en mm (o nil)
(defun esv:at-trazo (props ancho / lw s dash)
  (setq lw (esv:mm (if (= *ESV:GROSOR* "Uniforme") *ESV:LW_UNIF* (max *ESV:LW_MIN* (nth 3 props)))))
  (if (and ancho (> ancho lw)) (setq lw ancho))
  (setq s (strcat " stroke=\"" (esv:hex (esv:ajusta (nth 1 props) nil))
                  "\" stroke-width=\"" (esv:num lw) "\""))
  (if (setq dash (esv:dash (nth 2 props) (nth 5 props) lw))
    (setq s (strcat s " stroke-dasharray=\"" dash "\"")))
  (strcat s (esv:at-opac props))
)

(defun esv:trazo (d props ancho)
  (if (and d (/= d ""))
    (esv:add-tr (strcat "<path d=\"" d "\"" (esv:at-trazo props ancho) "/>")))
)

;;; ==========================================================================
;;; Construccion de trayectorias
;;; ==========================================================================

;;; Polilinea de puntos WCS -> "M..L..[Z]"
(defun esv:d-pts (pts cerr / l)
  (setq l (list (strcat "M" (esv:p (car pts)))))
  (foreach p (cdr pts) (setq l (cons (strcat "L" (esv:p p)) l)))
  (if cerr (setq l (cons "Z" l)))
  (esv:une (reverse l))
)

;;; Polilinea con curvaturas (bulge) -> trayectoria con arcos SVG reales
(defun esv:seg-bulge (p q b flip / ch r)
  (setq ch (distance (list (car p) (cadr p)) (list (car q) (cadr q))))
  (if (or (< (abs b) 1e-9) (< ch 1e-9))
    (strcat "L" (esv:p q))
    (progn
      (setq r (esv:num (/ (* ch (+ 1.0 (* b b)) *ESV:K*) (* 4.0 (abs b)))))
      (strcat "A" r "," r " 0 " (if (> (abs b) 1.0) "1" "0") ","
              (if (eq (> b 0.0) (not flip)) "0" "1") " " (esv:p q))))
)

(defun esv:d-bulge (pts bul cerr flip / l ps bs)
  (setq l (list (strcat "M" (esv:p (car pts)))) ps pts bs bul)
  (while (cdr ps)
    (setq l  (cons (esv:seg-bulge (car ps) (cadr ps) (car bs) flip) l)
          ps (cdr ps) bs (cdr bs)))
  (if cerr
    (setq l (cons "Z" (cons (esv:seg-bulge (car ps) (car pts) (car bs) flip) l))))
  (esv:une (reverse l))
)

;;; Cualquier curva: muestreo por distancia (ELLIPSE, SPLINE, curvas 3D...)
(defun esv:curva (e props / ini fin lon n i l p)
  (setq fin (vlax-curve-getEndParam e)
        lon (vlax-curve-getDistAtParam e fin))
  (if (and lon (> lon 0.0))
    (progn
      (setq n (max 12 (min 1500 (fix (/ (* lon *ESV:K*) *ESV:PASO*)))) i 0)
      (while (<= i n)
        (setq p (if (= i n) (vlax-curve-getEndPoint e)
                    (vlax-curve-getPointAtDist e (* lon (/ i (float n))))))
        (if p (setq l (cons (strcat (if l "L" "M") (esv:p p)) l)))
        (setq i (1+ i)))
      (if (vlax-curve-isClosed e) (setq l (cons "Z" l)))
      (if l (esv:trazo (esv:une (reverse l)) props nil))))
)

;;; ==========================================================================
;;; Entidades simples
;;; ==========================================================================

(defun esv:linea (ed props)
  (esv:trazo (strcat "M" (esv:p (cdr (assoc 10 ed))) "L" (esv:p (cdr (assoc 11 ed)))) props nil)
)

(defun esv:circulo (e ed props / c)
  (setq c (esv:dcs (trans (cdr (assoc 10 ed)) e 0)))
  (esv:add-tr (strcat "<circle cx=\"" (esv:num (esv:x (car c)))
                      "\" cy=\"" (esv:num (esv:y (cadr c)))
                      "\" r=\"" (esv:num (* (cdr (assoc 40 ed)) *ESV:K*)) "\""
                      (esv:at-trazo props nil) "/>"))
)

(defun esv:arco (e ed props / r ang)
  (setq r   (esv:num (* (cdr (assoc 40 ed)) *ESV:K*))
        ang (- (cdr (assoc 51 ed)) (cdr (assoc 50 ed))))
  (while (<= ang 0.0) (setq ang (+ ang (* 2.0 pi))))
  (esv:trazo (strcat "M" (esv:p (vlax-curve-getStartPoint e))
                     "A" r "," r " 0 " (if (> ang pi) "1" "0") "," (if (esv:flip ed) "1" "0")
                     " " (esv:p (vlax-curve-getEndPoint e)))
             props nil)
)

(defun esv:lwpoly (e ed props / elev pts bul w anchos)
  (setq elev (cond ((cdr (assoc 38 ed))) (0.0)))
  (foreach x ed
    (cond
      ((= (car x) 10)
       (setq pts (cons (esv:ocs (cdr x) e elev) pts) bul (cons 0.0 bul)))
      ((= (car x) 42) (setq bul (cons (cdr x) (cdr bul))))
      ((member (car x) '(40 41)) (setq anchos (cons (cdr x) anchos)))))
  ;; ancho: constante (43) o uniforme en todos los vertices
  (setq w (cond ((cdr (assoc 43 ed))) (0.0)))
  (if (and (<= w 0.0) anchos (vl-every '(lambda (a) (equal a (car anchos) 1e-9)) anchos))
    (setq w (car anchos)))
  (if pts
    (esv:trazo (esv:d-bulge (reverse pts) (reverse bul) (= 1 (logand 1 (cdr (assoc 70 ed)))) (esv:flip ed))
               props (if (> w 0.0) (* w *ESV:K*))))
)

(defun esv:poly (e ed props / f v vd pts bul es3d)
  (setq f (cdr (assoc 70 ed)) es3d (/= 0 (logand f 8)))
  (cond
    ((/= 0 (logand f 80))                       ; mallas: descomponer
     (if (null (esv:hijos e props)) (esv:omite "POLYLINE (malla)")))
    ((/= 0 (logand f 6)) (esv:curva e props))   ; polilinea suavizada
    (T
     (setq v (entnext e))
     (while (and v (= "VERTEX" (cdr (assoc 0 (setq vd (entget v))))))
       (if (= 0 (logand (cdr (assoc 70 vd)) 16))
         (setq pts (cons (if es3d (cdr (assoc 10 vd)) (trans (cdr (assoc 10 vd)) e 0)) pts)
               bul (cons (if es3d 0.0 (cond ((cdr (assoc 42 vd))) (0.0))) bul)))
       (setq v (entnext v)))
     (if pts
       (esv:trazo (esv:d-bulge (reverse pts) (reverse bul) (= 1 (logand f 1))
                               (and (not es3d) (esv:flip ed)))
                  props nil))))
)

;;; SOLID / TRACE (puntas de flecha de cotas, rellenos antiguos)
(defun esv:solido (e ed props / pts)
  (setq pts (mapcar '(lambda (c) (trans (cdr (assoc c ed)) e 0)) '(10 11 13 12)))
  (esv:add-tr (strcat "<path d=\"" (esv:d-pts pts T) "\" fill=\""
                      (esv:hex (esv:ajusta (nth 1 props) nil)) "\"" (esv:at-opac props) "/>"))
)

(defun esv:cara3d (ed props)
  (esv:trazo (esv:d-pts (mapcar '(lambda (c) (cdr (assoc c ed))) '(10 11 12 13)) T) props nil)
)

;;; ==========================================================================
;;; Textos
;;; ==========================================================================

;;; Texto AutoCAD -> texto XML (solo ASCII, el resto como &#NNN;)
(defun esv:xml (s / i n c a l t3)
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
  (esv:une (reverse l))
)

;;; Fuente de un estilo de texto: (familia negrita cursiva), cacheada
(defun esv:fuente (est / r o tf b it cs pf ed f)
  (cond
    ((cdr (assoc (strcase est) *ESV:FUENTES*)))
    (T
     (setq tf "" b :vlax-false it :vlax-false)
     (setq o (vl-catch-all-apply 'vla-item (list (vla-get-textstyles *ESV:DOC*) est)))
     (if (not (vl-catch-all-error-p o))
       (vl-catch-all-apply '(lambda () (vla-getfont o 'tf 'b 'it 'cs 'pf))))
     (if (or (/= (type tf) 'STR) (= tf ""))
       (setq ed (tblsearch "STYLE" est)
             f  (cdr (assoc 3 ed))
             tf (if (and f (wcmatch (strcase f) "*.TTF,*.OTF")) (vl-filename-base f) *ESV:FUENTE*)))
     (setq r (list tf (eq b :vlax-true) (eq it :vlax-true)))
     (setq *ESV:FUENTES* (cons (cons (strcase est) r) *ESV:FUENTES*))
     r))
)

;;; TEXT / ATTRIB
(defun esv:texto (e ed tipo props / s h wf rot obl gen hj p10 p11 dir pr pa anc fnt tr extra)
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
         (setq extra (strcat " textLength=\"" (esv:num (* (distance p10 p11) *ESV:K*))
                             "\" lengthAdjust=\"spacingAndGlyphs\""))))
      (setq fnt (esv:fuente (cond ((cdr (assoc 7 ed))) ("Standard"))))
      (setq tr (strcat "translate(" (esv:p pa) ")"))
      ;; giro en pantalla (incluye el giro de la vista / SCP)
      (setq rot (angle '(0.0 0.0) (trans (list (car dir) (cadr dir) 0.0) 0 2 T)))
      (if (and (> rot 1e-9) (< rot (- (* 2.0 pi) 1e-9)))
        (setq tr (strcat tr " rotate(" (esv:num (- (* 180.0 (/ rot pi)))) ")")))
      (if (> (abs obl) 1e-9)
        (setq tr (strcat tr " skewX(" (esv:num (- (* 180.0 (/ obl pi)))) ")")))
      (if (or (not (equal wf 1.0 1e-6)) (/= 0 (logand gen 6)))
        (setq tr (strcat tr " scale(" (esv:num (* wf (if (/= 0 (logand gen 2)) -1.0 1.0)))
                         "," (if (/= 0 (logand gen 4)) "-1" "1") ")")))
      (esv:add-tx
        (strcat "<text transform=\"" tr "\" font-family=\"" (esv:xml (car fnt))
                "\" font-size=\"" (esv:num (* h *ESV:K* *ESV:FUENTE_K*))
                "\" fill=\"" (esv:hex (esv:ajusta (nth 1 props) nil)) "\""
                (if (/= anc "start") (strcat " text-anchor=\"" anc "\"") "")
                (if (cadr fnt) " font-weight=\"bold\"" "")
                (if (caddr fnt) " font-style=\"italic\"" "")
                extra (esv:at-opac props) ">" (esv:xml s) "</text>"))))
)

;;; ==========================================================================
;;; Sombreados (HATCH)
;;; ==========================================================================

;;; Lector secuencial de la lista DXF del sombreado
(defun esv:toma (cod / r)
  (while (and *ESV:CUR* (/= (caar *ESV:CUR*) cod)) (setq *ESV:CUR* (cdr *ESV:CUR*)))
  (setq r (cdar *ESV:CUR*) *ESV:CUR* (cdr *ESV:CUR*))
  r
)
(defun esv:mira () (caar *ESV:CUR*))
;;; Toma el codigo solo si es el siguiente (codigos opcionales)
(defun esv:opc (cod def) (if (= (esv:mira) cod) (esv:toma cod) def))

;;; Angulos (rad) de un arco de borde; los bordes horarios guardan 2pi-angulo.
;;; entget ya devuelve 50/51 en radianes (en el archivo DXF van en grados).
(defun esv:angs (s en ccw rmm / a1 a2 n i l)
  (if (= ccw 0) (setq a1 (- s) a2 (- en)) (setq a1 s a2 en))
  (if (= ccw 0)
    (while (>= a2 a1) (setq a2 (- a2 (* 2.0 pi))))
    (while (<= a2 a1) (setq a2 (+ a2 (* 2.0 pi)))))
  (setq n  (max 6 (min 720 (fix (/ (* (abs (- a2 a1)) rmm) *ESV:PASO*)))) i 0)
  (repeat (1+ n)
    (setq l (cons (+ a1 (* (- a2 a1) (/ i (float n)))) l) i (1+ i)))
  (reverse l)
)

(defun esv:setnth (i lst v / j)
  (setq j -1)
  (mapcar '(lambda (x) (setq j (1+ j)) (if (= j i) v x)) lst)
)

;;; Punto de B-spline (de Boor). cp = puntos homogeneos (x*w y*w w)
(defun esv:deboor (deg kn cp u / k n j r d a i0 den p)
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
      (setq d (esv:setnth j d (mapcar '(lambda (p0 p1) (+ (* (- 1.0 a) p0) (* a p1)))
                                      (nth (1- j) d) (nth j d))))
      (setq j (1- j)))
    (setq r (1+ r)))
  (setq p (nth deg d))
  (if (> (abs (caddr p)) 1e-12) (list (/ (car p) (caddr p)) (/ (cadr p) (caddr p))))
)

;;; Lee un borde (72 = tipo) y devuelve sus puntos WCS
(defun esv:borde (tipo e elev / c r m ratio mn s en ccw deg nk nc kn cp p w u0 u1 ns i l)
  (cond
    ((= tipo 1)                                     ; linea
     (list (esv:ocs (esv:toma 10) e elev) (esv:ocs (esv:toma 11) e elev)))
    ((= tipo 2)                                     ; arco
     (setq c (esv:toma 10) r (esv:toma 40) s (esv:toma 50) en (esv:toma 51) ccw (esv:opc 73 1))
     (mapcar '(lambda (a) (esv:ocs (list (+ (car c) (* r (cos a))) (+ (cadr c) (* r (sin a)))) e elev))
             (esv:angs s en ccw (* r *ESV:K*))))
    ((= tipo 3)                                     ; arco eliptico
     (setq c (esv:toma 10) m (esv:toma 11) ratio (esv:toma 40)
           s (esv:toma 50) en (esv:toma 51) ccw (esv:opc 73 1)
           mn (list (* ratio (- (cadr m))) (* ratio (car m))))
     (mapcar '(lambda (a)
                (esv:ocs (list (+ (car c) (* (car m) (cos a)) (* (car mn) (sin a)))
                               (+ (cadr c) (* (cadr m) (cos a)) (* (cadr mn) (sin a))))
                         e elev))
             (esv:angs s en ccw (* (distance '(0 0) (list (car m) (cadr m))) *ESV:K*))))
    ((= tipo 4)                                     ; spline
     (setq deg (cond ((esv:toma 94)) (3))) (esv:opc 73 0) (esv:opc 74 0)
     (setq nk (cond ((esv:toma 95)) (0)) nc (cond ((esv:toma 96)) (0)))
     (repeat nk (setq kn (cons (esv:toma 40) kn)))
     (repeat nc
       (setq p (esv:toma 10) w (esv:opc 42 1.0))
       (setq cp (cons (list (* (car p) w) (* (cadr p) w) w) cp)))
     (setq kn (reverse kn) cp (reverse cp))
     (if (and (> deg 0) (>= (length kn) (+ nc deg 1)))
       (progn
         (setq u0 (nth deg kn) u1 (nth nc kn) ns (max 16 (min 600 (* nc 12))) i 0)
         (repeat (1+ ns)
           (setq l (cons (esv:ocs (esv:deboor deg kn cp (+ u0 (* (- u1 u0) (/ i (float ns))))) e elev) l)
                 i (1+ i)))
         (reverse l))
       (mapcar '(lambda (q) (esv:ocs (list (/ (car q) (caddr q)) (/ (cadr q) (caddr q))) e elev)) cp)))
    (T nil))
)

;;; Contornos del sombreado -> trayectoria SVG (con islas)
(defun esv:hatch-d (e ed / elev nl flag nv ne pts bul out p)
  (setq elev (cond ((caddr (cdr (assoc 10 ed)))) (0.0))
        nl   (cond ((cdr (assoc 91 ed))) (0))
        *ESV:CUR* (cdr (member (assoc 91 ed) ed)))
  (repeat nl
    (setq flag (cond ((esv:toma 92)) (0)) pts nil bul nil)
    (if (/= 0 (logand flag 2))
      (progn                                         ; contorno tipo polilinea
        (esv:opc 72 0) (esv:opc 73 1)
        (setq nv (cond ((esv:toma 93)) (0)))
        (repeat nv
          (if (setq p (esv:ocs (esv:toma 10) e elev))
            (setq pts (cons p pts)
                  bul (cons (esv:opc 42 0.0) bul)))))  ; bulge solo si viene
      (progn                                         ; contorno por bordes
        (setq ne (cond ((esv:toma 93)) (0)))
        (repeat ne
          (setq pts (append (reverse (vl-remove nil (esv:borde (esv:toma 72) e elev))) pts)))
        (setq bul nil)))
    (if (> (length pts) 1)
      (setq out (cons (if bul
                        (esv:d-bulge (reverse pts) (reverse bul) T (esv:flip ed))
                        (esv:d-pts (reverse pts) T))
                      out))))
  (esv:une (reverse out))
)

(defun esv:hatch-relleno (e ed props / d rgb)
  (setq d (esv:hatch-d e ed))
  (if (/= d "")
    (progn
      (setq rgb (if (and (= 1 (cdr (assoc 450 ed))) (assoc 421 ed))
                  (esv:tc->rgb (cdr (assoc 421 ed)))
                  (nth 1 props)))
      (esv:add-rel (strcat "<path d=\"" d "\" fill=\"" (esv:hex (esv:ajusta rgb T))
                           "\" fill-rule=\"evenodd\"" (esv:at-opac props) "/>"))
      T))
)

(defun esv:hatch (e ed props)
  (cond
    ((or (= 1 (cdr (assoc 70 ed))) (= 1 (cdr (assoc 450 ed))))
     (esv:hatch-relleno e ed props))                 ; solido o degradado
    ((esv:hijos e props))                            ; patron: en lineas
    ;; patron que no genera lineas (area pequena): AutoCAD lo muestra solido
    ((esv:hatch-relleno e ed props))
    (T (esv:omite "HATCH")))
)

;;; ==========================================================================
;;; Descomposicion temporal (bloques, cotas, MTEXT, Civil 3D...)
;;; ==========================================================================

;;; Devuelve la lista de entidades temporales que resultan de descomponer e.
;;; El original no se toca: Explode de ActiveX crea copias; si no se puede,
;;; se copia el objeto y se descompone la copia con el comando EXPLODE.
(defun esv:explota (e / obj res marca copia ce n ed lst)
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
            (progn (esv:borra ce) nil)                ; no se pudo descomponer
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

(defun esv:borra (e)
  (vl-catch-all-apply 'vla-delete (list (vlax-ename->vla-object e)))
)

;;; Procesa el contenido descompuesto de e (props = propiedades de e)
(defun esv:hijos (e props / lst)
  (if (< *ESV:PROF* *ESV:PROF_MAX*)
    (progn
      (setq *ESV:PROF* (1+ *ESV:PROF*)
            lst (esv:explota e))
      (foreach x lst
        (esv:procesa x props)
        (esv:borra x))
      (setq *ESV:PROF* (1- *ESV:PROF*))
      (if lst T nil)))
)

;;; Procesa una entidad capturando cualquier error (se anota y se sigue)
(defun esv:procesa (e ctx / r tipo)
  (setq r (vl-catch-all-apply 'esv:ent (list e ctx)))
  (if (vl-catch-all-error-p r)
    (progn
      (setq tipo (cond ((cdr (assoc 0 (entget e)))) ("?"))
            *ESV:ERR* (1+ *ESV:ERR*))
      (if (< (length *ESV:ERRS*) 8)
        (setq *ESV:ERRS* (cons (strcat tipo ": " (vl-catch-all-error-message r)) *ESV:ERRS*)))))
)

;;; Atributos visibles de un bloque
(defun esv:atributos (e props / n ed)
  (setq n (entnext e))
  (while (and n (= "ATTRIB" (cdr (assoc 0 (setq ed (entget n))))))
    (esv:procesa n props)
    (setq n (entnext n)))
)

;;; ==========================================================================
;;; Despachador
;;; ==========================================================================

(defun esv:ent (e ctx / ed tipo lay efl capa props)
  (setq ed   (entget e)
        tipo (cdr (assoc 0 ed))
        lay  (cdr (assoc 8 ed))
        efl  (if (and ctx (= lay "0")) (car ctx) lay)   ; capa 0 en bloque = capa del bloque
        capa (esv:capa efl))
  (if (and (nth 4 capa) (/= 1 (cdr (assoc 60 ed)))
           (/= (strcase lay) *ESV:CAPA_MARCO*))             ; el marco no se exporta
    (progn
      (setq props (esv:props ed ctx capa efl))
      (cond
        ((= tipo "LINE") (esv:linea ed props))
        ((and (member tipo '("ARC" "CIRCLE" "LWPOLYLINE")) (not (esv:plano-p ed)))
         (esv:curva e props))                           ; inclinado en 3D
        ((= tipo "LWPOLYLINE") (esv:lwpoly e ed props))
        ((= tipo "CIRCLE") (esv:circulo e ed props))
        ((= tipo "ARC") (esv:arco e ed props))
        ((member tipo '("ELLIPSE" "SPLINE")) (esv:curva e props))
        ((= tipo "POLYLINE") (esv:poly e ed props))
        ((member tipo '("TEXT" "ATTRIB")) (esv:texto e ed tipo props))
        ((= tipo "HATCH") (esv:hatch e ed props))
        ((member tipo '("SOLID" "TRACE")) (esv:solido e ed props))
        ((= tipo "3DFACE") (esv:cara3d ed props))
        ((= tipo "INSERT")
         (if (= 1 (cdr (assoc 66 ed))) (esv:atributos e props))
         (if (null (esv:hijos e props)) (esv:omite "INSERT (xref/minsert)")))
        ((member tipo '("ATTDEF" "SEQEND" "VERTEX")) nil)
        ((member tipo '("POINT" "XLINE" "RAY" "IMAGE" "WIPEOUT" "OLE2FRAME" "VIEWPORT"
                        "3DSOLID" "BODY" "SURFACE" "PLANESURFACE" "MESH" "LIGHT"))
         (esv:omite tipo))
        (T                                              ; MTEXT, cotas, tablas, Civil 3D...
         (if (null (esv:hijos e props)) (esv:omite tipo))))))
)

;;; ==========================================================================
;;; Opciones guardadas entre sesiones
;;; ==========================================================================

(defun esv:opt (clave def / v)
  (if (and (setq v (getenv (strcat "ESV_" clave))) (/= v "")) v def)
)
(defun esv:guarda-opt ()
  (setenv "ESV_MODO" *ESV:MODO*)
  (setenv "ESV_FONDO" *ESV:FONDO*)
  (setenv "ESV_GROSOR" *ESV:GROSOR*)
  (setenv "ESV_EXCEL" *ESV:EXCEL*)
  (setenv "ESV_MACRO" *ESV:MACRO*)
  (setenv "ESV_FORMATO" *ESV:FORMATO*)
  (setenv "ESV_DPI" (itoa *ESV:DPI*))
  (setenv "ESV_CALIDAD" (itoa *ESV:CALIDAD*))
  (setenv "ESV_GUARDASVG" *ESV:GUARDASVG*)
  (setenv "ESV_CARPETA" (if (= *ESV:CARPETA* "") " " *ESV:CARPETA*))
)

;;; ==========================================================================
;;; Marco de recorte (polilinea editable en la capa SVG-MARCO)
;;;   azul  (color 5) = VENTANA: solo objetos completamente dentro
;;;   verde (color 3) = CRUCE:   objetos dentro o que tocan el marco
;;; ==========================================================================

;;; Dibuja el marco elastico. Azul continuo = ventana, verde discontinuo = cruce.
;;; Devuelve T si es de cruce (de derecha a izquierda en pantalla).
(defun esv:dibuja-marco (p1 p2 / d1 d2 z cr c)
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
(defun esv:esquina2 (p1 / g p2 fin)
  (princ "\nEsquina opuesta: ")
  (while (not fin)
    (setq g (grread T 15 0))
    (cond
      ((= (car g) 5) (esv:dibuja-marco p1 (cadr g)))
      ((= (car g) 3) (setq p2 (cadr g) fin T))
      ((member (car g) '(11 12 25)) (setq fin T))                    ; boton derecho
      ((and (= (car g) 2) (member (cadr g) '(13 27 32))) (setq fin T))))
  (redraw)
  p2
)

;;; Nombre de espacio (codigo 410) donde se dibuja ahora
(defun esv:espacio ()
  (if (and (= (getvar "TILEMODE") 0) (= (getvar "CVPORT") 1)) (getvar "CTAB") "Model")
)

;;; Marcos existentes en el espacio actual (seleccion) o nil
(defun esv:marcos ()
  (ssget "_X" (list '(0 . "LWPOLYLINE") (cons 8 *ESV:CAPA_MARCO*) (cons 410 (esv:espacio))))
)

;;; Borra todos los marcos del espacio actual
(defun esv:borrar-marcos (/ ss i)
  (if (setq ss (esv:marcos))
    (progn (setq i 0)
           (repeat (sslength ss) (entdel (ssname ss i)) (setq i (1+ i)))))
)

;;; Ultimo marco creado (el mas reciente) o nil
(defun esv:marco (/ ss)
  (if (setq ss (esv:marcos)) (ssname ss (1- (sslength ss))))
)

(defun esv:capa-marco (/ l)
  (setq l (vl-catch-all-apply 'vla-add (list (vla-get-layers *ESV:DOC*) *ESV:CAPA_MARCO*)))
  (if (not (vl-catch-all-error-p l))
    (progn
      (vl-catch-all-apply 'vla-put-plottable (list l :vlax-false))
      (if (= (vla-get-color l) 7) (vla-put-color l 6))))
)

;;; Crea el marco rectangular (alineado con la pantalla) como LWPOLYLINE
(defun esv:crear-marco (p1 p2 cruce / d1 d2 z w)
  (esv:capa-marco)
  (setq d1 (trans p1 1 2) d2 (trans p2 1 2) z (caddr d1)
        w  (mapcar '(lambda (q) (trans q 2 0))
                   (list (list (car d1) (cadr d1) z) (list (car d2) (cadr d1) z)
                         (list (car d2) (cadr d2) z) (list (car d1) (cadr d2) z))))
  (entmakex
    (append
      (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 *ESV:CAPA_MARCO*)
            (cons 62 (if cruce 3 5)) '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1)
            (cons 38 (caddr (car w))))
      (mapcar '(lambda (q) (list 10 (car q) (cadr q))) w)
      (list '(210 0.0 0.0 1.0))))
)

;;; Pide el marco al usuario (con opciones) y lo crea. Devuelve el ename o nil.
(defun esv:pedir-marco (/ op fin p1 p2 cr e ss i)
  (while (not fin)
    (princ (esv:txt-ajustes))
    (initget "Configurar Formato Modo Fondo Grosor Excel")
    (setq op (getpoint "\nPrimera esquina del marco o [Configurar]: "))
    (cond
      ((null op) (setq fin T))
      ((listp op) (setq p1 op fin T))
      ((= op "Configurar") (esv:configurar))
      (T (esv:opcion op))))
  (esv:guarda-opt)
  (if (and p1 (setq p2 (esv:esquina2 p1)))
    (progn
      (setq cr (< (car (trans p2 1 2)) (car (trans p1 1 2))))
      ;; un solo marco por espacio: se borran los anteriores
      (if (setq ss (esv:marcos))
        (progn (setq i 0)
               (repeat (sslength ss) (entdel (ssname ss i)) (setq i (1+ i)))))
      (setq e (esv:crear-marco p1 p2 cr))
      (setq *ESV:SELMARCO* e)               ; queda seleccionado al terminar
      (princ (strcat "\nMarco creado (" (if cr "CRUCE, verde" "VENTANA, azul") ") y seleccionado."
                     "\nEditelo con sus pinzamientos (verde = cruce, azul = ventana)."
                     " Pulse ENTER para capturar."))
      e))
)

(defun esv:txt-ajustes ()
  (strcat "\nAjustes: Formato=" *ESV:FORMATO*
          (if (/= *ESV:FORMATO* "SVG") (strcat " " (itoa *ESV:DPI*) "ppp") "")
          (if (= *ESV:FORMATO* "JPG") (strcat " q" (itoa *ESV:CALIDAD*)) "")
          (if (and (/= *ESV:FORMATO* "SVG") (= *ESV:GUARDASVG* "Si")) " +SVG" "")
          "  Modo=" *ESV:MODO* "  Fondo=" *ESV:FONDO* "  Grosor=" *ESV:GROSOR*
          "  Excel=" *ESV:EXCEL* (if (= *ESV:EXCEL* "Macro") (strcat " (" *ESV:MACRO* ")") ""))
)

(defun esv:opcion (op / n)
  (cond
    ((= op "Formato")
     (initget "SVG PNG JPG")
     (setq *ESV:FORMATO* (cond ((getkword (strcat "\nFormato [SVG/PNG/JPG] <" *ESV:FORMATO* ">: ")))
                               (*ESV:FORMATO*)))
     (if (/= *ESV:FORMATO* "SVG")
       (progn
         (initget 6)
         (if (setq n (getint (strcat "\nResolucion en ppp (150 pantalla, 300 impresion, 600 alta) <"
                                     (itoa *ESV:DPI*) ">: ")))
           (setq *ESV:DPI* (max 96 (min 1200 n)))))))
    ((= op "Excel")
     (initget "Insertar Macro No")
     (setq *ESV:EXCEL* (cond ((getkword (strcat "\nEnvio a Excel [Insertar/Macro/No] <"
                                                *ESV:EXCEL* ">: ")))
                             (*ESV:EXCEL*)))
     (if (= *ESV:EXCEL* "Macro")
       (setq *ESV:MACRO*
              (cond ((/= "" (setq op (getstring T (strcat "\nNombre de la macro de Excel"
                                                         " (ej. RecibirSVG o PERSONAL.XLSB!RecibirSVG) <"
                                                         *ESV:MACRO* ">: "))))
                     op)
                    (*ESV:MACRO*)))))
    ((= op "Modo")
     (initget "Original Contraste Negro")
     (setq *ESV:MODO* (cond ((getkword (strcat "\nModo de color [Original/Contraste/Negro] <"
                                               *ESV:MODO* ">: ")))
                            (*ESV:MODO*))))
    ((= op "Fondo")
     (initget "Transparente Blanco")
     (setq *ESV:FONDO* (cond ((getkword (strcat "\nFondo [Transparente/Blanco] <"
                                                *ESV:FONDO* ">: ")))
                             (*ESV:FONDO*))))
    ((= op "Grosor")
     (initget "Reales Uniforme")
     (setq *ESV:GROSOR* (cond ((getkword (strcat "\nGrosor de linea [Reales/Uniforme] <"
                                                 *ESV:GROSOR* ">: ")))
                              (*ESV:GROSOR*)))))
)

;;; ==========================================================================
;;; Captura
;;; ==========================================================================

(defun esv:iniciar ()
  (setq *ESV:DOC* (vla-get-activedocument (vlax-get-acad-object))
        *ESV:MODO*   (esv:opt "MODO" "Contraste")
        *ESV:FONDO*  (esv:opt "FONDO" "Transparente")
        *ESV:GROSOR* (esv:opt "GROSOR" "Reales")
        *ESV:EXCEL*  (esv:opt "EXCEL" "Insertar")
        *ESV:MACRO*  (esv:opt "MACRO" "RecibirSVG")
        *ESV:FORMATO* (esv:opt "FORMATO" "SVG")
        *ESV:DPI*    (atoi (esv:opt "DPI" "300"))
        *ESV:CALIDAD* (atoi (esv:opt "CALIDAD" "92"))
        *ESV:GUARDASVG* (esv:opt "GUARDASVG" "No")
        *ESV:CARPETA* (esv:opt "CARPETA" " "))
  (if (= *ESV:CARPETA* " ") (setq *ESV:CARPETA* ""))
  (if (= *ESV:FORMATO* "Ambos") (setq *ESV:FORMATO* "PNG" *ESV:GUARDASVG* "Si"))  ; v7
  (if (not (member *ESV:FORMATO* '("SVG" "PNG" "JPG"))) (setq *ESV:FORMATO* "SVG"))
  (if (< *ESV:DPI* 96) (setq *ESV:DPI* 300))
  (if (or (< *ESV:CALIDAD* 30) (> *ESV:CALIDAD* 100)) (setq *ESV:CALIDAD* 92))
  (if (= *ESV:EXCEL* "Si") (setq *ESV:EXCEL* "Insertar"))      ; valor de la v5
)

(defun esv:reset-salida ()
  (setq *ESV:L_REL* nil *ESV:L_TR* nil *ESV:L_TX* nil *ESV:OMIT* nil *ESV:ERRS* nil
        *ESV:CAPAS* nil *ESV:LTS* nil *ESV:FUENTES* nil *ESV:PROF* 0 *ESV:ERR* 0)
)

;;; Procesa todos los objetos de ss (desbloquea capas mientras tanto)
;;; Clave de orden de visualizacion: (ename . handle_de_orden), sacada de la
;;; tabla ACAD_SORTENTS del espacio (si no hay entrada, cuenta su propio handle)
(defun esv:tabla-orden (e / br xd st r ed par)
  (setq br (cdr (assoc 330 (entget e))))
  (if (and br (setq xd (cdr (assoc 360 (entget br))))
           (setq st (dictsearch xd "ACAD_SORTENTS")))
    (foreach x st
      (cond ((= (car x) 331) (setq par (cdr x)))
            ((and par (= (car x) 5)) (setq r (cons (cons par (cdr x)) r) par nil)))))
  r
)

;;; a antes que b (handles hexadecimales)
(defun esv:hex< (a b)
  (if (= (strlen a) (strlen b)) (< a b) (< (strlen a) (strlen b)))
)

;;; Lista de enames de ss ordenada como AutoCAD los dibuja (de atras al frente)
(defun esv:ordenar (ss / i e tab l)
  (if (> (sslength ss) 0) (setq tab (esv:tabla-orden (ssname ss 0))))
  (setq i 0)
  (repeat (sslength ss)
    (setq e (ssname ss i)
          l (cons (cons (cond ((cdr (assoc e tab))) ((cdr (assoc 5 (entget e))))) e) l)
          i (1+ i)))
  (mapcar 'cdr (vl-sort l '(lambda (a b) (esv:hex< (car a) (car b)))))
)

(defun esv:procesar-ss (ss / i bloq cmde)
  (setq cmde (getvar "CMDECHO"))
  (setvar "CMDECHO" 0)
  (vlax-for l (vla-get-layers *ESV:DOC*)
    (if (= (vla-get-lock l) :vlax-true)
      (progn (setq bloq (cons l bloq)) (vla-put-lock l :vlax-false))))
  (setq *ESV:BLOQ* bloq *ESV:CMDE* cmde)
  (foreach e (esv:ordenar ss) (esv:procesa e nil))
  (esv:restaurar)
)

(defun esv:restaurar ()
  (foreach l *ESV:BLOQ* (vl-catch-all-apply 'vla-put-lock (list l :vlax-true)))
  (setq *ESV:BLOQ* nil)
  (if *ESV:CMDE* (setvar "CMDECHO" *ESV:CMDE*))
  (setq *ESV:CMDE* nil)
)

;;; Escribe el SVG. clip = trayectoria del marco (px). Devuelve T si se escribio.
(defun esv:escribir (ruta w h clip / f)
  (if (setq f (open ruta "w"))
    (progn
      (write-line "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" f)
      (write-line (strcat "<svg xmlns=\"http://www.w3.org/2000/svg\" version=\"1.1\""
                          " width=\"" (esv:num w) "\" height=\"" (esv:num h) "\""
                          " viewBox=\"0 0 " (esv:num w) " " (esv:num h) "\">") f)
      (write-line (strcat "<defs><clipPath id=\"marco\"><path d=\"" clip "\"/></clipPath></defs>") f)
      (if (= *ESV:FONDO* "Blanco")
        (write-line (strcat "<path d=\"" clip "\" fill=\"#ffffff\"/>") f))
      (write-line "<g clip-path=\"url(#marco)\">" f)
      (write-line "<g id=\"rellenos\" stroke=\"none\">" f)
      (foreach s (reverse *ESV:L_REL*) (write-line s f))
      (write-line "</g>" f)
      (write-line "<g id=\"lineas\" fill=\"none\" stroke-linecap=\"round\" stroke-linejoin=\"round\">" f)
      (foreach s (reverse *ESV:L_TR*) (write-line s f))
      (write-line "</g>" f)
      (write-line "<g id=\"textos\" stroke=\"none\">" f)
      (foreach s (reverse *ESV:L_TX*) (write-line s f))
      (write-line "</g>" f)
      (write-line "</g>" f)
      (write-line "</svg>" f)
      (close f)
      T))
)

;;; Siguiente nombre libre: <dwg>_svg_01.svg, _02...
;;; Siguiente nombre libre (sin extension): <dwg>_cap_01, _02... (libre en .svg y .png)
(defun esv:ruta-auto (/ dir base i r)
  (setq dir (if (and (/= *ESV:CARPETA* "") (vl-file-directory-p *ESV:CARPETA*))
              (strcat (vl-string-right-trim "\\" *ESV:CARPETA*) "\\")
              (getvar "DWGPREFIX"))
        base (strcat dir (vl-filename-base (getvar "DWGNAME")) "_cap_") i 1)
  (while (or (findfile (strcat (setq r (strcat base (if (< i 10) "0" "") (itoa i))) ".svg"))
             (findfile (strcat r ".png")) (findfile (strcat r ".jpg")))
    (setq i (1+ i)))
  r
)

;;; ==========================================================================
;;; PNG: el SVG se rasteriza con Edge/Chrome (ExportarPNG.ps1, junto al LISP)
;;; ==========================================================================

(defun esv:ps1 (/ l)
  (cond
    ((and (setq l (findfile "ExportarSVG.lsp"))
          (findfile (strcat (vl-filename-directory l) "\\ExportarPNG.ps1"))))
    ((findfile "ExportarPNG.ps1")))
)

;;; Convierte svg -> png a *ESV:DPI* ppp. Devuelve T si se creo.
(defun esv:a-png (svg png w h / ps wsh cmd r jpg)
  (if (null (setq ps (esv:ps1)))
    (progn (princ "\n  PNG: no se encontro ExportarPNG.ps1 (debe estar junto a ExportarSVG.lsp).") nil)
    (progn
      (if (findfile png) (vl-file-delete png))
      (setq jpg (wcmatch (strcase png) "*.JPG"))
      (princ (strcat "\n  Generando " (if jpg "JPEG" "PNG") " a " (itoa *ESV:DPI*) " ppp..."))
      (setq wsh (vlax-create-object "WScript.Shell")
            cmd (strcat "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \""
                        ps "\" \"" svg "\" \"" png "\" "
                        (itoa (fix (+ w 0.999))) " " (itoa (fix (+ h 0.999))) " " (itoa *ESV:DPI*)
                        (if jpg " jpg " " png ") (itoa *ESV:CALIDAD*))
            r   (vl-catch-all-apply 'vlax-invoke-method (list wsh 'Run cmd 0 :vlax-true)))
      (vlax-release-object wsh)
      (if (not (vl-catch-all-error-p r)) (setq r (esv:v r)))
      (if (findfile png)
        (progn
          (princ (strcat "\n  " (if jpg "JPEG" "PNG") " creado: " png "  ("
                         (itoa (fix (* (+ w 0.999) (/ *ESV:DPI* 96.0)))) " x "
                         (itoa (fix (* (+ h 0.999) (/ *ESV:DPI* 96.0)))) " px)"))
          T)
        (progn
          (princ (strcat "\n  " (if jpg "JPEG" "PNG") ": no se pudo generar"
                         (cond ((vl-catch-all-error-p r) (strcat " (" (vl-catch-all-error-message r) ")"))
                               ((= r 2) " (no se encontro Microsoft Edge ni Google Chrome)")
                               ((numberp r) (strcat " (codigo " (itoa r) ")"))
                               (T ""))
                         "."))
          nil))))
)

;;; Captura usando el marco m (LWPOLYLINE). Devuelve la ruta o nil.
(defun esv:capturar (m ruta / ed elev pts bul flip cruce dl ucs ss i w h clip)
  (setq ed (entget m) elev (cond ((cdr (assoc 38 ed))) (0.0)) flip (esv:flip ed))
  (foreach x ed
    (cond ((= (car x) 10) (setq pts (cons (esv:ocs (cdr x) m elev) pts) bul (cons 0.0 bul)))
          ((= (car x) 42) (setq bul (cons (cdr x) (cdr bul))))))
  (setq pts (reverse pts) bul (reverse bul)
        cruce (= 3 (cdr (assoc 62 ed))))
  ;; marco en pantalla (DCS) y escala actual
  (setq dl (mapcar '(lambda (p) (trans p 0 2)) pts)
        *ESV:X0* (apply 'min (mapcar 'car dl))
        *ESV:Y1* (apply 'max (mapcar 'cadr dl))
        *ESV:K*  (/ (cadr (getvar "SCREENSIZE")) (getvar "VIEWSIZE"))
        w (* (- (apply 'max (mapcar 'car dl)) *ESV:X0*) *ESV:K*)
        h (* (- *ESV:Y1* (apply 'min (mapcar 'cadr dl))) *ESV:K*))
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
         (setq clip (esv:d-bulge pts bul T flip))
         (vla-startundomark *ESV:DOC*)
         (esv:reset-salida)
         (princ (strcat "\nGenerando SVG de " (itoa (sslength ss)) " objetos..."))
         (esv:procesar-ss ss)
         (vla-endundomark *ESV:DOC*)
         (if (esv:escribir ruta w h clip)
           (progn (esv:resumen ruta w h cruce)
                  (setq *ESV:ULT_W* w *ESV:ULT_H* h)
                  ruta)
           (progn (princ (strcat "\nNo se pudo escribir (abierto en otro programa?): " ruta)) nil))))))
)

(defun esv:resumen (ruta w h cruce / sal n)
  (setq n (+ (length *ESV:L_REL*) (length *ESV:L_TR*) (length *ESV:L_TX*)))
  (princ (strcat "\nSVG creado: " ruta))
  (princ (strcat "\n  Marco: " (if cruce "CRUCE" "VENTANA")
                 "   Tamano: " (rtos w 2 0) " x " (rtos h 2 0) " px"
                 "   Elementos: " (itoa n) "   Modo: " *ESV:MODO* "   Fondo: " *ESV:FONDO*))
  (if *ESV:OMIT*
    (progn
      (setq sal "")
      (foreach x *ESV:OMIT* (setq sal (strcat sal " " (car x) "=" (itoa (cdr x)))))
      (princ (strcat "\n  Omitidos:" sal))))
  (if (> *ESV:ERR* 0)
    (progn
      (princ (strcat "\n  Objetos con error (no exportados): " (itoa *ESV:ERR*)))
      (foreach x (reverse *ESV:ERRS*) (princ (strcat "\n    " x)))))
  (princ "\n  En Excel: Insertar > Imagenes > Este dispositivo > elegir el .svg")
)

(defun esv:error (msg)
  (redraw)
  (esv:restaurar)
  (vla-endundomark *ESV:DOC*)
  (if (not (wcmatch (strcase msg) "*BREAK*,*CANCEL*,*EXIT*"))
    (princ (strcat "\nError: " msg)))
  (princ)
)

;;; ==========================================================================
;;; Envio a Excel (sin macros: COM directo con el Excel que este abierto)
;;; Inserta el SVG en la hoja activa, con la esquina en la celda activa.
;;; ==========================================================================

(defun esv:v (x) (if (= (type x) 'VARIANT) (vlax-variant-value x) x))

(defun esv:insertar-xl (xl ruta / hoja celda shp)
  (setq hoja  (esv:v (vlax-get-property xl 'ActiveSheet))
        celda (esv:v (vlax-get-property xl 'ActiveCell)))
  (setq shp (vlax-invoke-method (esv:v (vlax-get-property hoja 'Shapes)) 'AddPicture
              ruta 0 -1                                   ; sin vinculo, guardar en el libro
              (esv:v (vlax-get-property celda 'Left))
              (esv:v (vlax-get-property celda 'Top))
              -1 -1))                                     ; tamano original
  (vl-catch-all-apply 'vlax-put-property (list (esv:v shp) 'Name (vl-filename-base ruta)))
  (strcat (esv:v (vlax-get-property (esv:v (vlax-get-property hoja 'Parent)) 'Name))
          " > " (esv:v (vlax-get-property hoja 'Name))
          " > " (vl-string-subst "" "$" (vl-string-subst "" "$" (esv:v (vlax-get-property celda 'Address)))))
)

;;; Modo Macro: llama a una macro de Excel con Application.Run y le pasa
;;;   (ruta, ancho_px, alto_px, dwg). Si la macro es una Function, el texto
;;;   que devuelve se muestra en AutoCAD como confirmacion.
(defun esv:macro-xl (xl ruta / r)
  (setq r (esv:v (vlax-invoke-method xl 'Run *ESV:MACRO* ruta
                   (cond (*ESV:ULT_W*) (0.0)) (cond (*ESV:ULT_H*) (0.0))
                   (getvar "DWGNAME"))))
  (strcat "macro " *ESV:MACRO* (if (and (= (type r) 'STR) (/= r "")) (strcat ": " r) " ejecutada"))
)

(defun esv:a-excel (ruta / xl r)
  (setq xl (vl-catch-all-apply 'vlax-get-object (list "Excel.Application")))
  (if (or (null xl) (vl-catch-all-error-p xl))
    (princ "\n  Excel: no esta abierto; la imagen solo se guardo como archivo.")
    (progn
      (setq r (vl-catch-all-apply (if (= *ESV:EXCEL* "Macro") 'esv:macro-xl 'esv:insertar-xl)
                                  (list xl ruta)))
      (if (vl-catch-all-error-p r)
        (princ (strcat "\n  Excel: no se pudo insertar (" (vl-catch-all-error-message r)
                       "). Si esta escribiendo en una celda, pulse Esc en Excel y repita con SVGEXCEL."))
        (princ (strcat "\n  Excel: " (if (= *ESV:EXCEL* "Macro") "" "imagen insertada en ") r)))
      (vl-catch-all-apply 'vlax-release-object (list xl))))
  (setq *ESV:ULTIMO* ruta)
)

;;; SVGEXCEL: vuelve a insertar el ultimo SVG en la celda activa de Excel
(defun c:SVGEXCEL ()
  (esv:iniciar)
  (if (= *ESV:EXCEL* "No") (setq *ESV:EXCEL* "Insertar"))
  (if (and *ESV:ULTIMO* (findfile *ESV:ULTIMO*))
    (esv:a-excel *ESV:ULTIMO*)
    (princ "\nTodavia no hay ninguna captura en esta sesion."))
  (princ)
)

;;; ==========================================================================
;;; Cuadro de configuracion (DCL generado al vuelo)
;;; ==========================================================================

(setq *ESV:DPIS* '("96" "150" "200" "300" "400" "600" "1200"))

(defun esv:dcl-texto ()
  '("esv_config : dialog {"
    "  label = \"Exportar imagen - configuracion\";"
    "  : row {"
    "    : boxed_radio_column { label = \"Formato\"; key = \"fmt\";"
    "      : radio_button { key = \"SVG\"; label = \"SVG  (vectorial)\"; }"
    "      : radio_button { key = \"PNG\"; label = \"PNG  (admite transparencia)\"; }"
    "      : radio_button { key = \"JPG\"; label = \"JPEG (fondo blanco, liviano)\"; }"
    "    }"
    "    : boxed_column { label = \"PNG / JPEG\";"
    "      : popup_list { key = \"dpi\"; label = \"Resolucion (ppp):\"; edit_width = 8; }"
    "      : edit_box { key = \"cal\"; label = \"Calidad JPEG (30-100):\"; edit_width = 5; }"
    "      : toggle { key = \"keep\"; label = \"Guardar tambien el SVG\"; }"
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
(defun esv:dlg-estado (/ f)
  (setq f (get_tile "fmt"))
  (mode_tile "dpi"  (if (= f "SVG") 1 0))
  (mode_tile "keep" (if (= f "SVG") 1 0))
  (mode_tile "cal"  (if (= f "JPG") 0 1))
  (if (= f "JPG") (set_tile "fondo" "Blanco"))
  (mode_tile "fondo" (if (= f "JPG") 1 0))
  (mode_tile "Transparente" (if (= f "JPG") 1 0))
  (mode_tile "macro" (if (= (get_tile "excel") "Macro") 0 1))
)

(defun esv:dlg-carpeta (/ sh fo r)
  (setq sh (vlax-create-object "Shell.Application")
        fo (vl-catch-all-apply 'vlax-invoke-method
             (list sh 'BrowseForFolder 0 "Carpeta de salida de las imagenes" 81)))
  (if (and fo (not (vl-catch-all-error-p fo)))
    (progn
      (setq r (vl-catch-all-apply '(lambda () (vlax-get-property (vlax-get-property fo 'Self) 'Path))))
      (if (and (= (type r) 'STR) (vl-file-directory-p r)) (set_tile "dir" r))))
  (vlax-release-object sh)
)

(defun esv:dlg-aceptar (/ cal dir)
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
     (setq *ESV:FORMATO*   (get_tile "fmt")
           *ESV:DPI*       (atoi (nth (atoi (get_tile "dpi")) *ESV:DPIS*))
           *ESV:CALIDAD*   (if (and (>= cal 30) (<= cal 100)) cal *ESV:CALIDAD*)
           *ESV:GUARDASVG* (if (= (get_tile "keep") "1") "Si" "No")
           *ESV:MODO*      (get_tile "modo")
           *ESV:FONDO*     (get_tile "fondo")
           *ESV:GROSOR*    (get_tile "grosor")
           *ESV:EXCEL*     (get_tile "excel")
           *ESV:MACRO*     (vl-string-trim " " (get_tile "macro"))
           *ESV:CARPETA*   dir)
     (if (= *ESV:FORMATO* "JPG") (setq *ESV:FONDO* "Blanco"))
     (done_dialog 1)))
)

;;; Abre el cuadro. Devuelve T si se acepto. Si DCL no esta disponible, usa
;;; las preguntas por linea de comandos.
(defun esv:configurar (/ dcl f id r d)
  (setq d (itoa *ESV:DPI*))
  (if (not (member d *ESV:DPIS*))
    (setq *ESV:DPIS* (vl-sort (cons d *ESV:DPIS*) '(lambda (a b) (< (atoi a) (atoi b))))))
  (setq dcl (vl-filename-mktemp "esv" nil ".dcl")
        f   (open dcl "w"))
  (foreach l (esv:dcl-texto) (write-line l f))
  (close f)
  (setq id (load_dialog dcl))
  (if (and (>= id 0) (new_dialog "esv_config" id))
    (progn
      (set_tile "fmt" *ESV:FORMATO*)
      (start_list "dpi") (mapcar 'add_list *ESV:DPIS*) (end_list)
      (set_tile "dpi" (itoa (vl-position d *ESV:DPIS*)))
      (set_tile "cal" (itoa *ESV:CALIDAD*))
      (set_tile "keep" (if (= *ESV:GUARDASVG* "Si") "1" "0"))
      (set_tile "modo" *ESV:MODO*)
      (set_tile "fondo" *ESV:FONDO*)
      (set_tile "grosor" *ESV:GROSOR*)
      (set_tile "excel" *ESV:EXCEL*)
      (set_tile "macro" *ESV:MACRO*)
      (set_tile "dir" *ESV:CARPETA*)
      (action_tile "fmt" "(esv:dlg-estado)")
      (action_tile "excel" "(esv:dlg-estado)")
      (action_tile "examinar" "(esv:dlg-carpeta)")
      (action_tile "accept" "(esv:dlg-aceptar)")
      (esv:dlg-estado)
      (setq r (start_dialog))
      (unload_dialog id)
      (vl-file-delete dcl)
      (if (= r 1) (progn (esv:guarda-opt) T)))
    (progn
      (if (>= id 0) (unload_dialog id))
      (vl-file-delete dcl)
      (princ "\nNo se pudo abrir el cuadro de dialogo; use -SVGOPC.")
      nil))
)

;;; ==========================================================================
;;; Comandos
;;; ==========================================================================

;;; Deja el marco recien creado seleccionado y con pinzamientos (PICKFIRST)
(defun esv:dejar-seleccionado ()
  (if (and *ESV:SELMARCO* (entget *ESV:SELMARCO*))
    (progn
      (if (= 0 (getvar "PICKFIRST")) (setvar "PICKFIRST" 1))
      (sssetfirst nil (ssadd *ESV:SELMARCO*))))
  (setq *ESV:SELMARCO* nil)
)

;;; SVGSEL: si no hay marco, lo pide y lo crea (editable). Si ya hay marco,
;;; captura directamente: SVGSEL, dos clics, [editar], ENTER = captura.
(defun c:SVGSEL (/ *error* m r base svg png fin tmp)
  (setq *error* esv:error)
  (esv:iniciar)
  (setq *ESV:SELMARCO* nil)
  (if (setq m (esv:marco))
    (progn
      (sssetfirst nil nil)
      (setq base (esv:ruta-auto)
            png  (strcat base (if (= *ESV:FORMATO* "JPG") ".jpg" ".png"))
            tmp  (and (/= *ESV:FORMATO* "SVG") (/= *ESV:GUARDASVG* "Si"))   ; SVG intermedio
            svg  (if tmp
                   (strcat (getenv "TEMP") "\\" (vl-filename-base base) ".svg")
                   (strcat base ".svg")))
      ;; tras exportar, el marco se borra: el siguiente SVGSEL pide uno nuevo
      (if (setq r (esv:capturar m svg))
        (progn
          (setq fin r)
          (if (/= *ESV:FORMATO* "SVG")
            (if (esv:a-png svg png *ESV:ULT_W* *ESV:ULT_H*)
              (setq fin png)
              (if tmp                                ; sin imagen: se conserva el SVG
                (if (vl-file-copy svg (strcat base ".svg"))
                  (progn (setq fin (strcat base ".svg"))
                         (princ (strcat "\n  Se guardo el SVG en su lugar: " fin)))
                  (setq fin nil)))))
          (if tmp (vl-file-delete svg))
          (if fin
            (progn
              (setq *ESV:ULTIMO* fin)
              (if (/= *ESV:EXCEL* "No") (esv:a-excel fin))))
          (esv:borrar-marcos))))
    (esv:pedir-marco))
  (esv:dejar-seleccionado)
  (princ)
)

;;; SVGMARCO: dibuja un marco nuevo (reemplaza al anterior)
(defun c:SVGMARCO (/ *error*)
  (setq *error* esv:error)
  (esv:iniciar)
  (setq *ESV:SELMARCO* nil)
  (esv:pedir-marco)
  (esv:dejar-seleccionado)
  (princ)
)

;;; SVGOPC: cambia Modo / Fondo / Grosor sin tocar el marco
(defun c:SVGOPC ()
  (esv:iniciar)
  (esv:configurar)
  (princ (esv:txt-ajustes))
  (princ)
)

;;; Configuracion por linea de comandos (por si el cuadro de dialogo no carga)
(defun c:-SVGOPC (/ op)
  (esv:iniciar)
  (while (progn
           (princ (esv:txt-ajustes))
           (initget "Formato Modo Fondo Grosor Excel")
           (setq op (getkword "\nOpcion [Formato/Modo/Fondo/Grosor/Excel] <salir>: ")))
    (esv:opcion op))
  (esv:guarda-opt)
  (princ)
)

;;; SVGDIAG: escribe un informe de los objetos seleccionados (datos DXF y el
;;; SVG que genera cada uno) en ExportarSVG_diag.txt, junto al LISP.
(defun c:SVGDIAG (/ *error* ss i e ed f ruta dir vc vs ss1)
  (setq *error* esv:error)
  (esv:iniciar)
  (princ "\nSeleccione los objetos a diagnosticar: ")
  (if (setq ss (ssget))
    (progn
      (setq dir (if (findfile "ExportarSVG.lsp")
                  (vl-filename-directory (findfile "ExportarSVG.lsp"))
                  (vl-string-right-trim "\\" (getvar "DWGPREFIX")))
            ruta (strcat dir "\\ExportarSVG_diag.txt")
            ;; marco = vista actual
            vc (trans (getvar "VIEWCTR") 1 2) vs (getvar "VIEWSIZE")
            *ESV:K* (/ (cadr (getvar "SCREENSIZE")) vs)
            *ESV:X0* (- (car vc) (/ (/ (car (getvar "SCREENSIZE")) *ESV:K*) 2.0))
            *ESV:Y1* (+ (cadr vc) (/ vs 2.0)))
      (setq f (open ruta "w"))
      (write-line (strcat "ExportarSVG diag  ACADVER=" (getvar "ACADVER") "  DWG=" (getvar "DWGNAME")
                          "  Modo=" *ESV:MODO*) f)
      (setq i 0)
      (repeat (sslength ss)
        (setq e (ssname ss i) ed (entget e '("*")))
        (write-line (strcat "\n=== " (cdr (assoc 0 ed)) "  handle " (cdr (assoc 5 ed))) f)
        (foreach x ed (if (not (member (car x) '(-1 330 360))) (write-line (vl-prin1-to-string x) f)))
        (esv:reset-salida)
        (setq ss1 (ssadd e))
        (vla-startundomark *ESV:DOC*)
        (esv:procesar-ss ss1)
        (vla-endundomark *ESV:DOC*)
        (write-line "--- SVG generado:" f)
        (foreach s (append (reverse *ESV:L_REL*) (reverse *ESV:L_TR*) (reverse *ESV:L_TX*))
          (write-line (if (> (strlen s) 600) (strcat (substr s 1 600) " ...") s) f))
        (foreach x *ESV:OMIT* (write-line (strcat "--- omitido: " (car x)) f))
        (foreach x *ESV:ERRS* (write-line (strcat "--- ERROR: " x) f))
        (setq i (1+ i)))
      (close f)
      (princ (strcat "\nInforme escrito en: " ruta))))
  (princ)
)

;;; Uso sin dialogos (pruebas / MCP): exporta las entidades de la lista de
;;; handles usando la vista actual como marco. Devuelve la ruta o el error.
(defun esv:prueba (handles ruta / ss e vc vs w h clip)
  (esv:iniciar)
  (setq ss (ssadd))
  (foreach hd handles (if (setq e (handent hd)) (ssadd e ss)))
  (setq vc (trans (getvar "VIEWCTR") 1 2) vs (getvar "VIEWSIZE")
        *ESV:K* (/ (cadr (getvar "SCREENSIZE")) vs)
        w (car (getvar "SCREENSIZE")) h (cadr (getvar "SCREENSIZE"))
        *ESV:X0* (- (car vc) (/ (/ w *ESV:K*) 2.0))
        *ESV:Y1* (+ (cadr vc) (/ vs 2.0))
        clip (strcat "M0,0L" (esv:num w) ",0L" (esv:num w) "," (esv:num h) "L0," (esv:num h) "Z"))
  (esv:reset-salida)
  (esv:procesar-ss ss)
  (esv:escribir ruta w h clip)
  (list ruta (length *ESV:L_REL*) (length *ESV:L_TR*) (length *ESV:L_TX*) *ESV:OMIT* *ESV:ERRS*)
)

(defun c:EXPSVG () (c:SVGSEL))

(princ "\nExportarSVG v8 cargado. SVGSEL = marco / captura, SVGMARCO = marco nuevo, SVGOPC = configurar, SVGEXCEL = reinsertar en Excel, SVGDIAG = diagnostico")
(princ)
