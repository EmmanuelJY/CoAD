;;; =====================================================================
;;; PLANTILLA.lsp  -  Comando: PLT  (otros: PLTCFG, PLTAYUDA)
;;; ---------------------------------------------------------------------
;;; @herramienta PLANTILLA
;;; @version     1.0 2026-12-11
;;; @prefijo     PLT
;;; @comandos    PLT, PLTCFG, PLTAYUDA
;;; @requiere    (nada)
;;; @datos-dwg   ldata "PLT" (configuracion)
;;; @probado     sin probar
;;; ---------------------------------------------------------------------
;;; Plantilla base para rutinas CoAD. Para usarla:
;;;   1. Copiar a DEV/<area>/<Nombre>/<Nombre>.lsp.
;;;   2. Reemplazar PLT por el prefijo nuevo (unico en herramientas.json)
;;;      y PLANTILLA por el nombre de la herramienta.
;;;   3. Escribir la logica en PLT:proceso.
;;;
;;; Ya resuelve: un solo U deshace todo, *error* que limpia temporales y
;;; restaura variables, Esc sin mensaje de error, seleccion implicita,
;;; configuracion guardada en el dibujo, ultima opcion recordada,
;;; plan + confirmacion y resumen final con avisos.
;;;
;;; Uso: APPLOAD -> PLANTILLA.lsp -> PLT
;;; =====================================================================

(vl-load-com)
(setq *PLT:VERSION* "1.0 2026-12-11")

;;; ---------------- CONFIGURACION (valores por defecto) ----------------
(setq *PLT:APP* "PLT")              ; nombre del ldata donde se guarda la configuracion
(setq *PLT:DEF*
  '(("MODO"    . "Rapido")          ; ultima opcion usada
    ("CAPA"    . "")                ; "" = capa actual
    ("ESCALA"  . 1.0)))             ; ejemplo de valor numerico

;;; ---------------- CONFIGURACION EN EL DIBUJO ----------------
(defun PLT:get (k / v)
  (setq v (vlax-ldata-get *PLT:APP* k))
  (if (null v) (cdr (assoc k *PLT:DEF*)) v))

(defun PLT:set (k v) (vlax-ldata-put *PLT:APP* k v) v)

;;; ---------------- UTILIDADES ----------------
(defun PLT:doc () (vla-get-ActiveDocument (vlax-get-acad-object)))

;;; Objetos temporales: se borran al terminar o si hay error/Esc
(defun PLT:tmp (o) (if o (setq *PLT:TMP* (cons o *PLT:TMP*))) o)
(defun PLT:limpiar-tmp ()
  (foreach o *PLT:TMP*
    (if (and o (not (vlax-erased-p o))) (vl-catch-all-apply 'vla-Delete (list o))))
  (setq *PLT:TMP* nil))

;;; Avisos: se acumulan y se muestran juntos al final
(defun PLT:aviso (s) (setq *PLT:AVISOS* (cons s *PLT:AVISOS*)))
(defun PLT:mostrar-avisos ()
  (if *PLT:AVISOS*
    (progn
      (princ (strcat "\n--- " (itoa (length *PLT:AVISOS*)) " aviso(s) ---"))
      (foreach s (reverse *PLT:AVISOS*) (princ (strcat "\n  - " s))))))

;;; Seleccion: usa la implicita si existe; si no, pide designar
(defun PLT:seleccion (filtro msg / ss)
  (setq ss (ssget "_I" filtro))
  (if (null ss) (progn (princ msg) (setq ss (ssget filtro))))
  (sssetfirst nil nil)
  ss)

;;; Confirmacion [Si/No] <Si>
(defun PLT:confirmar (msg / r)
  (initget "Si No")
  (setq r (getkword (strcat msg " [Si/No] <Si>: ")))
  (/= r "No"))

;;; ---------------- LOGICA ----------------
(defun PLT:proceso (modo / ss n)
  (setq ss (PLT:seleccion '((0 . "LINE,LWPOLYLINE")) "\nDesigna lineas o polilineas: "))
  (if (null ss)
    (princ "\nNada designado.")
    (progn
      (setq n (sslength ss))
      ;; Plan: decir que se va a hacer antes de hacerlo (procesos masivos)
      (princ (strcat "\nPlan: procesar " (itoa n) " objeto(s) en modo " modo "."))
      (if (PLT:confirmar "\nContinuar?")
        (progn
          ;; ... aqui va el trabajo; registrar temporales con PLT:tmp
          ;; ... y problemas con PLT:aviso
          (princ (strcat "\nPLANTILLA: " (itoa n) " objeto(s) procesados.")))
        (princ "\nCancelado: no se modifico nada.")))))

;;; ---------------- EJECUCION (un solo U, *error*) ----------------
(defun PLT:ejecutar (fn args / *error* doc eco)
  (setq doc (PLT:doc))
  (defun *error* (msg)
    (PLT:limpiar-tmp)
    (if eco (setvar "CMDECHO" eco))
    (vl-catch-all-apply 'vla-EndUndoMark (list doc))
    (if (and msg (not (wcmatch (strcase msg) "*CANCEL*,*EXIT*,*QUIT*,*BREAK*,*CANCELAR*")))
      (princ (strcat "\nError: " msg)))
    (PLT:mostrar-avisos)
    (princ))
  (setq eco (getvar "CMDECHO") *PLT:TMP* nil *PLT:AVISOS* nil)
  (vla-StartUndoMark doc)
  (setvar "CMDECHO" 0)
  (apply fn args)
  (PLT:limpiar-tmp)
  (setvar "CMDECHO" eco)
  (vla-EndUndoMark doc)
  (PLT:mostrar-avisos)
  (princ))

;;; ---------------- COMANDOS ----------------
(defun c:PLT (/ op)
  (initget "Rapido Completo Configurar")
  (setq op (getkword (strcat "\nPlantilla [Rapido/Completo/Configurar] <" (PLT:get "MODO") ">: ")))
  (if (null op) (setq op (PLT:get "MODO")))
  (if (= op "Configurar")
    (c:PLTCFG)
    (progn (PLT:set "MODO" op) (PLT:ejecutar 'PLT:proceso (list op))))
  (princ))

(defun c:PLTCFG (/ v)
  (setq v (getreal (strcat "\nEscala <" (rtos (PLT:get "ESCALA") 2 3) ">: ")))
  (if v (PLT:set "ESCALA" v))
  (princ "\nConfiguracion guardada en el dibujo.")
  (princ))

(defun c:PLTAYUDA ()
  (princ (strcat "\n--- PLANTILLA " *PLT:VERSION* " ---"
                 "\nPLT       Comando principal [Rapido/Completo/Configurar]"
                 "\nPLTCFG    Configuracion (se guarda en el dibujo)"
                 "\nPLTAYUDA  Esta lista"))
  (princ))

(princ (strcat "\nPLANTILLA " *PLT:VERSION* " cargado. PLT ejecuta - PLTAYUDA lista los comandos."))
(princ)
