# Hämtar och bearbetar bilder av Messierobjekt från ESA/Hubble (CC BY 4.0) till src/Astronomy/Assets/Dso.
# Steg: 1) hämta flödet https://esahubble.org/images/d2d/?page=1..N till /tmp/d2d, 2) välj bild per objekt,
# 3) beskär, vrid norr uppåt och skala ned, 4) mjuk kant och svart himmel. Körs med python3.

# ---- välj
import json,re,collections,glob,math,sys
spat={};meta={}
for f in glob.glob('/tmp/d2d/p*.json'):
    d=json.load(open(f))
    for c in d['Collections']:
        for a in c.get('Assets',[]):
            od=a.get('ObservationData') or {}
            sp=od.get('Spatial')
            if sp: spat[c['ID']]=sp
            meta[c['ID']]=dict(title=c.get('Title',''),credit=c.get('Credit',''),rights=c.get('Rights',''),names=(c.get('Subject') or {}).get('Name') or [],fac=od.get('Facility') or [],url=c.get('ReferenceURL'))
mes={}
for line in open('/home/claude/astronomy/src/Astronomy/Data/messier.tsv',encoding='utf-8'):
    f=line.rstrip('\n').split('\t')
    if not f[0].isdigit(): continue
    num=lambda s: float(s) if s else float('nan')
    mes[int(f[0])]=dict(other=f[1],ra=num(f[2]),dec=num(f[3]),type=f[4],size=num(f[7]))
def keys_for(m):
    k={'M%d'%m,'M %d'%m,'MESSIER %d'%m,'MESSIER%d'%m}
    o=mes[m]['other'].upper().replace(' ','')
    if o.startswith('NGC'): k|={'NGC%s'%o[3:]}
    return k
def norm(n): return n.upper().replace(' ','').replace('MESSIER','M')
idx=collections.defaultdict(set)
for i,mt in meta.items():
    for n in mt['names']: idx[norm(n)].add(i)
def pix(sp,ra,dec):
    # TAN projection inverse: sky -> pixel
    ra0,dec0=[math.radians(v) for v in sp['ReferenceValue']]; r=math.radians(ra); d=math.radians(dec)
    cosc=math.sin(dec0)*math.sin(d)+math.cos(dec0)*math.cos(d)*math.cos(r-ra0)
    xi=math.cos(d)*math.sin(r-ra0)/cosc; eta=(math.cos(dec0)*math.sin(d)-math.sin(dec0)*math.cos(d)*math.cos(r-ra0))/cosc
    xi,eta=math.degrees(xi),math.degrees(eta)
    sx,sy=sp['Scale']; rot=math.radians(sp.get('Rotation',0) or 0)
    # intermediate (deg) -> pixel offsets; AVM: x increases with -RA if scale x negative; rotation applied
    dx=( xi*math.cos(rot)+eta*math.sin(rot))/sx
    dy=(-xi*math.sin(rot)+eta*math.cos(rot))/sy
    px=sp['ReferencePixel'][0]+dx; py=sp['ReferencePixel'][1]+dy
    return px,py  # py measured from bottom (AVM convention)
res={}
for m in sorted(mes):
    size=mes[m]['size']; size=5 if math.isnan(size) else size
    ids=set()
    for k in keys_for(m): ids|=idx.get(norm(k),set())
    best=None
    for i in ids:
        sp=spat.get(i); mt=meta[i]
        if not sp or not sp.get('Scale') or not sp.get('ReferenceDimension'): continue
        cr=mt['credit']
        if re.search(r'gendler|©|÷|copyright',cr,re.I): continue
        if 'Creative Commons' not in mt['rights']: continue
        if re.search(r'CXC|Chandra|Spitzer|JPL-Caltech|GALEX|XMM|Herschel|WISE|Webb|JWST|ALMA',cr+mt['title'],re.I): continue
        W,H=sp['ReferenceDimension']; sc=abs(sp['Scale'][0])
        fov=min(W,H)*sc*60
        if fov<0.3*size: continue
        try: px,py=pix(sp,mes[m]['ra'],mes[m]['dec'])
        except Exception: continue
        if not(0<=px<=W and 0<=py<=H): continue
        crop=min(fov, max(1.8*size, size+3))
        cpx=crop/60/sc
        cov=min(1,fov/size); score=cov*0.6+min(cpx,1600)/1600*0.25
        if any('Hubble' in f for f in mt['fac']): score+=0.2
        if best is None or score>best[0]: best=(score,i,fov,crop,px,py,W,H,sc)
    if best:
        s,i,fov,crop,px,py,W,H,sc=best
        res[m]=dict(id=i,fov=fov,crop=crop,px=px,py=py,W=W,H=H,scale=sc,rot=spat[i].get('Rotation',0),credit=meta[i]['credit'].replace('\r','').replace('\n',' ').strip(),title=meta[i]['title'],url=meta[i]['url'])
print(len(res),sorted(res))
missing=[m for m in mes if m not in res]; print('missing',missing)
json.dump(res,open('/tmp/work/sel.json','w'),indent=1)
for m,r in res.items(): print(m,r['id'],round(r['fov'],1),round(r['crop'],1),int(r['crop']/60/r['scale']),r['credit'][:50])

# ---- bearbeta
import json,math,sys,os,subprocess
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
sel=json.load(open('/tmp/work/sel.json'))
mes={}
for line in open('/home/claude/astronomy/src/Astronomy/Data/messier.tsv',encoding='utf-8'):
    f=line.rstrip('\n').split('\t')
    if f[0].isdigit(): mes[int(f[0])]=(float(f[2]),float(f[3]))
os.makedirs('/tmp/dl',exist_ok=True); os.makedirs('/tmp/out',exist_ok=True)
def get(idd,kind):
    p=f'/tmp/dl/{idd}_{kind}.jpg'
    if not os.path.exists(p) or os.path.getsize(p)<1000:
        subprocess.run(['curl','-sS','-m','600','-o',p,f'https://esahubble.org/media/archives/images/{kind}/{idd}.jpg'],check=True)
    return p
def process(m, bottom_origin=True):
    r=sel[str(m)]; idd=r['id']; W,H=r['W'],r['H']; s=r['scale']; R=-(r['rot'] or 0)
    crop_pix_full=r['crop']/60/s
    kind='screen' if crop_pix_full*min(1280/max(W,H),1)>=700 else 'large'
    p=get(idd,kind); im=Image.open(p).convert('RGB')
    f=im.size[0]/W
    sp=json.load(open('/tmp/work/spat.json'))[idd]
    ra0,dec0=sp['ReferenceValue']; ra,dec=mes[m]
    a0,d0,a,d=map(math.radians,(ra0,dec0,ra,dec))
    cosc=math.sin(d0)*math.sin(d)+math.cos(d0)*math.cos(d)*math.cos(a-a0)
    xi=math.degrees(math.cos(d)*math.sin(a-a0)/cosc); eta=math.degrees((math.cos(d0)*math.sin(d)-math.sin(d0)*math.cos(d)*math.cos(a-a0))/cosc)
    mirror=sp['Scale'][0]>0
    Rr=math.radians(R)
    up=(math.sin(Rr),math.cos(Rr)); right=(-math.cos(Rr),math.sin(Rr))
    if mirror: right=(-right[0],-right[1])
    dx=(xi*right[0]+eta*right[1])/s; dyup=(xi*up[0]+eta*up[1])/s
    rx,ry=sp['ReferencePixel']; ry_top=(H-ry) if bottom_origin else ry
    ox=(rx+dx)*f; oy=(ry_top-dyup)*f
    half=crop_pix_full*f/2
    box=int(ox-half*1.5),int(oy-half*1.5),int(ox+half*1.5),int(oy+half*1.5)
    c=im.crop(box)  # pads black outside
    if mirror: c=c.transpose(Image.FLIP_LEFT_RIGHT)
    c=c.rotate(R if not mirror else -R, resample=Image.BICUBIC)
    cw=c.size[0]; c=c.crop((int(cw/2-half),int(cw/2-half),int(cw/2+half),int(cw/2+half)))
    n=min(1024,c.size[0]); c=c.resize((n,n),Image.LANCZOS)
    c.save(f'/tmp/out/m{m}.jpg',quality=88)
    return kind,c.size

# ---- mjuk kant
import glob,numpy as np
from PIL import Image,ImageFilter
for f in glob.glob('/tmp/out/m*.jpg'):
    im=Image.open(f).convert('RGB'); a=np.asarray(im).astype(np.float32)/255
    n=a.shape[0]
    valid=Image.fromarray(((a.sum(2)>0.02)*255).astype(np.uint8))
    k=max(3,n//80)|1
    valid=valid.filter(ImageFilter.MinFilter(k)).filter(ImageFilter.GaussianBlur(n/60))
    m=np.asarray(valid).astype(np.float32)/255
    yy,xx=np.mgrid[0:n,0:n]; r=np.hypot(xx-(n-1)/2,yy-(n-1)/2)/(n/2)
    circ=np.clip((0.99-r)/0.2,0,1); circ=circ*circ*(3-2*circ)
    lum=a.max(2); bl=np.percentile(lum[m>0.5],15) if (m>0.5).any() else 0
    a=np.clip((a-bl)/(1-bl),0,1)*(m*circ)[...,None]
    Image.fromarray((a*255+0.5).astype(np.uint8)).save(f.replace('/tmp/out/','/tmp/out2/'),quality=87)
print('ok')
