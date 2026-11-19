using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using JunkyardRocketClub.Verification;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightMatchDevelopment
    {
        [Serializable] sealed class Result
        {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<FlightRow> flights=new List<FlightRow>();public bool playerBuild=false,cloudChanged=false;}
        [Serializable] sealed class FlightRow {public string name;public int cost,renderedTracks,physicalInstances,score,compressedBytes;public float peak,duration;public double computeSeconds;}
        static Result result;static CancellationTokenSource cancel;
        static HeightMatchDevelopment(){EditorApplication.delayCall+=LinkWorld;EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Match.Phase0",false)){SessionState.SetBool("JRC.Match.Phase0",false);EditorApplication.delayCall+=Run;}};}
        static void LinkWorld()
        {
            var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>("Assets/JunkyardRocketClub/Data/WorkshopAssets.asset");
            var world=AssetDatabase.LoadAssetAtPath<HeightVerificationWorld>("Assets/JunkyardRocketClub/Verification/HeightVerificationWorld.asset");
            if(assets&&world&&!assets.matchWorld){assets.matchWorld=world;EditorUtility.SetDirty(assets);AssetDatabase.SaveAssetIfDirty(assets);}
        }
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - rules and real physics (no build)")]
        public static void Start()
        {if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Match.Phase0",true);EditorApplication.isPlaying=true;}
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);result.checks.Add(name);}
        static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)result.errors.Add(message);}
        static async void Run()
        {
            result=new Result();cancel=new CancellationTokenSource(TimeSpan.FromSeconds(90));Application.logMessageReceived+=Log;
            try
            {
                var end=EditorApplication.timeSinceStartup+20;WorkshopSession s;
                while(!(s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>())||s.shop?.catalog==null){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException("Game boot");await Task.Yield();}
                var catalog=s.shop.catalog;var world=AssetDatabase.LoadAssetAtPath<HeightVerificationWorld>("Assets/JunkyardRocketClub/Verification/HeightVerificationWorld.asset");Check(world,"Frozen physical environment exists");
                string original=JsonUtility.ToJson(s.progress.data);var starter=HeightMatchRules.Starter(catalog);
                Check(HeightMatchRules.Validate(starter,catalog,out var error,out int cost)&&cost==39,"Starter is legal and uses 39 match gold: "+error);
                var doubleBottle=starter.Copy();doubleBottle.pieces.RemoveAll(p=>p.id=="N01");
                doubleBottle.nodes.Add(new BuildNode{instanceId="joint-1",definitionId="J01",parentId="root",socket="top"});
                doubleBottle.nodes.Add(new BuildNode{instanceId="bottle-2",definitionId="B02",parentId="joint-1",socket="upper"});
                doubleBottle.nodes.Add(new BuildNode{instanceId="nose-2",definitionId="N02",parentId="bottle-2",socket="top"});
                doubleBottle.nodes.Add(new BuildNode{instanceId="tape-2",definitionId="R01",parentId="bottle-2",socket="body"});
                Check(HeightMatchRules.Validate(doubleBottle,catalog,out error,out cost)&&cost==69,"Series reservoir is legal and uses 69 match gold: "+error);
                var parallel=starter.Copy();parallel.pieces[0].id="B01";parallel.pieces.First(p=>p.id=="P02").id="P01";
                parallel.nodes.Add(new BuildNode{instanceId="rack-1",definitionId="J03",parentId="root",socket="body"});
                for(int i=0;i<2;i++){string id="bottle-"+i;parallel.nodes.Add(new BuildNode{instanceId=id,definitionId="B01",parentId="rack-1",socket=i==0?"left":"right"});parallel.nodes.Add(new BuildNode{instanceId="nozzle-"+i,definitionId="P01",parentId=id,socket="bottom"});parallel.nodes.Add(new BuildNode{instanceId="tape-"+i,definitionId="R01",parentId=id,socket="body"});}
                // The two root bottles have different fin mounting bounds; adapt the same valid preset.
                float h=catalog.First(p=>p.id=="B01").height;foreach(var p in parallel.pieces.Where(p=>p.id=="F01"))p.position=new Vector3(p.position.x,-h*.25f,p.position.z);
                Check(HeightMatchRules.Validate(parallel,catalog,out error,out cost)&&cost==93,"Parallel design is legal and uses 93 match gold: "+error);
                Reject(starter,catalog,d=>d.gasId="helium","Unavailable gas rejected");Reject(starter,catalog,d=>d.fill=float.NaN,"Nonfinite fill rejected");Reject(starter,catalog,d=>d.fill=.71f,"Fill above 70 percent rejected");Reject(starter,catalog,d=>d.preparedPressure=100,"Overpressure rejected");Reject(starter,catalog,d=>d.pieces[0].id="B06","Unavailable bottle rejected");
                Reject(doubleBottle,catalog,d=>d.nodes[0].parentId=d.nodes[1].instanceId,"Cyclic graph rejected");Reject(parallel,catalog,d=>d.nodes.RemoveAll(n=>n.instanceId=="nozzle-0"),"Parallel bottle without nozzle rejected");Reject(doubleBottle,catalog,d=>d.nodes.Add(new BuildNode{instanceId="forbidden-valve",definitionId="J05",parentId="bottle-2",socket="top"}),"Unavailable automatic module rejected");
                foreach(var entry in new[]{("single",starter),("series",doubleBottle),("parallel",parallel)})
                {
                    var watch=System.Diagnostics.Stopwatch.StartNew();var clip=await HeightMatchSimulation.Run(entry.Item2,catalog,world,Guid.NewGuid().ToString("N"),cancel.Token);
                    var bytes=HeightMatchReplayCodec.Encode(clip);var read=HeightMatchReplayCodec.Decode(bytes);
                    HeightMatchRules.Validate(entry.Item2,catalog,out _,out cost);
                    result.flights.Add(new FlightRow{name=entry.Item1,cost=cost,renderedTracks=clip.tracks.Length,physicalInstances=entry.Item2.pieces.Count+entry.Item2.nodes.Count+(string.IsNullOrEmpty(entry.Item2.tape)?0:1),score=clip.score,peak=clip.peak,duration=clip.duration,compressedBytes=bytes.Length,computeSeconds=watch.Elapsed.TotalSeconds});
                    Check(clip.peak>.1f&&clip.frames.Count>2,"Real PhysX liftoff and sampled flight: "+entry.Item1);
                    Check(read.score==clip.score&&read.tracks.Length==clip.tracks.Length&&read.frames.Count==clip.frames.Count,"Compressed replay preserves tracks, samples and score: "+entry.Item1);
                    Check(read.rootTape==entry.Item2.tape,"Replay preserves reinforcement appearance: "+entry.Item1);
                    Check(read.At(read.duration).time==read.duration,"Replay contains final frame: "+entry.Item1);
                    var repeat=await HeightMatchSimulation.Run(entry.Item2,catalog,world,Guid.NewGuid().ToString("N"),cancel.Token);Check(repeat.score==clip.score&&Mathf.Abs(repeat.peak-clip.peak)<.05f,"Repeated isolated simulation agrees: "+entry.Item1);
                }
                Check(JsonUtility.ToJson(s.progress.data)==original,"Isolated simulations do not modify player save or gold");
                await TransportChecks();RoomChecks(catalog,starter);ScoringChecks(catalog,starter);Check(HeightMatchRules.Quantize(.05f)==1&&HeightMatchRules.Quantize(.049f)==0,"0.1 m quantization uses explicit midpoint rule");
                try{HeightMatchReplayCodec.Decode(new byte[]{1,2,3});Check(false,"Malformed replay rejected");}catch(InvalidDataException){Check(true,"Malformed compressed replay rejected");}
            }
            catch(Exception e){result.failure=e.ToString();}
            finally
            {
                cancel?.Dispose();Application.logMessageReceived-=Log;result.passed=string.IsNullOrEmpty(result.failure)&&result.errors.Count==0;
                string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MultiplayerV33"));Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"phase0.json"),JsonUtility.ToJson(result,true));
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);
                Debug.Log("MATCH PHASE0 passed="+result.passed+" checks="+result.checks.Count+" failure="+result.failure);EditorApplication.isPlaying=false;
            }
        }
        static async Task TransportChecks()
        {
            using(var server=new ObserverTlsServer(XRObserver.Security.BouncyCastleObserverCertificate.Create))
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15)))
            using(var client=await ObserverTlsConnection.Connect("127.0.0.1",server.Port,server.Fingerprint,timeout.Token))
            {
                ObserverTlsConnection peer=null;while(!server.TryAccept(out peer)){timeout.Token.ThrowIfCancellationRequested();await Task.Yield();}
                using(peer)
                {
                    await client.Send("{\"kind\":\"hello\"}");string text=null;while(!peer.TryReceive(out text)){timeout.Token.ThrowIfCancellationRequested();await Task.Yield();}Check(text=="{\"kind\":\"hello\"}","Actual pinned TLS socket carries client packet");
                    await peer.Send("{\"kind\":\"reply\"}");while(!client.TryReceive(out text)){timeout.Token.ThrowIfCancellationRequested();await Task.Yield();}Check(text=="{\"kind\":\"reply\"}","Actual pinned TLS socket carries server reply");
                    try{using(var bad=await ObserverTlsConnection.Connect("127.0.0.1",server.Port,new string('0',64),timeout.Token)){Check(false,"Wrong room certificate rejected");}}
                    catch(System.Security.Authentication.AuthenticationException){Check(true,"Wrong room certificate rejected");}
                }
            }
        }
        static HeightMatchReplay FixtureClip(string run,string id,SavedDesign design,int score)
        {
            var r=new HeightMatchReplay{runId=run+"-"+id,inputHash=HeightMatchRules.Hash(JsonUtility.ToJson(design)),score=score,peak=score*.1f,duration=1,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B02"}}};
            r.frames.Add(new HeightMatchFrame{time=0,height=0,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity}}});
            r.frames.Add(new HeightMatchFrame{time=1,height=score*.1f,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity,position=Vector3.up*(score*.1f)}}});return r;
        }
        // Synthetic trajectories only exercise ranking/state boundaries. Liftoff and repeatability
        // are separately verified above against the actual isolated PhysX scene.
        static void ScoringChecks(RocketPartDefinition[] catalog,SavedDesign starter)
        {
            for(int count=2;count<=4;count++)
            {
                double time=0;var room=new HeightMatchRoom(catalog,()=>time);var sequences=new int[count];
                for(int i=0;i<count;i++){string id="p"+i;room.Join(id,id,out _);room.Command(id,++sequences[i],"confirm",0,null,out _);}
                Check(room.Command("p0",++sequences[0],"start",0,null,out _),count+" player confirmed lobby starts");
                for(int round=1;round<=3;round++)
                {
                    for(int i=0;i<count;i++)Check(room.Command("p"+i,++sequences[i],"submit",round,starter,out _),count+"p round "+round+" submission "+i);
                    string run=room.State.runId;var clips=new Dictionary<string,HeightMatchReplay>();
                    for(int i=0;i<count;i++)clips.Add("p"+i,FixtureClip(run,"p"+i,starter,i<2?0:10));
                    room.SupplyReplays(run,clips);Check(room.State.members.All(p=>p.totalPoints==(round-1)*(p.id=="p0"||p.id=="p1"?HeightMatchRules.Points(count,count-1):HeightMatchRules.Points(count,1))),"No points are awarded before common flight ends "+count+"p "+round);
                    for(int i=0;i<count;i++)room.Command("p"+i,++sequences[i],"replay-ready",round,null,out _);
                    time+=3;foreach(var p in room.State.members)room.Heartbeat(p.id);room.Tick();time+=1;room.Tick();
                    Check(room.State.members.First(p=>p.id=="p0").roundPoints==HeightMatchRules.Points(count,count-1),"Valid 0m receives tied place and skipped ranks "+count+"p "+round);
                    int before=room.State.members.Sum(p=>p.totalPoints);room.Tick();room.Tick();Check(before==room.State.members.Sum(p=>p.totalPoints),"Repeated ticks cannot settle twice "+count+"p "+round);
                    if(round<3)
                    {
                        room.Command("p0",++sequences[0],"next",round,null,out _);Check(room.State.phase==HeightMatchPhase.Results,"One ready player cannot edit early "+count+"p "+round);
                        for(int i=1;i<count;i++)room.Command("p"+i,++sequences[i],"next",round,null,out _);
                        Check(room.State.phase==HeightMatchPhase.Building&&room.State.deadline==time+120,"Next round opens a shared 120s deadline "+count+"p "+round);
                    }
                }
                Check(room.State.phase==HeightMatchPhase.Complete&&room.State.round==3,"Exactly three confirmed rounds finish "+count+"p");
            }
            double now=0;var absent=new HeightMatchRoom(catalog,()=>now);
            foreach(string id in new[]{"host","guest","absent"}){absent.Join(id,id,out _);absent.Command(id,1,"confirm",0,null,out _);}absent.Command("host",2,"start",0,null,out _);
            absent.Command("host",3,"submit",1,starter,out _);absent.Command("guest",2,"submit",1,starter,out _);now=180;absent.Heartbeat("host");absent.Heartbeat("guest");absent.Tick();
            var paths=new Dictionary<string,HeightMatchReplay>{{"host",FixtureClip(absent.State.runId,"host",starter,0)},{"guest",FixtureClip(absent.State.runId,"guest",starter,0)}};absent.SupplyReplays(absent.State.runId,paths);
            absent.Command("host",4,"replay-ready",1,null,out _);absent.Command("guest",3,"replay-ready",1,null,out _);now+=3;absent.Tick();now++;absent.Tick();
            Check(absent.State.members.First(p=>p.id=="absent").roundPoints==0&&absent.State.members.First(p=>p.id=="host").roundPoints==5,"Unsubmitted participant gets zero; valid zero-height ties for first");
            absent.Disconnect("host");now+=29;Check(absent.Resume("host"),"Host may resume within thirty seconds");absent.Disconnect("host");now+=31;absent.Tick();Check(absent.State.phase==HeightMatchPhase.Closed&&absent.State.members.First(p=>p.id=="host").totalPoints==5,"Lost host voids unconfirmed play while preserving confirmed rounds");
        }
        static void Reject(SavedDesign good,RocketPartDefinition[] catalog,Action<SavedDesign> change,string name)
        {var d=good.Copy();change(d);Check(!HeightMatchRules.Validate(d,catalog,out _,out _),name);}
        static void RoomChecks(RocketPartDefinition[] catalog,SavedDesign starter)
        {
            double time=0;var room=new HeightMatchRoom(catalog,()=>time);
            Check(room.Join("host","房主",out _)&&room.Join("guest","朋友",out _),"Two real room identities accepted");
            Check(!room.Command("host",1,"start",0,null,out _),"Cannot start before guest confirms rules");
            Check(room.Command("guest",1,"confirm",0,null,out _)&&room.Command("host",1,"start",0,null,out _),"Confirmed roster starts shared 180 second build");
            Check(room.State.phase==HeightMatchPhase.Building&&room.State.deadline==180,"First round shared deadline");
            Check(room.Command("host",2,"submit",1,starter,out _)&&room.Command("host",2,"submit",1,starter,out _),"Retrying same submit is idempotent");
            var different=starter.Copy();different.fill=.4f;Check(!room.Command("host",2,"submit",1,different,out _),"Reusing sequence with different payload is rejected");
            Check(room.Command("host",3,"unready",1,null,out _)&&room.Command("host",4,"submit",1,starter,out _),"Unready permits a new submitted revision");
            Check(room.Command("guest",2,"submit",1,starter,out _)&&room.State.phase==HeightMatchPhase.Computing,"All submissions freeze together");
            Check(!room.Command("host",5,"unready",1,null,out _),"Cannot unready frozen design");
            Check(!room.SupplyReplays("obsolete-run",new Dictionary<string,HeightMatchReplay>()),"Late result for another run rejected");
            time=21;room.Tick();Check(room.State.phase==HeightMatchPhase.Closed,"Compute timeout cannot turn into a false result");
            Check(HeightMatchRules.Points(2,1)==3&&HeightMatchRules.Points(3,2)==3&&HeightMatchRules.Points(4,3)==2,"Approved 2/3/4-player point tables");
        }
    }
}
#endif
