"""blq.py: inserciones de la planta del puente y vertices de su bloque (en coordenadas relativas a C0)"""
from plt import *
def dmp2(k):
    H=[gv(e,5) for e in rd(k,'PL') if gv(e,0)=='INSERT' and gv(e,8) in('0','A-ACOTADOS')]+(['F2DA'] if k=='P12' else []); cx,cy,r=C0[k]
    L=['(setvar "CMDECHO" 0)',f'(setq X0 {cx} Y0 {cy} xa -1e9 xb 1e9 ya -1e9 yb 1e9 fh (open "{S}/org/{k}/blq.txt" "w"))'.replace('\\','/'),FN.split('(setq ss')[0],
      '(defun pp (d) (if (and (listp (cdr d)) (numberp (cadr d))) (strcat (itoa (car d)) "=" (rn (cadr d)) "," (rn (caddr d)) ";") (pv d)))',
      '(foreach h (list '+' '.join(f'"{h}"' for h in H)+') (setq e (handent h)) (princ (strcat "I;" h ";") fh) (foreach d (entget e) (princ (pp d) fh)) (princ "\\n" fh) (setq b (cdr (assoc -2 (tblsearch "BLOCK" (cdr (assoc 2 (entget e))))))) (while b (princ (strcat "E;" h ";") fh) (foreach d (entget b) (princ (pp d) fh)) (princ "\\n" fh) (setq b (entnext b))))','(close fh)','(princ "\\nFINBLQ")','_.QUIT _Y','']
    open(rf'{S}\org\{k}\blq.scr','w').write('\n'.join(L))
def carga(k):
    I=collections.OrderedDict()
    for l in open(rf'{S}\org\{k}\blq.txt',encoding='cp1252',errors='replace'):
        a=l.rstrip('\n').split(';'); e=[(int(q.split('=',1)[0]),q.split('=',1)[1]) for q in a[2:] if '=' in q and q.split('=',1)[0].isdigit()]
        if a[0]=='I': I[a[1]]=(e,[])
        else: I[a[1]][1].append(e)
    return I
def verts(k,h,I):
    e,E=I[h]; x,y=pt(gv(e,10)); cx,cy,_=C0[k]; sx,sy,a=float(gv(e,41,1)),float(gv(e,42,1)),float(gv(e,50,0)); R=[]
    for q in E:
        if gv(q,0) not in('LINE','LWPOLYLINE','ARC'): continue
        P=[pt(v) for c,v in q if c in(10,11)]; R.append((gv(q,0),gv(q,8),gv(q,70),[(x-cx+sx*u*math.cos(a)-sy*v*math.sin(a),y-cy+sx*u*math.sin(a)+sy*v*math.cos(a)) for u,v in P],q))
    return R
import math
if __name__=='__main__':
    if sys.argv[1]=='d':
        for k in C0: dmp2(k)
        acr.go('blq','FINBLQ',list(C0),3)
    for k in C0:
        I=carga(k); print('=====',k)
        for h in I:
            e,E=I[h]; print('#',h,gv(e,2),gv(e,8),gv(e,10),'esc',gv(e,41),'rot',gv(e,50),len(E),collections.Counter((gv(q,8),gv(q,0)) for q in E).most_common(14))
            for t,l,f,P,q in verts(k,h,I):
                if len(P)<=12: print('   ',t,l,f,'c',gv(q,62),[(round(a,2),round(b,2)) for a,b in P],[v for c,v in q if c==42 and abs(float(v))>1e-6][:3])
