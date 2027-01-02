"""lam.py: por lamina: codigo y titulo del membrete, y titulos de vista que muestran sus ventanas"""
from geo2 import *
from cand import nz
def laminas(k):
    T=collections.defaultdict(list)
    for l in open(rf'{S}\org\{k}\lay.txt',encoding='cp1252',errors='replace'):
        a=l.rstrip('\n').split('|')
        if a[0]=='T': T[a[1]].append((float(a[4]),a[5].strip()))
        if a[0]=='A': T[a[1]].append((0,a[4].strip()))
    return T
def vistas(k):
    D=Dwg(k); X,Y=org(D); P=[(nz(e[5].split('~')[0]),cen(e[3])) for e in D.E if e[5]]; o=collections.defaultdict(list)
    for a in open(rf'{S}\org\{k}\inv.txt',encoding='cp1252',errors='replace'):
        v=a.rstrip('\n').split('|')
        if v[0]!='V' or not v[3]: continue
        cx,cy,w,h=map(float,v[3:7])
        if w>300: continue
        o[v[2]]+=sorted({q for q,p in P if abs(p[0]-cx)<w/2 and abs(p[1]-cy)<h/2 and len(q)>3})
    return o
if __name__=='__main__':
    for k in sys.argv[1:] or KS:
        T=laminas(k); V=vistas(k); print('=====',k)
        for n in sorted(T):
            big=[t for h,t in T[n] if h>=4.4][:5]
            if n.upper().startswith('NO') or len(n)>4: print(n,sorted(t for h,t in T[n] if h>=5)[:45])
            else: print(n,big,'|',[q for q in V.get(n,[]) if not q.startswith('ESCALA')][:14])
