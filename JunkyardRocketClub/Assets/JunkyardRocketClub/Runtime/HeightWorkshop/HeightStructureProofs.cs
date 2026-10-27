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
    public sealed partial class HeightStructureValidation
    {
        [Serializable] public sealed class MilestoneProof {public float target,actualPeak;public string bottle,nozzle,fin,nose,tape;public int coinsAfter;}
        [Serializable] sealed class Sweep {public bool passed;public List<HeightBalanceSweep.Recipe> candidates;}
        Mouse mouse;Touchscreen touchscreen;InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode input;
        void SetupNativeInput()
        {
            background=InputSystem.settings.backgroundBehavior;input=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(outcome.mobile)touchscreen=InputSystem.AddDevice<Touchscreen>("Structure touch validation");else mouse=InputSystem.AddDevice<Mouse>("Structure pointer validation");
            club.UI.Document.rootVisualElement.RegisterCallback<PointerDownEvent>(e=>outcome.inputTrace.Add("Root down "+e.target+" at "+e.position),TrickleDown.TrickleDown);
            club.UI.Document.rootVisualElement.RegisterCallback<PointerUpEvent>(e=>outcome.inputTrace.Add("Root up "+e.target+" at "+e.position),TrickleDown.TrickleDown);
        }
        void CleanupNativeInput()
        {if(mouse!=null)InputSystem.RemoveDevice(mouse);if(touchscreen!=null)InputSystem.RemoveDevice(touchscreen);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=input;}
        IEnumerator TapUI(string name)
        {
            club.UI.Refresh();var button=club.UI.Document.rootVisualElement.Q<Button>(name);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"UI action is available: "+name);
            button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);yield return null;yield return new WaitForEndOfFrame();var p=club.UI.ButtonScreenPoint(name);
            outcome.inputTrace.Add(name+" screen="+Screen.width+"x"+Screen.height+" at="+p+" bounds="+button.worldBound+" picked="+button.panel.Pick(button.worldBound.center));
            button.RegisterCallback<PointerDownEvent>(e=>outcome.inputTrace.Add(name+" down "+e.pointerType+" "+e.position));
            button.RegisterCallback<PointerUpEvent>(e=>outcome.inputTrace.Add(name+" up "+e.pointerType+" "+e.position));
            outcome.inputTrace.Add("ScreenToPanel "+RuntimePanelUtils.ScreenToPanel(button.panel,new Vector2(p.x,Screen.height-p.y)));yield return TapAt(p);
            if(mouse!=null)outcome.inputTrace.Add("currentMouse="+(Mouse.current==mouse)+" raw="+mouse.position.ReadValue());
        }
        IEnumerator TapAt(Vector2 p)
        {
            if(outcome.mobile)
            {
                InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=1,phase=Phase.Began,position=p,pressure=1});yield return null;yield return null;
                outcome.inputTrace.Add("Touch raw "+touchscreen.primaryTouch.position.ReadValue()+" pressed "+touchscreen.primaryTouch.press.isPressed+" current "+(Touchscreen.current==touchscreen));InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=1,phase=Phase.Ended,position=p});yield return null;yield return null;
            }
            else
            {
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});yield return null;yield return null;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;yield return null;
            }
        }
        IEnumerator NativeUI()
        {
            Core();yield return TapUI("category-Connector");yield return TapUI("part-J03");Check(club.UI.Selected==D("J03")&&club.UI.ContextOpen,"Native material tile opens the actual placement context");yield return TapUI("install");if(club.Build.Nodes.Count!=1)Capture("first-click-failure");
            Check(club.Build.Nodes.Count==1,"Native pointer installs a real parallel frame");string rack=Last.instanceId;
            club.UI.Select(D("B01"));Check(club.UI.SetAttachmentTarget(rack+"/left"),"UI lists a compatible free frame socket");yield return TapUI("install");string side=Last.instanceId;
            Check(club.Build.BodyCount==2&&!club.AssemblyReady,"UI installs side bottle and blocks launch until its nozzle exists");
            club.UI.Select(D("P01"));Check(club.UI.SetAttachmentTarget(side+"/bottom"),"UI exposes the side-bottle outlet");yield return TapUI("install");Check(club.AssemblyReady,"Native pointer completes the connected side propulsion assembly");
            var sidePart=s.parts.First(p=>club.Build.PartId(p)==side);club.UI.SelectInstance(sidePart);yield return TapUI("replace-part");yield return TapUI("part-B02");Check(club.UI.SetAttachmentTarget("replace:"+side),"Replacing a child body retains its branch identity");yield return TapUI("install");Check(club.Build.BodyCount==2&&club.Build.Nodes.First(n=>n.instanceId==side).definitionId=="B02"&&club.AssemblyReady,"Native replacement preserves child nozzle and topology");yield return TapUI("undo");Check(club.Build.Nodes.First(n=>n.instanceId==side).definitionId=="B01","Undo restores replaced child material and descendants");
            yield return TapUI("collection-open");Check(club.UI.CollectionOpen,"Native pointer opens the blueprint library");
            yield return TapUI("library-new");var root=club.UI.Document.rootVisualElement;root.Q<TextField>("library-name").value=outcome.mobile?"触屏造法":"鼠标造法";int count=club.Library.Designs.Count;
            yield return TapUI("library-save");Check(club.Library.Designs.Count==count+1,"Library UI saves a named independent blueprint");
            var stored=club.Library.Designs.Last();yield return TapUI("library-favorite");Check(stored.favorite,"Library favorite is activated through native input");
            yield return TapUI("library-share");yield return TapUI("library-export");Check(root.Q<TextField>("blueprint-code").value.StartsWith("JRC1:"),"Library UI generates a versioned blueprint code");
            yield return TapUI("library-import");Check(club.Library.Designs.Count==count+2,"Library UI imports valid code through the same checked command");
            yield return new WaitForEndOfFrame();Capture("library-native");yield return TapUI("modal-close");
            yield return new WaitForEndOfFrame();Capture("gallery");yield return TapUI("library-more");yield return TapUI("library-delete");yield return TapUI("modal-confirm");Check(club.Library.Designs.Count==count+1,"Native delete preserves the current construction");yield return TapUI("library-undo-delete");Check(club.Library.Designs.Count==count+2,"Native archive action restores the deleted blueprint");
            yield return TapUI("library-compare");Check(root.Q<DropdownField>("compare-first")!=null&&root.Query<Image>().ToList().Count(i=>i.image!=null)>=2,"Comparison displays actual constructed thumbnails");yield return TapUI("modal-close");var preserved=JsonUtility.ToJson(s.CaptureDesign());while(club.Library.Designs.Count<HeightBlueprintLibrary.MaxDesigns)Check(club.Library.SaveAs("容量检查 "+club.Library.Designs.Count)!=null,"Fill isolated library fixture");preserved=JsonUtility.ToJson(s.CaptureDesign());yield return TapUI("library-new");Check(club.UI.ModalOpen&&club.Library.Designs.Count==16&&JsonUtility.ToJson(s.CaptureDesign())==preserved,"Full-library prompt preserves the current design");yield return TapUI("modal-confirm");Check(club.UI.CollectionOpen&&!club.UI.ModalOpen,"Full-library action opens the existing gallery for cleanup");yield return TapUI("library-close");Check(!club.UI.CollectionOpen,"Library closes without altering camera or construction");
            var beforePreview=JsonUtility.ToJson(s.CaptureDesign());int beforeParts=s.parts.Count;club.UI.Select(D("F01"));Check(club.UI.SetAttachmentTarget("root"),"Choose the main fin ring among multiple compatible bodies");yield return new WaitForEndOfFrame();Check(s.parts.Count==beforeParts&&JsonUtility.ToJson(s.CaptureDesign())==beforePreview,"Placement ghost leaves registered parts and launch configuration untouched");yield return TapUI("install");yield return TapUI("undo");Check(s.parts.Where(p=>p.attached&&!club.Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin).All(p=>p.definition.id=="F03"),"Native undo restores prior fins while retaining the graph");
            yield return TapUI("redo");Check(s.parts.Where(p=>p.attached&&!club.Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin).All(p=>p.definition.id=="F01")&&club.Build.BodyCount==2,"Native redo restores the group with connected modules intact");
            club.Tutorial.Restart();yield return null;Check(s.progress.data.tutorialStep==1&&!s.progress.data.tutorialSkipped,"Tutorial resumes at the next unfinished physical action");
            yield return TapUI("tutorial-skip");Check(s.progress.data.tutorialSkipped,"Native input can skip and persist the tutorial");
            yield return PaletteDrag();yield return ResponsiveSettings();
            Core();string target="root";for(int i=0;i<4;i++){Add("J01",target);Add("B02",Last.instanceId+"/upper");target=Last.instanceId+"/top";}
            yield return null;yield return new WaitForEndOfFrame();Check(club.Build.BodyCount==5&&club.AssemblyReady,"Five-bottle graph remains valid within the configured depth limit");
            var view=s.rig.view;var bounds=club.Build.LocalBounds();bool visible=true;
            for(int i=0;i<8;i++){var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var point=view.WorldToViewportPoint(s.bottle.transform.TransformPoint(corner));visible&=point.z>0&&club.UI.BenchArea.Contains(new Vector2(point.x,point.y));}
            Check(visible,"Whole maximum-height construction fits between panels in the editor view");Capture("assembly-five-bottles");
            club.Advance();club.FillSoda();club.UI.Refresh();yield return null;
            var slider=club.UI.Document.rootVisualElement.Q<Slider>("pressure-slider");slider.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(slider);yield return null;yield return new WaitForEndOfFrame();
            var track=slider.Q(className:"unity-base-slider__tracker").worldBound;float scale=Screen.width/club.UI.Document.rootVisualElement.resolvedStyle.width;
            yield return TapAt(new Vector2(Mathf.Lerp(track.xMin,track.xMax,.75f)*scale,Screen.height-track.center.y*scale));
            Check(club.PreparedPressure>=12&&Mathf.Abs(s.progress.data.preparedPressure-club.PreparedPressure)<.001f,"Native pointer sets pressure on the slider and persists on release");
            yield return TapUI("collection-open");yield return null;Check(club.UI.CollectionOpen,"Blueprint library remains open during power preparation");yield return TapUI("library-close");club.Back();

        }
        IEnumerator PaletteDrag()
        {
            if(outcome.mobile)yield break;Core();club.UI.ChooseCategory(PartKind.Fin);yield return null;yield return new WaitForEndOfFrame();
            var root=club.UI.Document.rootVisualElement;var p=club.UI.ButtonScreenPoint("part-F01");InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=p+Vector2.right*28,buttons=1});yield return null;yield return new WaitForEndOfFrame();
            Check(club.UI.ContextOpen&&club.UI.Selected==D("F01"),"Native palette drag opens placement preview");p=club.UI.ButtonScreenPoint("socket-0");InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});yield return null;yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=p});yield return null;yield return null;
            Check(club.UI.ContextOpen&&s.parts.Count(part=>part.attached&&!club.Build.OwnsPart(part)&&part.definition.id=="F01")==3,"Native mouse drag installs one fin group and keeps its edit/remove context open");
        }
        IEnumerator ResponsiveSettings()
        {
            var root=club.UI.Document.rootVisualElement;
            foreach(float scale in new[]{1.25f,1.5f})
            {
                s.progress.data.uiScale=scale;club.UI.Refresh();yield return null;yield return new WaitForEndOfFrame();
                yield return TapUI("settings-open");Check(club.UI.ModalOpen,"Enlarged layout opens settings at "+scale);
                var toggle=root.Q<Toggle>("settings-left-hand");toggle.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(toggle);yield return null;yield return new WaitForEndOfFrame();
                yield return TapAt(club.UI.ElementScreenPoint(toggle));Check(s.progress.data.uiLeftHanded,"Native settings toggle persists left-handed preference");
                yield return TapUI("modal-close");Check(!club.UI.ModalOpen,"Enlarged modal closes through native input");
                yield return TapUI("settings-open");toggle=root.Q<Toggle>("settings-left-hand");toggle.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(toggle);yield return null;yield return new WaitForEndOfFrame();yield return TapAt(club.UI.ElementScreenPoint(toggle));yield return TapUI("modal-close");
                var primary=root.Q<Button>("primary");Check(primary.worldBound.xMin>=0&&primary.worldBound.xMax<=root.resolvedStyle.width&&primary.worldBound.yMax<=root.resolvedStyle.height,"Primary action fits enlarged editor viewport at "+scale);
                Capture("scale-"+scale.ToString("F2"));
            }
            s.progress.data.uiScale=1;club.UI.Refresh();yield return null;
        }
        [Serializable] public sealed class CompetitionProof
        {public string family,pool;public float winnerPeak,runnerPeak,mass,maxMass,maxPressure;public int cost,budget;}
        IEnumerator ProveCompetition()
        {
            var comparison=JsonUtility.FromJson<HeightCompetitionValidation.Outcome>(File.ReadAllText("Builds/Validation/HeightBalance/competition.json"));
            Check(comparison.physicsVersion==FlightReport.CurrentPhysicsVersion&&comparison.liquid=="water"&&string.IsNullOrEmpty(comparison.error)&&comparison.scanned>5000&&comparison.distinctWinners.Count>=5,"At least five structural families have a winning candidate under common material, budget, mass and pressure constraints");
            foreach(var benchmark in comparison.distinctWinners)
            {
                float[] peaks=new float[2];var choices=new[]{benchmark.winner,benchmark.runnerUp};
                for(int i=0;i<2;i++)
                {
                    var candidate=choices[i];Check(candidate.materials.All(id=>benchmark.allowedMaterials.Contains(id)),"Both competitors use the same allowed material pool");
                    Check(s.RestoreDesign(candidate.design),"Competition blueprint restores into the actual workshop");yield return Fly("competition-"+candidate.family+"-"+i,candidate.design.preparedPressure,candidate.design.fill);
                    var report=s.LastReport;peaks[i]=report.peak;Check(report.launchMass<=benchmark.maxMass+.0001f&&report.buildCost<=benchmark.budget&&candidate.design.preparedPressure<=benchmark.maxPressure,"Actual launch satisfies the shared mass, cost and pressure limits");
                }
                outcome.benchmarks.Add(new CompetitionProof{family=benchmark.winner.family,pool=benchmark.pool,winnerPeak=peaks[0],runnerPeak=peaks[1],mass=benchmark.winner.mass,maxMass=benchmark.maxMass,maxPressure=benchmark.maxPressure,cost=benchmark.winner.cost,budget=benchmark.budget});
                Check(peaks[0]>peaks[1],"Actual rigidbody confirms the benchmark win for "+benchmark.winner.family);
            }
        }
        string RecipeKey(HeightBalanceSweep.Recipe r)=>r.bottle+"/"+r.nozzle+"/"+r.fin+"/"+r.nose+"/"+r.tape+"/"+r.fill+"/"+r.pressure;
        IEnumerator ProveMilestones()
        {
            var sweep=JsonUtility.FromJson<Sweep>(File.ReadAllText("Builds/Validation/HeightBalance/sweep.json"));
            Check(sweep.passed&&sweep.candidates.Count==HeightCareerRules.Active.milestones.Length*2,"Every configured milestone has two eligible scanned candidates");
            var wallets=new ClubProgress[2];for(int i=0;i<2;i++)
            {
                string p=Path.Combine(Path.GetDirectoryName(s.progress.SavePath),"height-proof-wallet-"+i+".json");
                wallets[i]=new ClubProgress(p,true);
            }
            var cache=new Dictionary<string,FlightReport>();
            for(int i=0;i<sweep.candidates.Count;i++)
            {
                var recipe=sweep.candidates[i];string key=RecipeKey(recipe);
                if(!cache.TryGetValue(key,out var report))
                {
                    Core(recipe.bottle,recipe.nozzle,recipe.fin,recipe.fins);club.Install(D(recipe.nose),1);if(!string.IsNullOrEmpty(recipe.tape))club.Install(D(recipe.tape),1);
                    yield return Fly("milestone-"+recipe.target+"-"+recipe.bottle,recipe.pressure,recipe.fill);report=s.LastReport;cache[key]=report;
                }
                Check(report.peak>=recipe.target,"Real rigidbody design "+recipe.bottle+" reaches "+recipe.target+" m milestone");
                var wallet=wallets[i%2];
                foreach(string id in new[]{recipe.bottle,recipe.nozzle,recipe.fin,recipe.nose,recipe.tape}.Where(x=>!string.IsNullOrEmpty(x)).Distinct())
                    Check(wallet.Buy(D(id)),"Sequential career can afford and unlock "+id+" before "+recipe.target+" m");
                string runId=Guid.NewGuid().ToString("N");wallet.SettleHeight(runId,report.peak,true);
                var research=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(report));research.flightId=runId;wallet.RewardHeightResearch(research);
                outcome.proofs.Add(new MilestoneProof{target=recipe.target,actualPeak=report.peak,bottle=recipe.bottle,nozzle=recipe.nozzle,fin=recipe.fin,nose=recipe.nose,tape=recipe.tape,coinsAfter=wallet.data.coins});
            }
            Check(wallets.All(w=>w.data.goals==HeightCareerRules.Active.milestones.Length&&w.data.coins>=0),"Both sequential careers reach the final milestone without negative balance or locked-material dead ends");
        }
    }
}
#endif
