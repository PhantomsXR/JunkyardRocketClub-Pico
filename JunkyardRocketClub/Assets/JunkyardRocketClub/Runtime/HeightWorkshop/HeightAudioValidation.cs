#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class HeightAudioValidation:MonoBehaviour
    {
        [Serializable] sealed class Report
        {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();public List<WorkshopFlightFeedback.Cue> cues=new List<WorkshopFlightFeedback.Cue>();public float mixPeak,mutePeak,maxWaterGain,maxGasGain;public int audibleFrames;}
        readonly Report result=new Report();WorkshopSession s;HeightWorkshop club;ClubProgress original;VisualElement root;string folder;
        float oldTime,oldVolume;Mouse mouse;Touchscreen touch;int pointer;bool muteProbe,restored;readonly float[] samples=new float[2048];
        readonly List<InputDevice> paused=new List<InputDevice>();InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        WorkshopFlightFeedback FX=>s.feedback.Flight;
        RocketFlight Model=>(RocketFlight)typeof(WorkshopSession).GetField("flight",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s);
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(message);}
        void Check(bool value,string message){if(!value)throw new Exception(message);result.checks.Add(message);}
        IEnumerator Frames(int n=6){club.UI.Refresh();for(int i=0;i<n;i++)yield return null;yield return new WaitForEndOfFrame();}
        IEnumerator Wait(Func<bool> value,string message,float seconds=25){float until=Time.realtimeSinceStartup+seconds;while(!value()&&Time.realtimeSinceStartup<until)yield return null;Check(value(),message);}
        void Update()
        {
            if(!s)return;AudioListener.GetOutputData(samples,0);float peak=0;foreach(float value in samples)peak=Mathf.Max(peak,Mathf.Abs(value));
            if(muteProbe)result.mutePeak=Mathf.Max(result.mutePeak,peak);else {result.mixPeak=Mathf.Max(result.mixPeak,peak);if(peak>.0001f)result.audibleFrames++;}
            result.maxWaterGain=Mathf.Max(result.maxWaterGain,FX.ThrustGain);result.maxGasGain=Mathf.Max(result.maxGasGain,FX.GasGain);
        }
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Native audio action available: "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Frames();var point=club.UI.ButtonScreenPoint(name);
            if(touch!=null){pointer++;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Began,position=point,pressure=1});yield return null;yield return null;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=Phase.Ended,position=point});}
            else{InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});yield return null;yield return null;InputSystem.QueueStateEvent(mouse,new MouseState{position=point});}
            yield return Frames();
        }
        void Core(string id="B02")
        {
            s.ClearAssembly();s.phase=SessionPhase.Build;s.fill=.3f;s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");
            Check(club.Install(D(id),1)&&club.Install(D("P01"),1)&&club.Install(D("F01"),3),"Prepare physical "+id+" rocket");club.UI.CancelSelection();
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id==id);
        IEnumerator Launch(float pressure=48)
        {
            club.Advance();club.SetFill(.3f);club.SetPressure(pressure);Check(club.CanMount,"Rocket is ready");
            club.Advance();yield return Wait(()=>!s.IsTransferring,"Pad transfer completes",8);club.Advance();yield return Wait(()=>s.phase==SessionPhase.Flying||s.phase==SessionPhase.Result,"Launch resolves",8);
        }
        IEnumerator Finish()
        {yield return Wait(()=>s.phase==SessionPhase.Result,"Real physics reaches a result");yield return Wait(()=>club.FlightCamera.ResultsReady,"Contact and camera return complete",8);result.cues.AddRange(FX.cues);yield return Frames();}
        IEnumerator Run()
        {
            yield return Frames();
            foreach(string key in new[]{"tap","snap","snap-paper","snap-metal","launch","land","water","burst","stage","separate"})
            {
                string before=null;bool valid=true;for(int i=0;i<9;i++){var clip=s.feedback.AudioVariation(key);valid&=clip&&clip.name!=before&&clip.channels==1;before=clip.name;}Check(valid,"Non-repeating mono variation: "+key);
            }
            yield return new WaitForSecondsRealtime(.15f);int count=s.feedback.AudioEventCount;yield return Tap("settings-open");
            Check(club.UI.ModalOpen&&s.feedback.AudioEventCount==count+1&&s.feedback.LastAudioClip.StartsWith("tap"),"Actual screen button emits one quiet UI cue");
            yield return Tap("modal-close");Core();yield return Frames();
            s.feedback.AssemblyAudio(D("F01"),s.buildPosition);Check(s.feedback.LastAudioClip.StartsWith("snap-paper"),"Cardboard assembly has a paper sound");
            yield return new WaitForSecondsRealtime(.1f);s.feedback.AssemblyAudio(D("J04"),s.buildPosition);Check(s.feedback.LastAudioClip.StartsWith("snap-metal"),"Connector assembly has a metal sound");
            yield return Launch();yield return Wait(()=>FX.ThrustGain>.02f,"Water propulsion layer follows real thrust",2);
            Check(FX.AmbienceGain<.8f,"Launch foreground ducks the outdoor bed");
            yield return Wait(()=>FX.GasGain>.005f,"Air phase has a separate pressure-air layer",3);
            yield return Finish();
            Check(FX.cues.Count(c=>c.kind=="LIFTOFF")==1&&FX.cues.Any(c=>c.kind=="PROPULSION_ENDED")&&FX.cues.Any(c=>c.kind=="APOGEE")&&FX.cues.Any(c=>c.kind=="LANDED"),"Dry flight has actual liftoff, exhaust, apogee and contact cues");
            var ground=s.LastReport.events.First(e=>e.kind=="GROUND_CONTACT");
            var impact=FX.cues.First(e=>e.kind=="LANDED");Check(Mathf.Abs(impact.time-(FX.cues.First(c=>c.kind=="LIFTOFF").time+ground.time))<.35f,"Ground sound belongs to contact rather than a delayed result card");
            s.Retry();yield return Frames();Check(!FX.PropulsionAudioPlaying,"Retry clears the propulsion loops");
            Core();string joint;
            Check(club.Build.Add(D("J04"),"root",1),"Add delayed stage");joint=club.Build.Nodes.Last().instanceId;
            Check(club.Build.Add(D("B02"),joint+"/upper",1),"Add upper bottle");string upper=club.Build.Nodes.Last().instanceId;
            Check(club.Build.Add(D("P01"),upper+"/bottom",1),"Add upper nozzle");Check(club.Build.SetTiming(joint,1.25f,3f,true),"Schedule real delayed ignition");
            yield return Launch(42);yield return Wait(()=>FX.cues.Any(c=>c.kind=="STAGE_STARTED"),"Real upper stage emits its own ignition cue",5);yield return Frames();
            Check(FX.cues.Count(c=>c.kind=="LIFTOFF")==1&&FX.cues.Any(c=>c.kind=="STAGE_STARTED"&&c.clip.StartsWith("stage")),"Stage start preserves the flight cue history");
            yield return Wait(()=>FX.PropulsionAudioPlaying&&s.LiveThrust,"Propulsion restarts after the delayed stage",2);
            yield return Wait(()=>FX.cues.Any(c=>c.kind=="AUTO_SEPARATED"),"Automatic separation has its own latch/air sound",5);
            var body=s.bottle.body;body.position=new Vector3(2,1.3f,23);s.bottle.transform.position=body.position;body.rotation=Quaternion.Euler(72,0,20);body.linearVelocity=Vector3.down*5;Model.StopThrustAtContact();Physics.SyncTransforms();
            yield return Wait(()=>s.CurrentReport.WaterLanding,"Actual rocket contacts the lake",4);yield return Finish();
            Check(FX.cues.Any(c=>c.kind=="WATER_CONTACT"&&c.clip.StartsWith("water"))&&!FX.cues.Any(c=>c.kind=="WATER_CONTACT"&&c.clip=="vent"),"Lake impact uses a splash and droplet tail");
            Check(!FX.cues.Any(c=>c.kind=="LANDED"),"Water contact does not add a dry ground thud");s.Retry();yield return Frames();Core("B01");
            yield return Launch(s.Evaluate().strength*1.28f);yield return Finish();
            Check(FX.cues.Any(c=>c.kind=="BOTTLE_BURST"&&c.clip.StartsWith("burst")),"Pressure failure has a dedicated PET crack and air release");
            s.feedback.soundVolume=0;FX.ResetEffects();s.feedback.StopAudio();yield return new WaitForSecondsRealtime(.25f);muteProbe=true;
            yield return Tap("result-modify");s.feedback.Play("tap",s.buildPosition);s.feedback.Play("record",s.buildPosition);yield return new WaitForSecondsRealtime(.3f);muteProbe=false;
            Check(result.mutePeak<.00001f,"Master mute reaches silence including ambience and UI");s.feedback.soundVolume=oldVolume;
            Check(result.audibleFrames>20&&result.mixPeak>.01f&&result.mixPeak<.95f,"Sampled Unity listener mix is audible with clipping headroom");
            Check(s.feedback.ActiveFeedbackVoices<=7,"Feedback uses the fixed voice pool");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;original=s.progress;oldTime=Time.timeScale;oldVolume=s.feedback.soundVolume;root=club.UI.Document.rootVisualElement;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/AudioV18/"+(club.UI.Touch?"Phone":"PC")));Directory.CreateDirectory(folder);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-audio-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.ReloadFlightReports();Time.timeScale=1;s.feedback.soundVolume=.7f;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(club.UI.Touch)touch=InputSystem.AddDevice<Touchscreen>("Audio native touch");else mouse=InputSystem.AddDevice<Mouse>("Audio native mouse");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            Restore();result.passed=result.failure==null&&result.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(result,true));
            Debug.Log("AUDIO POLISH "+(result.passed?"PASS":"FAIL")+" "+result.checks.Count+" / "+result.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore()
        {
            if(restored)return;restored=true;Application.logMessageReceived-=Log;
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);foreach(var d in paused)if(d.added)InputSystem.EnableDevice(d);
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
            if(s){FX.ResetEffects();s.feedback.StopAudio();club.UI.CloseModal();s.ClearAssembly();s.progress=original;s.feedback.soundVolume=oldVolume;Time.timeScale=oldTime;club.FlightCamera.ReturnToBench(true);}
        }
        void OnDestroy(){if(s)Restore();else Application.logMessageReceived-=Log;}
    }
}
#endif
