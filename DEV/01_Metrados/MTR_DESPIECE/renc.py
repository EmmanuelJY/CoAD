from geo2 import *
import collections
def rd(k,f='enc2.txt'):
    E=[]
    for l in open(rf'{S}\org\{k}\{f}',encoding='cp1252',errors='replace'):
        a=[q.split('=',1) for q in l.rstrip('\n').split(';') if '=' in q and q.split('=',1)[0].lstrip('-').isdigit()]
        if a: E.append([(int(c),v) for c,v in a])
    return E
g=lambda e,c,d=None: next((v for q,v in e if q==c),d)
if __name__=='__main__':
    for k in ['P02','P04','P05','P07','P09','P10','P11']:
        E=rd(k); print('==',k,len(E)); C=collections.Counter()
        for e in E:
            if g(e,8)=='00-MTR':
                t=g(e,0); C[(t,g(e,62),g(e,2) if t=='HATCH' else '',g(e,6),g(e,43) if t=='LWPOLYLINE' else '',g(e,70) if t=='LWPOLYLINE' else '',g(e,370))]+=1
        for q,n in sorted(C.items(),key=str): print('   ',n,q)
        if k in('P07','P11','P02'):
            for e in E:
                if g(e,8)=='00-MTR' and g(e,0) in('MTEXT','TEXT','MULTILEADER'): print('     ',g(e,5),g(e,0),g(e,10),(g(e,304) if g(e,0)=='MULTILEADER' else (g(e,3) or '')+(g(e,1) or ''))[:90])
