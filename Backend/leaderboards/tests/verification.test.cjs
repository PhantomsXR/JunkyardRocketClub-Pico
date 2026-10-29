const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const copy=x=>JSON.parse(JSON.stringify(x)),config=JSON.parse(fs.readFileSync(__dirname+'/../development.json'));
const ctx={projectId:'8cce2e85-f8f6-46b1-93e1-c7678efd2e35',environmentId:config.environmentId};
const now={value:Date.now()},checks=[],rows=new Map(),scores=new Map();let breakBoard=null;
const clock=class extends Date{static now(){return now.value;}};
const conflict=()=>Object.assign(new Error('CAS conflict'),{response:{status:409}});
class DataApi{
 async getCustomItems(){return {data:{results:[{value:copy(config)}]}};}
 async getPrivateCustomItems(project,id){const row=rows.get(id);return {data:{results:row?[{key:'run',value:copy(row.run),writeLock:String(row.lock)}]:[]}};}
 async setPrivateCustomItemBatch(project,id,body){const row=rows.get(id),input=body.data.find(d=>d.key==='run');if(input.writeLock!==String(row.lock))throw conflict();row.run=copy(input.value);row.lock++;return {};}
 async queryPrivateCustomData(project,query){const key=query.fields[0].key,value=query.fields[0].value;return {data:{results:[...rows].filter(([id,row])=>(key==='status'?row.run.status:row.run.status==='pending'?gateway.queueKey(row.run):row.run.status)===value).map(([id,row])=>({id,data:[{key:'run',value:copy(row.run),writeLock:String(row.lock)}]}))}};}
}
class LeaderboardsApi{async addLeaderboardPlayerScore(project,board,player,score){if(breakBoard===board)throw Error('simulated temporary board failure');scores.set(board+':'+player,Math.max(score.score,scores.get(board+':'+player)||0));}}
const sandbox={module:{exports:{}},Date:clock,require:name=>name.includes('cloud-save')?{DataApi}:{LeaderboardsApi}};
vm.runInNewContext(fs.readFileSync(__dirname+'/../cloud-code/HeightVerification.js','utf8'),sandbox);const gateway=sandbox.module.exports;
const cap=()=>({physicsVersion:config.physicsVersion,catalogHash:config.catalogHash,rulesHash:config.rulesHash,environmentHash:config.environmentHash});
const lease=n=>n.toString(16).padStart(32,'0');let counter=0;
function seed(changes={}){const run={...cap(),runId:'jrc_'+(++counter).toString(16).padStart(40,'0'),inputHash:'a'.repeat(64),status:'pending',attempts:0,playerId:'qa'+counter,leaderboardIds:['weekly','all'],...changes};rows.set(run.runId,{run:copy(run),lock:1});return run;}
async function call(op,payload={},context=ctx){return JSON.parse((await gateway({params:{op,payload:JSON.stringify(payload)},context})).json);}
function check(value,name){assert(value,name);checks.push(name);}
async function rejects(op,payload,context,name){await assert.rejects(()=>call(op,payload,context));checks.push(name);}
const claim=(run,n=1)=>call('claim',{runId:run.runId,leaseId:lease(n),capabilities:cap()});
const complete=run=>({...cap(),runId:run.runId,leaseId:run.leaseId,inputHash:run.inputHash,score:339,repetitions:2,repeatSpread:0});
(async()=>{
 const run=seed();
 await rejects('claim',{leaseId:lease(1)}, {...ctx,playerId:'untrusted'},'Player context cannot access worker gateway');
 await rejects('claim',{leaseId:lease(1)}, {...ctx,projectId:'another-project'},'Project mismatch is rejected');
 await rejects('claim',{leaseId:lease(1)}, {...ctx,environmentId:'unknown'},'Unknown environment is rejected');
 const bad=await call('claim',{runId:run.runId,leaseId:lease(1),capabilities:{...cap(),physicsVersion:999}});check(!bad.runId&&rows.get(run.runId).run.attempts===0,'Incompatible worker cannot consume a lease or retry');
 const simultaneous=await Promise.all([claim(run,1),claim(run,2)]);check(simultaneous.filter(r=>r.runId).length===1,'Concurrent workers acquire exactly one CAS lease');
 let owned=simultaneous.find(r=>r.runId);check(owned.attempts===1,'First acquisition increments attempt once');
 check(!(await claim(run,3)).runId,'An unexpired lease cannot be stolen');
 await rejects('renew',{runId:run.runId,leaseId:lease(99)},ctx,'Wrong owner cannot renew lease');
 const oldExpiry=owned.leaseUntil;now.value+=60000;owned=await call('renew',{runId:run.runId,leaseId:owned.leaseId});check(Date.parse(owned.leaseUntil)>Date.parse(oldExpiry),'Heartbeat extends only the matching lease');
 await rejects('complete',{...complete(owned),inputHash:'tampered'},ctx,'Changed frozen input is rejected');
 await rejects('complete',{...complete(owned),repeatSpread:.06},ctx,'Inconsistent double simulation is rejected');
 await rejects('complete',{...complete(owned),repetitions:3},ctx,'Unexpected simulation count is rejected');
 breakBoard='all';await assert.rejects(()=>call('complete',complete(owned)));checks.push('Partial publication can fail without claiming verification');
 check(rows.get(run.runId).run.status==='pending'&&rows.get(run.runId).run.score===339&&scores.get('weekly:'+run.playerId)===339,'Canonical score is frozen before any cross-service write');
 await rejects('complete',{...complete(owned),score:340},ctx,'Retry cannot substitute a different canonical score');
 await rejects('reject',{runId:run.runId,leaseId:owned.leaseId,reason:'invalid_simulation'},ctx,'Frozen score cannot be invalidated after partial publication');
 breakBoard=null;const done=await call('complete',complete(owned));check(done.status==='verified'&&scores.get('all:'+run.playerId)===339,'Same score resumes missing board publication');
 check((await call('status',{runId:run.runId})).status==='verified','Restart can discover a terminal receipt after losing its response');
 check((await call('complete',complete(owned))).score===339,'Repeated completion is idempotent');
 const crash=seed();let crashed=await claim(crash,10);now.value=Date.parse(crashed.leaseUntil)+1;
 await rejects('complete',complete(crashed),ctx,'Expired owner cannot publish');
 const reclaimed=await claim(crash,11);check(reclaimed.leaseId!==crashed.leaseId&&reclaimed.attempts===2,'Expired task is recoverable by a new worker');
 await rejects('complete',complete(crashed),ctx,'Old lease remains invalid after reassignment');
 await call('release',{runId:crash.runId,leaseId:reclaimed.leaseId});check(!(await claim(crash,12)).runId,'Transient release observes retry backoff');
 now.value+=60001;check((await claim(crash,12)).runId===crash.runId,'Released task becomes claimable after backoff');
 const exhausted=seed({attempts:5});await claim(exhausted,20);check(rows.get(exhausted.runId).run.reason==='verification_retry_limit','Poison tasks have a bounded acquisition count');
 const invalid=seed();const invalidLease=await claim(invalid,21);await call('reject',{runId:invalid.runId,leaseId:invalidLease.leaseId,reason:'invalid_blueprint'});check(rows.get(invalid.runId).run.status==='rejected','Invalid blueprints reach an explicit terminal rejection');
 const frozenExhausted=seed({attempts:5,score:339});await claim(frozenExhausted,22);check(rows.get(frozenExhausted.runId).run.status==='blocked'&&rows.get(frozenExhausted.runId).run.score===339,'Exhausted publication is quarantined without erasing its frozen score');
 const originalEnvironment=config.environmentId;config.environmentId='5230607f-f508-4795-9975-6d413d37cfb4';config.verificationEnabled=false;
 await rejects('claim',{leaseId:lease(1),capabilities:cap()},{...ctx,environmentId:config.environmentId},'Production provisioning leaves verifier closed');
 const playerSandbox={module:{exports:{}},require:name=>name.includes('cloud-save')?{DataApi}:{LeaderboardsApi}};
 vm.runInNewContext(fs.readFileSync(__dirname+'/../cloud-code/HeightRankings.js','utf8'),playerSandbox);
 await assert.rejects(()=>playerSandbox.module.exports({params:{op:'read',payload:'{}'},context:{...ctx,environmentId:config.environmentId,playerId:'qa'}}));checks.push('Production player gateway is closed by default');
 config.publicEnabled=false;
 await assert.rejects(()=>playerSandbox.module.exports({params:{op:'prepare',payload:'{}'},context:{...ctx,environmentId:config.environmentId,playerId:'qa'}}));checks.push('Production cannot accept new tickets while closed');
 config.environmentId=originalEnvironment;
 const result={passed:true,checks};fs.mkdirSync(__dirname+'/../../../Design/LeaderboardV27',{recursive:true});fs.writeFileSync(__dirname+'/../../../Design/LeaderboardV27/backend-recovery.json',JSON.stringify(result,null,2));console.log('PASS: '+checks.length+' durable gateway checks');
})().catch(e=>{console.error(e);process.exitCode=1;});
