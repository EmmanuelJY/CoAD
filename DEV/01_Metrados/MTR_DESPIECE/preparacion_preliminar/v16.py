"""v16.py: los bloques de contenido lejano se movieron igual que sus vecinos entre el DWG anterior al orden (22 dic) y Pxx_fmt?"""
from verb import *
import shutil,hashlib,exa
R=r'C:\RUTA\PROYECTO\_RESPALDO_antes_orden_sustentos_20261222'
fs=sorted(os.listdir(R)); L=[f for f in fs if f.lower().endswith('.dwg')]; NM=['ES-T1-01','ES-T1-02','ES-T1-03','ES-T1-04','ES-T1-05','ES-T1-06','ES-T1-07','ES-T1-08','ES-T1-09','ES-T1-11','ES-T1-12-02','ES-T1-12 PTE']
if '-e' in sys.argv:
    for k,n in zip(KS,NM):
        f=[x for x in L if x.startswith(n)]; assert len(f)==1,(k,f); shutil.copyfile(os.path.join(R,f[0]),rf'{S}\org\{k}\{k}_pre.dwg')
        t=open(rf'{S}\org\{k}\extm.scr',encoding='cp1252').read().replace('/extm.txt','/extp.txt'); i=t.index('((= ty "INSERT")'); j=t.index('(T (setq x0 1e30',i); t=t[:i]+t[i:j].replace('(r5 ','(r9 ').replace('(strcat','(strcat\n',1)+t[j:]; t=t.replace('(defun r5 (x)','(defun r9 (x) (if (numberp x) (rtos x 2 14) "0"))\n(defun r5 (x)'); assert 'extp.txt' in t
        open(rf'{S}\org\{k}\extp.scr','w',encoding='cp1252').write(t)
    acr.go('extp','FINEXM',KS,6,lambda k:rf'{S}\org\{k}\{k}_pre.dwg')
for k in KS:
    A=Dwg(k,'extp.txt'); B=Dwg(k,[a for a in sys.argv[1:]+['extm'] if a[0]!='-'][0]+'.txt'); J=json.load(open(rf'{S}\org\{k}\blk.json')); X,Y=J['X'],J['Y']; a={e[0]:e for e in A.E}; b={e[0]:e for e in B.E}; I={m[0]:m for m in A.M if m[1]=='INSERT'}; bad=[]; n=0; q=[e for e in A.E if e[2] not in('_LAYSINC','_SUSTENTOS','00-RECUADROS') and e[3][2]-e[3][0]<60 and e[0] in b and e[1]!='INSERT']
    for h,m in I.items():
        if h not in b or h not in a: continue
        r=a[h][3]; x,y=map(float,m[3].split(',')[:2])
        if not A.blk(m[4]) or max(r[0]-x,x-r[2],r[1]-y,y-r[3])<30: continue
        c=cen(b[h][3]); z=0<=c[0]-X<=1184 and -911<=c[1]-Y<=0; mv=lambda h:(round(b[h][3][0]-a[h][3][0],1),round(b[h][3][3]-a[h][3][3],1)); n+=1
        N=sorted((dist(r,e[3]),e[0]) for e in q if abs(e[3][0]-r[0])<70 and abs(e[3][1]-r[1])<70)[:6]
        if not N: bad.append((h,m[2],m[4],'sin vecinos',mv(h),z)) if z else None; continue
        v=collections.Counter(mv(g) for d,g in N if d<=max(1,N[0][0]+.5)); s=mv(h)
        if min(math.hypot(s[0]-w[0],s[1]-w[1]) for w in v)>.3: bad.append((h,m[2],m[4],'d%.1f'%N[0][0],s,v.most_common(2),z,[round(c[0]-X),round(c[1]-Y)]))
    print(k,'lejanos',n,'distintos de sus vecinos',len(bad),bad[:7])

