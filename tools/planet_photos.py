import numpy as np, json
from PIL import Image
src={'mercury':('PIA15160',None,'NASA/JHU APL/Carnegie Institution of Washington (MESSENGER)'),
     'venus':('PIA23791','right','NASA/JPL-Caltech (Mariner 10), bearbetning Kevin M. Gill'),
     'earth':('as17-148-22727',None,'NASA (Apollo 17-besättningen, 1972)'),
     'moon':('PIA00302',None,'NASA/JPL/USGS (Clementine)'),
     'mars':('PIA00407',None,'NASA/JPL/USGS (Viking)'),
     'jupiter':('PIA04866',None,'NASA/JPL/Space Science Institute (Cassini)'),
     'saturn':('PIA06193',None,'NASA/JPL/Space Science Institute (Cassini)'),
     'uranus':('PIA00032','left','NASA/JPL (Voyager 2)'),
     'neptune':('PIA01492',None,'NASA/JPL (Voyager 2)')}
meta={}
for pid,(nid,half,credit) in src.items():
    im=Image.open(f'/tmp/pl/{nid}.jpg').convert('RGB')
    if half=='left': im=im.crop((0,0,im.size[0]//2,im.size[1]))
    if half=='right': im=im.crop((im.size[0]//2+40,0,im.size[0],im.size[1]))
    a=np.asarray(im).astype(np.float32)/255
    lum=a.max(2); mask=lum>0.12
    ys,xs=np.nonzero(mask)
    x0,x1=np.percentile(xs,[0.2,99.8]); y0,y1=np.percentile(ys,[0.2,99.8])
    cx=(x0+x1)/2; cy=(y0+y1)/2
    if pid=='saturn': R=(x1-x0)/2/2.27; half_out=R*2.45
    elif pid=='jupiter':
        R=(y1-y0)/2/0.935; cx=x0+R  # vänstra kanten är upplyst
        half_out=R*1.12
    else:
        R=max(x1-x0,y1-y0)/2; half_out=R*1.12
    box=(int(cx-half_out),int(cy-half_out),int(cx+half_out),int(cy+half_out))
    c=im.crop(box).resize((1024,1024),Image.LANCZOS)
    b=np.asarray(c).astype(np.float32)/255
    bl=np.percentile(b.max(2),5); b=np.clip((b-bl)/(1-bl),0,1)
    Image.fromarray((b*255+0.5).astype(np.uint8)).save(f'/tmp/plout/{pid}.jpg',quality=90)
    meta[pid]=dict(id=nid,disk=R/half_out,credit=credit,url=f'https://images.nasa.gov/details/{nid}')
    print(pid,round(R/half_out,3))
json.dump(meta,open('/tmp/plout/meta.json','w'),indent=1,ensure_ascii=False)
