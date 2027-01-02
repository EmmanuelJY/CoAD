"""org.py: ordena los sustentos por titulo y partida dentro de _SUSTENTOS (mueve por handle, copia solo lo que falta)"""
from geo2 import *
from cand import nz
METAL={'P01','P03','P04','P08'}; COL={'T':0,'B':148,'S':296,'V':444}
ORD=['T1','B1','B2','B3','B4','S1','S2','S3','S4','S5','S6','V1','V2','V3','V4','V5','V6','V7','V8']
APO={'P01':'1004.A / 1017.A','P03':'1004.C','P08':'1004.A / 1017.A'}
def titulo(g,k,s4):
    m=k in METAL; c='503.C' if m or k=='P12' else '503.A'; lv='LOSA' if m or k=='P12' else 'LOSA Y VIGAS'
    return {'T1':'1002.E  TRAZO, TOPOGRAFÍA Y REPLANTEO','B1':'501.E / 502.A / 205.B  EXCAVACIÓN Y RELLENO PARA ESTRUCTURAS',
    'B2':'503.C / 503.H  CONCRETO DE ESTRIBOS Y SOLADO','B3':'504.A  ACERO DE REFUERZO DE ESTRIBOS',
    'B4':('515.A / 515.B' if k=='P12' else '515.A / 515.B / 515.C')+'  ENCOFRADO DE ESTRIBOS','S1':'1003.A / 1015.A / 1016.A / 1215.A  VIGAS METÁLICAS',
    'S2':f'{c}  CONCRETO DE {lv}' if s4 else f'{c} / '+('515.A / 515.B' if k=='P12' else '515.B')+f'  CONCRETO Y ENCOFRADO DE {lv}',
    'S3':'504.A  ACERO DE REFUERZO DE LOSA' if m or k=='P12' else '504.A / 1010.A  ACERO DE REFUERZO Y POSTENSADO','S4':f'515.B  ENCOFRADO DE {lv}',
    'S5':('503.D' if k=='P01' else '503.C')+' / 503.H / 504.A / 515.A  LOSAS DE APROXIMACIÓN','S6':('503.C' if k=='P01' else '503.D')+' / 504.A / '+('515.B' if k=='P12' else '515.A')+'  MURO NEW JERSEY',
    'V1':'803.C  PLACA INFORMATIVA','V2':'540.C / 1018.A  SUMIDERO Y TUBO' if k=='P12' else '1018.A  SUMIDERO','V3':'417.A / 423.A'+('' if k in('P01','P08') else ' / 1070.A')+'  PAVIMENTO Y VEREDA',
    'V4':'1005.A  JUNTA DE DILATACIÓN','V5':APO.get(k,'1004.B')+'  DISPOSITIVOS DE APOYO','V6':'1007.A  DISPOSITIVOS DE CONTROL SÍSMICO',
    'V7':'1020.B / 1021.A  BARRA Y PERNO DE ANCLAJE' if k=='P12' else '1020.A  BARRA DE ANCLAJE','V8':'1008.A  BARANDA METÁLICA'}[g]
def regla(t,g,k):
    """grupo ajeno al que pertenece una vista por su titulo; None = se queda"""
    if 'MURO NEW JERSEY' in t and ('ENCOF' in t or 'ARMAD' in t): return 'S6'
    if 'JUNTA DE DIL' in t: return 'V4'
    if k=='P04' and g=='V3' and 'PLANTA LOSA DE APROX' in t: return 'V4'
    if k=='P04' and (g=='S2' and re.search('LOSA DE APROX|^SECCION B B$',t) or g=='S3b' and re.search('SECCION (A A|B B)|SECCION LONGIT',t)): return 'S5'
    if 'PERNO DE ANCLAJE' in t or 'EN PARAPETO CON LOSA' in t: return 'V7'
    if 'SISMICO' in t: return 'V6'
    if k=='P11' and g=='B1' and re.search('SECCION TRAN|APOYO EN EST',t): return 'S2'
    if g in('S2','V','V3') and re.search(r'^APOYO EN (ESTRIBO|PLANTA)|NEOP|NEPO|REFUERZO EN ZONA DE APOYO|^CORTE (I I|J J|C C|D D|X X|Y Y)$|DISTRIBUCION DE APOYOS',t): return 'V5'
    if g in('V','V3') and re.search(r'^BARANDA|DETALLE DE BARANDA|^SECCION (2 2|3 3)$',t): return 'V8'
    if k in METAL and g in('S2','S3') and re.search(r'^VIGA EN PLANTA|^ELEVACION DE VIGA|^DIAFRAGMA|RIGIDIZADOR|CONTRAFLECHA|ARRIOSTRE|VIGAS LONGITUD|^DISTRIBU\w+ DE VIGAS|SECCION EN DIAF|^EN APOYO$|^DETALLE [AB]$',t): return 'S1'
    if g=='S3b': return None
    if k in METAL and g=='S3' and t in('SECCION A A','SECCION B B'): return 'S1'
    return None
def copia(t,w,lay,k):
    a=' '.join(t)
    if 'PLACA INF' in a or (t==['CORTE X X'] and lay=='03'): return 'V1'
    if 'SUMIDERO' in a: return 'V2'
    if 'JUNTA DE DIL' in a: return 'V4'
    if 'PERNO DE ANCLAJE' in a: return 'V7'
    if 'NEW JERSEY' in a: return 'S6'
    if re.search('LOSA DE APROX|ENCOFRADO SECCION A A|ARMADURA EN SECCION B B',a): return 'S5'
    if 'SISMICO' in a or (w<2.2 and lay in('13','14') and set(t)<={'SECCION A A','SECCION B B'}): return 'V6'
    if re.search(r'NEOP|APOYO|CORTE (I|J|C|D|X|Y|A|B) ',a) and w<16: return 'V5'
    if 'BARANDA' in a or (w<2 and re.search('SECCION (2 2|3 3)',a)): return 'V8'
    if 'CONTRAFLECHA' in a or 'ARRIOSTRE' in a or 'RIGIDIZ' in a or 'VIGAS LONGIT' in a or 'SECCIONES DE ESTRUCTURA' in a or re.search('DETALLE [AB]$',a): return 'S1' if k in METAL else 'S3'
    if 'ARMADURA EN ELEVACION DE VIGA' in a: return 'S3'
    if 'ARMADURA EN ZAPATA' in a: return 'B3'
    if 'EJE DE DIAFRAGMA' in a: return 'S2'
def dist(a,b): return math.hypot(max(0,a[0]-b[2],b[0]-a[2]),max(0,a[1]-b[3],b[1]-a[3]))
MARG=7
def plan(k):
    D=Dwg(k); X,Y=org(D); rel=lambda b:(b[0]-X,b[1]-Y,b[2]-X,b[3]-Y)
    import aje; quita={e[0] for e in aje.rotulos(k)[3]}|({'100C96'} if k=='P06' else set())
    E=[(e[0],e[1],e[2],rel(e[3]),e[4],e[5]) for e in D.E if e[0] not in quita]
    inz=lambda b:-1<=cen(b)[0]<=1184 and -911<=cen(b)[1]<=6
    capt=[e for e in E if e[1]=='MTEXT' and e[4].strip() in('TRABAJOS PRELIMINARES','SUBESTRUCTURA','SUPERESTRUCTURA','VARIOS') and inz(e[3])]
    R=[e for e in E if e[2]=='00-RECUADROS' and inz(e[3])]
    Z=[e for e in E if inz(e[3]) and e[2] not in('00-RECUADROS','_SUSTENTOS','_LAYSINC') and e not in capt and not e[1].startswith('AECC')]
    # regiones: (grupo, rect, marco)
    def rec(x,y): 
        q=[r for r in R if abs(r[3][0]-x)<.5 and abs(r[3][3]-y)<.6 and r[3][2]-r[3][0]>140]; return q[0]
    reg=[]
    if k=='P02':
        a,b,c,d,e,f,g,h=[rec(*p) for p in((0,-20),(148,-20),(148,-125),(148,-230),(296,-20),(296,-125),(296,-230),(444,-20))]
        reg=[('T1',a[3],a),('B1',b[3],b),('B2',(148,-178,296,-125),c),('B4',(148,-230,296,-178),None),('B3',d[3],d),
             ('S2',(296,-80,444,-15),e),('S5',(296,-125,370,-80),None),('S6',(370,-125,444,-80),None),('S3',(296,-230,395,-120),f),('S5',(395,-230,444,-120),None),
             ('S4',(296,-285,444,-230),g),('S5',(296,-335,444,-285),None),('V3',h[3],h)]
    elif k=='P04':
        q=lambda y:rec(148,y)
        reg=[('T1',rec(0,-20)[3],rec(0,-20)),('B1',q(-20)[3],q(-20)),('B2',q(-125)[3],None),('B2',q(-181.9)[3],None),('B4',q(-202.4)[3],None),('B3',q(-259.3)[3],q(-259.3)),
             ('S2',rec(296,-20)[3],rec(296,-20)),('S3',rec(296,-125)[3],None),('S3',rec(296,-230)[3],rec(296,-230)),('V3',rec(444,-20)[3],rec(444,-20))]
    else:
        for r in R:
            if r[3][2]-r[3][0]<140: continue
            x=round(r[3][0]); t=' '.join(e[4] for e in Z if e[1]=='MTEXT' and e[2]=='00-MTR' and x<=e[3][0]<=x+6 and r[3][3]-9<e[3][3]<=r[3][3]+1).upper()
            g={0:'T1',444:'V'}.get(x) or ('B1' if x==148 and round(r[3][3])==-20 else {(148,'C'):'B2',(148,'A'):'B3',(148,'E'):'B4',(296,'C'):'S2',(296,'A'):'S3',(296,'L'):'S5'}[(x,t.strip()[0])])
            reg.append((g,r[3],r))
    # titulos existentes
    TIT={}
    borr=[]
    for g,rc,fr in reg:
        for e in Z:
            if e[1]=='MTEXT' and e[2]=='00-MTR' and rc[0]<=e[3][0]<=rc[0]+8 and rc[3]-10<e[3][3]<=rc[3]+1 and len(nz(e[4]))>4: (TIT.setdefault(g,e[0]) if g not in TIT else borr.append(e))
    if k=='P02':
        for e in Z:
            if e[1]=='MTEXT' and e[2] in('00-MTR','0') and nz(e[4]) in('ENCOFRADO','MURO NEW JERSEY','ACERO','CONCRETO') and e[0] not in TIT.values():
                g=[g for g,rc,_ in reg if rc[0]<=e[3][0]<=rc[2] and rc[1]<=cen(e[3])[1]<=rc[3]]
                if g and g[0] not in TIT: TIT[g[0]]=e[0]
    libre=[e[0] for e in borr]; usa=set(TIT.values())|set(libre); print('  titulos',k,TIT,'libres',libre)
    asg={}; sets=collections.defaultdict(list); xx=[]
    by=collections.defaultdict(list)
    for e in Z:
        if e[0] in usa: continue
        c=cen(e[3]); i=[n for n,(g,rc,_) in enumerate(reg) if rc[0]<=c[0]<=rc[2] and rc[1]<=c[1]<=rc[3]]
        if not i:
            d=min((dist(e[3],rc),n) for n,(g,rc,_) in enumerate(reg)); i=[d[1]] if d[0]<=(2.5 if k in('P02','P11') else 60) and not(k=='P02' and c[0]>600) else None
        (by[i[0]] if i else xx).append(e)
    extra=collections.defaultdict(list)
    def parte(L,g,gap):
        """devuelve {destino:[obj]}; separa solo cuando hay titulos ajenos"""
        out=collections.defaultdict(list); T=[(regla(nz(e[5].split('~')[0]),g,k),e) for e in L if e[5]]
        dest={t for t,_ in T}
        if len(dest)<=1 or gap<.12:
            d=collections.Counter(t for t,_ in T).most_common(1)[0][0] if T else 'SIN'
            out[d]=[L]; return out
        for G in groups(L,gap):
            for d,q in parte(G,g,gap/1.6).items(): out[d]+=q
        return out
    for n,L in by.items():
        g=reg[n][0]; P=parte(L,'S3b' if k=='P04' and n==8 else g,1.2) if g!='T1' else {None:[L]}
        lab=[(d,G) for d,Q in P.items() if d!='SIN' for G in Q]; sin=P.get('SIN',[])
        lab=[[d,list(G),ubb(G)] for d,G in lab]
        for G in sorted(sin,key=lambda G:-len(G)):
            b=ubb(G); best=min(lab,key=lambda q:dist(b,q[2])) if lab else None
            if best and dist(b,best[2])<=(3 if best[0] else 1e9): best[1].extend(G)
            else: lab.append([None,list(G),b])
        rig=[e for d,G,b in lab if d is None for e in G]
        if g=='V':
            for d,G,b in lab: extra[d or 'V5'].append(G)
        else:
            if rig: sets[g].append((n,rig))
            for d,G,b in lab:
                if d: extra[d].append(G)
    if k=='P04':   # marcos propios de la distribucion original de P04
        for n,(g,rc,fr) in enumerate(reg):
            if g in('B2','B4'):
                m=[r for r in R if all(abs(r[3][i]-rc[i])<.6 for i in range(4))][0]
                for j,(q,L) in enumerate(sets[g]):
                    if q==n: L.append(m)
    # copias
    cop=collections.defaultdict(list); T=[(nz(e[5].split('~')[0]),cen(e[3])) for e in E if e[5]]
    lim=660 if k=='P02' else 1184; ZT=collections.Counter(t for t,p in T if 0<=p[0]<=lim and -911<=p[1]<=0); ZV=collections.Counter(t for t,p in T if 444<=p[0]<=lim and -911<=p[1]<=0)
    seen=[]; F=[e for e in E if not inz(e[3]) and not e[1].startswith('AECC') and e[2] not in('_LAYSINC','_SUSTENTOS','00-RECUADROS')]
    for a in open(rf'{S}\org\{k}\inv.txt',encoding='cp1252',errors='replace'):
        v=a.rstrip('\n').split('|')
        if v[0]!='V' or not v[3]: continue
        cx,cy,w,h=float(v[3])-X,float(v[4])-Y,float(v[5]),float(v[6]); lay=re.sub(r'\D','',v[2][-2:]).zfill(2)
        if w>42 or w<.3 or lay=='02': continue
        t=[q for q,p in T if abs(p[0]-cx)<w/2 and abs(p[1]-cy)<h/2]; t=[q for q in t if len(q)>1]
        if not t or any(abs(cx-a)<.6 and abs(cy-b)<.5 for a,b in seen): continue
        g=copia(t,w,lay,k)
        if not g: continue
        if g=='V6' and set(t)<={'SECCION A A','SECCION B B'}: ok=k not in METAL and k!='P12' and not all(ZV[q] for q in t)
        else: ok=not all(ZT[q] for q in t)
        if k=='P02' and g in('V6','V5') : ok=ok and not all(ZT[q] for q in t)
        if not ok: continue
        win=(cx-w/2,cy-h/2,cx+w/2,cy+h/2)
        L=[e for e in F if win[0]<=cen(e[3])[0]<=win[2] and win[1]<=cen(e[3])[1]<=win[3] and e[3][2]-e[3][0]<=w*1.6 and e[3][3]-e[3][1]<=h*1.6]
        if L: seen.append((cx,cy)); cop[g].append((L,t[:3]))
    # trazo anotado (P03 P07 P09 P10 P11) y perfiles de P11
    A=[e for e in F if e[2]=='00-MTR']
    if k in('P03','P07','P09','P10','P11'):
        for G in groups(A,8 if k!='P11' else 12):
            b=ubb(G); tr=any('m' in e[4] and re.match(r'\{?(\\\w[^;]*;)*A = ',e[4]) for e in G)
            if tr: win=(b[0]-2,b[1]-2,b[2]+2,b[3]+2); g='T1'
            elif k=='P11':
                y=round(b[3]/50); win=(-290.5,-1210.5,-181.5,-1163) if b[3]>-1212 else (-290.5,-1265.5,-181.5,-1218); g='B1'
            else: continue
            if any(q[1]==[str(win)] for q in cop[g]): continue
            L=[e for e in F if win[0]-1<=e[3][0] and e[3][2]<=win[2]+1 and win[1]-1<=e[3][1] and e[3][3]<=win[3]+1]
            cop[g].append((L,[str(win)]))
    # pavimento y vereda: planta y seccion de la losa
    if k not in('P02','P04'):
        L0=[e for n,L in by.items() if reg[n][0]=='S2' for e in L]
        for G in groups(L0,1.0):
            pass
        tt=[(nz(e[5].split('~')[0]),e) for e in L0 if e[5]]
        for pat in(r'^ENCOFRADO DE LOSA EN PLANTA$|^VISTA EN PLANTA$|^VISTA DE LOSA EN PLANTA$',r'^SECCION TRAN\w+( CENTRAL| B B| EN APOYOS ENCOFRADO)?$'):
            c=[e for t,e in tt if re.match(pat,t)]
            if not c: print(k,'sin vista para V3',pat); continue
            c=c[0]; Gs=[(ubb(G),G) for G in groups([e for e in L0 if e[1]!='MTEXT' or e[2]!='00-MTR'],.8)]
            big=[(dist(c[3],b),b,G) for b,G in Gs if len(G)>=15 and b[0]-1<=cen(c[3])[0]<=b[2]+1]
            d,b,G=min(big,key=lambda q:q[0]); G=[e for bb,g2 in Gs if dist(bb,b)<1.5 and bb[0]>=b[0]-3 and bb[2]<=b[2]+3 and bb[1]>=b[1]-3.5 and bb[3]<=b[3]+3 and (len(g2)<15 or g2 is G) for e in g2]
            cop['V3'].append((G,['planta/seccion']))
    # colocar
    mv=[]; cp=[]; marc=[]; tit=[]; G4='S4' in sets
    grs=[g for g in ORD if g in sets or g in extra or g in cop]; ytop=dict.fromkeys('TBSV',-20.0); rep=[]
    fr={}
    for g,rc,f in reg:
        gg='V1' if g=='V' else g
        if f: fr.setdefault(gg,f[0])
    for g in grs:
        x0=COL[g[0]]; y0=ytop[g[0]]; y=y0-MARG; nv=0
        for n,L in sets.get(g,[]):
            b=ubb(L); w=b[2]-b[0]; dx=x0+(4 if w<=140 else (148-w)/2)-b[0]; dy=y-b[3]
            mv.append(([e[0] for e in L],dx,dy)); y=y-(b[3]-b[1])-4; nv+=1
        x=x0+4; h=0
        for G,cc,t in [(G,0,'') for G in extra.get(g,[])]+[(G,1,t) for G,t in cop.get(g,[])]:
            b=ubb(G); w=b[2]-b[0]; q=b[3]-b[1]
            if x+w>x0+145 and x>x0+4: x=x0+4; y-=h+4; h=0
            (cp if cc else mv).append(([e[0] for e in G],x-b[0],y-b[3])); x+=w+5; h=max(h,q); nv+=1
        y-=h+(4 if h else 0)
        H=max(35.0 if g[0]=='V' or g=='S6' else 105.0,y0-y+1); marc.append((g,fr.get(g),x0,y0,x0+148,y0-H)); tit.append((g,TIT.get(g if g!='V1' else 'V') or (libre.pop() if libre else None),x0+2,y0-1.5,titulo(g,k,G4)))
        ytop[g[0]]=y0-H; rep.append((g,titulo(g,k,G4),len(sets.get(g,[])),len(extra.get(g,[])),len(cop.get(g,[])),round(H,1)))
    if xx:
        b=ubb(xx)
        if k=='P02': marc.append(('X',None,b[0]-3,b[3]+10,b[2]+3,b[1]-3)); tit.append(('X',None,b[0]-1,b[3]+8,'SIN CLASIFICAR (POR DEPURAR)'))
        else: mv.append(([e[0] for e in xx],620-b[0],-28-b[3])); marc.append(('X',None,616,-20,max(764,624+b[2]-b[0]),-34-(b[3]-b[1]))); tit.append(('X',None,618,-21.5,'SIN CLASIFICAR (POR DEPURAR)'))
        rep.append(('X','SIN CLASIFICAR',len(xx),0,0,0))
    uso={m[1] for m in marc if m[1]}; sob=[r[0] for r in R if r[0] not in uso and r[0] not in {h for L,_,_ in mv for h in L}]
    return dict(quita=sorted(quita-{'100C96'}),k=k,X=X,Y=Y,mv=mv,cp=cp,marc=marc,tit=tit,rep=rep,sob=[(r[0],[round(v,1) for v in r[3]]) for r in R if r[0] in sob],dup=[e[0] for e in borr],sust=any(e[2]=='_SUSTENTOS' for e in E),bajo=min(ytop.values()))
if __name__=='__main__':
    for k in sys.argv[1:] or KS:
        p=plan(k); json.dump(p,open(rf'{S}\org\{k}\plan.json','w')); H=[h for L,_,_ in p['mv'] for h in L]
        print('==',k,'mueve',len(H),'dup',len(H)-len(set(H)),'copia',sum(len(L) for L,_,_ in p['cp']),'marcos sobrantes',p['sob'],'fondo',round(p['bajo']))
        for r in p['rep']: print('   ',*r)
