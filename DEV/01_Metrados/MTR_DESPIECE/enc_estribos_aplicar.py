"""encap.py: aplica en una copia (Pxx_enc.dwg) el sombreado de encofrado 515.A/B/C, etiquetas y cuadros"""
from enc import *
import acr
from somap import r2,q,NOM
TB={'P07':((176,-358.761),(236,-358.761)),'P09':((152,-384.5),(186,-384.5)),'P10':((176,-358.761),(239,-358.761)),'P11':((211.328,-369.2),(184.328,-426.2))}
M2='m\\U+00B2'
def etiq(k,H,F,R):
    """(texto, flecha, punto de texto, lado)"""
    T=[]; N=NIV[k][0]
    B=lambda P:(min(p[0] for p in P),min(p[1] for p in P),max(p[0] for p in P),max(p[1] for p in P))
    for e,r in R.items():
        h=lambda v,n:[q for q in H if q[0]==e and q[1]==v and q[2]==n][0][4]; f=lambda v,n:[q[4] for q in F if q[0]==e and q[1]==v and q[2]==n]
        ag=r['h']>0; dx=lambda t:.145*len(t.replace('\\U+00B2','2'))
        def dentro(t,x,y,s=1): T.append((t,(x-.55,y-.22) if s>0 else (x+dx(t)+.55,y-.22),(x,y),s))
        x0,y0,x1,y1=B(h('F','pantalla_B')); w=x1-x0
        dentro(f"515.B  L = {r2(r['Lb'])} m x {r2(r['L'])} m",x0+.36*w,(y0+y1)/2+.2)
        if ag:
            a=B(h('F','pantalla_C')); dentro(f"515.C  L = {r2(r['Lc'])} m x {r2(r['L'])} m",x0+.36*w,(a[1]+a[3])/2)
            T.append((f'NAME = {N:.2f} msnm',(x0+.72*w,r['yN']),(x0+.72*w+.6,r['yN']-.5),1))
        c=h('F','cabezal'); dentro(f"515.B  A = {r2(r['Acab'])} {M2}",x0+.12*w,min(p[1] for p in c)+.38)
        p=h('F','parapeto'); xm=x0+.62*w; ys=sorted(q[1] for q in p); dentro(f"515.A  A = {r2(r['Apar'])} {M2}",xm,(ys[len(ys)//2-1]+ys[-1])/2+(0 if k!='P11' else -.4))
        # seccion
        a=f('S','pantalla_B')[0]; tr=f('S','trasera')[0]; s=1 if a[0][0]>tr[0][0] else -1
        def lado(t,P,s,g=.45,dy=.0):
            x,y=P; T.append((t,P,(x+s*g if s>0 else x-g-dx(t),y+dy),s))
        z=a[-1]; u=a[-2]; lado(f"L = {r2(r['Lb'])} m",(z[0]+(u[0]-z[0])*.35,z[1]+(u[1]-z[1])*.35),s)
        if ag: b=f('S','pantalla_C')[0]; lado(f"L = {r2(r['Lc'])} m",((b[0][0]+b[-1][0])/2,(b[0][1]+b[-1][1])/2),s)
        lado(f"L = {r2(r['Lt'])} m",(tr[0][0]+(tr[1][0]-tr[0][0])*.6,tr[0][1]+(tr[1][1]-tr[0][1])*.6),-s)
        if r['con']:
            c=h('S','contrafuerte'); X0,Y0,X1,Y1=B(c); dentro(f"A = {r2(r['con'])} {M2}",X0+(2.0 if s>0 else .9),Y0+1.6); g=f('S','contrafuerte')[0]; m=max(range(len(g)-1),key=lambda i:math.dist(g[i],g[i+1])); lado(f"L = {r2(r['Lcon'])} m",((g[m][0]+g[m+1][0])/2,(g[m][1]+g[m+1][1])/2),-s)
        for v,av,d in(('L1','A1',r['al'][0]),('L2','A2',r['al'][1])):
            P=h(v,'alero_B'); X0,Y0,X1,Y1=B(P); al=f(v,'alero_int')[0]; hx=al[0][0]; sg=1 if X1-hx>.5 else -1; W=X1-X0
            xt=lambda t,o:hx+o if sg>0 else hx-o-dx(t)
            o=f(v,'oreja_int')[0]; ox=max(p[0] for p in o)-.15 if sg>0 else min(p[0] for p in o)+.15; oy=min(p[1] for p in o); t=f"515.A int.  A = {r2(d['orj'])} {M2}"; T.append((t,(ox,oy),(xt(t,.7),oy-.45),-sg))
            t=f"515.A int.  A = {r2(d['int'])} {M2}"; yi=(r['yN'] if ag else Y0+.38*(Y1-Y0))+.55; T.append((t,(hx,yi-.2),(xt(t,.7),yi),sg)); yb=(yi+oy-.45)/2; t=f"515.B ext.  A = {r2(d['B'])} {M2}"; T.append((t,(hx+sg*.25,yb-.2),(xt(t,.7),yb),sg))
            if ag: Q=B(h(v,'alero_C')); t=f"515.C ext.  A = {r2(d['C'])} {M2}"; T.append((t,(hx+sg*.25,(Q[1]+Q[3])/2-.2),(xt(t,.7),(Q[1]+Q[3])/2),sg))
            S=h(av,'tapa'); X=B(S); t=f"515.A  A = {r2(d['tapa'])} {M2}"; ym=X[1]+(X[3]-X[1])*.62; xc=(S[1][0]+S[2][0])/2; T.append((t,(xc,ym-.5),(xc-dx(t)/2,ym+.4),1))
    return T
def cuadro(k,e,r):
    m=M2; al=r['al']; n=[0]; L=[]; N,fi,fd=NIV[k]; fo=fi if e=='EI' else fd
    def l(t,v): L.append(f'{t} = {r2(v)} {m}')
    s2=lambda q:f"{r2(al[0][q])} + {r2(al[1][q])}"
    su=lambda c:sum(w for _,w in r[c]); D={c:dict(r[c]) for c in 'ABC'}
    L.append('{\\LENCOFRADO - '+NOM[e]+'}')
    L.append(f"NAME {N:.2f} msnm, fondo de cimentacion {'aprox. ' if k=='P11' else ''}{fo:.2f} msnm"+(f": NAME a {r2(r['h'])} m sobre el fondo" if r['h']>0 else f": NAME a {r2(-r['h'])} m bajo el fondo, no hay 515.C"))
    L.append('{\\L515.A  INTERIOR'+('' if r['h']>0 else ' Y CIMENTACION FUERA DEL AGUA')+'}'); l(f"  Alero, cara interior: {s2('int')}",D['A']['Alero interior']); l(f"  Alero, tapa: {s2('tapa')}",D['A']['Alero tapa'])
    l(f"  Estribo, cara interior: L {r2(r['Lt'])} m x ancho prom. {r2(r['Fi'])} m",D['A']['Estribo interior']); l('  Parapeto, cara frontal',D['A']['Parapeto']); l(f"  Orejas, cara interior: {s2('orj')}",D['A']['Orejas interior'])
    l(f"  Escalones: {r2(r['esc'])} m x {r2(.9*r['sk'])} m",D['A']['Escalones'])
    if r['con']: l(f"  Contrafuertes, caras: 2 x {r2(r['con'])} x 3",D['A']['Contrafuertes caras']); l(f"  Contrafuertes, tapa: L {r2(r['Lcon'])} m x 0.80 m x 3",D['A']['Contrafuertes tapa'])
    def zp(c):
        l(f"  Zapata: 2 x ({r2(r['Lz'])} + {r2(r['Bz'])}) x {r2(r['Hz'])} m",D[c]['Zapata']); l(f"  Solado: 2 x ({r2(r['Lz'])} + {r2(r['Bz'])}) x 0.10 m",D[c]['Solado'])
    if r['h']<=0: zp('A')
    L.append(f"  TOTAL 515.A = {r2(su('A'))} {m}")
    L.append('{\\L515.B  EXTERIOR SOBRE EL NAME (CARAVISTA)}'); l(f"  Estribo: L {r2(r['Lb'])} m x {r2(r['L'])} m",D['B']['Estribo']); l(f"  Aleros, cara exterior: {s2('B')}",D['B']['Aleros']); l('  Cabezal, cara frontal',D['B']['Cabezal']); L.append(f"  TOTAL 515.B = {r2(su('B'))} {m}")
    if r['h']>0:
        L.append('{\\L515.C  EXTERIOR BAJO EL NAME (BAJO AGUA)}'); zp('C'); l(f"  Aleros, cara exterior: {s2('C')}",D['C']['Aleros']); l(f"  Estribo: L {r2(r['Lc'])} m x {r2(r['L'])} m",D['C']['Estribo']); L.append(f"  TOTAL 515.C = {r2(su('C'))} {m}")
    return '\\P'.join(L)
def lsp(k):
    p=json.load(open(rf'{S}\org\{k}\plan.json')); X,Y=p['X'],p['Y']; H,F,_,R,_=caras(k); E=rd(k)
    F=[f for f in F if f[2]!='NAME']
    for e,r in R.items():
        if r['h']<=0: continue
        for v in('F','S','L1','L2'):
            P=[p for f in H if f[0]==e and f[1]==v for p in f[4]]+[p for f in F if f[0]==e and f[1]==v for p in f[4]]; F.append((e,v,'NAME',1,[(min(p[0] for p in P)-.4,r['yN']),(max(p[0] for p in P)+.4,r['yN'])],1,.03))
    T=etiq(k,H,F,R)
    mt=[e for e in E if g(e,8)=='00-MTR']; ot=lambda t:[g(e,5) for e in mt if g(e,0)==t]
    old=ot('HATCH')+ot('LWPOLYLINE'); ml=ot('MULTILEADER'); tb={('EI' if 'IZQUIERDO' in ''.join(v for c,v in e if c in(1,3)) else 'ED'):g(e,5) for e in mt if g(e,0)=='MTEXT' and 'ESTRIBO ' in ''.join(v for c,v in e if c in(1,3))}
    sc=open(rf'{S}\org\{k}\som.scr',encoding='cp1252').read().split('\n'); hx=[l for l in sc if l.startswith('(defun hx')][0]
    L=['(setvar "CMDECHO" 0)','(setvar "OSMODE" 0)',f'(setq X0 {X!r} Y0 {Y!r} nh 0 nd 0 np 0 sn (ssadd) sm (ssadd))','(if (not (tblsearch "LTYPE" "DASHED2")) (command "_.-LINETYPE" "_L" "DASHED2" "acad.lin" ""))','(princ (strcat "\\nLT|" (if (tblsearch "LTYPE" "DASHED2") "ok" "NO")))','(defun P (x y) (list 10 (+ X0 x) (+ Y0 y) 0.0))',hx,
     '(defun pl (col cl lt an pts / e) (setq e (entmakex (append (list \'(0 . "LWPOLYLINE") \'(100 . "AcDbEntity") \'(410 . "Model") \'(8 . "00-MTR") (cons 62 col) (cons 6 lt) \'(100 . "AcDbPolyline") (cons 90 (length pts)) (cons 70 cl) (cons 43 an)) (mapcar (function (lambda (z) (list 10 (cadr z) (caddr z)))) pts)))) (if e (setq np (1+ np))) e)']
    for h in old: L.append(f'(if (and (setq e (handent "{h}")) (entdel e)) (setq nd (1+ nd)))')
    pp=lambda P:'(list '+' '.join(f'(P {x:.7f} {y:.7f})' for x,y in P)+')'
    for e,v,n,c,P in H: L.append(f'(hx {c} 0.0 {pp(P)})')
    for f in F:
        P=f[4]; cl=0
        if len(P)>2 and math.dist(P[0],P[-1])<1e-6: P=P[:-1]; cl=1
        L.append(f'(pl {f[3]} {cl} "{"DASHED2" if len(f)>5 else "ByLayer"}" {f[6] if len(f)>6 else .06} {pp(P)})')
    L.append('''(defun ml (e tx ax ay px py wd s / d r n nl m) (setq d (mapcar (function (lambda (z) (if (= (car z) 62) (cons 62 256) z))) (entget e)) n 0 nl 0 m 0 r nil) (foreach q d (cond ((and (= (car q) 304) (/= (cdr q) "LEADER_LINE{")) (setq q (cons 304 tx))) ((= (car q) 10) (setq n (1+ n)) (cond ((= n 1) (setq q (list 10 (+ X0 px (if (< s 0) wd 0.0)) (+ Y0 py) 0.0))) ((= n 2) (setq q (list 10 (+ X0 (if (< s 0) (+ px wd 0.2) (- px 0.2))) (+ Y0 py) 0.0))) ((= n 3) (setq q (list 10 (+ X0 ax) (+ Y0 ay) 0.0))))) ((= (car q) 11) (setq nl (1+ nl)) (if (= nl 2) (setq q (list 11 (float s) 0.0 0.0)))) ((= (car q) 12) (setq q (list 12 (+ X0 px 0.05) (+ Y0 py 0.112) 0.0))) ((and (= (car q) 141) (= n 1)) (setq q (cons 141 1.3))) ((= (cdr q) -1023410170) (setq q (cons (car q) -1073741824))) ((and (< s 0) (= (car q) 175) (= n 1)) (setq q (cons 175 1))) ((and (< s 0) (= (car q) 95)) (setq q (cons 95 1))) ((and (= n 1) (member (car q) '(291 292))) (setq q (cons (car q) 1)))) (setq r (cons q r))) (princ (strcat "\\nML|" (if (entmod (reverse r)) "ok" "NO"))))''')
    for i,(t,a,b,s) in enumerate(T):
        w=.145*len(t.replace('\\U+00B2','2'))
        L.append(f'(setq e (handent "{ml[i]}"))' if i<len(ml) else f'(command "_.COPY" (handent "{ml[0]}") "" "0,0" "0,0")\n(setq e (entlast))')
        L.append(f'(ml e {q(t)} {a[0]:.4f} {a[1]:.4f} {b[0]:.4f} {b[1]:.4f} {w:.3f} {s})\n(ssadd e sm)')
    for h in ml[len(T):]: L.append(f'(entdel (handent "{h}"))')
    for e,(x,y) in zip(('EI','ED'),TB[k]):
        C=cuadro(k,e,R[e]); C=[C[i:i+240] for i in range(0,len(C),240)]
        L.append(f'(setq d (vl-remove-if (function (lambda (z) (member (car z) (list 1 3)))) (entget (handent "{tb[e]}"))) r nil) (foreach z d (cond ((= (car z) 7) (setq r (append (reverse (list '+' '.join(f'(cons {3 if i<len(C)-1 else 1} {q(c)})' for i,c in enumerate(C))+f')) r))) ((= (car z) 10) (setq z (list 10 (+ X0 {x}) (+ Y0 {y}) 0.0)))) (setq r (cons z r))) (princ (strcat "\\nTB|" (if (entmod (reverse r)) "ok" "NO")))')
    L+=['(command "_.DRAWORDER" sn "" "_B")','(command "_.DRAWORDER" sm "" "_F")','(princ (strcat "\\nCUENTA|" (itoa nd) "|" (itoa nh) "|" (itoa np)))',f'(command "_.SAVEAS" "2018" "{S}/org/{k}/{k}_enc.dwg")'.replace('\\','/'),'(princ "\\nFINENC")','_.QUIT _Y']
    f=f'{S}\\org\\{k}\\{k}_enc.dwg'
    if os.path.exists(f): os.remove(f)
    open(rf'{S}\org\{k}\enc.scr','w',encoding='cp1252').write('\n'.join(L)+'\n'); return len(old),len(H),len(F),len(T),len(ml)
if __name__=='__main__':
    ks=sys.argv[1:] or list(NIV); N={k:lsp(k) for k in ks}
    acr.go('enc','FINENC',ks,4,lambda k:rf'{S}\org\{k}\{k}_som.dwg')
    J=[]
    import plot
    for k in ks:
        t=open(rf'{S}\org\{k}\enc.log',encoding='utf-8-sig',errors='replace').read()
        print(k,'esperado',N[k],re.findall(r'^(?:CUENTA|LT)\|.*',t,re.M),'ml',t.count('\nML|ok'),t.count('\nML|NO'),'tb',t.count('\nTB|ok'),os.path.exists(rf'{S}\org\{k}\{k}_enc.dwg'),re.findall(r'; error.*',t)[:3])
        p=json.load(open(f'{S}\\org\\{k}\\plan.json')); X,Y=p['X'],p['Y']; H,F,_,R,_=caras(k); W=[]
        for e in R:
            for tt,z in(('v',0),('p',1)):
                P=[q for f in H+F if f[0]==e and (f[1]=='P')==bool(z) for q in f[4]]; W.append((e+tt,X+min(q[0] for q in P)-2,Y+min(q[1] for q in P)-2,X+max(q[0] for q in P)+2.5,Y+max(q[1] for q in P)+3))
        for e,(x,y) in zip(R,TB[k]): W.append((e+'t',X+x-1,Y+y-14,X+x+30,Y+y+1))
        J.append(((k,W),{'sub':'ec','dwg':f'{S}\\org\\{k}\\{k}_enc.dwg'}))
    plot.run(J,4)
