# headless.py: copies of the picture tests without their pictures (tests/v40h), so four can run side by side
import glob,os,re,shutil
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','tests')); os.makedirs('v40h',exist_ok=True); n=0
for f in glob.glob('v40/*'):
    b=os.path.basename(f)
    if not f.endswith('.jsonc'): shutil.copy(f,'v40h/'+b); continue
    s=open(f,encoding='utf-8').read(); s=re.sub(r'\{\s*"screenshot"\s*:\s*\{[^{}]*\}\s*\}\s*,?','',s); s=re.sub(r',(\s*\])',r'\1',s); open('v40h/'+b,'w',encoding='utf-8',newline='').write(s); n+=1
print(n,'tests')
