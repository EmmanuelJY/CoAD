"""pk.py: acomoda las vistas de cada recuadro en el bloque mas pequeño que las contiene (sin girar ni escalar)"""
from med import *
SZ={'A5':(210,148),'A6':(148,105),'A7':(105,74),'A8':(74,52),'A9':(52,37),'A10':(37,26)}
HD={'A5':11.0,'A6':11.0,'A7':9.0,'A8':7.5,'A9':6.0,'A10':5.0}; MG={'A5':2,'A6':1.4,'A7':1.8,'A8':1.5,'A9':1.5,'A10':1.2}; GP={'A5':3,'A6':3,'A7':2.5,'A8':2,'A9':1.5,'A10':1.2}
ORD=['A10','A9','A8','A7','A6','A5']
def dist(a,b): return math.hypot(max(a[0]-b[2],b[0]-a[2],0),max(a[1]-b[3],b[1]-a[3],0))
def hojas(L,g=1.5):
    V=[(ubb(q),q) for q in vistas(L,g)]; ti={h for _,h in TIT}; ch=lambda v:all(e[1] in('TEXT','MTEXT') or e[1]=='INSERT' and e[0] in ti for e in v[1]) and not any(re.search(r'DESPIECE|ENCOFRADO - |TOTAL',e[4]) for e in v[1]) or all(e[1] in('TEXT','MTEXT','LINE','POINT','ARC','CIRCLE','LWPOLYLINE') for e in v[1]) and (len(v[1])<=4 or all(e[1] in('TEXT','MTEXT') for e in v[1])) and not any(re.search(r'DESPIECE|ENCOFRADO - |TOTAL',e[4]) for e in v[1])
    big=[v for v in V if not ch(v)] or V[:1]; o=[[v[0],list(v[1])] for v in big]; S0=[v[0] for v in big]
    for v in V:
        if v in big: continue
        i=min(range(len(o)),key=lambda i:dist(S0[i],v[0])); o[i][0]=uni(o[i][0],v[0]); o[i][1]+=v[1]
    while True:   # une las que se solapan
        for i in range(len(o)):
            j=next((j for j in range(i+1,len(o)) if dist(o[i][0],o[j][0])==0),None)
            if j is not None: o[i]=[uni(o[i][0],o[j][0]),o[i][1]+o[j][1]]; o.pop(j); break
        else: return o
def corta(V,ax):
    I=sorted(range(len(V)),key=lambda i:V[i][0][ax]); r=[]; hi=None
    for i in I:
        if hi is None or V[i][0][ax]>hi+.01: r.append([i]); hi=V[i][0][ax+2]
        else: r[-1].append(i); hi=max(hi,V[i][0][ax+2])
    r=[[V[i] for i in q] for q in r]; return r[::-1] if ax==1 else r
def xy(V,ax,gp):
    """devuelve w,h y lista (vista,x,y_superior) relativas a la esquina superior izquierda"""
    if len(V)==1: b=V[0][0]; return b[2]-b[0],b[3]-b[1],[(V[0],0.0,0.0)]
    C=corta(V,ax)
    if len(C)==1:
        ax=1-ax; C=corta(V,ax)
        if len(C)==1: b=ubb([(0,0,0,v[0]) for v in V]); return b[2]-b[0],b[3]-b[1],[(v,v[0][0]-b[0],v[0][3]-b[3]) for v in V]
    W=H=0; o=[]
    for c in C:
        w,h,l=xy(c,1-ax,gp)
        if ax==0: o+=[(v,x+W+(gp if W else 0),y) for v,x,y in l]; W+=w+(gp if W else 0); H=max(H,h)
        else: o+=[(v,x,y-H-(gp if H else 0)) for v,x,y in l]; H+=h+(gp if H else 0); W=max(W,w)
    return W,H,o
def flujo(V,W,gp):
    F=[v for c in corta(V,1) for v in sorted(c,key=lambda v:v[0][0])]; x=y=h=0.0; o=[]; mw=0
    for v in F:
        w,q=v[0][2]-v[0][0],v[0][3]-v[0][1]
        if x and x+w>W: y-=h+gp; x=h=0.0
        o.append((v,x,y)); x+=w+gp; h=max(h,q); mw=max(mw,x-gp)
    return mw,h-y,o
def lado(v):
    t=' '.join(limp(e[4])+' '+e[5] for e in v[1] if e[1] in('TEXT','MTEXT','INSERT')).upper(); i,d=len(re.findall(r'ESTRIBO IZQ',t)),len(re.findall(r'ESTRIBO DER',t)); return 'I' if i>d else 'D' if d>i else ''
def secc(V,W,gp):
    """primero las vistas del estribo izquierdo y debajo las del derecho; las sin nombre van con la elevacion mas cercana"""
    A={id(v):lado(v) for v in V}; N=[v for v in V if A[id(v)] and not any('PLANTA' in e[5].upper() for e in v[1])]
    if {A[id(v)] for v in N}!={'I','D'}: return None
    G={'I':[],'D':[]}
    for v in V: G[A[id(v)] or A[id(min(N,key=lambda n:dist(n[0],v[0])))]].append(v)
    a=flujo(G['I'],W,gp); b=flujo(G['D'],W,gp); return max(a[0],b[0]),a[1]+gp+b[1],a[2]+[(v,x,y-a[1]-gp) for v,x,y in b[2]]
def cabe(V,s,fl=True,c=''):
    w,h=SZ[s]; w-=2*MG[s]; h-=HD[s]+2*MG[s]-.4; T=[xy(V,1,GP[s]),xy(V,0,GP[s])]
    if fl and c in('B2','B4') and secc(V,w,GP[s]): T.append(secc(V,w,GP[s]))
    elif fl: T.append(flujo(V,w,GP[s]))
    T=[(('xy1','xy0','fl')[i],t) for i,t in enumerate(T) if t[0]<=w+.01 and t[1]<=h+.01]
    return T[0] if T else None
if __name__=='__main__':
    T=collections.defaultdict(dict)
    for k in KS:
        D,X,Y,F,o=cont(k)
        for c,L in o.items():
            if c=='T2': continue
            V=hojas(L)
            for s in ORD:
                t=cabe(V,s)
                if t: break
            else: s='NO'; t=('',(0,0))
            s2=next((q for q in ORD if cabe(V,q,False)),'NO'); T[c][k]=(s,t[0],s2,len(V))
    for c in sorted(T): print(c,'  '.join(f"{k[1:]}:{a}{'' if a==b else '('+b+')'}/{n}" for k,(a,m,b,n) in T[c].items()))
