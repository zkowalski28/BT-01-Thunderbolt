# aitrack.py <run folder> [unit] [t0] [t1]: a computer-flown unit second by second from the run's trace: state, height above sea, velocity
import gzip,json,sys
p=sys.argv[1]; u=sys.argv[2] if len(sys.argv)>2 else 'AI_One'; a=float(sys.argv[3]) if len(sys.argv)>3 else 0; b=float(sys.argv[4]) if len(sys.argv)>4 else 1e9; last=-9
for l in gzip.open(p+'/trace.jsonl.gz','rt',encoding='utf-8'):
    if '"k":"truth"' not in l: continue
    j=json.loads(l); t=j['t']
    if t<a or t>b or t-last<.95: continue
    last=t; T=j['truth']; s=next((x for x in T['ai'] if x['name']==u),{}); q=next((x for x in T['units'] if x['name']==u),{}); v=q.get('vel_mps',{}); 
    if q.get('pos'): print(f"{t:6.1f} {s.get('state','-')[:18]:18} y {q['pos']['y']:6.1f} flat {(v.get('x',0)**2+v.get('z',0)**2)**.5:5.1f} up {v.get('y',0):6.1f} alive {q.get('alive')} {s.get('target','')}")
