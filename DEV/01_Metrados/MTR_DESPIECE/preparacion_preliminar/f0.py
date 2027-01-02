"""f0.py: copia base de la etapa de formato (Pxx_f0.dwg) y su inventario extf.txt; ademas color propio y estilo de 00-MTR/00-RECUADROS (lyf.txt)"""
from geo2 import *
import acr,shutil,threading,rawx
SRC=lambda k:rf'{S}\org\{k}\{k}'+('_tra' if k in('P01','P04','P05','P06','P08','P12') else '_enc' if k=='P03' else '')+'.dwg'
def ext(ks,dwg,out,tag):
    for k in ks:
        t=open(rf'{S}\org\{k}\ext.scr',encoding='cp1252').read().replace(f'org/{k}/ext.txt',f'org/{k}/{out}.txt'); assert out in t
        t=t.replace('_.QUIT _Y',f'(princ "\\n{tag}")\n_.QUIT _Y'); open(rf'{S}\org\{k}\{out}.scr','w',encoding='cp1252').write(rawx.parche(t).rstrip()+'\n')
    acr.go(out,tag,ks,4,dwg)
LY=r'''(setvar "CMDECHO" 0)
(setq f (open "@@" "w") ss (ssget "_X" '((410 . "Model") (8 . "00-RECUADROS,00-MTR,_SUSTENTOS"))) i 0)
(repeat (sslength ss) (setq d (entget (ssname ss i)) i (1+ i)) (write-line (strcat (cdr (assoc 5 d)) "|" (cdr (assoc 0 d)) "|" (cdr (assoc 8 d)) "|" (if (assoc 62 d) (itoa (cdr (assoc 62 d))) "") "|" (if (assoc 420 d) (itoa (cdr (assoc 420 d))) "") "|" (if (assoc 7 d) (cdr (assoc 7 d)) "") "|" (if (assoc 40 d) (rtos (cdr (assoc 40 d)) 2 3) "") "|" (if (assoc 304 d) (vl-string-translate "|\n\r" "/  " (cdr (assoc 304 d))) "")) f))
(close f)
(princ "\nFINLYF")
_.QUIT _Y
'''
if __name__=='__main__':
    ks=[a for a in sys.argv[1:] if a!='-e'] or KS
    if '-e' in sys.argv: ext(ks,lambda k:rf'{S}\org\{k}\{k}_f0.dwg','extf','FINEXF'); sys.exit()
    for k in ks:
        shutil.copy2(SRC(k),rf'{S}\org\{k}\{k}_f0.dwg'); open(rf'{S}\org\{k}\lyf.scr','w').write(LY.replace('@@',rf'{S}\org\{k}\lyf.txt'.replace('\\','/')))
    d=lambda k:rf'{S}\org\{k}\{k}_f0.dwg'
    a=threading.Thread(target=ext,args=(ks,d,'extf','FINEXF')); a.start(); acr.go('lyf','FINLYF',ks,3,d); a.join()
