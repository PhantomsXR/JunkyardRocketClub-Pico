#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using JunkyardRocketClub.Verification;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightVerificationPreparationCheck
    {
        const string Pending="JRC.VerifierPreparation",Folder="../Design/LeaderboardV27";
        [Serializable] sealed class Results
        {public bool passed;public string failure,scope="Unity Editor; independent PhysX and durable-worker recovery; no build";public List<string> errors=new List<string>();public List<string> checks=new List<string>();public List<HeightSimulationResult> simulations=new List<HeightSimulationResult>();}
        [Serializable] sealed class Config {public int physicsVersion;public string catalogHash,rulesHash,environmentHash;public HeightRankingChallenge weekly;}
        static Results result;
        static HeightVerificationPreparationCheck(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false)){SessionState.SetBool(Pending,false);EditorApplication.delayCall+=Run;}};}
        [MenuItem("Junkyard Rocket Club/Online Rankings/Validate independent verifier - PC (no build)")]
        public static void PC()=>Launch(false);
        [MenuItem("Junkyard Rocket Club/Online Rankings/Validate independent verifier - Phone (no build)")]
        public static void Phone()=>Launch(true);
        static void Launch(bool phone)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool(Pending,true);EditorApplication.isPlaying=true;
        }
        static void Check(bool yes,string description){if(!yes)throw new InvalidOperationException(description);result.checks.Add(description);Save();}
        static void Save(){Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/"+(EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false)?"phone":"pc")+".json",JsonUtility.ToJson(result,true));}
        static async void Run()
        {
            result=new Results();HeightVerificationWorld world=null;
            void Log(string message,string stack,LogType kind){if(kind==LogType.Error||kind==LogType.Exception||kind==LogType.Assert)result.errors.Add(message);}
            Application.logMessageReceived+=Log;Debug.Log("VERIFIER PREPARATION START");
            try
            {
                WorkshopSession s=null;
                for(int i=0;i<150;i++){s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();if(s?.progress!=null&&s.heightWorkshop?.UI!=null)break;await Task.Delay(30);}
                Check(s&&s.progress!=null,"Workshop initialized");
                var config=JsonUtility.FromJson<Config>(File.ReadAllText("../Backend/leaderboards/development.json"));
                var progress=s.progress;var design=JsonUtility.ToJson(s.CaptureDesign());var saveBytes=File.Exists(progress.SavePath)?File.ReadAllBytes(progress.SavePath):null;
                var roots=new HashSet<GameObject>(s.gameObject.scene.GetRootGameObjects());float fixedStep=Time.fixedDeltaTime,timeScale=Time.timeScale;
                world=EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false)?AssetDatabase.LoadAssetAtPath<HeightVerificationWorld>("Assets/JunkyardRocketClub/Verification/HeightVerificationWorld.asset"):null;world=world?world:HeightVerificationWorld.Capture(s);Check(world.shapes.Count>0&&world.shapes.Any(shape=>shape.stand),"Frozen world includes authored ground and launch cradle");
                var simulator=new HeightVerificationSimulation(world,s.shop.catalog);
                var versions=new HeightVerifierCapabilities{physicsVersion=config.physicsVersion,catalogHash=config.catalogHash,rulesHash=config.rulesHash,environmentHash=config.environmentHash};
                var job=new HeightVerificationJob{runId="jrc_"+new string('a',40),leaseId=Guid.NewGuid().ToString("N"),inputJson=JsonUtility.ToJson(config.weekly.referenceDesign),physicsVersion=config.physicsVersion,catalogHash=config.catalogHash,rulesHash=config.rulesHash,environmentHash=config.environmentHash,status="pending",leaseUntil=DateTime.UtcNow.AddMinutes(3).ToString("O")};job.inputHash=HeightVerificationHash.Text(job.inputJson);
                var independent=await simulator.Run(job,Application.exitCancellationToken);result.simulations.Add(independent);
                Check(independent.score>0&&independent.repeatSpread<=.05f,"Independent scene completes two consistent actual rocket flights");
                Check(ReferenceEquals(progress,s.progress)&&design==JsonUtility.ToJson(s.CaptureDesign()),"Independent simulation preserves the exact free design and progress instance");
                Check(saveBytes==null?!File.Exists(progress.SavePath):saveBytes.SequenceEqual(File.ReadAllBytes(progress.SavePath)),"Independent simulation never writes the player's save");
                Check(roots.SetEquals(s.gameObject.scene.GetRootGameObjects()),"Main scene roots stay in place; no scene transfer");
                Check(fixedStep==Time.fixedDeltaTime&&timeScale==Time.timeScale,"Global time settings remain unchanged");
                var legacyHost=new GameObject("Legacy verification reference");var legacy=legacyHost.AddComponent<HeightTrustedSimulation>();legacy.Begin(job);
                while(!legacy.Done)await Task.Delay(20);Check(legacy.Failure==null,"Legacy reference simulator completes");
                Check(legacy.Score==independent.score&&Mathf.Abs(legacy.Peaks[0]-independent.peaks[0])<=.05f,"Independent result matches existing game/reference within 0.05m and the same 0.1m score");UnityEngine.Object.Destroy(legacyHost);
                var nitrogen=JsonUtility.FromJson<SavedDesign>(job.inputJson);nitrogen.gasId="nitrogen";job.inputJson=JsonUtility.ToJson(nitrogen);job.inputHash=HeightVerificationHash.Text(job.inputJson);
                var gas=await simulator.Run(job,Application.exitCancellationToken);result.simulations.Add(gas);Check(gas.repeatSpread<=.05f,"Nitrogen also runs through the shared gas model consistently");
                using(var cancel=new CancellationTokenSource())
                {cancel.Cancel();bool stopped=false;try{await simulator.Run(job,cancel.Token);}catch(OperationCanceledException){stopped=true;}Check(stopped,"Cancellation prevents starting an unwanted simulation");}
                job.inputHash="tampered";bool tampered=false;try{await simulator.Run(job,CancellationToken.None);}catch(HeightInvalidSimulationException){tampered=true;}Check(tampered,"Changed frozen input is rejected before physics");job.inputHash=HeightVerificationHash.Text(job.inputJson);
                var fake=new FakeTransport(job);var counting=new CountingSimulation(independent);string checkpoint=Path.GetFullPath(Folder+"/recovery-"+Guid.NewGuid().ToString("N")+".json");
                var journal=new HeightVerificationJournal(checkpoint);var worker=new HeightVerificationWorker(fake,counting,journal,versions);
                fake.failAfterPublication=true;bool interrupted=false;try{await worker.RunOnce(CancellationToken.None);}catch(IOException){interrupted=true;}
                Check(interrupted&&journal.Load().stage=="publishing","Lost publication response leaves a durable computed checkpoint");
                var restarted=new HeightVerificationWorker(fake,counting,new HeightVerificationJournal(checkpoint),versions);var recovered=await restarted.RunOnce(CancellationToken.None);
                Check(recovered.stage=="finished"&&recovered.job.status=="verified"&&counting.calls==1,"Restart discovers a published receipt without recomputing or rescoring");
                fake=new FakeTransport(job){failBeforePublication=true};checkpoint=Path.GetFullPath(Folder+"/recovery-"+Guid.NewGuid().ToString("N")+".json");journal=new HeightVerificationJournal(checkpoint);counting=new CountingSimulation(independent);worker=new HeightVerificationWorker(fake,counting,journal,versions);
                try{await worker.RunOnce(CancellationToken.None);}catch(IOException){}
                fake.job.leaseUntil=DateTime.UtcNow.AddSeconds(-1).ToString("O");fake.failBeforePublication=false;
                recovered=await new HeightVerificationWorker(fake,counting,journal,versions).RunOnce(CancellationToken.None);
                Check(recovered.stage=="finished"&&fake.claims==2&&counting.calls==1,"Expired lease is reacquired and the immutable computed score is reused");
                var foreign=new HeightVerificationWorker(fake,counting,journal,versions,environmentId:"production-wrong");bool isolated=false;try{await foreign.RunOnce(CancellationToken.None);}catch(InvalidOperationException){isolated=true;}Check(isolated,"A development checkpoint cannot be replayed into production");
                fake=new FakeTransport(job);checkpoint=Path.GetFullPath(Folder+"/recovery-"+Guid.NewGuid().ToString("N")+".json");journal=new HeightVerificationJournal(checkpoint);counting=new CountingSimulation(independent){cancelFirst=true};worker=new HeightVerificationWorker(fake,counting,journal,versions);
                try{await worker.RunOnce(CancellationToken.None);}catch(OperationCanceledException){}
                Check(journal.Load().stage=="claimed","Interrupted simulation keeps its claimed checkpoint");
                recovered=await new HeightVerificationWorker(fake,counting,journal,versions).RunOnce(CancellationToken.None);Check(recovered.stage=="finished"&&counting.calls==2,"Restart reruns a simulation that never produced a durable result");
                var quarantine=journal.Load();quarantine.stage="publishing";journal.Save(quarantine);fake.job.status="blocked";
                recovered=await new HeightVerificationWorker(fake,counting,journal,versions).RunOnce(CancellationToken.None);Check(recovered.stage=="finished"&&recovered.job.status=="blocked","Quarantined publication keeps its server status and does not block the next queue item");
                bool exclusive=false;using(journal.AcquireLock()){try{using(var duplicate=journal.AcquireLock()){} }catch(IOException){exclusive=true;}}Check(exclusive,"A checkpoint cannot be owned by two worker instances at once");
                string broken=Path.GetFullPath(Folder+"/corrupt-"+Guid.NewGuid().ToString("N")+".json");File.WriteAllText(broken,"{}");bool corrupt=false;try{new HeightVerificationJournal(broken).Load();}catch(InvalidOperationException){corrupt=true;}Check(corrupt,"Corrupt checkpoints stop for recovery instead of silently claiming a second task");
                fake=new FakeTransport(job);checkpoint=Path.GetFullPath(Folder+"/recovery-"+Guid.NewGuid().ToString("N")+".json");journal=new HeightVerificationJournal(checkpoint);counting=new CountingSimulation(independent){invalidFirst=true};
                recovered=await new HeightVerificationWorker(fake,counting,journal,versions).RunOnce(CancellationToken.None);Check(recovered.job.status=="rejected"&&recovered.job.reason=="invalid_simulation","Deterministically invalid simulations receive an explicit rejected receipt");
                fake=new FakeTransport(job){transientClaimFailures=1};checkpoint=Path.GetFullPath(Folder+"/recovery-"+Guid.NewGuid().ToString("N")+".json");journal=new HeightVerificationJournal(checkpoint);counting=new CountingSimulation(independent);
                using(var loopStop=new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    fake.onVerified=()=>loopStop.Cancel();await new HeightVerificationWorker(fake,counting,journal,versions).RunContinuously(loopStop.Token);
                    Check(journal.Load()?.stage=="finished"&&fake.claims==2&&counting.calls==1,"Continuous loop backs off after a transient failure and exits cleanly after cancellation");
                }
                bool disabled=false;var hostObject=new GameObject("Disabled verifier host check");var host=hostObject.AddComponent<HeightVerificationHost>();try{await host.Run(new HeightVerificationHostSettings(),CancellationToken.None);}catch(InvalidOperationException){disabled=true;}UnityEngine.Object.Destroy(hostObject);Check(disabled,"Server entry does not run without an enabled reviewed configuration");
                bool blocked=false;try{new HeightVerificationHttp(environment:"5230607f-f508-4795-9975-6d413d37cfb4");}catch(InvalidOperationException){blocked=true;}Check(blocked,"Production transport is closed by default");
                ExportWorld(world);world=null;Check(File.Exists(Folder+"/world.json"),"Reviewed physics world is exported for future server packaging without a build");
                await Task.Yield();Check(result.errors.Count==0,"No Unity errors during independent physics and recovery checks");result.passed=true;
            }
            catch(Exception e){result.failure=e.GetType().Name+": "+e.Message+"\n"+e.StackTrace;Debug.LogError("VERIFIER PREPARATION FAILED "+result.failure);}
            finally{Application.logMessageReceived-=Log;if(world&&!AssetDatabase.Contains(world))UnityEngine.Object.Destroy(world);Save();Debug.Log("VERIFIER PREPARATION DONE passed="+result.passed+" checks="+result.checks.Count);EditorApplication.isPlaying=false;}
        }
        static void ExportWorld(HeightVerificationWorld world)
        {
            const string dir="Assets/JunkyardRocketClub/Verification",path=dir+"/HeightVerificationWorld.asset";
            Directory.CreateDirectory(dir);
            var existing=AssetDatabase.LoadAssetAtPath<HeightVerificationWorld>(path);
            if(existing&&existing.contentHash==world.contentHash){if(world!=existing)UnityEngine.Object.Destroy(world);world=existing;}
            else
            {
                if(existing)throw new InvalidOperationException("World snapshot changed; review and version it before replacing the published reference");
                AssetDatabase.CreateAsset(world,path);
                EditorUtility.SetDirty(world);AssetDatabase.SaveAssets();
            }
            File.WriteAllText(Folder+"/world.json",JsonUtility.ToJson(new WorldEvidence{assetPath=path,revision=world.revision,contentHash=world.contentHash,colliders=world.shapes.Count,hasLake=world.hasLake},true));
        }
        [Serializable] sealed class WorldEvidence {public string assetPath,revision,contentHash;public int colliders;public bool hasLake;}
        sealed class CountingSimulation:IHeightVerificationSimulator
        {
            public int calls;public bool cancelFirst,invalidFirst;readonly HeightSimulationResult result;
            public CountingSimulation(HeightSimulationResult value){result=value;}
            public Task<HeightSimulationResult> Run(HeightVerificationJob job,CancellationToken token){calls++;if(invalidFirst){invalidFirst=false;throw new HeightInvalidSimulationException("invalid_simulation");}if(cancelFirst){cancelFirst=false;throw new OperationCanceledException();}return Task.FromResult(result);}
        }
        sealed class FakeTransport:IHeightVerificationTransport
        {
            public HeightVerificationJob job;public int claims,transientClaimFailures;public Action onVerified;public bool failAfterPublication,failBeforePublication;
            public FakeTransport(HeightVerificationJob source){job=JsonUtility.FromJson<HeightVerificationJob>(JsonUtility.ToJson(source));job.status="pending";job.leaseUntil=null;}
            public Task<HeightVerificationJob> Call(string op,HeightVerifierRequest request,CancellationToken cancellation)
            {
                if(op=="claim"){claims++;if(transientClaimFailures>0){transientClaimFailures--;throw new IOException("simulated temporary queue outage");}job.leaseId=request.leaseId;job.leaseUntil=DateTime.UtcNow.AddMinutes(3).ToString("O");}
                else if(op=="reject"){job.status="rejected";job.reason=request.reason;}
                else if(op=="complete")
                {if(failBeforePublication)throw new IOException("simulated connection loss before write");job.status="verified";job.score=request.score;onVerified?.Invoke();if(failAfterPublication){failAfterPublication=false;throw new IOException("simulated lost response after write");}}
                return Task.FromResult(JsonUtility.FromJson<HeightVerificationJob>(JsonUtility.ToJson(job)));
            }
        }
    }
}
#endif
