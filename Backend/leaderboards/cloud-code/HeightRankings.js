// Trusted player gateway. Never accepts a client score or a caller-supplied player ID.
const { DataApi } = require('@unity-services/cloud-save-1.4');
const { LeaderboardsApi } = require('@unity-services/leaderboards-1.1');

function requireThat(condition, message) { if (!condition) throw Error(message); }
function sha256(text) {
  const bytes = unescape(encodeURIComponent(text));
  const k = [], initial = [];
  for (let n = 2; k.length < 64; n++) {
    let prime = true;
    for (let d = 2; d * d <= n; d++) if (n % d === 0) { prime = false; break; }
    if (prime) { if (initial.length < 8) initial.push((Math.sqrt(n) * 4294967296) | 0); k.push((Math.cbrt(n) * 4294967296) | 0); }
  }
  const words = [];
  for (let i = 0; i < bytes.length; i++) words[i >> 2] = (words[i >> 2] || 0) | bytes.charCodeAt(i) << (24 - i % 4 * 8);
  words[bytes.length >> 2] = (words[bytes.length >> 2] || 0) | 0x80 << (24 - bytes.length % 4 * 8);
  words[((bytes.length + 8 >> 6) + 1) * 16 - 1] = bytes.length * 8;
  const rotate = (x, n) => x >>> n | x << (32 - n), h = initial.slice();
  for (let offset = 0; offset < words.length; offset += 16) {
    const w = [], a = h.slice();
    for (let i = 0; i < 64; i++) {
      if (i < 16) w[i] = words[offset + i] | 0;
      else { const x = w[i - 15], y = w[i - 2]; w[i] = ((rotate(x, 7) ^ rotate(x, 18) ^ x >>> 3) + w[i - 16] + (rotate(y, 17) ^ rotate(y, 19) ^ y >>> 10) + w[i - 7]) | 0; }
      const first = (a[7] + (rotate(a[4], 6) ^ rotate(a[4], 11) ^ rotate(a[4], 25)) + (a[4] & a[5] ^ ~a[4] & a[6]) + k[i] + w[i]) | 0;
      const second = ((rotate(a[0], 2) ^ rotate(a[0], 13) ^ rotate(a[0], 22)) + (a[0] & a[1] ^ a[0] & a[2] ^ a[1] & a[2])) | 0;
      a.pop(); a.unshift((first + second) | 0); a[4] = (a[4] + first) | 0;
    }
    for (let i = 0; i < 8; i++) h[i] = h[i] + a[i] | 0;
  }
  return h.map(x => (x >>> 0).toString(16).padStart(8, '0')).join('');
}
function canonical(value) {
  if (Array.isArray(value)) return value.map(canonical);
  if (value && typeof value === 'object') return Object.fromEntries(Object.keys(value).sort().map(k => [k, canonical(value[k])]));
  return value;
}
function normalizedDesign(raw, rules) {
  requireThat(raw && raw.version === 1 && raw.saved === true, '蓝图版本无效');
  requireThat(Array.isArray(raw.pieces) && raw.pieces.length >= 2 && raw.pieces.length <= 16, '组件数量不符合挑战');
  requireThat(Array.isArray(raw.nodes) && raw.nodes.length === 0, '当前标准挑战限单瓶结构');
  requireThat(['air', 'nitrogen'].includes(raw.gasId) && raw.liquid === 'water', '当前挑战使用水与空气或氮气');
  const finite = (x, lo, hi) => typeof x === 'number' && Number.isFinite(x) && x >= lo && x <= hi;
  requireThat(finite(raw.fill, .02, .85) && finite(raw.preparedPressure, 12, rules.maximumPressure) && finite(raw.launchAngle, 0, 15) && finite(raw.power, .45, .85), '动力参数不符合挑战');
  requireThat(Number.isInteger(raw.nozzleMode) && raw.nozzleMode >= 0 && raw.nozzleMode <= 2, '喷口模式无效');
  const counts = {}, slots = new Set(); let cost = 0;
  let root;
  for (const piece of raw.pieces) {
    const part = rules.parts.find(p => p.id === piece.id);
    requireThat(part && part.kind !== 4 && part.kind < 6, '挑战材料池不包含此组件');
    counts[part.kind] = (counts[part.kind] || 0) + 1; cost += part.buildCost;
    if (part.kind === 0) root = part;
  }
  requireThat(root && counts[0] === 1 && counts[3] === 1 && (counts[1] || 0) <= 1 && (counts[2] || 0) <= 12 && !counts[5], '组件结构不符合单瓶挑战');
  for (const piece of raw.pieces) {
    const part = rules.parts.find(p => p.id === piece.id);
    requireThat(Number.isInteger(piece.slot), '安装槽无效');
    if (part.kind !== 2) continue;
    requireThat(piece.slot >= 0 && piece.slot <= 99 && !slots.has(piece.slot), '尾翼安装槽重复'); slots.add(piece.slot);
    const p = piece.position, q = piece.rotation;
    requireThat(p && q && [p.x,p.y,p.z,q.x,q.y,q.z,q.w].every(Number.isFinite), '组件姿态无效');
    const norm = q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;
    const radius = Math.hypot(p.x,p.z);
    requireThat(piece.freePose === true && norm >= .99 && norm <= 1.01 && radius >= .025 && radius <= .16 && p.y >= -root.height*.4-.001 && p.y <= root.height*.26+.001, '尾翼姿态超出安装范围');
  }
  if (raw.tape) { const tape = rules.parts.find(p => p.id === raw.tape && p.kind === 4); requireThat(tape, '胶带不属于挑战材料'); cost += tape.buildCost; }
  requireThat(cost <= rules.budget, '超出挑战预算');
  return { design: canonical({version:1,saved:true,name:String(raw.name || '试验号').replace(/[<>\x00-\x1f]/g,'').slice(0,16),gasId:raw.gasId,liquid:'water',fill:raw.fill,preparedPressure:raw.preparedPressure,launchAngle:raw.launchAngle,power:raw.power,nozzleMode:raw.nozzleMode,tape:raw.tape || null,nodes:[],pieces:raw.pieces.map(p => ({id:p.id,slot:p.slot,freePose:!!p.freePose,position:p.position || {x:0,y:0,z:0},rotation:p.rotation || {x:0,y:0,z:0,w:0}}))}), cost };
}
module.exports = async ({params, context}) => {
  const player = context.playerId;
  requireThat(typeof player === 'string' && /^[A-Za-z0-9_-]{1,64}$/.test(player), '需要玩家身份');
  requireThat(typeof params.payload === 'string' && params.payload.length <= 24000, '请求过大');
  const input = JSON.parse(params.payload || '{}');
  const save = new DataApi(context), boards = new LeaderboardsApi(context), project = context.projectId;
  const get = async (id, key) => (await save.getPrivateCustomItems(project,id,[key])).data.results.find(x => x.key === key);
  const config = (await save.getCustomItems(project,'jrc_height_rules',['active'])).data.results.find(x => x.key === 'active')?.value;
  requireThat(config && config.environmentId === context.environmentId, '排行榜暂未配置');
  const production=context.environmentId==='5230607f-f508-4795-9975-6d413d37cfb4';
  requireThat(!production||config.publicEnabled===true, '正式排行榜尚未开放');
  const queueKey=run=>'pending:'+run.physicsVersion+':'+run.catalogHash+':'+run.rulesHash+':'+run.environmentHash;
  const runId = flightId => { requireThat(/^[a-f0-9]{32}$/.test(flightId || ''), '发射编号无效'); return 'jrc_' + sha256(player + ':' + flightId).slice(0,40); };
  const receipt = run => ({flightId:run.flightId,challengeId:run.challengeId,physicsVersion:run.physicsVersion,state:run.status === 'verified' ? 1 : run.status === 'rejected' ? 2 : 0,period:run.period,rank:0,height:(run.score || 0)/10});
  let output;
  if (params.op === 'prepare') {
    // Cloud Save has no create-if-absent primitive. A pre-seeded CAS lease serializes
    // ticket creation. 30s exceeds Cloud Code's maximum 15s invocation lifetime.
    const gateKey='gate_'+sha256(player).slice(0,1), gate=await get('jrc_ticket_gates',gateKey);
    requireThat(gate && (!gate.value.until || gate.value.until < Date.now()), '正在锁定设计，请稍后重试');
    const lease=await save.setPrivateCustomItem(project,'jrc_ticket_gates',{key:gateKey,value:{until:Date.now()+30000},writeLock:gate.writeLock});
    try {
    const challenge = input.period === 1 ? config.allTime : config.weekly;
    requireThat(challenge.id === input.challengeId && Date.parse(challenge.endsUtc) > Date.now(), '挑战已结束，请刷新排行榜');
    const normalized = normalizedDesign(input.design,config);
    const inputJson = JSON.stringify(normalized.design), inputHash = sha256(inputJson), id = runId(input.flightId);
    const existing = await get(id,'run');
    if (existing) { requireThat(existing.value.inputHash === inputHash && existing.value.challengeId === challenge.id, '这次发射已锁定其他蓝图'); output = {runId:id,inputHash,...receipt(existing.value)}; }
    else {
      const run = {runId:id,playerId:player,flightId:input.flightId,challengeId:challenge.id,period:input.period === 1 ? 1 : 0,leaderboardId:challenge.leaderboardId,leaderboardIds:input.period === 1 ? [challenge.leaderboardId] : [challenge.leaderboardId,config.allTime.leaderboardId],physicsVersion:config.physicsVersion,catalogHash:config.catalogHash,rulesHash:config.rulesHash,environmentHash:config.environmentHash,inputJson,inputHash,cost:normalized.cost,status:'prepared',createdUtc:new Date().toISOString(),expiresUtc:new Date(Math.min(Date.now()+900000,Date.parse(challenge.endsUtc))).toISOString(),attempts:0};
      await save.setPrivateCustomItemBatch(project,id,{data:[{key:'run',value:run},{key:'status',value:'prepared'}]});
      output = {runId:id,inputHash,...receipt(run)};
    }
    } finally { await save.setPrivateCustomItem(project,'jrc_ticket_gates',{key:gateKey,value:{until:0},writeLock:lease.data.writeLock}); }
  } else if (params.op === 'submit' || params.op === 'receipt') {
    const id = runId(input.flightId), stored = await get(id,'run');
    requireThat(stored && stored.value.playerId === player, '找不到这次挑战发射'); const run=stored.value;
    if (params.op === 'submit' && run.status === 'prepared') {
      run.status=Date.parse(run.expiresUtc)>=Date.now()?'pending':'rejected';run.reason=run.status==='rejected'?'ticket_expired':null;run.submittedUtc=new Date().toISOString();
      await save.setPrivateCustomItemBatch(project,id,{data:[{key:'run',value:run,writeLock:stored.writeLock},{key:'status',value:run.status},{key:'queue',value:run.status==='pending'?queueKey(run):run.status}]});
    }
    output=receipt(run);
    if(run.status === 'verified') {
      try {const row=(await boards.getLeaderboardPlayerScore(project,run.leaderboardId,player)).data; output.rank=await firstRank(row.score,row.rank,run.leaderboardId); } catch(e) {if(e.response?.status !== 404)throw e;}
    }
  } else if (params.op === 'read') {
    const challenge = input.period === 1 ? config.allTime : config.weekly;
    let own=null;
    try {own=(await boards.getLeaderboardPlayerScore(project,challenge.leaderboardId,player,{params:{includeMetadata:true}})).data;} catch(e) {if(e.response?.status !== 404)throw e;}
    const page = input.range === 1 && own ? (await boards.getLeaderboardScoresPlayerRange(project,challenge.leaderboardId,player,3,{params:{includeMetadata:true}})).data : (await boards.getLeaderboardScores(project,challenge.leaderboardId,0,10,{params:{includeMetadata:true}})).data;
    const rankCache=new Map();
    (page.results || []).forEach((row,i)=>{if(i>0&&row.score!==page.results[i-1].score&&!rankCache.has(row.score))rankCache.set(row.score,Promise.resolve(row.rank+1));});
    if(page.results?.length)rankCache.set(page.results[0].score,firstRank(page.results[0].score,page.results[0].rank,challenge.leaderboardId));
    async function entry(row) {
      const meta=typeof row.metadata === 'string' ? JSON.parse(row.metadata) : row.metadata;
      if(!meta || !/^jrc_[a-f0-9]{40}$/.test(meta.runId || '')) return null;
      const saved=await get(meta.runId,'run'), run=saved?.value;
      if(!run || run.status !== 'verified' || run.playerId !== row.playerId || run.score !== row.score || !(run.leaderboardIds || [run.leaderboardId]).includes(challenge.leaderboardId))return null;
      const design=JSON.parse(run.inputJson);
      if(!rankCache.has(row.score))rankCache.set(row.score,firstRank(row.score,row.rank,challenge.leaderboardId));
      return {playerId:row.playerId,playerName:'研究员 '+row.playerId.slice(-5).toUpperCase(),workName:design.name,rank:await rankCache.get(row.score),height:row.score/10,verified:true,gas:design.gasId === 'nitrogen'?'氮气':'空气',structure:'单瓶 · '+design.pieces.filter(p=>config.parts.find(d=>d.id===p.id)?.kind===2).length+' 片尾翼',fill:design.fill,budgetUsed:run.cost,design};
    }
    output={state:0,challenge,entries:(await Promise.all((page.results || []).map(entry))).filter(Boolean),self:own ? await entry(own):null,updatedUtc:new Date().toISOString(),previewData:false};
  } else throw Error('未知排行榜操作');
  return {json:JSON.stringify(output)};

  // Competition rank is the first equal score's ordinal, not UGS's individual row ordinal.
  async function firstRank(score, ordinal, boardId) {
    const board=boardId || ((input.period === 1 ? config.allTime : config.weekly).leaderboardId);
    let lo=0,hi=ordinal;
    while(lo<hi) {const mid=Math.floor((lo+hi)/2), row=(await boards.getLeaderboardScores(project,board,mid,1)).data.results[0];if(row.score>score)lo=mid+1;else hi=mid;}
    return lo+1;
  }
};
module.exports.params = {op:'STRING',payload:'STRING'};
// Expose pure functions to local Node tests only; Cloud Code calls the function above.
module.exports.sha256=sha256;
module.exports.normalizedDesign=normalizedDesign;
