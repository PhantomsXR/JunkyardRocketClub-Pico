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
    public sealed class HeightGasPartsValidation:MonoBehaviour
    {
        [Serializable] sealed class Probe {public string bottle;public float fill,pressure,plain,sleeve;}
        [Serializable] sealed class Result
        {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<Probe> fairingProbes=new List<Probe>();public List<float> heights=new List<float>();public float narrowGasDuration,wideGasDuration;}
        readonly Result result=new Result();WorkshopSession s;HeightWorkshop club;ClubProgress original;VisualElement root;string folder;
        Mouse mouse;Touchscreen touch;int pointer;float oldTime;bool restored;readonly List<InputDevice> paused=new List<InputDevice>();
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(message);}
        void Check(bool okay,string message){if(!okay){Capture("failure");throw new Exception(message);}result.checks.Add(message);}
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        IEnumerator Frames(int frames=5){club.UI.Refresh();for(int i=0;i<frames;i++)yield return null;yield return new WaitForEndOfFrame();}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        Vector2 ScreenPoint(Vector2 panel)=>new Vector2(panel.x/root.resolvedStyle.width*Screen.width,Screen.height-panel.y/root.resolvedStyle.height*Screen.height);
        IEnumerator Gesture(Vector2 from,Vector2 to)
        {
            var first=ScreenPoint(from);pointer++;
            if(mouse!=null){InputSystem.QueueStateEvent(mouse,new MouseState{position=first});yield return null;}
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=first,pressure=1});
            else InputSystem.QueueStateEvent(mouse,new MouseState{position=first,buttons=1});
            yield return null;yield return null;var last=first;
            for(int i=1;i<=10;i++)
            {
                var next=ScreenPoint(Vector2.Lerp(from,to,i/10f));
                if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Moved,position=next,delta=next-last,pressure=1});
                else InputSystem.QueueStateEvent(mouse,new MouseState{position=next,buttons=1});
                last=next;yield return null;
            }
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=last});
            else InputSystem.QueueStateEvent(mouse,new MouseState{position=last});yield return Frames();
        }
        IEnumerator Tap(string name)
        {
            var target=root.Q<Button>(name);Check(target!=null&&HeightWorkshopUI.Visible(target)&&target.enabledInHierarchy,"Available native action "+name);
            target.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(target);yield return Frames();var picked=root.panel.Pick(target.worldBound.center);
            Check(picked==target||target.Contains(picked),"Pointer reaches "+name);yield return Gesture(target.worldBound.center,target.worldBound.center);
        }
        IEnumerator Wait(Func<bool> condition,string message,float seconds=30)
        {float until=Time.realtimeSinceStartup+seconds;while(!condition()&&Time.realtimeSinceStartup<until)yield return null;Check(condition(),message);}
        void Core(string bottle="B02")
        {
            s.ClearAssembly();s.gasId="air";s.phase=SessionPhase.Build;s.fill=.3f;s.pressure=0;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");
            Check(club.Install(D(bottle),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3),"Prepare "+bottle+" with three symmetric fins");club.UI.CancelSelection();
        }
        string Add(string id,string target="root",int count=1)
        {Check(club.Build.Add(D(id),target,count),"Install "+id+" at "+target);return club.Build.Nodes.Last().instanceId;}
        float Sim(RocketSpec spec){var flight=new RocketFlight(spec);for(int i=0;i<9000&&!flight.finished;i++)flight.Step(1f/144);return flight.peak;}
        void GasChecks()
        {
            float Duration(float area)
            {
                var tank=new RocketGasReservoir();tank.Initialize(.5f,0,48);float previousMass=tank.GasMass,previousPressure=tank.AbsolutePressure,time=0;bool valid=true;float impulse=0;
                while(time<8&&tank.GaugePressure>.003f)
                {
                    float force=tank.Advance(1f/720,area,1);time+=1f/720;impulse+=force/720;
                    valid&=float.IsFinite(force)&&force>=0&&tank.GasMass>0&&tank.GasMass<=previousMass+.0000001f&&tank.AbsolutePressure<=previousPressure+.05f&&tank.AbsolutePressure>=RocketGasReservoir.Ambient-.1f&&tank.Temperature>0;
                    previousMass=tank.GasMass;previousPressure=tank.AbsolutePressure;
                }
                Check(valid&&impulse>0&&time<8,"Blowdown stays finite, conserves gas and settles at ambient: "+area);
                return time;
            }
            result.narrowGasDuration=Duration(.00001f);result.wideGasDuration=Duration(.00004f);
            Check(result.narrowGasDuration>result.wideGasDuration*3.5f&&Mathf.Abs(result.narrowGasDuration-.3f)>.03f,"Air duration follows nozzle flow rather than a fixed 0.3 seconds");
            var wet=new RocketGasReservoir();wet.Initialize(.5f,.3f,48);float initialMass=wet.GasMass,initialPressure=wet.AbsolutePressure;
            wet.Advance(.02f,.00001f,1);float volumeRatio=.35f/(.5f-wet.WaterLitres);
            Check(Mathf.Abs(wet.GasMass-initialMass)<1e-8&&wet.Temperature<RocketGasReservoir.InitialTemperature,"Water expulsion expands and cools a conserved gas charge");
            Check(Mathf.Abs(wet.AbsolutePressure-initialPressure*Mathf.Pow(volumeRatio,RocketGasReservoir.WaterExponent))<2,"Wet phase follows the chosen polytropic expansion");
            var idle=new RocketGasReservoir();idle.Initialize(.5f,.3f,0);Check(idle.Advance(1,.00004f,1)==0,"Ambient air supplies no free thrust");
            idle.Initialize(.5f,.3f,48);float mass=idle.GasMass;Check(idle.Advance(1,0,1)==0&&idle.GasMass==mass,"A sealed nozzle does not lose gas");
            idle.Initialize(.5f,.85f,1);idle.Advance(3,.0001f,1);
            Check(idle.AbsolutePressure>=RocketGasReservoir.Ambient-1&&idle.WaterLitres>.1f,"A weak charge stops expelling water at ambient without creating suction");
            var spec=s.Evaluate();spec.pressure=48;var model=new RocketFlight(spec);
            Check(Mathf.Abs(model.CurrentMass-(spec.dryMass+spec.capacityLitres*spec.fill*spec.liquidDensity+RocketGasReservoir.StoredGasMass(spec.capacityLitres,spec.fill,spec.pressure)))<.00001f,"Launch mass includes compressed air");
            model.StopThrustAtContact();Check(model.PropulsionForces(.1f,Vector3.zero).y==0&&!model.HasThrust,"Contact cannot restart propulsion or a delayed unit");
            Check(Mathf.Abs(Sim(spec)-Sim(spec))<.00001f,"Complete gas-aware trajectories are repeatable");
            float Impulse(float step)
            {
                var tank=new RocketGasReservoir();tank.Initialize(.5f,.3f,48);float total=0;
                for(float at=0;at<5;at+=step)total+=tank.Advance(step,.00002f,1)*step;
                return total;
            }
            float fine=Impulse(1f/144),coarse=Impulse(1f/36);
            Check(Mathf.Abs(fine-coarse)/fine<.015f,"Reservoir impulse converges across 36 and 144 Hz caller steps");
            foreach(float fill in new[]{0f,.05f,.3f,.6f,.85f})
            {spec.fill=fill;float height=Sim(spec);Check(float.IsFinite(height)&&height>=0,"Finite complete flight at fill "+fill);}
        }
        void FairingChecks()
        {
            int better=0,worse=0;
            foreach(string bottle in new[]{"B01","B02","B04","B06","B07","B08"})
            {
                Core(bottle);var plain=s.Evaluate();Add("U04");var sleeve=s.Evaluate();
                Check(sleeve.dryMass>plain.dryMass&&sleeve.drag<plain.drag,"Sleeve adds mass and reduces body drag on "+bottle);
                foreach(float fill in new[]{.15f,.3f,.5f})foreach(float ratio in new[]{.55f,.8f})
                {
                    plain.fill=sleeve.fill=fill;plain.pressure=sleeve.pressure=Mathf.Min(62,D(bottle).strength*ratio);
                    float a=Sim(plain),b=Sim(sleeve);result.fairingProbes.Add(new Probe{bottle=bottle,fill=fill,pressure=plain.pressure,plain=a,sleeve=b});
                    if(b>a+.02f)better++;if(a>b+.02f)worse++;
                }
            }
            Check(better>0&&worse>0,"Sleeve has both winning and losing cases in the sampled builds ("+better+" / "+worse+")");
        }
        IEnumerator Launch(float pressure=60)
        {
            club.UI.CancelSelection();club.Advance();club.SetFill(.3f);club.SetPressure(pressure);yield return Frames();Check(club.CanMount,"Functional build passes preparation");
            club.Advance();yield return Wait(()=>!s.IsTransferring,"Transfer completes",8);club.Advance();yield return Wait(()=>s.phase==SessionPhase.Flying,"Actual launch begins",8);
        }
        IEnumerator Finish()
        {yield return Wait(()=>s.phase==SessionPhase.Result,"Actual rigidbody settles");yield return Wait(()=>club.FlightCamera.ResultsReady,"Camera returns after contact",8);yield return Frames();result.heights.Add(s.LastReport.peak);}
        IEnumerator Run()
        {
            Check(s.shop.catalog.Length==35&&s.shop.catalog.Select(d=>d.id).Distinct().Count()==35,"Catalog retains the original 32 parts and adds three unique parts");
            Core();GasChecks();FairingChecks();Core();
            var old=s.CaptureDesign();var baseline=s.Evaluate();var fin=s.parts.First(p=>p.attached&&p.definition.kind==PartKind.Fin);var originalPosition=fin.assemblyPosition;
            club.UI.ChooseCategory(PartKind.Utility);yield return Frames();yield return Tap("part-U03");yield return Tap("socket-0");club.UI.CancelSelection();yield return Frames();
            Check(Mathf.Abs(fin.MountPosition.y-originalPosition.y+.04f)<.0001f&&fin.assemblyPosition==originalPosition,"Tail rail moves real fins without changing their saved adjustment");
            Check(s.Evaluate().stability>baseline.stability&&s.Evaluate().dryMass>baseline.dryMass&&s.Evaluate().drag>baseline.drag,"Tail extension trades mass and drag for a stronger stability lever");
            Check(!club.Build.Add(D("U03"),"root"),"Duplicate tail rails on the same bottle are rejected");
            yield return Tap("part-U04");yield return Tap("socket-0");club.UI.CancelSelection();yield return Frames();Capture("new-functional-parts");
            Check(!club.Build.Add(D("U04"),"root"),"Duplicate sleeves on the same bottle are rejected");
            var design=s.CaptureDesign();Check(s.RestoreDesign(design),"Functional parts survive blueprint restoration");yield return Frames();
            fin=s.parts.First(p=>p.attached&&p.definition.kind==PartKind.Fin);Check(Mathf.Abs(fin.MountPosition.y-originalPosition.y+.04f)<.0001f,"Reload does not apply the tail offset twice");
            s.UndoDesign();yield return Frames();Check(club.Build.Nodes.Any(n=>n.definitionId=="U03"),"Undo preserves the functional attachment graph");Check(s.RestoreDesign(design),"Restore complete functional build");
            s.progress.data.heightFocusGoal="rear-fin";yield return Launch();
            yield return Wait(()=>s.GasThrust>.001f,"Live flight reaches a real gas-discharge phase",4);yield return Frames(2);Capture("gas-propulsion");
            yield return Finish();Check(s.LastReport.physicsVersion==FlightReport.CurrentPhysicsVersion&&s.LastReport.waterPoweredDuration>0&&s.LastReport.gasPoweredDuration>0,"Report records both wet and gas propulsion under the new model");
            Check(s.LastReport.events.Any(e=>e.kind=="GAS_DISCHARGE_STARTED"),"Air transition is recorded without detaching a bottle");
            Check(s.progress.data.heightResearch.Contains("rear-fin"),"Actual flight completes the tail-extension experiment");
            Check(s.progress.data.heightResearch.Contains("gas-baseline"),"Actual flight completes the air-relay experiment");
            Check(s.progress.data.heightResearch.Contains("sleeve"),"Actual flight completes the sleeve experiment");Capture("functional-result");
            s.Retry();yield return Frames();Check(s.RestoreDesign(old)&&club.Build.Nodes.Count==0,"Original version-one blueprints remain loadable");yield return Frames();Core();
            string valve=Add("J05"),upper=Add("B02",valve+"/upper");Add("P01",upper+"/bottom");Add("F01",upper+"/body",3);
            var bareUpper=s.CaptureDesign();var bareSpec=s.Evaluate();var rootFin=s.parts.First(p=>p.attached&&!club.Build.OwnsPart(p)&&p.definition.kind==PartKind.Fin);var rootMount=rootFin.MountPosition;
            var upperFin=club.Build.PartFor(club.Build.Nodes.First(n=>n.parentId==upper&&D(n.definitionId).kind==PartKind.Fin).instanceId);var upperMount=upperFin.MountPosition;
            Add("U03",upper+"/body");Add("U04",upper+"/body");var dressedSpec=s.Evaluate();
            Check(rootFin.MountPosition==rootMount&&Mathf.Abs(upperFin.MountPosition.y-upperMount.y+.04f)<.0001f,"An upper bottle's fin rail does not move the root fins");
            Check(dressedSpec.flightParts.First(p=>p.id==upper).drag<bareSpec.flightParts.First(p=>p.id==upper).drag&&Mathf.Abs(dressedSpec.baseDrag-bareSpec.baseDrag)<.0001f,"An upper sleeve reduces its own bottle drag without changing root drag");
            Check(s.RestoreDesign(bareUpper),"Remove upper-bottle test modules through blueprint restoration");
            Check(club.Build.Preflight(out _),"A valve-fed bottle accepts its own nozzle");var spec=s.Evaluate();var unit=spec.units.First(u=>u.id==upper);
            Check(!unit.feedsRoot&&unit.startDelay>.7f&&unit.separationTime<0&&unit.nozzleArea<D("P01").nozzleArea,"Valve isolates, delays and restricts its own outlet while remaining attached");
            club.UI.SelectInstance(club.Build.PartFor(valve));yield return Frames();yield return Tap("selection-adjust");
            Check(HeightWorkshopUI.Visible(root.Q("stage-delay"))&&!HeightWorkshopUI.Visible(root.Q("stage-separate"))&&!HeightWorkshopUI.Visible(root.Q("stage-time")),"Valve inspector exposes ignition without irrelevant separation controls");
            var slider=root.Q<Slider>("stage-delay");slider.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(slider);yield return Frames();
            var lane=slider.Q("unity-drag-container").worldBound;var knob=slider.Q("unity-dragger").worldBound;
            yield return Gesture(knob.center,new Vector2(Mathf.Lerp(lane.xMin+knob.width*.5f,lane.xMax-knob.width*.5f,.4f),knob.center.y));yield return Tap("timing-apply");
            Check(Mathf.Abs(club.Build.Nodes.First(n=>n.instanceId==valve).delay-1.2f)<.2f,"Native slider applies the independent valve delay");Capture("valve-timing");
            var timing=s.CaptureDesign();Check(s.RestoreDesign(timing)&&!club.Build.Nodes.First(n=>n.instanceId==valve).autoSeparate,"Valve timing survives save/load without auto separation");club.UI.CancelSelection();
            s.progress.data.heightFocusGoal="valve";yield return Launch(56);yield return Finish();
            Check(s.LastReport.events.Any(e=>e.kind=="STAGE_STARTED")&&s.LastReport.IgnitionThrough("J05")>=.7f&&s.LastReport.SeparatedCount==0,"Actual valve ignition preserves the attached upper bottle");
            float ignition=s.LastReport.IgnitionThrough("J05");
            Check(s.LastReport.events.Single(e=>e.kind=="PROPULSION_ENDED").time>ignition&&s.LastReport.events.Single(e=>e.kind=="APOGEE").height>s.LastReport.peak-.2f,"Delayed propulsion gap cannot claim final burnout or apogee");
            Check(s.LastReport.ExperimentMoments().Any(m=>m.measurement.kind=="STAGE_STARTED"),"Delayed experiment graph marks the measured second ignition");
            Check(s.progress.data.heightResearch.Contains("valve"),"Actual delayed launch completes the valve experiment");Capture("valve-result");
            int coins=s.progress.data.coins;Check(s.progress.SettleEconomy(s.LastReport,s.shop.catalog)==0&&s.progress.data.coins==coins,"Functional experiments cannot pay twice");
            s.Retry();yield return Frames();Core();var legacy=new FlightReport{physicsVersion=8,missionId="height-club",design=old,samples=new List<FlightSample>{new FlightSample(),new FlightSample{time=1}}};
            Check(!s.LastReport.ComparableExperiment(legacy),"Old-physics results are not presented as a controlled comparison");
            yield return Tap(club.UI.Touch?"goal-mobile":"goal-note");Check(root.Q("goal-pick-valve")!=null&&root.Q("goal-pick-rear-fin")!=null&&root.Q("goal-pick-sleeve")!=null,"All three functional experiments are discoverable in the goal chooser");Capture("new-experiments");yield return Tap("modal-close");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;root=club.UI.Document.rootVisualElement;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/GasAndPartsV19/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-gas-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.ReloadFlightReports();s.bestHeight=0;Time.timeScale=1;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>("Gas parts native touch");else mouse=InputSystem.AddDevice<Mouse>("Gas parts native mouse");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            Restore();result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));
            Debug.Log("GAS AND PARTS "+(result.passed?"PASS":"FAIL")+" "+result.checks.Count+" / "+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore()
        {
            if(restored)return;restored=true;Application.logMessageReceived-=Log;if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);
            foreach(var d in paused)if(d.added)InputSystem.EnableDevice(d);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
            if(s){club.UI.CloseModal();s.ClearAssembly();s.progress=original;Time.timeScale=oldTime;club.FlightCamera.ReturnToBench(true);}
        }
        void OnDestroy(){if(s)Restore();else Application.logMessageReceived-=Log;}
    }
}
#endif
