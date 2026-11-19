using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace JunkyardRocketClub.Editor
{
    // Orchestration files only supply the initial manual invite and collect evidence.
    // Every game command, blueprint, replay, clock and score travels through actual TLS.
    [InitializeOnLoad]public static class HeightCrossEditorCheck
    {
        [Serializable]public sealed class RunReport
        {
            public bool passed,host,phone;public int pid,frames;public string scenario,error,diagnostics;
            public List<string> checks=new List<string>();public List<RoundRow> rounds=new List<RoundRow>();public List<string> errors=new List<string>();
        }
        [Serializable]public sealed class RoundRow{public int round;public string run,scoreHash,replayHash;public double observedStartUtc;}
        [Serializable]public sealed class Bootstrap{public string invite;}
        static RunReport report;static string folder;static HeightWorkshop club;static bool running;
        static HeightCrossEditorCheck(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Cross.Armed",false)){SessionState.SetBool("JRC.Cross.Armed",false);EditorApplication.delayCall+=Run;}};}
        public static string Root
        {
            get{string project=Path.GetDirectoryName(Application.dataPath);int at=project.IndexOf("/Library/VP/",StringComparison.Ordinal);if(at>=0)project=project.Substring(0,at);return Path.GetFullPath(Path.Combine(project,"../Design/MultiplayerV34"));}
        }
        public static void Arm(bool host,string scenario,bool phone=false)
        {
            if(running)throw new InvalidOperationException("Stop previous play session first");
            folder=Path.Combine(Root,scenario);Directory.CreateDirectory(folder);if(host&&File.Exists(Path.Combine(folder,"invite.json")))File.Delete(Path.Combine(folder,"invite.json"));
            SessionState.SetBool("JRC.Cross.Host",host);SessionState.SetBool("JRC.Cross.Phone",phone);SessionState.SetString("JRC.Cross.Scenario",scenario);
            SessionState.SetBool("JRC.Cross.OldPreview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);if(EditorApplication.isPlaying){EditorApplication.delayCall+=Run;}else{HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Cross.Armed",true);EditorApplication.isPlaying=true;}
        }
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);}
        static async Task Until(Func<bool> done,string name,double seconds=40)
        {double end=EditorApplication.timeSinceStartup+seconds;while(!done()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name+" phase="+club?.Friends?.Network?.State?.phase+" failure="+club?.Friends?.Network?.Failure);await Task.Yield();}}
        static async Task Frames(int count=5){for(int i=0;i<count;i++){int f=Time.frameCount;do{await Task.Yield();}while(f==Time.frameCount);}}
        static async Task Tap(string name)
        {
            var root=club.UI.Document.rootVisualElement;var oldBackground=InputSystem.settings.backgroundBehavior;var oldEditor=InputSystem.settings.editorInputBehaviorInPlayMode;var paused=new List<InputDevice>();
            Mouse mouse=null;Touchscreen touch=null;
            try
            {
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                if(club.UI.Touch){touch=InputSystem.AddDevice<Touchscreen>("Cross editor touch");touch.MakeCurrent();}else{mouse=InputSystem.AddDevice<Mouse>("Cross editor mouse");mouse.MakeCurrent();}
                foreach(var d in InputSystem.devices.ToArray())if(d.enabled&&d!=mouse&&d!=touch){paused.Add(d);InputSystem.DisableDevice(d);}
                EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();await Frames(8);
                var button=root.Q<Button>(name);Check(button!=null&&button.enabledInHierarchy&&HeightWorkshopUI.Visible(button),"UI control available "+name);button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);await Frames(8);
                var picked=root.panel.Pick(button.worldBound.center);Check(picked==button||button.Contains(picked),"Native hit reaches "+name);bool clicked=false;Action observer=()=>clicked=true;button.clicked+=observer;var point=club.UI.ElementScreenPoint(button);
                if(touch!=null){InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Began,position=point,pressure=1});await Frames(3);InputSystem.QueueStateEvent(touch,new TouchState{touchId=1,phase=UnityEngine.InputSystem.TouchPhase.Ended,position=point});}
                else{InputSystem.QueueStateEvent(mouse,new MouseState{position=point});await Frames(2);InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});await Frames(3);InputSystem.QueueStateEvent(mouse,new MouseState{position=point});}
                await Frames(8);button.clicked-=observer;Check(clicked,"Native click delivered "+name);
            }
            finally{if(mouse!=null)InputSystem.RemoveDevice(mouse);if(touch!=null)InputSystem.RemoveDevice(touch);foreach(var d in paused)if(d.added)InputSystem.EnableDevice(d);InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldEditor;}
        }
        static void Capture(string name){var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,(report.host?"host-":"guest-")+name+".png"),t.EncodeToPNG());UnityEngine.Object.Destroy(t);}
        static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);}
        static async void Run()
        {
            running=true;report=new RunReport{host=SessionState.GetBool("JRC.Cross.Host",false),phone=SessionState.GetBool("JRC.Cross.Phone",false),scenario=SessionState.GetString("JRC.Cross.Scenario","manual"),pid=System.Diagnostics.Process.GetCurrentProcess().Id};
            folder=Path.Combine(Root,report.scenario);Directory.CreateDirectory(folder);Application.logMessageReceived+=Log;
            HeightLanDiscovery browser=null;WorkshopSession s=null;ClubProgress original=null;SavedDesign originalDesign=null;bool background=Application.runInBackground;int initialFrame=Time.frameCount;
            try
            {
                Application.runInBackground=true;await Until(()=>UnityEngine.Object.FindAnyObjectByType<HeightWorkshop>()?.Friends!=null,"Boot");club=UnityEngine.Object.FindAnyObjectByType<HeightWorkshop>();s=club.session;report.phone=club.UI.Touch;
                original=s.progress;originalDesign=s.CaptureDesign();s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"cross-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));s.SaveBlueprint();string save=JsonUtility.ToJson(s.progress.data),design=JsonUtility.ToJson(s.CaptureDesign());
                string inviteFile=Path.Combine(folder,"invite.json"),invite=null;
                bool discovery=report.scenario.Contains("discovery"),joinedThroughUI=false;
                if(!report.host)
                {
                    if(discovery)
                    {
                        browser=new HeightLanDiscovery(HeightLanSession.CompatibilitySignature(WorkshopAssets.Active.matchWorld));browser.Browse();
                        await Until(()=>{browser.Tick();return browser.Rooms.Any(o=>o.compatible&&o.name=="主 Editor");},"Native Bonjour discovery",90);
                        var found=browser.Rooms.First(o=>o.compatible&&o.name=="主 Editor");invite=found.Invite;Check(!File.Exists(inviteFile),"Room discovered through system DNS-SD without bootstrap invite file");
                        await Tap("friends-open");await Until(()=>club.UI.Document.rootVisualElement.Q<Button>("friends-room-"+found.roomId)!=null,"Discovered room appears in actual UI");await Frames(8);Capture("discovered-room-list");
                        await Tap("friends-room-"+found.roomId);await Until(()=>club.Friends.Network?.Connected==true,"Join discovered room through UI");joinedThroughUI=true;
                    }
                    else{await Until(()=>File.Exists(inviteFile),"Host invite",90);invite=JsonUtility.FromJson<Bootstrap>(File.ReadAllText(inviteFile)).invite;}
                }
                if(!joinedThroughUI)await club.Friends.Enter(report.host,invite,report.host?"主 Editor":"独立 Editor");var net=club.Friends.Network;await Until(()=>net.Connected,"TLS welcome");
                if(report.host&&!discovery)File.WriteAllText(inviteFile,JsonUtility.ToJson(new Bootstrap{invite=net.Invite}));if(!report.host){await net.SendCommand("confirm");await Until(()=>!net.CommandPending,"Confirm");}
                await Until(()=>net.State.members.Count==2&&net.State.members.All(m=>m.id==net.State.hostId||m.confirmed),"Both confirmed",90);Check(net.State.members.Select(m=>m.id).Distinct().Count()==2,"Distinct authenticated identities over LAN address");Capture("lobby");
                if(report.host)await net.SendCommand("start");
                for(int round=1;round<=3;round++)
                {
                    int expected=round;await Until(()=>net.State.phase==HeightMatchPhase.Building&&net.State.round==expected,"Shared building");Check(club.Friends.Editing,"Authority opens editor round "+round);
                    if(!report.host)club.Friends.SetFill(.4f);await club.Friends.Submit();await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Common flight");
                    var row=new RoundRow{round=round,run=net.State.runId,observedStartUtc=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000d};report.rounds.Add(row);
                    if(browser!=null&&round==1){await Until(()=>{browser.Tick();return browser.Rooms.All(o=>o.roomId!=net.State.roomId);},"Started room disappears from browser",10);Check(true,"Non-joinable room withdrawn from DNS-SD listing");}
                    Check(net.Replays.Count==2,"Both pure trajectories received "+round);row.replayHash=HeightMatchRules.Hash(string.Join("/",net.Replays.OrderBy(k=>k.Key).Select(k=>Convert.ToBase64String(HeightMatchReplayCodec.Encode(k.Value)))));
                    await Frames(12);Capture("flight-"+round);await Until(()=>net.State.phase==(round==3?HeightMatchPhase.Complete:HeightMatchPhase.Results),"Confirmed result");
                    row.scoreHash=HeightMatchRules.Hash(string.Join("/",net.State.members.OrderBy(m=>m.id).Select(m=>m.id+":"+m.roundScore+":"+m.roundPoints+":"+m.totalPoints+":"+m.totalHeight)));
                    Check(net.State.members.Sum(m=>m.totalPoints)==round*4,"Exactly-once confirmed points "+round);await Frames();Capture("results-"+round);
                    if(report.scenario.Contains("host-loss"))
                    {
                        if(report.host){club.Friends.Leave();Check(!club.Friends.Active,"Host exits to solo");}
                        else{int confirmed=net.State.members.Sum(m=>m.totalPoints);await Until(()=>net.State.phase==HeightMatchPhase.Closed,"Host loss bounded recovery",40);Check(net.State.members.Sum(m=>m.totalPoints)==confirmed,"Confirmed points survive lost host");Check(net.State.round==1,"No unconfirmed champion or next round after host loss");Capture("host-lost");}
                        break;
                    }
                    if(round<3)
                    {
                        if(!report.host&&round==1)
                        {
                            string id=net.ClientId;((ObserverTlsConnection)typeof(HeightLanSession).GetField("connection",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(net)).Dispose();
                            await Until(()=>!net.Connected,"Drop physical TCP connection");await Until(()=>net.Connected,"Resume",15);Check(net.ClientId==id,"Reconnection keeps original identity");
                        }
                        await Until(()=>!net.CommandPending,"Ready command barrier");await net.SendCommand("next");
                    }
                }
                report.diagnostics=net.Diagnostics;club.Friends.Leave();Check(JsonUtility.ToJson(s.progress.data)==save&&JsonUtility.ToJson(s.CaptureDesign())==design,"Solo gold/progression/blueprint restored exactly");
                report.frames=Time.frameCount-initialFrame;Check(report.frames>50,"Independent Editor actually advanced frames");
            }
            catch(Exception e){report.error=e.ToString();report.diagnostics=club?.Friends?.Network?.Diagnostics;}
            finally
            {
                browser?.Dispose();if(club?.Friends?.Active==true)club.Friends.Leave();if(s&&original!=null){s.ClearAssembly();s.progress=original;if(originalDesign?.saved==true)s.RestoreDesign(originalDesign);}
                Application.runInBackground=background;Application.logMessageReceived-=Log;report.passed=report.error==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,report.host?"host.json":"guest.json"),JsonUtility.ToJson(report,true));
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Cross.OldPreview",false));running=false;
                string other=Path.Combine(folder,report.host?"guest.json":"host.json");double until=EditorApplication.timeSinceStartup+45;while(!File.Exists(other)&&EditorApplication.timeSinceStartup<until)await Task.Yield();
                Debug.Log("CROSS EDITOR "+report.host+" passed="+report.passed+" "+report.error);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
