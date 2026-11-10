async page => {
 const errors=[]; page.on('pageerror',e=>errors.push(String(e)));
 const shots=[['pc-workshop',1600,900,'workshop'],['phone-workshop',844,390,'workshop'],['pc-result',1600,900,'result'],['phone-result',844,390,'result'],['pc-room',1600,900,'lobby'],['phone-room',844,390,'lobby'],['pc-gas',1600,900,'gas'],['phone-gas',844,390,'gas'],['pc-share',1600,900,'share'],['phone-studio',844,390,'studio'],['duo-split',445,626,'workshop'],['duo-fold',890,626,'workshop&fold=1']];
 for(const [id,w,h,screen] of shots){await page.setViewportSize({width:w,height:h});await page.goto('http://127.0.0.1:8783/prototype.html?screen='+screen);await page.waitForTimeout(260);await page.screenshot({path:'output/playwright/ui43/b-'+id+'.png'});}
 console.log(JSON.stringify({screenshots:shots.length,errors}));
}
