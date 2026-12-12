import json,re,collections,glob,math,csv
have=set()
for line in open('/home/claude/astronomy/src/Astronomy/Assets/Dso/credits.tsv',encoding='utf-8'):
    if line[0].isdigit(): have.add(int(line.split('\t')[0]))
mes={}
for line in open('/home/claude/astronomy/src/Astronomy/Data/messier.tsv',encoding='utf-8'):
    f=line.rstrip('\n').split('\t')
    if not f[0].isdigit(): continue
    num=lambda s: float(s) if s else float('nan')
    mes[int(f[0])]=dict(other=f[1],ra=num(f[2]),dec=num(f[3]),type=f[4],size=num(f[7]))
items={}
for src,dirn in [('eso','/tmp/eso'),('noir','/tmp/noir'),('hubble','/tmp/d2d')]:
    for f in glob.glob(dirn+'/p*.json'):
        try: d=json.load(open(f))
        except Exception: continue
        for c in d['Collections']:
            sp=None;fac=[]
            for a in c.get('Assets',[]):
                od=a.get('ObservationData') or {}
                if od.get('Spatial'): sp=od['Spatial']; fac=od.get('Facility') or []
            items[(src,c['ID'])]=dict(src=src,id=c['ID'],title=c.get('Title',''),credit=c.get('Credit',''),rights=c.get('Rights',''),names=(c.get('Subject') or {}).get('Name') or [],sp=sp,fac=fac,url=c.get('ReferenceURL'))
print(len(items))
def norm(n): return re.sub(r'\s+','',n.upper()).replace('MESSIER','M')
def keys_for(m):
    k={'M%d'%m}
    o=norm(mes[m]['other'])
    if o.startswith('NGC') or o.startswith('IC'): k.add(o)
    return k
idx=collections.defaultdict(set)
for key,it in items.items():
    for n in it['names']: idx[norm(n)].add(key)
    for mm in re.findall(r'\b(?:M|Messier)\s?(\d{1,3})\b',it['title']): idx['M'+mm].add(key)
def tanpix(sp,ra,dec):
    a0,d0=map(math.radians,sp['ReferenceValue']); a,d=math.radians(ra),math.radians(dec)
    cosc=math.sin(d0)*math.sin(d)+math.cos(d0)*math.cos(d)*math.cos(a-a0)
    if cosc<=0: return None
    xi=math.degrees(math.cos(d)*math.sin(a-a0)/cosc); eta=math.degrees((math.cos(d0)*math.sin(d)-math.sin(d0)*math.cos(d)*math.cos(a-a0))/cosc)
    s=abs(sp['Scale'][0]); R=math.radians(-(sp.get('Rotation') or 0))
    up=(math.sin(R),math.cos(R)); right=(-math.cos(R),math.sin(R))
    if sp['Scale'][0]>0: right=(-right[0],-right[1])
    dx=(xi*right[0]+eta*right[1])/s; dyup=(xi*up[0]+eta*up[1])/s
    W,H=sp['ReferenceDimension']; rx,ry=sp['ReferencePixel']
    return rx+dx, (H-ry)-dyup
bad=re.compile(r'CXC|Chandra|Spitzer|JPL-Caltech|GALEX|XMM|Herschel|WISE|Webb|JWST|ALMA|APEX|VVV|VISTA|infrared|X-ray|radio|artist|illustration|©|copyright|Gendler',re.I)
res={}
for m in sorted(mes):
    if m in have: continue
    size=mes[m]['size']; size=8 if math.isnan(size) else size
    keys=set()
    for k in keys_for(m): keys|=idx.get(k,set())
    best=None
    for key in keys:
        it=items[key]; sp=it['sp']
        if not sp or not sp.get('Scale') or not sp.get('ReferenceDimension') or not sp.get('ReferenceValue'): continue
        if 'Creative Commons' not in it['rights']: continue
        if it['id'] in ('eso1504g','eso0304a'): continue
        if bad.search(it['credit']+' '+it['title']): continue
        if any(re.search(r'VISTA|infrared',f,re.I) for f in it['fac']): continue
        W,H=sp['ReferenceDimension']; sc=abs(sp['Scale'][0]); fov=min(W,H)*sc*60
        if fov<0.5*size: continue
        p=tanpix(sp,mes[m]['ra'],mes[m]['dec'])
        if not p or not(0<=p[0]<=W and 0<=p[1]<=H): continue
        crop=min(fov,max(1.6*size,size+3)); cpx=crop/60/sc
        cov=min(1,fov/size); score=cov*0.6+min(cpx,1600)/1600*0.3+(0.05 if it['src']=='eso' else 0)
        if cpx<300: score-=0.3
        if best is None or score>best[0]: best=(score,key,fov,crop,cpx)
    if best:
        s,key,fov,crop,cpx=best; it=items[key]
        res[m]=dict(src=it['src'],id=it['id'],fov=fov,crop=crop,W=it['sp']['ReferenceDimension'][0],H=it['sp']['ReferenceDimension'][1],scale=abs(it['sp']['Scale'][0]),credit=re.sub(r'\s+',' ',it['credit']).strip(),title=it['title'],url=it['url'],sp=it['sp'],cpx=cpx)
missing=[m for m in mes if m not in have and m not in res]
print('nya',len(res)); print('saknas',missing)
for m,r in sorted(res.items()): print(m,r['src'],r['id'],round(r['fov'],1),round(r['crop'],1),int(r['cpx']),r['credit'][:50],'|',r['title'][:40])
json.dump(res,open('/tmp/work/sel2.json','w'),indent=1)
