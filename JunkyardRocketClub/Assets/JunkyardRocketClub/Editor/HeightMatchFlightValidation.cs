#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]public static class HeightMatchFlightValidation
    {
        [Serializable]sealed class Report
        {
            public bool passed,phone,playerBuild=false;public string failure;
            public float physicsPeak,renderedPeak,maxAirborneTelemetryPoseDifference,maxWorldPoseError,initialWorldHeight,landingWorldHeight;
            public List<string> checks=new List<string>(),errors=new List<string>();
        }
        static Report report;static string folder;
        static HeightMatchFlightValidation(){EditorApplication.playModeStateChanged+=state=>
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Match.FlightProbe",false)){SessionState.SetBool("JRC.Match.FlightProbe",false);EditorApplication.delayCall+=Run;}
            if(state==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Match.FlightRestore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Match.FlightOldPreview",false));SessionState.SetBool("JRC.Match.FlightRestore",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - flight presentation PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - flight presentation Phone (no build)")]public static void Phone()=>Start(true);
        static void Start(bool phone)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Match.FlightOldPreview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Match.FlightRestore",true);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Match.FlightProbe",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static async Task Frames(int count=1)
        {for(int i=0;i<count;i++){int f=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==f);}}
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);}
        static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);}
        static void Capture(string name)
        {var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
        static async void Run()
        {
            report=new Report();Application.logMessageReceived+=Log;HeightMatchPresentation view=null;VisualElement ui=null;StyleEnum<Visibility> visible=default;
            try
            {
                WorkshopSession s=null;double deadline=EditorApplication.timeSinceStartup+20;
                while(!(s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>())||s.heightWorkshop?.UI==null){if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Boot");await Task.Yield();}
                await Frames(12);report.phone=s.rig.touch;folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MultiplayerV36/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                string save=JsonUtility.ToJson(s.progress.data),blueprint=JsonUtility.ToJson(s.CaptureDesign());
                var input=HeightMatchRules.Starter(s.shop.catalog);var clip=await HeightMatchSimulation.Run(input,s.shop.catalog,WorkshopAssets.Active.matchWorld,"flight-presentation-regression",CancellationToken.None);
                File.WriteAllText(Path.Combine(folder,"replay.json"),JsonUtility.ToJson(clip,true));
                var repeat=await HeightMatchSimulation.Run(input,s.shop.catalog,WorkshopAssets.Active.matchWorld,"flight-repeat",CancellationToken.None);
                Check(clip.score==repeat.score&&Mathf.Abs(clip.peak-repeat.peak)<.01f,"Physical scores and repeatability preserved");
                Check(clip.peak>20&&clip.events.Any(e=>e.kind=="APOGEE")&&clip.events.Any(e=>e.kind=="GROUND_CONTACT"),"Starter actually rises, reaches apogee and contacts ground");
                int rootIndex=Array.FindIndex(clip.tracks,t=>t.id=="root");report.physicsPeak=clip.peak;
                report.maxAirborneTelemetryPoseDifference=clip.frames.Where(f=>f.height>=0).Max(f=>Mathf.Abs(f.poses[rootIndex].position.y-f.height));
                // Telemetry clamps underground heights for UI; the authoritative pose must still be
                // exact while airborne, and preserve the actual final ground-contact position.
                Check(clip.frames.Where(f=>f.height>=0).All(f=>Mathf.Abs(f.poses[rootIndex].position.y-f.height)<.0001f),"Airborne root pose matches completed physics step rather than interpolated display transform");
                Check(clip.frames.Any(f=>f.waterThrust>0)&&clip.frames.Any(f=>f.gasThrust>0),"Replay records actual water and gas propulsion");
                Check(Mathf.Abs(clip.frames[0].poses[rootIndex].liquid-input.fill)<.001f&&clip.frames.Last().poses[rootIndex].liquid<.001f,"Recorded water visibly drains instead of an empty bottle throughout");
                var decoded=HeightMatchReplayCodec.Decode(HeightMatchReplayCodec.Encode(clip));Check(decoded.origin==clip.origin&&decoded.frames.Any(f=>f.waterThrust>0)&&decoded.frames[0].poses[rootIndex].liquid==clip.frames[0].poses[rootIndex].liquid,"Network codec preserves origin, liquid and propulsion");
                bool sourceEnabled=s.rig.view.enabled;var look=s.GetComponent<WorkshopLookDevelopment>();bool focus=look&&look.FlightFocus;
                ui=s.heightWorkshop.UI.Document.rootVisualElement;visible=ui.style.visibility;ui.style.visibility=Visibility.Hidden;
                view=new HeightMatchPresentation(s,new Dictionary<string,HeightMatchReplay>{{"own",decoded},{"friend",decoded}},"own");
                view.Render(0,false);await Frames();var actor=GameObject.Find("Recorded own root").transform;
                report.initialWorldHeight=actor.position.y;Check(Vector3.Distance(actor.position,clip.origin)<.0001f,"Countdown rocket starts at the actual launch pad without a floating origin");
                Check(UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l=>l.name=="Recorded water jet").All(l=>!l.enabled),"No water jet fires during countdown");
                double hold=EditorApplication.timeSinceStartup+.85;while(EditorApplication.timeSinceStartup<hold){view.Render(0,false);await Frames();}Capture("01-countdown-pad");
                float clock=0;bool waterShot=false,peakShot=false,fallShot=false,contactShot=false;float apogee=clip.events.First(e=>e.kind=="APOGEE").time,contact=clip.events.First(e=>e.kind=="GROUND_CONTACT").time;
                float maxRoot=actor.position.y;
                while(clock<clip.duration)
                {
                    view.Render(clock);await Frames();maxRoot=Mathf.Max(maxRoot,actor.position.y);
                    var a=clip.At(clock);int index=clip.frames.IndexOf(a);var b=clip.frames[Math.Min(index+1,clip.frames.Count-1)];float u=Mathf.InverseLerp(a.time,b.time,clock);
                    report.maxWorldPoseError=Mathf.Max(report.maxWorldPoseError,Vector3.Distance(actor.position,clip.origin+Vector3.Lerp(a.poses[rootIndex].position,b.poses[rootIndex].position,u)));
                    var vp=view.View.WorldToViewportPoint(actor.position);CheckFrame(vp);
                    if(!waterShot&&clock>.10f){Check(UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Any(l=>l.name=="Recorded water jet"&&l.enabled),"Water propulsion produces a visible bounded spray");Capture("02-powered-liftoff");waterShot=true;}
                    if(!peakShot&&clock>=apogee){Capture("03-apogee");peakShot=true;}
                    if(!fallShot&&clock>=apogee+1){Capture("04-descending");fallShot=true;}
                    if(!contactShot&&clock>=contact+.35f){Capture("05-ground-contact");contactShot=true;}
                    clock+=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.05f);
                }
                view.Render(clip.duration);await Frames();report.renderedPeak=maxRoot-clip.origin.y;report.landingWorldHeight=actor.position.y;
                Check(report.maxWorldPoseError<.0001f,"Every displayed airborne/falling metre matches the replay, without height compression");
                Check(Mathf.Abs(report.renderedPeak-report.physicsPeak)<.15f,"Visible flight peak agrees with physical peak within sampling tolerance");
                Check(Vector3.Distance(actor.position,clip.origin+clip.frames.Last().poses[rootIndex].position)<.0001f&&actor.position.y<clip.origin.y-.4f,"Landing reaches recorded ground level instead of hovering above the lake");Capture("06-settled");
                Check(UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l=>l.name=="Recorded water jet").All(l=>!l.enabled),"Propulsion stops after flight/contact");
                view.Follow("me");for(int i=0;i<20;i++){view.Render(apogee);await Frames();}var ownVP=view.View.WorldToViewportPoint(actor.position);Check(ownVP.z>0&&ownVP.x>.15f&&ownVP.x<.85f&&ownVP.y>.15f&&ownVP.y<.85f,"Follow-self frames the real rocket at full world height");Capture("07-follow-self");
                view.Dispose();view=null;await Frames();Check(s.rig.view.enabled==sourceEnabled&&(!look||look.FlightFocus==focus),"Source camera and depth-of-field mode restored");
                Check(!GameObject.Find("Friend flight · presentation only")&&!GameObject.Find("Friend spectator camera"),"Temporary flight actors and camera disposed");
                Check(JsonUtility.ToJson(s.progress.data)==save&&JsonUtility.ToJson(s.CaptureDesign())==blueprint,"Flight playback preserves solo save, gold and blueprint");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                view?.Dispose();if(ui!=null)ui.style.visibility=visible;Application.logMessageReceived-=Log;report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0;
                if(folder!=null)File.WriteAllText(Path.Combine(folder,"flight-presentation.json"),JsonUtility.ToJson(report,true));
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);Debug.Log("MATCH FLIGHT passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);EditorApplication.isPlaying=false;
            }
        }
        static void CheckFrame(Vector3 vp)
        {if(vp.z<=0||vp.x<.04f||vp.x>.96f||vp.y<.04f||vp.y>.96f)throw new InvalidOperationException("Rocket escaped spectator viewport "+vp);}
    }
}
#endif
