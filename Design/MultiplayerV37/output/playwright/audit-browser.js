async (page) => {
 const root='/Volumes/UnityProjects/UnityProjects/JunkyardRocketClub/Design/MultiplayerV37/output/playwright/';
 const context=await page.context().browser().newContext({viewport:{width:1440,height:900}}),q=await context.newPage(),errors=[];
 q.on('pageerror',e=>errors.push(e.message));
 const base='http://127.0.0.1:8773/prototype.html',views=['entry','lobby','build','submitted','sync','countdown','flight','round','final','reconnect','closed'],results=[];
 const configurations=[{platform:'pc',width:1440,height:900,scale:1,lang:'zh'},{platform:'phone',width:852,height:393,scale:1,lang:'zh'},{platform:'phone',width:852,height:393,scale:1.5,lang:'zh'},{platform:'phone',width:852,height:393,scale:1,lang:'de'},{platform:'phone',width:667,height:375,scale:1,lang:'zh',safe:0}];
 for(const config of configurations){await q.setViewportSize({width:config.width,height:config.height});for(const view of views){
  await q.goto(base+'?'+new URLSearchParams({...config,view,state:view==='lobby'?'all-ready':'normal',players:4}));await q.locator('#game').waitFor();
  const audit=await q.evaluate(()=>{
   const sw=innerWidth,sh=innerHeight,phone=document.documentElement.classList.contains('phone'),cs=getComputedStyle(document.documentElement),sl=parseFloat(cs.getPropertyValue('--sl')),sr=parseFloat(cs.getPropertyValue('--sr')),sb=parseFloat(cs.getPropertyValue('--sb'));
   const visible=e=>{const r=e.getBoundingClientRect(),s=getComputedStyle(e);return r.width>0&&r.height>0&&s.visibility!=='hidden'&&s.display!=='none'};
   const critical=[...document.querySelectorAll('.sheet-head button,.sheet-foot button,.inspect-panel button,.top-menu,.view-control button,.submitted-dock button')].filter(visible);
   const bounds=critical.filter(e=>{const r=e.getBoundingClientRect();return r.x<sl-.5||r.right>sw-sr+.5||r.y<-.5||r.bottom>sh-sb+.5}).map(e=>({text:e.innerText,r:JSON.stringify(e.getBoundingClientRect())}));
   const clipped=critical.filter(e=>e.scrollWidth>e.clientWidth+2||e.scrollHeight>e.clientHeight+2).map(e=>({text:e.innerText,width:e.clientWidth,scroll:e.scrollWidth}));
   const small=critical.filter(e=>phone&&(e.getBoundingClientRect().width<43.9||e.getBoundingClientRect().height<43.9)).map(e=>({text:e.innerText,w:e.clientWidth,h:e.clientHeight}));
   const rects=[...document.querySelectorAll('[data-ui]')].filter(visible).map(e=>({name:e.dataset.ui,x:e.getBoundingClientRect().x,y:e.getBoundingClientRect().y,w:e.getBoundingClientRect().width,h:e.getBoundingClientRect().height}));
   const overlap=[];for(let i=0;i<rects.length;i++)for(let j=i+1;j<rects.length;j++){const a=rects[i],b=rects[j];if(a.x<b.x+b.w-2&&a.x+a.w>b.x+2&&a.y<b.y+b.h-2&&a.y+a.h>b.y+2)overlap.push([a.name,b.name]);}
   const discovery=document.querySelector('.discovery');const discoveryTooNarrow=!!discovery&&discovery.getBoundingClientRect().width<300;const lobby=[...document.querySelectorAll('.player-ticket')].filter(visible),body=document.querySelector('.lobby-content'),lobbyHidden=body?lobby.filter(e=>e.getBoundingClientRect().bottom>body.getBoundingClientRect().bottom+.5).length:0;
   const fixed=rects.filter(r=>['phase','menu','flight-heights','spectator-controls','event'].includes(r.name));let area=0;const xs=[...new Set(fixed.flatMap(r=>[r.x,r.x+r.w]))].sort((a,b)=>a-b);for(let i=0;i<xs.length-1;i++){const active=fixed.filter(r=>r.x<xs[i+1]&&r.x+r.w>xs[i]).map(r=>[r.y,r.y+r.h]).sort((a,b)=>a[0]-b[0]);let sum=0,start=-1,end=-1;for(const y of active){if(y[0]>end){sum+=Math.max(0,end-start);[start,end]=y;}else end=Math.max(end,y[1]);}sum+=Math.max(0,end-start);area+=(xs[i+1]-xs[i])*sum;}
   const protect={x:sw*(phone?.3:.28),y:sh*(phone?.23:.22),r:sw*(phone?.74:.72),b:sh*(phone?.71:.76)},inCore=fixed.filter(a=>a.x<protect.r&&a.x+a.w>protect.x&&a.y<protect.b&&a.y+a.h>protect.y).map(a=>a.name);
   return {bounds,clipped,small,overlap,lobbyHidden,discoveryTooNarrow,fixedHudAreaRatio:area/((sw-sl-sr)*(sh-sb)),fixedHudInCore:inCore,bodyOverflow:document.documentElement.scrollWidth>sw+1,rects};
  });
  if(config.scale===1&&config.lang==='zh'&&config.width>700)await q.screenshot({path:root+config.platform+'-'+view+'.png'});
  const problems=[...audit.bounds.map(x=>'out-of-safe:'+x.text),...audit.clipped.map(x=>'button-clip:'+x.text),...audit.small.map(x=>'small-target:'+x.text),...audit.overlap.map(x=>'panel-overlap:'+x.join('/'))];if(audit.discoveryTooNarrow)problems.push('discovery-column-collapsed');if(audit.lobbyHidden)problems.push('hidden-lobby-seats:'+audit.lobbyHidden);if(audit.bodyOverflow)problems.push('body-horizontal-overflow');if(view==='flight'&&audit.fixedHudInCore.length)problems.push('fixed-HUD-in-core:'+audit.fixedHudInCore.join(','));if(view==='flight'&&audit.fixedHudAreaRatio>(config.scale>1.2?.22:.15))problems.push('HUD-area:'+audit.fixedHudAreaRatio.toFixed(3));
  results.push({config,view,passed:problems.length===0,problems,audit});
 }}
 const report={passed:results.every(r=>r.passed)&&errors.length===0,cases:results.length,errors,results};
 const downloadPromise=q.waitForEvent('download');await q.evaluate(data=>{const a=document.createElement('a');a.href=URL.createObjectURL(new Blob([JSON.stringify(data,null,2)],{type:'application/json'}));a.download='layout-audit.json';document.body.append(a);a.click();},report);const download=await downloadPromise;await download.saveAs(root+'layout-audit.json');
 await context.close();return {passed:report.passed,cases:report.cases,errors,failures:results.filter(r=>!r.passed).map(r=>({config:r.config,view:r.view,problems:r.problems}))};
}
