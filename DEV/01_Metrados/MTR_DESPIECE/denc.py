from geo2 import *
import acr
K=['P02','P04','P05','P07','P09','P10','P11']; SRC=lambda k: 'som' if k in('P07','P09','P10','P11') else 'org'
if __name__=='__main__':
    for k in K:
        p=json.load(open(rf'{S}\org\{k}\plan.json')); m=[q for q in p['marc'] if q[0]=='B4'][0]; X,Y=p['X'],p['Y']
        f=f'{S}/org/{k}/enc2.txt'.replace('\\','/')
        L=f'''(setvar "CMDECHO" 0)
(setq X0 {X!r} Y0 {Y!r} xa {X+148} xb {X+296} ya {Y+m[5]} yb {Y+m[3]} fh (open "{f}" "w"))
(defun rn (v) (rtos v 2 7))
(defun in (p) (and (< xa (car p) xb) (< ya (cadr p) yb)))
(defun pv (d / c v) (setq c (car d) v (cdr d)) (cond ((or (= c -1) (= c 330) (= c 360) (= c 100)) "") ((and (listp v) (numberp (car v))) (strcat (itoa c) "=" (if (in v) (strcat "@" (rn (- (car v) X0)) "," (rn (- (cadr v) Y0))) (strcat (rn (car v)) "," (rn (cadr v)))) ";")) ((= (type v) 'REAL) (strcat (itoa c) "=" (rn v) ";")) ((= (type v) 'INT) (strcat (itoa c) "=" (itoa v) ";")) ((= (type v) 'STR) (strcat (itoa c) "=" v ";")) (T "")))
(defun ck (e / r) (foreach d (entget e) (if (and (not r) (member (car d) '(10 11)) (listp (cdr d)) (in (cdr d))) (setq r T))) r)
(setq ss (ssget "_X" '((410 . "Model"))) i 0)
(repeat (sslength ss) (setq e (ssname ss i) i (1+ i)) (if (ck e) (progn (foreach d (entget e) (princ (pv d) fh)) (princ "\\n" fh))))
(close fh)
(princ "\\nFINCON")
_.QUIT _Y
'''
        open(rf'{S}\org\{k}\denc.scr','w').write(L)
    acr.go('denc','FINCON',K,7,lambda k:rf'{S}\org\{k}\{k}_{SRC(k)}.dwg')

