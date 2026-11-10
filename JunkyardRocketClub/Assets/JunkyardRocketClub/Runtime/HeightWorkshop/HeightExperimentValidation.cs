#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;

namespace JunkyardRocketClub
{
    public sealed class HeightExperimentValidation:MonoBehaviour
    {
        [Serializable] sealed class Report
        {public bool passed;public List<string> checks=new List<string>(),errors=new List<string>();public List<float> heights=new List<float>();public string failure;}
        readonly Report report=new Report();HeightWorkshop club;WorkshopSession s;ClubProgress original;VisualElement root;
        Mouse mouse;Touchscreen touch;readonly List<InputDevice> paused=new List<InputDevice>();bool restoreInput;int pointer;float oldTime;string folder;Action<int,int> resize;
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        public void Begin(Action<int,int> setSize){resize=setSize;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(message);}
        void Check(bool okay,string message){if(!okay){Capture("failure");throw new Exception(message);}report.checks.Add(message);}
        IEnumerator Settle(int frames=6){club.UI.Refresh();for(int i=0;i<frames;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Settle();
            var picked=root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Native pointer reaches "+name);
            var point=club.UI.ButtonScreenPoint(name);
            if(touch!=null)
            {
                pointer++;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=point,pressure=1});yield return null;yield return null;
                InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=point});yield return null;
            }
            else
            {
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});yield return null;yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;
            }
            yield return Settle();
        }
        Vector2 ScreenPoint(Vector2 panel)=>new Vector2(panel.x/root.resolvedStyle.width*Screen.width,Screen.height-panel.y/root.resolvedStyle.height*Screen.height);
        IEnumerator Scroll(ScrollView view)
        {
            var rect=view.contentViewport.worldBound;
            if(touch!=null)
            {
                pointer++;var from=ScreenPoint(new Vector2(rect.center.x,rect.yMax-20));var to=ScreenPoint(new Vector2(rect.center.x,rect.yMin+30));var last=from;
                InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=from,pressure=1});yield return null;yield return null;
                for(int i=1;i<=12;i++){var point=Vector2.Lerp(from,to,i/12f);InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Moved,position=point,delta=point-last,pressure=1});last=point;yield return null;yield return null;}
                InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=to});
            }
            else
            {
                var point=ScreenPoint(rect.center);InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,scroll=new Vector2(0,-120)});yield return null;yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});
            }
            yield return Settle();
        }
        IEnumerator Wait(Func<bool> condition,string message,float seconds=30)
        {float until=Time.realtimeSinceStartup+seconds;while(!condition()&&Time.realtimeSinceStartup<until)yield return null;Check(condition(),message);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;root=club.UI.Document.rootVisualElement;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/ExperimentLoopV17/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-experiment-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);
            s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.ClearAssembly();s.bestHeight=0;s.ReloadFlightReports();
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;restoreInput=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>("Experiment native touch");else mouse=InputSystem.AddDevice<Mouse>("Experiment native mouse");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=mouse&&device!=touch){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            RestoreInput();club.UI.CloseModal();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;Time.timeScale=oldTime;
            club.FlightCamera.ReturnToBench(true);s.ClearAssembly();s.progress=original;resize(1334,750);UnityEditor.EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);Application.logMessageReceived-=Log;
            report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));
            Debug.Log("EXPERIMENT LOOP "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void RestoreInput()
        {
            if(!restoreInput)return;restoreInput=false;if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);
            foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        FlightReport Sample()
        {
            var r=new FlightReport{flightId="sample",missionId="height-club",physicsVersion=FlightReport.CurrentPhysicsVersion,peak=30,launchMass=.2f,maximumAscentTilt=10,buildCost=30,completed=true,landed=true,duration=2,design=new SavedDesign{saved=true},
                launchSpec=new RocketSpec{fill=.3f,pressure=42,units=new[]{new PropulsionUnitSpec{id="root"}}}};
            r.samples.Add(new FlightSample());r.samples.Add(new FlightSample{time=1,height=30});return r;
        }
        void RuleChecks()
        {
            var single=HeightCareerRules.Active.research.First(r=>r.id=="single");var sample=Sample();
            Check(single.Meets(sample),"Single-bottle rule accepts a measured one-bottle flight");
            sample.launchSpec.units=new[]{new PropulsionUnitSpec{id="root"},new PropulsionUnitSpec{id="second"}};
            Check(!single.Meets(sample),"Adding a second bottle cannot earn a single-bottle reward");
            sample.launchSpec.units=null;sample.design=null;Check(!single.Meets(sample),"Legacy unknown bottle count cannot earn the new reward");
            Check(HeightCareerRules.Active.research.First(r=>r.id=="budget").Meets(sample),"Orders without a bottle limit keep accepting older measured reports");
            var a=Sample();var b=Sample();a.design.nodes.Add(new BuildNode{instanceId="joint",definitionId="J04",socket="top"});a.design.nodes.Add(new BuildNode{instanceId="upper",definitionId="B02",parentId="joint",socket="upper"});
            b.design=a.design.Copy();b.design.fill=.4f;b.launchSpec.fill=.4f;b.design.nodes[1].delay=1.2f;
            var changes=b.ChangesFrom(a,s.shop.catalog);
            Check(changes.Contains("液量")&&changes.Contains("多瓶结构或自动时序"),"Water and stage-timing changes are both detected");
            Check(b.ComparisonCaution(a,s.shop.catalog).Contains("多项"),"Multiple edits never claim a single cause");
            b.design=a.design.Copy();b.design.fill=.4f;
            Check(b.ExperimentChangeText(a,s.shop.catalog).Contains("30% → 40%")&&b.ChangesFrom(a,s.shop.catalog).Count==1,"A controlled water edit includes concrete before/after values");
            b.launchSpec.fill=.3f;b.design=a.design.Copy();Check(b.ExperimentChangeText(a,s.shop.catalog).Contains("原样复测"),"Unchanged settings are identified as a repeat");
            b.physicsVersion--;Check(!b.ComparableExperiment(a)&&!b.ExperimentMeasurements(a).Contains("较上次"),"Different physics versions are not presented as controlled measurements");
            var wallet=new ClubProgress(Path.Combine(Path.GetTempPath(),"height-goal-rule-"+Guid.NewGuid().ToString("N")+".json"),true);sample=Sample();
            int earned=wallet.SettleEconomy(sample,s.shop.catalog),coins=wallet.data.coins;
            Check(earned>=single.coins&&wallet.data.heightResearch.Contains("single"),"New research settles through the same rule used by its card");
            Check(wallet.SettleEconomy(sample,s.shop.catalog)==0&&wallet.data.coins==coins,"Completed orders cannot pay twice");
        }
        IEnumerator Fly(float fill)
        {
            yield return Tap("primary");Check(club.CanAddPower,"Enter preparation");club.SetFill(fill);club.SetPressure(48);yield return Settle();Capture("prepare-"+fill.ToString("F1"));
            yield return Tap("primary");yield return Wait(()=>!s.IsTransferring,"Transfer completes",8);yield return Tap("primary");
            yield return Wait(()=>s.phase==SessionPhase.Flying,"Real flight starts",8);
            Check(!HeightWorkshopUI.Visible(root.Q("goal-note"))&&(root.Q("goal-mobile")==null||!HeightWorkshopUI.Visible(root.Q("goal-mobile"))),"Experiment goal stays out of the flight view");
            yield return Wait(()=>s.phase==SessionPhase.Result,"Actual physics reaches landing");yield return Wait(()=>club.FlightCamera.ResultsReady,"Landing and camera return finish",8);
            Check(s.LastReport.HasFlight&&s.LastReport.landed,"Flight records measured samples and a landing");report.heights.Add(s.LastReport.peak);yield return Settle();
        }
        void FooterFits()
        {
            var nextColor=club.UI.Document.rootVisualElement.Q<Label>("result-next").resolvedStyle.color;Check(nextColor.r<.5f&&nextColor.g<.5f&&nextColor.b<.5f,"Optional next-step text keeps dark ink on the light report surface");
            var bounds=root.worldBound;
            foreach(var name in new[]{"result-modify","retry-same"})
            {
                var e=root.Q(name);Check(e.worldBound.xMin>=bounds.xMin-1&&e.worldBound.xMax<=bounds.xMax+1&&e.worldBound.yMin>=bounds.yMin-1&&e.worldBound.yMax<=bounds.yMax+1,"Result action remains inside viewport: "+name);
            }
            Check(root.Q("result-reading").worldBound.yMax<=root.Q("result-modify").worldBound.yMin+1,"Scrollable evidence never overlaps the result actions");
        }
        IEnumerator Run()
        {
            RuleChecks();Check(HeightExperimentGoals.Current(s.progress).height==10,"Fresh players get the first simple height milestone");
            Check(club.Install(D("B02"),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3),"Prepare a single-bottle rocket with symmetric fins");
            club.UI.CancelSelection();yield return Settle();Capture("workbench");
            string target=club.UI.Touch?"goal-mobile":"goal-note";yield return Tap(target);
            Check(club.UI.ModalOpen,"Goal card opens the experiment chooser");Capture("goals");yield return Scroll(root.Q<ScrollView>("modal-body"));Check(club.UI.ModalOpen&&root.Q<ScrollView>("modal-body").scrollOffset.y>0,"Native scrolling moves goal cards without selecting one");float fill=s.fill;
            yield return Tap("goal-pick-single");
            Check(!club.UI.ModalOpen&&s.progress.data.heightFocusGoal=="single"&&s.fill==fill,"Choosing a target preserves the rocket and closes the chooser");
            Check(new ClubProgress(s.progress.SavePath,true).data.heightFocusGoal=="single","Selected goal persists");Capture("single-goal");
            Time.timeScale=2;yield return Fly(.3f);
            Check(s.LastReport.focusGoalId=="single"&&s.LastReport.targetHeight==25,"Launch report freezes the selected goal");
            Check(s.LastReport.peak>=25&&s.progress.data.heightResearch.Contains("single"),"An actual single-bottle build can complete and earn the challenge");yield return Tap("result-details");
            Check(s.LastReport.ExperimentMoments().Any(m=>m.measurement.kind=="APOGEE"),"Real flight records an apogee marker");
            Check(root.Q<Label>("experiment-changes").text.Contains("基准"),"First result explains the baseline");FooterFits();Capture("baseline-result");
            yield return Tap("result-modify");yield return Settle();yield return Fly(.4f);yield return Tap("result-details");
            Check(s.PreviousReport!=null&&s.LastReport.ChangesFrom(s.PreviousReport,s.shop.catalog).Count==1,"Second live launch changes water only");
            Check(root.Q<Label>("experiment-changes").text.Contains("30% → 40%"),"Result shows actual water edit");
            Check(root.Q<Label>("experiment-measurements").text.Contains("较上次"),"Result shows measured height, mass and powered-time differences");
            Check(root.Q<Label>("experiment-moments").text.Contains("最高点"),"Result links numbered curve markers to timed events");
            Check(root.Q<Label>("result-goal").text==HeightExperimentGoals.ForReport(s.LastReport).Result(s.LastReport),"Result judges the goal captured before launch");FooterFits();Capture("comparison-result");
            var reading=root.Q<ScrollView>("result-reading");yield return Scroll(reading);Capture("evidence-scrolled");
            Check(reading.verticalScroller.highValue<=.5f||reading.scrollOffset.y>0,"Evidence fits naturally or scrolls without moving the footer");
            foreach(float scale in new[]{1.25f,1.5f}){s.progress.data.uiScale=scale;yield return Settle();FooterFits();Capture("result-scale-"+scale.ToString("F2"));}
            s.progress.data.uiScale=1;yield return Tap("result-modify");yield return Settle();
            if(club.UI.Touch)
            {
                resize(2556,1179);yield return Settle(12);club.UI.EditorSafeArea=new Rect(120,48,Screen.width-240,Screen.height-48);yield return Settle();
                yield return Tap("goal-mobile");Capture("wide-safe-goals");yield return Tap("modal-close");Capture("wide-safe-workbench");
                Check(root.Q("goal-mobile").worldBound.yMin>=root.Q("height-hud").worldBound.yMin,"Mobile target respects the safe area");
                resize(1334,750);club.UI.EditorSafeArea=null;yield return Settle(12);
            }
            yield return Tap(target);yield return Tap("goal-pick-height");Check(s.progress.data.heightFocusGoal=="height","Player can choose pure height progression");Capture("next-height-goal");
        }
    }
}
#endif
