"""zb.py: imagen de la zona con bloques (Pxx_blk) y de los grupos B y V de cerca"""
import json,sys,subprocess,os
S=os.path.dirname(os.path.abspath(__file__)); A=[]
from blk import ALL
sub=sys.argv[1]
for k in sys.argv[2:]:
    P=json.load(open(rf'{S}\org\{k}\blk.json'))['P']
    def bx(g): Q=[q for q in P if q['c'][0] in g]; return f"{min(q['x'] for q in Q)-3},{min(q['y']-ALL[q['s']][1] for q in Q)-3},{max(q['x']+ALL[q['s']][0] for q in Q)+3},{0 if len(g)>1 else -16}"
    A+=[f'{k}:z:{bx("TBSV")}']+([f'{k}:{g}:{bx(g)}' for g in 'TBSV'] if sub!='bz' else [])
subprocess.run([sys.executable,'-W','ignore',S+r'\zz.py',sub,'2400','blk',*A])
