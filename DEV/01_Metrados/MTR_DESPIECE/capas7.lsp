;; CAPAS7: pasa a color 7 (blanco/negro) las capas en negro fijo del dibujo:
;; color 250 sin color verdadero, o RGB 0,0,0. Conserva apagado/congelado/bloqueado.
;; Incluye capas de referencia externa (requiere VISRETAIN = 1 para que se conserve).
;; No cambia grises (251-254, 64,64,64) ni objetos con color propio. No guarda el dibujo.
(defun c:CAPAS7 (/ la nm e c n)
  (setq n 0 la (tblnext "LAYER" T))
  (while la
    (setq nm (cdr (assoc 2 la)) e (entget (tblobjname "LAYER" nm)) c (cdr (assoc 62 e)))
    (if (or (and (= (abs c) 250) (null (assoc 420 e))) (= (cdr (assoc 420 e)) 0))
      (progn
        (setq e (vl-remove-if '(lambda (p) (member (car p) '(420 430))) e)
              e (subst (cons 62 (if (< c 0) -7 7)) (assoc 62 e) e))
        (if (entmod e)
          (progn (setq n (1+ n)) (princ (strcat "\n  " nm)))
          (princ (strcat "\n  NO SE PUDO: " nm)))))
    (setq la (tblnext "LAYER")))
  (princ (strcat "\nCapas cambiadas a color 7: " (itoa n)))
  (princ))
;; OBJ7: pasa a "por capa" los objetos con negro propio (color 250 o RGB 0,0,0), en modelo,
;; presentaciones y bloques, y los estilos de cota con color 250. Usar despues de CAPAS7.
;; Omite cotas y hatch asociativos (AutoCAD los recalcula al modificarlos): los cuenta y avisa.
(defun obj7:uno (en / e ty)
  (setq e (entget en) ty (cdr (assoc 0 e)))
  (if (and (or (and (= (cdr (assoc 62 e)) 250) (null (assoc 420 e))) (= (cdr (assoc 420 e)) 0))
           (not (member ty '("SEQEND" "BLOCK" "ENDBLK"))))
    (if (or (= ty "DIMENSION") (and (= ty "HATCH") (= (cdr (assoc 71 e)) 1)))
      (progn (setq om (1+ om)) (princ (strcat "\n  Omitido " ty " " (cdr (assoc 5 e)))))
      (if (entmod (append (vl-remove-if '(lambda (p) (member (car p) '(62 420 430))) e) '((62 . 256))))
        (setq n (1+ n))))))
(defun c:OBJ7 (/ b en e n om d c m ss i)
  (setq n 0 om 0 i 0
        ss (ssget "_X" '((-4 . "<OR") (62 . 250) (420 . 0) (-4 . "OR>"))))
  (if ss (repeat (sslength ss) (obj7:uno (ssname ss i)) (setq i (1+ i))))
  (setq b (tblnext "BLOCK" T))
  (while b
    (setq en (cdr (assoc -2 b)))
    (while en (obj7:uno en) (setq en (entnext en)))
    (setq b (tblnext "BLOCK")))
  (setq d (tblnext "DIMSTYLE" T))
  (while d
    (setq e (entget (tblobjname "DIMSTYLE" (cdr (assoc 2 d)))) m nil)
    (foreach c '(176 177 178) (if (= (cdr (assoc c e)) 250) (setq e (subst (cons c 256) (assoc c e) e) m T)))
    (if m (entmod e))
    (setq d (tblnext "DIMSTYLE")))
  (princ (strcat "\nObjetos pasados a por capa: " (itoa n) ". Omitidos: " (itoa om)))
  (princ))
(princ "\nComandos: CAPAS7, OBJ7")
(princ)
