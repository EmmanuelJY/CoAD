"""zz.py sub ancho suf 'Pxx:nom:x0,y0,x1,y1' ... : plotea ventanas (coords relativas a la zona) y las pasa a PNG"""
from plot import *; from geo2 import *
sub,W,suf=sys.argv[1:4]; J=collections.defaultdict(list); OX={}
def oxy(k):
    if k not in OX:
        p=rf'{S}\org\{k}\oxy.json'
        if os.path.exists(p): OX[k]=json.load(open(p))
        else: OX[k]=org(Dwg(k)); json.dump(OX[k],open(p,'w'))
    return OX[k]
for a in sys.argv[4:]:
    k,n,r=a.split(':'); v=list(map(float,r.split(','))); X,Y=oxy(k); J[k].append((n,X+v[0],Y+v[1],X+v[2],Y+v[3]))
run([((k,w),{'sub':sub,'dwg':rf'{S}\org\{k}\{k}_{suf}.dwg' if suf!='-' else rf'{S}\org\{k}\{k}.dwg'}) for k,w in J.items()],5)
ps=[subprocess.Popen(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',S+r'\pdf2png.ps1','-Dir',rf'{S}\dwg\{k}\{sub}','-Out',rf'{S}\{sub}_{k}.png','-W',W]) for k in J]
[p.wait() for p in ps]
