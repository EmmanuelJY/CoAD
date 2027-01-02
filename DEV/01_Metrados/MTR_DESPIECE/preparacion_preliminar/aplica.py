r"""aplica.py: genera ap.scr desde plan.json y lo ejecuta sobre copias -> org\Pxx\Pxx_org.dwg"""
from geo2 import *
import acr,shutil
HEAD='''(setvar "CMDECHO" 0)
(setvar "OSMODE" 0)
(setvar "PICKSTYLE" 0)
(setvar "COPYMODE" 1)
(setvar "FILEDIA" 0)
_.TILEMODE 1
_.UCS _W
(setq lk nil dd nil l (tblnext "LAYER" T))
(while l (setq f (cdr (assoc 70 l))) (if (/= 0 (logand f 5)) (setq lk (cons (cons (cdr (assoc 2 l)) f) lk))) (setq l (tblnext "LAYER")))
(defun setly (n f / e) (setq e (entget (tblobjname "LAYER" n))) (entmod (subst (cons 70 f) (assoc 70 e) e)))
(foreach q lk (setly (car q) (- (cdr q) (logand (cdr q) 5))))
(defun ad (l / e) (foreach h l (if (setq e (handent h)) (ssadd e ss) (princ (strcat "\\nNOHAY|" h)))))
(defun rc (h w x0 y0 x1 y1 / e d) (if h (progn (setq e (entget (handent h)) d (vl-remove-if '(lambda (q) (member (car q) '(10 40 41 42 91))) e)) (setq d (subst '(90 . 4) (assoc 90 d) d) d (subst '(70 . 1) (assoc 70 d) d)) (entmod (append d (list (list 10 x0 y1) (list 10 x1 y1) (list 10 x1 y0) (list 10 x0 y0))))) (entmake (list '(0 . "LWPOLYLINE") '(100 . "AcDbEntity") (cons 8 w) '(62 . 6) '(100 . "AcDbPolyline") '(90 . 4) '(70 . 1) (list 10 x0 y1) (list 10 x1 y1) (list 10 x1 y0) (list 10 x0 y0)))) (princ (strcat "\\nMARCO|" (cdr (assoc 5 (entget (if h (handent h) (entlast))))))))
(defun ti (h x y s / e) (if h (progn (setq e (vl-remove-if '(lambda (q) (= (car q) 3)) (entget (handent h)))) (setq e (subst (cons 1 s) (assoc 1 e) e) e (subst (list 10 x y 0.0) (assoc 10 e) e) e (subst (cons 40 2.5) (assoc 40 e) e) e (subst (cons 41 140.0) (assoc 41 e) e) e (subst (cons 71 1) (assoc 71 e) e)) (entmod e)) (entmake (list '(0 . "MTEXT") '(100 . "AcDbEntity") '(8 . "00-MTR") '(100 . "AcDbMText") (list 10 x y 0.0) '(40 . 2.5) '(41 . 140.0) '(71 . 1) '(72 . 5) (cons 1 s) '(7 . "Standard")))) (princ (strcat "\\nTITULO|" (cdr (assoc 5 (entget (if h (handent h) (entlast))))))))
'''
def esc(t): return ''.join(c if ord(c)<128 else '\\\\U+%04X'%ord(c) for c in t)
def gen(k):
    p=json.load(open(rf'{S}\org\{k}\plan.json')); X,Y=p['X'],p['Y']; o=[HEAD.rstrip()]
    def sel(L):
        o.append('(setq ss (ssadd))')
        for i in range(0,len(L),20): o.append("(ad '("+' '.join(f'"{h}"' for h in L[i:i+20])+'))')
    n=lambda v:f'{v:.6f}'
    DIS={'P05':['18AEB0','18AE96'],'P06':['100CB1','100CCB']}
    if k in DIS: sel(DIS[k]); o.append('(command "_.DIMDISASSOCIATE" ss "")')
    for h in p.get('quita',[]): o.append(f'(if (setq e (handent "{h}")) (entdel e))')
    for L,dx,dy in p['cp']:   # copias antes de mover
        sel(L); o.append('(setq u (entlast))'); o.append(f'(command "_.COPY" ss "" (list 0.0 0.0 0.0) (list {n(dx)} {n(dy)} 0.0))')
        o.append('(while (setq u (entnext u)) (if (not (member (cdr (assoc 0 (entget u))) (list "VERTEX" "SEQEND" "ATTRIB"))) (princ (strcat "\\nCOPIA|" (cdr (assoc 5 (entget u)))))))')
    for L,dx,dy in p['mv']:
        if abs(dx)<1e-4 and abs(dy)<1e-4: continue
        sel(L); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {n(dx)} {n(dy)} 0.0))')
    sob=[r[0] for r in p['sob'] if r[1][2]-r[1][0]>140]; m=p['marc']
    for g,h,x0,y0,x1,y1 in m:
        if not h and sob: h=sob.pop()
        o.append(f'(rc {chr(34)+h+chr(34) if h else "nil"} "00-RECUADROS" {n(X+x0)} {n(Y+min(y0,y1))} {n(X+x1)} {n(Y+max(y0,y1))})')
    for g,h,x,y,t in p['tit']: o.append(f'(ti {chr(34)+h+chr(34) if h else "nil"} {n(X+x)} {n(Y+y)} "{esc(t).replace(" ",chr(92)*2+"~") if h and k=="P02" else esc(t)}")')
    if not p['sust']: o.append(f'(rc nil "_SUSTENTOS" {n(X)} {n(Y-911)} {n(X+1184)} {n(Y)})')
    if k=='P04':
        M={g:(x0,y0,x1,y1) for g,h,x0,y0,x1,y1 in m}; a=M['B2']; b=M['B4']
        o.append(f'(setq e (entget (handent "E341B")) n 0 v (list (list 10 {n(X+222)} {n(Y+a[3])}) (list 10 {n(X+222)} {n(Y+a[1]-7)})))'); o.append("(setq r (mapcar '(lambda (q) (if (= (car q) 10) (progn (setq n (1+ n)) (nth (rem (1- n) 2) v)) q)) e))"); o.append('(entmod r)')
    o.append('(setq e (entget (tblobjname "LAYER" "00-RECUADROS")))'); o.append('(entmod (subst (cons 62 (abs (cdr (assoc 62 e)))) (assoc 62 e) e))')
    o+=['(foreach q lk (setly (car q) (cdr q)))','_.TILEMODE 1',f'_.SAVEAS 2018 "{S}\\org\\{k}\\{k}_org.dwg"','(princ "\\nFINAP")','_.QUIT _Y','']
    open(rf'{S}\org\{k}\ap.scr','w',encoding='cp1252').write('\n'.join(o))
if __name__=='__main__':
    ks=sys.argv[1:] or KS
    for k in ks:
        q=rf'{S}\org\{k}\{k}_org.dwg'
        if os.path.exists(q): os.remove(q)
        gen(k)
    acr.go('ap','FINAP',ks)
    for k in ks:
        t=open(rf'{S}\org\{k}\ap.log',encoding='utf-8-sig',errors='replace').read(); g=lambda r:len(set(re.findall(r'^'+r+r'\|(\w+)',t,re.M)))
        print(k,'copias',g('COPIA'),'marcos',g('MARCO'),'titulos',g('TITULO'),'nohay',g('NOHAY'),'existe',os.path.exists(rf'{S}\org\{k}\{k}_org.dwg'))
