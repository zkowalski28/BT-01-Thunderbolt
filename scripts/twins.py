# finds objects with the same name under the same parent that both use one of the game's own materials, meshes or sounds: Blueprinter restores those by path, so only the first gets them back. usage: twins.py <mod folder> <UnityProject/Assets>
import re,sys,os,glob,collections
mod,assets=sys.argv[1:3]; stock=set()
for d,_,fs in os.walk(os.path.join(assets,'Blueprinter','_donotship')):
    for f in fs:
        if f.endswith('.meta'):
            m=re.search(r'guid: (\w+)',open(os.path.join(d,f),errors='ignore').read(300))
            if m: stock.add(m[1])
bad=0
for p in glob.glob(mod+'/**/*.prefab',recursive=True):
    docs=re.split(r'^--- !u!(\d+) &(-?\d+).*$',open(p,errors='ignore').read(),flags=re.M); name={};go={};par={};uses=collections.defaultdict(set)
    for i in range(1,len(docs),3):
        k,i_,b=docs[i:i+3]
        if k=='1': name[i_]=re.search(r'm_Name: (.*)',b)[1]; continue
        g=re.search(r'm_GameObject: {fileID: (-?\d+)',b); g=g and g[1]
        if k in('4','224'): go[i_]=g; f=re.search(r'm_Father: {fileID: (-?\d+)',b); par[g]=f[1] if f else '0'
        elif k!='114' or True:
            for x in re.findall(r'guid: (\w+)',re.sub(r'm_Script:.*','',b)):
                if x in stock: uses[g].add(k)
    group=collections.defaultdict(list)
    for g in name: group[(par.get(g),name[g])].append(g)
    for (f,n),gs in group.items():
        def under(g): # anything stock at or below it
            if uses[g]: return True
            t=[k for k,v in go.items() if v==g]; return any(under(c) for c in par if par[c] in t)
        if len(gs)>1 and any(under(g) for g in gs): bad+=1; print(os.path.basename(p),'|',name.get(go.get(f),'root'),'/',n,'x',len(gs))
print(bad,'groups of twins')
