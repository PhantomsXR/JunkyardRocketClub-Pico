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
    public sealed class HeightGrowthValidation:MonoBehaviour
    {
        [Serializable] sealed class Result {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>(),input=new List<string>();public List<float> heights=new List<float>();public List<CareerStep> career=new List<CareerStep>();}
        [Serializable] sealed class CareerStep {public float target,actual;public int coins;public string bottle,nozzle,fin,nose,tape;}
        [Serializable] sealed class CareerSweep {public bool passed;public int physicsVersion,progressionVersion;public HeightBalanceSweep.Recipe[] candidates;}
        readonly Result result=new Result();WorkshopSession s;HeightWorkshop club;ClubProgress original;VisualElement root;string folder;Mouse mouse;Touchscreen touch;int pointer;float oldTime;bool restored;
        readonly List<InputDevice> paused=new List<InputDevice>();InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(text);}
        void Check(bool okay,string message){if(!okay){Capture("failure");throw new Exception(message);}result.checks.Add(message);}
        IEnumerator Frames(int n=5){club.UI.Refresh();for(int i=0;i<n;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Capture(string name){if(folder==null)return;var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
        Vector2 Point(Vector2 p)=>new Vector2(p.x/root.resolvedStyle.width*Screen.width,Screen.height-p.y/root.resolvedStyle.height*Screen.height);
        IEnumerator Gesture(Vector2 from,Vector2 to)
        {
            UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            if(mouse!=null)mouse.MakeCurrent();if(touch!=null)touch.MakeCurrent();for(int init=0;init<4;init++)yield return null;
            float focusUntil=Time.realtimeSinceStartup+20;while(UnityEditor.EditorWindow.focusedWindow?.GetType().Name!="GameView"&&Time.realtimeSinceStartup<focusUntil){UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();yield return null;}
            Check(UnityEditor.EditorWindow.focusedWindow?.GetType().Name=="GameView","Native input is sent to a focused Game view");
            var first=Point(from);pointer++;if(mouse!=null){InputSystem.QueueStateEvent(mouse,new MouseState{position=first});yield return null;}
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=first,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=first,buttons=1});yield return null;yield return null;result.input.Add("DEVICE pressed="+(mouse!=null?mouse.leftButton.isPressed:touch.primaryTouch.press.isPressed)+" focus="+UnityEditor.EditorWindow.focusedWindow?.GetType().Name);var last=first;
            for(int i=1;i<=8;i++){var next=Point(Vector2.Lerp(from,to,i/8f));if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Moved,position=next,delta=next-last,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=next,buttons=1});last=next;yield return null;}
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=last});else InputSystem.QueueStateEvent(mouse,new MouseState{position=last});yield return Frames();
        }
        IEnumerator Tap(string name)
        {
            var button=root.Q<Button>(name);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Available native action "+name);button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);yield return Frames();var picked=root.panel.Pick(button.worldBound.center);Check(picked==button||button.Contains(picked),"Pointer reaches "+name);result.input.Add("TAP "+name+" panel="+button.worldBound.center+" screen="+Point(button.worldBound.center));yield return Gesture(button.worldBound.center,button.worldBound.center);
        }
        IEnumerator Wait(Func<bool> done,string name,float seconds=35){float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)yield return null;Check(done(),name);}
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        void Core(string bottle="B02")
        {s.ClearAssembly();s.gasId="air";s.phase=SessionPhase.Build;s.fill=.3f;s.pressure=0;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");Check(club.Install(D(bottle),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3),"Prepare a real symmetrical rocket");club.UI.CancelSelection();}
        IEnumerator Launch(float pressure,float fill=.3f)
        {club.Advance();club.SetFill(fill);club.SetPressure(pressure);club.Advance();yield return Wait(()=>!s.IsTransferring,"Rocket reaches pad",8);club.Advance();yield return Wait(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Liftoff or real pressure failure",8);}
        IEnumerator Finish()
        {yield return Wait(()=>s.phase==SessionPhase.Result,"Real physics finishes");yield return Wait(()=>club.FlightCamera.ResultsReady&&club.Highlights.Ready,"Camera returns and captured tail seals",8);yield return new WaitForSecondsRealtime(.4f);yield return Frames();}
        ClubProgress Wallet(string name)=>new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-growth-"+Guid.NewGuid().ToString("N"),"height-"+name+".json"),true);
        void Rules()
        {
            var rules=HeightCareerRules.Active;
            Check(rules.stages.Length==5&&rules.branches.Length==4&&rules.research.Length==14,"Five club stages and fourteen objectives across four research routes");
            Check(rules.stages.Select(x=>x.id).Distinct().Count()==5&&rules.stages.First().height==0&&rules.stages.Select(x=>x.height).SequenceEqual(rules.stages.Select(x=>x.height).OrderBy(x=>x)),"Stage identifiers and ordered thresholds are valid");
            Check(rules.research.Select(x=>x.id).Distinct().Count()==rules.research.Length&&rules.research.All(r=>rules.branches.Any(b=>b.id==r.branch)),"Every unique research objective belongs to a visible route");
            Check(rules.research.All(r=>string.IsNullOrEmpty(r.rewardPart)||s.shop.catalog.Any(d=>d.id==r.rewardPart))&&rules.research.All(r=>r.requiredPart==null||r.requiredPart!=r.rewardPart),"Research rewards reference real designs and never require their own locked reward");
            Check(rules.partUnlocks.Select(x=>x.id).Distinct().Count()==rules.partUnlocks.Length&&rules.partUnlocks.All(x=>x.goals>=0&&x.goals<rules.milestones.Length&&s.shop.catalog.Any(d=>d.id==x.id)),"New purchase gates reference reachable milestone indices and existing parts");
            var fresh=Wallet("fresh");Check(fresh.data.coins==35&&fresh.data.legacyHeightAccess==-1&&fresh.ClubStage.id=="start","A new player starts at the first stage without legacy entitlements");
            fresh.SettleHeight("first",50,true);Check(fresh.HasPartAccess(D("J01"))&&fresh.HasPartAccess(D("P04"))&&fresh.HasPartAccess(D("B06")),"Material purchase eligibility is independent of height milestones");
            Check(!fresh.Buy(D("B06")),"A material purchase still requires sufficient coins");
            var old=Wallet("legacy");var save=new ClubSave{heightRulesVersion=2,best=50,coins=123,heightCatalogMigrated=true};save.owned.Add("B06");save.heightResearch.Add("light");old.Save();File.WriteAllText(old.SavePath,JsonUtility.ToJson(save));old=new ClubProgress(old.SavePath,true);
            Check(old.data.coins==123&&old.Owns(D("B06"))&&old.Owns(D("U04")),"Migration preserves coins and purchases and grants earned research designs without retroactive coins");
            Check(old.HasPartAccess(D("P04"))&&old.HasPartAccess(D("B08")),"An old career retains already-earned purchase eligibility");old.Save();var again=new ClubProgress(old.SavePath,true);
            Check(again.data.coins==123&&again.data.owned.Count(id=>id=="U04")==1&&again.data.legacyHeightAccess==3,"Migration is idempotent after save and reload");
            Check(!again.EquipBadge("structure")&&!again.EquipBadge("unknown"),"Unearned or unknown titles cannot be equipped");
        }
        void ComparisonChecks(FlightReport real)
        {
            FlightReport Copy()=>JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(real));
            var before=Copy();before.flightId="before";var after=Copy();after.flightId="after";after.CaptureClubComparison(before,s.shop.catalog);
            Check(after.comparisonType=="repeat","Identical complete flights qualify for a repeat experiment");
            after.launchSpec.fill+=.1f;after.design.fill+=.1f;after.CaptureClubComparison(before,s.shop.catalog);Check(after.comparisonType=="液量","Only a water-volume change qualifies as a controlled liquid experiment");
            after.launchSpec.gasId="helium";after.design.gasId="helium";after.CaptureClubComparison(before,s.shop.catalog);Check(after.comparisonType==null,"Changing liquid and gas together cannot claim a controlled experiment");
            after=Copy();before.physicsVersion--;after.CaptureClubComparison(before,s.shop.catalog);Check(after.comparisonType==null,"Cross-model records cannot earn comparison mastery");
            before=Copy();before.landed=false;after.CaptureClubComparison(before,s.shop.catalog);Check(after.comparisonType==null,"An incomplete landing cannot earn repeat mastery");
            var helium=HeightCareerRules.Active.research.First(r=>r.id=="gas-helium");after=Copy();after.launchSpec.gasId="helium";after.gasPoweredDuration=0;Check(!helium.Meets(after),"Selecting helium without measured gas propulsion earns no research");after.gasPoweredDuration=.2f;Check(helium.Meets(after),"A measured helium propulsion phase can earn its objective");
            var separation=HeightCareerRules.Active.research.First(r=>r.id=="separate");after=Copy();Check(!separation.Meets(after),"A single-bottle flight cannot claim a separation objective");
            after.launchSpec.units=new[]{new PropulsionUnitSpec{id="root"},new PropulsionUnitSpec{id="upper"}};after.peak=30;after.events.Add(new FlightEvent{kind="AUTO_SEPARATED"});Check(separation.Meets(after),"A clean two-bottle flight with a real separation event meets its objective");after.events.Add(new FlightEvent{kind="CONNECTION_FAILED"});Check(!separation.Meets(after),"An accidental structural failure cannot substitute for clean separation");
        }
        void FooterFits()
        {
            foreach(string id in new[]{"result-modify","retry-same"}){var action=root.Q<Button>(id);Check(action.worldBound.width>=140&&action.resolvedStyle.paddingLeft>=action.Q<HeightIcon>().layout.width+16,"Result action remains readable with growth feedback: "+id);}
            if(HeightWorkshopUI.Visible(root.Q("result-extra")))Check(root.Q("result-reading").worldBound.yMax<=root.Q("result-modify").worldBound.yMin+1,"Growth rewards remain inside the scroll area above fixed actions");else Check(!HeightWorkshopUI.Visible(root.Q("result-save")),"Optional archive actions remain behind result details");
        }
        IEnumerator Run()
        {
            Rules();Core();yield return Frames();yield return Tap(club.UI.Touch?"goal-mobile":"goal-note");
            Check(root.Q("club-hero")!=null&&root.Q("goal-pick-height")!=null,"Growth is discoverable through the existing goal entry");yield return new WaitForSecondsRealtime(.3f);yield return Frames();Check(root.Q("goal-pick-height").worldBound.yMax<=root.Q<ScrollView>("modal-body").contentViewport.worldBound.yMax+1,"The complete current goal and reward fit in the first research screen");Capture("fresh-research");
            yield return Tap("club-tab-0");Capture("fresh-journey");Check(root.Q("club-stage-hundred")!=null,"The complete journey and next rewards are visible before unlocking");
            yield return Tap("club-tab-1");yield return Tap("club-filter-stability");Check(root.Q("goal-pick-repeat")!=null&&root.Q("goal-pick-gas-helium")==null,"Native route filtering keeps only the chosen branch");yield return Tap("goal-pick-repeat");Check(s.progress.data.heightFocusGoal=="repeat"&&!club.UI.ModalOpen,"Pinning a research objective preserves the current rocket");
            yield return Launch(48);yield return Finish();result.heights.Add(s.LastReport.peak);Check(s.LastReport.peak>=25,"Starter parts can reach the first two milestones in actual scene physics");FooterFits();Capture("first-result");ComparisonChecks(s.LastReport);
            Check(s.progress.data.heightResearch.Contains("gas-baseline")&&s.progress.Owns(D("P03"))&&s.progress.Owns(D("B03")),"Actual flight grants permanent research designs through settlement");
            int coins=s.progress.data.coins;Check(s.progress.SettleEconomy(s.LastReport,s.shop.catalog)==0&&s.progress.data.coins==coins,"Viewing or settling the same report twice cannot duplicate rewards");
            yield return Tap("retry-same");yield return Wait(()=>club.CanAddPower,"Same-design retry reaches preparation",8);club.SetPressure(48);club.Advance();yield return Wait(()=>!s.IsTransferring,"Second transfer completes",8);club.Advance();yield return Finish();result.heights.Add(s.LastReport.peak);
            Check(s.LastReport.comparisonType=="repeat"&&s.LastReport.researchCompleted.Contains("repeat"),"A second real same-design flight completes repeat mastery");
            yield return Tap("retry-same");yield return Wait(()=>club.CanAddPower,"Third preparation",8);club.SetFill(.4f);club.SetPressure(48);club.Advance();yield return Wait(()=>!s.IsTransferring,"Third transfer completes",8);club.Advance();yield return Finish();result.heights.Add(s.LastReport.peak);
            Check(s.LastReport.comparisonType=="液量"&&s.LastReport.researchCompleted.Contains("water-control"),"Changing only liquid volume in a third actual flight completes controlled research");FooterFits();Capture("research-result");
            Check(s.progress.data.clubWorks.Any(w=>w.id=="record")&&s.progress.data.clubWorks.Any(w=>w.id=="steady")&&s.progress.data.clubWorks.Count<=3,"Representative record and stable designs are retained with bounded storage");
            var record=s.progress.data.clubWorks.First(w=>w.id=="record");string kept=record.flightId;var lesser=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(s.LastReport));lesser.flightId="lesser";lesser.peak=.6f;s.progress.SettleEconomy(lesser,s.shop.catalog);Check(s.progress.data.clubWorks.First(w=>w.id=="record").flightId==kept,"A weaker later flight cannot evict the record exhibit");
            // Return to assembly before opening the goal entry; fixture changes never become a real extra launch.
            yield return Tap("result-modify");yield return Wait(()=>club.CanAssemble,"Return to workshop",8);yield return Tap(club.UI.Touch?"goal-mobile":"goal-note");yield return Tap("club-tab-2");Capture("earned-achievements");
            var route=HeightCareerRules.Active.branches.First(b=>s.progress.HasBadge(b.id));yield return Tap("club-badge-"+route.id);Check(s.progress.data.clubBadge==route.id&&s.progress.ClubTitle==route.badge,"An earned title can be equipped through native input");Capture("equipped-title");root.Q<ScrollView>("modal-body").ScrollTo(root.Q("club-work-record"));yield return Frames();Capture("representative-works");yield return Tap("club-tab-0");Capture("earned-journey");
            var scroll=root.Q<ScrollView>("modal-body");yield return Frames();var box=scroll.contentViewport.worldBound;yield return Gesture(new Vector2(box.center.x,box.yMax-25),new Vector2(box.center.x,box.yMin+25));if(club.UI.Touch)Check(scroll.scrollOffset.y>5,"The phone journey scrolls through stages and later unlocks");
            yield return Tap("modal-close");s.progress.Save();var loaded=new ClubProgress(s.progress.SavePath,true);Check(loaded.data.clubBadge==route.id&&loaded.data.clubWorks.Count>=2&&loaded.data.heightResearch.Contains("water-control"),"Titles, representative works and research persist across a real save/reload");
            if(!club.UI.Touch)yield return ProveCareer();
        }
        IEnumerator ProveCareer()
        {
            var sweep=JsonUtility.FromJson<CareerSweep>(File.ReadAllText("Builds/Validation/HeightBalance/sweep.json"));
            Check(sweep.passed&&sweep.physicsVersion==FlightReport.CurrentPhysicsVersion&&sweep.progressionVersion==1,"Career proof uses the current model and newly scanned unlock gates");
            s.progress=Wallet("career");s.progress.data.tutorialSkipped=true;s.ReloadFlightReports();s.bestHeight=0;
            foreach(var milestone in HeightCareerRules.Active.milestones)
            {
                bool reached=false;
                foreach(var recipe in sweep.candidates.Where(r=>r.target==milestone.height))
                {
                    if(s.phase==SessionPhase.Result){club.Advance();yield return Wait(()=>club.CanAssemble,"Return before next career design",8);}
                    foreach(string id in new[]{recipe.bottle,recipe.nozzle,recipe.fin,recipe.nose,recipe.tape}.Where(x=>!string.IsNullOrEmpty(x)).Distinct())
                    {
                        int attempts=0;
                        while(!s.progress.CanBuy(D(id))&&s.bottle&&attempts++<60)
                        {
                            if(s.phase==SessionPhase.Result){club.Advance();yield return Wait(()=>club.CanAssemble,"Return to earn a design purchase",8);}
                            yield return Launch(48,.3f);yield return Finish();
                        }
                        if(s.phase==SessionPhase.Result){club.Advance();yield return Wait(()=>club.CanAssemble,"Return before purchasing a design",8);}
                        Check(s.progress.Buy(D(id)),"Earned trial income can fund "+id+" before "+milestone.height+" m");
                    }
                    s.ClearAssembly();s.gasId="air";s.phase=SessionPhase.Build;s.fill=recipe.fill;s.pressure=0;
                    Check(club.Install(D(recipe.bottle),1)&&club.Install(D(recipe.nozzle),1)&&club.Install(D(recipe.fin),3)&&club.Install(D(recipe.nose),1),"Install eligible career recipe for "+milestone.height+" m");
                    if(!string.IsNullOrEmpty(recipe.tape))Check(club.Install(D(recipe.tape),1),"Install purchased reinforcement");club.UI.CancelSelection();
                    yield return Launch(recipe.pressure,recipe.fill);yield return Finish();
                    result.career.Add(new CareerStep{target=milestone.height,actual=s.LastReport.peak,coins=s.progress.data.coins,bottle=recipe.bottle,nozzle=recipe.nozzle,fin=recipe.fin,nose=recipe.nose,tape=recipe.tape});
                    if(s.LastReport.peak>=milestone.height){reached=true;break;}
                }
                Check(reached,"An eligible purchased design reaches "+milestone.height+" m in actual rigidbody flight");
            }
            Check(s.progress.data.best>=130&&s.progress.data.coins>=0&&s.progress.ClubStage.id=="hundred","Fresh sequential career reaches the final milestone without debt, injected funds or unlock dead ends");Capture("final-career");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;root=club.UI.Document.rootVisualElement;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/GrowthV22/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);
            s.progress=Wallet("main");s.progress.data.tutorialSkipped=true;s.ReloadFlightReports();s.bestHeight=0;Time.timeScale=1;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>("Growth native touch");else mouse=InputSystem.AddDevice<Mouse>("Growth native mouse");foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            Restore();result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));Debug.Log("CLUB GROWTH "+(result.passed?"PASS":"FAIL")+" "+result.checks.Count+" / "+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore(){if(restored)return;restored=true;Application.logMessageReceived-=Log;club.UI.CloseModal();s.ClearAssembly();s.progress=original;Time.timeScale=oldTime;club.FlightCamera.ReturnToBench(true);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;}
        void OnDestroy(){if(s)Restore();else Application.logMessageReceived-=Log;}
    }
}
#endif
