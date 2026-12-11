;;; =====================================================================
;;; NomCapas.lsp  v2  -  Nomenclatura de capas para metrados viales
;;; ---------------------------------------------------------------------
;;; Los grupos siguen los capitulos del resumen de metrados (EG-2013):
;;;   01 Preliminares  02 Mov. tierras  04 Pavimentos  05 Drenaje y muros
;;;   06 Obras complementarias  08 Senalizacion  09 Ambiental  10 Puentes
;;; y cada capa medible se enlaza en el catalogo con su partida, unidad y
;;; forma de medicion (AREA, LONG, CANT, VOL).
;;;
;;; Estructura del nombre:   GG-TEMA[-SUB][-DETALLE]
;;;   GG       grupo (2 caracteres: 00..99 o 3D)
;;;   TEMA     codigo registrado dentro del grupo (2 a 4 caracteres)
;;;   SUB      subtema opcional (1 a 14 caracteres A-Z 0-9). Puede ser
;;;            propio del tema (05-CUN-A) o comun a todos (*-*-CONC)
;;;   DETALLE  texto libre opcional (A-Z a-z 0-9 _ + . -). En los temas
;;;            con Resto=DET (p. ej. 03-UND) todo lo que sigue al TEMA es
;;;            el DETALLE y es obligatorio: 03-UND-Ks-bc_pt-gbdi
;;;
;;; Lee dos archivos que deben estar junto a este .lsp (o en las rutas
;;; de soporte):
;;;   NomCapas_catalogo.csv       grupos, temas, subtemas y capas con
;;;                               color, tipo de linea, grosor, etc.
;;;   NomCapas_equivalencias.csv  capas actuales -> capas nuevas
;;;
;;; Comandos:
;;;   NCAPA     arma un nombre paso a paso, lo valida, crea la capa con
;;;             las propiedades del catalogo y la deja como actual.
;;;             Si el tema o subtema no existe, ofrece registrarlo.
;;;   NCMETRAR  suma por capa longitudes, areas, volumenes y bloques, los
;;;             asigna a su partida y escribe <dibujo>_metrado_capas.csv
;;;   NCVAL     valida un nombre escrito o todas las capas del dibujo
;;;             (no cambia nada; escribe <dibujo>_capas_revision.csv).
;;;   NCMIGRAR  renombra las capas marcadas RENOMBRAR en la tabla de
;;;             equivalencias (pide confirmacion; se deshace con U).
;;;   NCCODIGO  registra un grupo, tema, subtema o subtema comun nuevo.
;;;   NCLISTA   muestra el catalogo de codigos.
;;; =====================================================================

(vl-load-com)

;;; ---------------- Configuracion ----------------
(setq *NC:CATALOGO* "NomCapas_catalogo.csv"
      *NC:EQUIV*    "NomCapas_equivalencias.csv"
      *NC:DIR*      nil      ; nil = carpeta donde esta NomCapas.lsp
      *NC:MAXLEN*   60       ; largo maximo del nombre
      *NC:MAXSUB*   14       ; largo maximo del SUB
      *NC:IGNORAR*  "0,DEFPOINTS,*|*") ; capas que NCVAL no revisa

(setq *NC:PROHIBIDOS* '("<" ">" "/" "\\" "\"" ":" ";" "?" "*" "|" "," "=" "`" " "))
(setq *NC:GROSORES* '(0 5 9 13 15 18 20 25 30 35 40 50 53 60 70 80 90 100
                      106 120 140 158 200 211))

;;; ---------------- Utilidades de texto ----------------
(defun nc:split (s sep / p r)
  (while (setq p (vl-string-search sep s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen sep)))))
  (reverse (cons s r)))

(defun nc:unir (l sep / r)
  (foreach x l (setq r (if r (strcat r sep x) x)))
  (if r r ""))

(defun nc:limpia (s)
  (setq s (vl-string-trim " \t\r\n" s))
  (if (and (> (strlen s) 1) (= (substr s 1 1) "\"") (= (substr s (strlen s)) "\""))
    (setq s (substr s 2 (- (strlen s) 2))))
  s)

(defun nc:chars (s / i r)
  (setq i 0)
  (repeat (strlen s) (setq r (cons (substr s (setq i (1+ i)) 1) r)))
  (reverse r))

(defun nc:solo-mayus (s)            ; A-Z 0-9
  (and (> (strlen s) 0)
       (vl-every '(lambda (c) (wcmatch c "[A-Z0-9]")) (nc:chars s))))

(defun nc:alnum (s)                 ; A-Z a-z 0-9
  (and (> (strlen s) 0)
       (vl-every '(lambda (c) (wcmatch c "[A-Za-z0-9]")) (nc:chars s))))

(defun nc:det-ok (s)                ; A-Z a-z 0-9 _ + . -
  (and (> (strlen s) 0)
       (vl-every '(lambda (c) (or (wcmatch c "[A-Za-z0-9_+]") (member c '("-" "."))))
                 (nc:chars s))))

(defun nc:sanea (s)                 ; codigos geologicos: / -> _   , -> +
  (vl-string-translate "/," "_+" (vl-string-trim " " s)))

(defun nc:pad (s n)
  (if (< (strlen s) n) (nc:pad (strcat s " ") n) s))

(defun nc:si-no (msg def / r)
  (initget "Si No")
  (setq r (getkword (strcat msg " [Si/No] <" def ">: ")))
  (= (if r r def) "Si"))

;;; ---------------- Archivos ----------------
(defun nc:dir (/ f)
  (cond (*NC:DIR*)
        ((setq f (findfile "NomCapas.lsp")) (vl-filename-directory f))
        ((setq f (findfile *NC:CATALOGO*)) (vl-filename-directory f))))

(defun nc:ruta (nom / d)
  (if (setq d (nc:dir)) (strcat d "\\" nom)))

(defun nc:abrir (f modo / r)
  (setq r (vl-catch-all-apply 'open (list f modo "utf8")))
  (if (or (vl-catch-all-error-p r) (null r)) (open f modo) r))

(defun nc:leer-csv (f / h l r primera)
  (if (and f (findfile f) (setq h (nc:abrir f "r")))
    (progn
      (setq primera T)
      (while (setq l (read-line h))
        (if primera
          (setq primera nil)                       ; encabezado
          (if (/= (vl-string-trim " \t\r" l) "")
            (setq r (cons (mapcar 'nc:limpia (nc:split l ";")) r)))))
      (close h)
      (reverse r))))

;;; Catalogo: (CODIGO-MAYUS . (Codigo Nivel Resto Desc Color TipoLinea Grosor Imprime Transp Estado))
(defun nc:cargar (/ fc fe)
  (setq fc (nc:ruta *NC:CATALOGO*) fe (nc:ruta *NC:EQUIV*))
  (cond
    ((not (and fc (findfile fc)))
     (princ (strcat "\nNo se encontro " *NC:CATALOGO*
                    ". Pongalo junto a NomCapas.lsp o defina *NC:DIR*."))
     nil)
    (t
     (setq *NC:CAT* (mapcar '(lambda (r) (cons (strcase (car r)) r)) (nc:leer-csv fc))
           *NC:EQ*  (mapcar '(lambda (r) (cons (strcase (car r)) r)) (nc:leer-csv fe)))
     T)))

(defun nc:fila (cod) (cdr (assoc (strcase cod) *NC:CAT*)))
(defun nc:campo (fila i) (if (and fila (nth i fila)) (nth i fila) ""))
(defun nc:nivel (cod) (nc:campo (nc:fila cod) 1))
(defun nc:vigente (cod / e)
  (setq e (strcase (nc:campo (nc:fila cod) 9)))
  (or (= e "") (= e "VIGENTE")))

(defun nc:hijos (padre nivel / r)
  (foreach x *NC:CAT*
    (if (and (= (strcase (nth 2 x)) nivel)
             (wcmatch (car x) (strcat (strcase padre) "-*"))
             (or (= nivel "CAPA")
                 (= (length (nc:split (car x) "-")) (1+ (length (nc:split padre "-"))))))
      (setq r (cons (cdr x) r))))
  (reverse r))

(defun nc:grupos (/ r)
  (foreach x *NC:CAT* (if (= (strcase (nth 2 x)) "GRUPO") (setq r (cons (cdr x) r))))
  (reverse r))

(defun nc:mostrar (filas)
  (foreach f filas
    (princ (strcat "\n   " (nc:pad (car f) 16) (nc:campo f 3)
                   (if (nc:vigente (car f)) "" (strcat "  [" (nc:campo f 9) "]"))))))

;;; ---------------- Validacion ----------------
;;; Devuelve (errores avisos (gg tema sub det))
(defun nc:validar (nom / err avi p gg tm sub det ft)
  (cond
    ((or (null nom) (= nom "")) (setq err (list "Nombre vacio.")))
    (t
     (foreach c *NC:PROHIBIDOS*
       (if (vl-string-search c nom)
         (setq err (cons (strcat "Caracter no permitido: '" c "'"
                                 (if (= c " ") " (use guion -)" "")) err))))
     (if (> (strlen nom) *NC:MAXLEN*)
       (setq err (cons (strcat "Mas de " (itoa *NC:MAXLEN*) " caracteres.") err)))
     (setq p (nc:split nom "-"))
     (if (member "" p) (setq err (cons "Hay guiones dobles o al inicio/final." err)))
     (if (< (length p) 2) (setq err (cons "Falta el TEMA (minimo GG-TEMA)." err)))
     (if (and (null err) (>= (length p) 2))
       (progn
         (setq gg (strcase (car p)) tm (strcat gg "-" (strcase (cadr p))))
         (cond
           ((/= (nc:nivel gg) "GRUPO")
            (setq err (cons (strcat "Grupo '" (car p) "' no registrado (ver NCLISTA o NCCODIGO).") err)))
           ((/= (nc:nivel tm) "TEMA")
            (setq err (cons (strcat "Tema '" tm "' no registrado (use NCCODIGO para crearlo).") err)))
           (t
            (if (not (nc:vigente tm))
              (setq err (cons (strcat "El tema " tm " esta " (nc:campo (nc:fila tm) 9) ".") err)))
            (if (/= (strcat (car p) "-" (cadr p)) tm)
              (setq avi (cons "GG y TEMA van en mayusculas." avi)))
            (setq ft (nc:fila tm))
            (if (= (strcase (nc:campo ft 2)) "DET")
              (progn                                   ; todo lo demas es DETALLE
                (setq det (nc:unir (cddr p) "-"))
                (cond ((= det "") (setq err (cons (strcat tm " exige DETALLE (ej. " tm "-Q-eo).") err)))
                      ((not (nc:det-ok det)) (setq err (cons "DETALLE con caracteres no validos." err)))
                      ((not (nc:fila (strcat tm "-" det)))
                       (setq avi (cons (strcat "Detalle '" det "' no esta en el catalogo (se usara el color del tema).") avi)))))
              (progn
                (if (caddr p)
                  (progn
                    (setq sub (caddr p))
                    (cond ((> (strlen sub) *NC:MAXSUB*)
                           (setq err (cons (strcat "SUB con mas de " (itoa *NC:MAXSUB*) " caracteres.") err)))
                          ((not (nc:alnum sub))
                           (setq err (cons "SUB solo admite letras y numeros." err)))
                          ((not (nc:solo-mayus sub))
                           (setq avi (cons "SUB va en mayusculas." avi))))
                    (if (not (nc:fila-sub tm sub))
                      (setq avi (cons (strcat "Subtema " (strcase sub) " no registrado en " tm
                                              " ni como subtema comun (registrelo con NCCODIGO).") avi)))))
                (if (cdddr p)
                  (progn
                    (setq det (nc:unir (cdddr p) "-"))
                    (if (not (nc:det-ok det))
                      (setq err (cons "DETALLE con caracteres no validos." err)))))))))))))
  (list (reverse err) (reverse avi) (list gg tm sub det)))

;;; ---------------- Partida de metrado ----------------
;;; Devuelve (partida unidad medicion) para un nombre ya validado.
;;; <X> en la partida es el tipo: el primer bloque del DETALLE (1 a 3
;;; caracteres) o, si la partida viene del TEMA, el SUB.
(defun nc:partida (nom partes / tm sub det d1 cands par x p)
  (setq tm (cadr partes) sub (caddr partes) det (cadddr partes)
        d1 (if det (car (nc:split det "-"))))
  (setq cands (list (cons (nc:fila nom) 'N)
                    (cons (nc:fila-sub tm sub) 'S)
                    (cons (if tm (nc:fila tm)) 'T)))
  (foreach c cands
    (if (and (null par) (car c) (/= (nc:campo (car c) 10) "")) (setq par c)))
  (if par
    (progn
      (setq p (nc:campo (car par) 10))
      (if (vl-string-search "<X>" p)
        (progn
          (setq x (cond (d1) ((= (cdr par) 'T) sub)))
          (if (and x (> (strlen x) 3)) (setq x nil))
          (setq p (vl-string-subst (if x (strcase x) "?") "<X>" p))))
      (list p (nc:campo (car par) 11) (strcase (nc:campo (car par) 12))))
    (list "" "" "")))

;;; ---------------- Propiedades ----------------
;;; Subtema: primero el propio del tema (GG-TEMA-SUB), luego el comun (*-*-SUB)
(defun nc:fila-sub (tm sub)
  (if (and tm sub)
    (cond ((nc:fila (strcat tm "-" sub)))
          ((nc:fila (strcat "*-*-" sub))))))

(defun nc:comunes (/ r)
  (foreach x *NC:CAT* (if (= (substr (car x) 1 4) "*-*-") (setq r (cons (cdr x) r))))
  (reverse r))

;;; Busca de lo mas especifico a lo mas general: nombre, GG-TEMA-SUB, *-*-SUB, GG-TEMA, GG
(defun nc:props (nom partes / gg tm sub cands r desc v)
  (setq gg (car partes) tm (cadr partes) sub (caddr partes))
  (setq cands (vl-remove nil
                (list (nc:fila nom)
                      (nc:fila-sub tm sub)
                      (if tm (nc:fila tm))
                      (if gg (nc:fila gg)))))
  (foreach i '(4 5 6 7 8)
    (setq v "")
    (foreach f cands (if (= v "") (setq v (nc:campo f i))))
    (setq r (cons v r)))
  (setq desc (nc:campo (car cands) 3))
  (if (and (not (nc:fila nom)) (cadddr partes) tm)
    (setq desc (strcat (nc:campo (nc:fila tm) 3) " - " (cadddr partes))))
  (append (reverse r) (list desc)))   ; (color tipolinea grosor imprime transp desc)

(defun nc:grosor (txt / mm v best)
  (if (or (= txt "") (= (strcase txt) "D"))
    -3                                                ; acLnWtByLwDefault
    (progn
      (setq mm (fix (+ 0.5 (* 100.0 (atof (vl-string-translate "," "." txt))))))
      (foreach g *NC:GROSORES*
        (if (or (null best) (< (abs (- g mm)) (abs (- best mm)))) (setq best g)))
      best)))

(defun nc:cargar-lt (doc lt / lts)
  (setq lts (vla-get-Linetypes doc))
  (if (not (tblsearch "LTYPE" lt))
    (foreach f '("acadiso.lin" "acad.lin")
      (if (not (tblsearch "LTYPE" lt))
        (vl-catch-all-apply 'vla-Load (list lts lt f)))))
  (tblsearch "LTYPE" lt))

(defun nc:transp (nom pct / e ed val)
  (if (setq e (tblobjname "LAYER" nom))
    (progn
      (regapp "AcCmTransparency")
      (setq val (+ 33554432 (fix (+ 0.5 (* 255.0 (- 1.0 (/ pct 100.0))))))
            ed  (entget e '("AcCmTransparency"))
            ed  (vl-remove (assoc -3 ed) ed))
      (entmod (append ed (list (list -3 (list "AcCmTransparency" (cons 1071 val)))))))))

;;; Crea la capa si no existe y le aplica las propiedades. Devuelve el objeto.
(defun nc:aplicar (nom pr / doc lays lay tc col p lt tr)
  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        lays (vla-get-Layers doc)
        lay  (if (tblsearch "LAYER" nom) (vla-Item lays nom) (vla-Add lays nom)))
  ;; color
  (setq col (strcase (nth 0 pr)) tc (vla-get-TrueColor lay))
  (cond ((wcmatch col "RGB:*")
         (setq p (mapcar 'atoi (nc:split (substr col 5) ",")))
         (if (= (length p) 3)
           (progn (vla-SetRGB tc (car p) (cadr p) (caddr p)) (vla-put-TrueColor lay tc))))
        ((and (/= col "") (<= 1 (atoi col) 255))
         (vla-put-ColorIndex tc (atoi col)) (vla-put-TrueColor lay tc)))
  ;; tipo de linea
  (setq lt (nth 1 pr))
  (if (/= lt "")
    (if (nc:cargar-lt doc lt)
      (vla-put-Linetype lay lt)
      (princ (strcat "\n  Aviso: no se pudo cargar el tipo de linea " lt "."))))
  ;; grosor, impresion, descripcion
  (vl-catch-all-apply 'vla-put-Lineweight (list lay (nc:grosor (nth 2 pr))))
  (if (/= (nth 3 pr) "")
    (vla-put-Plottable lay (if (= (strcase (nth 3 pr)) "N") :vlax-false :vlax-true)))
  (if (/= (nth 5 pr) "")
    (vl-catch-all-apply 'vla-put-Description (list lay (nth 5 pr))))
  ;; transparencia
  (setq tr (nth 4 pr))
  (if (and (/= tr "") (<= 0 (atoi tr) 90)) (nc:transp nom (atoi tr)))
  lay)

;;; ---------------- Registro de codigos nuevos ----------------
;;; nivel: GRUPO, TEMA, SUB o COMUN (subtema comun, codigo *-*-SUB)
(defun nc:registrar (cod nivel / f h desc col lt gr imp resto padre p par und med niv)
  (setq cod (strcase cod) p (nc:split cod "-"))
  (if (and (= nivel "COMUN") (/= (substr cod 1 4) "*-*-"))
    (setq cod (strcat "*-*-" cod) p (nc:split cod "-")))
  (cond
    ((nc:fila cod)
     (princ (strcat "\nEl codigo " cod " ya existe (" (nc:nivel cod) ", "
                    (nc:campo (nc:fila cod) 9) "). No se puede reutilizar."))
     nil)
    ((and (= nivel "GRUPO") (not (and (= (strlen cod) 2) (nc:solo-mayus cod))))
     (princ "\nEl GRUPO debe tener 2 caracteres A-Z/0-9.") nil)
    ((and (= nivel "TEMA")
          (not (and (= (length p) 2) (<= 2 (strlen (cadr p)) 4) (nc:solo-mayus (cadr p)))))
     (princ "\nEl TEMA debe tener 2 a 4 caracteres A-Z/0-9 (forma GG-TEMA).") nil)
    ((and (member nivel '("SUB" "COMUN"))
          (not (and (= (length p) 3) (<= 1 (strlen (caddr p)) *NC:MAXSUB*)
                    (nc:solo-mayus (caddr p)))))
     (princ (strcat "\nEl SUB debe tener 1 a " (itoa *NC:MAXSUB*)
                    " caracteres A-Z/0-9 (forma GG-TEMA-SUB).")) nil)
    ((and (= nivel "COMUN") (nc:fila (strcat "*-*-" (caddr p)))) nil)
    ((and (member nivel '("TEMA" "SUB"))
          (setq padre (nc:unir (reverse (cdr (reverse p))) "-"))
          (/= (nc:nivel padre) (if (= nivel "TEMA") "GRUPO" "TEMA")))
     (princ (strcat "\nPrimero registre " padre ".")) nil)
    (t
     (princ (strcat "\nRegistrar " nivel " " cod " (Enter = hereda del nivel superior):"))
     (setq desc (vl-string-translate ";" "," (getstring T "\n  Descripcion: ")))
     (if (= desc "") (setq desc cod))
     (setq col (getstring "\n  Color (1-255 o RGB:r,g,b): ")
           lt  (getstring "\n  Tipo de linea (Continuous, Dashed, Center...): ")
           gr  (getstring "\n  Grosor en mm (0.25, D = por defecto): "))
     (initget "S N")
     (setq imp (getkword "\n  Se imprime [S/N] <hereda>: "))
     (setq resto (if (= nivel "TEMA")
                   (progn (initget "SUB DET")
                          (cond ((getkword "\n  Tras el tema va [SUB/DET] <SUB>: ")) ("SUB")))
                   ""))
     (if (/= nivel "GRUPO")
       (progn
         (princ "\n  Partida del resumen de metrados (Enter = no se metra).")
         (princ "\n  Use <X> para el tipo, ej. 503.<X>:")
         (setq par (getstring "\n  Partida: "))
         (if (/= par "")
           (progn
             (setq und (getstring "\n  Unidad (m3, m2, m, u, kg...): "))
             (initget "AREA LONG CANT VOL NA")
             (setq med (cond ((getkword "\n  Como se mide en el dibujo [AREA/LONG/CANT/VOL/NA] <AREA>: "))
                             ("AREA")))))))
     (setq niv (if (= nivel "COMUN") "SUB" nivel)
           f   (nc:ruta *NC:CATALOGO*))
     (if (setq h (nc:abrir f "a"))
       (progn
         (write-line (nc:unir (list cod niv resto desc col lt gr (if imp imp "") "" "VIGENTE"
                                    (if par par "") (if und und "") (if med med "")) ";") h)
         (close h)
         (nc:cargar)
         (princ (strcat "\n  " cod " registrado en " f))
         T)
       (progn (princ (strcat "\nNo se pudo escribir en " f " (abierto en Excel?).")) nil)))))

;;; ---------------- Comandos ----------------
(defun nc:txt-partida (f / p)
  (setq p (nc:campo f 10))
  (if (= p "") "" (strcat "  [" p " " (nc:campo f 11) " " (nc:campo f 12) "]")))

(defun c:NCLISTA (/ g t2)
  (if (nc:cargar)
    (progn
      (foreach g (nc:grupos)
        (princ (strcat "\n\n" (car g) "  " (nc:campo g 3)
                       (if (nc:vigente (car g)) "" (strcat "  [" (nc:campo g 9) "]"))))
        (foreach t2 (nc:hijos (car g) "TEMA")
          (princ (strcat "\n   " (nc:pad (car t2) 10) (nc:campo t2 3)
                         (if (= (strcase (nc:campo t2 2)) "DET") "  [+DETALLE]" "")
                         (nc:txt-partida t2)))
          (foreach s (nc:hijos (car t2) "SUB")
            (princ (strcat "\n      " (nc:pad (car s) 18) (nc:campo s 3) (nc:txt-partida s))))))
      (princ "\n\nSubtemas comunes (valen en cualquier tema):")
      (foreach s (nc:comunes)
        (princ (strcat "\n   " (nc:pad (substr (car s) 5) 6) (nc:campo s 3) (nc:txt-partida s))))))
  (princ))

(defun c:NCCODIGO (/ niv cod)
  (if (nc:cargar)
    (progn
      (initget "Grupo Tema Sub Comun")
      (setq niv (cond ((getkword "\nRegistrar [Grupo/Tema/Sub/Comun] <Sub>: ")) ("Sub"))
            niv (strcase niv)
            cod (getstring (strcat "\nCodigo "
                                   (cond ((= niv "GRUPO") "del grupo (ej. 11): ")
                                         ((= niv "TEMA") "completo del tema (ej. 05-ALIV): ")
                                         ((= niv "SUB") "completo del subtema (ej. 05-AMC-SOLD): ")
                                         (t "del subtema comun (ej. SOLD): ")))))
      (nc:registrar cod niv)))
  (princ))

(defun c:NCAPA (/ gg tm ft sub det nom v doc pa)
  (if (nc:cargar)
    (progn
      (princ "\nGrupos:") (nc:mostrar (nc:grupos))
      (setq gg (strcase (getstring "\nGrupo: ")))
      (cond
        ((/= (nc:nivel gg) "GRUPO")
         (princ (strcat "\nGrupo '" gg "' no registrado. Use NCCODIGO para crearlo.")))
        (t
         (princ (strcat "\nTemas de " gg ":")) (nc:mostrar (nc:hijos gg "TEMA"))
         (setq tm (strcat gg "-" (strcase (getstring "\nTema: "))))
         (if (and (/= (nc:nivel tm) "TEMA")
                  (nc:si-no (strcat "\n" tm " no existe. Registrarlo en el catalogo?") "Si"))
           (nc:registrar tm "TEMA"))
         (cond
           ((/= (nc:nivel tm) "TEMA") (princ "\nCancelado: tema no registrado."))
           (t
            (setq ft (nc:fila tm))
            (if (= (strcase (nc:campo ft 2)) "DET")
              (progn
                (foreach x (nc:hijos tm "CAPA") (princ (strcat "\n   " (car x))))
                (setq det (nc:sanea (getstring (strcat "\nDetalle de " tm " (ej. Ks-bc/pt-gbdi): ")))))
              (progn
                (if (nc:hijos tm "SUB")
                  (progn (princ (strcat "\nSubtemas de " tm ":")) (nc:mostrar (nc:hijos tm "SUB"))))
                (princ "\nSubtemas comunes:")
                (foreach s (nc:comunes)
                  (princ (strcat "\n   " (nc:pad (substr (car s) 5) 6) (nc:campo s 3))))
                (setq sub (strcase (getstring "\nSubtema (Enter = ninguno): ")))
                (if (= sub "") (setq sub nil))
                (if (and sub (not (nc:fila-sub tm sub)))
                  (progn
                    (initget "Tema Comun No")
                    (setq pa (getkword (strcat "\n" sub " no existe. Registrarlo [Tema/Comun/No] <Tema>: ")))
                    (cond ((= pa "No"))
                          ((= pa "Comun") (nc:registrar sub "COMUN"))
                          (t (nc:registrar (strcat tm "-" sub) "SUB")))))
                (princ "\nDetalle: primero el tipo de partida si la lleva (ej. C para 503.C),")
                (setq det (nc:sanea (getstring "\n  luego tramo o estructura (ej. C-ALC12). Enter = ninguno: ")))))
            (if (= det "") (setq det nil))
            (setq nom (strcat tm (if sub (strcat "-" sub) "") (if det (strcat "-" det) ""))
                  v   (nc:validar nom))
            (cond
              ((car v)
               (princ (strcat "\nNombre no valido: " nom))
               (foreach e (car v) (princ (strcat "\n  x " e))))
              (t
               (foreach a (cadr v) (princ (strcat "\n  ! " a)))
               (setq pa (nc:partida nom (caddr v)))
               (if (/= (car pa) "")
                 (princ (strcat "\n  Partida " (car pa) " (" (cadr pa) ", se mide por " (caddr pa) ")"
                                (if (vl-string-search "?" (car pa))
                                    "  <- falta el tipo en el DETALLE" ""))))
               (setq doc (vla-get-ActiveDocument (vlax-get-acad-object)))
               (vla-StartUndoMark doc)
               (if (or (not (tblsearch "LAYER" nom))
                       (nc:si-no (strcat "\nLa capa " nom " ya existe. Aplicar propiedades del catalogo?") "No"))
                 (nc:aplicar nom (nc:props nom (caddr v))))
               (setvar "CLAYER" nom)
               (vla-EndUndoMark doc)
               (princ (strcat "\nCapa actual: " nom))))))))))
  (princ))

(defun nc:equiv (nom) (cdr (assoc (strcase nom) *NC:EQ*)))

(defun nc:revisar-capa (nom / eq v)
  ;; devuelve (estado detalle)
  (setq eq (nc:equiv nom))
  (if (and eq (/= (strcase (nth 2 eq)) "MANTENER"))
    (list (strcase (nth 2 eq)) (strcat "-> " (nth 1 eq) "  " (nc:campo eq 4)))
    (progn
      (setq v (nc:validar nom))
      (cond ((car v)  (list "NO CUMPLE" (car (car v))))
            ((cadr v) (list "OK (aviso)" (car (cadr v))))
            (t        (list "OK" ""))))))

(defun c:NCVAL (/ m nom r v d n est cnt f h)
  (if (nc:cargar)
    (progn
      (initget "Nombre Dibujo")
      (setq m (cond ((getkword "\nValidar [Nombre/Dibujo] <Dibujo>: ")) ("Dibujo")))
      (if (= m "Nombre")
        (progn
          (setq nom (getstring T "\nNombre de capa: ")
                r   (nc:revisar-capa nom)
                v   (nc:validar nom))
          (princ (strcat "\n" nom ": " (car r) "  " (cadr r)))
          (foreach e (car v) (princ (strcat "\n  x " e)))
          (foreach a (cadr v) (princ (strcat "\n  ! " a))))
        (progn
          (setq d (tblnext "LAYER" T))
          (while d
            (setq nom (cdr (assoc 2 d)))
            (if (not (wcmatch (strcase nom) *NC:IGNORAR*))
              (setq r (cons (cons nom (nc:revisar-capa nom)) r)))
            (setq d (tblnext "LAYER")))
          (setq r (vl-sort r '(lambda (a b) (< (strcase (car a)) (strcase (car b))))))
          (foreach x r
            (princ (strcat "\n" (nc:pad (car x) 30) (nc:pad (cadr x) 12) (caddr x)))
            (setq est (cadr x))
            (if (setq n (assoc est cnt))
              (setq cnt (subst (cons est (1+ (cdr n))) n cnt))
              (setq cnt (cons (cons est 1) cnt))))
          (princ (strcat "\n\nResumen (" (itoa (length r)) " capas):"))
          (foreach c (reverse cnt) (princ (strcat "\n  " (nc:pad (car c) 12) (itoa (cdr c)))))
          (if (= (getvar "DWGTITLED") 1)
            (progn
              (setq f (strcat (getvar "DWGPREFIX") (vl-filename-base (getvar "DWGNAME"))
                              "_capas_revision.csv"))
              (if (setq h (nc:abrir f "w"))
                (progn
                  (write-line "Capa;Estado;Detalle" h)
                  (foreach x r (write-line (nc:unir (list (car x) (cadr x) (caddr x)) ";") h))
                  (close h)
                  (princ (strcat "\nReporte: " f))))))))))
  (princ))

(defun c:NCMIGRAR (/ d nom eq ok conf doc lay props v)
  (if (nc:cargar)
    (progn
      (setq d (tblnext "LAYER" T))
      (while d
        (setq nom (cdr (assoc 2 d)) eq (nc:equiv nom))
        (if (and eq (= (strcase (nth 2 eq)) "RENOMBRAR"))
          (if (tblsearch "LAYER" (nth 1 eq))
            (setq conf (cons (list nom (nth 1 eq)) conf))
            (setq ok (cons (list nom (nth 1 eq) (nc:campo eq 4)) ok))))
        (setq d (tblnext "LAYER")))
      (if conf
        (progn
          (princ "\nYa existe la capa destino (unir a mano con LAYMRG):")
          (foreach c conf (princ (strcat "\n  " (car c) " -> " (cadr c))))))
      (if (null ok)
        (princ "\nNo hay capas para renombrar en este dibujo.")
        (progn
          (princ "\nSe renombraran:")
          (foreach c ok (princ (strcat "\n  " (nc:pad (car c) 24) "-> " (nc:pad (cadr c) 22) (caddr c))))
          (princ "\nOjo: las rutinas LISP que usan el nombre antiguo deben actualizarse (ver nota).")
          (if (nc:si-no "\nRenombrar ahora?" "No")
            (progn
              (setq props (nc:si-no "\nAplicar tambien color, tipo de linea y grosor del catalogo?" "No")
                    doc   (vla-get-ActiveDocument (vlax-get-acad-object)))
              (vla-StartUndoMark doc)
              (foreach c ok
                (setq lay (vla-Item (vla-get-Layers doc) (car c)))
                (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-put-Name (list lay (cadr c))))
                  (princ (strcat "\n  No se pudo renombrar " (car c) "."))
                  (progn
                    (if props
                      (progn (setq v (nc:validar (cadr c)))
                             (nc:aplicar (cadr c) (nc:props (cadr c) (caddr v)))))
                    (princ (strcat "\n  " (car c) " -> " (cadr c))))))
              (vla-EndUndoMark doc)))))))
  (princ))

;;; ---------------- Metrado por capa ----------------
;;; Suma por capa: objetos, longitud, area (cerradas, sombreados, regiones),
;;; volumen (solidos 3D) y cantidad (bloques y puntos). Con la partida del
;;; catalogo elige la cantidad que corresponde (AREA, LONG, CANT, VOL) y la
;;; pasa a la unidad de la partida (km, ha). No cambia el dibujo.
(defun nc:medir (e / ed tip o r)
  ;; devuelve (longitud area volumen cantidad)
  (setq ed (entget e) tip (cdr (assoc 0 ed)) o (vlax-ename->vla-object e))
  (cond
    ((member tip '("INSERT" "POINT" "AECC_COGO_POINT")) (list 0.0 0.0 0.0 1))
    ((member tip '("HATCH" "REGION"))
     (setq r (vl-catch-all-apply 'vla-get-Area (list o)))
     (list 0.0 (if (vl-catch-all-error-p r) 0.0 r) 0.0 0))
    ((= tip "3DSOLID")
     (setq r (vl-catch-all-apply 'vla-get-Volume (list o)))
     (list 0.0 0.0 (if (vl-catch-all-error-p r) 0.0 r) 0))
    ((member tip '("LINE" "ARC" "LWPOLYLINE" "POLYLINE" "SPLINE" "CIRCLE" "ELLIPSE"))
     (list (vlax-curve-getDistAtParam e (vlax-curve-getEndParam e))
           (if (vlax-curve-isClosed e) (vlax-curve-getArea e) 0.0)
           0.0 0))
    (t (list 0.0 0.0 0.0 0))))

(defun nc:num (x) (rtos x 2 3))

(defun c:NCMETRAR (/ ss i e lay m acc fila v pa med q und res tot f h n k a)
  (if (nc:cargar)
    (progn
      (princ "\nSeleccione los objetos a metrar (Enter = todo el espacio actual): ")
      (if (not (setq ss (ssget)))
        (setq ss (ssget "_X" (list (cons 410 (getvar "CTAB"))))))
      (if (not ss)
        (princ "\nNo hay objetos.")
        (progn
          ;; acumular por capa: (CAPA n long area vol cant)
          (setq i -1)
          (while (setq e (ssname ss (setq i (1+ i))))
            (setq lay (cdr (assoc 8 (entget e))) m (nc:medir e))
            (if (setq fila (assoc lay acc))
              (setq acc (subst (list lay (1+ (nth 1 fila))
                                     (+ (nth 2 fila) (nth 0 m)) (+ (nth 3 fila) (nth 1 m))
                                     (+ (nth 4 fila) (nth 2 m)) (+ (nth 5 fila) (nth 3 m)))
                               fila acc))
              (setq acc (cons (list lay 1 (nth 0 m) (nth 1 m) (nth 2 m) (nth 3 m)) acc))))
          (setq acc (vl-sort acc '(lambda (a b) (< (strcase (car a)) (strcase (car b))))))
          ;; cantidad segun la partida
          (foreach a acc
            (setq v (nc:validar (car a)) pa (list "" "" "") q nil)
            (if (null (car v)) (setq pa (nc:partida (car a) (caddr v))))
            (setq med (caddr pa) und (strcase (cadr pa)))
            (setq q (cond ((= med "AREA") (nth 3 a))
                          ((= med "LONG") (nth 2 a))
                          ((= med "VOL")  (nth 4 a))
                          ((= med "CANT") (if (> (nth 5 a) 0) (nth 5 a) (nth 1 a)))))
            (if q
              (setq q (cond ((and (= med "LONG") (= und "KM")) (/ q 1000.0))
                            ((and (= med "AREA") (= und "HA")) (/ q 10000.0))
                            (t (float q)))))
            (setq res (cons (list (car a) (car pa) (cadr pa) med q a) res)))
          (setq res (reverse res))
          ;; resumen por partida
          (foreach r res
            (if (and (nth 4 r) (/= (nth 1 r) ""))
              (progn
                (setq k (strcat (nth 1 r) "|" (nth 2 r)))
                (if (setq n (assoc k tot))
                  (setq tot (subst (cons k (+ (cdr n) (nth 4 r))) n tot))
                  (setq tot (cons (cons k (nth 4 r)) tot))))))
          (setq tot (vl-sort tot '(lambda (a b) (< (car a) (car b)))))
          (princ (strcat "\n\n" (nc:pad "Capa" 30) (nc:pad "Partida" 10) (nc:pad "Und" 6)
                         (nc:pad "Cantidad" 14) "Obj."))
          (foreach r res
            (princ (strcat "\n" (nc:pad (nth 0 r) 30) (nc:pad (nth 1 r) 10) (nc:pad (nth 2 r) 6)
                           (nc:pad (if (nth 4 r) (nc:num (nth 4 r)) "-") 14)
                           (itoa (nth 1 (nth 5 r))))))
          (princ "\n\nResumen por partida:")
          (foreach x tot
            (setq k (nc:split (car x) "|"))
            (princ (strcat "\n  " (nc:pad (car k) 10) (nc:pad (cadr k) 6) (nc:num (cdr x)))))
          (princ "\n(AREA en secciones = m2 por seccion; el volumen se obtiene entre secciones.)")
          ;; archivos
          (if (= (getvar "DWGTITLED") 1)
            (progn
              (setq f (strcat (getvar "DWGPREFIX") (vl-filename-base (getvar "DWGNAME"))
                              "_metrado_capas.csv"))
              (if (setq h (nc:abrir f "w"))
                (progn
                  (write-line "Capa;Partida;Unidad;Medicion;Cantidad;Objetos;Longitud;Area;Volumen;Bloques" h)
                  (foreach r res
                    (setq a (nth 5 r))
                    (write-line (nc:unir (list (nth 0 r) (nth 1 r) (nth 2 r) (nth 3 r)
                                               (if (nth 4 r) (nc:num (nth 4 r)) "")
                                               (itoa (nth 1 a)) (nc:num (nth 2 a)) (nc:num (nth 3 a))
                                               (nc:num (nth 4 a)) (itoa (nth 5 a))) ";") h))
                  (write-line "" h)
                  (write-line "Partida;Unidad;Cantidad" h)
                  (foreach x tot
                    (setq k (nc:split (car x) "|"))
                    (write-line (nc:unir (list (car k) (cadr k) (nc:num (cdr x))) ";") h))
                  (close h)
                  (princ (strcat "\nReporte: " f)))
                (princ (strcat "\nNo se pudo escribir " f " (abierto en Excel?)."))))
            (princ "\nGuarde el dibujo para escribir el reporte CSV."))))))
  (princ))

(princ "\nNomCapas cargado: NCAPA, NCMETRAR, NCVAL, NCMIGRAR, NCCODIGO, NCLISTA.")
(princ)
