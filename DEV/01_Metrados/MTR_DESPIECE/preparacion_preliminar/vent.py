"""vent.py Pxx..: con seleccion real de AutoCAD, objetos de la zona que no quedan enteros dentro de un bloque y debajo de su encabezado"""
from blk import *
ks=sys.argv[1:] or KS
for k in ks:
    J=json.load(open(rf'{S}\org\{k}\blk.json')); X,Y=J['X'],J['Y']; f=rf'{S}\org\{k}\vent.txt'.replace('\\','/')
    o=['(setvar "CMDECHO" 0)','_.TILEMODE 1','_.UCS _W',f'(command "_.ZOOM" "_W" (list {X-20} {Y-930}) (list {X+1204} {Y+20}))',f'(setq f (open "{f}" "w"))',
       '(defun sv (t1 m x0 y0 x1 y1 / ss i d) (setq ss (ssget m (list x0 y0) (list x1 y1)) i 0) (if ss (repeat (sslength ss) (setq d (entget (ssname ss i)) i (1+ i)) (write-line (strcat t1 "|" (cdr (assoc 5 d)) "|" (cdr (assoc 0 d)) "|" (cdr (assoc 8 d)) "|" (cond ((cdr (assoc 2 d))) (""))) f))))',
       f'(sv "Z" "_C" {X+.5} {Y-910.5} {X+1183.5} {Y-.5})']
    for q in J['P']:
        w,h=ALL[q['s']]; o.append(f'(sv "{q["c"]}" "_W" {X+q["x"]-.02:.4f} {Y+q["y"]-h-.02:.4f} {X+q["x"]+w+.02:.4f} {Y+q["y"]-HD.get(q["s"],11.0)+.03:.4f})')
    open(rf'{S}\org\{k}\vent.scr','w').write('\n'.join(o+['(close f)','(princ "\\nFINVENT")','_.QUIT _Y','']))
acr.go('vent','FINVENT',ks,6,lambda k:rf'{S}\org\{k}\{k}_blk.dwg')
for k in ks:
    L=[l.rstrip('\n').split('|') for l in open(rf'{S}\org\{k}\vent.txt',encoding='cp1252',errors='replace')]; d={l[1] for l in L if l[0]!='Z'}; c=collections.Counter(l[0] for l in L if l[0]!='Z')
    r=[l[1:] for l in L if l[0]=='Z' and l[1] not in d and l[3] not in('_LAYSINC','_SUSTENTOS') and not l[4].startswith('MTR-REC')]
    J=json.load(open(rf'{S}\org\{k}\blk.json')); print(k,'dentro',sum(c.values()),'repetidos',sum(c.values())-len(d),'vacios',[q['c'] for q in J['P'] if not c[q['c']]],'no enteros',len(r),r[:12])
