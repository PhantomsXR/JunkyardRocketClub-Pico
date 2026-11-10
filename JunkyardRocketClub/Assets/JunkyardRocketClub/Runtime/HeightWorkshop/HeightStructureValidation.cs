#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class HeightStructureValidation:MonoBehaviour
    {
        [Serializable] public sealed class FlightRow {public string design;public float peak,mass,cost,tilt;public int failures,separations;}
        [Serializable] public sealed class ScanRow {public string design;public float peak,fill,pressure,mass;public int cost;}
        [Serializable] public sealed class Outcome
        {public bool passed,mobile;public string error;public List<string> checks=new List<string>(),errors=new List<string>(),inputTrace=new List<string>();public List<FlightRow> flights=new List<FlightRow>();public List<ScanRow> scans=new List<ScanRow>();public List<MilestoneProof> proofs=new List<MilestoneProof>();public List<CompetitionProof> benchmarks=new List<CompetitionProof>();}
        bool inputOnly;Outcome outcome=new Outcome();HeightWorkshop club;WorkshopSession s;ClubProgress original;string folder;float oldTime;
        public void Begin(bool onlyInput=false){inputOnly=onlyInput;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)outcome.errors.Add(text);}
        void Check(bool value,string text){if(!value)throw new Exception(text);outcome.checks.Add(text);}
        IEnumerator Driver()
        {
            yield return null;yield return null;club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;outcome.mobile=s.rig.touch;SetupNativeInput();for(int warm=0;warm<4;warm++)yield return null;yield return new WaitForSecondsRealtime(.2f);
            folder="Builds/Validation/HeightStructures/"+(inputOnly?"Input-":"")+(outcome.mobile?(Screen.width/(float)Screen.height>2?"MobileWide":"Mobile"):"PC");Directory.CreateDirectory(folder);
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){outcome.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            CleanupNativeInput();Time.timeScale=oldTime;s.progress=original;Application.logMessageReceived-=Log;outcome.passed=outcome.error==null&&outcome.errors.Count==0;
            File.WriteAllText(folder+"/validation.json",JsonUtility.ToJson(outcome,true));Debug.Log("HEIGHT STRUCTURES "+(inputOnly?"INPUT ":"")+(outcome.mobile?"MOBILE":"PC")+" "+(outcome.passed?"PASS":"FAIL")+" / "+outcome.checks.Count+" / "+outcome.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        BuildNode Last=>club.Build.Nodes.Last();
        void Core(string bottle="B02",string nozzle="P02",string fin="F03",int fins=3)
        {s.ClearAssembly();s.liquid=WorkshopAssets.Active.liquids.First(d=>d.id=="water");s.fill=.3f;s.pressure=0;s.nozzleMode=1;club.RestorePreparation(0);club.Install(D(bottle),1);club.Install(D(nozzle),1);if(fins>0)club.Install(D(fin),fins);}
        void Add(string id,string target="root")
        {if(!club.Build.Add(D(id),target))throw new Exception("Cannot attach "+id+" to "+target+" / "+s.Notice);}
        void Parallel(bool symmetric=true,string nozzle="P01")
        {Core();Add("J03");string rack=Last.instanceId;Add("B01",rack+"/left");string left=Last.instanceId;Add(nozzle,left+"/bottom");if(symmetric){Add("B01",rack+"/right");Add(nozzle,Last.instanceId+"/bottom");}}
        void Staged()
        {Core();Add("J04");string release=Last.instanceId;Add("B02",release+"/upper");Add("P02",Last.instanceId+"/bottom");club.Build.SetTiming(release,.4f,1.6f,true);}
        void Preset(string name)
        {
            switch(name)
            {
                case "light":Core("B01","P01","F01",3);break;
                case "capacity":Core("B06","P03","F04",4);break;
                case "serial":Core();Add("J01");Add("B03",Last.instanceId+"/upper");break;
                case "parallel":Parallel();break;
                case "staged":Staged();break;
                case "spring":Core("B01","P01","F01",3);Add("U01");break;
                case "balloon":Core();Add("U02");break;
                case "aero":Core("B07","P01","F05",2);club.Install(D("N02"),1);break;
                default:Core();break;
            }
        }
        void Capture(string name)
        {var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(folder+"/"+name+".png",texture.EncodeToPNG());Destroy(texture);}
        IEnumerator WaitTransfer()
        {float until=Time.realtimeSinceStartup+4;while(s.IsTransferring&&Time.realtimeSinceStartup<until)yield return null;yield return null;Check(!s.IsTransferring,"Structure transfers as one rocket");}
        IEnumerator Fly(string name,float pressure=48,float fill=.3f)
        {
            Check(club.AssemblyReady,"Preflight accepts "+name);club.Advance();club.FillSoda();club.SetFill(fill);club.RestorePreparation(pressure);club.Advance();yield return WaitTransfer();club.Advance();
            float until=Time.realtimeSinceStartup+28;bool captured=false,locked=true;
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)
            {
                yield return new WaitForEndOfFrame();if(s.phase!=SessionPhase.Flying)continue;
                locked&=!club.Build.Add(D("U01"),"root")&&!club.Build.Remove(club.Build.Nodes.FirstOrDefault()?.instanceId)&&!club.Build.SetTiming(club.Build.Nodes.FirstOrDefault()?.instanceId,0,1,true);
                if(!captured&&s.LiveHeight>5){Capture("flight-"+name);captured=true;}
            }
            Check(s.phase==SessionPhase.Result&&s.LastReport.HasFlight&&s.LastReport.landed,"Live "+name+" completes with sampled landing");
            Check(locked,"Graph and automatic event settings stay locked during "+name);
            outcome.flights.Add(new FlightRow{design=name,peak=s.lastHeight,mass=s.LastReport.launchMass,cost=s.LastReport.buildCost,tilt=s.LastReport.maximumAscentTilt,failures=s.LastReport.DetachedCount,separations=s.LastReport.SeparatedCount});
            if(name=="staged")
            {
                Check(s.LastReport.events.Any(e=>e.kind=="STAGE_STARTED")&&s.LastReport.events.Any(e=>e.kind=="AUTO_SEPARATED"),"Delayed stage and separation are recorded from the actual flight");
                Check(s.LastReport.events.Where(e=>e.kind=="AUTO_SEPARATED").All(e=>e.massAfter<e.massBefore),"Automatic separation removes actual carried mass");
                Check(s.parts.Any(p=>p.flightDetached&&club.Build.OwnsPart(p)),"Separated module is independent scene debris");
            }
            until=Time.realtimeSinceStartup+4;while(!club.FlightCamera.ResultsReady&&Time.realtimeSinceStartup<until)yield return null;
            s.Retry();yield return WaitTransfer();Check(club.Build.Nodes.Count==0||s.parts.Where(p=>club.Build.OwnsPart(p)).All(p=>!p.flightDetached),"Retry restores reusable structural modules for "+name);
        }
        IEnumerator Run()
        {
            Check(s.shop.catalog.Length==35&&s.shop.catalog.Select(d=>d.id).Distinct().Count()==35,"Catalogue has the original 32 materials plus three distinct functional parts");
            Check(s.shop.catalog.Count(d=>d.kind==PartKind.Bottle)==8&&s.shop.catalog.Count(d=>d.kind==PartKind.Connector)==4&&s.shop.catalog.Count(d=>d.kind==PartKind.Utility)==2,"Catalogue covers bottle shapes, all four connectors and both functional parts");
            string runFolder=Path.Combine(folder,"runs",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(runFolder);string path=Path.GetFullPath(Path.Combine(runFolder,"height-structures-save.json"));
            s.ClearAssembly();s.progress=new ClubProgress(path,true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.bestHeight=0;s.phase=SessionPhase.Build;
            var researchWallet=new ClubProgress(Path.GetFullPath(Path.Combine(runFolder,"research-conditions.json")),true);researchWallet.data.heightResearch.Clear();
            var researchReport=new FlightReport{flightId=Guid.NewGuid().ToString("N"),missionId="height-club",peak=30,buildCost=30,launchMass=.2f,maximumAscentTilt=0,completed=true,landed=true,duration=2,design=new SavedDesign{saved=true},physicsVersion=FlightReport.CurrentPhysicsVersion,samples=new List<FlightSample>{new FlightSample(),new FlightSample()},events=new List<FlightEvent>{new FlightEvent{kind="AUTO_SEPARATED"}}};
            researchWallet.SettleEconomy(researchReport,s.shop.catalog);Check(!researchWallet.data.heightResearch.Contains("stable"),"Intact-structure research rejects intentional separation too");
            researchReport.flightId=Guid.NewGuid().ToString("N");researchReport.events.Clear();researchWallet.SettleEconomy(researchReport,s.shop.catalog);Check(researchWallet.data.heightResearch.Contains("stable")&&researchWallet.SettleEconomy(researchReport,s.shop.catalog)==0,"Intact research accepts a complete flight and pays once");
            Core();var baseline=s.Evaluate();Add("J01");string joint=Last.instanceId;Add("B03",joint+"/upper");
            Check(club.Build.Preflight(out _)&&club.Build.BodyCount==2&&s.Evaluate().units.Count(u=>!u.feedsRoot)==1&&s.Evaluate().capacityLitres>baseline.capacityLitres,"Serial bottle shares the main outlet and increases actual reservoir capacity");
            var serial=club.Build.Capture();var wrong=BuildNode.CopyAll(serial);wrong[1].parentId="missing";Check(!HeightBuildGraph.Validate(wrong,D("B02"),s.shop.catalog,out _),"Disconnected graph cannot validate");
            wrong=BuildNode.CopyAll(serial);wrong[0].parentId=wrong[1].instanceId;Check(!HeightBuildGraph.Validate(wrong,D("B02"),s.shop.catalog,out _),"Cyclic graph cannot validate");
            wrong=BuildNode.CopyAll(serial);wrong[1].socket="left";Check(!HeightBuildGraph.Validate(wrong,D("B02"),s.shop.catalog,out _),"Incompatible sockets cannot validate");
            wrong=BuildNode.CopyAll(serial);var repeated=wrong[1].Copy();repeated.instanceId="duplicate-socket";wrong.Add(repeated);Check(!HeightBuildGraph.Validate(wrong,D("B02"),s.shop.catalog,out _),"A single connector interface cannot be occupied twice");
            wrong=BuildNode.CopyAll(serial);wrong[0].delay=float.NaN;Check(!HeightBuildGraph.Validate(wrong,D("B02"),s.shop.catalog,out _),"Invalid automatic timing cannot enter a blueprint");
            s.UndoDesign();Check(club.Build.BodyCount==1&&club.Build.Nodes.Count==1,"Undo restores the complete previous graph");s.RedoDesign();Check(club.Build.BodyCount==2,"Redo reconstructs the structural graph");
            var saved=club.Library.SaveAs("串联试验");Check(saved!=null&&saved.nodes.Count==2,"Named library captures graph and launch setup");
            Check(club.Library.Favorite(saved.libraryId),"Library favorite persists");var copy=club.Library.Duplicate(saved.libraryId);Check(copy!=null&&copy.libraryId!=saved.libraryId,"Library duplicate retains a separate original");
            string code=club.Library.Export(saved);Check(club.Library.Import(code,out _)&&club.Library.Designs.Count==3,"Versioned blueprint code round-trips into the library");
            var invalid=s.CaptureDesign();invalid.pieces.First(p=>D(p.id).kind==PartKind.Fin).position=Vector3.up*100;
            Check(!s.ValidateDesign(invalid),"Out-of-bounds accessory poses cannot enter a shared blueprint");
            invalid=s.CaptureDesign();invalid.pieces.First(p=>D(p.id).kind==PartKind.Fin).rotation=new Quaternion(0,0,0,0);
            Check(!s.ValidateDesign(invalid),"Degenerate accessory rotations cannot enter a shared blueprint");
            var before=s.CaptureDesign();Check(!club.Library.Import(code.Substring(0,code.Length-3)+"bad",out _)&&HeightBlueprintLibrary.Same(before,s.CaptureDesign()),"Corrupt blueprint code is rejected without altering construction");
            Check(club.Build.Remove(joint)&&club.Build.Nodes.Count==0&&s.progress.Owns(D("B03")),"Removing a connector returns all child modules without losing purchases");
            Check(club.Library.Load(saved.libraryId)&&club.Build.Nodes.Count==2,"Loading named blueprint reconstructs actual connected modules");
            var reload=new ClubProgress(path,true);Check(reload.data.library.Count==3&&reload.data.library[0].favorite&&reload.data.buildNodes.Count==2,"Library, favorites and graph survive save reload");
            Parallel();var symmetric=s.Evaluate();symmetric.pressure=48;var balanced=new RocketFlight(symmetric);balanced.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            Check(symmetric.units.Length==3&&balanced.LastLocalTorque.magnitude<.001f,"Symmetric parallel outlets cancel their lateral torque");
            Parallel(false);var asymmetric=new RocketFlight(s.Evaluate());asymmetric.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            // Preparation is zero here; use the actual chosen launch pressure for the torque comparison.
            var asymmetricSpec=s.Evaluate();asymmetricSpec.pressure=48;asymmetric=new RocketFlight(asymmetricSpec);asymmetric.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            Check(asymmetric.LastLocalTorque.magnitude>.01f,"Asymmetric parallel bottle produces a measurable physical torque");
            Parallel(false,"P03");var overloaded=s.Evaluate();overloaded.pressure=78;var failing=new RocketFlight(overloaded);for(int i=0;i<12;i++)failing.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            Check(failing.AutomaticEvents.Any(e=>e.kind=="CONNECTION_FAILED"),"Excess nozzle force causes threshold-based connection failure");
            Core("B06","P02","F04",4);Add("J03");Add("B01",Last.instanceId+"/left");Add("P01",Last.instanceId+"/bottom");var burst=s.Evaluate();burst.pressure=90;var rupturing=new RocketFlight(burst);for(int i=0;i<12;i++)rupturing.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            Check(rupturing.AutomaticEvents.Any(e=>e.kind=="TANK_BURST"),"A weak side tank bursts at its own strength threshold");
            Core();Add("U01");var spring=s.Evaluate();spring.pressure=48;var kicked=new RocketFlight(spring);
            Check(kicked.velocity.y>0&&Mathf.Abs(kicked.velocity.y*kicked.CurrentMass-D("U01").impulse)<.001f,"Spring is a one-time launch impulse rather than an airborne control");
            Core();Add("U02");club.Build.MoveNode(Last.instanceId,Vector3.right*.03f);var balloon=s.Evaluate();balloon.pressure=48;var auxiliary=new RocketFlight(balloon);auxiliary.PropulsionForces(1f/72,Vector3.zero,Vector3.up);
            Check(balloon.auxiliaryThrust>0&&auxiliary.LastLocalTorque.magnitude>.001f,"Balloon adds a preset curve and actual mounting-offset torque");
            Core();club.Install(D("P04"),1);var nozzleA=s.Evaluate().nozzleArea;club.CycleNozzle();Check(s.Evaluate().nozzleArea!=nozzleA,"Adjustable nozzle changes actual outlet area before launch");
            foreach(string preset in new[]{"light","capacity","serial","parallel","staged","spring","balloon","aero"})
            {
                Preset(preset);
                foreach(float fill in new[]{.15f,.3f,.45f})foreach(float ratio in new[]{.65f,.85f,1f})
                {
                    s.fill=fill;var spec=s.Evaluate();spec.pressure=spec.strength*ratio;
                    float Sim(){var model=new RocketFlight(spec);for(int n=0;n<5000&&!model.finished;n++)model.Step(1f/72);return model.peak;}
                    float peak=Sim();if(Mathf.Abs(peak-Sim())>.0001f)throw new Exception("Non-repeatable multi-unit model");
                    outcome.scans.Add(new ScanRow{design=preset,fill=fill,pressure=spec.pressure,peak=peak,mass=spec.dryMass+spec.capacityLitres*fill,cost=s.BuildCost});
                }
            }
            Check(outcome.scans.Count==72&&outcome.scans.All(r=>float.IsFinite(r.peak)),"Eight structural directions across 72 setup combinations repeat deterministically");
            yield return NativeUI();
            if(inputOnly)yield break;
            Time.timeScale=3;
            foreach(string preset in new[]{"light","capacity","serial","parallel","staged","spring","balloon","aero"})
            {Preset(preset);club.UI.Refresh();yield return null;yield return new WaitForEndOfFrame();Capture("assembly-"+preset);yield return Fly(preset,preset=="capacity"?112:48);}
            Check(outcome.flights.Select(f=>f.peak).Distinct().Count()>=5,"At least five assembled silhouettes produce distinct measured flight outcomes");
            yield return ProveMilestones();
            if(!outcome.mobile)yield return ProveCompetition();
            var report=s.LastReport;Check(club.Library.RestoreReport(report.flightId)&&s.bottle,"Experiment history restores its recorded blueprint for editing");
        }
    }
}
#endif
