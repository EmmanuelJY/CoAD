"""verf.py [-e] [-o] Pxx..: compara Pxx.dwg (original) con Pxx_fmt.dwg por handle. -e extrae fmt, -o extrae tambien el original"""
from cj import *
import f0,acr,threading,ver
from fmt import BAN,CAP
def extrae(ks,o):
    t=[threading.Thread(target=f0.ext,args=(ks,lambda k:rf'{S}\org\{k}\{k}_fmt.dwg','extm','FINEXM'))]
    if o: t.append(threading.Thread(target=f0.ext,args=(ks,lambda k:rf'{S}\org\{k}\{k}.dwg','exto','FINEXO')))
    [q.start() for q in t]; [q.join() for q in t]
    for k in ks:
        a=open(rf'{S}\org\{k}\inv.scr',encoding='cp1252').read().replace('inv.txt','invm.txt'); open(rf'{S}\org\{k}\invm.scr','w',encoding='cp1252').write(a.rstrip().replace('_.QUIT _Y','(princ "\\nFINIM")\n_.QUIT _Y')+'\n')
    acr.go('invm','FINIM',ks,6,lambda k:rf'{S}\org\{k}\{k}_fmt.dwg')
def v(k):
    A=Dwg(k,'exto.txt'); B=Dwg(k,'extm.txt'); a={m[0]:m for m in A.M}; b={m[0]:m for m in B.M}; J=json.load(open(rf'{S}\org\{k}\fmt.json')); X,Y=J['X'],J['Y']
    p=rf'{S}\org\{k}\plan.json'; qu=set(json.load(open(p)).get('quita',[])) if os.path.exists(p) else set(); bor=set(J['bor']); P=J['P']
    esp={q['h'] for q in P}|{q['t'] for q in P}|{h for q in P for h,_,_ in q['inn']}|{h for q in P for h in q['div']}
    perd=[h for h in a if h not in b and h not in bor|qu]; nue=[h for h in b if h not in a]; def_=[]; tx=[]; mvd=collections.Counter()
    t=lambda q:'' if q[1]=='INSERT' and q[4].startswith('*U') else '%.3f'%float(q[4].split('~')[0]) if 'DIMENSION' in q[1] and re.match(r'^-?[\d.]+~',q[4]) else q[4].split('~')[0]
    for h,e in a.items():
        f=b.get(h)
        if not f or h in esp: continue
        if (e[1],e[2],t(e),e[5])!=(f[1],f[2],t(f),f[5]): tx.append((h,e[1],e[2],f[2],t(e)[:20],t(f)[:20]))
        r,s=A.bb(e[1],e[3],e[4]),B.bb(f[1],f[3],f[4])
        if (r is None)!=(s is None) or r and max(abs((s[2]-s[0])-(r[2]-r[0])),abs((s[3]-s[1])-(r[3]-r[1])))>.02: def_.append((h,e[1],e[2],r and [round(z,2) for z in r],s and [round(z,2) for z in s]))
        elif r: mvd[(round(s[0]-r[0],1),round(s[1]-r[1],1))]+=1
    E1,V1,Y1=ver.L(rf'{S}\org\{k}\inv.txt'); E2,V2,Y2=ver.L(rf'{S}\org\{k}\invm.txt')
    cot=[(h,e[-1],E2[h][-1]) for h,e in E1.items() if e[0]=='DIMENSION' and h in E2 and e[-1]!=E2[h][-1]]; vp=[h for h in V1 if V1[h]!=V2.get(h)]; ly=[n for n in Y1 if Y1[n]!=Y2.get(n)]
    cab=set(); fu=[]; en=[]; n=0
    nob={m[0] for m in B.no}
    for h,ty,la,bb,tt,at in B.E:
        r=[bb[i]-(X,Y)[i%2] for i in range(4)]
        if la in('_LAYSINC','_SUSTENTOS','00-RECUADROS') or h in esp or limp(tt) in CAP or r[2]<0 or r[0]>600 or r[3]<-911 or r[1]>0: continue
        if h not in a and la=='00-MTR' and ty in('TEXT','LINE') and any(q['x0']<=r[0]<=q['x0']+148 and (q['c']=='T2' and q['y1']<=r[3]<=q['y0'] or q['y0']-BAN-.1<=r[1]<=q['y0']) for q in P): cab.add(h); continue
        c=cen(r)
        q=next((q for q in P if q['x0']<=c[0]<=q['x0']+148 and q['y1']<=c[1]<=q['y0']),None); n+=1
        if ty in('XLINE','RAY'): continue
        if not q: fu.append((h,ty,la,[round(z) for z in r],tt[:14])); continue
        if r[3]>q['y0']-BAN+.05: en.append((h,ty,q['c'],round(r[3]-q['y0']+BAN,1)))
        if r[0]<q['x0']-.1 or r[2]>q['x0']+148.1 or r[1]<q['y1']-.1: fu.append((h,ty,q['c'],[round(z,1) for z in r]))
    print(f"{k} {len(a)}->{len(b)} perdidos {len(perd)} rotulos quitados {len([h for h in bor if h not in b])}/{len(bor)} nuevos {len(nue)} (encabezados {len(cab)}) texto/capa {len(tx)} deformados {len(def_)} cotas {len(cot)}/{sum(e[0]=='DIMENSION' for e in E1.values())} ventanas {len(vp)}/{len(V1)} capas {len(ly)} en zona {n} sobre encabezado {len(en)} fuera {len(fu)}")
    for n_,l in(('perd',perd),('tx',tx),('def',def_),('cot',cot),('vp',[(V1[h],V2.get(h)) for h in vp]),('ly',[(z,Y1[z],Y2.get(z)) for z in ly]),('en',en),('fu',fu)):
        if l: print('    ',n_,l[:5])
if __name__=='__main__':
    ks=[x for x in sys.argv[1:] if x[0]!='-'] or KS
    if '-e' in sys.argv: extrae(ks,'-o' in sys.argv)
    for k in ks: v(k)
