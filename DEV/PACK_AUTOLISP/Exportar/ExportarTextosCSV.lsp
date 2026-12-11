;;; ============================================================
;;; ExportarTextosCSV.lsp
;;; Comando: EXPTXT
;;;
;;; - Pide seleccionar objetos en bucle (Enter para confirmar cada seleccion).
;;; - Filtra TEXT y MTEXT de las capas 00-PGR y 00-MTR.
;;; - Escribe una linea por seleccion en <NombreDWG>_TEXTOS.csv
;;;   (misma carpeta del DWG): primero 00-PGR, luego todos los 00-MTR,
;;;   separados por punto y coma.
;;; - Termina cuando se da Enter con una seleccion vacia.
;;; ============================================================

(vl-load-com)

;; Gancho con el LISP maestro: si LOTE:ssget no existe, se define uno por defecto.
(if (not LOTE:ssget) (defun LOTE:ssget (f) (if f (ssget f) (ssget))))

;; Pide una seleccion usando LOTE:ssget (del maestro si esta cargado).
;; Tolera que la version externa tenga 0 o 1 argumentos.
(defun ETC:ssget (/ r msg)
  (setq r (vl-catch-all-apply 'LOTE:ssget '(nil)))
  (if (vl-catch-all-error-p r)
    (progn
      (setq msg (vl-catch-all-error-message r))
      (cond
        ((wcmatch (strcase msg) "*TOO MANY ARGUMENTS*")   ; la version externa no recibe argumentos
         (setq r (vl-catch-all-apply 'LOTE:ssget nil))
         (if (vl-catch-all-error-p r)
           (vl-exit-with-error (vl-catch-all-error-message r))))
        (T (vl-exit-with-error msg))                       ; Esc u otro error: se propaga al *error*
      )
    )
  )
  r
)

;;; ---------- Configuracion ----------
(setq ETC:CAPA_PGR "00-PGR")
(setq ETC:CAPA_MTR "00-MTR")
(setq ETC:SUFIJO   "_TEXTOS")
(setq ETC:SEP      ";")

;;; ---------- Utilidades ----------

;; Reemplaza todas las apariciones de 'viejo' por 'nuevo' en 's'
(defun ETC:ReemplazarTodo (nuevo viejo s / pos)
  (setq pos 0)
  (while (setq pos (vl-string-search viejo s pos))
    (setq s   (strcat (substr s 1 pos) nuevo (substr s (+ pos 1 (strlen viejo))))
          pos (+ pos (strlen nuevo))
    )
  )
  s
)

;; Codigos especiales de TEXT (%%d, %%c, %%p)
(defun ETC:LimpiarCodigos (s)
  (foreach par '(("°" "%%d") ("°" "%%D") ("Ø" "%%c") ("Ø" "%%C") ("±" "%%p") ("±" "%%P") ("%" "%%%"))
    (setq s (ETC:ReemplazarTodo (car par) (cadr par) s))
  )
  s
)

;; Quita los codigos de formato de un MTEXT
(defun ETC:LimpiarMText (s / i n c sig res fin tmp)
  (setq i 1 n (strlen s) res "")
  (while (<= i n)
    (setq c (substr s i 1))
    (cond
      ((= c "\\")
       (setq sig (substr s (1+ i) 1))
       (cond
         ((member sig '("P" "~"))                  ; salto de parrafo / espacio duro
          (setq res (strcat res " ") i (+ i 2)))
         ((member sig '("\\" "{" "}"))             ; caracteres escapados
          (setq res (strcat res sig) i (+ i 2)))
         ((member sig '("L" "l" "O" "o" "K" "k"))  ; subrayado, sobrerrayado, tachado
          (setq i (+ i 2)))
         ((= sig "S")                              ; texto apilado \Sa^b;
          (setq fin (vl-string-search ";" s i))
          (if fin
            (progn
              (setq tmp (substr s (+ i 2) (- fin i 1))
                    tmp (vl-string-translate "^#" "//" tmp)
                    res (strcat res tmp)
                    i   (+ fin 2)))
            (setq i (+ i 2))))
         ((member (strcase sig) '("F" "H" "W" "Q" "T" "A" "C" "P"))  ; codigos con parametro ...;
          (setq fin (vl-string-search ";" s i))
          (setq i (if fin (+ fin 2) (+ i 2))))
         (T (setq res (strcat res c) i (1+ i))))
      )
      ((member c '("{" "}")) (setq i (1+ i)))
      (T (setq res (strcat res c) i (1+ i)))
    )
  )
  res
)

;; Deja el texto apto para CSV (sin ; ni saltos de linea)
(defun ETC:TextoCSV (s)
  (setq s (vl-string-translate (strcat ETC:SEP "\n\r\t") ",   " s))
  (vl-string-trim " " s)
)

;; Une una lista de cadenas con el separador
(defun ETC:Unir (lst sep / res)
  (setq res "")
  (foreach x lst
    (setq res (if (= res "") x (strcat res sep x)))
  )
  ;; si el primer elemento es vacio se conserva el campo vacio
  (if (and lst (= (car lst) "")) (strcat sep (ETC:Unir (cdr lst) sep)) res)
)

;; Ordena (punto . texto) de arriba a abajo y de izquierda a derecha
(defun ETC:Ordenar (lst / tol)
  (setq tol 0.01)
  (vl-sort lst
    '(lambda (a b)
       (if (equal (cadr (car a)) (cadr (car b)) tol)
         (< (car (car a)) (car (car b)))
         (> (cadr (car a)) (cadr (car b)))
       )
     )
  )
)

;;; ---------- Comando principal ----------
(defun c:EXPTXT (/ *error* ruta ss i ent ed tipo capa txt pgr mtr campos linea f cont)

  (defun *error* (msg)
    (if f (close f))
    (if (not (member msg '("Function cancelled" "quit / exit abort" "Función cancelada")))
      (princ (strcat "\nError: " msg))
    )
    (princ)
  )

  (if (= 0 (getvar "DWGTITLED"))
    (progn (princ "\nGuarde el dibujo antes de exportar.") (exit))
  )

  (setq ruta (strcat (getvar "DWGPREFIX")
                     (vl-filename-base (getvar "DWGNAME"))
                     ETC:SUFIJO ".csv")
        cont 0)

  (princ (strcat "\nArchivo de salida: " ruta))
  (princ "\nSeleccione objetos y pulse Enter. Enter sin seleccion para terminar.")

  (while (setq ss (ETC:ssget))
    (setq pgr nil mtr nil i 0)
    (repeat (sslength ss)
      (setq ent  (ssname ss i)
            ed   (entget ent)
            tipo (cdr (assoc 0 ed))
            capa (strcase (cdr (assoc 8 ed)))
            i    (1+ i))
      (if (and (member tipo '("TEXT" "MTEXT"))
               (member capa (list (strcase ETC:CAPA_PGR) (strcase ETC:CAPA_MTR))))
        (progn
          (setq txt (vla-get-TextString (vlax-ename->vla-object ent)))
          (setq txt (if (= tipo "MTEXT") (ETC:LimpiarMText txt) txt)
                txt (ETC:TextoCSV (ETC:LimpiarCodigos txt)))
          (if (= capa (strcase ETC:CAPA_PGR))
            (setq pgr (cons (cons (cdr (assoc 10 ed)) txt) pgr))
            (setq mtr (cons (cons (cdr (assoc 10 ed)) txt) mtr))
          )
        )
      )
    )

    (if (or pgr mtr)
      (progn
        (if (not pgr) (princ (strcat "\n  Aviso: no hay texto en " ETC:CAPA_PGR " (campo vacio).")))
        (setq campos (append
                       (if pgr (mapcar 'cdr (ETC:Ordenar pgr)) '(""))
                       (mapcar 'cdr (ETC:Ordenar mtr))))
        (setq linea (ETC:Unir campos ETC:SEP))
        (if (setq f (open ruta "a"))
          (progn
            (write-line linea f)
            (close f)
            (setq f nil cont (1+ cont))
            (princ (strcat "\n  Linea " (itoa cont) ": " linea))
          )
          (princ "\n  No se pudo abrir el CSV (¿esta abierto en Excel?).")
        )
      )
      (princ (strcat "\n  La seleccion no contiene textos de " ETC:CAPA_PGR " / " ETC:CAPA_MTR "."))
    )
    (sssetfirst nil nil)
  )

  (princ (strcat "\nFin. Lineas exportadas: " (itoa cont) "  ->  " ruta))
  (princ)
)

(princ "\nExportarTextosCSV cargado. Comando: EXPTXT")
(princ)
