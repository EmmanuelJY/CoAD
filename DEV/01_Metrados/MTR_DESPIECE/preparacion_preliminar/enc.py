"""enc.py: caras encofradas del estribo (515.A/B/C) por vista, en el recuadro ENCOFRADO; NAME sobre el fondo de cimentacion"""
import som, renc
from som import spec,area,pt
from renc import *
# NAME, fondo de cimentacion (izq, der) leidos en Excavacion y Relleno
from dat import NIV,CON
def Ln(P): return sum(math.dist(P[i],P[i+1]) for i in range(len(P)-1))
def tras(k,o):
    """traslacion de cada vista de CONCRETO a ENCOFRADO por coincidencia de vertices"""
    W=set()
    for e in rd(k):
        if g(e,0) in('LWPOLYLINE','LINE') and g(e,8)!='00-MTR': W|={tuple(map(float,v[1:].split(','))) for c,v in e if c in(10,11) and v[0]=='@'}
    T={}; I=[]
    for v in dict.fromkeys(q[0] for q in o):
        P={p for q in o if q[0]==v for p in q[4]}; C=collections.Counter((round(w[0]-p[0],3),round(w[1]-p[1],3)) for p in P for w in W); m=C.most_common(1)[0][1]
        c=[(t,n) for t,n in C.items() if n>=m-1]; T[v]=min(c,key=lambda q:(-q[1]*.5+math.hypot(q[0][0],q[0][1]+210)*.05)); I.append((v,len(P),T[v],len(c)))
        t=T[v][0]; dx=[w[0]-p[0] for p in P for w in W if abs(w[0]-p[0]-t[0])<.0015 and abs(w[1]-p[1]-t[1])<.0015]; dy=[w[1]-p[1] for p in P for w in W if abs(w[0]-p[0]-t[0])<.0015 and abs(w[1]-p[1]-t[1])<.0015]
        T[v]=(sorted(dx)[len(dx)//2],sorted(dy)[len(dy)//2])
    return T,I
def corte(P,y):
    """divide el poligono P por la horizontal y: (arriba, abajo)"""
    def c(f):
        Q=[]
        for i in range(len(P)):
            a,b=P[i],P[(i+1)%len(P)]
            if f(a[1]): Q.append(a)
            if (a[1]-y)*(b[1]-y)<-1e-12: t=(y-a[1])/(b[1]-a[1]); Q.append((a[0]+t*(b[0]-a[0]),y))
        return Q
    return c(lambda q:q>=y-1e-9),c(lambda q:q<=y+1e-9)
def linea(P,y):
    """divide la polilinea P (de arriba a abajo) en y"""
    U=[P[0]]
    for i in range(1,len(P)):
        a,b=P[i-1],P[i]
        if a[1]>y>b[1]: t=(y-a[1])/(b[1]-a[1]); m=(a[0]+t*(b[0]-a[0]),y); return U+[m],[m]+P[i:]
        U.append(b)
    return U,None
def caras(k):
    o,_=spec(k); T,I=tras(k,o); H=[]; F=[]; R={}; Lb=[]
    N,fi,fd=NIV[k]; ce,cn=CON.get(k,(0,0))
    for e,fo in(('EI',fi),('ED',fd)):
        h=N-fo; G=lambda v,n,i=0:[(x+T[f'{e}-{v}'][0],y+T[f'{e}-{v}'][1]) for x,y in [q[4] for q in o if q[0]==f'{e}-{v}' and q[1]==n][i]]
        n=lambda v,m:sum(1 for q in o if q[0]==f'{e}-{v}' and q[1]==m)
        r={}; R[e]=r; r['h']=h; agua=h>0
        # frontal
        z,p,c,t=G('F','zapata'),G('F','pantalla'),G('F','estribo'),G('F','parapeto'); zb=min(q[1] for q in z); yN=zb+h; r['yN']=yN; z0=p[0][1]; r['Hz']=z0-zb
        H.append((e,'F','zapata',5,z)); up,dn=corte(p,yN) if agua else (p,None)
        H.append((e,'F','pantalla_B',6,up)); 
        if dn: H.append((e,'F','pantalla_C',32,dn))
        H.append((e,'F','cabezal',40,c)); H.append((e,'F','parapeto',4,t))
        r['Lz']=z[1][0]-z[0][0]; r['L']=p[1][0]-p[0][0]; r['Acab']=area(c); r['Apar']=area(t); xl,xr=p[0][0],p[1][0]
        se=c[4:-2]; xri,xli=c[3][0],c[-2][0]
        if e+'x' and agua: F.append((e,'F','NAME',None,[(xl-.4,yN),(xr+.4,yN)]))
        A1=G('A1','alero_sec'); et=abs(A1[2][0]-A1[1][0]); eb=abs(A1[3][0]-A1[0][0]); sk=(xli-xl)/et; r['sk']=sk
        wt=max(q[0] for q in t if q[1]>max(se[0][1],se[-1][1]))-min(q[0] for q in t if q[1]>max(se[0][1],se[-1][1])); r['Fi']=((r['L']-2*eb*sk)+wt)/2; r['Fsup'],r['Finf']=wt,r['L']-2*eb*sk
        r['esc']=sum(math.dist(se[i],se[i+1]) for i in range(len(se)-1) if abs(se[i][1]-se[i+1][1])>.01)
        # seccion
        P=G('S','pantalla'); c2,t2,zs2=G('S','estribo'),G('S','parapeto'),G('S','zapata'); m=len(P)//2
        fr=P[1:m+1]; tr=P[m+1:]+[P[0]]; bk=c2[0]; tp=max(q[1] for q in t2); seat=max(q[1] for q in c2); cx=c2[1][0]; pfx=t2[1][0]
        if abs(tr[-1][0]-bk[0])>1e-6: tr.append((bk[0],tr[-1][1]))
        tr.append((bk[0],tp)); yS=min(q[1] for q in zs2)+h; a,b=linea(fr,yS) if agua else (fr,None)
        F+=[(e,'S','pantalla_B',6,a),(e,'S','trasera',3,tr),(e,'S','cabezal',40,[(cx,c2[0][1]),(cx,seat)]),(e,'S','parapeto',4,[(pfx,seat),(pfx,tp)])]
        if b: F.append((e,'S','pantalla_C',32,b))
        for x in(zs2[0][0],zs2[1][0]): F.append((e,'S','zapata',5,[(x,zs2[0][1]),(x,zs2[2][1])]))
        r['Lb'],r['Lc'],r['Lt'],r['Bz']=Ln(a),(Ln(b) if b else 0),Ln(tr),(zs2[1][0]-zs2[0][0])*(sk if sk>1.003 else 1); s=1 if cx>bk[0] else -1
        Lb+=[(e,'S',f'L = {Ln(a):.2f} m',((a[0][0]+a[-1][0])/2 if len(a)==2 else a[-1][0]+(a[-2][0]-a[-1][0])*.3,(a[0][1]+a[-1][1])/2 if len(a)==2 else a[-1][1]+(a[-2][1]-a[-1][1])*.3),s),(e,'S',f'L = {Ln(tr):.2f} m',(tr[0][0],tr[0][1]+(tr[1][1]-tr[0][1])*.55),-s)]
        if b: Lb.append((e,'S',f'L = {Ln(b):.2f} m',((b[0][0]+b[-1][0])/2,(b[0][1]+b[-1][1])/2),s))
        r['con']=0
        if n('S','contrafuerte'):
            q=G('S','contrafuerte'); H.append((e,'S','contrafuerte',8,q)); r['con']=area(q); F.append((e,'S','contrafuerte',8,q[1:4])); r['Lcon']=Ln(q[1:4]); Lb.append((e,'S',f'A = {area(q):.2f} m2',(q[0][0]-s*1.3,q[0][1]+2.2),-s,1))
            Lb.append((e,'S',f"L = {r['Lcon']:.2f} m",((q[2][0]+q[3][0])/2,(q[2][1]+q[3][1])/2),-s,2))
        # laterales y secciones de alero
        r['al']=[]
        for i,(v,av,yT,sd) in enumerate((('L1','A1',c[-1][1],se[-1]),('L2','A2',c[2][1],se[0]))):
            uno=not n(v,'pantalla')   # un solo alero dibujado: vale por los dos
            if uno: v,av='L1','A1'
            nH,nF,nL=len(H),len(F),len(Lb)
            P=G(v,'pantalla'); cj=G(v,'estribo'); al=G(v,'alero'); m=len(P)//2; zz=G(v,'zapata'); y=min(q[1] for q in zz)+h
            hx,tp2=al[0]; cc=cj[1][0]; out=[(hx,tp2),(cc,tp2)]+P[1:m+1]+[al[-1]]; up,dn=corte(out,y) if agua else (out,None)
            H.append((e,v,'zapata',5,zz)); H.append((e,v,'alero_B',6,up))
            if dn: H.append((e,v,'alero_C',32,dn))
            S=G(av,'alero_sec'); sl=math.dist(S[2],S[3]); f=sl/(S[1][1]-S[0][1]); H.append((e,av,'tapa',3,S)); H.append((e,av,'zapata',5,G(av,'zapata')))
            bb=cj[0][0]; pp=bb+(cc-bb)*.25; hs=yT-sd[1]; tpar=[q[1] for q in t if abs(q[0]-(min if i==0 else max)(w[0] for w in t if w[1]>sd[1]+.3))<.01 and q[1]>sd[1]+.3][0]; hp=max(0,yT-tpar)
            orj=[(bb,tp2),(cc,tp2),(cc,tp2-hs),(pp,tp2-hs),(pp,tp2-hp),(bb,tp2-hp)]
            F+=[(e,v,'alero_int',3,al+[al[0]],1),(e,v,'oreja_int',4,orj+[orj[0]],1)]
            a2,b2=linea([S[1],S[0]],min(q[1] for q in G(av,'zapata'))+h) if agua else ([S[1],S[0]],None); F+=[(e,av,'ext_B',6,a2),(e,av,'int',3,[S[2],S[3]])]
            if b2: F.append((e,av,'ext_C',32,b2))
            d=dict(int=area(al)*f,inta=area(al),tapa=area(S),B=area(up),C=area(dn) if dn else 0,orj=area(orj),sl=sl,ho=hs,hp=hp); r['al'].append(d); sg=1 if cc>hx else -1
            cen=lambda Q:(sum(q[0] for q in Q)/len(Q),sum(q[1] for q in Q)/len(Q))
            Lb+=[(e,v,f"A = {d['B']:.2f} m2",(hx+sg*.9,max(q[1] for q in up)-1.6),sg,'ext'),(e,v,f"A = {d['int']:.2f} m2",(hx,al[-1][1]+(tp2-al[-1][1])*.42),-sg,'int'),(e,v,f"A = {d['orj']:.2f} m2",(cc-sg*.3,tp2-hs*.35),sg,'orj'),(e,av,f"A = {d['tapa']:.2f} m2",(S[0][0]+(S[3][0]-S[0][0])*.35,S[0][1]+(S[1][1]-S[0][1])*.3),0,'tapa')]
            if dn: Lb.append((e,v,f"A = {d['C']:.2f} m2",(hx+sg*2.6,min(q[1] for q in dn)+.9),sg,'extC'))
            if uno: del H[nH:],F[nF:],Lb[nL:]
        # planta
        a,b=G('P','zapata',0),G('P','zapata',1); q=G('P','estribo'); il,ir=b[1],b[0]; ilp,irp=b[2],b[-1]; ilf,irf=q[2],q[3]; orc,olc=q[6],q[7]; w=ilf[0]-q[0][0]; sx=(ilp[0]-il[0])/(ilp[1]-il[1]); dy=olc[1]-ilf[1]
        F+=[(e,'P','zapata',5,[a[0],a[5],a[6],a[7],a[0]]),(e,'P','int',3,[il,ilp,irp,ir]),(e,'P','ext',6,[a[1],olc]),(e,'P','ext',6,[a[4],orc]),(e,'P','par',4,[(ilf[0]+sx*dy,olc[1]),ilf,irf,(irf[0]+sx*dy,olc[1])]),(e,'P','cab',40,[olc,orc])]
        if n('P','pantalla'): u=G('P','pantalla'); F.append((e,'P','C',32,[u[0],u[3],u[2],u[1]]))
        for i in range(n('P','contrafuerte')): u=G('P','contrafuerte',i); F.append((e,'P','con',8,[u[0],u[3],u[2],u[1]]))
        Lb+=[(e,'F',f"A = {r['Acab']:.2f} m2",(xl+(xr-xl)*.17,p[2][1]+.3),1,'fr'),(e,'F',f"A = {r['Apar']:.2f} m2",(xl+(xr-xl)*.70,(se[len(se)//2][1]+max(q[1] for q in t))/2),1,'fr')]
        if agua: Lb.append((e,'F',f'NAME = {N:.2f} msnm',(xl+2.2,yN),1,'NAME'))
        # cuadro
        m3=[('Alero interior',sum(d['int'] for d in r['al'])),('Alero tapa',sum(d['tapa'] for d in r['al'])),('Estribo interior',r['Fi']*r['Lt']),('Parapeto',r['Apar']),('Orejas interior',sum(d['orj'] for d in r['al'])),('Escalones',.9*sk*r['esc'])]
        if r['con']: m3+=[('Contrafuertes caras',2*cn*r['con']),('Contrafuertes tapa',cn*ce*r['Lcon'])]
        zp=[('Zapata',2*(r['Lz']+r['Bz'])*r['Hz']),('Solado',2*(r['Lz']+r['Bz'])*.1)]
        r['A']=m3+([] if agua else zp); r['B']=[('Estribo',r['L']*r['Lb']),('Aleros',sum(d['B'] for d in r['al'])),('Cabezal',r['Acab'])]; r['C']=(zp+[('Aleros',sum(d['C'] for d in r['al'])),('Estribo',r['L']*r['Lc'])]) if agua else []
    return H,F,Lb,R,I
if __name__=='__main__':
    for k in sys.argv[1:] or list(NIV):
        H,F,Lb,R,I=caras(k); print('==',k,len(H),'hatch',len(F),'caras',len(Lb),'etiquetas'); print('  tras',[(v,n,m,(round(t[0],2),round(t[1],2)),c) for v,n,(t,m),c in I])
        for e,r in R.items():
            print(' ',e,'h=%.3f'%r['h'],{q:round(w,3) for q,w in r.items() if isinstance(w,float) and q!='h'},[{a:round(b,2) for a,b in d.items()} for d in r['al']])
            for q in 'ABC': print('   515.'+q,round(sum(w for _,w in r[q]),2),[(a,round(b,2)) for a,b in r[q]])
