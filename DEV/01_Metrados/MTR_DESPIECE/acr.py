import subprocess,sys,time,os
from concurrent.futures import ThreadPoolExecutor
S=os.path.dirname(os.path.abspath(__file__))
def f(a):
    k,scr,tag,dwg=a; t=time.time()
    subprocess.run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',S+r'\acc.ps1','-Dwg',dwg or rf'{S}\org\{k}\{k}.dwg','-Scr',rf'{S}\org\{k}\{scr}.scr','-Log',rf'{S}\org\{k}\{scr}.log','-TimeoutMin',os.environ.get('TM','2')],capture_output=True)
    l=open(rf'{S}\org\{k}\{scr}.log',encoding='utf-8-sig',errors='replace').read(); return k,l.count(tag)-l.count(f'"{tag}"')>0,l.count('; error'),round(time.time()-t)
def go(scr,tag,ks,n=7,dwg=lambda k:None):
    with ThreadPoolExecutor(n) as ex:
        for r in ex.map(f,[(k,scr,tag,dwg(k)) for k in ks]): print(*r,flush=True)
if __name__=='__main__': go(sys.argv[1],sys.argv[2],sys.argv[3:])

