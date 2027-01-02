"""somap.py: reemplaza el sombreado de concreto de estribos y actualiza etiquetas y tabla en una copia (org\\Pxx\\Pxx_som.dwg)"""
from som import *
import acr
#        pantalla  estribo   parapeto  aleros               tabla    y de rotulos (frontal, laterales)
LAB={'P07':{'EI':('182CD0','182CDB','182CE4',['182CEC'],'182CED',-132.15,-133.1),'ED':('182F60','182F6B','182F74',['182F7C'],'182F7D',-132.1,-133.1)},
 'P09':{'EI':('83E98','83EA3','83EAC',['83EB4','83EBC'],'83EBD',-134.0,-135.0),'ED':('841AC','841B7','841C0',['841C8','841D0'],'841D1',-157.75,-157.9)},
 'P10':{'EI':('148DC6','148DD1','148DDA',['148DE2','148DEA'],'148DEB',-131.95,-132.2),'ED':('148F95','148FA0','148FA9',['148FB1','148FB9'],'148FBA',-131.9,-132.2)},
 'P11':{'EI':('29DEFE','29DF07','29DF10',['29DF21','29DF29'],'29DF2A',-136.45,-136.2),'ED':('29E20E','29E217','29E220',['29E231','29E239'],'29E23A',-192.95,-193.3)}}
ESP={'P07':(.3,.9),'P09':(.3,.9),'P10':(.3,.8),'P11':(.5,1.0)}
NOM={'EI':'ESTRIBO IZQUIERDO','ED':'ESTRIBO DERECHO'}
def r2(x): return f'{x+1e-9:.2f}'
def met(k):
    o,_=spec(k); R={}
    for e in('EI','ED'):
        A=lambda v,n:[area(P) for q,m,c,a,P in o if q==f'{e}-{v}' and m==n]
        F=[P for q,m,c,a,P in o if q==f'{e}-F']; L=lambda P:max(p[0] for p in P)-min(p[0] for p in P)
        t=sum(ESP[k])/2; z=[P for q,m,c,a,P in o if q==f'{e}-S' and m=='zapata'][0]; H=max(p[1] for p in z)-min(p[1] for p in z)
        r=dict(Lz=L(F[0]),Bz=L(z),Hz=H,Lp=L(F[1]),Ap=A('S','pantalla')[0],Ae=A('F','estribo')[0],At=A('F','parapeto')[0],Al=[A('L1','alero')[0],A('L2','alero')[0]],e=t,Ac=(A('S','contrafuerte') or [0])[0])
        r['v']=dict(zapata=r['Lz']*r['Bz']*H,pantalla=r['Ap']*r['Lp'],aleros=t*sum(r['Al']),estribo=1.2*r['Ae'],parapeto=.3*r['At'],contrafuertes=.8*3*r['Ac'])
        r['T']=sum(r['v'].values()); r['sol']=r['Lz']*r['Bz']*.1; R[e]=r
    return o,R
def tabla(k,e,r):
    m2,m3='m\\U+00B2','m\\U+00B3'; v=r['v']; n=[0]
    def l(t): n[0]+=1; return f'{n[0]} {t}'
    T=['{\\LDESPIECE DE VOLUMEN 503.C - '+NOM[e]+'}',l(f"Zapata:  {r2(r['Lz'])} x {r2(r['Bz'])} x {r2(r['Hz'])} m = {r2(v['zapata'])} {m3}"),
       l(f"Pantalla (seccion):  A = {r2(r['Ap'])} {m2} x L = {r2(r['Lp'])} m = {r2(v['pantalla'])} {m3}")]
    a,b=r['Al']; T.append(l(f"Aleros (elevacion):  "+(f"A = {r2(a)} {m2} x 2" if abs(a-b)<.005 else f"A = ({r2(a)} + {r2(b)}) {m2}")+f" x e prom. = {r2(r['e'])} m = {r2(v['aleros'])} {m3}"))
    T.append(l(f"Estribo (frontal):  A = {r2(r['Ae'])} {m2} x e = 1.20 m = {r2(v['estribo'])} {m3}")); T.append(l(f"Parapeto (frontal):  A = {r2(r['At'])} {m2} x e = 0.30 m = {r2(v['parapeto'])} {m3}"))
    if r['Ac']: T.append(l(f"Contrafuertes (seccion):  A = {r2(r['Ac'])} {m2} x e = 0.80 m x 3 = {r2(v['contrafuertes'])} {m3}"))
    T.append('{\\LTOTAL 503.C = '+r2(r['T'])+' '+m3+'}'); T.append(f"Solado 503.H:  {r2(r['Lz'])} x {r2(r['Bz'])} x 0.10 m = {r2(r['sol'])} {m3}")
    return '\\P'.join(T)
q=lambda t:'"'+t.replace('\\','\\\\').replace('"','\\"')+'"'
def lsp(k):
    p=json.load(open(rf'{S}\org\{k}\plan.json')); X,Y=p['X'],p['Y']; o,R=met(k); E=rd(k)
    old=[g(e,5) for e in E if g(e,0)=='HATCH' and g(e,8)=='00-MTR']
    L=['(setvar "CMDECHO" 0)','(setvar "OSMODE" 0)',f'(setq X0 {X!r} Y0 {Y!r} nh 0 nd 0 sn (ssadd))',
     '(defun P (x y) (list 10 (+ X0 x) (+ Y0 y) 0.0))',
     '''(defun hx (col ang pts / e) (setq e (entmakex (append (list '(0 . "HATCH") '(100 . "AcDbEntity") '(410 . "Model") '(8 . "00-MTR") (cons 62 col) '(100 . "AcDbHatch") '(10 0.0 0.0 0.0) '(210 0.0 0.0 1.0) '(2 . "ANSI31") '(70 . 0) '(71 . 0) '(91 . 1) '(92 . 3) '(72 . 0) '(73 . 1) (cons 93 (length pts))) pts (list '(97 . 0) '(75 . 0) '(76 . 1) (cons 52 ang) '(41 . 0.025) '(77 . 0) '(78 . 1) (cons 53 (+ ang (/ pi 4))) '(43 . 0.0) '(44 . 0.0) (cons 45 (- (* 0.079375 (sin (+ ang (/ pi 4)))))) (cons 46 (* 0.079375 (cos (+ ang (/ pi 4))))) '(79 . 0) '(98 . 1) '(10 0.0 0.0 0.0))))) (if e (progn (setq nh (1+ nh)) (ssadd e sn))) e)'''.replace('\n',' ')]
    for h in old: L.append(f'(if (and (setq e (handent "{h}")) (entdel e)) (setq nd (1+ nd)))')
    for v,n,c,a,P in o: L.append(f'(hx {c} {"(/ pi 2)" if a else "0.0"} (list '+' '.join(f'(cdr (list 0 (P {x:.7f} {y:.7f})))'.replace('(cdr (list 0 ','').replace('))','))')[:-2]+')' if 0 else f'(P {x:.7f} {y:.7f})' for x,y in P)+'))')
    # etiquetas
    L.append('''(defun ml (h tx pa pt / d r n st) (setq d (entget (handent h)) n 0 st nil r nil) (foreach q d (cond ((and (= (car q) 304) (/= (cdr q) "LEADER_LINE{")) (setq q (cons 304 tx))) ((and (= (car q) 304)) (setq st T)) ((and pa (= (car q) 10)) (setq n (1+ n)) (cond ((= n 1) (setq q (list 10 (car pt) (cadr pt) 0.0))) ((= n 2) (setq q (list 10 (- (car pt) 0.2) (cadr pt) 0.0))) ((= n 3) (setq q (list 10 (car pa) (cadr pa) 0.0))))) ((and pa (= (car q) 12)) (setq q (list 12 (+ (car pt) 0.05) (+ (cadr pt) 0.112) 0.0)))) (setq r (cons q r))) (princ (strcat "\\nML|" h "|" (if (entmod (reverse r)) "ok" "NO"))))''')
    L.append(L[-1].replace('defun ml ','defun mlr ').replace('(- (car pt) 0.2)',f'(car pl)').replace('pa pt /','pa pt pl /')) 
    for e in('EI','ED'):
        hp,he,ht,ha,tb,yf,yl=LAB[k][e]; r=R[e]; PV={(v[3:],n):P for v,n,c,a,P in o if v[:2]==e}
        W=lambda x,y:f"(list (+ X0 {x:.4f}) (+ Y0 {y:.4f}))"; t=lambda a:q(f'A = {r2(a)} m\\U+00B2')
        L.append(f'(ml "{hp}" {t(r["Ap"])} nil nil)')
        Fz=PV['F','estribo']; x0=min(p[0] for p in Fz); x1=max(p[0] for p in Fz); zs=min(p[1] for p in Fz); w=x1-x0
        xe=x0+.17*w; xp=x0+.70*w; top=[p for p in PV['F','parapeto']]
        yp=sum(p[1] for p in top)/len(top)
        L.append(f'(ml "{he}" {t(r["Ae"])} {W(xe,zs+.3)} {W(xe+1.1,yf)})'); L.append(f'(ml "{ht}" {t(r["At"])} {W(xp,yp+(.35 if k=="P11" else .1))} {W(xp+1.1,yf)})')
        for h,a,v in zip(ha,r['Al'],('L1','L2')):
            Pz=PV[v,'alero']; xa=(min(p[0] for p in Pz)+max(p[0] for p in Pz))/2; ya=max(p[1] for p in Pz)-1.2; 
            q0=[pt(z) for c,z in [x for x in E if g(x,5)==h][0] if c==10][:2]; dx=q0[0][0]-q0[1][0]
            if dx>0: L.append(f'(ml "{h}" {t(a)} {W(xa-.9,ya)} {W(xa-.2,yl)})')
            else: L.append(f'(ml "{h}" {t(a)} {W(xa,ya)} {W(xa-.5+dx,yl)} {W(xa-.5,yl)})'.replace('(ml ','(mlr '))
        T=tabla(k,e,r); C=[T[i:i+240] for i in range(0,len(T),240)]
        L.append(f'(setq d (vl-remove-if (function (lambda (z) (member (car z) (list 1 3)))) (entget (handent "{tb}"))) r nil) (foreach z d (if (= (car z) 7) (setq r (append (reverse (list '+' '.join(f'(cons {3 if i<len(C)-1 else 1} {q(c)})' for i,c in enumerate(C))+')) r))) (setq r (cons z r))) '+f'(princ (strcat "\\nTB|{tb}|" (if (entmod (reverse r)) "ok" "NO")))')
    L+=['(command "_.DRAWORDER" sn "" "_B")','(princ (strcat "\\nCUENTA|" (itoa nd) "|" (itoa nh)))',f'(command "_.SAVEAS" "2018" "{S}/org/{k}/{k}_som.dwg")'.replace('\\','/'),'(princ "\\nFINSOM")','_.QUIT _Y']
    f=f'{S}\\org\\{k}\\{k}_som.dwg'
    if os.path.exists(f): os.remove(f)
    open(rf'{S}\org\{k}\som.scr','w',encoding='cp1252').write('\n'.join(L)+'\n'); return len(old),len(o)
if __name__=='__main__':
    ks=sys.argv[1:] or list(LAB); N={k:lsp(k) for k in ks}
    acr.go('som','FINSOM',ks,4,lambda k:rf'{S}\org\{k}\{k}_org.dwg')
    for k in ks:
        t=open(rf'{S}\org\{k}\som.log',encoding='utf-8-sig',errors='replace').read()
        print(k,'esperado',N[k],re.findall(r'^CUENTA\|.*',t,re.M),'ml',len(re.findall(r'^ML\|\w+\|ok',t,re.M)),re.findall(r'^(?:ML|TB)\|\w+\|NO',t,re.M),'tb',len(re.findall(r'^TB\|\w+\|ok',t,re.M)),os.path.exists(rf'{S}\org\{k}\{k}_som.dwg'),re.findall(r'; error.*',t)[:3])
        for e,r in met(k)[1].items(): print('  ',e,{a:round(b,2) for a,b in r['v'].items()},'T',round(r['T'],2),'solado',round(r['sol'],2))
