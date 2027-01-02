"""mapa.py: codigos de plano por recuadro, segun titulo de lamina y vistas que muestra"""
from lam import *
import warnings
METAL={'P01','P03','P04','P08'}
def mapa(k):
    T=laminas(k); V=vistas(k); L={}
    for n in sorted(T):
        big=[t for h,t in T[n] if h>=4.4];
        if len(n)>4 and not re.search(r'\d\d$',n): continue
        L[n[-2:]]=(nz(' '.join(t for t in big if 'MODEL' not in t.upper() and not t.upper().startswith('PUENTE'))),V.get(n,[]))
    f=lambda c:sorted(n for n,(t,v) in L.items() if c(t,' | '.join(v)))
    est=lambda t:'ESTRIBO' in t and 'APOYO' not in t
    ac=lambda t:re.search('ACERO|ARMAD|REFUERZO',t)
    M={'T1':f(lambda t,v:'TOPOG' in t or 'VISTA GENERAL' in t and not v),'B1':f(lambda t,v:'VISTA GENERAL' in t and not v),
     'B2':f(lambda t,v:est(t) and not ac(t)),'B3':f(lambda t,v:est(t) and ac(t)),
     'S1':f(lambda t,v:re.search('VIGA|DIAFRAG',t) or re.search('ELEVACION DE VIGA|DISTRIBU\w+ DE VIGAS',v)),
     'LE':f(lambda t,v:'LOSA' in t and 'APROX' not in t and not ac(t)),'LA':f(lambda t,v:'LOSA' in t and 'APROX' not in t and ac(t)),
     'S5':f(lambda t,v:'APROX' in t or 'APROX' in v),'S6':f(lambda t,v:'NEW JERSEY' in v or 'JERSEY' in t),'V1':f(lambda t,v:'PLACA INF' in v),'V2':f(lambda t,v:'SUMIDERO' in v),
     'V4':f(lambda t,v:'JUNTA DE DIL' in v),'V5':f(lambda t,v:'APOYO' in t or 'NEOP' in v),'V6':f(lambda t,v:'SISMICO' in v),'V7':f(lambda t,v:'PERNO' in v or 'ANCLAJE' in v or 'EN PARAPETO CON LOSA' in v),'V8':f(lambda t,v:'BARANDA' in v or 'BARANDA' in t)}
    return L,M
if __name__=='__main__':
    for k in sys.argv[1:] or KS:
        L,M=mapa(k); print('=====',k,' ; '.join(f'{n}:{t[:44]}' for n,(t,v) in L.items())); print('   ',{a:' '.join(b) for a,b in M.items()})
