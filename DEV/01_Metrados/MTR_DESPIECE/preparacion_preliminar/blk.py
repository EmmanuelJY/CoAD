r"""blk.py [-n] Pxx..: cambia los recuadros por bloques MTR-REC-A* con atributos (GRUPO, PARTIDAS, PLANOS) sobre Pxx_fmt.dwg -> Pxx_blk.dwg
Las vistas se acercan entre si moviendo por handle; nada se gira ni se escala."""
from pk import *
from aplica import HEAD
from fmt import MAP,PRE,GR,AB,NOTA,nombre
import acr
ALL={'A3':(420,297),'A4':(297,210),**SZ}; TH={'A10':(.7,.9,.7),'A9':(.8,1.1,.8),'A8':(1.0,1.5,1.0),'A7':(1.3,2.0,1.3)}   # alturas grupo, partidas, planos
DEF=dict(T1='A7',T2='A8',B1='A6',B2='A7',B3='A7',B4='A7',S1='A7',S2='A8',S3='A7',S4='A9',S5='A9',S6='A10',V1='A10',V2='A10',V3='A9',V4='A10',V5='A10',V6='A10',V7='A10',V8='A10')
AN,SEP,PIT,Y0=213.0,3.0,230.0,-20.0
QUI={'P06':['100C96']}
def medidas(s): return ALL[s]+(HD.get(s,11.0),)+TH.get(s,(1.5,2.5,1.6))
def lt(t):
    """cadena LISP con los no ASCII por (chr n)"""
    p=re.split(r'([^\x20-\x7e])',t); a=[f'"{q}"' if ord(q[0])<128 else f'(chr {ord(q)})' for q in p if q]; return '(strcat '+' '.join(a)+')' if len(a)>1 else (a[0] if a else '""')
def pos(s):
    w,h,hd,a,b,c=medidas(s); return (max(1.0,min(2.0,w*.014+.6)),[(a,-hd*.245),(b,-hd*.555),(c,-hd*.873)])
def bloques():
    o=[]
    for s in ALL:
        w,h,hd,a,b,c=medidas(s); x,F=pos(s)
        o.append(f'(if (not (tblsearch "BLOCK" "MTR-REC-{s}")) (progn (entmake (list (cons 0 "BLOCK") (cons 2 "MTR-REC-{s}") (cons 70 2) (list 10 0.0 0.0 0.0) (cons 8 "0")))')
        o.append(f'(entmake (list (cons 0 "LWPOLYLINE") (cons 100 "AcDbEntity") (cons 8 "00-RECUADROS") (cons 100 "AcDbPolyline") (cons 90 4) (cons 70 1) (list 10 0.0 0.0) (list 10 {w}.0 0.0) (list 10 {w}.0 -{h}.0) (list 10 0.0 -{h}.0)))')
        o.append(f'(entmake (list (cons 0 "LINE") (cons 8 "00-RECUADROS") (list 10 0.0 -{hd} 0.0) (list 11 {w}.0 -{hd} 0.0)))')
        for (t,p,v),(hh,y) in zip((('GRUPO','Grupo','GRUPO: '),('PARTIDAS','Codigos de partida y nombre','CODIGO  NOMBRE'),('PLANOS','Codigos de plano','PLANOS: ')),F): o.append(f'(entmake (list (cons 0 "ATTDEF") (cons 8 "00-MTR") (list 10 {x:.3f} {y:.3f} 0.0) (cons 40 {hh}) (cons 1 "{v}") (cons 3 "{p}") (cons 2 "{t}") (cons 70 0) (cons 7 "Standard")))')
        o.append('(entmake (list (cons 0 "ENDBLK") (cons 8 "0")))))')
    return o
def ins(s,X,Y,v):
    x,F=pos(s); o=[f'(entmake (list (cons 0 "INSERT") (cons 8 "00-RECUADROS") (cons 66 1) (cons 2 "MTR-REC-{s}") (list 10 {X:.6f} {Y:.6f} 0.0)))']
    for t,(hh,y),z in zip(('GRUPO','PARTIDAS','PLANOS'),F,v): o.append(f'(entmake (list (cons 0 "ATTRIB") (cons 8 "00-MTR") (list 10 {X+x:.6f} {Y+y:.6f} 0.0) (cons 40 {hh}) (cons 1 {lt(z)}) (cons 2 "{t}") (cons 70 0) (cons 7 "Standard")))')
    return o+['(entmake (list (cons 0 "SEQEND") (cons 8 "0")))','(princ (strcat "\\nBLOQUE|" (cdr (assoc 5 (entget (entlast))))))']
def tex(x,y,h,s): return f'(entmake (list (cons 0 "TEXT") (cons 8 "00-MTR") (list 10 {x:.4f} {y:.4f} 0.0) (cons 40 {h}) (cons 7 "Standard") (cons 1 {lt(s)})))'
def filas(L):
    """L=[(clave,tamaño)] -> {clave:(x,y)} dentro del grupo"""
    x=0.0; y=Y0; h=0.0; o={}
    for c,s in L:
        w,q=ALL[s]
        if x and x+w>AN+.01: y-=h+SEP; x=h=0.0
        o[c]=(x,y); x+=w+SEP; h=max(h,q)
    return o,y-h
SETV=['(setvar "CECOLOR" "BYLAYER")','(setvar "CELTYPE" "BYLAYER")','(setvar "CELWEIGHT" -1)']
def sel(o,L):
    o.append('(setq ss (ssadd))')
    for i in range(0,len(L),20): o.append("(foreach h '("+' '.join(f'"{h}"' for h in L[i:i+20])+') (if (setq e (handent h)) (ssadd e ss) (princ (strcat "\\nNOHAY|" h))))')
def gen(k):
    TIT.clear(); D,X,Y,F,oo=cont(k); P={q['c']:q for q in F['P']}; IN={e[0] for L in oo.values() for e in L}; bo=[]; qu=list(QUI.get(k,[])); cap={}
    for h,ty,la,b,t,at in D.E:
        x,y=cen(b)[0]-X,cen(b)[1]-Y
        if h in IN or la in('_LAYSINC','_SUSTENTOS') or not(0<=x<=1184 and -911<=y<=0): continue
        if limp(t) in CAP and y>-24: cap[limp(t)]=(h,x); continue
        if x>592.5: qu.append(h); continue
        q=next((q for q in P.values() if q['x0']<=x<=q['x0']+148 and q['y1']<=y<=q['y0']),None); assert q,(k,h)
        if ty in('XLINE','RAY'): continue
        assert la in('00-MTR','00-RECUADROS') and ty in('TEXT','MTEXT','LINE','LWPOLYLINE'),(k,h,ty,la); bo.append(h)
    bo+=[e[0] for e in oo.pop('T2')]; qv=[]
    if k=='P09':
        V=hojas(oo['T1']); v=next(v for v in V if v[0][3]-Y>-60); qv=[e[0] for e in v[1]]; oo['T1']=[e for e in oo['T1'] if e[0] not in set(qv)]
    qu+=qv; R={}; TA={}
    for c,L in oo.items():
        V=hojas(L); i=ORD.index(DEF[c]); s,t=next((s,cabe(V,s,m,c)) for s in ORD[i:] for m in(False,True) if cabe(V,s,m,c)); TA[c]=s; R[c]=t
    TA['T2']=DEF['T2']; n0=lambda c:list(DEF).index(c); mv=[]; PO={}; fin={}
    for g,i in zip('TBSV',range(4)):
        L=sorted([c for c in TA if c[0]==g],key=n0); p,y=filas([(c,TA[c]) for c in L]); fin[g]=y
        for c,(x,yy) in p.items(): PO[c]=(x+PIT*i,yy)
    J=dict(X=X,Y=Y,P=[]); m=MAP[k]; US=collections.defaultdict(set)
    for c in P:
        for n in m.get(c,'').split(): US[n].add(c[0])
    o=[HEAD.rstrip(),'(setq cc (getvar "CECOLOR") cl (getvar "CELTYPE") cw (getvar "CELWEIGHT"))',*SETV]
    sel(o,bo+qu); o.append('(repeat (setq i (sslength ss)) (entdel (ssname ss (setq i (1- i)))))')
    for (kk,h),(dx,dy) in CORR.items():
        if kk==k: assert h in IN and h not in qu; sel(o,[h]); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {dx} {dy} 0.0))')
    for c,(met,(w,h,l)) in R.items():
        s=TA[c]; x,y=PO[c]; g=MG[s]
        if c in('B2','B4') and met=='fl': print('   ',k,c,[(lado(v),round(vx),round(vy)) for v,vx,vy in l])
        for v,vx,vy in l:
            dx=X+x+g+vx-v[0][0]; dy=Y+y-HD[s]-g+.2+vy-v[0][3]
            if abs(dx)+abs(dy)>1e-4: sel(o,[e[0] for e in v[1]]); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {dx:.6f} {dy:.6f} 0.0))')
        J['P'].append(dict(c=c,s=s,x=x,y=y,met=met,n=sum(len(v[1]) for v,_,_ in l)))
    for i,g in enumerate(CAP): h,x=cap[g]; sel(o,[h]); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {(PIT-148)*i:.6f} 0.0 0.0))')
    o+=bloques()
    for c,s in TA.items():
        if c=='T2': continue
        o+=ins(s,X+PO[c][0],Y+PO[c][1],['GRUPO: '+GR[c[0]],P[c]['tx'],'PLANOS: '+', '.join(f'{PRE[k]}-{n}' for n in m[c].split())])
    La=P['T2']['la']; x,y=PO['T2'][0]+X,PO['T2'][1]+Y; o+=ins(TA['T2'],x,y,['GRUPO: GENERAL','CUADRO DE PLANOS DEL PUENTE',f'PLANOS: {PRE[k]}-{La[0]} A {PRE[k]}-{La[-1]}'])
    yy=y-10; cx=(2,15,54); o+=[tex(x+a,yy,1.0,s) for a,s in zip(cx,('CÓDIGO','NOMBRE DEL PLANO','USADO EN'))]; o.append(f'(entmake (list (cons 0 "LINE") (cons 8 "00-MTR") (list 10 {x+1.5:.4f} {yy-.7:.4f} 0.0) (list 11 {x+72.5:.4f} {yy-.7:.4f} 0.0)))')
    fl=([(PRE[k]+'-01 / 02','PLANO TOPOGRAFICO / VISTA GENERAL (otro DWG)',US['01']|US['02'])] if k=='P11' else [])+[(f'{PRE[k]}-{n}',(nombre(k,n)+' '+NOTA.get((k,n),'')).strip(),US[n]) for n in La]
    yy-=.4
    for a,b,u in fl:
        yy-=2.15; q=' / '.join(AB[g] for g in 'TBSV' if g in u) or '-'; o+=[tex(x+cx[0],yy,1.0,a),tex(x+cx[1],yy,1.0,b),tex(x+cx[2],yy,1.0,q)]
        if len(b)*.78>38 or len(q)*.78>19: print('   largo',k,a,b,q)
    J['P'].append(dict(c='T2',s=TA['T2'],x=PO['T2'][0],y=PO['T2'][1],met='',n=0)); J.update(bo=bo,qu=qu,qv=qv)
    o+=['(setvar "CECOLOR" cc)','(setvar "CELTYPE" cl)','(setvar "CELWEIGHT" cw)','(foreach q lk (setly (car q) (cdr q)))','_.TILEMODE 1',f'_.SAVEAS 2018 "{S}\\org\\{k}\\{k}_blk.dwg"','(princ "\\nFINBLK")','_.QUIT _Y','']
    assert max(map(len,o))<2000; t='\n'.join(o); assert t.isascii(); open(rf'{S}\org\{k}\blk.scr','w').write(t); json.dump(J,open(rf'{S}\org\{k}\blk.json','w'))
    print('==',k,'borra',len(bo),'limpia',len(qu),'fin',{g:round(v) for g,v in fin.items()},' '.join(f"{q['c']}:{q['s']}{'*' if q['s']!=DEF[q['c']] else ''}{q['met']}" for q in J['P']))
if __name__=='__main__':
    ks=[a for a in sys.argv[1:] if a!='-n'] or KS
    for k in ks: gen(k)
    if '-n' not in sys.argv:
        for k in ks:
            f=rf'{S}\org\{k}\{k}_blk.dwg'
            if os.path.exists(f): os.remove(f)
        acr.go('blk','FINBLK',ks,5,lambda k:rf'{S}\org\{k}\{k}_fmt.dwg')
        for k in ks: t=open(rf'{S}\org\{k}\blk.log',encoding='utf-8-sig',errors='replace').read(); print(k,'nohay',len(re.findall(r'^NOHAY\|',t,re.M)),'bloques',len(re.findall(r'^BLOQUE\|',t,re.M)),os.path.exists(rf'{S}\org\{k}\{k}_blk.dwg'))
