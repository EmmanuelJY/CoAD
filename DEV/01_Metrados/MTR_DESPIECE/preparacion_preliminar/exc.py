"""exc.py: poligonos de excavacion y relleno en el perfil del recuadro B1 (coords de zona) para P01 P06 P08 P12"""
from dbox import *
def area(P): return abs(sum(P[i][0]*P[(i+1)%len(P)][1]-P[(i+1)%len(P)][0]*P[i][1] for i in range(len(P))))/2
#        terreno  estribo izq/der  NAME  tope posterior (None=terreno)  fondo de excavacion
CF={'P01':dict(T='9BF6D',E=('9BFE4','9BFE6'),N=-47.090,back=None,m=.5,s=.3166),
    'P06':dict(T='EE4B6',E=('EE543','EE545'),N=-35.039,back=-30.706),
    'P08':dict(T='435F9',E=('43680','4367E'),N=-44.641,back=None),
    'P12':dict(T='B2AE9',E=('B2AEF','B2B18'),N=-45.599,back='X')}
G={'P06':(((161.128,-31.467),(163.696,-40.289)),((172.436,-33.905),(170.696,-40.289)),((181.038,-34.207),(182.796,-40.659)),((192.482,-31.420),(189.796,-40.659))),
   'P08':(((161.010,-43.386),(163.850,-52.339)),((175.247,-44.949),(172.850,-52.339)),((204.263,-42.989),(207.296,-52.339)),((218.886,-44.174),(216.296,-52.339))),
   'P12':(((172.495,-39.223),(175.212,-47.789)),((182.605,-44.973),(181.712,-47.789)),((184.932,-44.973),(185.825,-47.789)),((194.924,-39.597),(192.325,-47.789)))}
RAS={'P12':lambda x:-39.788+(x-153.761)*(39.788-37.977)/60.0,'P06':lambda x:-30.706}
def ln(k,h): return [pt(v) for e in rd(k,'B1') if gv(e,5)==h for c,v in e if c==10 and v[0]=='@']
def yat(T,x):
    for a,b in zip(T,T[1:]):
        if min(a[0],b[0])<=x<=max(a[0],b[0]) and a[0]!=b[0]: return a[1]+(b[1]-a[1])*(x-a[0])/(b[0]-a[0])
def cruce(top,c,f):
    """sube desde la esquina c por el talud hasta la curva f(x)"""
    m=(top[0]-c[0])/(top[1]-c[1]); lo=0
    while lo<25:
        x=c[0]+m*lo; y=f(x)
        if y is None or c[1]+lo>=y: break
        lo+=.002
    return (c[0]+m*lo,c[1]+lo)
def calc(k,front=None):
    q=CF[k]; T=sorted(ln(k,q['T'])); R=[]
    for i,h in enumerate(q['E']):
        P=ln(k,h); yb=min(p[1] for p in P); x0=min(p[0] for p in P if abs(p[1]-yb)<.01); x1=max(p[0] for p in P if abs(p[1]-yb)<.01); yc=yb-.1
        if k in G: gl,gr=G[k][2*i],G[k][2*i+1]
        else: gl=((x0-q['m']-q['s']*10,yc+10),(x0-q['m'],yc)); gr=((x1+q['m']+q['s']*10,yc+10),(x1+q['m'],yc))
        t=lambda x:yat(T,x)
        L,Rr=cruce(*gl,t),cruce(*gr,t); ex=[gl[1],L]+[p for p in T if L[0]<p[0]<Rr[0]]+[Rr,gr[1]]
        yt=max(p[1] for p in P); n=len(P); a=min(range(n),key=lambda j:(abs(P[j][1]-yb)>.01,P[j][0])); b=min(range(n),key=lambda j:(abs(P[j][1]-yb)>.01,-P[j][0]))
        def walk(s,e,d):
            o=[P[s]]
            while s!=e: s=(s+d)%n; o.append(P[s])
            return o
        up=walk(a,b,1); up=up if max(p[1] for p in up)>yt-.01 else walk(a,b,-1)   # de izq a der por arriba
        j=max(range(len(up)),key=lambda j:up[j][1]); izq=up[:j+1]; der=up[j:][::-1]   # cadenas desde la base hacia la cima
        if max(up[j-1][1],up[(j+1)%len(up)][1])>yt-.03:   # cima con dos vertices
            jj=[z for z in range(len(up)) if up[z][1]>yt-.03]; izq=up[:jj[0]+1]; der=up[jj[-1]:][::-1]
        back,fr=(izq,der) if i==0 else (der,izq); gb,gf=(gl,gr) if i==0 else (gr,gl)
        def fill(ch,g,f,s):
            """relleno entre la cadena ch (cara del estribo) y el talud g bajo la curva f; s: sentido hacia el talud"""
            pk=cruce(*g,f); o=[(ch[0][0],yc)]
            for u,v in zip(ch,ch[1:]):
                o.append(u)
                if v[1]>f(v[0])+1e-6:
                    t0,t1=0,1
                    for _ in range(40):
                        tm=(t0+t1)/2; z=(u[0]+(v[0]-u[0])*tm,u[1]+(v[1]-u[1])*tm); t0,t1=(tm,t1) if z[1]<f(z[0]) else (t0,tm)
                    o.append((u[0]+(v[0]-u[0])*t0,u[1]+(v[1]-u[1])*t0)); break
            else: o.append(ch[-1]); o.append((ch[-1][0],f(ch[-1][0])))
            x=o[-1][0]; M=[p for p in Q(f) if min(x,pk[0])<p[0]<max(x,pk[0])]; M=M if x<pk[0] else M[::-1]
            return o+M+[pk,g[1]]
        def Q(f):
            X=sorted({p[0] for p in T}|{x+z*.02 for x in (L[0],) for z in range(0)}); return [(x,f(x)) for x in X]
        N=q['N'] if front is None else front[i]
        fb=(lambda x:t(x)) if q['back'] is None else RAS[k]
        ff=lambda x:min(t(x),N)
        B=fill(back,gb,fb,0);
        F=fill(fr,gf,ff,0); R.append(dict(exc=ex,back=B,front=F,Ae=area(ex),Ab=area(B),Af=area(F),yc=yc,yb=yb))
    return R
if __name__=='__main__':
    XL={'P01':((67.64,45.52),(77.16,54.39)),'P06':((50.54,63.1),(45.13,56.49)),'P08':((107.14,83.34),(106.74,78.87)),'P12':((14.84,14.63),(13.88,15.47))}
    for k in CF:
        for e,r,x in zip(('EI','ED'),calc(k),XL[k]): print(k,e,'exc %.2f (hoja %.2f)  relleno %.2f + %.2f = %.2f (hoja %.2f)'%(r['Ae'],x[0],r['Ab'],r['Af'],r['Ab']+r['Af'],x[1]),[(round(a,1),round(b,1)) for a,b in r['front']])
