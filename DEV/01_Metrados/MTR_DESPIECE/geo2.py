"""geo2.py: cajas reales de objetos y agrupacion en vistas"""
import os,math,re,json,sys,collections
S=os.path.dirname(os.path.abspath(__file__)); sys.stdout.reconfigure(encoding='utf-8')
KS=['P%02d'%i for i in range(1,13)]
def uni(a,b): return b if a is None else a if b is None else (min(a[0],b[0]),min(a[1],b[1]),max(a[2],b[2]),max(a[3],b[3]))
def arcbb(v,full=False):
    x,y,r,a,b=v
    if full: return (x-r,y-r,x+r,y+r)
    if b<a-1e-6: b+=2*math.pi
    A=[a,b]+[i*math.pi/2 for i in range(0,9) if a<i*math.pi/2<b]
    P=[(x+r*math.cos(t),y+r*math.sin(t)) for t in A]
    return (min(p[0] for p in P),min(p[1] for p in P),max(p[0] for p in P),max(p[1] for p in P))
class Dwg:
    def __init__(s,k,f='ext.txt'):
        s.k=k; s.B={}; s.M=[]; s.c={}; cur=None
        for l in open(rf'{S}\org\{k}\{f}',encoding='cp1252',errors='replace'):
            a=l.rstrip('\n').split('|')
            if a[0]=='D': cur='|'.join(a[1:-2]).upper(); s.B[cur]=[tuple(map(float,a[-2].split(','))),[]]
            elif a[0]=='B' and len(a)>3: s.B[cur][1].append((a[1],a[2],a[3]))
            elif a[0]=='M' and len(a)>7: s.M.append(a[1:])
        s.E=[]; s.no=[]; fx=rf'{S}\org\{k}\fix.json'; s.fix=json.load(open(fx)) if f=='ext.txt' and os.path.exists(fx) else {}
        for h,ty,la,raw,tx,at,ht in s.M:
            bb=s.bb(ty,raw,tx)
            if bb is None:
                if h in s.fix: bb=tuple(s.fix[h])
                else: s.no.append((h,ty,la,raw)); continue
            if ty in('TEXT','MTEXT'):
                t=re.sub(r'\\[A-Za-z][^;\\{}]*;|[{}]','',tx); H=float(ht or 0); w=H*.8*max(map(len,t.split('\\P'))); n=len(t.split('\\P'))
                bb=(bb[0],bb[1]-(H*1.6*n if ty=='MTEXT' else 0),bb[2]+min(w,40),bb[3]+(H if ty=='TEXT' else 0))
            if h in s.fix:
                z=s.fix[h]; q=(max(bb[0],z[0]),max(bb[1],z[1]),min(bb[2],z[2]),min(bb[3],z[3])); bb=q if ty!='INSERT' and q[0]<=q[2] and q[1]<=q[3] else tuple(z)
            s.E.append((h,ty,la,bb,tx,at))
    def blk(s,n):
        n=n.upper()
        if n not in s.c:
            s.c[n]=None; b=None
            for ty,raw,nm in s.B.get(n,((0,0),[]))[1]: b=uni(b,s.bb(ty,raw,nm))
            s.c[n]=b
        return s.c[n]
    def bb(s,ty,raw,tx):
        try: v=[float(q) for q in raw.split(',')]
        except ValueError: return None
        if ty in('ARC','CIRCLE'):
            if v[0]<-1e5: v[0]=-v[0]; v[3],v[4]=math.pi-v[4],math.pi-v[3]
            return arcbb(v,ty=='CIRCLE')
        if ty=='INSERT':
            x,y,sx,sy,r,nz=v[:6]; b=s.blk(tx)
            if b is None: p=[(0,0)]; o=(0,0)
            else: p=[(b[i],b[j]) for i in(0,2) for j in(1,3)]; o=s.B[tx.upper()][0]
            Q=[]
            for px,py in p:
                X=(px-o[0])*sx; Y=(py-o[1])*sy
                for ci in {0,max(0,v[6]-1)}:
                    for ri in {0,max(0,v[7]-1)}:
                        U=X+ci*v[8]; W=Y+ri*v[9]; q=(x+U*math.cos(r)-W*math.sin(r),y+U*math.sin(r)+W*math.cos(r)); Q.append((-q[0],q[1]) if nz<0 else q)
            return (min(q[0] for q in Q),min(q[1] for q in Q),max(q[0] for q in Q),max(q[1] for q in Q))
        if ty=='DIMENSION' and '~' in tx:
            b=s.blk(tx.split('~',1)[1])
            if b and b[0]>1e5: return b
        return tuple(v) if len(v)==4 else None
def org(D):
    l=[e for e in D.E if e[2]=='_LAYSINC' and e[1]=='LWPOLYLINE'][0][3]; return l[2],l[3]
def cen(b): return ((b[0]+b[2])/2,(b[1]+b[3])/2)
def groups(E,g):
    p=list(range(len(E)))
    def f(i):
        while p[i]!=i: p[i]=p[p[i]]; i=p[i]
        return i
    o=sorted(range(len(E)),key=lambda i:E[i][3][0]); act=[]
    for i in o:
        b=E[i][3]; act=[j for j in act if E[j][3][2]+g>=b[0]]
        for j in act:
            c=E[j][3]
            if c[1]-g<=b[3] and b[1]-g<=c[3]: p[f(i)]=f(j)
        act.append(i)
    G=collections.defaultdict(list)
    for i in range(len(E)): G[f(i)].append(E[i])
    return list(G.values())
def ubb(L):
    b=None
    for e in L: b=uni(b,e[3])
    return b

