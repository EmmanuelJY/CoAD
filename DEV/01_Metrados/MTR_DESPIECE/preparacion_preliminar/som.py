"""som.py: piezas del estribo por vista (coordenadas relativas al origen de la zona), iguales a las filas 503.C del metrado"""
from rcon import *
def area(P): return abs(sum(P[i][0]*P[(i+1)%len(P)][1]-P[(i+1)%len(P)][0]*P[i][1] for i in range(len(P))))/2
def dd(P):
    Q=[]
    for p in P:
        if not Q or abs(p[0]-Q[-1][0])+abs(p[1]-Q[-1][1])>1e-6: Q.append(p)
    if abs(Q[0][0]-Q[-1][0])+abs(Q[0][1]-Q[-1][1])<1e-6: Q.pop()
    return Q
def rc(a,b,c,d): return [(a,c),(b,c),(b,d),(a,d)]
class V(list):
    def a(s,v,n,c,P,ang=0): s.append((v,n,c,ang,dd(P)))
def frontal(o,v,L,R,z0,zs,seat,top,zap):
    (xl,xli,tl),(xr,xri,tr)=L,R; z1,z2,zb=zap
    o.a(v,'zapata',5,rc(z1,z2,zb,z0)); o.a(v,'pantalla',6,rc(xl,xr,z0,zs))
    o.a(v,'estribo',40,[(xl,zs),(xr,zs),(xr,tr),(xri,tr)]+seat[::-1]+[(xli,tl),(xl,tl)])
    o.a(v,'parapeto',4,seat+top[::-1])
def seccion(o,v,b,p,c,seat,top,zs,zn,bn,cn,cf,z0,zap,cont=None):
    z1,z2,zb=zap; o.a(v,'zapata',5,rc(z1,z2,zb,z0))
    o.a(v,'pantalla',6,[(b if zn!=zs else bn,zs),(c,zs),(cn,zn),(cf,z0),(bn,z0),(bn,zn)])
    o.a(v,'estribo',40,rc(b,c,zs,seat)); o.a(v,'parapeto',4,rc(b,p,seat,top))
    if cont: o.a(v,'contrafuerte',30,cont)
def lateral(o,v,h,top,c,cn,cf,b,bn,zs,zn,z0,zap):
    z1,z2,zb=zap; o.a(v,'zapata',5,rc(z1,z2,zb,z0))
    o.a(v,'pantalla',6,[(b if zn!=zs else bn,zs),(c,zs),(cn,zn),(cf,z0),(bn,z0),(bn,zn)],90)
    o.a(v,'estribo',40,rc(b,c,zs,top),90)
    o.a(v,'alero',3,[(h,top),(b,top),(b,zs),(bn,zn),(bn,z0),(h,z0)])
def alsec(o,v,x0,x1,x2,top,z0,zap):
    z1,z2,zb=zap; o.a(v,'zapata',5,rc(z1,z2,zb,z0)); o.a(v,'alero_sec',3,[(x0,z0),(x0,top),(x1,top),(x2,z0)])
def planta(o,v,h,pb,pf,cf,ps,toe,zl,zr,ol,il,ir,or_,m=0,con=()):
    """zl..or_: x en el talon (y=h); m: dx/dy"""
    X=lambda x,y:(x+m*(y-h),y); f=ps or cf
    o.a(v,'zapata',5,[X(zl,h),X(ol,h),X(ol,f),X(or_,f),X(or_,h),X(zr,h),X(zr,toe),X(zl,toe)])
    N=[]
    for a,b,t in con: N+=[(a,pb),(a,t),(b,t),(b,pb)]
    o.a(v,'zapata',5,[X(ir,h),X(il,h),X(il,pb)]+N+[X(ir,pb)])
    for a,b,t in con: o.a(v,'contrafuerte',30,rc(a,b,pb,t))
    o.a(v,'alero',3,[X(ol,h),X(il,h),X(il,pb),X(ol,pb)]); o.a(v,'alero',3,[X(ir,h),X(or_,h),X(or_,pb),X(ir,pb)])
    o.a(v,'parapeto',4,[X(il,pb),X(ir,pb),X(ir,pf),X(il,pf)])
    o.a(v,'estribo',40,[X(ol,pb),X(il,pb),X(il,pf),X(ir,pf),X(ir,pb),X(or_,pb),X(or_,cf),X(ol,cf)])
    if ps: o.a(v,'pantalla',6,[X(ol,cf),X(or_,cf),X(or_,ps),X(ol,ps)])
def S_(t): return [tuple(map(float,q.split(','))) for q in t.split()]
from dat import DAT
def spec(k):
    o=V()
    D=DAT[k]
    for e in('EI','ED'):
        d=D[e]; bx=d.get('caja',1); X=(lambda x:x+148) if bx else (lambda x:x); Y=(lambda y:y-230) if bx else (lambda y:y)
        PT=lambda s:[(X(a),Y(b)) for a,b in S_(s)]; Z=lambda z:(X(z[0]),X(z[1]),Y(z[2]))
        f=d['F']; frontal(o,e+'-F',(X(f[0]),X(f[1]),Y(f[2])),(X(f[3]),X(f[4]),Y(f[5])),Y(f[6]),Y(f[7]),PT(d['seat']),PT(d['top']),Z(d['Fz']))
        s=d['S']; seccion(o,e+'-S',X(s[0]),X(s[1]),X(s[2]),Y(s[3]),Y(s[4]),Y(s[5]),Y(s[6]),X(s[7]),X(s[8]),X(s[9]),Y(s[10]),Z(d['Sz']),PT(d['cont']) if 'cont' in d else None)
        for i,l in enumerate(d['L'],1):   # laterales y secciones de alero siempre en coordenadas de zona
            lateral(o,f'{e}-L{i}',*l[:10],tuple(l[10:13]))
        for i,a in enumerate(d['A'],1): alsec(o,f'{e}-A{i}',*a[:5],tuple(a[5:8]))
        p=d['P']; planta(o,e+'-P',Y(p[0]),Y(p[1]),Y(p[2]),Y(p[3]),Y(p[4]) if p[4] is not None else None,Y(p[5]),*[X(q) for q in p[6:12]],d.get('m',0),tuple((X(a),X(b),Y(c)) for a,b,c in d.get('con',())))
    return snap(k,o)
def snap(k,o):
    """ajusta cada vertice al vertice real del dibujo (tolerancia 2 mm)"""
    W=set()
    for e in rd(k):
        if g(e,0) in('LWPOLYLINE','LINE') and g(e,8)!='00-MTR': W|={pt(v) for c,v in e if c in(10,11) and v[0]=='@'}
    W=list(W); O=[]; no=[]
    for v,n,c,a,P in o:
        Q=[]
        for p in P:
            q=min(W,key=lambda w:(w[0]-p[0])**2+(w[1]-p[1])**2); d=math.dist(p,q)
            if d<=.002: Q.append(q)
            else:
                x=min((w[0] for w in W if abs(w[1]-p[1])<12),key=lambda t:abs(t-p[0])); y=min((w[1] for w in W if abs(w[0]-p[0])<12),key=lambda t:abs(t-p[1]))
                Q.append((x if abs(x-p[0])<=.001 else p[0],y if abs(y-p[1])<=.001 else p[1])); no.append((v,n,tuple(round(t,3) for t in p)))
        O.append((v,n,c,a,Q))
    return O,no
if __name__=='__main__':
    for k in sys.argv[1:]:
        o,no=spec(k); print('==',k,len(o),'piezas; sin vertice',len(no),no[:60])
        for e in('EI','ED'): print(e,' '.join(f'{v[3:]}:{n}={area(P):.2f}' for v,n,c,a,P in o if v[:2]==e))
