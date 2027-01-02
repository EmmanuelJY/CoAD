"""verb.py [-e] Pxx..: compara Pxx_fmt.dwg (antes) con Pxx_blk.dwg (bloques) por handle; -e extrae Pxx_blk"""
from pk import *
from blk import ALL,HD as HDB
import f0,acr,threading,ver,tbx
def extrae(ks):
    for k in ks:
        a=open(rf'{S}\org\{k}\inv.scr',encoding='cp1252').read().replace('inv.txt','invb.txt'); open(rf'{S}\org\{k}\invb.scr','w',encoding='cp1252').write(a.rstrip().replace('_.QUIT _Y','(princ "\\nFINIB")\n_.QUIT _Y')+'\n')
    for k in ks:
        t=open(rf'{S}\org\{k}\extm.scr',encoding='cp1252').read().replace('/extm.txt','/extb.txt'); i=t.index('((= ty "INSERT")'); j=t.index('(T (setq x0 1e30',i); t=t[:i]+t[i:j].replace('(r5 ','(r9 ').replace('(strcat','(strcat\n',1)+t[j:]; t=t.replace('(defun r5 (x)','(defun r9 (x) (if (numberp x) (rtos x 2 14) "0"))\n(defun r5 (x)'); assert 'extb.txt' in t; open(rf'{S}\org\{k}\extb.scr','w',encoding='cp1252').write(t)
    d=lambda k:rf'{S}\org\{k}\{k}_blk.dwg'
    t=[threading.Thread(target=acr.go,args=('extb','FINEXM',ks,4,d)),threading.Thread(target=acr.go,args=('invb','FINIB',ks,4,d))]; [q.start() for q in t]; [q.join() for q in t]
    tbx.corre(ks,'_blk','extb','tbb')
def v(k):
    A=Dwg(k,'extm.txt'); B=Dwg(k,'extb.txt'); a={m[0]:m for m in A.M}; b={m[0]:m for m in B.M}; J=json.load(open(rf'{S}\org\{k}\blk.json')); X,Y=J['X'],J['Y']; qu=set(J['bo'])|set(J['qu'])
    perd=[h for h in a if h not in b and h not in qu]; sob=[h for h in qu if h in b]; nue=collections.Counter((b[h][1],b[h][2]) for h in b if h not in a); tx=[]; de=[]
    t=lambda q:'' if q[1]=='INSERT' and q[4].startswith('*U') else '%.3f'%float(q[4].split('~')[0]) if 'DIMENSION' in q[1] and re.match(r'^-?[\d.]+~',q[4]) else q[4].split('~')[0]
    for h,e in a.items():
        f=b.get(h)
        if not f: continue
        if (e[1],e[2],t(e),e[5])!=(f[1],f[2],t(f),f[5]): tx.append((h,e[1],e[2],t(e)[:20],t(f)[:20]))
        r,s=A.bb(e[1],e[3],e[4]),B.bb(f[1],f[3],f[4])
        if (r is None)!=(s is None) or r and max(abs((s[2]-s[0])-(r[2]-r[0])),abs((s[3]-s[1])-(r[3]-r[1])))>.02: de.append((h,e[1],e[2],r and [round(z,2) for z in r],s and [round(z,2) for z in s]))
    E1,V1,Y1=ver.L(rf'{S}\org\{k}\invm.txt'); E2,V2,Y2=ver.L(rf'{S}\org\{k}\invb.txt')
    cot=[(h,e[-1],E2[h][-1]) for h,e in E1.items() if e[0]=='DIMENSION' and h in E2 and e[-1]!=E2[h][-1]]; vp=[h for h in V1 if V1[h]!=V2.get(h)]; ly=[n for n in Y1 if Y1[n]!=Y2.get(n)]
    TB=json.load(open(rf'{S}\org\{k}\tbb.json')); fu=[]; en=[]; n=0; vi=[]
    p=rf'{S}\org\{k}\nbm.json'; nb=set(json.load(open(p))) if os.path.exists(p) else set()
    for h,ty,la,bb,tt,at in B.E:
        bb=TB.get(h,bb); r=[bb[i]-(X,Y)[i%2] for i in range(4)]; c=cen(r)
        if la in('_LAYSINC','_SUSTENTOS') or tt.startswith('MTR-REC') or limp(tt) in CAP or ty in('XLINE','RAY') or r[2]<0 or r[0]>1184 or r[3]<-911 or r[1]>0 or r[2]-r[0]>300 or h in nb: continue
        q=next((q for q in J['P'] if q['x']<=c[0]<=q['x']+ALL[q['s']][0] and q['y']-ALL[q['s']][1]<=c[1]<=q['y']),None); n+=1
        if not q: fu.append((h,ty,la,[round(z,1) for z in r],tt[:14])); continue
        w,hh=ALL[q['s']]
        if r[3]>q['y']-HDB[q['s']]+.02: en.append((h,ty,q['c'],round(r[3]-q['y']+HDB[q['s']],2)))
        if r[0]<q['x']-.02 or r[2]>q['x']+w+.02 or r[1]<q['y']-hh-.02: fu.append((h,ty,q['c'],[round(z,1) for z in r],(q['x'],q['y'])))
    # vistas que se pisan: cajas de vistas nuevas
    print(f"{k} {len(a)}->{len(b)} perdidos {len(perd)} sin quitar {len(sob)} nuevos {dict(nue)} texto/capa {len(tx)} deformados {len(de)} cotas {len(cot)}/{sum(e[0]=='DIMENSION' for e in E1.values())} ventanas {len(vp)}/{len(V1)} capas {len(ly)} en zona {n} sobre encabezado {len(en)} fuera {len(fu)}")
    for n_,l in(('perd',perd),('tx',tx),('def',de),('cot',cot),('vp',vp),('ly',ly),('en',en),('fu',fu)):
        if l: print('    ',n_,l[:4])
if __name__=='__main__':
    ks=[x for x in sys.argv[1:] if x[0]!='-'] or KS
    if '-e' in sys.argv: extrae(ks)
    for k in ks: v(k)
