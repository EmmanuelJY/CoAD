;;; ==========================================================================
;;; ExtenderSegmento.lsp
;;; Comando: EXTSEG
;;;
;;; MODO 1 - INTERSECCION
;;;   1. Seleccione el segmento a extender. El extremo del segmento mas
;;;      cercano al clic es el PUNTO FINAL en la direccion a extender.
;;;   2. Seleccione el segmento destino.
;;;   El segmento se prolonga desde ese punto final hasta la recta del
;;;   segmento destino, y todo el resto de la polilinea que continuaba a
;;;   partir de ese punto en esa direccion se elimina.
;;;
;;; MODO 2 - TALUD (pendiente H:Z, por defecto 1.5:1)
;;;   1. Seleccione la polilinea.
;;;   2. Indique el punto a partir del cual se prolongara el talud
;;;      (se proyecta sobre la polilinea).
;;;   3. Seleccione el segmento destino.
;;;   Desde el punto se traza un segmento con pendiente H:Z hacia el segmento
;;;   destino (o su recta). Si el talud se logra trazar, se elimina el tramo
;;;   de la polilinea que continuaba a partir del punto en esa direccion; si
;;;   falla, la polilinea no se modifica.
;;;   La direccion (izquierda/derecha, sube/baja) se elige automaticamente:
;;;   primero el talud que corta DENTRO del segmento destino y, entre esos,
;;;   el mas corto. El lado eliminado es el que continuaba desde el punto
;;;   hacia el mismo lado horizontal que el talud.
;;;
;;; MODO 3 - MANUAL
;;;   1. Seleccione la polilinea haciendo clic SOBRE LA PORCION A CONSERVAR.
;;;   2. Indique el punto a partir del cual se traza la extension
;;;      (se proyecta sobre la polilinea).
;;;   3. Indique el punto final de la extension (libre, con osnap si desea).
;;;   La porcion a CONSERVAR es la del lado donde se hizo clic al
;;;   seleccionar la polilinea (antes o despues del punto inicial). Se
;;;   agrega el segmento punto inicial -> punto final y se elimina la otra
;;;   porcion. Si el punto inicial es un extremo de la polilinea, solo se
;;;   prolonga.
;;;
;;; Al iniciar, el comando pide el modo mediante entrada dinamica
;;; [Interseccion/Talud/Manual/Pendiente]; Enter acepta el modo por defecto
;;; (Interseccion la primera vez) o el ultimo usado.
;;;
;;; Opciones tambien disponibles en cada seleccion:
;;;   Modo      : cambia entre Interseccion / Talud / Manual
;;;   Pendiente : configura los valores H y Z del talud
;;;
;;; Configuracion persistente (se guarda entre sesiones de AutoCAD):
;;;   - Primer uso: Modo 1, pendiente 1.5:1.
;;;   - Luego arranca con el ultimo modo y la ultima pendiente usados.
;;;
;;; Notas:
;;;   - La pendiente se mide en el plano de la polilinea: H sobre el eje X,
;;;     Z sobre el eje Y (secciones sin exageracion vertical).
;;;   - Se conservan bulges, anchos, capa, propiedades y handle del objeto
;;;     (si el punto cae en un arco, el arco se corta correctamente).
;;;   - Polilineas cerradas: se deben abrir antes.
;;;   - Cada operacion se puede deshacer individualmente con U.
;;; ==========================================================================

(vl-load-com)

;;; ---------- Configuracion persistente --------------------------------------
(defun ES:getcfg (key def / v)
  (if (and (setq v (getenv key)) (/= v "")) v def)
)

(defun ES:num (x / s)
  (setq s (rtos x 2 4))
  (if (vl-string-search "." s)
    (setq s (vl-string-right-trim "." (vl-string-right-trim "0" s)))
  )
  s
)

;;; ---------- Utilidades -----------------------------------------------------
;;; Divide la lista DXF de una LWPOLYLINE en (cabecera vertices cola)
(defun ES:split (el / head verts tail cur inv code)
  (foreach it el
    (setq code (car it))
    (cond
      ((= code 10)
       (if cur (setq verts (cons (reverse cur) verts)))
       (setq cur (list it) inv T)
      )
      ((and inv (member code '(40 41 42 91)))
       (setq cur (cons it cur))
      )
      (inv
       (setq verts (cons (reverse cur) verts)
             cur   nil
             inv   nil
             tail  (cons it tail)
       )
      )
      ((null verts) (setq head (cons it head)))
      (T (setq tail (cons it tail)))
    )
  )
  (if cur (setq verts (cons (reverse cur) verts)))
  (list (reverse head) (reverse verts) (reverse tail))
)

(defun ES:vset (v code val)
  (if (assoc code v)
    (subst (cons code val) (assoc code v) v)
    (append v (list (cons code val)))
  )
)

(defun ES:sub (l s e / r i)
  (setq i 0)
  (foreach x l
    (if (and (>= i s) (<= i e)) (setq r (cons x r)))
    (setq i (1+ i))
  )
  (reverse r)
)

(defun ES:2d (p) (list (car p) (cadr p)))
(defun ES:dot (a b) (apply '+ (mapcar '* a b)))
(defun ES:bul (v) (cond ((cdr (assoc 42 v))) (0.0)))

;;; Validacion basica de la polilinea a modificar
(defun ES:valida (el)
  (cond
    ((/= (cdr (assoc 0 el)) "LWPOLYLINE")
     (princ "\nEl objeto no es una polilinea (LWPOLYLINE). Use CONVERTPOLY si es una polilinea antigua.")
     nil)
    ((= 1 (logand 1 (cdr (assoc 70 el))))
     (princ "\nLa polilinea es cerrada; abrala antes de usar EXTSEG.")
     nil)
    (T T)
  )
)

;;; Puntos WCS de la recta del segmento destino, 'ARC si es curvo, nil si invalido
(defun ES:segB (en pw / el typ cp par i ep q1 q2 pm)
  (setq el (entget en) typ (cdr (assoc 0 el)))
  (cond
    ((= typ "LINE")
     (list (cdr (assoc 10 el)) (cdr (assoc 11 el)))
    )
    ((member typ '("XLINE" "RAY"))
     (list (cdr (assoc 10 el))
           (mapcar '+ (cdr (assoc 10 el)) (cdr (assoc 11 el))))
    )
    ((member typ '("LWPOLYLINE" "POLYLINE"))
     (setq cp  (vlax-curve-getClosestPointTo en pw)
           par (vlax-curve-getParamAtPoint en cp)
           ep  (fix (vlax-curve-getEndParam en))
           i   (fix par)
     )
     (if (>= i ep) (setq i (1- ep)))
     (setq q1 (vlax-curve-getPointAtParam en i)
           q2 (vlax-curve-getPointAtParam en (1+ i))
           pm (vlax-curve-getPointAtParam en (+ i 0.5))
     )
     (if (equal pm
                (mapcar '(lambda (a b) (/ (+ a b) 2.0)) q1 q2)
                (* 1e-6 (max 1.0 (distance q1 q2))))
       (list q1 q2)
       'ARC
     )
    )
    (T nil)
  )
)

;;; Pide el segmento destino y devuelve (q1 q2) en el OCS de enA, o nil
(defun ES:pideDestino (enA / sB segB)
  (setvar "ERRNO" 0)
  (while (and (null (setq sB (entsel "\nSeleccione el segmento destino (polilinea, linea, xline o rayo): ")))
              (= (getvar "ERRNO") 7))
    (princ "\nNo se selecciono ningun objeto.")
    (setvar "ERRNO" 0)
  )
  (if sB
    (progn
      (setq segB (ES:segB (car sB) (trans (cadr sB) 1 0)))
      (cond
        ((null segB) (princ "\nObjeto destino no valido.") nil)
        ((= segB 'ARC) (princ "\nEl segmento destino es curvo; seleccione un segmento recto.") nil)
        (T (list (ES:2d (trans (car segB) 0 enA))
                 (ES:2d (trans (cadr segB) 0 enA))))
      )
    )
  )
)

;;; Reescribe la polilinea con la nueva lista de vertices
(defun ES:aplicar (doc enA head newv tail / res)
  (setq head (subst (cons 90 (length newv)) (assoc 90 head) head))
  (vla-StartUndoMark doc)
  (setq res (entmod (append head (apply 'append newv) tail)))
  (vla-EndUndoMark doc)
  (if res
    (progn (entupd enA) T)
    (progn (princ "\nNo se pudo modificar la polilinea (capa bloqueada?).") nil)
  )
)

;;; Interseccion de la recta de talud que sale de P (sentido horizontal SX)
;;; con la recta Q1-Q2. Prueba subir y bajar; prioriza el corte dentro del
;;; segmento destino y luego el mas cercano.
(defun ES:talud (P sx q1 q2 H Z / qd dir X u onq dd best)
  (setq qd (mapcar '- q2 q1))
  (foreach sz '(1.0 -1.0)
    (setq dir (list (* sx H) (* sz Z))
          X   (inters P (mapcar '+ P dir) q1 q2 nil))
    (if (and X (> (ES:dot (mapcar '- X P) dir) 1e-9))
      (progn
        (setq u   (/ (ES:dot (mapcar '- X q1) qd) (ES:dot qd qd))
              onq (and (>= u -1e-9) (<= u (+ 1.0 1e-9)))
              dd  (distance P X))
        (if (or (null best)
                (and onq (not (cadr best)))
                (and (eq onq (cadr best)) (< dd (caddr best))))
          (setq best (list X onq dd))
        )
      )
    )
  )
  best                                  ; (X dentroDelSegmento distancia)
)

;;; ---------- MODO 1: Interseccion -------------------------------------------
(defun ES:modo1 (sA doc / enA elA cpA parts head verts tail n i vA1 vA2
                   pw1 pw2 toEnd q p1 p2 X base tip d tt newv nDel)
  (setq enA (car sA) elA (entget enA))
  (if (ES:valida elA)
    (progn
      (setq cpA   (vlax-curve-getClosestPointTo enA (trans (cadr sA) 1 0))
            parts (ES:split elA)
            head  (car parts)
            verts (cadr parts)
            tail  (caddr parts)
            n     (length verts)
            i     (fix (vlax-curve-getParamAtPoint enA cpA)))
      (if (>= i (1- n)) (setq i (- n 2)))
      (setq vA1 (nth i verts)
            vA2 (nth (1+ i) verts))
      (if (> (abs (ES:bul vA1)) 1e-12)
        (princ "\nEl segmento seleccionado es un arco; debe ser un segmento recto.")
        (progn
          (setq pw1   (vlax-curve-getPointAtParam enA i)
                pw2   (vlax-curve-getPointAtParam enA (1+ i))
                toEnd (< (distance cpA pw2) (distance cpA pw1)))
          (grdraw (trans pw1 0 1) (trans pw2 0 1) 1 1)
          (setq q (ES:pideDestino enA))
          (redraw)
          (if q
            (progn
              (setq p1 (ES:2d (cdr (assoc 10 vA1)))
                    p2 (ES:2d (cdr (assoc 10 vA2)))
                    X  (inters p1 p2 (car q) (cadr q) nil))
              (if toEnd (setq base p1 tip p2) (setq base p2 tip p1))
              (cond
                ((null X)
                 (princ "\nLos segmentos son paralelos: no hay interseccion."))
                ((<= (setq d  (mapcar '- tip base)
                           tt (/ (ES:dot (mapcar '- X base) d) (ES:dot d d)))
                     1e-9)
                 (princ "\nLa interseccion queda hacia el otro extremo; seleccione cerca del extremo opuesto."))
                (T
                 (setq X (ES:2d X))
                 (if toEnd
                   (setq newv (append (ES:sub verts 0 i)
                                      (list (ES:vset (ES:vset vA2 10 X) 42 0.0)))
                         nDel (- n i 2))
                   (setq newv (cons (ES:vset vA1 10 X)
                                    (ES:sub verts (1+ i) (1- n)))
                         nDel i))
                 (if (ES:aplicar doc enA head newv tail)
                   (princ (strcat (if (< tt 1.0)
                                    "\nSegmento recortado hasta la interseccion."
                                    "\nSegmento extendido hasta la interseccion.")
                                  (if (> nDel 0)
                                    (strcat " Se eliminaron " (itoa nDel)
                                            " segmento(s) que continuaban en esa direccion.")
                                    ""))))
                )
              )
            )
          )
        )
      )
    )
  )
  (princ)
)

;;; ---------- Utilidades comunes a los modos 2 y 3 ----------------------------
;;; Signo horizontal (+1/-1/0) del tramo que sale de P hacia el parametro PQ
(defun ES:ladoX (enA Po pq / pt dx)
  (setq pt (ES:2d (trans (vlax-curve-getPointAtParam enA pq) 0 enA))
        dx (- (car pt) (car Po)))
  (cond ((> dx 1e-9) 1.0) ((< dx -1e-9) -1.0) (T 0.0))
)

;;; Vector unitario (OCS) del tramo que sale de P hacia el parametro PQ
(defun ES:ladoV (enA Po pq / v l)
  (setq v (mapcar '- (ES:2d (trans (vlax-curve-getPointAtParam enA pq) 0 enA)) Po)
        l (distance '(0.0 0.0) v))
  (if (> l 1e-12) (mapcar '(lambda (c) (/ c l)) v) '(0.0 0.0))
)

;;; Pide el punto inicial sobre la polilinea y devuelve un "contexto":
;;; (cpP Po k f hasF hasB pEnd head verts tail n)   o nil
(defun ES:puntoInicio (enA elA msg / pt cpP p pEnd parts n k f)
  (redraw enA 3)
  (setq pt (getpoint msg))
  (redraw enA 4)
  (if pt
    (progn
      (setq cpP   (vlax-curve-getClosestPointTo enA (trans pt 1 0))
            p     (vlax-curve-getParamAtPoint enA cpP)
            pEnd  (vlax-curve-getEndParam enA)
            parts (ES:split elA)
            n     (length (cadr parts))
            k     (fix p)
            f     (- p k))
      (if (> f (- 1.0 1e-9)) (setq k (1+ k) f 0.0))
      (if (< f 1e-9) (setq f 0.0))
      (if (> k (1- n)) (setq k (1- n) f 0.0))
      (setq p (+ k f))
      (list cpP (ES:2d (trans cpP 0 enA)) k f
            (< p (- pEnd 1e-9)) (> p 1e-9) pEnd
            (car parts) (cadr parts) (caddr parts) n)
    )
  )
)

;;; Construye la nueva lista de vertices: conserva la polilinea hasta el
;;; punto Po (parametro k+f) y agrega el segmento Po->X.
;;; FWD = T  : se conserva inicio..Po y se elimina lo posterior
;;; FWD = nil: se conserva Po..fin y se elimina lo anterior
(defun ES:reconstruir (verts n k f fwd Po X / vk b nb)
  (setq vk (nth k verts) b (ES:bul vk))
  (if fwd
    (if (= f 0.0)
      (append (ES:sub verts 0 (1- k))
              (list (ES:vset vk 42 0.0)
                    (ES:vset (ES:vset vk 10 X) 42 0.0)))
      (progn
        (setq nb (if (= b 0.0) 0.0 (/ (sin (* (atan b) f)) (cos (* (atan b) f)))))
        (append (ES:sub verts 0 (1- k))
                (list (ES:vset vk 42 nb)
                      (ES:vset (ES:vset (nth (1+ k) verts) 10 Po) 42 0.0)
                      (ES:vset (ES:vset (nth (1+ k) verts) 10 X) 42 0.0)))
      )
    )
    (if (= f 0.0)
      (cons (ES:vset (ES:vset vk 10 X) 42 0.0)
            (ES:sub verts k (1- n)))
      (progn
        (setq nb (if (= b 0.0) 0.0
                   (/ (sin (* (atan b) (- 1.0 f))) (cos (* (atan b) (- 1.0 f))))))
        (append (list (ES:vset (ES:vset vk 10 X) 42 0.0)
                      (ES:vset (ES:vset vk 10 Po) 42 nb))
                (ES:sub verts (1+ k) (1- n)))
      )
    )
  )
)

;;; ---------- MODO 2: Talud desde un punto -----------------------------------
(defun ES:modo2 (sA H Z doc / enA elA ctx cpP Po k f hasF hasB pEnd head
                   verts tail n p sF sB q best c side fwd X newv)
  (setq enA (car sA) elA (entget enA))
  (if (and (ES:valida elA)
           (setq ctx (ES:puntoInicio enA elA "\nPunto a partir del cual se prolonga el talud: ")))
    (progn
      (mapcar 'set '(cpP Po k f hasF hasB pEnd head verts tail n) ctx)
      (setq p  (+ k f)
            sF (if hasF (ES:ladoX enA Po (min pEnd (+ p 1e-4))) 0.0)
            sB (if hasB (ES:ladoX enA Po (max 0.0 (- p 1e-4))) 0.0))
      (setq q (ES:pideDestino enA))
      (redraw)
      (if q
        (progn
          (foreach sx '(1.0 -1.0)
            (setq side
              (cond
                ((not hasF) (if (/= sB sx) 'F))  ; punto en extremo final: prolonga hacia afuera
                ((not hasB) (if (/= sF sx) 'B))  ; punto en extremo inicial: prolonga hacia afuera
                ((= sF sx) 'F)                   ; reemplaza el tramo posterior al punto
                ((= sB sx) 'B)                   ; reemplaza el tramo anterior al punto
                (T nil)))
            (if (and side (setq c (ES:talud Po sx (car q) (cadr q) H Z)))
              (if (or (null best)
                      (and (cadr c) (not (cadr best)))
                      (and (eq (cadr c) (cadr best)) (< (caddr c) (caddr best))))
                (setq best (append c (list side))))
            )
          )
          (if (null best)
            (princ (strcat "\nLa recta de talud " (ES:num H) ":" (ES:num Z)
                           " no corta al segmento destino. La polilinea no se modifico."))
            (progn
              (setq X    (ES:2d (car best))
                    fwd  (= (cadddr best) 'F)
                    newv (ES:reconstruir verts n k f fwd Po X))
              (if (ES:aplicar doc enA head newv tail)
                (princ (strcat "\nTalud " (ES:num H) ":" (ES:num Z)
                               " trazado desde el punto"
                               (if (if fwd hasF hasB)
                                 "; se elimino el tramo que continuaba en esa direccion."
                                 ".")))
              )
            )
          )
        )
      )
    )
  )
  (princ)
)

;;; ---------- MODO 3: Manual (punto inicial y punto final) -------------------
(defun ES:modo3 (sA doc / enA elA ctx cpP Po k f hasF hasB pEnd head verts
                   tail n p pt2 X l fwd newv pPick)
  (setq enA (car sA) elA (entget enA))
  (if (ES:valida elA)
    ;; Parametro del clic de seleccion: indica la porcion a CONSERVAR
    (setq pPick (vlax-curve-getParamAtPoint enA
                  (vlax-curve-getClosestPointTo enA (trans (cadr sA) 1 0)))))
  (if (and pPick
           (setq ctx (ES:puntoInicio enA elA "\nPunto a partir del cual se traza la extension: ")))
    (progn
      (mapcar 'set '(cpP Po k f hasF hasB pEnd head verts tail n) ctx)
      (setq p   (+ k f)
            pt2 (getpoint (trans cpP 0 1) "\nPunto final de la extension: "))
      (if pt2
        (progn
          (setq X (ES:2d (trans pt2 1 enA))
                l (distance X Po))
          ;; Porcion a conservar segun donde se selecciono la polilinea:
          ;;   clic antes del punto  -> se conserva inicio..punto (fwd = T)
          ;;   clic despues del punto -> se conserva punto..fin   (fwd = nil)
          ;; Si el punto es un extremo, solo existe una porcion: se prolonga.
          (cond
            ((not hasF) (setq fwd T))
            ((not hasB) (setq fwd nil))
            ((< pPick (- p 1e-9)) (setq fwd T))
            ((> pPick (+ p 1e-9)) (setq fwd nil))
          )
          (cond
            ((< l 1e-9)
             (princ "\nEl punto final coincide con el punto inicial."))
            ((and hasF hasB (equal pPick p 1e-9))
             (princ "\nLa polilinea se selecciono justo en el punto inicial; seleccionela sobre la porcion a conservar."))
            (T
              (setq newv (ES:reconstruir verts n k f fwd Po X))
              (if (ES:aplicar doc enA head newv tail)
                (princ (strcat "\nExtension manual trazada"
                               (if (if fwd hasF hasB)
                                 "; se conservo la porcion seleccionada y se elimino la otra."
                                 ".")))
              )
            )
          )
        )
      )
    )
  )
  (princ)
)

;;; ---------- Entradas de configuracion ---------------------------------------
;;; Pide H y Z; devuelve (H Z) y los guarda
(defun ES:pidePendiente (H Z / r)
  (initget 6)
  (if (setq r (getreal (strcat "\nValor H (horizontal) <" (ES:num H) ">: ")))
    (setq H r))
  (initget 6)
  (if (setq r (getreal (strcat "\nValor Z (vertical) <" (ES:num Z) ">: ")))
    (setq Z r))
  (setenv "EXTSEG_H" (rtos H 2 8))
  (setenv "EXTSEG_Z" (rtos Z 2 8))
  (princ (strcat "\nPendiente configurada H:Z = " (ES:num H) ":" (ES:num Z)))
  (list H Z)
)

(defun ES:nombreModo (mode)
  (cond ((= mode 2) "Talud") ((= mode 3) "Manual") (T "Interseccion"))
)

(defun ES:codigoModo (kw)
  (cond ((= kw "Talud") 2) ((= kw "Manual") 3) (T 1))
)

;;; ---------- Comando principal ----------------------------------------------
(defun c:EXTSEG (/ *error* doc mode H Z go sA r hz)

  (defun *error* (msg)
    (if doc (vla-EndUndoMark doc))
    (redraw)
    (if (not (wcmatch (strcase msg) "*CANCEL*,*QUIT*,*BREAK*"))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  (setq doc  (vla-get-ActiveDocument (vlax-get-acad-object))
        mode (atoi (ES:getcfg "EXTSEG_Modo" "1"))
        H    (atof (ES:getcfg "EXTSEG_H" "1.5"))
        Z    (atof (ES:getcfg "EXTSEG_Z" "1"))
        go   T)
  (if (not (member mode '(1 2 3))) (setq mode 1))
  (if (<= H 0.0) (setq H 1.5))
  (if (<= Z 0.0) (setq Z 1.0))

  ;; ---- Eleccion inicial del modo (entrada dinamica) ----
  ;; Enter acepta el modo por defecto / ultimo usado.
  (setq r "Pendiente")
  (while (= r "Pendiente")
    (princ (strcat "\nPendiente de talud actual H:Z = " (ES:num H) ":" (ES:num Z)))
    (initget "Interseccion Talud Manual Pendiente")
    (setq r (getkword (strcat "\nElija el modo [Interseccion/Talud/Manual/Pendiente] <"
                              (ES:nombreModo mode) ">: ")))
    (cond
      ((null r))
      ((= r "Pendiente")
       (setq hz (ES:pidePendiente H Z) H (car hz) Z (cadr hz)))
      (T (setq mode (ES:codigoModo r)))
    )
  )
  (setenv "EXTSEG_Modo" (itoa mode))

  (while go
    (princ (strcat "\nModo actual: "
                   (cond
                     ((= mode 1) "1 - Interseccion")
                     ((= mode 2) (strcat "2 - Talud H:Z = " (ES:num H) ":" (ES:num Z)))
                     (T "3 - Manual"))))
    (initget "Modo Pendiente")
    (setvar "ERRNO" 0)
    (setq sA (entsel (cond
                       ((= mode 1) "\nSeleccione el segmento a extender (cerca del extremo) o [Modo/Pendiente] <salir>: ")
                       ((= mode 2) "\nSeleccione la polilinea o [Modo/Pendiente] <salir>: ")
                       (T "\nSeleccione la polilinea sobre la porcion a conservar o [Modo/Pendiente] <salir>: "))))
    (cond
      ((= sA "Modo")
       (initget "Interseccion Talud Manual")
       (setq r (getkword (strcat "\nModo [Interseccion/Talud/Manual] <"
                                 (ES:nombreModo mode) ">: ")))
       (if r (setq mode (ES:codigoModo r)))
       (setenv "EXTSEG_Modo" (itoa mode))
      )
      ((= sA "Pendiente")
       (setq hz (ES:pidePendiente H Z) H (car hz) Z (cadr hz))
      )
      ((and (null sA) (= (getvar "ERRNO") 7))
       (princ "\nNo se selecciono ningun objeto.")
      )
      ((null sA) (setq go nil))
      (T
       (setenv "EXTSEG_Modo" (itoa mode))
       (cond
         ((= mode 1) (ES:modo1 sA doc))
         ((= mode 2) (ES:modo2 sA H Z doc))
         (T (ES:modo3 sA doc)))
      )
    )
  )
  (redraw)
  (princ)
)

(princ "\nExtenderSegmento.lsp cargado. Comando: EXTSEG")
(princ)
