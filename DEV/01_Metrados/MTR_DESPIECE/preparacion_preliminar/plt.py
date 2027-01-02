"""plt.py: objetos de la planta del puente sobre topografia (estructura) -> org\\Pxx\\e_PL.txt y lista"""
from dbox import *
C0={'P01':(635984.75,8607101.69,42),'P08':(648671.5,8589320.26,34),'P12':(663919.35,8584587.5,16)}
def dmp(k):
    cx,cy,r=C0[k]; L=['(setvar "CMDECHO" 0)',f'(setq X0 {cx} Y0 {cy} FD "{S}/org/{k}/e_")'.replace('\\','/'),FN,f'(vol "PL" {cx-r} {cy-r} {cx+r} {cy+r})','(princ "\\nFINPL")','_.QUIT _Y','']
    open(rf'{S}\org\{k}\plt.scr','w').write('\n'.join(L))
if __name__=='__main__':
    if sys.argv[1]=='d':
        for k in C0: dmp(k)
        acr.go('plt','FINPL',list(C0),3)
    for k in C0:
        E=rd(k,'PL'); print('==',k,len(E)); c=collections.Counter()
        for e in E:
            P=[pt(v) for q,v in e if q in(10,11) and v[0]=='@']; n=sum(1 for q,v in e if q in(10,11))
            c[(gv(e,8),gv(e,0),n==len(P))]+=1
        for a,b in sorted(c.items()): print('  ',a,b)
        for e in E:
            if re.search('stribo|losa',gv(e,8),re.I) and gv(e,0) in('LWPOLYLINE','LINE'):
                P=[pt(v) for q,v in e if q in(10,11)]; print(gv(e,5),gv(e,8),gv(e,0),gv(e,70),len(P),[tuple(round(z,2) for z in p) for p in P][:9])
