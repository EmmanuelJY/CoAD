"""cj.py: recuadros actuales de cada copia base (f0), objetos por recuadro, titulos y objetos que rebasan"""
from geo2 import *
import aje,warnings
CAP=('TRABAJOS PRELIMINARES','SUBESTRUCTURA','SUPERESTRUCTURA','VARIOS')
def base(k):
    D=Dwg(k,'extf.txt'); fx=rf'{S}\org\{k}\fixf.json'; X,Y=org(D); FX=json.load(open(fx)) if os.path.exists(fx) else {}
    R=[]; E=[]
    for h,ty,la,b,t,at in D.E:
        if h in FX: b=tuple(FX[h])
        r=(b[0]-X,b[1]-Y,b[2]-X,b[3]-Y); E.append((h,ty,la,r,t,at))
    for h,ty,la,raw in D.no:
        if h in FX: b=FX[h]; E.append((h,ty,la,(b[0]-X,b[1]-Y,b[2]-X,b[3]-Y),'',''))
    return D,X,Y,E
def cajas(E):
    Q=[(e[3],e[0]) for e in E if e[2]=='00-RECUADROS' and 140<e[3][2]-e[3][0]<700 and -1<=e[3][0]<=640 and -911<=e[3][1]<0]
    return sorted(Q,key=lambda q:(round(q[0][0]),-q[0][3]))
def limp(t): return re.sub(r'\\~',' ',re.sub(r'\\[A-Za-z][^;\\{}]*;|[{}]','',t)).strip()
if __name__=='__main__':
    for k in sys.argv[1:] or KS:
        D,X,Y,E=base(k); C=cajas(E); bor=set() if os.path.exists(rf'{S}\org\{k}\plan.json') else {e[0] for e in aje.rotulos(k)[3]}
        print('=====',k,'sin caja',len(D.no),collections.Counter(n[1] for n in D.no).most_common(4),'bor',len(bor))
        Z=[e for e in E if e[2] not in('00-RECUADROS','_SUSTENTOS','_LAYSINC') and e[0] not in bor and -5<=cen(e[3])[0]<=1184 and -911<=cen(e[3])[1]<=8]
        for b,h in C:
            L=[e for e in Z if b[0]<=cen(e[3])[0]<=b[2] and b[1]<=cen(e[3])[1]<=b[3]]
            T=[e for e in L if e[1]=='MTEXT' and e[2]=='00-MTR' and e[3][0]<b[0]+8 and e[3][3]>b[3]-10]
            N=[e for e in L if e not in T]; u=ubb(N) if N else None
            f=[e for e in N if e[3][0]<b[0]-.1 or e[3][2]>b[2]+.1 or e[3][1]<b[1]-.1 or e[3][3]>b[3]+.1]
            print('  ',h,[round(v,1) for v in b],len(L),'tit',[(t[0],limp(t[4])[:60]) for t in T],'cont',u and [round(v,1) for v in u],'rebasa',len(f),[(e[0],e[1],[round(v,1) for v in e[3]]) for e in f[:2]])
        fu=[e for e in Z if not any(b[0]<=cen(e[3])[0]<=b[2] and b[1]<=cen(e[3])[1]<=b[3] for b,h in C)]
        print('   fuera',len(fu),[(e[0],e[1],e[2],[round(v) for v in e[3]],limp(e[4])[:24]) for e in fu[:8]]); print('   chicos',[(e[0],[round(v,1) for v in e[3]]) for e in E if e[2]=='00-RECUADROS' and e[0] not in {h for _,h in C}][:8])
