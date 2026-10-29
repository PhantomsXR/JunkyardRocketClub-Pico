#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug=UnityEngine.Debug;
namespace JunkyardRocketClub
{
    // Editor-only feasibility probe. No network submission or production ranking is installed.
    public sealed class HeightRankingValidation:MonoBehaviour
    {
        [Serializable] public sealed class Run
        {
            public string family,mode,inputHash,flightId,events,failure;
            public int repetition,steps,scoreDecimetres; public float peak,duration;
            public double simulationMilliseconds; public bool completed,landed,isolated;
        }
        [Serializable] public sealed class Group
        {public string family,mode; public int count;public float minimum,maximum,spread;public bool repeatableWithinFiveCentimetres;}
        [Serializable] public sealed class Result
        {
            public string scope="Unity Editor / macOS / active iOS target. Not a device, server or cross-platform determinism claim.";
            public string unityVersion,catalogHash,rulesHash,environment="HeightWorkshop scene, existing launch stand, terrain, launch-relative height, deterministic elapsed-time wind";
            public int physicsVersion=FlightReport.CurrentPhysicsVersion;public float fixedStep;
            public bool passed;public string failure; public List<string> checks=new List<string>(),errors=new List<string>();
            public List<Run> runs=new List<Run>();public List<Group> groups=new List<Group>();
        }
        readonly Result result=new Result();readonly Dictionary<string,SavedDesign> inputs=new Dictionary<string,SavedDesign>();
        WorkshopSession s;HeightWorkshop club;ClubProgress original;Scene home,isolated;bool restored;
        float oldScale,oldStep;bool oldSessionEnabled;int oldCapture;RocketPhysics activePhysics;Transform uiParent;GameObject uiPanel;
        const string Folder="../Design/LeaderboardV24/Validation";
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly MethodInfo Tick=typeof(RocketPhysics).GetMethod("FixedUpdate",Private);
        static readonly MethodInfo Lift=typeof(WorkshopSession).GetMethod("Liftoff",Private);
        static readonly MethodInfo Finish=typeof(WorkshopSession).GetMethod("Finish",Private);
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        public void CaptureBackground()=>StartCoroutine(Background());
        IEnumerator Background()
        {
            for(int i=0;i<8;i++)yield return null;
            var owner=FindAnyObjectByType<WorkshopSession>();var panel=owner.heightWorkshop.UI.Document.rootVisualElement;
            panel.style.display=UnityEngine.UIElements.DisplayStyle.None;
            yield return null;yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes("../Design/LeaderboardV24/assets/workshop.png",image.EncodeToPNG());Destroy(image);
            panel.style.display=UnityEngine.UIElements.DisplayStyle.Flex;
            Debug.Log("RANKING DESIGN background captured without HUD");UnityEditor.EditorApplication.isPlaying=false;
        }

        void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(message);}
        void Check(bool okay,string message){if(!okay)throw new Exception(message);result.checks.Add(message);}
        static string Hash(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
        IEnumerator Wait(Func<bool> ready,string label,float seconds=35)
        {float until=Time.realtimeSinceStartup+seconds;while(!ready()&&Time.realtimeSinceStartup<until)yield return null;Check(ready(),label);}
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        string Add(string id,string socket="root")
        {Check(club.Build.Add(D(id),socket),"Install fixture "+id);return club.Build.Nodes.Last().instanceId;}
        void ResetBench()
        {
            if(activePhysics){activePhysics.Stop();activePhysics.enabled=true;activePhysics=null;}
            s.phase=SessionPhase.Build;s.pressure=0;typeof(HeightWorkshop).GetProperty("Step").SetValue(club,HeightStep.Assembly);
            s.ClearAssembly();club.RestorePreparation(0);club.FlightCamera.ReturnToBench(true);
        }
        void Core(string bottle="B02",string fin="F01")
        {ResetBench();s.gasId="air";s.fill=.3f;s.launchAngle=0;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");Check(club.Install(D(bottle),1)&&club.Install(D("P01"),1)&&club.Install(D(fin),3),"Build core "+bottle);}
        void SaveInput(string name,float pressure)
        {var d=s.CaptureDesign();d.name=name;d.preparedPressure=pressure;inputs.Add(name,JsonUtility.FromJson<SavedDesign>(JsonUtility.ToJson(d)));}
        void Fixtures()
        {
            Core();SaveInput("air-single",48);s.gasId="nitrogen";SaveInput("nitrogen-single",48);s.gasId="helium";SaveInput("helium-single",48);
            Core();var joint=Add("J01");Add("B02",joint+"/upper");SaveInput("serial",48);
            Core();var rack=Add("J03");foreach(var side in new[]{"left","right"}){var b=Add("B01",rack+"/"+side);Add("P01",b+"/bottom");}SaveInput("parallel",48);
            Core();var release=Add("J04");var upper=Add("B01",release+"/upper");Add("P01",upper+"/bottom");club.Build.SetTiming(release,.4f,.7f,true);SaveInput("auto-stage",48);
            Core("B06");SaveInput("fin-failure",120);
            Core("B01");SaveInput("burst",Mathf.Min(220,D("B01").strength*1.27f));
            File.WriteAllText(Path.Combine(Folder,"inputs.json"),"["+string.Join(",",inputs.Values.Select(d=>JsonUtility.ToJson(d)))+"]");
            var valid=inputs["air-single"].Copy();Check(s.ValidateDesign(valid),"A serialized legal design passes restoration validation");
            valid.fill=float.NaN;Check(!s.ValidateDesign(valid),"Reject NaN liquid input");valid=inputs["air-single"].Copy();valid.preparedPressure=float.PositiveInfinity;Check(!s.ValidateDesign(valid),"Reject infinite pressure input");
            valid=inputs["air-single"].Copy();valid.gasId="invalid-gas";Check(!s.ValidateDesign(valid),"Reject unknown gas");valid=inputs["air-single"].Copy();valid.nodes.Add(new BuildNode{instanceId="fake-node",definitionId="B02",parentId="missing",socket="upper"});Check(!s.ValidateDesign(valid),"Reject broken assembly graph");
        }
        IEnumerator Prepare(SavedDesign input)
        {
            ResetBench();yield return null;Check(s.RestoreDesign(input),"Restore frozen blueprint "+input.name);yield return null;
            club.Advance();Check(club.SetFill(input.fill,false)&&club.SetPressure(input.preparedPressure,false),"Restore launch parameters "+input.name);
            club.Advance();yield return Wait(()=>!s.IsTransferring&&s.phase==SessionPhase.Mounted,"Mount completes "+input.name,10);
        }
        void MoveToIsolation()
        {
            home=s.gameObject.scene;isolated=SceneManager.CreateScene("Ranking probe "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            // Keep the live UIToolkit document in its original scene: moving it discards runtime styles.
            uiPanel=club.UI.Document.gameObject;uiParent=uiPanel.transform.parent;uiPanel.transform.SetParent(null,true);
            foreach(var root in home.GetRootGameObjects())if(root!=gameObject&&root!=uiPanel)SceneManager.MoveGameObjectToScene(root,isolated);
            SceneManager.SetActiveScene(isolated);
            Check(isolated.GetPhysicsScene().IsValid()&&!isolated.GetPhysicsScene().Equals(Physics.defaultPhysicsScene),"A separate PhysX scene owns all workshop colliders");
        }
        IEnumerator LeaveIsolation()
        {
            if(isolated.IsValid()&&isolated.isLoaded){SceneManager.SetActiveScene(home);foreach(var root in isolated.GetRootGameObjects())SceneManager.MoveGameObjectToScene(root,home);var unload=SceneManager.UnloadSceneAsync(isolated);while(unload!=null&&!unload.isDone)yield return null;}
            isolated=default;if(uiPanel&&uiParent)uiPanel.transform.SetParent(uiParent,true);s.enabled=oldSessionEnabled;if(activePhysics)activePhysics.enabled=true;
        }
        IEnumerator Manual(string family,int repetition,int batch)
        {
            var input=JsonUtility.FromJson<SavedDesign>(JsonUtility.ToJson(inputs[family]));yield return Prepare(input);
            var row=new Run{family=family,repetition=repetition,mode="isolated-batch-"+batch,inputHash=Hash(JsonUtility.ToJson(input)),isolated=true};
            MoveToIsolation();s.enabled=false;Lift.Invoke(s,null);activePhysics=s.bottle.GetComponent<RocketPhysics>();
            var model=(RocketFlight)typeof(WorkshopSession).GetField("flight",Private).GetValue(s);var timer=new Stopwatch();
            if(activePhysics)activePhysics.enabled=false;
            while(model!=null&&!model.finished&&row.steps<7200)
            {
                timer.Start();for(int i=0;i<batch&&!model.finished&&row.steps<7200;i++)
                {Tick.Invoke(activePhysics,null);isolated.GetPhysicsScene().Simulate(Time.fixedDeltaTime);activePhysics.Snapshot();row.steps++;}timer.Stop();yield return null;
            }
            if(s.phase!=SessionPhase.Result)Finish.Invoke(s,new object[]{model.peak,model.failure,null});
            row.simulationMilliseconds=timer.Elapsed.TotalMilliseconds;Capture(row,model);yield return LeaveIsolation();
        }
        IEnumerator Normal(string family,int repetition,float scale)
        {
            yield return Prepare(inputs[family]);Time.timeScale=scale;var row=new Run{family=family,repetition=repetition,mode="game-timescale-"+scale,inputHash=Hash(JsonUtility.ToJson(inputs[family]))};
            club.Advance();yield return Wait(()=>s.phase==SessionPhase.Result,"Normal player-loop flight completes "+family,45);
            var model=(RocketFlight)typeof(WorkshopSession).GetField("flight",Private).GetValue(s);Capture(row,model);Time.timeScale=1;
            yield return Wait(()=>club.Highlights.Ready,"Replay seals after normal flight",10);
        }
        void Capture(Run row,RocketFlight model)
        {
            var report=s.LastReport;row.peak=report.peak;row.flightId=report.flightId;row.completed=report.completed;row.landed=report.landed;row.failure=report.failure;row.duration=model?.elapsed??0;
            row.events=string.Join(",",report.events.Where(e=>new[]{"PART_DETACHED","AUTO_SEPARATED","TANK_BURST","CONNECTION_FAILED","BOTTLE_BURST"}.Contains(e.kind)).Select(e=>e.kind));
            row.scoreDecimetres=(int)Math.Round(row.peak*10,MidpointRounding.AwayFromZero);result.runs.Add(row);
            Check(row.completed&&float.IsFinite(row.peak)&&row.peak>=0,"Finite completed score "+row.family+" / "+row.mode);
            Check(report.physicsVersion==FlightReport.CurrentPhysicsVersion&&report.design!=null,"Frozen design and physics version survive settlement");
            Check(FlightReportArchive.Read(s.progress.SavePath).flights.Count(f=>f.flightId==row.flightId)==1,"Archive records flight ID exactly once");
            Debug.Log("RANKING PROBE "+row.family+" "+row.mode+" #"+row.repetition+" peak="+row.peak.ToString("F6")+" ms="+row.simulationMilliseconds.ToString("F2"));
            File.WriteAllText(Path.Combine(Folder,"progress.json"),JsonUtility.ToJson(result,true));
        }
        IEnumerator RunAll()
        {
            Fixtures();yield return null;
            // Interleave cases so shared state cannot hide behind consecutive identical launches.
            for(int repeat=0;repeat<3;repeat++)foreach(var family in inputs.Keys.ToArray())yield return Manual(family,repeat,repeat==1?1:72);
            foreach(var family in new[]{"air-single","auto-stage","fin-failure"})for(int repeat=0;repeat<2;repeat++)yield return Normal(family,repeat,repeat==0?1:5);
            foreach(var group in result.runs.GroupBy(r=>r.family))
            {
                float low=group.Min(r=>r.peak),high=group.Max(r=>r.peak);result.groups.Add(new Group{family=group.Key,mode="all modes",count=group.Count(),minimum=low,maximum=high,spread=high-low,repeatableWithinFiveCentimetres=high-low<=.05f});
            }
            Check(result.runs.Select(r=>r.flightId).Distinct().Count()==result.runs.Count,"Every attempt has a unique settlement ID");
            // Repetition discrepancies are measured findings, not silently rounded into a PASS.
            result.passed=result.groups.All(g=>g.repeatableWithinFiveCentimetres)&&result.errors.Count==0;
        }
        IEnumerator Driver()
        {
            Directory.CreateDirectory(Folder);yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;original=s.progress;
            oldScale=Time.timeScale;oldStep=Time.fixedDeltaTime;oldCapture=Time.captureFramerate;oldSessionEnabled=s.enabled;
            var save=Path.Combine(Path.GetFullPath(Folder),"runs",Guid.NewGuid().ToString("N"),"save.json");Directory.CreateDirectory(Path.GetDirectoryName(save));
            s.progress=new ClubProgress(save,true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
            Time.timeScale=1;Time.captureFramerate=0;Time.fixedDeltaTime=HeightCareerRules.Active.fixedStep;
            result.unityVersion=Application.unityVersion;result.fixedStep=Time.fixedDeltaTime;result.catalogHash=Hash(Resources.Load<TextAsset>("HeightParts").text);result.rulesHash=Hash(Resources.Load<TextAsset>("HeightCareerRules").text);
            var stack=new Stack<IEnumerator>();stack.Push(RunAll());
            while(stack.Count>0)
            {
                bool next=false;object current=null;try{next=stack.Peek().MoveNext();if(next)current=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}
                if(!next){stack.Pop();continue;}if(current is IEnumerator nested){stack.Push(nested);continue;}yield return current;
            }
            yield return LeaveIsolation();Restore();if(result.failure!=null)result.passed=false;
            File.WriteAllText(Path.Combine(Folder,"results.json"),JsonUtility.ToJson(result,true));
            Debug.Log("RANKING PROBE DONE passed="+result.passed+" runs="+result.runs.Count+" failure="+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore()
        {if(restored||!s)return;restored=true;s.enabled=oldSessionEnabled;if(activePhysics){activePhysics.Stop();activePhysics.enabled=true;}ResetBench();s.progress=original;Time.timeScale=oldScale;Time.fixedDeltaTime=oldStep;Time.captureFramerate=oldCapture;Application.logMessageReceived-=Log;}
        void OnDestroy(){Restore();Application.logMessageReceived-=Log;}
    }
}
#endif
