"""dbox.py Pxx...: vuelca las entidades (DXF) de los recuadros B1,B2,B4 y T1 -> org\\Pxx\\e_<g>.txt ; caja(k) da los recuadros"""
from geo2 import *
import acr
def caja(k,suf='org'):
    p=rf'{S}\org\{k}\plan.json'
    if os.path.exists(p) and suf=='org':
        P=json.load(open(p)); return P['X'],P['Y'],{q[0]:(q[2],min(q[3],q[5]),q[4],max(q[3],q[5])) for q in P['marc']}
    D=Dwg(k); X,Y=org(D); R=[(e[0],(e[3][0]-X,e[3][1]-Y,e[3][2]-X,e[3][3]-Y)) for e in D.E if e[2]=='00-RECUADROS']; o={}
    R=[r for r in R if 140<r[1][2]-r[1][0]<160 and -1<=r[1][0]<=450 and -911<r[1][1]<0]
    C=collections.defaultdict(list)
    for h,b in R: C[round(b[0]/148)].append((b,h))
    for c,L in C.items():
        for i,(b,h) in enumerate(sorted(L,key=lambda q:-q[0][3])): o['TBSV'[c]+str(i+1)]=b
    return X,Y,o
FN=r'''(defun rn (v) (rtos v 2 7))
(defun in (p) (and (< xa (car p) xb) (< ya (cadr p) yb)))
(defun pv (d / c v) (setq c (car d) v (cdr d)) (cond ((or (= c -1) (= c 330) (= c 360) (= c 100)) "") ((and (listp v) (numberp (car v))) (strcat (itoa c) "=" (if (in v) (strcat "@" (rn (- (car v) X0)) "," (rn (- (cadr v) Y0))) (strcat (rn (car v)) "," (rn (cadr v)))) ";")) ((= (type v) 'REAL) (strcat (itoa c) "=" (rn v) ";")) ((= (type v) 'INT) (strcat (itoa c) "=" (itoa v) ";")) ((= (type v) 'STR) (strcat (itoa c) "=" v ";")) (T "")))
(defun ck (e / r) (foreach d (entget e) (if (and (not r) (member (car d) '(10 11)) (listp (cdr d)) (in (cdr d))) (setq r T))) r)
(setq ss (ssget "_X" '((410 . "Model"))))
(defun vol (g wa wb wc wd / i e fh) (setq xa wa xb wc ya wb yb wd i 0 fh (open (strcat FD g ".txt") "w")) (repeat (sslength ss) (setq e (ssname ss i) i (1+ i)) (if (ck e) (progn (foreach d (entget e) (princ (pv d) fh)) (princ "\n" fh)))) (close fh))'''
def dump(k,G,dwg=None,suf='org'):
    X,Y,M=caja(k,suf); L=['(setvar "CMDECHO" 0)',f'(setq X0 {X!r} Y0 {Y!r} FD "{S}/org/{k}/e_")'.replace('\\','/'),FN]
    for g in G:
        if g in M: b=M[g]; L.append(f'(vol "{g}" {X+b[0]} {Y+b[1]} {X+b[2]} {Y+b[3]})')
    L+=['(princ "\\nFINBOX")','_.QUIT _Y','']; open(rf'{S}\org\{k}\dbox.scr','w').write('\n'.join(L))
def rd(k,g):
    E=[]
    for l in open(rf'{S}\org\{k}\e_{g}.txt',encoding='cp1252',errors='replace'):
        a=[q.split('=',1) for q in l.rstrip('\n').split(';') if '=' in q and q.split('=',1)[0].lstrip('-').isdigit()]
        if a: E.append([(int(c),v) for c,v in a])
    return E
gv=lambda e,c,d=None: next((v for q,v in e if q==c),d)
pt=lambda v: tuple(map(float,v.lstrip('@').split(',')))
if __name__=='__main__':
    ks=sys.argv[1:]
    for k in ks: print(k,{a:[round(v,1) for v in b] for a,b in caja(k)[2].items() if a in('T1','B1','B2','B3','B4')}); dump(k,['T1','B1','B2','B4'])
    acr.go('dbox','FINBOX',ks,5,lambda k:rf'{S}\org\{k}\{k}_org.dwg' if os.path.exists(rf'{S}\org\{k}\{k}_org.dwg') else rf'{S}\org\{k}\{k}.dwg')

