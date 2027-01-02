"""aje.py: objetos que agrego el otro proceso: rotulos/cuadro (se rehacen) y auxiliares (se conservan)"""
from geo2 import *
def nuevos(k):
    a={m[0] for m in Dwg(k,'ext0.txt').M}; D=Dwg(k); return D,[e for e in D.E if e[0] not in a],[n for n in D.no if n[0] not in a]
def rotulos(k):
    D,N,no=nuevos(k); X,Y=org(D); bor=[]; aux=[]
    for e in N:
        x,y=e[3][0]-X,e[3][3]-Y; t=e[4].strip()
        if e[2]=='00-MTR' and e[1] in('TEXT','LINE','LWPOLYLINE') and (0<x<147 and -245<y<-124): bor.append(e)
        elif e[1]=='TEXT' and (t.startswith('LAMINAS') or re.match(r'^\d{3,4}\.[A-Z].*[A-Z]{4}',t)): bor.append(e)
        elif e[1]=='LINE' and e[2]=='00-MTR' and e[3][3]-e[3][1]<.01 and e[3][2]-e[3][0]>140: bor.append(e)
        else: aux.append(e)
    return D,X,Y,bor,aux,no
if __name__=='__main__':
    for k in KS:
        D,X,Y,b,a,no=rotulos(k); print('==',k,'rehacer',len(b),'conservar',len(a),'sin caja',no)
        for e in b:
            if e[3][0]-X>=147 or e[3][3]-Y>-124: print('   -',e[0],e[1],round(e[3][0]-X),round(e[3][3]-Y),e[4][:70])
        q=a if len(a)<40 else [e for e in a if e[2]=='00-MTR' or e[1]=='TEXT' and 'AUX' in e[4]]
        for e in q: print('   =',e[0],e[1],e[2],[round(e[3][i]-(X,Y)[i%2],1) for i in range(4)],e[4][:90])
        if len(a)>=40: b=ubb(a); print('   caja aux',[round(b[i]-(X,Y)[i%2],1) for i in range(4)])
