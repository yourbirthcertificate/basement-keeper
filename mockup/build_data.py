"""Mockup only: reads (never writes) the installed mods and makes mods.js + small thumbnails."""
import json,re,shutil,sys
import xml.etree.ElementTree as ET
from pathlib import Path
src=Path(sys.argv[1]); out=Path(sys.argv[2])
try: from PIL import Image
except ImportError: Image=None
mods=[]
for d in sorted(src.iterdir()):
    f=d/'metadata.xml'
    if not f.exists(): continue
    try: r=ET.fromstring(f.read_bytes())
    except ET.ParseError as e: print('skip',d.name,e); continue
    g=lambda k:(r.findtext(k) or '')
    raw=g('description')
    desc=re.sub(r'https?://\S+','',re.sub(r'\[/?[^\]]{1,200}\]','',g('description')))
    desc=re.sub(r'\s+',' ',desc).strip()[:260]
    name=g('name'); i=g('id'); th=''
    for p in sorted(d.iterdir()):
        if p.suffix.lower() in('.png','.jpg','.gif') and re.search('thumb|preview|icon',p.name,re.I):
            try:
                if Image:
                    im=Image.open(p).convert('RGBA'); im.thumbnail((160,160)); th=i+'.png'; im.save(out/'thumbs'/th)
                elif p.stat().st_size<1_500_000: th=i+p.suffix.lower(); shutil.copyfile(p,out/'thumbs'/th)
            except Exception as e: print('thumb',d.name,e); th=''
            if th: break
    mods.append(dict(n=name,id=i,v=g('version'),on=not(d/'disable.it').exists(),lua=(d/'main.lua').exists(),
        rg=bool(re.search(r'\bRGON\b',name) or re.search(r'(?<!longer )\brequires?\b[^.\n]{0,160}repentogon',raw,re.I)),t=[t.get('id') for t in r.findall('tag')],d=desc,th=th))
(out/'mods.js').write_text('window.MODS='+json.dumps(mods,ensure_ascii=False).replace('</','<\\/'),encoding='utf-8')
print(len(mods),'mods',sum(m['on'] for m in mods),'on',sum(bool(m['th']) for m in mods),'thumbs PIL',bool(Image))
