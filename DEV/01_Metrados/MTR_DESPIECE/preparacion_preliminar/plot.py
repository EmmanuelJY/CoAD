"""plot.py: genera .scr para plotear ventanas del modelo a PDF. uso: import"""
import os,subprocess,re,sys
from concurrent.futures import ThreadPoolExecutor
SP=os.path.dirname(os.path.abspath(__file__))
def plot(k,wins,sub='pdf',pre=(),dwg=None,save=None,ctb='.'):
    """wins: list (name,x0,y0,x1,y1)"""
    d=f'{SP}\\dwg\\{k}'; out=f'{d}\\{sub}'; os.makedirs(out,exist_ok=True)
    L=['(setq *old* (mapcar (quote (lambda (v) (cons v (getvar v)))) (list \"CMDDIA\" \"EXPERT\" \"BACKGROUNDPLOT\" \"OSMODE\")))'.replace('\\',''),'FILEDIA 0','CMDDIA 0','EXPERT 5','BACKGROUNDPLOT 0','OSMODE 0','(setvar "CTAB" "Model")','(command "_.UCS" "_W")','(command "_.PLAN" "_W")']+list(pre)
    for n,x0,y0,x1,y1 in wins:
        o=f'{out}\\{n}.pdf'
        if os.path.exists(o): os.remove(o)
        land='_L' if (x1-x0)>=(y1-y0) else '_P'
        L.append('(command "_.-PLOT" "_Y" "" "DWG To PDF.pc3" "ISO full bleed A1 (841.00 x 594.00 MM)" "_M" "%s" "_N" "_W" (list %f %f) (list %f %f) "_F" "_C" "_Y" "%s" "_Y" "_A" "%s" "_N" "_Y")'%(land,x0,y0,x1,y1,ctb,o.replace('\\','/')))
    if save: L+= [f'(command "_.SAVEAS" "2018" "{save}")'.replace('\\','/')]
    L+=['(progn (princ "OLD=") (print *old*) (foreach v *old* (setvar (car v) (cdr v))) (setvar "FILEDIA" 1) (princ))','_.QUIT _Y']
    scr=f'{d}\\{sub}.scr'; open(scr,'w',encoding='utf-8').write('\n'.join(L)+'\n')
    r=subprocess.run(['powershell','-NoProfile','-File',f'{SP}\\acc.ps1',dwg or f'{d}\\{k}.dwg',scr,f'{d}\\{sub}.log'],capture_output=True,text=True)
    miss=[w[0] for w in wins if not os.path.exists(f'{out}\\{w[0]}.pdf')]
    return k,len(wins)-len(miss),miss,r.stdout[-300:]
def run(jobs,n=4):
    with ThreadPoolExecutor(n) as ex:
        for r in ex.map(lambda j:plot(*j[0],**(j[1] if len(j)>1 else {})),jobs): print(r,flush=True)
def info(k):
    return [l.rstrip('\n').split('|') for l in open(f'{SP}\\dwg\\{k}\\info.txt',encoding='cp1252',errors='replace')]
def frames(k):
    s=set()
    for a in info(k):
        if a[0]=='PL' and a[1]=='00-RECUADROS':
            x0,y0,x1,y1=map(float,a[3:7])
            if abs(x1-x0-148)<1: s.add((round(x0,1),round(y0,1),round(x1,1),round(y1,1)))
    return sorted(s,key=lambda f:(f[0],-f[1]))
