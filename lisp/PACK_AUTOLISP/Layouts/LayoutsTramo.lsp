;;; =====================================================================
;;; LayoutsTramo.lsp  -  Comando: LPT
;;; ---------------------------------------------------------------------
;;; Genera las laminas de perfil de un tramo usando como guia los puntos
;;; COGO creados con PCT (descripcion TRAMO-LAYOUT-VIEWPORT-SERIE,
;;; nombre ...-I / ...-F).
;;;
;;; Para cada lamina:
;;;   1. Duplica el layout base (si la lamina aun no existe).
;;;   2. Por cada serie, alinea el vertice configurado de cada viewport
;;;      con el punto COGO configurado (INICIO o FINAL), manteniendo la
;;;      escala 1:1000 (como ALIGNSPACE, pero con un solo punto).
;;;   3. Si no hay puntos para el VP2 de una serie, elimina ese viewport.
;;;   4. Bloquea los viewports.
;;;
;;; Identificacion de viewports: por tamano en papel
;;;   VP1 = ancho *LP:ANCHO1*, VP2 = ancho *LP:ANCHO2*, alto segun serie.
;;;
;;; Vertice usado:
;;;   Punto INICIO -> lado izquierdo del viewport
;;;   Punto FINAL  -> lado derecho del viewport
;;;   + "INF" (inferior) o "SUP" (superior) segun la serie.
;;; =====================================================================

(vl-load-com)
(setq *LP:VERSION* "v7 2026-11-29 (target)")

;;; ======================= CONFIGURACION ===============================
(setq *LP:BASE*     "000-00")  ; nombre del layout base
(setq *LP:PREFIJO*  "")  ; prefijo de las laminas: PREFIJO + 001-01
(setq *LP:ESC*      1.0)     ; unid. papel / unid. modelo (1:1000 con papel en mm y modelo en m)
(setq *LP:ANCHO1*   380.0)   ; ancho en papel del VP1 (mm)
(setq *LP:ANCHO2*   250.0)   ; ancho en papel del VP2 (mm)

;; Series:  (SERIE  ALTO_VIEWPORT_mm  PUNTO  VERTICE)
;;   PUNTO   : "I" = punto de inicio  |  "F" = punto final
;;   VERTICE : "INF" = vertice inferior  |  "SUP" = vertice superior
(setq *LP:SERIES*
  '(("A" 100.0 "I" "INF")
    ("B"  10.0 "I" "SUP")))

;; Membrete: atributos llenados desde la tabla Excel/CSV de tramos
(setq *LP:MEMBRETE*  T)                  ; T = actualizar membrete | nil = no
(setq *LP:BLOQUE*    "MEMBRETE")         ; nombre del bloque en el layout
;; (ETIQUETA_ATRIBUTO . ENCABEZADO_COLUMNA_EXCEL)
(setq *LP:ATRIBUTOS*
  '(("LAYOUT_NAME" . "LAYOUT NAME")
    ("RANGE"       . "RANGE")))

(setq *LP:TOLVP*     1.0)    ; tolerancia para reconocer viewports (mm)
(setq *LP:DIGTRAMO*  3)
(setq *LP:DIGLAYOUT* 2)
;;; =====================================================================

;;; ---------------- Utilidades ----------------
(defun LP:CivilApp (/ app res)
  (foreach ver '("14.0" "13.9" "13.8" "13.7" "13.6" "13.5" "13.4" "13.3" "13.2" "13.0")
    (if (not app)
      (progn
        (setq res (vl-catch-all-apply
                    'vla-GetInterfaceObject
                    (list (vlax-get-acad-object)
                          (strcat "AeccXUiLand.AeccApplication." ver))))
        (if (not (vl-catch-all-error-p res)) (setq app res)))))
  app)

(defun LP:Pad (s n) (while (< (strlen s) n) (setq s (strcat "0" s))) s)

(defun LP:Trim (s) (vl-string-trim " \t" s))

(defun LP:Split (s d / p r)
  (while (setq p (vl-string-search d s))
    (setq r (cons (substr s 1 p) r)
          s (substr s (+ p 1 (strlen d)))))
  (reverse (cons s r)))

(defun LP:Layout (lays nom / r)
  (setq r (vl-catch-all-apply 'vla-Item (list lays nom)))
  (if (vl-catch-all-error-p r) nil r))

;; Cambia una propiedad sin detener el comando si AutoCAD la rechaza
;; (p. ej. "Not in paperspace" cuando el layout del viewport no esta activo).
;; Devuelve T si se aplico.
(defun LP:Put (obj prop val)
  (not (vl-catch-all-error-p (vl-catch-all-apply 'vlax-put-property (list obj prop val)))))

;; Cuenta ocurrencias de x en lst
(defun LP:Cnt (x lst) (length (vl-remove-if-not '(lambda (y) (equal y x)) lst)))

;; Restaura variables de sistema ((NOMBRE . valor) ...)
(defun LP:Restaurar (lst)
  (foreach v lst (vl-catch-all-apply 'setvar (list (car v) (cdr v)))))

;;; ---------------- Tabla de tramos (Excel / CSV) ----------------
(defun LP:VarVal (v) (if (= (type v) 'VARIANT) (vlax-variant-value v) v))

(defun LP:Txt (v)
  (setq v (LP:VarVal v))
  (cond ((null v) "")
        ((= (type v) 'STR) (LP:Trim v))
        ((and (= (type v) 'REAL) (equal v (fix v) 1e-9)) (itoa (fix v)))
        (T (vl-princ-to-string v))))

;; Busca la tabla en la carpeta del DWG; si hay varias, deja elegir
(defun LP:BuscarArchivo (/ dir lst)
  (setq dir (getvar "DWGPREFIX"))
  (setq lst (vl-remove-if
              '(lambda (x) (= (substr x 1 2) "~$"))
              (append (vl-directory-files dir "*.xls*" 1)
                      (vl-directory-files dir "*.csv" 1))))
  (if (= (length lst) 1)
    (strcat dir (car lst))
    (getfiled "Seleccione la tabla de tramos" dir "xlsx;xlsm;xls;csv" 0)))

(defun LP:LeerExcel (ruta / xl nuevo wb abierto sh arr filas)
  (setq xl (vlax-get-object "Excel.Application"))
  (if (null xl)
    (setq xl (vlax-create-object "Excel.Application") nuevo T))
  (if (null xl)
    (princ "\nNo se pudo iniciar Excel (guarde la tabla como CSV).")
    (progn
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
          (setq sh  (vlax-get-property (vlax-get-property wb 'Worksheets) 'Item 1)
                arr (LP:VarVal (vlax-get-property (vlax-get-property sh 'UsedRange) 'Value2)))
          (if (= (type arr) 'SAFEARRAY)
            (setq filas (mapcar '(lambda (f) (mapcar 'LP:Txt f))
                                (vlax-safearray->list arr))))
          (if (not abierto) (vlax-invoke-method wb 'Close :vlax-false))))
      (if nuevo (vlax-invoke-method xl 'Quit))
      (vlax-release-object xl)))
  filas)

(defun LP:LeerCSV (ruta / f l filas)
  (if (setq f (open ruta "r"))
    (progn
      (while (setq l (read-line f))
        (setq filas (cons (mapcar '(lambda (x) (vl-string-trim " \t\"" x))
                                  (LP:Split l (if (vl-string-search ";" l) ";" ",")))
                          filas)))
      (close f)))
  (reverse filas))

;; Lee la tabla una sola vez. Devuelve las filas (o nil)
(defun LP:LeerTabla (/ ruta)
  (setq ruta (LP:BuscarArchivo))
  (if ruta
    (progn
      (princ (strcat "\nTabla: " ruta))
      (if (wcmatch (strcase ruta) "*.CSV") (LP:LeerCSV ruta) (LP:LeerExcel ruta)))))

;; Devuelve ((ETIQUETA . valor) ...) del tramo tr, segun *LP:ATRIBUTOS*
(defun LP:DatosTramo (filas tr / enc fila i col res)
  ;; Encabezados = primera fila cuya columna A sea "TRAMO"
  (setq enc (vl-some '(lambda (f) (if (= (strcase (car f)) "TRAMO") f)) filas))
  (setq fila (vl-some '(lambda (f) (if (and (distof (car f) 2)
                                            (= (fix (+ (distof (car f) 2) 0.5)) tr))
                                     f))
                      filas))
  (cond
    ((null enc)  (princ "\n  No se encontro la fila de encabezados (TRAMO ...)."))
    ((null fila) (princ (strcat "\n  El tramo " (itoa tr) " no esta en la tabla.")))
    (T
     (foreach a *LP:ATRIBUTOS*
       (setq i 0 col nil)
       (foreach h enc
         (if (and (null col) (= (strcase h) (strcase (cdr a)))) (setq col i))
         (setq i (1+ i)))
       (if col
         (setq res (cons (cons (strcase (car a)) (if (nth col fila) (nth col fila) "")) res))
         (princ (strcat "\n  Columna \"" (cdr a) "\" no encontrada en la tabla."))))))
  (reverse res))

;; "1,4,10-12" -> (1 4 10 11 12)
(defun LP:Lista (s / res a b par)
  (foreach tok (LP:Split s ",")
    (setq tok (LP:Trim tok))
    (if (vl-string-search "-" tok)
      (progn
        (setq par (LP:Split tok "-")
              a   (atoi (car par))
              b   (atoi (cadr par)))
        (while (<= a b) (setq res (cons a res) a (1+ a))))
      (if (/= tok "") (setq res (cons (atoi tok) res)))))
  (reverse res))

;; Actualiza los atributos del bloque membrete en un layout
(defun LP:Membrete (layObj datos / n v)
  (setq n 0)
  (vlax-for o (vla-get-Block layObj)
    (if (and (= (vla-get-ObjectName o) "AcDbBlockReference")
             (= (strcase (vla-get-EffectiveName o)) (strcase *LP:BLOQUE*))
             (= (vla-get-HasAttributes o) :vlax-true))
      (foreach at (vlax-invoke o 'GetAttributes)
        (if (setq v (assoc (strcase (vla-get-TagString at)) datos))
          (progn (vla-put-TextString at (cdr v)) (setq n (1+ n)))))))
  n)

;;; ---------------- Puntos COGO ----------------
;; Devuelve (((tramo serie lamina vp) (x y 0) "I"/"F"/nil numero) ...) de todos los tramos
(defun LP:Puntos (pts series / d nm tipo res)
  (vlax-for p pts
    (setq d (LP:Split (LP:Trim (vlax-get-property p 'RawDescription)) "-"))
    (if (and (= (length d) 4)
             (> (atoi (nth 0 d)) 0)
             (member (strcase (nth 3 d)) series))
      (progn
        (setq nm   (vlax-get-property p 'Name)
              tipo (cond ((/= (type nm) 'STR) nil)
                         ((wcmatch (strcase nm) "*-I") "I")
                         ((wcmatch (strcase nm) "*-F") "F")))
        (setq res (cons (list (list (atoi (nth 0 d)) (strcase (nth 3 d)) (atoi (nth 1 d)) (atoi (nth 2 d)))
                              (list (vlax-get-property p 'Easting)
                                    (vlax-get-property p 'Northing)
                                    0.0)
                              tipo
                              (vlax-get-property p 'Number))
                        res)))))
  res)

;; Punto guia de (serie lamina vp): "I" o "F" por nombre;
;; sin nombre -> menor X (inicio) o mayor X (final).
;; Con duplicados (PCT ejecutado mas de una vez) se usan solo los puntos
;; mas recientes (mayor numero de punto) de cada clave.
(defun LP:PuntoGuia (lst key cual / c r)
  (setq c (vl-remove-if-not '(lambda (x) (equal (car x) key)) lst))
  ;; Duplicados: quedarse con los 2 de mayor numero de punto
  (if (> (length c) 2)
    (setq c (vl-sort c '(lambda (a b) (> (cadddr a) (cadddr b))))
          c (list (car c) (cadr c))))
  (cond
    ((setq r (vl-some '(lambda (x) (if (= (caddr x) cual) (cadr x))) c)) r)
    (c (cadr (car (vl-sort c (if (= cual "F")
                               '(lambda (a b) (> (car (cadr a)) (car (cadr b))))
                               '(lambda (a b) (< (car (cadr a)) (car (cadr b)))))))))))

;;; ---------------- Viewports ----------------
(defun LP:Viewports (layObj / res)
  (vlax-for o (vla-get-Block layObj)
    (if (= (vla-get-ObjectName o) "AcDbViewport") (setq res (cons o res))))
  res)

(defun LP:VPporTamano (vps ancho alto / r)
  (foreach v vps
    (if (and (equal (vla-get-Width v)  ancho *LP:TOLVP*)
             (equal (vla-get-Height v) alto  *LP:TOLVP*))
      (setq r v)))
  r)

;; Activa el viewport en espacio modelo.
;; 1) MSPACE + CVPORT con el numero del viewport; 2) ActiveX MSpace + ActivePViewport.
(defun LP:Activar (doc vp / ent id ok)
  (setq ent (vlax-vla-object->ename vp)
        id  (cdr (assoc 69 (entget ent))))
  (if (or (null id) (<= id 1))
    (progn
      (vla-Regen doc acAllViewports)
      (setq id (cdr (assoc 69 (entget ent))))))
  (if (and id (> id 1))
    (progn
      (command "_.MSPACE")
      (setq ok (and (not (vl-catch-all-error-p (vl-catch-all-apply 'setvar (list "CVPORT" id))))
                    (= (getvar "CVPORT") id)))))
  (if (not ok)
    (setq ok (and (not (vl-catch-all-error-p
                         (vl-catch-all-apply 'vla-put-MSpace (list doc :vlax-true))))
                  (not (vl-catch-all-error-p
                         (vl-catch-all-apply 'vla-put-ActivePViewport (list doc vp)))))))
  (if (not ok) (command "_.PSPACE"))
  ok)

;; Centro de vista actual del viewport en WCS (vista en planta, sin giro)
(defun LP:CentroVista (vp / ed c12 c17)
  (setq ed  (entget (vlax-vla-object->ename vp))
        c12 (cdr (assoc 12 ed))
        c17 (cdr (assoc 17 ed)))
  (list (+ (car c12) (car c17)) (+ (cadr c12) (cadr c17))))

;; Comprueba que la vista quedo centrada en c (tolerancia 0.01 m)
(defun LP:VistaOk (vp c / v)
  (setq v (LP:CentroVista vp))
  (and (equal (car v)  (car c)  0.01)
       (equal (cadr v) (cadr c) 0.01)))

;; Metodo 1: desplaza el TARGET del viewport la diferencia entre el centro
;; actual y el deseado (el centro de vista DXF12 es relativo al target).
;; No requiere activar el viewport ni cambiar de pestana.
(defun LP:VistaTarget (vp c / cur t17)
  (setq cur (LP:CentroVista vp)
        t17 (cdr (assoc 17 (entget (vlax-vla-object->ename vp)))))
  (LP:Put vp 'Target
          (vlax-3d-point (list (+ (car t17)  (- (car c)  (car cur)))
                               (+ (cadr t17) (- (cadr c) (cadr cur)))
                               (caddr t17)))))

;; Metodo 2: escribe el centro (DXF 12) y la altura de vista (DXF 45)
(defun LP:VistaDirecta (vp c h / ent ed c17)
  (setq ent (vlax-vla-object->ename vp)
        ed  (entget ent)
        c17 (cdr (assoc 17 ed))
        ed  (subst (list 12 (- (car c) (car c17)) (- (cadr c) (cadr c17)))
                   (assoc 12 ed) ed)
        ed  (subst (cons 45 h) (assoc 45 ed) ed))
  (vl-catch-all-apply 'entmod (list ed))
  (entupd ent))

;; Metodo 3 (respaldo): pasa a la pestana del viewport, lo activa y usa ZOOM Centro.
;; Solo aqui se cambia de pestana (y se regenera).
;; Devuelve el centro real de la vista leido con VIEWCTR (WCS), o nil si no se activo.
(defun LP:VistaZoom (doc vp c h / real)
  (LP:IrALayout doc vp)
  (LP:Put vp 'DisplayLocked :vlax-false)
  (LP:Put vp 'ViewportOn :vlax-true)
  (if (LP:Activar doc vp)
    (progn
      (command "_.ZOOM" "_C" (trans (list (car c) (cadr c) 0.0) 0 1) h)
      (setq real (trans (getvar "VIEWCTR") 1 0))))
  (command "_.PSPACE")
  real)

;; Texto de diagnostico cuando un viewport no queda alineado
(defun LP:Diag (vp c real / ed t17)
  (setq ed  (entget (vlax-vla-object->ename vp))
        t17 (cdr (assoc 17 ed)))
  (strcat "\n      deseado " (rtos (car c) 2 2) "," (rtos (cadr c) 2 2)
          " | real " (if real (strcat (rtos (car real) 2 2) "," (rtos (cadr real) 2 2)) "sin activar")
          " | DXF12 " (rtos (cadr (assoc 12 ed)) 2 2) "," (rtos (caddr (assoc 12 ed)) 2 2)
          " | target " (rtos (car t17) 2 2) "," (rtos (cadr t17) 2 2)
          " | giro " (angtos (vla-get-TwistAngle vp) 0 2)
          " | dir " (vl-princ-to-string (mapcar '(lambda (x) (atof (rtos x 2 3)))
                                                (vlax-safearray->list (vlax-variant-value (vla-get-Direction vp)))))
          " | id " (itoa (cond ((cdr (assoc 69 ed))) (0)))))

;; Alinea el vertice indicado del viewport con p (WCS), a escala fija.
;;   cual    : "I" -> lado izquierdo, "F" -> lado derecho
;;   vertice : "INF" / "SUP"
;; Devuelve T si se verifico; si no, una cadena con el diagnostico.
(defun LP:Alinear (doc vp p cual vertice / w h dx dy c ok real tw metodo)
  (setq w  (/ (vla-get-Width vp)  *LP:ESC*)
        h  (/ (vla-get-Height vp) *LP:ESC*)
        dx (if (= cual "F")      (- (/ w 2.0)) (/ w 2.0))
        dy (if (= vertice "SUP") (- (/ h 2.0)) (/ h 2.0))
        c  (list (+ (car p) dx) (+ (cadr p) dy))
        tw (rem (vla-get-TwistAngle vp) (* 2.0 pi)))
  (if (not (or (equal tw 0.0 1e-6) (equal tw (* 2.0 pi) 1e-6)))
    (princ (strcat " (aviso: viewport girado " (angtos tw 0 2) ")")))
  ;; Desbloquear; si AutoCAD no lo permite fuera de su pestana, pasar a ella
  (if (not (LP:Put vp 'DisplayLocked :vlax-false))
    (progn
      (LP:IrALayout doc vp)
      (LP:Put vp 'DisplayLocked :vlax-false)))
  (LP:Put vp 'ViewportOn :vlax-true)
  ;; 1) Target  2) DXF  3) ZOOM
  (LP:VistaTarget vp c)
  (if (setq ok (LP:VistaOk vp c)) (setq metodo "T"))
  (if (not ok)
    (progn
      (LP:VistaDirecta vp c h)
      (if (setq ok (LP:VistaOk vp c)) (setq metodo "D"))))
  (if (not ok)
    (progn
      (setq real (LP:VistaZoom doc vp c h))
      (if (setq ok (or (LP:VistaOk vp c)
                       (and real
                            (equal (car real)  (car c)  0.01)
                            (equal (cadr real) (cadr c) 0.01))))
        (setq metodo "Z"))))
  (LP:Put vp 'CustomScale *LP:ESC*)
  (if (not (LP:Put vp 'DisplayLocked :vlax-true))
    (princ " (aviso: viewport sin bloquear)"))
  (setq *LP:METODOS* (cons metodo *LP:METODOS*))
  (if ok T (LP:Diag vp c real)))

;; Pasa a la pestana del viewport (solo si no es la actual)
(defun LP:IrALayout (doc vp / lay)
  (setq lay (vla-get-Layout (vla-ObjectIDToObject doc (vla-get-OwnerID vp))))
  (if (/= (strcase (getvar "CTAB")) (strcase (vla-get-Name lay)))
    (progn
      (setq *LP:CAMBIOS* (1+ *LP:CAMBIOS*))
      (setvar "CTAB" (vla-get-Name lay))
      (command "_.PSPACE"))))

;; Mensaje de resultado: T -> ok ; cadena -> NO alineado + diagnostico
(defun LP:Resultado (vp r)
  (if (= r T) (strcat " " vp " ok") (strcat " " vp " NO quedo alineado" r)))

;; Cantidad de puntos de (serie lamina vp)
(defun LP:Cuenta (lst key)
  (length (vl-remove-if-not '(lambda (x) (equal (car x) key)) lst)))

;; Procesa una serie dentro del layout activo
(defun LP:Serie (doc vps lst n cfg / s alto cual vert p1 p2 vp1 vp2 msg)
  (setq s    (nth 0 cfg)
        alto (nth 1 cfg)
        cual (strcase (nth 2 cfg))
        vert (strcase (nth 3 cfg))
        p1   (LP:PuntoGuia lst (list s n 1) cual)
        p2   (LP:PuntoGuia lst (list s n 2) cual)
        vp1  (LP:VPporTamano vps *LP:ANCHO1* alto)
        vp2  (LP:VPporTamano vps *LP:ANCHO2* alto)
        msg  (strcat "  [" s "]"))
  (if (or (> (LP:Cuenta lst (list s n 1)) 2) (> (LP:Cuenta lst (list s n 2)) 2))
    (setq msg (strcat msg " (aviso: puntos COGO duplicados)")))
  (if (null p1)
    (setq msg (strcat msg " sin puntos"))
    (progn
      (if vp1
        (setq msg (strcat msg (LP:Resultado "VP1" (LP:Alinear doc vp1 p1 cual vert))))
        (setq msg (strcat msg " VP1 NO encontrado")))
      (cond
        ((and p2 vp2)
         (setq msg (strcat msg (LP:Resultado "VP2" (LP:Alinear doc vp2 p2 cual vert)))))
        (p2  (setq msg (strcat msg " VP2 NO encontrado")))
        (vp2 (setq msg (strcat msg (if (vl-catch-all-error-p (vl-catch-all-apply 'vla-Delete (list vp2)))
                                     " VP2 NO se pudo eliminar"
                                     " VP2 eliminado")))))))
  (princ msg))

;;; ---------------- Procesa un tramo ----------------
;; lst: puntos del tramo con clave (serie lamina vp). Devuelve lista de layouts hechos.
(defun LP:ProcesarTramo (doc lays tr lst cfgs datos / trs nmax n nom layObj hechos)
  (setq trs  (LP:Pad (itoa tr) *LP:DIGTRAMO*)
        nmax (apply 'max (mapcar 'cadar lst)))
  (princ (strcat "\n\n=== Tramo " trs ": " (itoa nmax) " lamina(s) ==="))
  (foreach d datos (princ (strcat "\n  " (car d) " = " (cdr d))))
  (setq n 1)
  (while (<= n nmax)
    (setq nom (strcat *LP:PREFIJO* trs "-" (LP:Pad (itoa n) *LP:DIGLAYOUT*)))
    (princ (strcat "\n" nom))
    (if (not (vl-some '(lambda (x) (= (cadar x) n)) lst))
      (princ "  -> sin puntos, se omite.")
      (progn
        (if (null (LP:Layout lays nom))
          (command "_.-LAYOUT" "_C" *LP:BASE* nom))
        (setq layObj (LP:Layout lays nom))
        (if datos
          (if (= (LP:Membrete layObj datos) 0)
            (princ (strcat "  [membrete " *LP:BLOQUE* " no encontrado]"))
            (princ "  membrete ok")))
        (foreach cfg cfgs
          (LP:Serie doc (LP:Viewports layObj) lst n cfg))
        (setq hechos (cons layObj hechos))))
    (setq n (1+ n)))
  (reverse hechos))

;;; ---------------- Comando principal ----------------
(defun c:LPT (/ *error* doc civ pts lays txt sel series cfgs todos trams
                filas datos lst hechos ord oldCmd oldVars t0)
  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        lays (vla-get-Layouts doc))

  (defun *error* (msg)
    (if oldVars (LP:Restaurar oldVars))
    (if oldCmd (setvar "CMDECHO" oldCmd))
    (vla-EndUndoMark doc)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*"))
      (princ (strcat "\nError: " msg)))
    (princ))

  (princ (strcat "\nLayoutsTramo " *LP:VERSION*))
  (setq civ (LP:CivilApp))
  (if (null civ) (progn (princ "\nNo se pudo conectar con Civil 3D.") (exit)))
  (setq pts (vlax-get-property (vlax-get-property civ 'ActiveDocument) 'Points))

  ;; Layout base
  (if (null (LP:Layout lays *LP:BASE*))
    (progn (princ (strcat "\nNo existe el layout base \"" *LP:BASE* "\".")) (exit)))

  ;; Tramos a procesar
  (setq sel (LP:Trim (getstring "\nTramos a procesar (ej. 5  |  1,4,7  |  10-15  |  1,3,8-12) <Todos>: ")))

  ;; Series a procesar
  (setq txt (apply 'strcat (mapcar '(lambda (c) (strcat (car c) ",")) *LP:SERIES*))
        txt (substr txt 1 (1- (strlen txt))))
  (setq series (strcase (LP:Trim (getstring (strcat "\nSeries a procesar <" txt ">: ")))))
  (if (= series "") (setq series txt))
  (setq series (vl-remove "" (mapcar 'LP:Trim (LP:Split series ",")))
        cfgs   (vl-remove-if-not '(lambda (c) (member (car c) series)) *LP:SERIES*))
  (if (null cfgs) (progn (princ "\nNinguna serie valida (ver *LP:SERIES*).") (exit)))
  (setq series (mapcar 'car cfgs))

  ;; Puntos guia de todos los tramos
  (setq todos (LP:Puntos pts series))
  (if (null todos) (progn (princ "\nNo hay puntos COGO de las series indicadas.") (exit)))

  ;; Lista de tramos: indicada o todos los que tienen puntos
  (if (= sel "")
    (foreach x todos (if (not (member (caar x) trams)) (setq trams (cons (caar x) trams))))
    (setq trams (LP:Lista sel)))
  (setq trams (vl-sort trams '<))

  ;; Tabla (una sola lectura)
  (if *LP:MEMBRETE* (setq filas (LP:LeerTabla)))

  ;; Modo rapido: sin eco, sin regeneraciones automaticas, cache de layouts
  (setq oldCmd (getvar "CMDECHO")
        oldVars (mapcar '(lambda (v) (cons v (getvar v)))
                        '("REGENMODE" "LAYOUTREGENCTL" "HIGHLIGHT"))
        *LP:CAMBIOS* 0
        *LP:METODOS* nil
        t0 (getvar "MILLISECS"))
  (setvar "CMDECHO" 0)
  (foreach v '(("REGENMODE" . 0) ("LAYOUTREGENCTL" . 2) ("HIGHLIGHT" . 0))
    (vl-catch-all-apply 'setvar (list (car v) (cdr v))))
  (vla-StartUndoMark doc)

  (foreach tr trams
    (setq lst (mapcar '(lambda (x) (cons (cdar x) (cdr x)))
                      (vl-remove-if-not '(lambda (x) (= (caar x) tr)) todos)))
    (if (null lst)
      (princ (strcat "\n\nTramo " (LP:Pad (itoa tr) *LP:DIGTRAMO*) ": sin puntos COGO, se omite."))
      (progn
        (setq datos (if filas (LP:DatosTramo filas tr)))
        (setq hechos (append hechos (LP:ProcesarTramo doc lays tr lst cfgs datos))))))

  ;; Orden de pestanas: base y luego laminas por nombre
  (if hechos
    (progn
      (setq hechos (vl-sort hechos '(lambda (a b) (< (vla-get-Name a) (vla-get-Name b))))
            ord    (vla-get-TabOrder (LP:Layout lays *LP:BASE*)))
      (foreach l hechos
        (vl-catch-all-apply 'vla-put-TabOrder (list l (setq ord (1+ ord)))))))

  (vla-EndUndoMark doc)
  (LP:Restaurar oldVars)
  (setvar "CMDECHO" oldCmd)
  (princ (strcat "\n\nListo: " (itoa (length trams)) " tramo(s), "
                 (itoa (length hechos)) " lamina(s) en "
                 (rtos (/ (- (getvar "MILLISECS") t0) 1000.0) 2 1) " s."
                 "\nViewports alineados por metodo:  target " (itoa (LP:Cnt "T" *LP:METODOS*))
                 "  |  DXF " (itoa (LP:Cnt "D" *LP:METODOS*))
                 "  |  ZOOM " (itoa (LP:Cnt "Z" *LP:METODOS*))
                 "  |  sin alinear " (itoa (LP:Cnt nil *LP:METODOS*))
                 (if (> *LP:CAMBIOS* 0)
                   (strcat "\n(" (itoa *LP:CAMBIOS*) " cambio(s) de pestana)")
                   "")))
  (princ))

(princ (strcat "\nLayoutsTramo " *LP:VERSION* " cargado. Comando: LPT"))
(princ)
