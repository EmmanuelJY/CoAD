"""venc.py k: compara objeto por objeto _som y _enc y relee areas y longitudes"""
from enc import *
from vsom import Q
import acr
k=sys.argv[1]
if len(sys.argv)<3:
    open(rf'{S}\org\{k}\a_enc.scr','w').write(Q%f'{S}/org/{k}/a_enc.txt'.replace('\\','/'))
    acr.go('a_enc','FINALL',[k],1,lambda k:rf'{S}\org\{k}\{k}_enc.dwg')
D=lambda t:{re.search(r'(?:^|;)5=(\w+)',l).group(1):l for l in open(rf'{S}\org\{k}\{t}.txt',encoding='cp1252',errors='replace') if re.search(r'(?:^|;)5=(\w+)',l)}
a,b=D('a_som'),D('a_enc'); ty=lambda M,L:dict(collections.Counter((M[h].split(';')[0][2:],(re.search(r';8=([^;]*)',M[h]) or [0,''])[1]) for h in L))
f=[h for h in a if h not in b]; n=[h for h in b if h not in a]; m=[h for h in a if h in b and a[h]!=b[h]]
print(k,len(a),len(b),'quitados',ty(a,f),'nuevos',ty(b,n),'cambiados',ty(a,m))
p=json.load(open(f'{S}\\org\\{k}\\plan.json')); X,Y=p['X'],p['Y']; mk=[q for q in p['marc'] if q[0]=='B4'][0]
def fu(M,h): return [h for h in h if not all(148<=float(x)-X<=296 and mk[5]-.5<=float(y)-Y<=mk[3]+.5 for x,y in re.findall(r';10=([-\d.]+),([-\d.]+)',M[h]) if abs(float(x))>1000)]
print('  fuera del recuadro B4: quitados',len(fu(a,f)),'nuevos',len(fu(b,n)),'cambiados',len(fu(a,m)))
H,F,_,R,_=caras(k); P=lambda h:[(float(x)-X,float(y)-Y) for x,y in re.findall(r';10=([-\d.]+),([-\d.]+)',b[h])]
c=lambda h:int(re.search(r';62=(\d+)',b[h]).group(1))
N=sorted((c(h),round(area(P(h)[1:-1]),2)) for h in n if b[h].startswith('0=HATCH')); E=sorted((q[3],round(area(q[4]),2)) for q in H)
print('  sombreados',len(N),len(E),'dif',[(x,y) for x,y in zip(N,E) if x[0]!=y[0] or abs(x[1]-y[1])>.011])
cl=lambda h:'70=1' in b[h].split(';'); ln=lambda h:Ln(P(h)+([P(h)[0]] if cl(h) else []))
N=sorted((c(h),round(ln(h),2)) for h in n if b[h].startswith('0=LWPOLY')); E=sorted((q[3],round(Ln(q[4]),2)) for q in F if q[2]!='NAME'); N1=[q for q in N if q[0]!=1]
print('  lineas',len(N1),len(E),'dif',[(x,y) for x,y in zip(N1,E) if x[0]!=y[0] or abs(x[1]-y[1])>.011],'NAME',len(N)-len(N1))
for e,r in R.items():
    A=sum(area(q[4]) for q in H if q[0]==e and q[1] in('L1','L2') and q[2].startswith('alero')); print('  ',e,'alero ext total',round(A,2),'= B+C',round(sum(d['B']+d['C'] for d in r['al']),2),{c:round(sum(w for _,w in r[c]),2) for c in 'ABC'})
