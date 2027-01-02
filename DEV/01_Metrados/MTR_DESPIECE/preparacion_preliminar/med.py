"""med.py: por recuadro, vistas (grupos de objetos a menos de G) y tamaño que ocupan; vinculos del Excel a los marcos"""
from cj import *
TIT=set()
# objetos que el orden del 22 y 27 dic separo de su vista por una caja mal medida: desplazamiento que los devuelve
CORR={('P04','FA634'):(-148.141,-354.296),('P06','F1F71'):(2.548,6.074),('P05','15F4EF'):(-17.8,110.5),('P10','13B3DB'):(-14.492,3.975),('P11','293F84'):(-378.010,-90.350)}
# cotas cuyo texto o linea de cota sale de los puntos que se leen: ampliacion de la caja (izq, abajo, der, arriba)
PAD={('P04','FD428'):(-1.6,0,0,0),('P02','E7493'):(-1.6,0,0,0),('P04','F7D26'):(0,-2,0,14),('P07','18A483'):(-3,-1,3,1),('P09','8ABB5'):(-3,-1,3,1),('P10','14F8FD'):(-3,-1,3,1)}
def vistas(L,g):
    n=len(L); p=list(range(n))
    def f(i):
        while p[i]!=i: p[i]=p[p[i]]; i=p[i]
        return i
    o=sorted(range(n),key=lambda i:L[i][3][0]); act=[]
    for i in o:
        b=L[i][3]; act=[j for j in act if L[j][3][2]+g>=b[0]]
        for j in act:
            c=L[j][3]
            if c[1]-g<=b[3] and b[1]-g<=c[3]: p[f(i)]=f(j)
        act.append(i)
    r=collections.defaultdict(list)
    for i in range(n): r[f(i)].append(L[i])
    return list(r.values())
def cont(k):
    D=Dwg(k,'extm.txt'); F=json.load(open(rf'{S}\org\{k}\fmt.json')); X,Y=F['X'],F['Y']; o={}; p=rf'{S}\org\{k}\nbm.json'; FX={**(json.load(open(p)) if os.path.exists(p) else {}),**json.load(open(p[:-8]+'tbm.json'))}
    D.E=[(e[0],e[1],e[2],tuple(FX[e[0]]),e[4],e[5]) if e[0] in FX else e for e in D.E]+[(h,ty,la,tuple(FX[h]),'','') for h,ty,la,_ in D.no if h in FX]; D.tit={m[0] for m in D.M if m[1]=='INSERT' and m[5].strip('~') and not D.blk(m[4])}; TIT.update((k,h) for h in D.tit)
    D.E=[(e[0],e[1],e[2],tuple(e[3][i]+CORR[k,e[0]][i%2] for i in range(4)),e[4],e[5]) if (k,e[0]) in CORR else e for e in D.E]
    D.E=[(e[0],e[1],e[2],tuple(e[3][i]+PAD[k,e[0]][i] for i in range(4)),e[4],e[5]) if (k,e[0]) in PAD else e for e in D.E]
    for q in F['P']:
        o[q['c']]=[e for e in D.E if q['x0']<=cen(e[3])[0]-X<=q['x0']+148 and q['y1']<=cen(e[3])[1]-Y<=q['y0']-11.01 and e[2] not in('_LAYSINC','_SUSTENTOS') and not(e[2]=='00-RECUADROS' and e[3][2]-e[3][0]>146) and e[1] not in('XLINE','RAY') and e[3][2]-e[3][0]<147]
    return D,X,Y,F,o
if __name__=='__main__':
    T=collections.defaultdict(list)
    for k in KS:
        D,X,Y,F,o=cont(k)
        for c,L in o.items():
            if not L: print('vacio',k,c); continue
            V=vistas(L,2.0); W=[(round(u[2]-u[0],1),round(u[3]-u[1],1)) for u in map(ubb,V)]; T[c].append((k,len(V),max(w for w,h in W),max(h for w,h in W),round(sum((w+3)*(h+3) for w,h in W))))
    for c in sorted(T): print(c,' '.join(f'{k}:{n}v {w}x{h} A{a}' for k,n,w,h,a in T[c]))
    for k,n in (('P05','05'),('P06','06'),('P07','07'),('P09','09'),('P10','10'),('P11','11')):
        s=open(rf'C:\RUTA\PROYECTO\Puente {n}_.vmx.json',encoding='utf-8-sig',errors='replace').read(); w=set(re.findall(r'"([0-9A-F]{3,7})"',s)); F=json.load(open(rf'{S}\org\{k}\fmt.json'))
        D=Dwg(k,'extm.txt'); print(k,'marcos',[(q['c'],q['h']) for q in F['P'] if q['h'] in w],'titulos',[(q['c'],q['t']) for q in F['P'] if q['t'] in w],'zonas',collections.Counter(re.findall(r'"zona\w*"\s*:\s*("[^"]{0,60}"|null|\{[^}]{0,120})',s,re.I)).most_common(6))

