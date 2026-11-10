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
    public sealed class HeightHighlightValidation:MonoBehaviour
    {
        [Serializable]sealed class GasProbe{public string gas;public float fill,pressure,height,mass,duration;}
        [Serializable]sealed class Result{public bool passed;public string failure,card,video,avi;public List<string> checks=new List<string>(),errors=new List<string>(),input=new List<string>();public List<GasProbe> gasProbes=new List<GasProbe>();public int frames,tracks;public float duration,audioPeak;}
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
            var button=root.Q<Button>(name);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Available native action "+name);button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);yield return Frames();var picked=root.panel.Pick(button.worldBound.center);Check(picked==button||button.Contains(picked),"Pointer reaches "+name);result.input.Add("TAP "+name+" panel="+button.worldBound.center+" screen="+Point(button.worldBound.center)+" ready="+club.Highlights.Ready);yield return Gesture(button.worldBound.center,button.worldBound.center);
        }
        IEnumerator Wait(Func<bool> done,string name,float seconds=35){float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)yield return null;Check(done(),name);}
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        void Core(string bottle="B02")
        {s.ClearAssembly();s.gasId="air";s.phase=SessionPhase.Build;s.fill=.3f;s.pressure=0;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");Check(club.Install(D(bottle),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3),"Prepare a real symmetrical rocket");club.UI.CancelSelection();}
        void GasProfiles()
        {
            float air=RocketGasReservoir.StoredGasMass(.5f,.3f,48),he=RocketGasReservoir.StoredGasMass(.5f,.3f,48,"helium"),n=RocketGasReservoir.StoredGasMass(.5f,.3f,48,"nitrogen");
            Check(he<air*.15f&&Mathf.Abs(n-air)/air<.05f,"Selected gas changes stored mass without changing pressure or volume");
            foreach(var gas in RocketGasDefinition.All)
            {
                var tank=new RocketGasReservoir();tank.Initialize(.5f,0,48,gas.id);float before=tank.GasMass,time=0;bool stable=true;
                while(time<5&&tank.GaugePressure>.003f){float force=tank.Advance(1f/720,.00001f,1);time+=1f/720;stable&=float.IsFinite(force)&&force>=0&&tank.GasMass<=before+1e-7f&&tank.AbsolutePressure>=RocketGasReservoir.Ambient-1;before=tank.GasMass;}
                Check(stable&&time<5,"Finite gas-specific blowdown reaches ambient: "+gas.id);result.gasProbes.Add(new GasProbe{gas=gas.id,mass=RocketGasReservoir.StoredGasMass(.5f,0,48,gas.id),duration=time});
            }
            Check(result.gasProbes.First(p=>p.gas=="helium").duration<result.gasProbes.First(p=>p.gas=="air").duration*.7f,"Helium is not given an arbitrary longer fuel timer");
            var spec=s.Evaluate();foreach(float fill in new[]{.15f,.3f,.5f})foreach(float pressure in new[]{32f,48f,60f})foreach(var gas in RocketGasDefinition.All)
            {spec.fill=fill;spec.pressure=pressure;spec.gasId=gas.id;var flight=new RocketFlight(spec);for(int i=0;i<9000&&!flight.finished;i++)flight.Step(1f/144);Check(float.IsFinite(flight.peak)&&flight.finished,"Complete gas trajectory "+gas.id+" / "+fill+" / "+pressure);result.gasProbes.Add(new GasProbe{gas=gas.id,fill=fill,pressure=pressure,height=flight.peak});}
        }
        IEnumerator Launch(float pressure)
        {club.Advance();club.SetFill(.3f);club.SetPressure(pressure);club.Advance();yield return Wait(()=>!s.IsTransferring,"Rocket reaches pad",8);club.Advance();yield return Wait(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Liftoff or real pressure failure",8);}
        IEnumerator Finish()
        {yield return Wait(()=>s.phase==SessionPhase.Result,"Real physics finishes");yield return Wait(()=>club.FlightCamera.ResultsReady&&club.Highlights.Ready,"Camera returns and captured tail seals",8);yield return new WaitForSecondsRealtime(.4f);yield return Frames();}
        void InvariantClip()
        {
            var clip=club.Highlights.Latest;Check(clip.frames.Count>20&&clip.tracks.Count>4&&clip.tracks.All(t=>t.poses.Count==clip.frames.Count),"Recorded actors have aligned pose histories");
            Check(clip.frames.Zip(clip.frames.Skip(1),(a,b)=>b.time>=a.time).All(x=>x),"Recorded clock is monotonic");
            result.frames=clip.frames.Count;result.tracks=clip.tracks.Count;result.duration=clip.Duration;
        }
        IEnumerator Run()
        {
            Core();GasProfiles();club.Advance();club.SetPressure(48);yield return Frames();yield return Tap("gas-experiments");yield return new WaitForSecondsRealtime(.3f);yield return Frames();Capture("gas-default");
            Check(root.Q<Button>("gas-air").worldBound.yMin==root.Q<Button>("gas-helium").worldBound.yMin,"Three gas profiles are presented in one comparable row");
            yield return Tap("gas-helium");Check(s.gasId=="air"&&club.PreparedPressure==48,"Previewing another gas does not silently change or vent the rocket");Capture("gas-selected");yield return Tap("modal-close");Check(s.gasId=="air"&&club.PreparedPressure==48,"Cancelling the gas picker preserves preparation");
            yield return Tap("gas-experiments");yield return Tap("gas-helium");yield return Tap("gas-apply");Check(s.gasId=="helium"&&club.PreparedPressure==0,"Native gas selection vents the charge before editing");
            var helium=s.CaptureDesign();club.Back();Check(s.RestoreDesign(helium)&&s.gasId=="helium","Blueprint restore preserves selected gas");var legacy=helium.Copy();legacy.gasId=null;Check(s.RestoreDesign(legacy)&&s.gasId=="air","A legacy blueprint without gas remains an air rocket");
            var alien=helium.Copy();alien.gasId="unknown";Check(!s.ValidateDesign(alien),"Unknown gas profiles are rejected on blueprint import");Core();yield return Launch(60);yield return Finish();InvariantClip();var clip=club.Highlights.Latest;
            Check(clip.frames.Any(f=>f.water>.01f)&&clip.frames.Any(f=>f.gas>.01f),"Replay retains water and gas propulsion states");
            Check(clip.sounds.Any(x=>x.clip.name.StartsWith("launch"))&&clip.sounds.Any(x=>x.clip.name.StartsWith("coast")),"Actual event variants are retained for sound reconstruction");
            int coins=s.progress.data.coins,settled=s.progress.data.settled.Count;var position=s.bottle.transform.position;Capture("result-ready");
            Check(!root.Q("result-panel").ClassListContains("result-expanded")&&!HeightWorkshopUI.Visible(root.Q("result-extra")),"Settlement starts with the short summary, not the report");
            Check(root.Q("result-actions").Children().Count()==3,"Only three main result actions are shown");
            var resultBounds=root.Q("result-panel").worldBound;Check(resultBounds.width*resultBounds.height<root.resolvedStyle.width*root.resolvedStyle.height*.6f,"Collapsed result leaves most of the world visible");
            foreach(float scale in new[]{1.25f,1.5f})
            {s.progress.data.uiScale=scale;yield return Frames(8);var label=root.Q<Label>("result-height");Check(label.MeasureTextSize(label.text,0,TextElement.MeasureMode.Undefined,0,TextElement.MeasureMode.Undefined).x<=label.contentRect.width+1,"Score fits without clipping at UI scale "+scale);foreach(string id in new[]{"result-modify","retry-same","result-highlight"}){var b=root.Q<Button>(id).worldBound;Check(b.xMin>=0&&b.yMin>=0&&b.xMax<=root.resolvedStyle.width+1&&b.yMax<=root.resolvedStyle.height+1,"Main result action stays on screen at "+scale+": "+id);}Capture("result-scale-"+scale.ToString("F2"));}
            s.progress.data.uiScale=1;yield return Frames();
            yield return Tap("result-details");Check(HeightWorkshopUI.Visible(root.Q("result-extra")),"Detailed graph, research and auxiliary actions are available on demand");Capture("result-expanded");yield return Tap("result-details");
            foreach(var id in new[]{"result-modify","retry-same"}){var action=root.Q<Button>(id);Check(action.layout.width>=140&&action.resolvedStyle.paddingLeft>=action.Q<HeightIcon>().layout.width+16,"Result primary action reserves its icon and readable caption: "+id);}
            yield return Tap("result-highlight");yield return Wait(()=>club.UI.ModalOpen&&root.Q<Image>("highlight-preview")?.image!=null,"Result opens an isolated clean preview",3);yield return new WaitForSecondsRealtime(.35f);yield return Frames();Capture("studio-open");
            foreach(var id in new[]{"modal-close","highlight-save-card","highlight-export-video"}){var action=root.Q<Button>(id);var icon=action.Q<HeightIcon>();Check(icon!=null&&action.resolvedStyle.paddingLeft>=icon.layout.width+16,"Icon and caption have separate space: "+id);}
            Check(!root.Q<Slider>("highlight-timeline").ClassListContains("club-value-slider"),"Film timeline keeps its dedicated fine playhead");
            yield return Tap("highlight-play");float before=club.UI.HighlightPlayTime;yield return new WaitForSecondsRealtime(.25f);Check(club.UI.HighlightPlayTime>before,"Replay advances without relaunching");yield return Tap("highlight-play");yield return Tap("highlight-speed");yield return Tap("highlight-view");
            var timeline=root.Q<Slider>("highlight-timeline");timeline.GetFirstAncestorOfType<ScrollView>().ScrollTo(timeline);yield return Frames();var lane=timeline.Q("unity-drag-container").worldBound;yield return Gesture(lane.center,new Vector2(lane.xMin+lane.width*.75f,lane.center.y));Check(club.UI.HighlightPlayTime>clip.Duration*.6f,"Native pointer scrubs the recorded timeline");
            Check(Vector3.Distance(s.bottle.transform.position,position)<.01f&&s.progress.data.coins==coins&&s.progress.data.settled.Count==settled,"Replay cannot move the real rocket or pay rewards again");Check(clip.tracks.All(t=>!t.source||!t.source.forceRenderingOff),"Clean rendering restores original renderer visibility");
            yield return Tap("highlight-view");yield return Tap("highlight-tab-style");yield return Tap(club.UI.Touch?"highlight-vertical":"highlight-landscape");root.Q<TextField>("highlight-name").value="试验号 · 今天的怪点子";yield return Frames();Capture("studio-style");yield return Tap("highlight-poster-preview");Check(((UnityEngine.RenderTexture)root.Q<Image>("highlight-preview").image).width==1080&&!HeightWorkshopUI.Visible(root.Q("highlight-strip")),"Share-card preview shows the actual square composition without playback controls");Capture("poster-preview");yield return Tap("highlight-poster-preview");yield return Tap("highlight-tab-clip");
            yield return Tap("highlight-save-card");result.card=club.UI.HighlightLastFile;Check(File.Exists(result.card)&&new FileInfo(result.card).Length>10000,"A real share-card PNG is written");
            yield return Tap("highlight-export-video");yield return Wait(()=>club.UI.HighlightExporting,"Export starts",5);yield return Tap("modal-close");yield return Wait(()=>!club.UI.HighlightExporting,"Cancel returns to the studio",20);Check(!Directory.GetFiles(folder,"*.partial.*").Any(),"Cancel removes incomplete video files");
            root.Q<Slider>("highlight-start").value=Mathf.Max(0,clip.flightAt-.2f);root.Q<Slider>("highlight-end").value=clip.flightAt+1.3f;yield return Frames();
            yield return Tap("highlight-export-video");yield return Wait(()=>!club.UI.HighlightExporting,"Native editor video encoder completes",150);result.video=club.UI.HighlightLastFile;Check(result.video.EndsWith(".mp4")&&File.Exists(result.video)&&new FileInfo(result.video).Length>20000,"A committed MP4 with audio is written");Capture("studio-exported");
            var mix=new HeightHighlightAudio(clip).Samples(clip.flightAt-.2f,1.5f);result.audioPeak=mix.Max(x=>Mathf.Abs(x));Check(result.audioPeak>.001f&&result.audioPeak<=.94f,"Export soundtrack is audible and bounded");
            if(!club.UI.Touch)
            {
                result.avi=Path.Combine(folder,"desktop-fallback.avi");using(var renderer=new HeightHighlightRenderer(clip,s.rig.view,640,360))using(var avi=new HeightHighlightAVI(result.avi,640,360)){for(int i=0;i<15;i++){renderer.Render(clip.flightAt+i/30f);var t=renderer.Read();try{avi.Frame(t,new HeightHighlightAudio(clip).Samples(clip.flightAt+i/30f,1f/30));}finally{Destroy(t);}}}Check(new FileInfo(result.avi).Length>10000,"Portable desktop video backend writes a real indexed AVI");
            }
            yield return Tap("modal-close");Check(!club.UI.ModalOpen&&s.progress.data.coins==coins,"Closing the studio preserves result and wallet");
            s.Retry();yield return Frames();Core("B01");yield return Launch(s.Evaluate().strength*1.28f);yield return Finish();InvariantClip();
            Check(s.LastReport.failure=="BOTTLE BURST"&&club.Highlights.Latest.tracks.Any(t=>t.name.Contains("fragment")&&t.poses.Any(p=>p!=null&&p.visible)),"Pressure-failure replay records actual PET fragments");
            Check(club.Highlights.Latest.tracks.Where(t=>t.particle).Any(t=>t.poses.Any(p=>p!=null&&(p.particles?.Length??0)>0)),"Pressure-failure replay retains the spray particles");yield return Tap("result-highlight");yield return Wait(()=>root.Q<Slider>("highlight-timeline")!=null,"Burst replay opens through the result action",3);root.Q<Slider>("highlight-timeline").value=club.Highlights.Latest.flightAt+.35f;yield return Frames();Capture("burst-replay");yield return Tap("highlight-save-card");File.Copy(club.UI.HighlightLastFile,Path.Combine(folder,"burst-card.png"),true);yield return Tap("modal-close");
            s.Retry();yield return Frames();Core();s.gasId="helium";Check(club.Build.Add(D("J04"),"root",1),"Install a real separation stage");string joint=club.Build.Nodes.Last().instanceId;
            Check(club.Build.Add(D("B02"),joint+"/upper",1),"Install upper bottle for replay");string upper=club.Build.Nodes.Last().instanceId;Check(club.Build.Add(D("P01"),upper+"/bottom",1)&&club.Build.SetTiming(joint,1.0f,2.2f,true),"Configure actual ignition and separation");
            yield return Launch(48);yield return Wait(()=>s.CurrentReport.events.Any(e=>e.kind=="AUTO_SEPARATED"),"Actual detached stage is recorded",7);
            // Controlled water-contact fixture, after the real stage event. No fake result event.
            var body=s.bottle.body;body.position=new Vector3(2,1.3f,23);s.bottle.transform.position=body.position;body.rotation=Quaternion.Euler(72,0,20);body.linearVelocity=Vector3.down*5;
            var model=(RocketFlight)typeof(WorkshopSession).GetField("flight",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s);model.StopThrustAtContact();Physics.SyncTransforms();
            yield return Finish();InvariantClip();clip=club.Highlights.Latest;Check(clip.report.launchSpec.gasId=="helium"&&clip.report.physicsVersion==FlightReport.CurrentPhysicsVersion,"Live multi-bottle flight records the selected gas and current model");Check(clip.report.WaterLanding&&clip.report.SeparatedCount==1,"Replay belongs to the actual separation and water-contact report");
            Check(clip.sounds.Any(x=>x.clip.name.StartsWith("stage"))&&clip.sounds.Any(x=>x.clip.name.StartsWith("separate"))&&clip.sounds.Any(x=>x.clip.name.StartsWith("water")),"Stage, latch and splash retain their original event sounds");
            Check(clip.tracks.Any(t=>t.name.Contains("ripple")&&t.poses.Any(p=>p!=null&&p.visible)),"Actual lake ripple geometry is retained");yield return Tap("result-highlight");yield return Wait(()=>root.Q<Slider>("highlight-timeline")!=null,"Water replay opens through the result action",3);root.Q<Slider>("highlight-timeline").value=clip.EventTime(clip.report.events.First(e=>e.kind=="WATER_CONTACT"))+.15f;yield return Frames();Capture("water-replay");yield return Tap("modal-close");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;root=club.UI.Document.rootVisualElement;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/SocialDesignV23/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);club.UI.HighlightExportDirectory=folder;
            root.RegisterCallback<PointerDownEvent>(e=>result.input.Add("DOWN "+(e.target as VisualElement)?.name+" "+e.position+" ready="+club.Highlights.Ready),TrickleDown.TrickleDown);root.RegisterCallback<PointerUpEvent>(e=>result.input.Add("UP "+(e.target as VisualElement)?.name+" "+e.position),TrickleDown.TrickleDown);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-highlights-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.ReloadFlightReports();s.bestHeight=0;Time.timeScale=1;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>("Highlight native touch");else mouse=InputSystem.AddDevice<Mouse>("Highlight native mouse");foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            Restore();result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));Debug.Log("HIGHLIGHTS "+(result.passed?"PASS":"FAIL")+" "+result.checks.Count+" / "+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore(){if(restored)return;restored=true;Application.logMessageReceived-=Log;club.UI.CloseModal();s.ClearAssembly();s.progress=original;Time.timeScale=oldTime;club.FlightCamera.ReturnToBench(true);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;}
        void OnDestroy(){if(s)Restore();else Application.logMessageReceived-=Log;}
    }
}
#endif
