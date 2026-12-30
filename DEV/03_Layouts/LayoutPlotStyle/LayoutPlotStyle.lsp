;;; =====================================================================
;;; LayoutPlotStyle.lsp  -  Comando: LPS  (otros: -LPS, LPSHELP)
;;; ---------------------------------------------------------------------
;;; @herramienta LayoutPlotStyle
;;; @version     1.1 2026-12-30
;;; @prefijo     LPS
;;; @comandos    LPS, -LPS, LPSHELP
;;; @requiere    (nada)
;;; @datos-dwg   (nada) - solo cambia la configuracion de trazado de los layouts
;;; @probado     sin probar
;;; ---------------------------------------------------------------------
;;; Cambia la tabla de estilos de trazado (CTB / STB) de varios layouts a
;;; la vez: todos o los elegidos en una lista. Propone monochrome. Permite
;;; guardar perfiles (tabla y, si se quiere, impresora y papel) para
;;; reusarlos en otros dibujos. Todo se deshace con un solo U.
;;; Uso: APPLOAD -> LayoutPlotStyle.lsp -> LPS
;;; =====================================================================

(vl-load-com)
(setq *LPS:VERSION* "1.1 2026-12-30")

;;; ---------------- CONFIGURACION ----------------
(setq *LPS:DEFAULT* "monochrome")   ; tabla propuesta la primera vez (sin extension)
(setq *LPS:NONE* "(ninguna)")

;;; Carpeta de perfiles. *LPS:DIR* permite usar otra (pruebas, carpeta compartida)
(defun LPS:dir (/ d)
  (if *LPS:DIR*
    *LPS:DIR*
    (progn
      (setq d (strcat (getenv "APPDATA") "\\CoAD"))
      (vl-mkdir d)
      (setq d (strcat d "\\LayoutPlotStyle"))
      (vl-mkdir d)
      d)))

;;; ---------------- ARCHIVOS ----------------
(defun LPS:read-file (name / f s v out)
  (if (setq f (open (strcat (LPS:dir) "\\" name) "r"))
    (progn
      (while (setq s (read-line f))
        (setq v (vl-catch-all-apply 'read (list s)))
        (if (and v (not (vl-catch-all-error-p v))) (setq out (cons v out))))
      (close f)))
  (reverse out))

(defun LPS:write-file (name items / f)
  (if (setq f (open (strcat (LPS:dir) "\\" name) "w"))
    (progn
      (foreach i items (write-line (vl-prin1-to-string i) f))
      (close f)
      T)
    (progn (princ "\nNo se pudo escribir en la carpeta de perfiles.") nil)))

;;; ---------------- PERFILES ----------------
(defun LPS:val (k p) (cdr (assoc k p)))
(defun LPS:presets () (LPS:read-file "presets.txt"))

(defun LPS:find-preset (name / r)
  (foreach p (LPS:presets)
    (if (= (strcase (LPS:val "name" p)) (strcase name)) (setq r p)))
  r)

(defun LPS:remove-preset (name)
  (LPS:write-file "presets.txt"
    (vl-remove-if
      '(lambda (p) (= (strcase (LPS:val "name" p)) (strcase name)))
      (LPS:presets))))

;;; lay = objeto layout del que se copian impresora y papel, o nil
(defun LPS:save-preset (name ctb show lay / p)
  (setq p (list (cons "name" name) (cons "ctb" ctb) (cons "show" show)))
  (if lay
    (setq p (append p (list (cons "dev" (vla-get-ConfigName lay))
                            (cons "media" (vla-get-CanonicalMediaName lay))))))
  (LPS:remove-preset name)
  (LPS:write-file "presets.txt" (append (LPS:presets) (list p))))

;;; ---------------- LAYOUTS Y TABLAS ----------------
(defun LPS:doc () (vla-get-ActiveDocument (vlax-get-acad-object)))

(defun LPS:layouts (/ out)
  (vlax-for l (vla-get-Layouts (LPS:doc))
    (if (= (vla-get-ModelType l) :vlax-false) (setq out (cons l out))))
  (vl-sort out '(lambda (a b) (< (vla-get-TabOrder a) (vla-get-TabOrder b)))))

;;; PSTYLEMODE 1 = dibujo por color (ctb); 0 = por nombre (stb)
(defun LPS:ext () (if (= (getvar "PSTYLEMODE") 1) ".ctb" ".stb"))

(defun LPS:tables (/ lay r ext)
  (setq lay (vla-get-ActiveLayout (LPS:doc)) ext (strcat "*" (strcase (LPS:ext))))
  (vl-catch-all-apply 'vla-RefreshPlotDeviceInfo (list lay))
  (setq r (vl-catch-all-apply
            '(lambda ()
               (vlax-safearray->list (vlax-variant-value (vla-GetPlotStyleTableNames lay))))
            nil))
  (if (vl-catch-all-error-p r)
    nil
    (acad_strlsort (vl-remove-if-not '(lambda (s) (wcmatch (strcase s) ext)) r))))

;;; Nombre exacto de la tabla (acepta sin extension), o nil
(defun LPS:match-table (s tables / a b r)
  (setq a (strcase s) b (strcase (strcat s (LPS:ext))))
  (foreach x tables
    (if (or (= (strcase x) a) (= (strcase x) b)) (setq r x)))
  r)

(defun LPS:default-table (tables / prev)
  (setq prev (car (LPS:read-file "last.txt")))
  (cond
    ((if prev (LPS:match-table prev tables)))
    ((LPS:match-table *LPS:DEFAULT* tables))
    ((car tables))
    (*LPS:NONE*)))

;;; ---------------- FILTRO Y RANGOS ----------------
(defun LPS:split (s seps / c acc out i)
  (setq i 1 acc "")
  (repeat (strlen s)
    (setq c (substr s i 1) i (1+ i))
    (if (vl-string-search c seps)
      (progn
        (if (/= acc "") (setq out (cons acc out)))
        (setq acc ""))
      (setq acc (strcat acc c))))
  (if (/= acc "") (setq out (cons acc out)))
  (reverse out))

;;; Varios terminos con ",", "!" niega, "=" exacto, * y ? comodines
(defun LPS:match-name (name filter / n terms pos neg hit)
  (setq n (strcase name) terms (LPS:split (strcase filter) ",;"))
  (foreach w terms
    (setq w (vl-string-trim " " w))
    (cond
      ((= w ""))
      ((= (substr w 1 1) "!") (setq neg (cons (substr w 2) neg)))
      (T (setq pos (cons w pos)))))
  (setq hit (or (null pos) (vl-some '(lambda (w) (LPS:term n w)) pos)))
  (and hit (not (vl-some '(lambda (w) (LPS:term n w)) neg))))

(defun LPS:term (n w)
  (cond
    ((= w "") nil)
    ((= (substr w 1 1) "=") (= n (substr w 2)))
    ((or (vl-string-search "*" w) (vl-string-search "?" w)) (wcmatch n w))
    (T (if (vl-string-search w n) T))))

;;; "1,3,5-8" -> indices base 0. nil si el texto no es una lista de numeros
(defun LPS:ranges (s total / out ok parts a b i)
  (setq ok T)
  (foreach tk (LPS:split s ",; ")
    (setq parts (LPS:split tk "-"))
    (if (and parts (<= (length parts) 2)
             (vl-every '(lambda (x) (wcmatch x "#,##,###,####")) parts))
      (progn
        (setq a (atoi (car parts)) b (atoi (last parts)) i (min a b))
        (while (<= i (max a b))
          (if (and (>= i 1) (<= i total) (not (member (1- i) out)))
            (setq out (cons (1- i) out)))
          (setq i (1+ i))))
      (setq ok nil)))
  (if ok (vl-sort out '<)))

;;; "Todos", numeros o nombres con comodines -> lista de objetos layout
(defun LPS:select (s lays / idx)
  (cond
    ((or (= s "") (= (strcase s) "TODOS") (= s "*")) lays)
    ((setq idx (LPS:ranges s (length lays)))
     (mapcar '(lambda (i) (nth i lays)) idx))
    (T (vl-remove-if-not '(lambda (l) (LPS:match-name (vla-get-Name l) s)) lays))))

;;; ---------------- APLICAR ----------------
(defun LPS:try (fn args)
  (not (vl-catch-all-error-p (vl-catch-all-apply fn args))))

;;; spec = perfil: "ctb", "show" (1/0) y, opcionales, "dev" y "media"
(defun LPS:apply-one (l spec / name ctb dev media ok)
  (setq name (vla-get-Name l)
        ctb (LPS:val "ctb" spec)
        dev (LPS:val "dev" spec)
        media (LPS:val "media" spec)
        ok T)
  (if (and dev (/= dev ""))
    (if (LPS:try 'vla-put-ConfigName (list l dev))
      (progn
        (vl-catch-all-apply 'vla-RefreshPlotDeviceInfo (list l))
        (if (and media (/= media "")
                 (not (LPS:try 'vla-put-CanonicalMediaName (list l media))))
          (LPS:warn (strcat name ": la impresora no tiene el papel " media))))
      (LPS:warn (strcat name ": no se encontro la impresora " dev))))
  (if (not (LPS:try 'vla-put-StyleSheet (list l (if (= ctb *LPS:NONE*) "" ctb))))
    (progn (LPS:warn (strcat name ": no acepto la tabla " ctb)) (setq ok nil))
    (progn
      (vl-catch-all-apply 'vla-put-PlotWithPlotStyles (list l :vlax-true))
      (vl-catch-all-apply 'vla-put-ShowPlotStyles
        (list l (if (= (LPS:val "show" spec) 1) :vlax-true :vlax-false)))))
  ok)

(defun LPS:warn (s) (setq *LPS:WARNINGS* (cons s *LPS:WARNINGS*)))

(defun LPS:show-warnings ()
  (if *LPS:WARNINGS*
    (progn
      (princ (strcat "\n--- " (itoa (length *LPS:WARNINGS*)) " aviso(s) ---"))
      (foreach s (reverse *LPS:WARNINGS*) (princ (strcat "\n  - " s)))))
  (setq *LPS:WARNINGS* nil))

;;; Aplica con un solo U y devuelve el numero de layouts cambiados
(defun LPS:apply (lays spec / *error* doc n)
  (setq doc (LPS:doc) n 0 *LPS:WARNINGS* nil)
  (defun *error* (msg)
    (vl-catch-all-apply 'vla-EndUndoMark (list doc))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*")))
      (princ (strcat "\nError: " msg)))
    (LPS:show-warnings)
    (princ))
  (vla-StartUndoMark doc)
  (foreach l lays
    (if (LPS:apply-one l spec) (setq n (1+ n))))
  (vl-catch-all-apply 'vla-Regen (list doc acAllViewports))
  (vla-EndUndoMark doc)
  (LPS:write-file "last.txt" (list (LPS:val "ctb" spec)))
  (princ (strcat "\n" (itoa n) " de " (itoa (length lays)) " layout(s) con "
                 (LPS:val "ctb" spec) ", "
                 (itoa (length *LPS:WARNINGS*)) " aviso(s)."))
  (LPS:show-warnings)
  n)

;;; Muestra el plan y pide confirmacion
(defun LPS:confirm (lays spec / r)
  (princ (strcat "\nPlan: tabla " (LPS:val "ctb" spec)
                 (if (LPS:val "dev" spec)
                   (strcat ", impresora " (LPS:val "dev" spec) ", papel " (LPS:val "media" spec))
                   "")
                 " en " (itoa (length lays)) " layout(s):"))
  (foreach l lays
    (princ (strcat "\n  " (vla-get-Name l) "  (ahora: "
                   (if (= (vla-get-StyleSheet l) "") *LPS:NONE* (vla-get-StyleSheet l))
                   ")")))
  (initget "Si No")
  (setq r (getkword "\nContinuar? [Si/No] <Si>: "))
  (/= r "No"))

;;; ---------------- DIALOGO ----------------
(defun LPS:write-dcl (/ file f)
  (setq file (vl-filename-mktemp "lps" nil ".dcl")
        f (open file "w"))
  (foreach s
    '("lps : dialog { key = \"title\"; label = \"Estilo de trazado de layouts\";"
      "  : edit_box { key = \"find\"; label = \"Buscar\"; allow_accept = false; }"
      "  : list_box { key = \"lay\"; multiple_select = true; width = 72; height = 16; tabs = \"46\"; }"
      "  : row {"
      "    : button { key = \"all\"; label = \"Todos\"; }"
      "    : button { key = \"none\"; label = \"Ninguno\"; }"
      "    : button { key = \"invert\"; label = \"Invertir\"; }"
      "  }"
      "  : text { key = \"count\"; width = 60; }"
      "  : popup_list { key = \"ctb\"; label = \"Tabla de estilos\"; }"
      "  : toggle { key = \"show\"; label = \"Mostrar los estilos en pantalla\"; }"
      "  : boxed_column { label = \"Perfiles guardados\";"
      "    : popup_list { key = \"preset\"; label = \"Perfil\"; }"
      "    : text { key = \"info\"; width = 60; }"
      "    : edit_box { key = \"pname\"; label = \"Nombre\"; allow_accept = false; }"
      "    : toggle { key = \"dev\"; label = \"Guardar tambien impresora y papel del primer layout marcado\"; }"
      "    : row {"
      "      : button { key = \"save\"; label = \"Guardar perfil\"; }"
      "      : button { key = \"delete\"; label = \"Borrar perfil\"; }"
      "    }"
      "  }"
      "  : row {"
      "    : button { key = \"accept\"; label = \"Aplicar\"; is_default = true; }"
      "    : button { key = \"cancel\"; label = \"Cancelar\"; is_cancel = true; }"
      "  }"
      "}")
    (write-line s f))
  (close f)
  file)

(defun LPS:fill (key items)
  (start_list key)
  (mapcar 'add_list items)
  (end_list))

(defun LPS:row (i / l s)
  (setq l (nth i lays) s (vla-get-StyleSheet l))
  (strcat (itoa (1+ i)) ". " (vla-get-Name l) "\t" (if (= s "") *LPS:NONE* s)))

;;; Las funciones siguientes usan las variables locales de LPS:dialog
(defun LPS:show-count ()
  (set_tile "count" (strcat "Marcados: " (itoa (length marked)) " de " (itoa (length lays)) " layouts")))

(defun LPS:show-list (/ i k sel)
  (setq i 0 visible nil)
  (foreach l lays
    (if (LPS:match-name (vla-get-Name l) filter) (setq visible (cons i visible)))
    (setq i (1+ i)))
  (setq visible (reverse visible))
  (LPS:fill "lay" (mapcar 'LPS:row visible))
  (setq k 0)
  (foreach i visible
    (if (member i marked) (setq sel (cons k sel)))
    (setq k (1+ k)))
  (if sel (set_tile "lay" (LPS:join (reverse sel))))
  (LPS:show-count))

(defun LPS:join (nums)
  (apply 'strcat (mapcar '(lambda (n) (strcat (itoa n) " ")) nums)))

;;; Conserva lo marcado aunque el filtro lo oculte
(defun LPS:on-list (value / picked)
  (setq picked (mapcar '(lambda (k) (nth (atoi k) visible)) (LPS:split value " ")))
  (setq marked (vl-remove-if '(lambda (i) (member i visible)) marked))
  (setq marked (vl-sort (append picked marked) '<))
  (LPS:show-count))

(defun LPS:mark (mode)
  (foreach i visible
    (cond
      ((= mode "all") (if (not (member i marked)) (setq marked (cons i marked))))
      ((= mode "none") (setq marked (vl-remove i marked)))
      ((member i marked) (setq marked (vl-remove i marked)))
      (T (setq marked (cons i marked)))))
  (setq marked (vl-sort marked '<))
  (LPS:show-list))

(defun LPS:show-presets (name / i k)
  (setq presets (LPS:presets) i 1 k 0)
  (LPS:fill "preset" (cons "(sin perfil)" (mapcar '(lambda (p) (LPS:val "name" p)) presets)))
  (foreach p presets
    (if (and name (= (strcase (LPS:val "name" p)) (strcase name))) (setq k i))
    (setq i (1+ i)))
  (set_tile "preset" (itoa k))
  (LPS:on-preset (itoa k)))

(defun LPS:on-preset (value / k p pos)
  (setq k (atoi value) current nil)
  (if (> k 0)
    (progn
      (setq p (nth (1- k) presets) current p pos (vl-position (LPS:val "ctb" p) tables))
      (set_tile "pname" (LPS:val "name" p))
      (set_tile "show" (itoa (LPS:val "show" p)))
      (if pos (set_tile "ctb" (itoa pos)))
      (set_tile "info"
        (cond
          ((null pos) (strcat "Aviso: no existe " (LPS:val "ctb" p) " en este dibujo o equipo"))
          ((LPS:val "dev" p) (strcat "Tambien cambia: " (LPS:val "dev" p) " / " (LPS:val "media" p)))
          (T "Solo cambia la tabla de estilos"))))
    (set_tile "info" "")))

(defun LPS:on-save (/ name lay)
  (setq name (vl-string-trim " " (get_tile "pname")))
  (cond
    ((= name "") (set_tile "info" "Escribe un nombre para el perfil"))
    ((and (= (get_tile "dev") "1") (null marked))
     (set_tile "info" "Marca el layout del que se copian impresora y papel"))
    (T
      (if (= (get_tile "dev") "1") (setq lay (nth (car marked) lays)))
      (LPS:save-preset name (nth (atoi (get_tile "ctb")) tables) (atoi (get_tile "show")) lay)
      (LPS:show-presets name))))

(defun LPS:on-delete ()
  (if current
    (progn
      (LPS:remove-preset (LPS:val "name" current))
      (set_tile "pname" "")
      (LPS:show-presets nil))
    (set_tile "info" "Elige un perfil para borrarlo")))

;;; "Aplicar": guarda lo elegido en result antes de cerrar
(defun LPS:on-accept (/ ctb spec)
  (if (null marked)
    (set_tile "count" "Marca al menos un layout")
    (progn
      (setq ctb (nth (atoi (get_tile "ctb")) tables)
            spec (list (cons "ctb" ctb) (cons "show" (atoi (get_tile "show")))))
      (if (and current (LPS:val "dev" current))
        (setq spec (append spec (list (assoc "dev" current) (assoc "media" current)))))
      (setq result (list (mapcar '(lambda (i) (nth i lays)) marked) spec))
      (done_dialog 1))))

;;; Devuelve (layouts spec) o nil si se cancela
(defun LPS:dialog (lays tables / *error* file id filter marked visible presets current result status i)
  (defun *error* (msg)
    (if id (progn (term_dialog) (unload_dialog id)))
    (if file (vl-file-delete file))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*")))
      (princ (strcat "\nError: " msg)))
    (princ))
  (setq file (LPS:write-dcl) id (load_dialog file) filter "")
  (if (new_dialog "lps" id)
    (progn
      (setq i 0)
      (foreach l lays
        (if (= (vla-get-Name l) (getvar "CTAB")) (setq marked (list i)))
        (setq i (1+ i)))
      (LPS:fill "ctb" tables)
      (set_tile "ctb" (itoa (vl-position (LPS:default-table tables) tables)))
      (set_tile "show" "1")
      (LPS:show-list)
      (LPS:show-presets nil)
      (action_tile "find" "(setq filter $value) (LPS:show-list)")
      (action_tile "lay" "(LPS:on-list $value)")
      (action_tile "all" "(LPS:mark \"all\")")
      (action_tile "none" "(LPS:mark \"none\")")
      (action_tile "invert" "(LPS:mark \"invert\")")
      (action_tile "ctb" "(setq current nil) (set_tile \"preset\" \"0\") (set_tile \"info\" \"\")")
      (action_tile "preset" "(LPS:on-preset $value)")
      (action_tile "save" "(LPS:on-save)")
      (action_tile "delete" "(LPS:on-delete)")
      (action_tile "accept" "(LPS:on-accept)")
      (action_tile "cancel" "(done_dialog 0)")
      (setq status (start_dialog))))
  (unload_dialog id)
  (vl-file-delete file)
  (if (equal status 1) result))

;;; ---------------- LINEA DE COMANDOS ----------------
(defun LPS:ask-layouts (lays / i s sel)
  (setq i 0)
  (foreach l lays
    (setq i (1+ i))
    (princ (strcat "\n  " (itoa i) ". " (vla-get-Name l) "  [" (vla-get-StyleSheet l) "]")))
  (setq s (getstring T "\nLayouts (numeros 1,3,5-8 o nombres con * ) <Todos>: "))
  (if (null (setq sel (LPS:select s lays))) (princ "\nNingun layout coincide."))
  sel)

(defun LPS:ask-table (tables / def s r)
  (setq def (LPS:default-table tables))
  (while (null r)
    (setq s (getstring T (strcat "\nTabla de estilos o ? para listar <" def ">: ")))
    (cond
      ((= s "") (setq r def))
      ((= s "?") (foreach x tables (princ (strcat "\n  " x))))
      ((setq r (LPS:match-table s tables)))
      (T (princ "\nNo existe esa tabla."))))
  r)

(defun LPS:list-presets (/ ps)
  (if (setq ps (LPS:presets))
    (foreach p ps
      (princ (strcat "\n  " (LPS:val "name" p) ": " (LPS:val "ctb" p)
                     (if (LPS:val "dev" p)
                       (strcat " / " (LPS:val "dev" p) " / " (LPS:val "media" p))
                       ""))))
    (princ "\nNo hay perfiles guardados.")))

(defun LPS:command-line (/ lays tables op name spec sel ctb lay)
  (setq lays (LPS:layouts) tables (cons *LPS:NONE* (LPS:tables)))
  (initget "Aplicar Perfil Guardar Borrar Listar")
  (setq op (getkword "\n[Aplicar/Perfil/Guardar/Borrar/Listar] <Aplicar>: "))
  (cond
    ((or (null op) (= op "Aplicar"))
     (if (setq sel (LPS:ask-layouts lays))
       (setq spec (list (cons "ctb" (LPS:ask-table tables)) (cons "show" 1)))))
    ((= op "Perfil")
     (LPS:list-presets)
     (setq name (getstring T "\nPerfil a aplicar: "))
     (cond
       ((null (setq spec (LPS:find-preset name))) (princ "\nNo existe ese perfil."))
       ((null (LPS:match-table (LPS:val "ctb" spec) tables))
        (princ (strcat "\nNo existe " (LPS:val "ctb" spec) " en este dibujo o equipo."))
        (setq spec nil))
       (T (if (null (setq sel (LPS:ask-layouts lays))) (setq spec nil)))))
    ((= op "Guardar")
     (setq name (vl-string-trim " " (getstring T "\nNombre del perfil: ")))
     (if (/= name "")
       (progn
         (setq ctb (LPS:ask-table tables))
         (initget "Si No")
         (if (= (getkword "\nIncluir impresora y papel del layout actual? [Si/No] <No>: ") "Si")
           (setq lay (vla-get-ActiveLayout (LPS:doc))))
         (LPS:save-preset name ctb 1 lay)
         (princ (strcat "\nPerfil guardado: " name)))))
    ((= op "Borrar")
     (LPS:list-presets)
     (setq name (getstring T "\nPerfil a borrar: "))
     (if (LPS:find-preset name)
       (progn (LPS:remove-preset name) (princ "\nPerfil borrado."))
       (princ "\nNo existe ese perfil.")))
    (T (LPS:list-presets)))
  (if (and sel spec)
    (if (LPS:confirm sel spec)
      (LPS:apply sel spec)
      (princ "\nCancelado: no se modifico nada.")))
  (princ))

;;; ---------------- COMANDOS ----------------
(defun c:-LPS () (LPS:command-line))

(defun c:LPS (/ lays tables r)
  (if (= (getvar "FILEDIA") 0)
    (LPS:command-line)
    (progn
      (setq lays (LPS:layouts) tables (cons *LPS:NONE* (LPS:tables)))
      (cond
        ((null (setq r (LPS:dialog lays tables))))
        ((LPS:confirm (car r) (cadr r)) (LPS:apply (car r) (cadr r)))
        (T (princ "\nCancelado: no se modifico nada.")))))
  (princ))

(defun c:LPSHELP ()
  (princ (strcat "\n--- LayoutPlotStyle " *LPS:VERSION* " ---"
                 "\nLPS      Lista de layouts para cambiar la tabla de estilos y manejar perfiles"
                 "\n-LPS     Lo mismo por linea de comandos (scripts, macros)"
                 "\nLPSHELP  Esta lista"))
  (princ))

(princ (strcat "\nLayoutPlotStyle " *LPS:VERSION* " cargado. LPS cambia estilos - LPSHELP lista los comandos."))
(princ)
