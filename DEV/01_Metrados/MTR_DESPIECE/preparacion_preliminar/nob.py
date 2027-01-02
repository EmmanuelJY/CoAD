"""nob.py: caja de los objetos sin caja (normal invertida, OLE, cotas) -> fixf.json"""
from geo2 import *
import acr
def corre(ks,suf='_f0',inv='extf',out='fixf'):
    ks2=[]
    for k in ks:
        D=Dwg(k,inv+'.txt'); L=[n[0] for n in D.no if not n[1].startswith('AECC')]; json.dump({},open(rf'{S}\org\{k}\{out}.json','w'))
        if not L: continue
        ks2.append(k); f=rf'{S}\org\{k}\{out}n.txt'.replace('\\','/')
        a=['(setvar "CMDECHO" 0)',f'(setq f (open "{f}" "w"))','(defun q (h / e d ty) (setq e (handent h) d (entget e) ty (cdr (assoc 0 d))) (princ (strcat h "|" ty "|") f) (foreach p d (if (and (member (car p) (quote (10 11 12 13 14))) (listp (cdr p))) (progn (setq r (if (member ty (quote ("LWPOLYLINE" "SOLID"))) (trans (list (cadr p) (caddr p) 0.0) e 0) (cdr p))) (princ (strcat (rtos (car r) 2 5) "," (rtos (cadr r) 2 5) ";") f)))) (princ "\\n" f))']
        a+=["(foreach h '("+' '.join(f'"{h}"' for h in L[i:i+20])+') (q h))' for i in range(0,len(L),20)]+['(close f)','(princ "\\nFINNOB")','_.QUIT _Y','']; open(rf'{S}\org\{k}\{out}n.scr','w').write('\n'.join(a))
    acr.go(out+'n','FINNOB',ks2,4,lambda k:rf'{S}\org\{k}\{k}{suf}.dwg')
    for k in ks2:
        o={}; X,Y=org(Dwg(k,inv+'.txt'))
        for l in open(rf'{S}\org\{k}\{out}n.txt'):
            h,ty,r=l.rstrip().split('|'); P=[tuple(map(float,q.split(','))) for q in r.split(';') if q]; P=[p for p in P if p[0]>1e5]
            if P: o[h]=(min(p[0] for p in P),min(p[1] for p in P),max(p[0] for p in P),max(p[1] for p in P))
            else: print('  sin puntos',k,h,ty,r[:80])
        json.dump(o,open(rf'{S}\org\{k}\{out}.json','w')); z=[(h,[round(b[i]-(X,Y)[i%2],1) for i in range(4)]) for h,b in o.items()]; print(k,len(o),'en zona',sum(-5<b[0]<1184 and -911<b[1]<8 for h,b in z),z[:2])
if __name__=='__main__': corre(sys.argv[1:] or KS)
