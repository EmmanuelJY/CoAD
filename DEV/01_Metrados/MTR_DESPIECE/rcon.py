from geo2 import *
import collections
def rd(k):
    E=[]
    for l in open(rf'{S}\org\{k}\con2.txt',encoding='cp1252',errors='replace'):
        a=[q.split('=',1) for q in l.rstrip('\n').split(';') if '=' in q and q.split('=',1)[0].lstrip('-').isdigit()]
        if a: E.append([(int(c),v) for c,v in a])
    return E
def g(e,c,d=None): return next((v for q,v in e if q==c),d)
def pt(v): return tuple(map(float,v.lstrip('@').split(',')))
if __name__=='__main__':
    for k in sys.argv[1:]:
        E=rd(k); print('==',k,len(E),collections.Counter((g(e,0),g(e,8)) for e in E).most_common(40))
        for e in E:
            if g(e,0)=='HATCH':
                P=[pt(v) for c,v in e if c in(10,11) and v[0]=='@']
                b=(min(p[0] for p in P),min(p[1] for p in P),max(p[0] for p in P),max(p[1] for p in P))
                print(g(e,5),g(e,8),'c',g(e,62),g(e,2),'esc',g(e,41),'ang',g(e,52),'n',len(P),'asoc',g(e,71),'paths',g(e,91),[round(q,2) for q in b],'tr',g(e,440))
