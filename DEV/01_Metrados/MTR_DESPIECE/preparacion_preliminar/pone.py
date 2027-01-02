import os,json,hashlib,shutil,sys
sys.stdout.reconfigure(encoding='utf-8')
S=os.path.dirname(os.path.abspath(__file__)); B=json.load(open(S+r'\base.json',encoding='utf-8')); R=r'C:\RUTA\PROYECTO\_RESPALDO_antes_formato_recuadros_20261227'
h=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()
mal=[]
for k,(p,s) in sorted(B.items()):
    d,f=os.path.split(p); lk=[x for x in os.listdir(d) if x.lower().startswith(os.path.splitext(f)[0].lower()) and x.lower().endswith(('.dwl','.dwl2'))]
    if h(p)!=s or lk: mal.append((k,lk,'cambio' if h(p)!=s else ''))
    n=rf'{S}\org\{k}\{k}_fmt.dwg'; assert open(n,'rb').read(6)==open(p,'rb').read(6) or print(k,'version',open(n,'rb').read(6),open(p,'rb').read(6)) is None
print('no coincide',mal)
if '-y' in sys.argv and not mal and len(B)==12:
    os.makedirs(R,exist_ok=True)
    for k,(p,s) in sorted(B.items()):
        d,f=os.path.split(p); r=os.path.join(R,os.path.basename(d)); os.makedirs(r,exist_ok=True); q=os.path.join(r,f); assert not os.path.exists(q); shutil.copy2(p,q); assert h(q)==s
    N={}
    for k,(p,s) in sorted(B.items()):
        n=rf'{S}\org\{k}\{k}_fmt.dwg'; t=p+'.tmp'; shutil.copyfile(n,t); assert h(t)==h(n); os.replace(t,p); N[k]=[p,h(p)]; assert N[k][1]==h(n); print(k,'puesto',os.path.basename(p),os.path.getsize(p))
    json.dump(N,open(S+r'\nuevo.json','w'),indent=1)
