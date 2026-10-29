// Trusted worker gateway. Players are also denied at Access Control.
const {DataApi}=require('@unity-services/cloud-save-1.4');
const {LeaderboardsApi}=require('@unity-services/leaderboards-1.1');
const ensure=(condition,message)=>{if(!condition)throw Error(message);};
const compatible=(run,version)=>version&&['physicsVersion','catalogHash','rulesHash','environmentHash'].every(k=>run[k]===version[k]);
const queueKey=run=>'pending:'+run.physicsVersion+':'+run.catalogHash+':'+run.rulesHash+':'+run.environmentHash;
module.exports=async({params,context})=>{
  ensure(!context.playerId,'Verification requires a service account');
  ensure(context.projectId==='8cce2e85-f8f6-46b1-93e1-c7678efd2e35','Unexpected project');
  ensure(['0ee7403f-c8a5-4fd7-8d68-c8fd76078c76','5230607f-f508-4795-9975-6d413d37cfb4'].includes(context.environmentId),'Unsupported environment');
  ensure(typeof params.payload==='string'&&params.payload.length<=12000,'Invalid verifier payload');
  const save=new DataApi(context),boards=new LeaderboardsApi(context),project=context.projectId,data=JSON.parse(params.payload||'{}');
  const config=(await save.getCustomItems(project,'jrc_height_rules',['active'])).data.results[0]?.value;
  ensure(config&&config.environmentId===context.environmentId,'Verifier environment not configured');
  // Production is fail-closed; provisioning alone never starts a worker or opens scores.
  ensure(context.environmentId!=='5230607f-f508-4795-9975-6d413d37cfb4'||config.verificationEnabled===true,'Production verification is closed');
  const update=(id,run,lock)=>save.setPrivateCustomItemBatch(project,id,{data:[{key:'run',value:run,writeLock:lock},{key:'status',value:run.status},{key:'queue',value:run.status==='pending'?queueKey(run):run.status}]});
  const read=async id=>(await save.getPrivateCustomItems(project,id,['run'])).data.results[0];
  const checkLease=run=>ensure(run.status==='pending'&&run.leaseId===data.leaseId&&Date.parse(run.leaseUntil)>Date.now(),'Verification lease expired');
  let output={};
  if(params.op==='claim'){
    ensure(/^[a-f0-9]{32}$/.test(data.leaseId||''),'Invalid lease identity');
    // Old development callers are supported while the worker migration is rolled out.
    const version=data.capabilities||(context.environmentId==='0ee7403f-c8a5-4fd7-8d68-c8fd76078c76'?config:null);
    ensure(version&&Number.isInteger(version.physicsVersion)&&['catalogHash','rulesHash','environmentHash'].every(k=>typeof version[k]==='string'&&version[k].length<=160),'Missing worker capabilities');
    let jobs;
    if(data.runId){ensure(/^jrc_[a-f0-9]{40}$/.test(data.runId),'Invalid target run');const run=await read(data.runId);jobs=run&&run.value.status==='pending'?[{id:data.runId,data:[run]}]:[];}
    else {
      // Version-partitioned index prevents incompatible jobs blocking a worker's queue.
      const versioned=(await save.queryPrivateCustomData(project,{fields:[{key:'queue',value:queueKey(version),op:'EQ',asc:true}],returnKeys:['run'],limit:20})).data.results;
      jobs=versioned;
      if(context.environmentId==='0ee7403f-c8a5-4fd7-8d68-c8fd76078c76'&&jobs.length===0)
        jobs=(await save.queryPrivateCustomData(project,{fields:[{key:'status',value:'pending',op:'EQ',asc:true}],returnKeys:['run'],limit:20})).data.results;
    }
    for(const item of jobs){
      const stored=item.data.find(x=>x.key==='run'),run=stored.value;
      if(!compatible(run,version)||run.retryAfter&&Date.parse(run.retryAfter)>Date.now()||run.leaseUntil&&Date.parse(run.leaseUntil)>Date.now())continue;
      if(run.attempts>=5){run.status=run.score===undefined?'rejected':'blocked';run.reason=run.score===undefined?'verification_retry_limit':'publication_retry_limit';try{await update(item.id,run,stored.writeLock);}catch(e){if(e.response?.status!==409)throw e;}continue;}
      run.leaseId=data.leaseId;run.leaseUntil=new Date(Date.now()+180000).toISOString();run.attempts++;
      try{await update(item.id,run,stored.writeLock);output=run;break;}catch(e){if(e.response?.status!==409)throw e;}
    }
  }else if(['complete','reject','renew','release','status'].includes(params.op)){
    ensure(/^jrc_[a-f0-9]{40}$/.test(data.runId||''),'Invalid run ID');
    let stored=await read(data.runId);ensure(stored,'Run not found');let run=stored.value;
    if(params.op==='status'||run.status==='verified'||run.status==='rejected')return {json:JSON.stringify(run)};
    checkLease(run);
    if(params.op==='renew'){
      run.leaseUntil=new Date(Date.now()+180000).toISOString();await update(data.runId,run,stored.writeLock);
    }else if(params.op==='release'){
      run.leaseUntil=new Date(0).toISOString();run.retryAfter=new Date(Date.now()+Math.min(60000,2000*2**run.attempts)).toISOString();await update(data.runId,run,stored.writeLock);
    }else if(params.op==='reject'){
      ensure(['invalid_blueprint','invalid_simulation','inconsistent_simulation'].includes(data.reason),'Invalid rejection reason');
      ensure(run.score===undefined,'Cannot reject a frozen canonical score');
      run.status='rejected';run.reason=data.reason;await update(data.runId,run,stored.writeLock);
    }else{
      ensure(compatible(run,data)&&run.inputHash===data.inputHash,'Verifier version mismatch');
      ensure(Number.isInteger(data.score)&&data.score>=0&&data.score<=100000,'Invalid canonical score');
      ensure(Number.isFinite(data.repeatSpread)&&data.repeatSpread>=0&&data.repeatSpread<=.05&&data.repetitions===2,'Repeated simulation failed');
      if(run.score!==undefined)ensure(run.score===data.score,'Canonical score already frozen');
      run.score=data.score;run.repeatSpread=data.repeatSpread;run.repetitions=data.repetitions;
      await update(data.runId,run,stored.writeLock);
      for(const boardId of(run.leaderboardIds||[run.leaderboardId]))await boards.addLeaderboardPlayerScore(project,boardId,run.playerId,{score:run.score,metadata:{runId:run.runId}});
      stored=await read(data.runId);run=stored.value;checkLease(run);
      run.status='verified';run.verifiedUtc=new Date().toISOString();await update(data.runId,run,stored.writeLock);
    }
    output=run;
  }else throw Error('Unknown verifier operation');
  return {json:JSON.stringify(output)};
};
module.exports.params={op:'STRING',payload:'STRING'};
module.exports.queueKey=queueKey;
