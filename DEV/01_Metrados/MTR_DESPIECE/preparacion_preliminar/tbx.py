"""tbx.py [suf inv out] Pxx..: caja exacta de TEXT, MTEXT y atributos de bloques -> <out>.json"""
from geo2 import *
import acr
L=r'''(setvar "CMDECHO" 0)
(setq f (open "@@" "w"))
(defun g (c d) (cdr (assoc c d)))
(defun pr (tag o r a b c d) (write-line (strcat tag "|" (apply 'strcat (mapcar '(lambda (q / x y) (setq x (car q) y (cadr q)) (strcat (rtos (+ (car o) (- (* x (cos r)) (* y (sin r)))) 2 4) "," (rtos (+ (cadr o) (+ (* x (sin r)) (* y (cos r)))) 2 4) ";")) (list (list a b) (list c b) (list c d) (list a d))))) f))
(defun tt (h d / b) (if (and (/= "" (g 1 d)) (setq b (textbox d))) (pr h (g 10 d) (cond ((g 50 d)) (0.0)) (car (car b)) (cadr (car b)) (car (cadr b)) (cadr (cadr b)))))
(defun mt (h d / w v j x y r) (setq w (cond ((g 42 d)) (0.0)) v (cond ((g 43 d)) (0.0)) j (g 71 d) r (if (g 11 d) (angle '(0.0 0.0) (list (car (g 11 d)) (cadr (g 11 d)))) (cond ((g 50 d)) (0.0))) x (nth (rem (1- j) 3) (list 0.0 (/ w -2.0) (- w))) y (nth (/ (1- j) 3) (list (- v) (/ v -2.0) 0.0))) (pr h (g 10 d) r x y (+ x w) (+ y v)))
(setq ss (ssget "_X" '((410 . "Model") (-4 . "<OR") (0 . "TEXT,MTEXT") (-4 . "<AND") (0 . "INSERT") (66 . 1) (-4 . "AND>") (-4 . "OR>"))) i 0)
(repeat (sslength ss) (setq e (ssname ss i) d (entget e) i (1+ i) h (g 5 d)) (cond ((= "TEXT" (g 0 d)) (tt h d)) ((= "MTEXT" (g 0 d)) (mt h d)) (T (while (and (setq e (entnext e)) (= "ATTRIB" (g 0 (setq d (entget e))))) (if (= 0 (logand 1 (g 70 d))) (tt h d))))))
(close f)
(princ "\nFINTBX")
_.QUIT _Y
'''
def corre(ks,suf='_fmt',inv='extm',out='tbm'):
    for k in ks: open(rf'{S}\org\{k}\{out}.scr','w').write(L.replace('@@',rf'{S}\org\{k}\{out}.txt'.replace('\\','/')))
    acr.go(out,'FINTBX',ks,6,lambda k:rf'{S}\org\{k}\{k}{suf}.dwg')
    for k in ks:
        D=Dwg(k,inv+'.txt'); N={m[0]:m for m in D.M}; o={}
        for l in open(rf'{S}\org\{k}\{out}.txt'):
            h,r=l.rstrip().split('|'); P=[tuple(map(float,q.split(','))) for q in r.split(';') if q]; o[h]=uni(o.get(h),(min(p[0] for p in P),min(p[1] for p in P),max(p[0] for p in P),max(p[1] for p in P)))
        for h in o:
            if h in N and N[h][1]=='INSERT' and D.blk(N[h][4]): o[h]=uni(o[h],D.bb('INSERT',N[h][3],N[h][4]))
        json.dump(o,open(rf'{S}\org\{k}\{out}.json','w')); print(k,len(o))
if __name__=='__main__': corre(sys.argv[1:] or KS)
