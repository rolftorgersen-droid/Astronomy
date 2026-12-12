import json,math,sys,os,subprocess
import numpy as np
from PIL import Image,ImageFilter
Image.MAX_IMAGE_PIXELS=None
sel=json.load(open('/tmp/work/sel2.json'))
mes={}
for line in open('/home/claude/astronomy/src/Astronomy/Data/messier.tsv',encoding='utf-8'):
    f=line.rstrip('\n').split('\t')
    if f[0].isdigit(): mes[int(f[0])]=(float(f[2]),float(f[3]))
os.makedirs('/tmp/dl',exist_ok=True); os.makedirs('/tmp/out3',exist_ok=True)
BASE={'eso':'https://cdn.eso.org/images/{k}/{id}.jpg','hubble':'https://esahubble.org/media/archives/images/{k}/{id}.jpg','noir':'https://storage.noirlab.edu/media/archives/images/{k}/{id}.jpg'}
def get(src,idd,kind):
    p=f'/tmp/dl/{src}_{idd}_{kind}.jpg'
    if not os.path.exists(p) or os.path.getsize(p)<5000:
        subprocess.run(['curl','-sS','-m','900','-o',p,BASE[src].format(k=kind,id=idd)],check=True)
    if os.path.getsize(p)<5000: raise RuntimeError('tom fil')
    return p
def process(m):
    r=sel[str(m)]; sp=r['sp']; W,H=r['W'],r['H']; s=r['scale']; R=-(sp.get('Rotation') or 0)
    crop_pix_full=r['crop']/60/s
    kind='screen' if crop_pix_full*min(1280/max(W,H),1)>=650 else 'large'
    im=Image.open(get(r['src'],r['id'],kind)).convert('RGB')
    f=im.size[0]/W
    ra0,dec0=sp['ReferenceValue']; ra,dec=mes[m]
    a0,d0,a,d=map(math.radians,(ra0,dec0,ra,dec))
    cosc=math.sin(d0)*math.sin(d)+math.cos(d0)*math.cos(d)*math.cos(a-a0)
    xi=math.degrees(math.cos(d)*math.sin(a-a0)/cosc); eta=math.degrees((math.cos(d0)*math.sin(d)-math.sin(d0)*math.cos(d)*math.cos(a-a0))/cosc)
    mirror=sp['Scale'][0]>0
    Rr=math.radians(R); up=(math.sin(Rr),math.cos(Rr)); right=(-math.cos(Rr),math.sin(Rr))
    if mirror: right=(-right[0],-right[1])
    dx=(xi*right[0]+eta*right[1])/s; dyup=(xi*up[0]+eta*up[1])/s
    rx,ry=sp['ReferencePixel']
    ox=(rx+dx)*f; oy=((H-ry)-dyup)*f
    half=crop_pix_full*f/2
    c=im.crop((int(ox-half*1.5),int(oy-half*1.5),int(ox+half*1.5),int(oy+half*1.5)))
    if mirror: c=c.transpose(Image.FLIP_LEFT_RIGHT)
    c=c.rotate(R if not mirror else -R, resample=Image.BICUBIC)
    cw=c.size[0]; c=c.crop((int(cw/2-half),int(cw/2-half),int(cw/2+half),int(cw/2+half)))
    n=min(1024,c.size[0]); c=c.resize((n,n),Image.LANCZOS)
    # mjuk kant, svart himmel, ljusa upp svaga bilder
    a=np.asarray(c).astype(np.float32)/255
    valid=Image.fromarray(((a.sum(2)>0.02)*255).astype(np.uint8))
    k=max(3,n//80)|1
    valid=valid.filter(ImageFilter.MinFilter(k)).filter(ImageFilter.GaussianBlur(n/60))
    mk=np.asarray(valid).astype(np.float32)/255
    yy,xx=np.mgrid[0:n,0:n]; rr=np.hypot(xx-(n-1)/2,yy-(n-1)/2)/(n/2)
    circ=np.clip((0.99-rr)/0.2,0,1); circ=circ*circ*(3-2*circ)
    lum=a.max(2); sel_=lum[mk>0.5]
    bl=np.percentile(sel_,15) if sel_.size else 0
    a=np.clip((a-bl)/(1-bl),0,1)
    mx=a.max(2); vals=mx[(mx>0.03)&(mk>0.5)]
    if vals.size:
        p=np.percentile(vals,99.7)
        if p<0.85: a=np.clip(a/max(p,0.2)*0.95,0,1)
    kk=2.5; a=np.arcsinh(a*kk)/np.arcsinh(kk)
    a=a*(mk*circ)[...,None]
    Image.fromarray((a*255+0.5).astype(np.uint8)).save(f'/tmp/out3/m{m}.jpg',quality=88)
    return kind,n
if __name__=='__main__':
    only=sys.argv[1] if len(sys.argv)>1 else None
    for m in sorted(map(int,sel)):
        if only and sel[str(m)]['src']!=only: continue
        try: print(m,process(m),flush=True)
        except Exception as e: print(m,'FEL',e,flush=True)
