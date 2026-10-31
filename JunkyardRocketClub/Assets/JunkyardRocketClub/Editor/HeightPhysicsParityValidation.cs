#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]public static class HeightPhysicsParityValidation
    {
        [Serializable]sealed class Sample{public float time;public Vector3 position;public Quaternion rotation;}
        [Serializable]sealed class Row
        {
            public string name;public float soloPeak,matchPeak,repeatPeak,soloContactTime,matchContactTime,maxAirbornePositionError,maxAirborneRotationError,soloDrift,matchDrift,soloDescentTilt,matchDescentTilt,landingPositionError;
            public List<Sample> liveSamples=new List<Sample>();
        }
        [Serializable]sealed class Report{public bool passed,phone,playerBuild=false,cloudChanged=false;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<Row> cases=new List<Row>();}
        static Report report;static string folder;
        static HeightPhysicsParityValidation(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Physics.Parity",false)){SessionState.SetBool("JRC.Physics.Parity",false);EditorApplication.delayCall+=Run;}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Physics.ParityRestore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Physics.ParityOldPreview",false));SessionState.SetBool("JRC.Physics.ParityRestore",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Solo versus multiplayer physics PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Solo versus multiplayer physics Phone (no build)")]public static void Phone()=>Start(true);
        static void Start(bool phone)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Physics.ParityOldPreview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Physics.ParityRestore",true);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Physics.Parity",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static async Task Frames(int count=1){for(int i=0;i<count;i++){int f=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==f);}}
        static async Task Until(Func<bool> predicate,string name,float seconds=25)
        {double until=EditorApplication.timeSinceStartup+seconds;while(!predicate()){if(EditorApplication.timeSinceStartup>until)throw new TimeoutException(name);await Frames();}}
        static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);}
        static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);}
        static void Capture(string name){var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
        static float Side(Vector3 v)=>new Vector2(v.x,v.z).magnitude;
        static async void Run()
        {
            report=new Report();Application.logMessageReceived+=Log;WorkshopSession s=null;ClubProgress original=null;SavedDesign oldDesign=null;float oldBest=0;string originalJson=null;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"Boot");s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var club=s.heightWorkshop;await Frames(12);
                report.phone=s.rig.touch;folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MultiplayerV36/Parity/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                foreach(var shape in WorkshopAssets.Active.matchWorld.shapes.Where(v=>v.name.StartsWith("Lake valley",StringComparison.Ordinal)))
                {
                    var collider=s.GetComponentsInChildren<MeshCollider>().First(v=>v.name==shape.name);
                    Check(collider.sharedMesh.vertices.SequenceEqual(shape.vertices)&&collider.sharedMesh.triangles.SequenceEqual(shape.triangles)&&Mathf.Abs(collider.contactOffset-shape.contactOffset)<.000001f,"Solo terrain collision equals the authority snapshot regardless of visual LOD: "+shape.name);
                }
                original=s.progress;oldDesign=s.CaptureDesign();oldBest=s.bestHeight;originalJson=JsonUtility.ToJson(original.data);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"jrc-parity-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.bestHeight=0;
                var starter=HeightMatchRules.Starter(s.shop.catalog);var angled=starter.Copy();angled.launchAngle=8;
                var series=starter.Copy();series.pieces.RemoveAll(p=>p.id=="N01");series.nodes.Add(new BuildNode{instanceId="joint-1",definitionId="J01",parentId="root",socket="top"});series.nodes.Add(new BuildNode{instanceId="bottle-2",definitionId="B02",parentId="joint-1",socket="upper"});series.nodes.Add(new BuildNode{instanceId="nose-2",definitionId="N02",parentId="bottle-2",socket="top"});series.nodes.Add(new BuildNode{instanceId="tape-2",definitionId="R01",parentId="bottle-2",socket="body"});
                foreach(var input in new[]{("single",starter),("angled",angled),("series",series)})
                {
                    var design=input.Item2;var row=new Row{name=input.Item1};report.cases.Add(row);
                    if(s.phase==SessionPhase.Result){s.Retry();await Until(()=>!s.IsTransferring&&club.Step==HeightStep.Assembly,"Retry");}s.ClearAssembly();s.phase=SessionPhase.Build;club.Back();
                    Check(s.RestoreDesign(design.Copy()),row.name+" restores through the ordinary solo assembly path");club.Advance();Check(club.CanAddPower,row.name+" enters solo power preparation");club.SetFill(design.fill);club.SetPressure(design.preparedPressure);club.Advance();
                    await Until(()=>!s.IsTransferring&&club.Step==HeightStep.Launch,"Mount");var origin=s.launchPosition;Check(Mathf.Abs(s.pressure-48)<.001f,row.name+" uses identical pressure and mounted pose");club.Advance();
                    await Until(()=>s.phase==SessionPhase.Flying,"Liftoff");bool descentCaptured=false;double end=EditorApplication.timeSinceStartup+25;
                    var flight=(RocketFlight)typeof(WorkshopSession).GetField("flight",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(s);
                    while(s.phase==SessionPhase.Flying)
                    {
                        if(EditorApplication.timeSinceStartup>end)throw new TimeoutException("Solo landing "+row.name);
                        var body=s.bottle.body;var sample=new Sample{time=flight.elapsed,position=body.position-origin,rotation=body.rotation};
                        if(row.liveSamples.Count==0||sample.time>row.liveSamples.Last().time)row.liveSamples.Add(sample);
                        if(!s.IsSettling){row.soloDrift=Mathf.Max(row.soloDrift,Side(sample.position));if(s.LiveVelocity.y< -2){row.soloDescentTilt=Mathf.Max(row.soloDescentTilt,Vector3.Angle(body.rotation*Vector3.up,Vector3.up));if(!descentCaptured){Capture(row.name+"-solo-descent");descentCaptured=true;}}}
                        await Frames();
                    }
                    Check(s.phase==SessionPhase.Result&&s.LastReport.landed,row.name+" completes an actual solo PhysX descent and landing");row.soloPeak=s.lastHeight;row.soloContactTime=s.LastReport.events.First(e=>e.kind=="GROUND_CONTACT"||e.kind=="WATER_CONTACT").time;var landing=s.bottle.body.position-origin;
                    Capture(row.name+"-solo-landed");
                    var clip=await HeightMatchSimulation.Run(design,s.shop.catalog,WorkshopAssets.Active.matchWorld,"parity-"+row.name,CancellationToken.None);
                    var repeat=await HeightMatchSimulation.Run(design,s.shop.catalog,WorkshopAssets.Active.matchWorld,"repeat-"+row.name,CancellationToken.None);
                    File.WriteAllText(Path.Combine(folder,row.name+"-match-replay.json"),JsonUtility.ToJson(clip,true));
                    row.matchPeak=clip.peak;row.repeatPeak=repeat.peak;row.matchContactTime=clip.events.First(e=>e.kind=="GROUND_CONTACT"||e.kind=="WATER_CONTACT").time;int rootIndex=Array.FindIndex(clip.tracks,p=>p.id=="root");
                    Check(Vector3.Distance(origin,clip.origin)<.0001f,row.name+" uses the same world launch datum");
                    foreach(var f in clip.frames.Where(f=>f.time<row.matchContactTime))
                    {row.matchDrift=Mathf.Max(row.matchDrift,Side(f.poses[rootIndex].position));if(f.time>clip.events.First(e=>e.kind=="APOGEE").time+.2f)row.matchDescentTilt=Mathf.Max(row.matchDescentTilt,Vector3.Angle(f.poses[rootIndex].rotation*Vector3.up,Vector3.up));}
                    foreach(var f in row.liveSamples.Where(f=>f.time>.1f&&f.time<Mathf.Min(row.soloContactTime,row.matchContactTime)-.1f))
                    {
                        var a=clip.At(f.time);int i=clip.frames.IndexOf(a);var b=clip.frames[Math.Min(i+1,clip.frames.Count-1)];float u=Mathf.InverseLerp(a.time,b.time,f.time);
                        row.maxAirbornePositionError=Mathf.Max(row.maxAirbornePositionError,Vector3.Distance(f.position,Vector3.Lerp(a.poses[rootIndex].position,b.poses[rootIndex].position,u)));
                        row.maxAirborneRotationError=Mathf.Max(row.maxAirborneRotationError,Quaternion.Angle(f.rotation,Quaternion.Slerp(a.poses[rootIndex].rotation,b.poses[rootIndex].rotation,u)));
                    }
                    row.landingPositionError=Vector3.Distance(landing,clip.frames.Last().poses[rootIndex].position);
                    Check(Mathf.Abs(row.soloPeak-row.matchPeak)<.05f,row.name+" live solo and multiplayer peak agree within 5 cm");
                    Check(row.maxAirbornePositionError<.12f&&row.maxAirborneRotationError<3,row.name+" full ascent/descent trajectory and attitude agree within replay sampling tolerance");
                    Check(Mathf.Abs(row.soloContactTime-row.matchContactTime)<.05f&&row.landingPositionError<.15f,row.name+" ground-contact time and settled position agree");
                    Check(repeat.score==clip.score&&Mathf.Abs(repeat.peak-clip.peak)<.001f,row.name+" common wind is repeatable, not per-client randomness");
                    if(row.name=="single")Check(row.soloDrift>.02f&&row.matchDrift>.02f&&row.soloDescentTilt>45&&row.matchDescentTilt>45,"Both modes respond to outdoor cross-flow and naturally turn during descent");
                    await Until(()=>club.FlightCamera.ResultsReady,"Camera return",8);
                }
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(s&&original!=null){if(s.phase==SessionPhase.Result)s.Retry();s.ClearAssembly();s.phase=SessionPhase.Build;s.heightWorkshop.FlightCamera.ReturnToBench(true);s.progress=original;s.bestHeight=oldBest;s.heightWorkshop.Back();if(oldDesign?.saved==true)s.RestoreDesign(oldDesign);s.ResetDesignHistory();Check(JsonUtility.ToJson(original.data)==originalJson,"Original player save and gold remain unchanged");}
                Application.logMessageReceived-=Log;report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0;
                if(folder!=null)File.WriteAllText(Path.Combine(folder,"physics-parity.json"),JsonUtility.ToJson(report,true));SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);Debug.Log("PHYSICS PARITY passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
