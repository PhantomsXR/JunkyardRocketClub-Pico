const fs=require('fs'),path=require('path'),sharp=require('sharp');
const a=[], W=1440,H=900;
const rect=(x,y,w,h,c,rx=0,stroke='none')=>a.push(`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${c}" stroke="${stroke}"/>`);
const text=(x,y,s,size=20,c='#153f32',weight=400)=>a.push(`<text x="${x}" y="${y}" font-size="${size}" fill="${c}" font-weight="${weight}">${s}</text>`);
rect(0,0,W,H,'#eeeadd');text(48,49,'旧物火箭俱乐部 / BOOM 组件交互 V4',17,'#627969');
text(48,98,'目录变长，检视窗口保持大小',34,'#153f32',700);
text(48,133,'款式浏览和已装实例独立；24 / 96 为容量示例，不是现有游戏内容。',20,'#627969');
const names=['小尾翼','大尾翼','纸板翼','后掠翼','短尾翼','竞速翼'];
[6,24,96].forEach((n,k)=>{
const x=48+k*456,y=190;
text(x,y-18,k===0?'6 款 · 现有尾翼目录':n+' 款 · 容量示例',22,'#153f32',700);
rect(x,y,414,502,'#143d30',15,'#b19a61');
text(x+20,y+36,'更换尾翼',26,'#f8edcb',700);
rect(x+20,y+52,250,38,'#204e3b',6,'#78917d');text(x+32,y+78,'搜索名称 / 标签',16,'#d1d7bf');
text(x+290,y+77,'全部 '+n,17,'#efbf52');
a.push(`<defs><clipPath id="c${k}"><rect x="${x+20}" y="${y+105}" width="365" height="213" rx="4"/></clipPath></defs><g clip-path="url(#c${k})">`);
for(let i=0;i<6;i++){
let xx=x+20+(i%2)*184, yy=y+105+Math.floor(i/2)*91;
rect(xx,yy,172,82,i===1?'#365738':'#204735',6,i===1?'#ffc64f':'#607c66');
let color=i===0?'#ed553b':i===2?'#bc975d':'#4284b8';
a.push(`<path d="M${xx+55} ${yy+49} L${xx+112} ${yy+14} V${yy+49} Z" fill="${color}" stroke="#cfddc2"/>`);
text(xx+48,yy+72,names[i],17,'#f7ebcd',i===1?700:400);
}
a.push('</g>');
rect(x+393,y+105,4,213,'#436851',2);rect(x+393,y+105,4,Math.max(20,213*4.7/n),'#f0c96d',2);
text(x+20,y+344,'共 '+n+' 款  ·  向下滚动继续浏览',16,'#c6d0b4');
a.push(`<path d="M${x+20} ${y+358}H${x+394}" stroke="#657f65"/>`);
text(x+20,y+387,'大尾翼 · 候选预览',22,'#fff0c5',700);
text(x+20,y+416,'质量 8 → 18 g',18,'#f4e6c3');
text(x+210,y+416,'面积 100 → 170 cm²',16,'#f4e6c3');
rect(x+20,y+439,140,43,'#204735',6,'#809476');text(x+70,y+468,'取消',20,'#f4e6c3');
rect(x+172,y+439,222,43,'#f2bd46',6);text(x+230,y+468,'确认更换',20,'#153f32',700);
});
rect(48,736,1326,111,'#dde3d3',12);
text(72,773,'已装实例也不固定为 3 片',23,'#153f32',700);
text(72,812,'选中“尾翼 · 第 7 / 12 片” → 只操作该实例；密集时展开分组、环绕检视，浮签仍只显示一个。',19);
text(48,881,'设计规范示意 / 原生 SVG 绘制 / 未接入 Unity',15,'#627969');
const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}"><g font-family="Noto Sans CJK SC,sans-serif">${a.join('')}</g></svg>`;
fs.writeFileSync(path.join(__dirname,'05-catalog-capacity.svg'),svg);
sharp(Buffer.from(svg)).png().toFile(path.join(__dirname,'05-catalog-capacity.png'));

