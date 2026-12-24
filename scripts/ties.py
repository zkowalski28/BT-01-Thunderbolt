# Lists every link from the mod's own files to assets of the game (the _donotship placeholders), with the object and field that holds it.
import sys,re,os,collections
root=sys.argv[1]; guid={}
for d,_,fs in os.walk(os.path.join(root,'Assets','Blueprinter','_donotship')):
    for f in fs:
        if f.endswith('.meta'):
            with open(os.path.join(d,f),encoding='utf-8',errors='replace') as h: m=re.search(r'guid: (\w{32})',h.read(400))
            if m: guid[m[1]]=(os.path.basename(d),f[:-5].replace('_PLACEHOLDER',''))
mod=sys.argv[2]; hits=collections.defaultdict(set)
for d,_,fs in os.walk(mod):
    for f in fs:
        if not f.endswith(('.prefab','.asset','.mat','.controller')): continue
        s=open(os.path.join(d,f),encoding='utf-8',errors='replace').read(); names={}
        blocks=re.split(r'(?m)^--- ',s)
        for b in blocks:
            m=re.match(r'!u!1 &(-?\d+)',b)
            if m: n=re.search(r'm_Name: (.*)',b); names[m[1]]=n[1] if n else '?'
        for b in blocks:
            g=re.search(r'm_GameObject: \{fileID: (-?\d+)',b); who=names.get(g[1],'') if g else ''
            key=''
            for l in b.split('\n'):
                k=re.match(r'\s*-?\s*(\w+):',l); key=k[1] if k and k[1]!='fileID' else key
                if key in('m_Script',): continue
                for x in re.findall(r'guid: (\w{32})',l):
                    if x in guid: hits[guid[x]].add(f'{f.rsplit(".",1)[0]}:{who}.{key}')
for (kind,name),w in sorted(hits.items()): print(f'{kind:16} {name:46} {len(w):3}  '+'; '.join(sorted(w)[:3])[:170])
