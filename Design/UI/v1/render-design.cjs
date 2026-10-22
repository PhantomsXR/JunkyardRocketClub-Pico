const fs=require('fs'),path=require('path'),sharp=require('sharp');
const out=__dirname;
const C={bg:'#e9e8df',paper:'#f6efdc',ink:'#253f35',muted:'#697567',rule:'#c8c1ad',pine:'#2f5544',gold:'#b68b4b',wash:'#dce3d7',blue:'#386d91'};
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
let a=[];
function r(x,y,w,h,fill,rx=0,stroke='none',sw=1,extra=''){a.push(`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}" ${extra}/>`)}
function t(x,y,s,size=24,fill=C.ink,weight=400,extra=''){a.push(`<text x="${x}" y="${y}" font-size="${size}" fill="${fill}" font-weight="${weight}" ${extra}>${esc(s)}</text>`)}
function l(x,y,x2,y2,color=C.rule,sw=1,extra=''){a.push(`<line x1="${x}" y1="${y}" x2="${x2}" y2="${y2}" stroke="${color}" stroke-width="${sw}" ${extra}/>`)}
function poly(p,fill,stroke='none',sw=1,extra=''){a.push(`<polygon points="${p}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}" ${extra}/>`)}
function circle(x,y,rad,fill,stroke='none',sw=1){a.push(`<circle cx="${x}" cy="${y}" r="${rad}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}"/>`)}
function start(n,title,sub){a=[];r(0,0,1920,1200,C.bg);t(76,57,'旧物火箭俱乐部  /  部件检视专项',19,C.muted,500);t(1844,57,n,19,C.muted,500,'text-anchor="end"');t(76,131,title,46,C.ink,700);t(76,177,sub,23,C.muted);}
function end(){l(76,1140,1844,1140);t(76,1174,'UI DESIGN V1 · 2026.10.20 · 设计提案，尚未接入游戏',17,C.muted);t(1844,1174,'奶油纸 / 深松绿 / 黄铜  ·  信息先于装饰',17,C.muted,400,'text-anchor="end"');return `<svg xmlns="http://www.w3.org/2000/svg" width="1920" height="1200" viewBox="0 0 1920 1200"><defs><filter id="shadow" x="-20%" y="-20%" width="140%" height="150%"><feDropShadow dx="0" dy="10" stdDeviation="12" flood-color="#273b2c" flood-opacity=".12"/></filter></defs><g font-family="Noto Sans CJK SC, sans-serif">${a.join('')}</g></svg>`}
function btn(x,y,w,s,primary=true,disabled=false){r(x,y,w,51,disabled?'#d8dacd':primary?C.pine:C.paper,7,primary?'none':C.ink,1.5);t(x+w/2,y+33,s,22,disabled?'#858e7c':primary?'#fff5dc':C.ink,600,'text-anchor="middle"');}
function fin(x,y,color='#cc4a2f'){poly(`${x},${y+8} ${x+43},${y-15} ${x+55},${y+51} ${x+3},${y+51}`,color,C.ink,.8);l(x+5,y+10,x+5,y+47,'#e89b73',2)}
function card(x,y,label,state,locked=false){
 const w=420; t(x,y-30,label,22,C.ink,600);
 r(x+4,y+5,w,563,'#b5a07a',13);r(x,y,w,563,C.paper,13,'#c7b48c',1.5,'filter="url(#shadow)"');
 r(x+167,y-12,86,24,C.gold,4,'#8a7046',1);r(x+176,y-12,68,8,'#d4b076',2);
 t(x+25,y+35,locked?'尾翼  /  19':'尾翼  /  04',15,C.muted,500);t(x+w-25,y+35,'收起',17,C.muted,400,'text-anchor="end"');
 t(x+25,y+89,locked?'竞速尾翼':'小尾翼',38,C.ink,700);fin(x+w-90,y+62,locked?C.blue:'#cc4a2f');
 r(x+25,y+106,112,29,locked?'#e8ddc5':'#e0e9db',4);t(x+81,y+127,state,16,locked?'#906d3b':C.pine,600,'text-anchor="middle"');
 const stats=locked?[['质量','14','g'],['尾翼面积','120','cm²'],['强度','170','格'],['附加阻力','+0.035','']]:[['质量','8','g'],['尾翼面积','100','cm²'],['强度','65','格'],['附加阻力','+0.09','']];
 r(x+25,y+157,370,157,'none',6,C.rule);l(x+210,y+157,x+210,y+314);l(x+25,y+235,x+395,y+235);
 stats.forEach((s,i)=>{let xx=x+41+(i%2)*185,yy=y+182+Math.floor(i/2)*78;t(xx,yy,s[0],17,C.muted);t(xx,yy+43,s[1],31,C.ink,600);const unitX=xx+Math.max(24,s[1].length*19)+10;t(unitX,yy+43,s[2],19,C.ink,500)});
 t(x+25,y+349,locked?'低阻且强韧，但单件更重。':'尾部均匀分布，有助于稳定。',18,C.ink);t(x+25,y+379,locked?'比较高压与轻量两种构筑。':'更多尾翼也会增加质量与阻力。',18,C.muted);
 l(x+25,y+400,x+395,y+400);
 t(x+25,y+432,locked?'材料用量 20':'材料用量 8',18,C.ink,500);
 const foot=locked?'购价 135 金币 · 达到 50 m 解锁':state==='已装配'?'已计入构筑 · 拆下后可撤销':state==='台面散件'?'只操作台面上的这一件':'已拥有 · 取用免费';t(x+25,y+461,foot,17,C.muted);
 if(locked)btn(x+25,y+486,370,'尚未解锁',false,true);
 else if(state==='已装配'){btn(x+25,y+486,146,'拆下此件',false);btn(x+184,y+486,211,'继续拼装');}
 else btn(x+25,y+486,370,state==='台面散件'?'安装此件':'拿取一件');
}
async function save(name){const svg=end();fs.writeFileSync(path.join(out,name+'.svg'),svg);await sharp(Buffer.from(svg)).png().toFile(path.join(out,name+'.png'));}
(async()=>{
 start('02 / 03','查看信息时，先让人读懂这件部件。','同一套信息结构，根据实际对象状态改变操作；不把拿取、购买、安装、拆下堆在一起。');
 card(76,270,'01  取料架上的材料','已拥有');card(522,270,'02  工作台上的散件','台面散件');card(968,270,'03  火箭上的选中件','已装配');card(1414,270,'04  尚未解锁的材料','未解锁',true);
 t(76,903,'按部件类型显示真实参数',24,C.ink,600);t(1844,903,'示例数值读取自当前工程资产',17,C.muted,400,'text-anchor="end"');
 const types=[['瓶体','质量 · 容量 · 耐压 · 阻力 · 瓶高'],['尾翼','质量 · 面积 · 强度 · 附加阻力'],['喷嘴','质量 · 出口直径 · 出口面积'],['头锥','质量 · 阻力倍率'],['配重','质量 · 配平系数'],['加固','质量 · 增加耐压']];
 types.forEach((v,i)=>{let x=76+(i%3)*596,y=933+Math.floor(i/3)*84;r(x,y,572,65,'#f2f1e9',6);t(x+18,y+28,v[0],20,C.ink,600);t(x+90,y+28,v[1],18,C.muted);});
 await save('02-inspection-information-states');
 start('03 / 03','先保证有地方放，再显示信息。','固定检视坞 + 预留净空 + 开启前检查视线。图示为设计约束，不代表已验证的运行时效果。');
 r(76,223,1060,745,'#dce3d7',16);t(108,267,'侧面空间关系',24,C.ink,600);t(1104,267,'建议起点，需进 Unity 实测',17,C.muted,400,'text-anchor="end"');
 // World section: foreground on left, build surface and objects behind on right.
 poly('646,660 1072,660 1104,686 676,686','#ba8a52');poly('676,686 1104,686 1104,860 676,860','#967047');r(696,686,18,201,'#6d5138',2);r(1048,686,18,201,'#6d5138',2);t(885,811,'桌面 / 装配区',24,'#f5e6c8',600,'text-anchor="middle"');
 r(861,514,64,143,'#b8cec2',17,C.ink,2);poly('861,514 893,457 925,514',C.paper,C.ink,2);poly('861,592 835,644 861,635','#be5f3d',C.ink,1);poly('925,592 951,644 925,635','#be5f3d',C.ink,1);t(893,420,'选中部件保持原位',22,C.ink,500,'text-anchor="middle"');
 r(430,317,177,269,'none',10,C.pine,2,'stroke-dasharray="10 8"');t(518,301,'整块检视体积留空',20,C.pine,600,'text-anchor="middle"');
 poly('491,350 515,347 557,548 533,553',C.paper,C.ink,2);l(514,364,550,536,C.gold,4);circle(551,529,8,C.gold,C.ink,1);l(551,536,633,650,C.gold,13);r(630,643,44,39,C.gold,5,C.ink,1);l(652,680,652,713,C.ink,4);r(638,708,30,9,C.ink,3);
 circle(233,371,29,'#f0eee2',C.ink,2);circle(244,371,10,C.ink);poly('256,358 281,370 256,383',C.ink);t(234,435,'玩家视线',21,C.ink,500,'text-anchor="middle"');
 l(281,370,494,352,C.pine,2,'stroke-dasharray="7 7"');l(281,370,535,551,C.pine,2,'stroke-dasharray="7 7"');poly('282,371 493,353 533,551','#476d5220');
 l(589,553,589,660,C.pine,2);l(579,553,600,553,C.pine,2);l(579,660,600,660,C.pine,2);t(605,611,'≥10 cm',20,C.pine,600);
 l(554,721,646,721,C.pine,2);l(554,711,554,731,C.pine,2);l(646,711,646,731,C.pine,2);t(600,757,'约15 cm',20,C.pine,600,'text-anchor="middle"');
 t(108,913,'纸面、背板、支架是一个整体；正文不漂在道具内部。',23,C.ink,500);
 const rules=[['01','先选固定锚点','检视位与装配区分开；关闭时回到侧边收纳。'],['02','检查整块体积','包含背板、按钮和边框，不只检查中心点。'],['03','检查可读视线','物体挡住按钮时，不允许隔物点击。'],['04','受阻时有明确退路','开启前可选备用位；都受阻时提示清空检视位。']];
 rules.forEach((v,i)=>{let y=244+i*179;circle(1216,y+21,22,i===0?C.pine:'#d7dfd1');t(1216,y+28,v[0],17,i===0?C.paper:C.pine,600,'text-anchor="middle"');t(1260,y+29,v[1],29,C.ink,600);t(1260,y+71,v[2].slice(0,19),21,C.muted);if(v[2].length>19)t(1260,y+105,v[2].slice(19),21,C.muted);if(i<3)l(1194,y+140,1844,y+140);});
 r(76,1000,1768,93,C.ink,10);t(104,1039,'手机：进入检视近景，部件与夹板分列。',23,C.paper,500);t(104,1075,'正文目标 ≥18 逻辑像素，触区目标 ≥48；按实际预览验证。',18,'#bac8b5');t(1020,1039,'XR：固定世界位置，头动时不追着人漂移。',23,C.paper,500);t(1020,1075,'保留正常深度遮挡；手部移开后恢复可点，不使用穿透渲染。',18,'#bac8b5');
 await save('03-inspection-spatial-rules');
 console.log('Rendered two editable SVG boards and PNG previews.');
})();
