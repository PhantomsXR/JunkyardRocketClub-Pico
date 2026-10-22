#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace JunkyardRocketClub
{
    [DefaultExecutionOrder(200)]
    public sealed class WorkshopFlightFeedbackValidation:MonoBehaviour
    {
        [Serializable] public sealed class RunReport
        {public bool passed;public string error;public List<string> checks=new List<string>();public List<Trial> trials=new List<Trial>();public List<string> runtimeErrors=new List<string>();public float mixPeak;public int frames;}
        [Serializable] public sealed class Trial
        {public string liquid,viewFailure;public float peak,impactSpeed;public List<WorkshopFlightFeedback.Cue> cues;public float audioPeak;public bool firstLaunchVisible;public int visibleFrames;public float maxJetLength;}
        public bool Done {get;private set;}
        const string Folder="Builds/Validation/FlightFeedback";
        RunReport result=new RunReport();WorkshopSession s;ClubProgress original;WorkshopFlightFeedback fx;WorkshopMobileController phone;
        float oldTime,oldVolume;int startFrame;Mouse mouse,oldMouse;InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        readonly float[] output=new float[1024];Trial active;readonly HashSet<string> captured=new HashSet<string>();
        public void Begin(){startFrame=Time.frameCount;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Check(bool value,string description){if(!value)throw new Exception(description);result.checks.Add(description);}
        void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(message);}
        IEnumerator Driver()
        {
            yield return null;s=FindAnyObjectByType<WorkshopSession>();original=s.progress;oldTime=Time.timeScale;oldVolume=s.feedback.soundVolume;
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;oldMouse=Mouse.current;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                var it=stack.Peek();object current=null;bool more=false;
                try{more=it.MoveNext();if(more)current=it.Current;}catch(Exception e){result.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(current is IEnumerator nested){stack.Push(nested);continue;}yield return current;
            }
            if(s.phase==SessionPhase.Flying){s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;}
            s.feedback.ClearWaterJet();fx?.ResetEffects();phone?.CancelPointer();s.progress=original;s.feedback.soundVolume=oldVolume;Time.timeScale=oldTime;
            if(mouse!=null)InputSystem.RemoveDevice(mouse);if(oldMouse!=null)oldMouse.MakeCurrent();InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
            Application.logMessageReceived-=Log;result.frames=Time.frameCount-startFrame;result.passed=result.error==null&&result.runtimeErrors.Count==0;
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/editor-flight-feedback.json",JsonUtility.ToJson(result,true));Done=true;
        }
        WorkshopPart Add(string prefix)
        {var d=s.shop.catalog.First(x=>x.id.StartsWith(prefix));var p=WorkshopPart.Spawn(d,s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Install "+d.id);return p;}
        IEnumerator Wait(Func<bool> condition,float limit=18)
        {float until=Time.realtimeSinceStartup+limit;while(!condition()&&Time.realtimeSinceStartup<until)yield return null;Check(condition(),"Flight phase completed within timeout");}
        void Capture(string name)
        {var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Folder+"/"+name+".png",texture.EncodeToPNG());Destroy(texture);}
        void Update()
        {
            if(!s||Done)return;
            AudioListener.GetOutputData(output,0);float peak=0;foreach(var value in output)peak=Mathf.Max(peak,Mathf.Abs(value));result.mixPeak=Mathf.Max(result.mixPeak,peak);if(active!=null)active.audioPeak=Mathf.Max(active.audioPeak,peak);
        }
        void LateUpdate()
        {
            if(active==null||!s||!fx||s.phase!=SessionPhase.Flying)return;
            var vp=s.rig.view.WorldToViewportPoint(s.bottle.transform.position);
            if(!(vp.z>0&&vp.x>.03f&&vp.x<.97f&&vp.y>.03f&&vp.y<.97f)&&active.viewFailure==null)active.viewFailure="Rocket left rendered viewport at "+vp;
            active.visibleFrames++;active.maxJetLength=Mathf.Max(active.maxJetLength,fx.JetLength);
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);string path=Path.GetFullPath(Folder+"/isolated-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;Time.timeScale=1;s.feedback.soundVolume=.7f;
            fx=s.feedback.Flight;phone=s.GetComponent<WorkshopMobileController>();Check(fx&&phone,"Actual Editor phone-preview flight presentation is active");
            Add("01");Add("03");Add("06");Add("04");Add("04");Add("04");
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse=InputSystem.AddDevice<Mouse>("Flight feedback launch test");mouse.MakeCurrent();
            foreach(string liquid in new[]{"cola","water","soda"})
            {
                active=new Trial{liquid=liquid};result.trials.Add(active);captured.Clear();s.liquid=WorkshopAssets.Active.liquids.First(x=>x.id==liquid);s.fill=.3f;s.launchPower=.55f;s.launchAngle=liquid=="soda"?5:0;
                if(liquid=="cola")
                {
                    phone.SetView(PhoneView.Workbench,true);yield return new WaitForSecondsRealtime(.25f);
                    var button=s.GetComponent<WorkshopFlow>().primary;Vector2 screen=s.rig.view.WorldToScreenPoint(button.transform.position);
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=screen,buttons=1});yield return new WaitForSecondsRealtime(.08f);InputSystem.QueueStateEvent(mouse,new MouseState{position=screen});
                    yield return Wait(()=>s.phase!=SessionPhase.Build);Check(s.phase==SessionPhase.Mounted||s.phase==SessionPhase.Countdown,"Real mouse press on physical launch key starts trial");
                }
                else s.QuickLaunch();
                yield return Wait(()=>s.phase==SessionPhase.Countdown);yield return new WaitForSeconds(.8f);
                Check(phone.CurrentView==PhoneView.Flight,"Countdown frames the pad before liftoff");
                yield return Wait(()=>s.phase==SessionPhase.Flying);
                var vp=s.rig.view.WorldToViewportPoint(s.bottle.transform.position);active.firstLaunchVisible=vp.z>0&&vp.x>.05f&&vp.x<.95f&&vp.y>.05f&&vp.y<.95f;
                Check(active.firstLaunchVisible,"Rocket is visible at first powered frame for "+liquid);
                float until=Time.realtimeSinceStartup+18;
                while(s.phase==SessionPhase.Flying&&Time.realtimeSinceStartup<until)
                {
                    if(fx.LastStage!=""&&captured.Add(fx.LastStage))
                    {string stage=fx.LastStage;yield return new WaitForSeconds(.055f);yield return new WaitForEndOfFrame();Capture(liquid+"-"+stage.ToLowerInvariant());}
                    CheckNoTrail();yield return null;
                }
                Check(s.phase==SessionPhase.Result&&s.LastReport.landed,liquid+" performs actual PhysX landing");
                yield return new WaitForSeconds(.055f);yield return new WaitForEndOfFrame();Capture(liquid+"-landed");
                Check(phone.CurrentView==PhoneView.Flight,"Landing stays visible before terminal transition");
                active.cues=new List<WorkshopFlightFeedback.Cue>(fx.cues);active.peak=s.LastReport.peak;active.impactSpeed=s.LastReport.landingSpeed;
                foreach(var kind in new[]{"LIFTOFF","PROPULSION_ENDED","APOGEE","LANDED"})Check(fx.cues.Count(c=>c.kind==kind)==1,kind+" has exactly one synchronized sound/visual cue for "+liquid);
                Check(fx.cues.Select(c=>c.kind).SequenceEqual(new[]{"LIFTOFF","PROPULSION_ENDED","APOGEE","LANDED"}),"Four feedback stages follow real flight order");
                Check(fx.CueVisible&&fx.BurstParticles>0,"Actual contact produces visible caption and splash");
                Check(active.visibleFrames>60&&active.viewFailure==null,"Rocket remains in view throughout ascent and descent for "+liquid+": "+active.viewFailure);
                Check(active.maxJetLength>.3f&&active.maxJetLength<=.86f,"Visible pressure core is bounded to the nozzle for "+liquid);
                Check(active.audioPeak>.002f,"AudioListener receives actual non-silent mixed output for "+liquid);
                yield return new WaitForSecondsRealtime(1.3f);Check(phone.CurrentView==PhoneView.Terminal,"Results transition follows the landing hold");
                Check(fx.ThrustGain<.001f&&fx.AirGain<.001f&&!fx.JetVisible,"Flight loops and jet core stop after landing");
                s.Retry(null,false);yield return Wait(()=>!s.IsTransferring);yield return null;
                Check(!fx.CueVisible&&fx.BurstParticles==0&&fx.ThrustGain==0&&fx.AirGain==0,"Retry clears old caption particles and loops");active=null;
            }
            // Muting is verified against the actual sources, not only an exposed setting.
            s.feedback.soundVolume=0;s.fill=0;s.launchPower=.45f;s.launchAngle=0;s.QuickLaunch();yield return Wait(()=>s.phase==SessionPhase.Flying);
            yield return new WaitForSeconds(.3f);
            Check(fx.GetComponentsInChildren<AudioSource>().All(x=>x.volume<.001f),"Flight sources obey zero sound volume");
            AudioListener.GetOutputData(output,0);Check(output.All(x=>Mathf.Abs(x)<.0001f),"Mute produces silence at the actual AudioListener output");
            var droplets=s.feedback.GetComponentsInChildren<ParticleSystem>().First(x=>x.name=="Water jet droplets");Check(droplets.particleCount==0&&!fx.JetVisible,"Dry launch never invents liquid spray");
            yield return Wait(()=>s.phase==SessionPhase.Result);s.Retry(null,false);yield return Wait(()=>!s.IsTransferring);
            Check(result.mixPeak<.98f,"Actual Editor mixed output retains clipping headroom");
        }
        bool checkedTrail;
        void CheckNoTrail(){if(checkedTrail)return;Check(!s.bottle.GetComponent<TrailRenderer>(),"No opaque full-flight ribbon was reintroduced");checkedTrail=true;}
    }
}
#endif
