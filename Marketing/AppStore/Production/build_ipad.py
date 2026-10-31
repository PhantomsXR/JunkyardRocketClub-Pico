from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
from pathlib import Path
p=Path(__file__).parent; w,h=2732,2048
bg=ImageOps.fit(Image.open(p/'generated-workshop-background.png').convert('RGB'),(w,h),method=Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(14)).convert('RGBA')
bg=Image.alpha_composite(bg,Image.new('RGBA',(w,h),(7,25,27,165)))
font='/System/Library/Fonts/STHeiti Medium.ttc';title=ImageFont.truetype(font,76);subfont=ImageFont.truetype(font,34);tag=ImageFont.truetype(font,29)
items=[('01-workshop','组装你的水火箭','瓶子、尾翼和喷嘴，自己搭配'),('02-prepare','调整水量和压力','每一次改变，都可能影响飞行'),('03-pad','准备好了，发射！','把你的设计送上发射架'),('04-result','改一改，再飞一次','查看试飞结果，挑战更高纪录')]
outdir=p/'iPad-13';outdir.mkdir(exist_ok=True)
for key,headline,sub in items:
 out=bg.copy();d=ImageDraw.Draw(out);d.rounded_rectangle((115,40,135,175),radius=9,fill='#f36e46');d.text((165,38),headline,font=title,fill='#fff8df');d.text((170,132),sub,font=subfont,fill='#e6ead3')
 brand='破烂火箭社  /  JUNKYARD ROCKET CLUB';box=d.textbbox((0,0),brand,font=tag);d.text((w-140-(box[2]-box[0]),95),brand,font=tag,fill='#e6ead3')
 raw=Image.open(p/'iPad-raw'/f'{key}.png').convert('RGB');shot=raw.resize((2320,1739),Image.Resampling.LANCZOS);x=(w-shot.width)//2;y=245
 shadow=Image.new('RGBA',(w,h));s=ImageDraw.Draw(shadow);s.rounded_rectangle((x-7,y-7,x+shot.width+7,y+shot.height+7),radius=15,fill=(0,0,0,180));out=Image.alpha_composite(out,shadow.filter(ImageFilter.GaussianBlur(18)));out.paste(shot,(x,y));out.convert('RGB').save(outdir/f'{key}.png',optimize=True)
