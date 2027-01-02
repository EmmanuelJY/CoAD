from geo2 import *
import unicodedata
nz=lambda t:re.sub(r'\W+',' ',''.join(c for c in unicodedata.normalize('NFD',t.upper()) if unicodedata.category(c)!='Mn')).strip()
Q=re.compile('PLACA INFORM|SUMIDERO|JUNTA DE DIL|APOYO|NEOP|CORTE [A-Z] [A-Z]$|SISMICO|PERNO|BARANDA|SECCION (\d|A|B) (\d|A|B)$|NEW JERSEY|TUBO|DREN|VEREDA')
if __name__=='__main__':
  for k in sys.argv[1:]:
    D=Dwg(k); X,Y=org(D)
    T=[(nz(e[5].split('~')[0]),cen(e[3])) for e in D.E if e[5]]
    inz=lambda p:X<=p[0]<=X+1184 and Y-911<=p[1]<=Y
    Z=collections.Counter(t for t,p in T if inz(p) and p[0]-X>296)
    print('==',k,'EN ZONA sup/var:',dict(Z))
    for a in open(rf'{S}\org\{k}\inv.txt',encoding='cp1252',errors='replace'):
        v=a.rstrip('\n').split('|')
        if v[0]!='V' or not v[3]: continue
        cx,cy,w,h=map(float,v[3:7]); 
        if w>45 or w<.3: continue
        t=[q for q,p in T if abs(p[0]-cx)<w/2 and abs(p[1]-cy)<h/2]; m=[q for q in t if Q.search(q)]
        if m and not all(Z[q] for q in t): print('   ',v[1],v[2][-14:],round(cx-X),round(cy-Y),round(w,1),round(h,1),t[:4])
