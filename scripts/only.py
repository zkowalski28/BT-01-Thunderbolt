# only.py: of the game assets our mod points at, which are used by no other aircraft, weapon or HUD of the game than the attack helicopter's?
import re,os,collections,sys
root='UnityProject/Assets/Blueprinter/_donotship'; name={}; users=collections.defaultdict(set); pat=re.compile(r'guid: (\w{32})')
files=[]
for d,_,fs in os.walk(root):
    for f in fs:
        p=os.path.join(d,f)
        if f.endswith('.meta'):
            m=pat.search(open(p,encoding='utf-8',errors='replace').read(400))
            if m: name[m[1]]=f[:-5].replace('_PLACEHOLDER','')
        elif f.endswith(('.prefab','.asset','.mat','.controller')) and os.path.getsize(p)<60e6: files.append(p)
for p in files:
    for g in set(pat.findall(open(p,encoding='utf-8',errors='replace').read())): users[g].add(os.path.basename(p))
want=[re.split(r'\s{2,}',l.strip())[1] for l in open('.cache/ties21.txt',encoding='utf-8') if len(re.split(r'\s{2,}',l.strip()))>2]
back=collections.defaultdict(list)
for g,n in name.items(): back[n].append(g)
print(len(files),'files',len(want),'assets')
for w in want:
    u=set().union(*[users[g] for g in back.get(w,[])]) if w in back else set(); other=[x for x in u if not re.search(r'(?i)attackhelo|chicane',x)]
    if not other: print(w,'|',sorted(u)[:5])
