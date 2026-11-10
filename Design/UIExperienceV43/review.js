const screens=[
['工坊与装配','workshop','工坊 · 材料与火箭','取消左右两侧大面板。PC 与手机都采用底部零件托盘，火箭全屏展示，发射停靠在场景边缘。'],
['','part','部件 · 已装与多次安装','名称、价格、已装位置和“再装一组”同时可见。安装逻辑共用，不再分成两个互不相关的页面。'],
['','place','安装 · 空位与替换','第二节直接选择空位；占用位置显示替换含义。先点位置再安装，保留撤销。'],
['','prepare','准备 · 水量与自动充气','水量用瓶内空间图表达，普通玩家不必手动打气。气压与时序收进进阶入口。'],
['','gas','气体 · 对照实验','空气、氮气、氦气并排比较；选择明确，性能取舍简短说明，完整原理按需查看。'],
['飞行与结果','countdown','发射 · 统一倒计时','发射阶段只保留必要反馈。此处点击“预览下一状态”推进设计演示。'],
['','flight','飞行 · 让画面呼吸','飞行信息收敛到高度、飞行阶段与风。保留视角切换，避免工坊 UI 继续盖在火箭上。'],
['','result','结算 · 一次发现，一个下一步','高度是主信息；继续改装为主操作，原样再飞次之；收益、曲线与蓝图进入详情层。'],
['记录与分享','studio','精彩片段 · 制作台','预览和设置分区，时间轴明确裁切范围。卡片与视频共用签名风格，保存流程区分编码与相册写入。'],
['','share','分享卡片 · 简洁成绩签名','只留火箭、社名、最高高度和一项纪录。支持方形、竖版、横版各自排版。'],
['','library','蓝图库 · 作品优先','大图识别作品，自动保存与手动收藏分清。载入其他蓝图前保留当前快照。'],
['','logs','试验记录 · 看见因果','默认比较上次与本次；高度曲线、变量变化和气体标签集中呈现。'],
['','progress','俱乐部成长 · 少一点清单','优先显示一项可完成的研究、进度与奖励，再推荐下一个小实验。'],
['','ranking','排行榜 · 可信成绩','当前身份与自身名次容易找到，清楚区分已核验、等待核验和离线状态。'],
['','account','身份关联 · 跨设备核对','新设备出码，原设备核对身份后确认。与比赛玩法分离，避免把登录步骤插进装配。'],
['好友联机','rooms','找房间 · 局域网优先','附近房间、创建房间和邀请地址清晰分区；网络权限问题在本页给出可执行反馈。'],
['','lobby','房间 · 成员与下一局','成员、规则与准备状态集中可见。结算返回仍是原房间，离开房间才返回单人。'],
['','modes','玩法 · 先懂如何获胜','六种现有模式使用相同卡片结构：目标、人数与金币规则。此改版不改变已实现比赛规则。'],
['','multi-workshop','多人组装 · 复用单人 UI','完全共用全屏工坊、底部托盘和就地操作。多人只增加房间状态与预算，不新增左右边栏。'],
['','coop','2v2 · 共造与交接','队友编辑时保留同一套布局，明确只读状态和“申请编辑”。通过交接才开放操作。'],
['','draft','废品争夺 · 轮到谁一目了然','当前玩家、倒计时、共享余量和已选材料同屏；先选再确认，避免误触抢走。'],
['','multi-result','多人结算 · 默认返回房间','突出本轮名次，主操作“返回房间”。分享是次级操作；不会默认退回单人工坊。'],
['','connection','连接异常 · 保留与恢复','重连时保留状态，明确等待时间；房间关闭后返回房间列表。'],
['帮助与设置','help','原理与首次引导','用图解说明空气、水与反作用力。首次轻提示可跳过，完成后退出引导；帮助入口随时可重看。'],
['','settings','设置 · 可读可操作','统一分段选择器、滑条与滚动条。保留文字缩放、惯用手、减少动态效果和现有语言。']];
const devices=[['pc900','PC · 1600 × 900',1600,900,'1600 × 900'],['pc720','PC · 1280 × 720',1280,720,'1280 × 720'],['phone16','手机 · 16:9',667,375,'1334 × 750 · 逻辑 667 × 375'],['iphone','iPhone · 宽屏',844,390,'2532 × 1170 · 逻辑 844 × 390'],['android','Android · 宽屏',800,360,'2400 × 1080 · 逻辑 800 × 360'],['phone-safe','手机 · 安全区压力',852,393,'1704 × 786 · 逻辑 852 × 393 · 合成安全区','notch'],['duo-outer','Duo · 外屏（模拟）',678,466,'2034 × 1398 · 逻辑 678 × 466'],['duo-inner','Duo · 内屏（模拟）',890,626,'2670 × 1878 · 逻辑 890 × 626'],['duo-split','Duo · 分屏（模拟）',445,626,'1335 × 1878 · 逻辑 445 × 626'],['duo-portrait','Duo · 竖向窗口（模拟）',626,890,'1878 × 2670 · 逻辑 626 × 890'],['duo-fold','Duo · 保留折叠区域（模拟）',890,626,'2670 × 1878 · 可用下半窗 890 × 300','fold'],['wide','附加压力 · 21:9',1720,720,'3440 × 1440 · 逻辑 1720 × 720'],['small','附加压力 · 小窗口',568,320,'逻辑 568 × 320 · 附加测试']];
let current=new URLSearchParams(location.search).get('screen')||'workshop',device='pc900',reduce=false;
const $=s=>document.querySelector(s);
$('#device').innerHTML=devices.map(([id,label])=>`<option value="${id}">${label}</option>`).join('');
$('#screens').innerHTML=screens.map(([group,id,label],i)=>(group?`<h2>${group}</h2>`:'')+`<button data-screen="${id}"><small>${String(i+1).padStart(2,'0')}</small>${label.split(' · ')[0]}</button>`).join('');
function update(load=true){const item=screens.find(x=>x[1]===current)||screens[0];$('#title').textContent=item[2];$('#summary').textContent=item[3];document.querySelectorAll('[data-screen]').forEach(x=>x.classList.toggle('active',x.dataset.screen===current));const d=devices.find(x=>x[0]===$('#device').value);const p=new URLSearchParams({screen:current,scale:$('#scale').value,hand:$('#hand').value,locale:$('#locale').value,motion:reduce?'reduce':'normal'});if(d[5])p.set(d[5],'1');if(['lobby','modes','multi-workshop','coop','draft','multi-result','connection'].includes(current))p.set('multi','1');const url='prototype.html?'+p.toString();$('#open').href=url;if(load)$('#prototype').src=url;$('#dimensions').textContent=d[4];const frame=$('#prototype');frame.style.width=d[2]+'px';frame.style.height=d[3]+'px';fit();const u=new URL(location);u.searchParams.set('screen',current);history.replaceState({},'',u)}
function fit(){const d=devices.find(x=>x[0]===$('#device').value),available=$('#stage').clientWidth-30,maxH=Math.min(850,Math.max(330,window.innerHeight-280));const factor=Math.min(1,available/d[2],maxH/d[3]);$('#wrap').style.width=d[2]*factor+'px';$('#wrap').style.height=d[3]*factor+'px';$('#prototype').style.transform=`scale(${factor})`;$('#stage').style.minHeight=Math.max(280,d[3]*factor+28)+'px'}
document.addEventListener('click',e=>{const b=e.target.closest('[data-screen]');if(b){current=b.dataset.screen;update()}});
for(const id of ['device','scale','hand','locale'])$('#'+id).addEventListener('change',()=>update());
$('#motion').onclick=()=>{reduce=!reduce;$('#motion').textContent='动态效果：'+(reduce?'减少':'开');update()};$('#restart').onclick=()=>{current='workshop';update()};window.addEventListener('resize',fit);window.addEventListener('message',e=>{if(e.origin===location.origin&&e.data.type==='jrc-route'){current=e.data.screen;update(false)}});update();
