r"""fmt.py Pxx..: formato uniforme por recuadro (grupo, partidas, planos) sobre Pxx_f0.dwg -> Pxx_fmt.dwg
Franja de encabezado de 11 u reservada arriba de cada recuadro; los dibujos se mueven por handle para empezar debajo."""
from cj import *
from aplica import HEAD,esc
from lam import laminas
import acr
BS=chr(92)*2+'~'
BAN,AIRE,MIN,HV=11.0,3.0,105.0,35.0
GR={'T':'TRABAJOS PRELIMINARES','B':'SUBESTRUCTURA','S':'SUPERESTRUCTURA','V':'VARIOS','G':'GENERAL'}; AB={'T':'PRELIMINARES','B':'SUBESTR.','S':'SUPERESTR.','V':'VARIOS'}
PRE={'P%02d'%i:'ES-T1-%02d'%i for i in range(1,10)}; PRE.update(P10='ES-T1-11',P11='ES-T1-12',P12='ES-T1-12')
_c={'T1':'01 02','B1':'02','B2':'03 05','B4':'03 05','B3':'04 06','V1':'03 05'}
def _m(**q): return {**_c,**q}
_A=_m(S1='07 08 09',S2='10',S4='10',V3='10',S3='11',S5='14',S6='15',V2='10',V4='14',V5='12 13',V6='12 13',V7='14',V8='15')
_B=_m(S2='07 08 09 10 11',S4='07 08 09 10 11',S3='08 09 10 12',S5='15',S6='16',V2='11',V3='11',V4='15',V5='13 14',V6='13 14',V7='15',V8='16')
MAP={'P01':_A,'P03':{**_A,'S6':'15 16','V8':'15 16'},'P04':_A,'P08':_A,'P05':_B,'P06':_B,'P07':_B,
 'P02':_m(S2='07 08 10 11 12',S4='07 08 10 11 12',S3='09 10 11 13',S5='16',S6='17',V2='12',V3='12',V4='16',V5='14 15',V6='14 15',V7='16',V8='17'),
 'P09':_m(S2='07 08 09 10',S4='07 08 09 10',S3='08 09 11',S5='12',S6='15',V2='10',V3='10',V4='12',V5='13 14',V6='13 14',V7='12',V8='15'),
 'P10':_m(S2='07 08 09 10 11',S4='07 08 09 10 11',S3='07 08 09 12',S5='15',S6='16',V2='10',V3='10 11',V4='15',V5='13 14',V6='13 14',V7='15',V8='16'),
 'P11':_m(S2='07 08 09 10',S4='07 08 09 10',S3='07 08 09 11',S5='14',S6='15',V2='10',V3='10',V4='14',V5='12 13',V6='12 13',V7='14',V8='15'),
 'P12':_m(S2='07',S3='08',S5='09',S6='11',V2='07',V3='07',V4='09',V5='10',V7='09 10',V8='11 12')}
NOTA={('P07','06'):'(contenido: acero)',('P08','07'):'(contenido: vigas)',('P08','08'):'(contenido: vigas)',('P08','09'):'(contenido: vigas)',('P09','11'):'(contenido: acero)',('P11','05'):'(contenido: derecho)'}
TITU={('P12','B4'):'515.A / 515.B / 515.C  ENCOFRADO DE ESTRIBOS'}
AIREX={('P04','S1'):9.0}; NOCOMP={('P11','B2'),('P11','B4')}
P4PL=(503,-173,581,-153); P4ED=('FABD3','FABD2'); P4NO=('FCBD7','FCBD8')
P4T={l.split('|')[0]:l.rstrip('\n').split('|')[-1] for l in open(S+r'\org\P04\lyf.txt',encoding='cp1252',errors='replace')}
def clave(t):
    t=t.upper()
    for c,r in(('T1','TRAZO'),('B1','EXCAV'),('B2','CONCRETO DE ESTRIBO'),('B3','ACERO DE REFUERZO DE ESTRIBO'),('B4','ENCOFRADO DE ESTRIBO'),('S1','VIGAS MET'),('S3','ACERO DE REFUERZO (DE LOSA|Y POST)'),('S2','CONCRETO (DE|Y ENCOFRADO DE) LOSA'),('S4','ENCOFRADO DE LOSA'),('S5','APROXIM'),('S6','JERSEY'),('V1','PLACA'),('V2','SUMIDERO'),('V3','PAVIM'),('V4','JUNTA'),('V6','S.SMICO'),('V5','APOYO'),('V7','ANCLAJE'),('V8','BARANDA')):
        if re.search(r,t): return c
def dentro(a,b): return a!=b and a[0]>=b[0]-.1 and a[2]<=b[2]+.1 and a[1]>=b[1]-.1 and a[3]<=b[3]+.1
def plan(k):
    D,X,Y,E=base(k); C=[q for q in cajas(E) if q[0][0]<460]; IN={h for b,h in C if any(dentro(b,c) for c,_ in C)}; C=[q for q in C if q[1] not in IN]
    bor=[] if os.path.exists(rf'{S}\org\{k}\plan.json') else [e[0] for e in aje.rotulos(k)[3]]; sb=set(bor); ch={h for _,h in C}; xl={m[0] for m in D.M if m[1] in('XLINE','RAY')}
    G={h:[] for h in ch}; T={}; av=[]; PM={}
    for e in E:
        if e[0] in sb or e[0] in ch or e[0] in xl or e[2] in('_LAYSINC','_SUSTENTOS') or e[1]=='MTEXT' and limp(e[4]) in CAP: continue
        if e[1].startswith('AECC'): continue
        x,y=cen(e[3])
        if not(-9<=x<=600 and -911<=y<=8): continue
        if k=='P09' and 386<=x<=445.2 and -238.6<=y<=-204.05: y=-215.0   # vistas del marco verde COPIA DIAFRAGMAS: recuadro de acero
        if k=='P09' and 296<x<444 and -94.4<=y<=-69.4 and e[2]!='00-RECUADROS': e=(e[0],e[1],e[2],(e[3][0]+2,e[3][1]-75.5,e[3][2]+2,e[3][3]-75.5),e[4],e[5]); PM[e[0]]=(2.0,-75.5); y-=75.5
        q=min(C,key=lambda q:max(q[0][0]-x,x-q[0][2],0)+max(q[0][1]-y,y-q[0][3],0)); b,h=q; d=max(b[0]-x,x-b[2],0)+max(b[1]-y,y-b[3],0)
        if d>14: av.append(('LEJOS',e[0],e[1],[round(v) for v in e[3]])); continue
        if e[1]=='MTEXT' and e[2]=='00-MTR' and e[3][0]<b[0]+8 and e[3][3]>b[3]-10 and clave(limp(e[4])): T[h]=e; continue
        G[h].append(e)
    P=[]
    for i in range(4):
        L=[q for q in C if round(q[0][0]/148)==i]; y=-20.0; x0=148.0*i
        for b,h in L:
            t=T.get(h); tx=re.sub(r'\s{2,}','  ',limp(t[4])) if t else ''; c=clave(tx)
            if not c: av.append(('SIN TITULO',h,b)); continue
            tx=TITU.get((k,c),tx); N=G[h]; u=ubb([e for e in N if e[0] not in IN]); ni=[e for e in N if e[0] in IN or e[0]=='E341B']; I=sorted([e for e in N if e not in ni],key=lambda e:-e[3][3]); st=[]
            for e in I:
                if st and e[3][3]>=st[-1][1]-8: st[-1][0].append(e); st[-1][1]=min(st[-1][1],e[3][1])
                else: st.append([[e],e[3][1],e[3][3]])
            dx=0.0; ext=6.0 if ni else 0.0
            if u and u[0]<x0+3-(2 if ni else 0): dx=x0+3-u[0]
            if u and u[2]+dx>x0+145+(2 if ni else 0): dx=min(dx,max(x0+145-u[2],x0+3-u[0])) if u[2]-u[0]<=142 else x0+74-(u[0]+u[2])/2
            if u and u[2]-u[0]>142: av.append(('ANCHO',c,round(u[2]-u[0],1),[(e[0],e[1]) for e in N if e[3][0]<u[0]+1 or e[3][2]>u[2]-1][:4]))
            yy=y-BAN-AIRE-ext/2-AIREX.get((k,c),0); mv=[]; DY={}
            for n,(l,lo,hi) in enumerate(st): mv.append(([e[0] for e in l],dx,yy-hi)); DY.update({e[0]:yy-hi for e in l}); yy-=hi-lo; yy-=(lo-st[n+1][2] if (k,c) in NOCOMP else 6.0) if n<len(st)-1 else 0
            if (k,c)==('P11','B1'): # relleno estaba arriba: excavacion primero, como en los demas
                md=(u[1]+u[3])/2; A1=[e for e in I if cen(e[3])[1]>md]; B1=[e for e in I if cen(e[3])[1]<=md]; dd=ubb(A1)[3]-ubb(B1)[3]; d0=mv[0][2]
                if len(mv)==1: mv=[([e[0] for e in A1],dx,d0-dd),([e[0] for e in B1],dx,d0+dd)]; print('   P11 B1 intercambio',len(A1),len(B1),round(dd,2),[round(v,1) for v in ubb(A1)],[round(v,1) for v in ubb(B1)])
            inn=[]
            for z in sorted([e for e in ni if e[0] in IN],key=lambda e:-e[3][3]):
                w=[e for e in I if z[3][1]<=cen(e[3])[1]<=z[3][3]]; hi=max(e[3][3]+DY[e[0]] for e in w); lo=min(e[3][1]+DY[e[0]] for e in w); inn.append((z[0],lo-2.5,hi+2.5))
            if PM:
                w=[]
                for L_,a,b_ in mv:
                    p=[h_ for h_ in L_ if h_ in PM]; w.append(([h_ for h_ in L_ if h_ not in PM],a,b_)); w.append((p,a+PM[p[0]][0],b_+PM[p[0]][1])) if p else None
                mv=[q_ for q_ in w if q_[0]]
            cp=[]
            if (k,c)==('P04','S2'):
                pl=[e for e in E if P4PL[0]<=e[3][0] and e[3][2]<=P4PL[2] and P4PL[1]<=e[3][1] and e[3][3]<=P4PL[3] and e[2] not in('00-RECUADROS','_SUSTENTOS') and e[0] not in P4NO and not(e[1]=='MULTILEADER' and 'M2' in P4T.get(e[0],e[4]))]; w=ubb(pl); tx_,ty_=x0+48-w[0],y-BAN-AIRE-w[3]
                cp=[([e[0] for e in pl],tx_,ty_),(list(P4ED),tx_+55.57409,ty_-48.90532)]; print('   P04 S2 copia planta',len(pl),[round(v,1) for v in w])
            if (k,c) in NOCOMP: yy-=5
            fin=min(yy-4-ext/2,y-(MIN if c[0] in'TBS' and c!='S6' else HV)); P.append(dict(c=c,h=h,b=b,t=t[0],tx=tx,x0=x0,y0=y,y1=fin,mv=mv,n=len(N),inn=inn,cp=cp,div=[e[0] for e in ni if e[0]=='E341B'])); y=fin
        if i==0:
            La=[]; TT=laminas(k); inv=collections.defaultdict(set)
            for q in P: pass
            La=sorted({n[-2:] for n in TT if re.fullmatch(r'(.*\D)?\d\d',n)}-{'00'}); P.append(dict(c='T2',h=None,x0=0.0,y0=y,y1=y-BAN-7-3.0*len(La)-(3.0 if k=='P11' else 0)-2,tx='CUADRO DE PLANOS DEL PUENTE',t=None,mv=[],n=0,inn=[],cp=[],div=[],la=La))
    return D,X,Y,P,bor,av
def nombre(k,n):
    for q,v in laminas(k).items():
        if q[-2:]==n:
            for h,t in v:
                t=re.sub(r'\\[A-Za-z][^;]*;|[{}]','',t).strip()
                if h>=4.4 and re.search('[A-Z]{4}',t) and not re.search(r'MODEL|^PUENTE|ES-\s*T1|\d [EN]$',t.upper()): return t
    return 'VISTA GENERAL' if n=='02' else '?'
def txt(x,y,h,s): return f'(entmake (list (cons 0 "TEXT") (cons 8 "00-MTR") (list 10 {x:.4f} {y:.4f} 0.0) (cons 40 {h}) (cons 7 "Standard") (cons 1 "{esc(s)}")))'
def lin(l,x0,y,x1): return f'(entmake (list (cons 0 "LINE") (cons 8 "{l}") (list 10 {x0:.4f} {y:.4f} 0.0) (list 11 {x1:.4f} {y:.4f} 0.0)))'
TI='''(defun tit (h x y s / e) (if h (progn (setq e (vl-remove-if '(lambda (q) (member (car q) '(3 41 71 7))) (entget (handent h)))) (setq e (subst (cons 1 s) (assoc 1 e) e) e (subst (list 10 x y 0.0) (assoc 10 e) e) e (subst (cons 40 2.5) (assoc 40 e) e)) (entmod (append e (list (cons 41 144.0) (cons 71 1) (cons 7 "Standard"))))) (entmake (list '(0 . "MTEXT") '(100 . "AcDbEntity") '(8 . "00-MTR") '(100 . "AcDbMText") (list 10 x y 0.0) '(40 . 2.5) '(41 . 144.0) '(71 . 1) '(72 . 5) (cons 1 s) '(7 . "Standard")))) (setq e (if h (handent h) (entlast))) (ssadd e bl) (princ (strcat "\\nTITULO|" (cdr (assoc 5 (entget e))))))'''
def gen(k):
    D,X,Y,P,bor,av=plan(k); o=[HEAD.rstrip(),TI,'(setq bl (ssadd) cc (getvar "CECOLOR") cl (getvar "CELTYPE") cw (getvar "CELWEIGHT"))','(setvar "CECOLOR" "BYLAYER")','(setvar "CELTYPE" "BYLAYER")','(setvar "CELWEIGHT" -1)']
    def sel(L,v='ss'):
        o.append(f'(setq {v} (ssadd))') if v=='ss' else None
        for i in range(0,len(L),20): o.append(f"(foreach h '("+' '.join(f'"{h}"' for h in L[i:i+20])+f') (if (setq e (handent h)) (ssadd e {v}) (princ (strcat "\\nNOHAY|" h))))')
    sel(bor); o.append('(repeat (setq i (sslength ss)) (entdel (ssname ss (setq i (1- i)))))'); M=MAP[k]; US=collections.defaultdict(set)
    for q in P:
        for n in M.get(q['c'],'').split(): US[n].add(q['c'][0])
    for q in P:
        for L,dx,dy in q['cp']:
            sel(L); o+=['(setq u (entlast))',f'(command "_.COPY" ss "" (list 0.0 0.0 0.0) (list {dx:.6f} {dy:.6f} 0.0))','(while (setq u (entnext u)) (if (not (member (cdr (assoc 0 (entget u))) (list "VERTEX" "SEQEND" "ATTRIB"))) (princ (strcat "\\nCOPIA|" (cdr (assoc 5 (entget u)))))))']
    for q in P:
        for L,dx,dy in q['mv']:
            if abs(dx)<1e-4 and abs(dy)<1e-4: continue
            sel(L); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {dx:.6f} {dy:.6f} 0.0))')
    for q in P:
        x,y=X+q['x0'],Y+q['y0']; h=f'"{q["h"]}"' if q['h'] else 'nil'; t=f'"{q["t"]}"' if q['t'] else 'nil'
        o.append(f'(rc {h} "00-RECUADROS" {x:.6f} {Y+q["y1"]:.6f} {x+148:.6f} {y:.6f})'); o.append(f'(ssadd (if {h} (handent {h}) (entlast)) bl)' if q['h'] else '(ssadd (entlast) bl)')
        for h2,lo,hi in q['inn']: o.append(f'(rc "{h2}" "00-RECUADROS" {x+1.5:.6f} {Y+lo:.6f} {x+146.5:.6f} {Y+hi:.6f})')
        if q['div']:
            v=f'(list (list 10 {x+74:.6f} {Y+q["inn"][0][2]:.6f}) (list 10 {x+74:.6f} {Y+q["inn"][-1][1]:.6f}))'; o+=[f'(setq e (entget (handent "E341B")) n 0 v {v})',"(setq r (mapcar '(lambda (q) (cond ((= (car q) 10) (car v)) ((= (car q) 11) (cons 11 (cdr (cadr v)))) (q))) e))",'(entmod r)']
        o.append(lin('00-RECUADROS',x,y-BAN,x+148)); o.append(txt(x+2,y-2.7,1.5,'GRUPO: '+GR['G' if q['c']=='T2' else q['c'][0]])); o.append(f'(tit {t} {x+2:.4f} {y-3.6:.4f} "{esc(q["tx"]).replace(" ",BS) if k=="P02" and q["t"] else esc(q["tx"])}")')
        if q['c']=='T2':
            La=q['la']; o.append(txt(x+2,y-9.6,1.6,f'PLANOS: {PRE[k]}-{La[0]} A {PRE[k]}-{La[-1]}')); yy=y-BAN-4
            for a,s in((4,'CÓDIGO'),(32,'NOMBRE DEL PLANO'),(104,'USADO EN')): o.append(txt(x+a,yy,1.6,s))
            o.append(lin('00-MTR',x+3,yy-1.2,x+145))
            for n in(['01','02'] if k=='P11' else [])+La:
                yy-=3.0 if not(k=='P11' and n=='02') else 0
                if k=='P11' and n=='02': continue
                if k=='P11' and n=='01': o+=[txt(x+4,yy-.6,1.6,f'{PRE[k]}-01 / 02'),txt(x+32,yy-.6,1.6,'PLANO TOPOGRAFICO / VISTA GENERAL (otro DWG)'),txt(x+104,yy-.6,1.6,' / '.join(AB[g] for g in'TBSV' if g in US['01']|US['02']))]; continue
                o+=[txt(x+4,yy-.6,1.6,f'{PRE[k]}-{n}'),txt(x+32,yy-.6,1.6,(nombre(k,n)+' '+NOTA.get((k,n),'')).strip()),txt(x+104,yy-.6,1.6,' / '.join(AB[g] for g in'TBSV' if g in US[n]) or '-')]
        else: o.append(txt(x+2,y-9.6,1.6,'PLANOS: '+', '.join(f'{PRE[k]}-{n}' for n in M[q['c']].split())))
    ly=[l.rstrip('\n').split('|') for l in open(rf'{S}\org\{k}\lyf.txt',encoding='cp1252',errors='replace')]; pr={'P08':'3','P10':'6'}.get(k)
    sel([l[0] for l in ly if l[0] not in set(bor) and (l[2] in('00-RECUADROS','_SUSTENTOS') or l[2]=='00-MTR' and (l[3]=='250' or l[1] in('MTEXT','MULTILEADER') and l[3] in('0','7',pr)))],'bl')
    if pr: o+=['(setq ms (ssget "_X" (list (cons 0 "MULTILEADER") (cons 8 "00-MTR"))) i 0 n 0)',f'(repeat (sslength ms) (setq e (entget (ssname ms i)) i (1+ i)) (if (assoc 304 e) (progn (setq g (mapcar (quote (lambda (q) (if (and (member (car q) (quote (90 92))) (= (cdr q) {-1023410176+int(pr)})) (cons (car q) -1073741824) q))) e)) (if (and (not (equal g e)) (entmod g)) (setq n (1+ n))))))','(princ (strcat "\\nDIRECTRICES " (itoa n)))']
    o+=['(command "_.CHPROP" bl "" "_C" "_BYLAYER" "")','(setvar "CECOLOR" cc)','(setvar "CELTYPE" cl)','(setvar "CELWEIGHT" cw)','(foreach q lk (setly (car q) (cdr q)))','_.TILEMODE 1',f'_.SAVEAS 2018 "{S}\\org\\{k}\\{k}_fmt.dwg"','(princ "\\nFINFMT")','_.QUIT _Y','']
    open(rf'{S}\org\{k}\fmt.scr','w',encoding='cp1252').write('\n'.join(o)); json.dump(dict(X=X,Y=Y,bor=bor,P=P),open(rf'{S}\org\{k}\fmt.json','w'))
    print('==',k,[(q['c'],q['n'],round(q['y0']),round(q['y1']),len(q['mv'])) for q in P]); print('   avisos',av)
if __name__=='__main__':
    a=sys.argv[1:]; ks=[q for q in a if q!='-n'] or KS
    for k in ks:
        gen(k); f=rf'{S}\org\{k}\{k}_fmt.dwg'
        if os.path.exists(f): os.remove(f)
    if '-n' not in a:
        acr.go('fmt','FINFMT',ks,4,lambda k:rf'{S}\org\{k}\{k}_f0.dwg')
        for k in ks: t=open(rf'{S}\org\{k}\fmt.log',encoding='utf-8-sig',errors='replace').read(); print(k,'nohay',len(re.findall(r'^NOHAY\|',t,re.M)),'titulos',len(re.findall(r'^TITULO\|',t,re.M)),os.path.exists(rf'{S}\org\{k}\{k}_fmt.dwg'))
