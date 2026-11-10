"""Build a dimensional review diagram; this is not a headset simulator."""
import math
from pathlib import Path
from xml.sax.saxutils import escape

DEST = Path(__file__).with_name('fov-envelope.svg')
def extent(d, angle):
    return 2*d*math.tan(math.radians(angle/2))
def angle(size, distance):
    return math.degrees(2*math.atan(size/(2*distance)))

w65,h65=extent(650,43),extent(650,29)
w55,h55=extent(550,43),extent(550,29)
elements=[]
def e(tag, attrs, content=None):
    values=' '.join(f'{key}="{escape(str(value), {chr(34): "&quot;"})}"' for key,value in attrs.items())
    elements.append(f'<{tag} {values}/>' if content is None else f'<{tag} {values}>{escape(str(content))}</{tag}>')
def text(x,y,t,cls='body',**attrs):
    e('text',{'x':x,'y':y,'class':cls,**attrs},t)
def rect(x,y,w,h,fill,stroke=None,**attrs):
    e('rect',{'x':x,'y':y,'width':w,'height':h,'fill':fill,**({'stroke':stroke} if stroke else {}),**attrs})
def line(x1,y1,x2,y2,stroke='#879581',**attrs):
    e('line',{'x1':x1,'y1':y1,'x2':x2,'y2':y2,'stroke':stroke,**attrs})

rect(0,0,1440,1110,'#f5f2e9')
text(52,47,'JUNKYARD ROCKET CLUB / MATERIAL INTERACTION / 2026.11.02','small')
text(52,103,'先装下当前任务，再决定摆多少材料','title')
text(52,142,'HoloLens 2 级有限显示视野校核 · 自然手部优先 · 几何示意，不是真实头显截图','muted')
text(52,200,'显示 FOV 参考框 43° × 29°','section')
text(800,200,'靠近时改单件，保留目标大小','section')

cx,cy=328,442
x65,y65=cx-w65/2,cy-h65/2
rect(x65,y65,w65,h65,'#e3e7dc','#7c8b76',**{'stroke-width':2})
rect(cx-180,cy-120,360,240,'#cbdac4','#587054',**{'stroke-width':2})
text(cx,cy-135,f'可见截面 {w65/10:.1f} × {h65/10:.1f} cm','muted',**{'text-anchor':'middle'})
text(cx,cy-86,'当前任务 36 × 24 cm','section',**{'text-anchor':'middle'})
for offset in [-90,0,90]:
    px=cx+offset
    rect(px-29,cy-35,58,80,'#e9ede2','#71856a',rx=14,**{'stroke-width':2})
    e('polygon',{'points':f'{px-18},{cy-35} {px},{cy-62} {px+18},{cy-35}','fill':'#ad5029'})
    rect(px-25,cy+58,50,40,'#f5f2e9','#71856a',rx=5)
text(cx,cy+142,'最多三件样品 · 当前项一块短信息签','muted',**{'text-anchor':'middle'})
text(cx,662,'短时近距操作 · 眼到任务中心 65 cm','body',**{'text-anchor':'middle'})
text(cx,696,f'工作区角宽 {angle(360,650):.1f}°，角高 {angle(240,650):.1f}°','small',**{'text-anchor':'middle'})

cx2=1060
rect(cx2-w55/2,cy-h55/2,w55,h55,'#e3e7dc','#7c8b76',**{'stroke-width':2})
rect(cx2-150,cy-100,300,200,'#cbdac4','#587054',**{'stroke-width':2})
text(cx2,cy-115,f'可见截面 {w55/10:.1f} × {h55/10:.1f} cm','muted',**{'text-anchor':'middle'})
rect(cx2-36,cy-65,72,100,'#e9ede2','#71856a',rx=18,**{'stroke-width':2})
e('polygon',{'points':f'{cx2-24},{cy-65} {cx2},{cy-96} {cx2+24},{cy-65}','fill':'#ad5029'})
rect(cx2-75,cy+50,55,40,'#f5f2e9','#71856a',rx=5)
rect(cx2+20,cy+50,55,40,'#f5f2e9','#71856a',rx=5)
text(cx2-47,cy+77,'返回','small',**{'text-anchor':'middle'})
text(cx2+47,cy+77,'选择','small',**{'text-anchor':'middle'})
text(cx2,cy+125,'按压目标保留尺寸，不把整套界面缩小','muted',**{'text-anchor':'middle'})
text(cx2,662,'眼到任务中心 55 cm · 单件示例','body',**{'text-anchor':'middle'})
text(cx2,696,'30 × 20 cm 包络仅作排布示例','small',**{'text-anchor':'middle'})

line(52,738,1388,738,'#c2cbbb')
text(52,785,'显示、追踪、触达分别检查','section')
text(52,823,'显示视野：当前材料、价格与确认能否被看见？')
text(52,858,'追踪状态：捏合、松手和指尖接触是否可靠？')
text(52,893,'人体触达：能否自然完成，不持续伸臂或前倾？')
text(52,938,'可见截面 = 2 × 距离 × tan（FOV / 2）','small')
text(52,969,'实际桌面有倾角和深度，最终校核三维投影。','small')
text(52,1004,'持续浏览与阅读：优先 1–1.2 m，手部射线捏合。','small')

text(800,785,'精度通过交互容错解决','section')
rect(837,821,90,90,'#dce5d5','#73886b',rx=18,**{'stroke-width':2,'stroke-dasharray':'6 5'})
e('polygon',{'points':'865,838 865,887 903,887','fill':'#ad5029','stroke':'#6f4b32','stroke-width':2})
line(937,854,983,854,'#73886b',**{'stroke-width':2})
text(998,851,'抓取域约 50–60 mm 起测','body')
text(998,883,'模型几何与物理尺寸保持原规则','small')
text(800,935,'先锁目标 → 唯一预览 → 主动松手提交')
text(800,969,'追踪丢失不等于松手，不触发扣款或安装。','small')

text(52,1040,'参考：Microsoft Direct manipulation / Button；HoloLens 2 显示视野参考相关研究的设备表。','small')
text(52,1074,'本图只验证角度与排布关系；距离、抓取域、目标尺寸与舒适度均需目标头显佩戴验证。','small')

header='<svg xmlns="http://www.w3.org/2000/svg" width="1440" height="1110" viewBox="0 0 1440 1110" role="img" aria-labelledby="title desc"><title id="title">材料操作工作区与有限视野校核</title><desc id="desc">在43乘29度参考显示视野下比较65厘米处三件样品与55厘米处单件布局，强调手部追踪、显示和触达是不同约束。</desc><style>text{font-family:"PingFang SC","Noto Sans CJK SC",sans-serif;fill:#29362d;font-size:18px}.title{font-size:34px;font-weight:500}.section{font-size:22px;font-weight:500}.muted{fill:#53634f}.small{font-size:16px;fill:#53634f}</style>'
DEST.write_text(header+'\n'+'\n'.join(elements)+'\n</svg>')
print(f'65cm: {w65/10:.2f} x {h65/10:.2f} cm; work: {angle(360,650):.2f} x {angle(240,650):.2f} degrees')
print(f'55cm: {w55/10:.2f} x {h55/10:.2f} cm')
