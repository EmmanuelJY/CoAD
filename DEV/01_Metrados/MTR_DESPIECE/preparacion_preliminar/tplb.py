"""tplb.py: agrega a la plantilla MTR-PUENTES (copia TPL.dwg) los bloques MTR-REC-A*, su lista en el marco libre y la lista de partidas en _SUSTENTOS -> TPL_blk.dwg"""
from blk import *
X,Y=420.0,20.0; T=json.load(open(rf'{S}\org\P07\fmt.json'))['P']; T={q['c']:q['tx'] for q in T}; T['S1']=next(q['tx'] for q in json.load(open(rf'{S}\org\P01\fmt.json'))['P'] if q['c']=='S1')
C=['T1','T2','B1','B2','B3','B4','S1','S2','S3','S5','S6','V1','V2','V3','V4','V5','V6','V7','V8']; PL=dict(T1='01, 02',B1='02',B2='03, 05',B3='04, 06',B4='03, 05',S1='07, 08, 09',S2='07 a 11',S3='08 a 12',S5='15',S6='16',V1='03, 05',V2='11',V3='11',V4='15',V5='13, 14',V6='13, 14',V7='15',V8='16')
o=[HEAD.rstrip(),'(setq cc (getvar "CECOLOR") cl (getvar "CELTYPE") cw (getvar "CELWEIGHT"))',*SETV]
sel(o,['12C1','12C2','12C3','12C4']); o.append('(repeat (setq i (sslength ss)) (entdel (ssname ss (setq i (1- i)))))')
for i,h in enumerate(('12C5','12C6','12C7','12C8')): sel(o,[h]); o.append(f'(command "_.MOVE" ss "" (list 0.0 0.0 0.0) (list {(PIT-148)*i:.4f} 0.0 0.0))')
o+=bloques(); J=dict(X=X,Y=Y,P=[])
for g,i in zip('TBSV',range(4)):
    p,_=filas([(c,DEF[c]) for c in C if c[0]==g])
    for c,(x,y) in p.items():
        x+=PIT*i; J['P'].append(dict(c=c,s=DEF[c],x=x,y=y)); v=['GRUPO: GENERAL','CUADRO DE PLANOS DEL PUENTE','PLANOS: ES-T1-XX-01 A ES-T1-XX-17'] if c=='T2' else ['GRUPO: '+GR[g],T[c],'PLANOS: ES-T1-XX-'+PL[c]]
        o+=ins(DEF[c],X+x,Y+y,v)
        if c=='T2':
            a,b=X+x,Y+y-10; o+=[tex(a+q,b,1.0,s) for q,s in zip((2,15,54),('CÓDIGO','NOMBRE DEL PLANO','USADO EN'))]+[f'(entmake (list (cons 0 "LINE") (cons 8 "00-MTR") (list 10 {a+1.5} {b-.7} 0.0) (list 11 {a+72.5} {b-.7} 0.0)))']
# lista de bloques en el marco 0,-594 a 420,-891
o+=[tex(4,-600.5,2.5,'BLOQUES DE RECUADRO PARA SUSTENTOS: MTR-REC-A3 A MTR-REC-A10'),tex(150,-600.5,1.6,'Insertar en la esquina superior izquierda a escala 1. Datos por atributo: GRUPO, PARTIDAS, PLANOS. El dibujo va debajo de la línea del encabezado.')]
for s,x,y in (('A5',4,-606),('A6',218,-606),('A7',4,-758),('A8',113,-758),('A9',191,-758),('A10',247,-758)): o+=ins(s,x,y,['GRUPO: NOMBRE DEL GRUPO',f'MTR-REC-{s}   {ALL[s][0]} x {ALL[s][1]}','PLANOS: ES-T1-XX-YY'])
U={'A3':'Reserva: lámina completa','A4':'Reserva: varias partidas muy grandes','A5':'501.E de puentes largos','A6':'501.E / 502.A / 205.B; sube aquí lo que no cabe en A7','A7':'1002.E; 503.C / 503.H; 504.A y 515 de estribos; vigas metálicas; acero de losa','A8':'Cuadro de planos; concreto y encofrado de losa y vigas','A9':'Losas de aproximación; pavimento y vereda; 515.B aparte','A10':'Muro New Jersey; varios: placa, sumidero, junta, apoyos, anclaje, baranda'}
x0,y0=292,-762; cx=(x0,x0+19,x0+34,x0+43); f=lambda y,v,h=1.4:[tex(a,y,h,q) for a,q in zip(cx,v)]
o+=f(y0,('BLOQUE','MEDIDA','ENC.','USO HABITUAL'),1.6)+[f'(entmake (list (cons 0 "LINE") (cons 8 "00-MTR") (list 10 {x0} {y0-1.2} 0.0) (list 11 416.0 {y0-1.2} 0.0)))']
y=y0-1.0
for s in ALL: y-=3.4; o+=f(y,(f'MTR-REC-{s}',f'{ALL[s][0]} x {ALL[s][1]}',f'{HD.get(s,11.0):g}',U[s]))
y-=5;
for l in ('Regla: usar el tamaño habitual de la partida; si las vistas no caben sin girar ni escalar, subir un tamaño.','Bloques de un grupo: de izquierda a derecha y luego hacia abajo, a 3 de separación y hasta 213 de ancho.','Los cuatro grupos van cada 230, con su título arriba.'): o.append(tex(x0,y,1.4,l)); y-=2.8
o+=['(setvar "CECOLOR" cc)','(setvar "CELTYPE" cl)','(setvar "CELWEIGHT" cw)','(foreach q lk (setly (car q) (cdr q)))','(command "_.ZOOM" "_E")',f'_.SAVEAS 2018 "{S}\\org\\TPL\\TPL_blk.dwg"','(princ "\\nFINTB")','_.QUIT _Y','']
t='\n'.join(o); assert t.isascii() and max(map(len,o))<2000; open(rf'{S}\org\TPL\tb.scr','w').write(t); json.dump(J,open(rf'{S}\org\TPL\blk.json','w')); json.dump([420.0,20.0],open(rf'{S}\org\TPL\oxy.json','w'))
f=rf'{S}\org\TPL\TPL_blk.dwg'
if os.path.exists(f): os.remove(f)
acr.go('tb','FINTB',['TPL']); l=open(rf'{S}\org\TPL\tb.log',encoding='utf-8-sig',errors='replace').read(); print('nohay',len(re.findall(r'^NOHAY\|',l,re.M)),'bloques',len(re.findall(r'^BLOQUE\|',l,re.M)),os.path.exists(f),open(rf'{S}\org\TPL\TPL.dwg','rb').read(6),open(f,'rb').read(6)); print({c:T.get(c) for c in C})
