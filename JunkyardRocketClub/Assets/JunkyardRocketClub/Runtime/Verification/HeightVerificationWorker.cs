#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace JunkyardRocketClub.Verification
{
    [Serializable] public sealed class HeightVerificationJob
    {
        public string runId,playerId,flightId,challengeId,inputJson,inputHash,catalogHash,rulesHash,environmentHash,leaseId,status,reason,leaseUntil;
        public int physicsVersion,score,attempts;
    }
    [Serializable] public sealed class HeightVerifierCapabilities
    {public string catalogHash,rulesHash,environmentHash;public int physicsVersion;}
    [Serializable] public sealed class HeightVerifierRequest
    {
        public string leaseId,runId,inputHash,catalogHash,rulesHash,environmentHash,reason;
        public int physicsVersion,score,repetitions=2;public float repeatSpread;
        public HeightVerifierCapabilities capabilities;
    }
    public interface IHeightVerificationTransport
    {Task<HeightVerificationJob> Call(string operation,HeightVerifierRequest payload,CancellationToken cancellation);}
    [Serializable] public sealed class HeightVerificationCheckpoint
    {
        public string projectId,environmentId,stage;public HeightVerificationJob job;public HeightSimulationResult result;
    }
    public sealed class HeightInvalidSimulationException:Exception
    {public string Reason {get;}public HeightInvalidSimulationException(string reason):base(reason){Reason=reason;}}
    // A single checkpoint per sequential worker. Never contains the service credential/token.
    public sealed class HeightVerificationJournal
    {
        readonly string path;public HeightVerificationJournal(string file){path=Path.GetFullPath(file);}
        public IDisposable AcquireLock()
        {Directory.CreateDirectory(Path.GetDirectoryName(path));Protect(Path.GetDirectoryName(path),448);var lease=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);Protect(path+".lock",384);return lease;}
        [System.Runtime.InteropServices.DllImport("libc",EntryPoint="chmod",SetLastError=true)]static extern int Chmod(string name,uint mode);
        static void Protect(string name,uint mode)
        {if(Application.platform==RuntimePlatform.OSXEditor||Application.platform==RuntimePlatform.LinuxPlayer||Application.platform==RuntimePlatform.LinuxEditor)if(Chmod(name,mode)!=0)throw new IOException("Cannot restrict verifier checkpoint permissions");}
        public HeightVerificationCheckpoint Load()
        {
            if(!File.Exists(path))return null;
            var saved=JsonUtility.FromJson<HeightVerificationCheckpoint>(File.ReadAllText(path));
            if(saved?.job==null||string.IsNullOrEmpty(saved.job.runId)||string.IsNullOrEmpty(saved.projectId)||string.IsNullOrEmpty(saved.environmentId)||!new System.Collections.Generic.HashSet<string>{"claimed","computed","publishing","finished"}.Contains(saved.stage))throw new InvalidOperationException("Corrupt verifier checkpoint; operator recovery required");
            // JsonUtility materializes null nested classes as empty objects. The atomic
            // stage marker, not object non-nullness, proves that a result was committed.
            if(saved.stage=="claimed")saved.result=null;
            else if(saved.stage!="finished"&&(saved.result==null||string.IsNullOrEmpty(saved.result.failure)&&(saved.result.peaks==null||saved.result.peaks.Length!=2||saved.result.repetitions!=2)))throw new InvalidOperationException("Incomplete computed checkpoint");
            return saved;
        }
        public void Save(HeightVerificationCheckpoint checkpoint)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));Protect(Path.GetDirectoryName(path),448);var temp=path+".tmp";
            using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {var bytes=System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(checkpoint));Protect(temp,384);stream.Write(bytes,0,bytes.Length);stream.Flush(true);}
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }
    }
    public sealed class HeightVerificationWorker
    {
        public const string Project="8cce2e85-f8f6-46b1-93e1-c7678efd2e35",Development="0ee7403f-c8a5-4fd7-8d68-c8fd76078c76";
        readonly IHeightVerificationTransport transport;readonly IHeightVerificationSimulator simulation;readonly HeightVerificationJournal journal;readonly HeightVerifierCapabilities capabilities;
        readonly string project,environment;bool busy;
        public HeightVerificationWorker(IHeightVerificationTransport api,IHeightVerificationSimulator simulator,HeightVerificationJournal store,HeightVerifierCapabilities versions,string projectId=Project,string environmentId=Development)
        {transport=api;simulation=simulator;journal=store;capabilities=versions;project=projectId;environment=environmentId;}
        HeightVerifierRequest Request(HeightVerificationJob job)=>new HeightVerifierRequest{runId=job.runId,leaseId=job.leaseId,capabilities=capabilities};
        void CheckScope(HeightVerificationCheckpoint saved)
        {if(saved.projectId!=project||saved.environmentId!=environment)throw new InvalidOperationException("Checkpoint environment mismatch");}
        static bool Terminal(HeightVerificationJob job)=>job?.status=="verified"||job?.status=="rejected"||job?.status=="blocked";
        public async Task<HeightVerificationCheckpoint> RunOnce(CancellationToken cancellation,string targetRunId=null)
        {
            if(busy)throw new InvalidOperationException("Worker already processing a run");busy=true;
            try
            {
                using var exclusive=journal.AcquireLock();
                cancellation.ThrowIfCancellationRequested();var saved=journal.Load();
                if(saved!=null)
                {
                    CheckScope(saved);
                    if(saved.stage!="finished")
                    {
                        var remote=await transport.Call("status",Request(saved.job),cancellation);
                        if(Terminal(remote)){saved.job=remote;saved.stage="finished";journal.Save(saved);return saved;}
                        // A lease may have been reclaimed by another worker. Never reuse its result.
                        if(remote.leaseId!=saved.job.leaseId||!DateTime.TryParse(remote.leaseUntil,out var expiry)||expiry.ToUniversalTime()<=DateTime.UtcNow)
                        {
                            var reacquired=await transport.Call("claim",new HeightVerifierRequest{leaseId=Guid.NewGuid().ToString("N"),runId=saved.job.runId,capabilities=capabilities},cancellation);
                            if(string.IsNullOrEmpty(reacquired?.runId))return null;
                            // Same immutable run/input can safely reuse a computed canonical result.
                            if(reacquired.inputHash!=saved.job.inputHash)throw new InvalidOperationException("Recovered input changed");
                            saved.job=reacquired;journal.Save(saved);
                        }
                    }
                    else saved=null;
                }
                if(saved==null)
                {
                    var job=await transport.Call("claim",new HeightVerifierRequest{leaseId=Guid.NewGuid().ToString("N"),runId=targetRunId,capabilities=capabilities},cancellation);
                    if(string.IsNullOrEmpty(job?.runId))return null;
                    saved=new HeightVerificationCheckpoint{projectId=project,environmentId=environment,job=job,stage="claimed"};journal.Save(saved);
                }
                var active=saved.job;
                if(active.physicsVersion!=capabilities.physicsVersion||active.catalogHash!=capabilities.catalogHash||active.rulesHash!=capabilities.rulesHash||active.environmentHash!=capabilities.environmentHash)throw new InvalidOperationException("Worker cannot process this rule version");
                using(var stop=CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    Exception leaseFailure=null;
                    async Task Renew()
                    {
                        try{while(true){await Task.Delay(60000,stop.Token);await transport.Call("renew",Request(active),stop.Token);}}
                        catch(OperationCanceledException){}
                        catch(Exception e){leaseFailure=e;stop.Cancel();}
                    }
                    var heartbeat=Renew();
                    try
                    {
                        if(saved.result==null)
                        {
                            try{saved.result=await simulation.Run(active,stop.Token);}
                            catch(HeightInvalidSimulationException e){saved.result=new HeightSimulationResult{failure=e.Reason};}
                            saved.stage="computed";journal.Save(saved);
                        }
                        stop.Token.ThrowIfCancellationRequested();
                        var request=Request(active);request.inputHash=active.inputHash;request.catalogHash=active.catalogHash;request.rulesHash=active.rulesHash;request.environmentHash=active.environmentHash;request.physicsVersion=active.physicsVersion;
                        request.score=saved.result.score;request.repeatSpread=saved.result.repeatSpread;request.repetitions=saved.result.repetitions;
                        request.reason=saved.result.failure;
                        saved.stage="publishing";journal.Save(saved);
                        saved.job=await transport.Call(string.IsNullOrEmpty(request.reason)?"complete":"reject",request,stop.Token);
                        if(!Terminal(saved.job))throw new InvalidOperationException("Publication has no terminal receipt");
                        saved.stage="finished";journal.Save(saved);return saved;
                    }
                    finally{stop.Cancel();await heartbeat;if(leaseFailure!=null)throw new InvalidOperationException("Lease renewal interrupted",leaseFailure);}
                }
            }
            finally{busy=false;}
        }
        public async Task RunContinuously(CancellationToken cancellation)
        {
            int failures=0;
            while(!cancellation.IsCancellationRequested)
            {
                try{var next=await RunOnce(cancellation);failures=0;await Task.Delay(next==null?5000:100,cancellation);}
                catch(OperationCanceledException)when(cancellation.IsCancellationRequested){break;}
                catch(Exception e){failures=Math.Min(failures+1,6);Debug.LogWarning("Verifier retry: "+e.GetType().Name);await Task.Delay(Math.Min(60000,1000*(1<<failures)),cancellation);}
            }
        }
    }
}
#endif
