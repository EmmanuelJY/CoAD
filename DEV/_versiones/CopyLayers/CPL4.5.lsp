;;; ==========================================================================
;;; COMANDO: CPL (Copy to Layer) v4.5
;;; DESCRIPCIÓN: Copia, transfiere o respalda objetos filtrados (líneas,
;;;              polilíneas, bloques, textos, etc.) entre capas, con
;;;              selección continua.
;;;
;;; FUNCIONAMIENTO
;;;   Al ejecutar CPL la selección queda activa y las opciones están siempre
;;;   visibles en la línea de comandos:
;;;     [MODO ... | Múltiple] Seleccione objetos o [Modo/Seleccion/Configurar] <Generar>:
;;;   - Clic sobre un objeto      -> lo selecciona.
;;;   - Clic en vacío + esquina   -> ventana (izq.->der.) o captura (der.->izq.).
;;;   - Modo                      -> lista de Entrada dinámica
;;;                                  [Copiar/Transferir/Respaldo].
;;;   - Seleccion                 -> lista de Entrada dinámica
;;;                                  [Multiple/Uno-a-uno].
;;;   - Configurar                -> cuadro de diálogo dividido por modo.
;;;
;;; FORMAS DE SELECCIÓN
;;;   Múltiple (por defecto) -> los objetos se acumulan (resaltados); ENTER o
;;;                             ESPACIO genera las copias y el comando sigue.
;;;   Uno a uno              -> cada clic/ventana se procesa de inmediato.
;;;   En ambas, ENTER/ESPACIO sin objetos pendientes termina el comando.
;;;   Si se cambia el modo, la forma de selección o la configuración con
;;;   objetos pendientes, esa selección se descarta.
;;;
;;; MODOS
;;;   Copiar      Copia los objetos de la capa origen a la capa destino.
;;;   Transferir  Pasa los objetos de su capa origen a su capa destino;
;;;               una casilla define si se BORRAN o se CONSERVAN los
;;;               originales.
;;;   Respaldo    Copia cada objeto a una capa de respaldo creada a partir de
;;;               su capa original:  <Capa><Sufijo><Nº>   ej. L110_RESP01
;;;               La capa hereda color, tipo de línea, grosor, ploteo y
;;;               descripción. Cada ejecución de CPL usa el siguiente número.
;;;
;;; CONFIGURACIÓN
;;;   Vive en variables GLOBALES (*cpl_...*): se conserva entre ejecuciones
;;;   mientras el dibujo esté abierto. También se guarda en el registro
;;;   (setenv) como valor inicial para la próxima vez que se cargue el archivo.
;;; ==========================================================================

(vl-load-com)

;;; --------------------------------------------------------------------------
;;; VARIABLES GLOBALES
;;; --------------------------------------------------------------------------
;;;  *cpl_modo*   Modo activo: "Copiar" | "Transferir" | "Respaldo"
;;;  *cpl_selmodo* Forma de selección: "Multiple" (defecto) | "Uno-a-uno"
;;;  *cpl_types*  Cadena de "1"/"0", una posición por tipo de objeto
;;;  -- Copiar --
;;;  *cpl_src*    Capa(s) origen
;;;  *cpl_dst*    Capa destino
;;;  -- Transferir --
;;;  *cpl_tsrc*   Capa(s) origen
;;;  *cpl_tdst*   Capa destino
;;;  *cpl_tdel*   "1" = borrar originales / "0" = conservar
;;;  -- Respaldo --
;;;  *cpl_bsrc*   Capa(s) origen
;;;  *cpl_bksuf*  Sufijo de las capas de respaldo

;;; Tipos de objeto:  (filtro DXF   etiqueta larga   etiqueta corta)
(setq *cpl:tipos*
  '(("LINE"               "Líneas"                        "Líneas")
    ("LWPOLYLINE"         "Polilíneas"                    "Polilíneas")
    ("POLYLINE"           "Polilíneas 2D/3D (antiguas)"   "Pol.2D/3D")
    ("ARC"                "Arcos"                         "Arcos")
    ("CIRCLE"             "Círculos"                      "Círculos")
    ("ELLIPSE"            "Elipses"                       "Elipses")
    ("SPLINE"             "Splines"                       "Splines")
    ("INSERT"             "Bloques"                       "Bloques")
    ("TEXT"               "Textos"                        "Textos")
    ("MTEXT"              "Textos múltiples"              "TextosM")
    ("HATCH"              "Sombreados"                    "Sombreados")
    ("DIMENSION"          "Cotas"                         "Cotas")
    ("LEADER,MULTILEADER" "Directrices"                   "Directrices")
    ("POINT"              "Puntos"                        "Puntos")
   )
)

;;; --------------------------------------------------------------------------
;;; UTILIDADES
;;; --------------------------------------------------------------------------
(defun cpl:pad (n)
  (if (< n 10) (strcat "0" (itoa n)) (itoa n))
)

;; Escapa caracteres comodín para usar un texto literal en wcmatch/ssget
(defun cpl:wcesc (s / r c i)
  (setq r "" i 1)
  (repeat (strlen s)
    (setq c (substr s i 1))
    (if (member c '("#" "@" "." "*" "?" "~" "[" "]" "-" "," "`"))
      (setq r (strcat r "`" c))
      (setq r (strcat r c))
    )
    (setq i (1+ i))
  )
  r
)

(defun cpl:tiene-comodin (s)
  (vl-some '(lambda (c) (vl-string-search c s)) '("*" "?" "," "#" "@" "~" "["))
)

(defun cpl:tipos-defecto (/ s i)
  (setq s "" i 0)
  (repeat (length *cpl:tipos*)
    (setq s (strcat s (if (< i 3) "1" "0")) i (1+ i))
  )
  s
)

;;; --------------------------------------------------------------------------
;;; CONFIGURACIÓN (globales + valores iniciales desde el registro)
;;; --------------------------------------------------------------------------
(defun cpl:cargar-config (/ s)
  (if (not *cpl_modo*)  (setq *cpl_modo*  (cond ((getenv "CPL_Modo"))  ("Copiar"))))
  (if (not (member *cpl_modo* '("Copiar" "Transferir" "Respaldo"))) (setq *cpl_modo* "Copiar"))
  (if (not *cpl_selmodo*) (setq *cpl_selmodo* (cond ((getenv "CPL_SelModo")) ("Multiple"))))
  (if (not (member *cpl_selmodo* '("Multiple" "Uno-a-uno"))) (setq *cpl_selmodo* "Multiple"))
  (if (not *cpl_src*)   (setq *cpl_src*   (cond ((getenv "CPL_Src"))   ("L110"))))
  (if (not *cpl_dst*)   (setq *cpl_dst*   (cond ((getenv "CPL_Dst"))   ("00-MTR-PERF"))))
  (if (not *cpl_tsrc*)  (setq *cpl_tsrc*  (cond ((getenv "CPL_TSrc"))  ("L110"))))
  (if (not *cpl_tdst*)  (setq *cpl_tdst*  (cond ((getenv "CPL_TDst"))  ("00-MTR-PERF"))))
  (if (not *cpl_tdel*)  (setq *cpl_tdel*  (cond ((getenv "CPL_TDel"))  ("0"))))
  (if (not *cpl_bsrc*)  (setq *cpl_bsrc*  (cond ((getenv "CPL_BSrc"))  ("*"))))
  (if (not *cpl_bksuf*) (setq *cpl_bksuf* (cond ((getenv "CPL_BkSuf")) ("_RESP"))))
  (if (not *cpl_types*)
    (progn
      (setq s (getenv "CPL_Types"))
      (setq *cpl_types*
        (if (and s (= (strlen s) (length *cpl:tipos*)) (vl-string-search "1" s))
          s
          (cpl:tipos-defecto)
        )
      )
    )
  )
)

(defun cpl:guardar-config ()
  (setenv "CPL_Modo"  *cpl_modo*)
  (setenv "CPL_SelModo" *cpl_selmodo*)
  (setenv "CPL_Src"   *cpl_src*)
  (setenv "CPL_Dst"   *cpl_dst*)
  (setenv "CPL_TSrc"  *cpl_tsrc*)
  (setenv "CPL_TDst"  *cpl_tdst*)
  (setenv "CPL_TDel"  *cpl_tdel*)
  (setenv "CPL_BSrc"  *cpl_bsrc*)
  (setenv "CPL_BkSuf" *cpl_bksuf*)
  (setenv "CPL_Types" *cpl_types*)
)

;; "LINE,LWPOLYLINE,..." con los tipos activos
(defun cpl:filtro-tipos (/ r i)
  (setq r nil i 0)
  (foreach tp *cpl:tipos*
    (if (= (substr *cpl_types* (1+ i) 1) "1") (setq r (cons (car tp) r)))
    (setq i (1+ i))
  )
  (if r
    (substr (apply 'strcat (mapcar '(lambda (x) (strcat "," x)) (reverse r))) 2)
  )
)

(defun cpl:resumen-tipos (/ r i)
  (setq r nil i 0)
  (foreach tp *cpl:tipos*
    (if (= (substr *cpl_types* (1+ i) 1) "1") (setq r (cons (caddr tp) r)))
    (setq i (1+ i))
  )
  (cond
    ((null r) "Ninguno")
    ((= (length r) (length *cpl:tipos*)) "Todos")
    (t (substr (apply 'strcat (mapcar '(lambda (x) (strcat ", " x)) (reverse r))) 3))
  )
)

;; Texto corto del modo activo para el mensaje de selección
(defun cpl:etiqueta-modo ()
  (cond
    ((= *cpl_modo* "Copiar")
     (strcat "COPIAR " *cpl_src* " -> " *cpl_dst*))
    ((= *cpl_modo* "Transferir")
     (strcat "TRANSFERIR " *cpl_tsrc* " -> " *cpl_tdst*
             (if (= *cpl_tdel* "1") " (borra originales)" " (conserva originales)")))
    (t
     (strcat "RESPALDO " *cpl_bsrc* " -> <capa>" *cpl_bksuf* "##"))
  )
)

;;; --------------------------------------------------------------------------
;;; CAPAS
;;; --------------------------------------------------------------------------

;; Siguiente número de respaldo libre (busca capas <capa><SUFIJO><N>)
(defun cpl:sig-respaldo (suf / d nm su ls num mx)
  (setq mx 0 su (strcase suf) ls (strlen suf))
  (setq d (tblnext "LAYER" T))
  (while d
    (setq nm (strcase (cdr (assoc 2 d))) num "")
    ;; separa los dígitos finales
    (while (and (> (strlen nm) 0) (wcmatch (substr nm (strlen nm)) "#"))
      (setq num (strcat (substr nm (strlen nm)) num)
            nm  (substr nm 1 (1- (strlen nm))))
    )
    (if (and (/= num "")
             (> (strlen nm) ls)
             (= (substr nm (1+ (- (strlen nm) ls))) su))
      (setq mx (max mx (atoi num)))
    )
    (setq d (tblnext "LAYER"))
  )
  (1+ mx)
)

;; Patrón para reconocer (y excluir) capas de respaldo: *SUF#,*SUF##,*SUF###
(defun cpl:patron-respaldo (/ e)
  (setq e (cpl:wcesc *cpl_bksuf*))
  (strcat "*" e "#,*" e "##,*" e "###")
)

(defun cpl:capa-bloqueada (nombre / d)
  (and (setq d (tblsearch "LAYER" nombre))
       (= 4 (logand 4 (cdr (assoc 70 d)))))
)

(defun cpl:asegurar-capa (nombre)
  (if (not (tblsearch "LAYER" nombre))
    (progn
      (princ (strcat "\nCreando capa: " nombre))
      (not (vl-catch-all-error-p
             (vl-catch-all-apply 'vla-add
               (list (vla-get-layers (vla-get-activedocument (vlax-get-acad-object))) nombre))))
    )
    T
  )
)

;; Crea la capa de respaldo copiando las propiedades de la capa original
(defun cpl:capa-respaldo (orig nueva / lays lo ln)
  (if (tblsearch "LAYER" nueva)
    T
    (progn
      (setq lays (vla-get-layers (vla-get-activedocument (vlax-get-acad-object))))
      (setq ln (vl-catch-all-apply 'vla-add (list lays nueva)))
      (if (vl-catch-all-error-p ln)
        nil
        (progn
          (setq lo (vl-catch-all-apply 'vla-item (list lays orig)))
          (if (not (vl-catch-all-error-p lo))
            (foreach prop '(TrueColor Linetype Lineweight Plottable Description)
              (vl-catch-all-apply
                '(lambda () (vlax-put-property ln prop (vlax-get-property lo prop)))
              )
            )
          )
          T
        )
      )
    )
  )
)

;;; --------------------------------------------------------------------------
;;; OPERACIONES SOBRE OBJETOS
;;; --------------------------------------------------------------------------

;; Mueve los atributos que estaban en la capa del bloque a la nueva capa
(defun cpl:atributos-a (blk capa-orig capa)
  (if (and (vlax-property-available-p blk 'HasAttributes)
           (= (vla-get-HasAttributes blk) :vlax-true))
    (foreach att (vlax-invoke blk 'GetAttributes)
      (if (= (strcase (vla-get-layer att)) capa-orig)
        (vl-catch-all-apply 'vla-put-layer (list att capa))
      )
    )
  )
)

;; Crea una copia del objeto en la capa indicada. Devuelve T si tuvo éxito.
(defun cpl:copiar-a (obj capa / nuevo capa-orig)
  (setq capa-orig (strcase (vla-get-layer obj)))
  (setq nuevo (vl-catch-all-apply 'vla-copy (list obj)))
  (cond
    ((vl-catch-all-error-p nuevo) nil)
    ((vl-catch-all-error-p (vl-catch-all-apply 'vla-put-layer (list nuevo capa)))
     (vl-catch-all-apply 'vla-delete (list nuevo))
     nil
    )
    (t (cpl:atributos-a nuevo capa-orig capa) T)
  )
)

;; Pasa el propio objeto a la capa indicada (equivale a copiar y borrar el
;; original, pero conserva el objeto y su identificador).
(defun cpl:mover-a (obj capa / capa-orig)
  (setq capa-orig (strcase (vla-get-layer obj)))
  (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-put-layer (list obj capa)))
    nil
    (progn (cpl:atributos-a obj capa-orig capa) T)
  )
)

;; Procesa un conjunto de selección según el modo activo.
;; Devuelve (n_correctos n_fallos n_capas_respaldo)
(defun cpl:procesar (ss bknum / i obj lay bl n nfail capas ok)
  (setq i 0 n 0 nfail 0 capas nil)
  (repeat (sslength ss)
    (setq obj (vlax-ename->vla-object (ssname ss i))
          lay (vla-get-layer obj)
          i   (1+ i))
    (setq ok
      (cond
        ((= *cpl_modo* "Copiar")
         (cpl:copiar-a obj *cpl_dst*))
        ((= *cpl_modo* "Transferir")
         (if (= *cpl_tdel* "1")
           (cpl:mover-a obj *cpl_tdst*)
           (cpl:copiar-a obj *cpl_tdst*)))
        (t
         (setq bl (strcat lay *cpl_bksuf* (cpl:pad bknum)))
         (if (and (snvalid bl) (cpl:capa-respaldo lay bl) (cpl:copiar-a obj bl))
           (progn
             (if (not (member (strcase bl) capas)) (setq capas (cons (strcase bl) capas)))
             T
           )
         ))
      )
    )
    (if ok (setq n (1+ n)) (setq nfail (1+ nfail)))
  )
  (list n nfail (length capas))
)

;;; --------------------------------------------------------------------------
;;; FILTROS Y VALIDACIÓN
;;; --------------------------------------------------------------------------

;; Filtro ssget: tipos + capa origen, excluyendo destino y capas de respaldo
(defun cpl:filtro (src dst / flt excl)
  (setq flt (list (cons 0 (cpl:filtro-tipos))))
  (if (and (/= src "") (/= src "*"))
    (setq flt (append flt (list (cons 8 src))))
  )
  (setq excl (list (cons 8 (cpl:patron-respaldo))))
  (if dst (setq excl (cons (cons 8 (cpl:wcesc dst)) excl)))
  (append flt
    (list '(-4 . "<NOT") '(-4 . "<OR"))
    excl
    (list '(-4 . "OR>") '(-4 . "NOT>")))
)

;; Valida el modo activo y devuelve su filtro (o nil si no es válido)
(defun cpl:preparar-modo (/ src dst)
  (cond
    ((= *cpl_modo* "Copiar")     (setq src *cpl_src*  dst *cpl_dst*))
    ((= *cpl_modo* "Transferir") (setq src *cpl_tsrc* dst *cpl_tdst*))
    (t                           (setq src *cpl_bsrc* dst nil))
  )
  (princ (strcat "\n--- MODO " (strcase *cpl_modo*) " | Tipos: " (cpl:resumen-tipos) " ---"))
  (cond
    ((null (cpl:filtro-tipos))
     (princ "\nNo hay tipos de objeto activos. Use Configurar.") nil)
    ((and dst (= (strcase src) (strcase dst)))
     (princ "\nLa capa origen y la capa destino son iguales. Use Configurar.") nil)
    ((and dst (not (cpl:asegurar-capa dst)))
     (princ (strcat "\nNo se pudo crear la capa de destino [" dst "].")) nil)
    (t
     (if (and dst (cpl:capa-bloqueada dst))
       (princ (strcat "\nAtención: la capa destino [" dst "] está bloqueada.")))
     (cpl:filtro src dst)
    )
  )
)

;;; --------------------------------------------------------------------------
;;; SELECCIÓN: clic sobre objeto o ventana/captura desde el punto indicado
;;; --------------------------------------------------------------------------
(defun cpl:seleccionar (p flt / ss p2)
  (setq ss (ssget p flt))
  (if (not ss)
    (progn
      (setq p2 (getcorner p "\nEspecifique la esquina opuesta: "))
      (if p2
        (setq ss (ssget (if (< (car p) (car p2)) "_W" "_C") p p2 flt))
      )
    )
  )
  ss
)

;; Resalta (3) o quita el resaltado (4) de todos los objetos de un conjunto
(defun cpl:resaltar (ss modo / i)
  (if ss
    (progn
      (setq i 0)
      (repeat (sslength ss)
        (redraw (ssname ss i) modo)
        (setq i (1+ i))
      )
    )
  )
)

;;; --------------------------------------------------------------------------
;;; ENTRADA DINÁMICA (usa dynp y dynm, locales de c:CPL)
;;; --------------------------------------------------------------------------
;; Apaga la lista junto al cursor: las opciones solo se ven en la línea de comandos
(defun cpl:dyn-off ()
  (if dynp (setvar "DYNPROMPT" 0))
  (if dynm (setvar "DYNMODE" dynm))
)

;; Enciende la Entrada dinámica para mostrar la lista de modos
(defun cpl:dyn-on ()
  (if dynp (setvar "DYNPROMPT" 1))
  (if (and dynm (<= dynm 0))
    (setvar "DYNMODE" (if (< dynm 0) (abs dynm) 3))
  )
)

;; Restaura los valores originales del usuario
(defun cpl:dyn-restaurar ()
  (if dynp (setvar "DYNPROMPT" dynp))
  (if dynm (setvar "DYNMODE" dynm))
)

(defun cpl:elegir-modo (/ m)
  (cpl:dyn-on)
  (initget "Copiar Transferir Respaldo")
  (setq m (getkword (strcat "\nModo de ejecución [Copiar/Transferir/Respaldo] <" *cpl_modo* ">: ")))
  (cpl:dyn-off)
  (if (and m (/= m *cpl_modo*))
    (progn (setq *cpl_modo* m) (cpl:guardar-config) T)
  )
)

(defun cpl:elegir-seleccion (/ m)
  (cpl:dyn-on)
  (initget "Multiple Uno-a-uno")
  (setq m (getkword (strcat "\nForma de selección [Multiple/Uno-a-uno] <" *cpl_selmodo* ">: ")))
  (cpl:dyn-off)
  (if (and m (/= m *cpl_selmodo*))
    (progn (setq *cpl_selmodo* m) (cpl:guardar-config) T)
  )
)

;; Genera el lote: asigna el número de respaldo si hace falta y procesa
(defun cpl:generar (ss)
  (if (and (= *cpl_modo* "Respaldo") (not bknum))
    (progn
      (setq bknum (cpl:sig-respaldo *cpl_bksuf*))
      (princ (strcat "\n*** Respaldo Nº " (cpl:pad bknum) " para esta ejecución ***"))
    )
  )
  (cpl:ejecutar-lote ss bknum)
)

;;; --------------------------------------------------------------------------
;;; EJECUCIÓN DE UN LOTE (usa doc y en-undo, locales de c:CPL)
;;; --------------------------------------------------------------------------
(defun cpl:ejecutar-lote (ss bknum / r)
  (vla-StartUndoMark doc)
  (setq en-undo T)
  (setq r (cpl:procesar ss bknum))
  (vla-EndUndoMark doc)
  (setq en-undo nil)
  (cond
    ((= *cpl_modo* "Copiar")
     (princ (strcat "\n¡Éxito! Se copiaron " (itoa (car r))
                    " objeto(s) a la capa [" *cpl_dst* "].")))
    ((= *cpl_modo* "Transferir")
     (princ (strcat "\n¡Éxito! Se transfirieron " (itoa (car r))
                    " objeto(s) a la capa [" *cpl_tdst* "]"
                    (if (= *cpl_tdel* "1") " (originales borrados)." " (originales conservados)."))))
    (t
     (princ (strcat "\n¡Éxito! Respaldo Nº " (cpl:pad bknum) ": " (itoa (car r))
                    " objeto(s) en " (itoa (caddr r)) " capa(s) <capa>"
                    *cpl_bksuf* (cpl:pad bknum) ".")))
  )
  (if (> (cadr r) 0)
    (princ (strcat "\n  Atención: " (itoa (cadr r))
                   " objeto(s) no se pudieron procesar (¿capa bloqueada o nombre no válido?).")))
)

;;; --------------------------------------------------------------------------
;;; CUADRO DE DIÁLOGO (se genera en un .dcl temporal)
;;; --------------------------------------------------------------------------
(defun cpl:escribir-dcl (fn / f i mitad)
  (setq mitad (/ (1+ (length *cpl:tipos*)) 2))
  (setq f (open fn "w"))
  (foreach l
    (list
      "cpl_dlg : dialog {"
      "  label = \"CPL - Configuración\";"
      "  : text { key = \"modo_info\"; width = 50; }"
      "  : boxed_column {"
      "    label = \"Tipos de objeto (aplica a todos los modos)\";"
      "    : row {"
      "      : column {"
    )
    (write-line l f)
  )
  (setq i 0)
  (foreach tp *cpl:tipos*
    (if (= i mitad)
      (progn (write-line "      }" f) (write-line "      : column {" f))
    )
    (write-line (strcat "        : toggle { key = \"t" (itoa i) "\"; label = \"" (cadr tp) "\"; }") f)
    (setq i (1+ i))
  )
  (foreach l
    (list
      "      }"
      "    }"
      "    : row {"
      "      : button { key = \"b_all\";  label = \"Marcar todos\"; }"
      "      : button { key = \"b_none\"; label = \"Desmarcar todos\"; }"
      "    }"
      "  }"
      "  : row {"
      "    : boxed_column {"
      "      label = \"Modo Copiar\";"
      "      : edit_box { key = \"cp_src\"; label = \"Capa origen:\";  edit_width = 16; }"
      "      : edit_box { key = \"cp_dst\"; label = \"Capa destino:\"; edit_width = 16; }"
      "      : text { label = \"Copia a la capa destino.\"; }"
      "    }"
      "    : boxed_column {"
      "      label = \"Modo Transferir\";"
      "      : edit_box { key = \"tr_src\"; label = \"Capa origen:\";  edit_width = 16; }"
      "      : edit_box { key = \"tr_dst\"; label = \"Capa destino:\"; edit_width = 16; }"
      "      : toggle { key = \"tr_del\"; label = \"Borrar objetos de la capa original\"; }"
      "    }"
      "    : boxed_column {"
      "      label = \"Modo Respaldo\";"
      "      : edit_box { key = \"bk_src\"; label = \"Capa origen:\";    edit_width = 16; }"
      "      : edit_box { key = \"bk_suf\"; label = \"Sufijo de capa:\"; edit_width = 16; }"
      "      : text { key = \"bk_info\"; width = 32; }"
      "    }"
      "  }"
      "  : text { label = \"Capa origen admite comodines y comas (* = todas las capas).\"; }"
      "  ok_cancel_err;"
      "}"
    )
    (write-line l f)
  )
  (close f)
)

(defun cpl:dlg-marcar (v / i)
  (setq i 0)
  (repeat (length *cpl:tipos*)
    (set_tile (strcat "t" (itoa i)) v)
    (setq i (1+ i))
  )
)

(defun cpl:dlg-ejemplo (/ suf src capa)
  (setq suf  (vl-string-trim " " (get_tile "bk_suf"))
        src  (vl-string-trim " " (get_tile "bk_src"))
        capa (if (or (= src "") (cpl:tiene-comodin src)) "<capa>" src))
  (set_tile "bk_info"
    (cond
      ((= suf "") "Ingrese un sufijo.")
      ((not (snvalid suf)) "Sufijo con caracteres no válidos.")
      (t (strcat "Próximo: " capa suf
                 (cpl:pad (cpl:sig-respaldo suf))))
    )
  )
)

(defun cpl:dlg-aceptar (/ s i cs cd ts td bs suf)
  (setq s "" i 0)
  (repeat (length *cpl:tipos*)
    (setq s (strcat s (get_tile (strcat "t" (itoa i)))) i (1+ i))
  )
  (setq cs  (vl-string-trim " " (get_tile "cp_src"))
        cd  (vl-string-trim " " (get_tile "cp_dst"))
        ts  (vl-string-trim " " (get_tile "tr_src"))
        td  (vl-string-trim " " (get_tile "tr_dst"))
        bs  (vl-string-trim " " (get_tile "bk_src"))
        suf (vl-string-trim " " (get_tile "bk_suf")))
  (cond
    ((not (vl-string-search "1" s))
     (set_tile "error" "Seleccione al menos un tipo de objeto."))
    ((= cs "")
     (set_tile "error" "Copiar: indique la capa origen."))
    ((not (snvalid cd))
     (set_tile "error" "Copiar: la capa destino no es válida."))
    ((= (strcase cs) (strcase cd))
     (set_tile "error" "Copiar: origen y destino son iguales."))
    ((= ts "")
     (set_tile "error" "Transferir: indique la capa origen."))
    ((not (snvalid td))
     (set_tile "error" "Transferir: la capa destino no es válida."))
    ((= (strcase ts) (strcase td))
     (set_tile "error" "Transferir: origen y destino son iguales."))
    ((= bs "")
     (set_tile "error" "Respaldo: indique la capa origen (* = todas)."))
    ((or (= suf "") (not (snvalid suf)))
     (set_tile "error" "Respaldo: sufijo vacío o con caracteres no válidos."))
    (t
     (setq *cpl_types* s
           *cpl_src*   cs
           *cpl_dst*   cd
           *cpl_tsrc*  ts
           *cpl_tdst*  td
           *cpl_tdel*  (get_tile "tr_del")
           *cpl_bsrc*  bs
           *cpl_bksuf* suf)
     (cpl:guardar-config)
     (done_dialog 1)
    )
  )
)

;; Devuelve T si se aceptaron cambios
(defun cpl:dialogo (/ fn id i res)
  (setq fn (vl-filename-mktemp "cpl" nil ".dcl"))
  (cpl:escribir-dcl fn)
  (setq id (load_dialog fn))
  (if (or (< id 0) (not (new_dialog "cpl_dlg" id)))
    (progn
      (princ "\nNo se pudo cargar el cuadro de diálogo.")
      (if (>= id 0) (unload_dialog id))
    )
    (progn
      (set_tile "modo_info" (strcat "Modo activo: " *cpl_modo* "   (se cambia con la opción Modo)"))
      (setq i 0)
      (repeat (length *cpl:tipos*)
        (set_tile (strcat "t" (itoa i)) (substr *cpl_types* (1+ i) 1))
        (setq i (1+ i))
      )
      (set_tile "cp_src" *cpl_src*)
      (set_tile "cp_dst" *cpl_dst*)
      (set_tile "tr_src" *cpl_tsrc*)
      (set_tile "tr_dst" *cpl_tdst*)
      (set_tile "tr_del" *cpl_tdel*)
      (set_tile "bk_src" *cpl_bsrc*)
      (set_tile "bk_suf" *cpl_bksuf*)
      (cpl:dlg-ejemplo)
      (action_tile "b_all"  "(cpl:dlg-marcar \"1\")")
      (action_tile "b_none" "(cpl:dlg-marcar \"0\")")
      (action_tile "bk_suf" "(cpl:dlg-ejemplo)")
      (action_tile "bk_src" "(cpl:dlg-ejemplo)")
      (action_tile "accept" "(cpl:dlg-aceptar)")
      (action_tile "cancel" "(done_dialog 0)")
      (setq res (start_dialog))
      (unload_dialog id)
      (princ (if (= res 1) "\nConfiguración actualizada." "\nConfiguración sin cambios."))
    )
  )
  (vl-file-delete fn)
  (= res 1)
)

;;; --------------------------------------------------------------------------
;;; COMANDO PRINCIPAL
;;; --------------------------------------------------------------------------
(defun c:CPL (/ *error* doc en-undo dynp dynm osm salir p flt sucio bknum
                ss pend np e i n suf-ant)

  (setq doc (vla-get-activedocument (vlax-get-acad-object)))

  ;; Manejo de errores: quita el resaltado, cierra el UNDO y restaura variables
  (defun *error* (msg)
    (if pend (cpl:resaltar pend 4))
    (if en-undo (vla-EndUndoMark doc))
    (cpl:dyn-restaurar)
    (if osm (setvar "OSMODE" osm))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*EXIT*,*BREAK*")))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  (cpl:cargar-config)

  ;; Guarda la Entrada dinámica del usuario y oculta la lista junto al cursor
  (setq dynp (getvar "DYNPROMPT")
        dynm (getvar "DYNMODE"))
  (cpl:dyn-off)

  ;; Sin referencias a objetos mientras se selecciona (se restauran al salir)
  (setq osm (getvar "OSMODE"))
  (setvar "OSMODE" (logior osm 16384))

  (princ "\n*** CPL: seleccione objetos; ENTER/ESPACIO genera las copias; ENTER sin selección termina ***")
  (setq sucio T salir nil pend (ssadd))

  (while (not salir)
    ;; Recalcula el filtro cuando cambia el modo o la configuración
    (if sucio (setq flt (cpl:preparar-modo) sucio nil))

    (setq np (sslength pend))
    (initget "Modo Seleccion Configurar")
    (setq p (getpoint
              (strcat "\n[" (cpl:etiqueta-modo) " | "
                      (if (= *cpl_selmodo* "Multiple") "Múltiple" "Uno a uno") "] "
                      (if (> np 0) (strcat "(" (itoa np) " seleccionado(s)) ") "")
                      "Seleccione objetos o [Modo/Seleccion/Configurar] <"
                      (if (> np 0) "Generar" "Salir") ">: ")))

    (cond
      ;; ENTER / ESPACIO
      ((null p)
       (if (> np 0)
         ;; Hay selección acumulada -> se generan las copias y se continúa
         (progn
           (cpl:resaltar pend 4)
           (cpl:generar pend)
           (setq pend (ssadd))
         )
         ;; Sin selección -> fin del comando
         (setq salir T)
       )
      )

      ((= p "Modo")
       (if (cpl:elegir-modo)
         (progn
           (setq sucio T)
           (if (> np 0)
             (progn
               (cpl:resaltar pend 4)
               (setq pend (ssadd))
               (princ "\nSelección descartada por cambio de modo.")
             )
           )
         )
       )
      )

      ((= p "Seleccion")
       (if (and (cpl:elegir-seleccion) (> np 0))
         (progn
           (cpl:resaltar pend 4)
           (setq pend (ssadd))
           (princ "\nSelección descartada por cambio de forma de selección.")
         )
       )
      )

      ((= p "Configurar")
       (setq suf-ant *cpl_bksuf*)
       (if (cpl:dialogo)
         (progn
           (setq sucio T)
           (if (> np 0)
             (progn
               (cpl:resaltar pend 4)
               (setq pend (ssadd))
               (princ "\nSelección descartada por cambio de configuración.")
             )
           )
         )
       )
       ;; Si cambió el sufijo, el número de respaldo se recalcula
       (if (/= suf-ant *cpl_bksuf*) (setq bknum nil))
      )

      ((not flt)
       (princ "\nLa configuración del modo actual no es válida. Use Configurar.")
      )

      ;; Punto -> clic sobre objeto o ventana/captura
      (t
       (setq ss (cpl:seleccionar p flt))
       (cond
         ((not ss)
          (princ "\nNingún objeto válido seleccionado."))
         ;; UNO A UNO: se procesa de inmediato
         ((= *cpl_selmodo* "Uno-a-uno")
          (cpl:generar ss))
         ;; MÚLTIPLE: se acumula hasta ENTER/ESPACIO
         (t
          (progn
           (setq i 0 n 0)
           (repeat (sslength ss)
             (setq e (ssname ss i) i (1+ i))
             (if (not (ssmemb e pend))
               (progn (ssadd e pend) (redraw e 3) (setq n (1+ n)))
             )
           )
           (princ (strcat "\n" (itoa n) " objeto(s) agregado(s), "
                          (itoa (sslength pend)) " en total."))
          ))
       )
      )
    )
  )

  (setvar "OSMODE" osm)
  (cpl:dyn-restaurar)
  (princ "\nComando CPL finalizado.")
  (princ)
)

(princ "\nCPL v4.5 cargado. Escriba CPL para ejecutar.")
(princ)
