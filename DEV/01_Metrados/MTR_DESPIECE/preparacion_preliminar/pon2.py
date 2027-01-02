"""pon2.py [-y]: comprueba que los 12 DWG y la plantilla siguen como los deje y no estan abiertos, respalda y reemplaza"""
import os,json,hashlib,shutil,sys
sys.stdout.reconfigure(encoding='utf-8')
S=os.path.dirname(os.path.abspath(__file__)); B=json.load(open(S+r'\nuevo.json',encoding='utf-8')); Q=r'C:\RUTA\PROYECTO'; R=Q+r'\_RESPALDO_antes_bloques_recuadro_20261227'
h=lambda p:hashlib.sha256(open(p,'rb').read()).hexdigest()
B['TPL']=[Q+r'\MTR-PUENTES.dwg',h(rf'{S}\org\TPL\TPL.dwg')]; N=lambda k:rf'{S}\org\{k}\{k}_blk.dwg'; mal=[]
for k,(p,s) in sorted(B.items()):
    d,f=os.path.split(p); lk=[x for x in os.listdir(d) if x.lower().startswith(os.path.splitext(f)[0].lower()) and x.lower().endswith(('.dwl','.dwl2'))]
    if h(p)!=s or lk: mal.append((k,lk,'cambio' if h(p)!=s else ''))
    assert open(N(k),'rb').read(6)==open(p,'rb').read(6),k
    try: open(p,'r+b').close()
    except OSError as e: mal.append((k,'ocupado',str(e)))
print(len(B),'no coincide',mal)
if '-y' in sys.argv and not mal and len(B)==13:
    os.makedirs(R,exist_ok=True)
    for k,(p,s) in sorted(B.items()):
        r=R if k=='TPL' else os.path.join(R,os.path.basename(os.path.dirname(p))); os.makedirs(r,exist_ok=True); q=os.path.join(r,os.path.basename(p)); assert not os.path.exists(q); shutil.copy2(p,q); assert h(q)==s
    shutil.copy2(Q+r'\CONTROL_METRADOS.xlsx',R)
    Z={}
    for k,(p,s) in sorted(B.items()):
        t=p+'.tmp'; shutil.copyfile(N(k),t); assert h(t)==h(N(k)); os.replace(t,p); Z[k]=[p,h(p)]; assert Z[k][1]==h(N(k)); print(k,'puesto',os.path.basename(p),os.path.getsize(p))
    json.dump(Z,open(S+r'\nuevo2.json','w'),indent=1)
