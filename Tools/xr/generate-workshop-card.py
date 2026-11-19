"""Deterministic physical reference, not an AI-generated/fake QR. pip install qrcode pillow opencv-python-headless."""
from pathlib import Path
import json, random
import qrcode
from PIL import Image, ImageDraw
root=Path(__file__).resolve().parents[2]
out=root/'Design/XRSharedObserver';out.mkdir(exist_ok=True)
image=Image.new('RGB',(2400,1800),'#fffdf6');draw=ImageDraw.Draw(image);svg=[]
def polygon(points,fill):
 draw.polygon(points,fill=fill);svg.append('<polygon points="'+ ' '.join(f'{x/10},{y/10}' for x,y in points)+'" fill="'+fill+'"/>')
def rect(box,fill):
 draw.rectangle(box,fill=fill);x,y,x2,y2=box;svg.append(f'<rect x="{x/10}" y="{y/10}" width="{(x2-x)/10}" height="{(y2-y)/10}" fill="{fill}"/>')
def ellipse(box,fill):
 draw.ellipse(box,fill=fill);x,y,x2,y2=box;svg.append(f'<ellipse cx="{(x+x2)/20}" cy="{(y+y2)/20}" rx="{(x2-x)/20}" ry="{(y2-y)/20}" fill="{fill}"/>')
rect((0,0,750,1800),'#183f40')
# Asymmetric Meadow landscape + rocket artwork, with corners spread throughout.
polygon([(30,1700),(110,1100),(260,1320),(400,820),(730,1510),(730,1760)],'#71aa86')
polygon([(0,1800),(0,1510),(170,1400),(300,1520),(480,1370),(750,1600),(750,1800)],'#d6e4aa')
ellipse((80,80,360,360),'#f6c75a')
polygon([(340,660),(450,280),(560,650),(545,1130),(355,1130)],'#f9f0d5')
polygon([(340,660),(450,280),(560,650)],'#ed8966')
polygon([(355,870),(210,1160),(350,1090)],'#ed8966');polygon([(545,870),(690,1230),(550,1090)],'#ed8966')
ellipse((388,690,513,815),'#183f40');ellipse((409,708,491,787),'#92cbd4')
polygon([(385,1140),(450,1420),(510,1140)],'#efbd53')
rng=random.Random(73519)
for i in range(42):
 x=rng.randint(35,700);y=rng.randint(40,1750)
 if 195<x<700 and 260<y<1460:continue
 size=rng.randint(12,37);color=rng.choice(['#c8dfaa','#f6d780','#81b5ae','#faf4d5'])
 polygon([(x,y-size),(x+size,y),(x-5,y+size),(x-size,y+size//3)],color)
# QR geometric centre = (+40mm,0,0) from full card centre.
qr=qrcode.QRCode(version=2,error_correction=qrcode.constants.ERROR_CORRECT_M,box_size=48,border=0);qr.add_data('jrc-tabletop-card-v1');qr.make(fit=False)
matrix=qr.get_matrix();assert len(matrix)==25
# 120mm coded square; 19.2mm quiet zone each side; not the full QR white container.
rect((808,108,2392,1692),'#ffffff')
for y,row in enumerate(matrix):
 for x,value in enumerate(row):
  if value:rect((1000+x*48,300+y*48,1000+(x+1)*48,300+(y+1)*48),'#122c2b')
path=out/'WorkshopCard-240x180mm.png';image.save(path,dpi=(254,254))
(out/'WorkshopCard-240x180mm.svg').write_text('<svg xmlns="http://www.w3.org/2000/svg" width="240mm" height="180mm" viewBox="0 0 240 180"><rect width="240" height="180" fill="#fffdf6"/>'+''.join(svg)+'</svg>')
(root/'JunkyardRocketClub/Assets/JunkyardRocketClub/Art/SharedCard/WorkshopCard.png').write_bytes(path.read_bytes())
# Verify real decoding from the final, full reference image, not only the source matrix.
import cv2
payload,points,_=cv2.QRCodeDetector().detectAndDecode(cv2.imread(str(path)))
assert payload=='jrc-tabletop-card-v1',payload
result={'payload':payload,'cardMetres':[.24,.18],'qrCodeMetres':.12,'qrCentreInCardMetres':[.04,0,0],'qrQuietZoneMm':19.2,'pixels':[2400,1800],'decoded':True}
(out/'card-specification.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result))
