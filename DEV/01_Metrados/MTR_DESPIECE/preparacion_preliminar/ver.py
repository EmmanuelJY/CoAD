from geo2 import *
import acr
def inv(ks):
    for k in ks:
        t=open(rf'{S}\org\{k}\ext.scr',encoding='cp1252').read().replace(f'org/{k}/ext.txt',f'org/{k}/ext2.txt').replace('_.QUIT _Y','(princ "\\nFINEX")\n_.QUIT _Y')
        open(rf'{S}\org\{k}\ext2.scr','w',encoding='cp1252').write(t.rstrip()+'\n')
        t=open(rf'{S}\org\{k}\inv.scr',encoding='cp1252').read(); a=t.replace('inv.txt','inv2.txt'); assert a!=t
        open(rf'{S}\org\{k}\inv2.scr','w',encoding='cp1252').write(a.rstrip().replace('_.QUIT _Y','(princ "\\nFININ")\n_.QUIT _Y')+'\n')
    import threading
    ts=[threading.Thread(target=acr.go,args=(a,b,ks,4,lambda k:rf'{S}\org\{k}\{k}_org.dwg')) for a,b in(('ext2','FINEX'),('inv2','FININ'))]
    [t.start() for t in ts]; [t.join() for t in ts]
def L(p):
    E={};V={};Y={}
    for l in open(p,encoding='cp1252',errors='replace'):
        a=l.rstrip('\n').split('|')
        if a[0]=='E': E[a[1]]=a[2:]
        elif a[0]=='V': V[a[1]]=a[2:]
        elif a[0]=='L': Y[a[1]]=a[2:]
    return E,V,Y
def ver(k):
    p=json.load(open(rf'{S}\org\{k}\plan.json')); X,Y=p['X'],p['Y']
    A=Dwg(k); B=Dwg(k,'ext2.txt'); a={m[0]:m for m in A.M}; b={m[0]:m for m in B.M}
    D={h:(dx,dy) for L_,dx,dy in p['mv'] for h in L_}; esp={m[1] for m in p['marc']+p['tit'] if m[1]}|{r[0] for r in p['sob']}
    perd=[h for h in a if h not in b and h not in set(p.get('quita',[]))]; nue=[h for h in b if h not in a]
    bA={e[0]:e for e in A.E}; bB={e[0]:e for e in B.E}; mal=[]; tx=[]
    fA=A.fix
    for h,e in a.items():
        if h in esp or h not in b: continue
        f=b[h]
        t=lambda q:'' if q[1]=='INSERT' and q[4].startswith('*U') else '%.3f'%float(q[4].split('~')[0]) if 'DIMENSION' in q[1] and re.match(r'^-?[\d.]+~',q[4]) else q[4].split('~')[0]
        if (e[1],e[2],t(e),e[5])!=(f[1],f[2],t(f),f[5]): tx.append(h)
        dx,dy=D.get(h,(0,0)); 
        A.fix={}; r1,r2=A.bb(e[1],e[3],e[4]),B.bb(f[1],f[3],f[4])
        if (r1 is None)!=(r2 is None) or r1 and any(abs(r2[i]-r1[i]-(dx,dy)[i%2])>.02 for i in range(4)): mal.append((h,e[1],r1 and [round(r2[i]-r1[i]-(dx,dy)[i%2],2) for i in range(4)] if r2 else None))
    E1,V1,Y1=L(rf'{S}\org\{k}\inv.txt'); E2,V2,Y2=L(rf'{S}\org\{k}\inv2.txt')
    if k in('P03','P07','P09','P10','P11'): pass
    cot=[(h,e[-1],E2[h][-1]) for h,e in E1.items() if e[0]=='DIMENSION' and h in E2 and e[-1]!=E2[h][-1]]
    vp=[h for h in V1 if V1[h]!=V2.get(h)]; ly=[n for n in Y1 if Y1[n]!=Y2.get(n)]
    M=[(g,(X+x0,Y+min(y0,y1),X+x1,Y+max(y0,y1))) for g,h,x0,y0,x1,y1 in p['marc']]; f=[]
    PF={h:tuple(v[i]+D.get(h,(0,0))[i%2] for i in range(4)) for h,v in fA.items()}
    n=0
    for h,ty,la,bb,t,at in B.E:
        if h in PF: bb=PF[h]
        if la in('00-RECUADROS','_SUSTENTOS','_LAYSINC') or t.strip() in('TRABAJOS PRELIMINARES','SUBESTRUCTURA','SUPERESTRUCTURA','VARIOS'): continue
        c=cen(bb)
        if X-1<=c[0]<=X+1184 and Y-911<=c[1]<=Y+3:
            n+=1; q=[g for g,m in M if m[0]-.3<=bb[0] and bb[2]<=m[2]+.3 and m[1]-.3<=bb[1] and bb[3]<=m[3]+.3]
            if not q: f.append((h,ty,la,[round(bb[i]-(X,Y)[i%2]) for i in range(4)],t[:15]))
    print(f'{k} obj {len(a)}->{len(b)} perdidos {len(perd)} nuevos {len(nue)} (plan {sum(len(q[0]) for q in p["cp"])}) texto/capa {len(tx)} mal movidos {len(mal)} cotas distintas {len(cot)}/{sum(e[0]=="DIMENSION" for e in E1.values())} ventanas {len(vp)}/{len(V1)} capas {len(ly)} en zona {n} fuera de recuadro {len(f)}')
    if perd: print('   perd',perd[:5])
    if tx: print('   tx',tx[:5])
    if mal: print('   mal',mal[:6])
    if cot: print('   cot',cot[:5])
    if vp: print('   vp',[(V1[h],V2.get(h)) for h in vp[:2]])
    if ly: print('   ly',[(n,Y1[n],Y2.get(n)) for n in ly[:3]])
    if f: print('   fuera',f[:3]); json.dump([q[0] for q in f],open(rf'{S}\org\{k}\fu.json','w'))
    elif os.path.exists(rf'{S}\org\{k}\fu.json'): os.remove(rf'{S}\org\{k}\fu.json')
if __name__=='__main__':
    ks=[a for a in sys.argv[1:] if a!='-v'] or KS
    if '-v' not in sys.argv: inv(ks)
    for k in ks: ver(k)
