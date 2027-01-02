"""trz.py [Pxx]: trazo (T1) de P01 04 05 06 08 12 y excavacion/relleno (B1) de P01 06 08 12 -> Pxx_tra.dwg"""
from dbox import *
import math,exc,blq
exc.CF['P12']['N']=-44.669
X=Y=0
def pl(P,col,w=0,closed=1,lay='00-MTR'):
    return f'(entmake (list (cons 0 "LWPOLYLINE") (cons 100 "AcDbEntity") (cons 8 "{lay}") (cons 62 {col}) (cons 100 "AcDbPolyline") (cons 90 {len(P)}) (cons 70 {closed}) (cons 43 {w})\n'+'\n'.join(f'(list 10 {X+x:.4f} {Y+y:.4f})' for x,y in P)+'))'
def tx(x,y,h,t,col=7,rot=0,att=5):
    return f'(entmake (list (cons 0 "MTEXT") (cons 100 "AcDbEntity") (cons 8 "00-MTR") (cons 62 {col}) (cons 100 "AcDbMText") (list 10 {X+x:.4f} {Y+y:.4f} 0.0) (cons 40 {h}) (cons 41 0.0) (cons 71 {att}) (cons 72 1)\n(cons 1 "{t}") (cons 7 "Standard") (cons 50 {rot:.8f}) (cons 90 1) (cons 63 7) (cons 421 16777215) (cons 45 1.15)))'
def tri(p,d,s,col):
    a,b=(p[0]-d[0]*s-d[1]*s/6,p[1]-d[1]*s+d[0]*s/6),(p[0]-d[0]*s+d[1]*s/6,p[1]-d[1]*s-d[0]*s/6)
    q=lambda c,v:f'(list {c} {X+v[0]:.4f} {Y+v[1]:.4f} 0.0)'
    return f'(entmake (list (cons 0 "SOLID") (cons 100 "AcDbEntity") (cons 8 "00-MTR") (cons 62 {col}) (cons 100 "AcDbTrace") {q(10,p)} {q(11,a)} {q(12,b)} {q(13,b)}))'
def arc3(a,b,c,n=40):
    (ax,ay),(bx,by),(cx,cy)=a,b,c; d=2*(ax*(by-cy)+bx*(cy-ay)+cx*(ay-by))
    ux=((ax*ax+ay*ay)*(by-cy)+(bx*bx+by*by)*(cy-ay)+(cx*cx+cy*cy)*(ay-by))/d; uy=((ax*ax+ay*ay)*(cx-bx)+(bx*bx+by*by)*(ax-cx)+(cx*cx+cy*cy)*(bx-ax))/d
    r=math.hypot(ax-ux,ay-uy); t0=math.atan2(ay-uy,ax-ux); t1=math.atan2(cy-uy,cx-ux); dt=(t1-t0+math.pi)%(2*math.pi)-math.pi
    return [(ux+r*math.cos(t0+dt*i/n),uy+r*math.sin(t0+dt*i/n)) for i in range(n+1)]
def dim(a,b,off,h,t,col=5):
    d=math.hypot(b[0]-a[0],b[1]-a[1]); u=((b[0]-a[0])/d,(b[1]-a[1])/d); n=(-u[1]*off,u[0]*off)
    p,q=(a[0]+n[0],a[1]+n[1]),(b[0]+n[0],b[1]+n[1]); e=lambda z:(z[0]+n[0]*1.15,z[1]+n[1]*1.15)
    return [pl([p,q],col,0,0),pl([a,e(a)],250,0,0),pl([b,e(b)],250,0,0),tri(p,(-u[0],-u[1]),h*.9,col),tri(q,u,h*.9,col),tx((p[0]+q[0])/2,(p[1]+q[1])/2,h,t,6)]
def eje(B,off,h,t):
    """cota paralela a un borde curvo B (izq a der), hacia abajo"""
    R=[]
    for i in range(len(B)):
        g,f=B[max(i-1,0)],B[min(i+1,len(B)-1)]; l=math.hypot(f[0]-g[0],f[1]-g[1]); R.append((B[i][0]+(f[1]-g[1])/l*off,B[i][1]-(f[0]-g[0])/l*off))
    o=[pl(R,5,0,0)]
    for e,z in ((B[0],R[0]),(B[-1],R[-1])): o.append(pl([e,(z[0]+(z[0]-e[0])*.15,z[1]+(z[1]-e[1])*.15)],250,0,0))
    for i,j in ((0,1),(-1,-2)):
        l=math.hypot(R[i][0]-R[j][0],R[i][1]-R[j][1]); o.append(tri(R[i],((R[i][0]-R[j][0])/l,(R[i][1]-R[j][1])/l),h*.9,5))
    return o+[tx(*R[len(R)//2],h,'L eje = '+t,6)]
def etq(m,h,t,up=4.2,dx=1.5):
    pt=(m[0]+dx,m[1]+up); v=(-dx,-up); l=math.hypot(*v)
    return [pl([m,pt,(pt[0]+h,pt[1])],250,0,0),tri(m,(v[0]/l,v[1]/l),h*.9,250),tx(pt[0]+h*1.4,pt[1],h*1.3,t,7,0,4)]
M2='m\\U+00B2'
def inter(a,b,c,d):
    x1,y1,x2,y2,x3,y3,x4,y4=*a,*b,*c,*d; D=(x1-x2)*(y3-y4)-(y1-y2)*(x3-x4); p=x1*y2-y1*x2; q=x3*y4-y3*x4
    return ((p*(x3-x4)-(x1-x2)*q)/D,(p*(y3-y4)-(y1-y2)*q)/D)
def bloque(k,h,B0,T0,explota=False):
    """copia la insercion de la planta general girada: B0=(v0,v1) del bloque (coords C0) -> T0=(v0,dir +x o -x) en la zona"""
    e,_=blq.carga(k)[h]; cx,cy,_=blq.C0[k]; ix,iy=pt(gv(e,10)); ix-=cx; iy-=cy; (a,b)=B0
    th=(0 if T0[1]>0 else math.pi)-math.atan2(b[1]-a[1],b[0]-a[0]); c,s=math.cos(th),math.sin(th)
    f=lambda p:(T0[0][0]+(p[0]-a[0])*c-(p[1]-a[1])*s,T0[0][1]+(p[0]-a[0])*s+(p[1]-a[1])*c)
    N=f((ix,iy)); r=float(gv(e,50,0))+th
    o=[f'(setq ie (entget (handent "{h}")) ie (vl-remove-if (quote (lambda (z) (member (car z) (quote (-1 5 330 102 360 10 50 410))))) ie))',
       f'(setq nb (entmakex (append ie (list (list 10 {X+N[0]:.6f} {Y+N[1]:.6f} 0.0) (cons 50 {r:.10f})))))','(princ (strcat "\\nBLQ " (if nb "ok" "FALLA")))']
    if explota: o+=['(command "_.EXPLODE" nb)','(setq q nb) (setq nl 0) (while (setq q (entnext q)) (setq d (entget q)) (if (and (= "LINE" (cdr (assoc 0 d))) (> (distance (cdr (assoc 10 d)) (cdr (assoc 11 d))) 40)) (progn (entdel q) (setq nl (1+ nl)))))','(princ (strcat "\\nLINEAS " (itoa nl)))']
    return o,f
def trazo(k):
    if k=='P04':
        C=[(4,-56.979),(75.953,-56.979),(92.849,-72.579),(20.897,-72.579)]; return [pl(C,6,.15)]+etq((44,-56.979),1.2,f'A = 1122.42 {M2} (71.95 x 15.60)',6)
    if k in('P05','P06'):
        q={'P05':dict(L=((5.456,-29.400),(12.045,-46.129)),R=((29.721,-31.994),(35.289,-46.129)),tl=((12.782,-29.717),(5.877,-28.558)),bl=((20.132,-48.377),(13.227,-47.218)),tr=((22.455,-31.828),(28.560,-30.956)),br=((28.853,-48.072),(34.958,-47.201)),mt=(17.3,-30.9),mb=(23.7,-48.6),A='450.99',N='(24.04 x 18.76)'),
           'P06':dict(L=((8.952,-29.223),(5.431,-43.148)),R=((36.084,-29.518),(32.632,-43.171)),tl=((16.407,-27.884),(10.147,-28.168)),bl=((12.374,-43.835),(6.114,-44.118)),tr=((29.315,-28.140),(35.418,-28.479)),br=((25.364,-43.769),(31.467,-44.108)),mt=(22.8,-27.75),mb=(19.25,-43.55),A='438.07',N='(26.90 x 16.29)')}[k]
        TL,BL,TR,BR=inter(*q['L'],*q['tl']),inter(*q['L'],*q['bl']),inter(*q['R'],*q['tr']),inter(*q['R'],*q['br'])
        T,B=arc3(TL,q['mt'],TR),arc3(BL,q['mb'],BR); P=T+B[::-1]; print(k,'contorno',round(exc.area(P),2),[tuple(round(z,2) for z in p) for p in (TL,TR,BR,BL)])
        o=[pl(P,6,.1)]+etq(T[24],.8,f"A = {q['A']} {M2} {q['N']}",3.4 if k=='P05' else 4.0)
        if k=='P06': o+=eje(B,2.6,.8,'26.90')+['(command "_.DIMOVERRIDE" "DIMSCALE" 1 "DIMTXT" 0.8 "DIMASZ" 0.72 "" (handent "1007F4") (handent "1007D9") "")']
        return o
    q={'P01':('3BA12',((-13.31,19.53),(29.14,-21.16)),((12.846,-74.0),1),[(-25.25,14.08),(-14.6,25.2),(34.85,-22.21),(24.19,-33.32)],'68.50','15.40','1054.90'),
       'P08':('12483',((10.83,-7.85),(-20.68,19.62)),((12.846,-74.0),1),[(16.44,-8.76),(6.58,-20.06),(-32.20,13.74),(-22.35,25.05)],'51.45','15.00','771.75')}
    if k in q:
        h,B0,T0,C,l,w,A=q[k]; o,f=bloque(k,h,B0,T0); P=[f(p) for p in C]; x0,x1=min(p[0] for p in P),max(p[0] for p in P); y0,y1=min(p[1] for p in P),max(p[1] for p in P); print(k,'contorno',round(x1-x0,2),round(y1-y0,2),x0,y0,x1,y1)
        R=[(x0,y1),(x1,y1),(x1,y0),(x0,y0)]
        return o+[pl(R,6,.15)]+dim((x0,y0),(x1,y0),-4,1.0,l)+dim((x1,y0),(x1,y1),-4,1.0,w)+etq(((x0+x1)/2,y1),1.0,f'A = {A} {M2}',4.2)
    # P12: bloque curvo, contorno en los extremos de la losa de aproximacion con el ancho de zapata 17.10
    o,f=bloque(k,'F2DA',((-7.22,-2.83),(2.74,-6.97)),((28.0,-64.0),-1),True)
    a,b=f((11.16,2.71)),f((5.48,-10.94)); c,d=f((-6.28,9.96)),f((-11.96,-3.68)); print(k,[tuple(round(z,2) for z in p) for p in (a,b,c,d)])
    ex=(17.10-14.78)/2; L,R=sorted([(a,b),(c,d)],key=lambda s:s[0][0]); L=sorted(L,key=lambda p:-p[1]); R=sorted(R,key=lambda p:-p[1])
    TL,BL,TR,BR=(L[0][0],L[0][1]+ex),(L[1][0],L[1][1]-ex),(R[0][0],R[0][1]+ex),(R[1][0],R[1][1]-ex)
    # flecha: arco de la losa, desarrollo 18.98 en la cuerda
    ch=TR[0]-TL[0]; s=18.98; lo,hi=1e-4,1.0
    for _ in range(60):
        m=(lo+hi)/2; lo,hi=(m,hi) if ch/(2*math.sin(m))*2*m<s else (lo,m)
    fl=ch/2*math.tan(lo/2); g=lambda A,B:arc3(A,((A[0]+B[0])/2,(A[1]+B[1])/2-fl),B); T,B=g(TL,TR),g(BL,BR); print('flecha',round(fl,3),'cuerda',round(ch,2),'area',round(exc.area(T+B[::-1]),2))
    return o+[pl(T+B[::-1],6,.1)]+eje(B,2.6,.8,'18.96')+dim(BR,TR,-3,.8,'17.10')+etq(T[20],.8,f'A = 324.39 {M2} (18.97 x 17.10)',4.4)
PW={'P01':(150,-71,266,-26,-49.6,.95,-70),'P06':(149,-56.5,205,-26.5,-33.5,.8,-54.6),'P08':(149,-64.5,234,-28.5,-41,.9,-63.8),'P12':(149,-56.5,218,-27.2,-32.5,.7,-55.4)}
def hat(P,col): return [pl(P,col,.03),'(command "_.-HATCH" "_P" "ANSI31" 0.12 0 "_S" (entlast) "" "")',f'(entmod (append (vl-remove-if (quote (lambda (z) (member (car z) (quote (62 8))))) (entget (entlast))) (list (cons 8 "00-MTR") (cons 62 {col}))))']
def perfil(k):
    x0,y0,x1,y1,dy,h,yl=PW[k]; R=exc.calc(k); o=[f'(command "_.ZOOM" "_W" (list {X+140} {Y-126}) (list {X+300} {Y-15}))',f'(setq ss (ssget "_W" (list {X+x0} {Y+y0}) (list {X+x1} {Y+y1})))','(princ (strcat "\\nCOPIA " (itoa (if ss (sslength ss) 0))))',f'(if ss (command "_.COPY" ss "" (list 0.0 0.0) (list 0.0 {float(dy)})))']
    for i,r in enumerate(R):
        n=('ESTRIBO IZQUIERDO','ESTRIBO DERECHO')[i]; print(k,n,'exc %.2f rel %.2f'%(r['Ae'],round(r['Ab'],2)+round(r['Af'],2)))
        for dd,polys,col,A,t in ((0,[r['exc']],5,r['Ae'],'EXCAVACI\\U+00D3N'),(dy,[r['back'],r['front']],6,round(r['Ab'],2)+round(r['Af'],2),'RELLENO')):
            for P in polys: o+=hat([(x,y+dd) for x,y in P],col)
            b=[p for p in r['exc'] if abs(p[1]-r['yc'])<.05]; xa,xb=min(p[0] for p in b),max(p[0] for p in b)
            if dd: q=r['back']; q=[p for p in q if abs(p[1]-r['yc'])<.05]; ax=sum(p[0] for p in q)/len(q); ay=r['yc']+.35
            else: ax=(xa+xb)/2; ay=r['yc']+.05
            lx=(xa+xb)/2; ly=yl; o.append(pl([(ax,ay+dd),(lx,ly+dd)],250,0,0)); l=math.hypot(ax-lx,ay-ly); o.append(tri((ax,ay+dd),((ax-lx)/l,(ay-ly)/l),h*.8,250))
            o.append(tx(lx,ly+dd,h,f'{t}\\\\P{n}\\\\PA = {A:.2f} {M2}',7,0,2))
    return o
def scr(k):
    global X,Y
    X,Y,_=caja(k); L=['(setvar "CMDECHO" 0)','(setvar "OSMODE" 0)','(setvar "HPASSOC" 0)','(setvar "PLINETYPE" 2)','(setvar "ATTREQ" 0)','(command "_.-LAYER" "_T" "00-MTR" "_ON" "00-MTR" "_U" "00-MTR" "_S" "00-MTR" "")']
    L+=trazo(k)+(perfil(k) if k in PW else []); L+=['(command "_.-LAYER" "_S" "0" "")',f'(command "_.SAVEAS" "2018" "{S}/org/{k}/{k}_tra.dwg")'.replace('\\','/'),'(princ "\\nFINTRA")','_.QUIT _Y','']
    open(rf'{S}\org\{k}\trz.scr','w',encoding='cp1252').write('\n'.join(L)); f=rf'{S}\org\{k}\{k}_tra.dwg'
    if os.path.exists(f): os.remove(f)
if __name__=='__main__':
    ks=sys.argv[1:] or ['P01','P04','P05','P06','P08','P12']
    for k in ks: scr(k)
    acr.go('trz','FINTRA',ks,3,lambda k:rf'{S}\org\{k}\{k}_'+('enc' if k in PW else 'org')+'.dwg')
    for k in ks:
        l=open(rf'{S}\org\{k}\trz.log',encoding='utf-8-sig',errors='replace').read(); print(k,os.path.exists(rf'{S}\org\{k}\{k}_tra.dwg'),re.findall(r'(BLQ \w+|LINEAS \d+|COPIA \d+)\s*$',l,re.M),[m for m in re.findall(r'.*(?:rror|nvalid|Unknown|desconocid).*',l)][:4])
