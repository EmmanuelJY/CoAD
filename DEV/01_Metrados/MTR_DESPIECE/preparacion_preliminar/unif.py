r"""unif.py: tabla de uniformidad de los 12 sobre Pxx_fmt.dwg: encabezado completo y sustentos 00-MTR por recuadro"""
from cj import *
W=[('T1','trazo'),('B1','exc/rell'),('B2','503'),('B4','515')]
for k in KS:
    D=Dwg(k,'extm.txt'); F=json.load(open(rf'{S}\org\{k}\fmt.json')); X,Y=F['X'],F['Y']; r=[]; bad=[]
    for q in F['P']:
        I=[e for e in D.E if q['x0']-.5<=cen(e[3])[0]-X<=q['x0']+148.5 and q['y1']<=cen(e[3])[1]-Y<=q['y0']+.5]; t=[limp(e[4]) for e in I if e[1] in('TEXT','MTEXT')]
        if not any(s.startswith('GRUPO:') for s in t) or not any(s.startswith('PLANOS:') for s in t) or not any(q['tx'].split()[0] in s for s in t): bad.append(q['c'])
        if q['c'] in dict(W):
            c=collections.Counter(e[1] for e in I if e[2]=='00-MTR'); m=[s for s in t if re.search(r'DESPIECE|515\.[ABC]|EXCAV|RELLENO|AREA|[AÁ]REA',s.upper()) and 'PLANOS' not in s]
            r.append(f"{q['c']}: H{c['HATCH']} PL{c['LWPOLYLINE']} ML{c['MULTILEADER']} D{sum(e[1]=='DIMENSION' and e[2]=='00-MTR' for e in I)} | "+' ; '.join(s[:38].replace('\n',' ') for s in m[1:4]))
    print('==',k,'recuadros',''.join(q['c']+' ' for q in F['P']),'| encabezado incompleto',bad)
    for l in r: print('    ',l)
