"""exa.py suf inv Pxx..: repite el inventario con insercion, escala y giro de los bloques con 14 decimales.
Hace falta porque hay bloques cuyo contenido esta a millones de unidades de su punto base: con 5 decimales la caja sale corrida varias unidades."""
from geo2 import *
import acr
def corre(ks,suf,inv):
    for k in ks:
        t=open(rf'{S}\org\{k}\{inv}.scr',encoding='cp1252').read(); i=t.index('((= ty "INSERT")'); j=t.index('(T (setq x0 1e30',i); s=t[i:j]; assert s.count('(r5 ')==10,s.count('(r5 ')
        s=s.replace('(r5 ','(r9 ').replace('(strcat','(strcat\n',1); u=t[:i]+s+t[j:]; a='(defun r5 (x)'; assert u.count(a)==1; u=u.replace(a,'(defun r9 (x) (if (numberp x) (rtos x 2 14) "0"))\n'+a).replace(f'{inv}.txt',f'{inv}x.txt'); assert f'{inv}x.txt' in u
        tag=re.findall(r'\\n(FIN\w+)',u)[-1]; open(rf'{S}\org\{k}\{inv}x.scr','w',encoding='cp1252').write(u)
        f=rf'{S}\org\{k}\{inv}x.txt'
        if os.path.exists(f): os.remove(f)
    acr.go(inv+'x',tag,ks,6,lambda k:rf'{S}\org\{k}\{k}{suf}.dwg')
    for k in ks:
        p=rf'{S}\org\{k}\{inv}'; n=[sum(1 for l in open(q+'.txt',encoding='cp1252',errors='replace') if l.startswith('M|')) for q in(p,p+'x')]
        if n[0]!=n[1]: print('DISTINTO',k,n); continue
        A,B=Dwg(k,inv+'.txt'),Dwg(k,inv+'x.txt'); b={e[0]:e[3] for e in B.E}; w=[(e[0],e[4],round(max(abs(e[3][i]-b[e[0]][i]) for i in range(4)),2)) for e in A.E if e[0] in b]; w=[z for z in w if z[2]>.05]
        os.replace(p+'x.txt',p+'.txt'); print(k,n[0],'cajas corregidas',len(w),'max',max([z[2] for z in w] or [0]),collections.Counter(z[1] for z in w).most_common(5))
if __name__=='__main__': corre(sys.argv[3:] or KS,sys.argv[1],sys.argv[2])
