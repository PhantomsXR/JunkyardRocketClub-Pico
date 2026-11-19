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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightLanDevelopment
    {
        [Serializable] sealed class Report {public int players;public bool discoveryOnly;public bool passed,phone,playerBuild=false,cloudChanged=false;public string failure,hostDiagnostics,guestDiagnostics;public string scope="One Unity Editor, actual TLS loopback host and guest; native UI input";public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;static HeightWorkshop club;static VisualElement root;static Mouse mouse;static Touchscreen touch;static int pointer;static string folder;
        static HeightLanDevelopment(){EditorApplication.playModeStateChanged+=s=>
        {
            if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Match.LAN",false)){SessionState.SetBool("JRC.Match.LAN",false);EditorApplication.delayCall+=Run;}
            if(s==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Match.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Match.Preview",false));SessionState.SetBool("JRC.Match.Restore",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - LAN three rounds PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - LAN four players PC (no build)")]public static void Four()=>Start(false,4);
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - LAN three rounds Phone (no build)")]public static void Phone()=>Start(true);
        [MenuItem("Junkyard Rocket Club/Validation/Multiplayer - discovery UI Phone (no build)")]public static void DiscoveryPhone()=>Start(true,2,true);
        static void Start(bool phone,int players=2,bool discoveryOnly=false)
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Match.Preview",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Match.Restore",true);
            SessionState.SetBool("JRC.Match.DiscoveryOnly",discoveryOnly);SessionState.SetInt("JRC.Match.Players",players);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1334:1600,phone?750:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Match.LAN",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static void Check(bool okay,string text){if(!okay)throw new InvalidOperationException(text);report.checks.Add(text);}
        static async Task Until(Func<bool> done,string name,double timeout=25)
        {double end=EditorApplication.timeSinceStartup+timeout;while(!done()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name+" / "+club?.Friends?.Network?.Failure+" / "+club?.Friends?.Network?.State?.phase);await Task.Yield();}}
        static async Task Frames(int count=6){for(int i=0;i<count;i++){int frame=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==frame);}}
        static void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);}
        static async Task Tap(string id)
        {
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();if(mouse!=null)mouse.MakeCurrent();if(touch!=null)touch.MakeCurrent();
            await Frames();var button=root.Q<Button>(id);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Available "+id);
            var pick=root.panel.Pick(button.worldBound.center);Check(pick==button||button.Contains(pick),"Native pointer reaches "+id);
            Vector2 p=club.UI.ElementScreenPoint(button);bool clicked=false;Action observe=()=>clicked=true;button.clicked+=observe;
            if(touch!=null){pointer++;InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=UnityEngine.InputSystem.TouchPhase.Began,position=p,pressure=1});await Frames(3);InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=UnityEngine.InputSystem.TouchPhase.Ended,position=p});}
            else{InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Frames(2);InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Frames(3);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});}
            await Frames();button.clicked-=observe;Check(clicked,"Native click delivered "+id);
        }
        static void Capture(string name)
        {var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
        static async void Run()
        {
            report=new Report{discoveryOnly=SessionState.GetBool("JRC.Match.DiscoveryOnly",false),players=SessionState.GetInt("JRC.Match.Players",2)};Application.logMessageReceived+=Log;HeightLanSession guest=null,previewHost=null;var extras=new List<HeightLanSession>();ClubProgress original=null;SavedDesign originalDesign=null;WorkshopSession s=null;
            var devices=new List<InputDevice>();var oldBackground=InputSystem.settings.backgroundBehavior;var oldEditor=InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<HeightWorkshop>()?.Friends!=null,"Boot");club=UnityEngine.Object.FindAnyObjectByType<HeightWorkshop>();s=club.session;root=club.UI.Document.rootVisualElement;report.phone=club.UI.Touch;
                folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MultiplayerV36/UI/"+(report.players==4?"PC4":report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                original=s.progress;originalDesign=s.CaptureDesign();s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"jrc-lan-ui-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));s.SaveBlueprint();string saved=JsonUtility.ToJson(s.progress.data),design=JsonUtility.ToJson(s.CaptureDesign());
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                if(report.phone)touch=InputSystem.AddDevice<Touchscreen>("Friend match touch validation");else mouse=InputSystem.AddDevice<Mouse>("Friend match mouse validation");
                foreach(var d in InputSystem.devices.ToArray())if(d.enabled&&d!=touch&&d!=mouse){devices.Add(d);InputSystem.DisableDevice(d);}
                club.UI.Refresh();await Frames(15);
                previewHost=new GameObject("Live discoverable UI preview host").AddComponent<HeightLanSession>();previewHost.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await previewHost.Host("触屏验证房");await Until(()=>previewHost.Connected,"Preview host welcome");
                await Tap("friends-open");string previewId=previewHost.State.roomId;
                await Until(()=>root.Q<Button>("friends-room-"+previewId)!=null,"Discoverable room appears in native UI");await Frames(10);var discovered=root.Q<Button>("friends-room-"+previewId);discovered.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(discovered);await Frames();
                var viewport=discovered.GetFirstAncestorOfType<ScrollView>().contentViewport.worldBound;
                Check(discovered.worldBound.height>=64&&discovered.worldBound.yMin>=viewport.yMin-1&&discovered.worldBound.yMax<=viewport.yMax+1,"Complete discovered room card fits the scroll viewport");Capture("discovery-list");
                if(report.discoveryOnly)
                {
                    await Tap("friends-room-"+previewId);await Until(()=>club.Friends.Network?.Connected==true,"Phone joins discovered host");Check(club.Friends.Network.State.hostId==previewHost.ClientId,"Phone touch joins the actual advertised host through TLS");
                    await Tap("friends-rules");Check(club.UI.ModalOpen&&root.Q<Label>("modal-title").text.Contains("规则"),"Rules are accessible before confirming");await Tap("modal-close");
                    await Tap("friends-leave");await Tap("modal-confirm");Check(!club.Friends.Active&&JsonUtility.ToJson(s.progress.data)==saved,"Leaving discovered room restores solo save");return;
                }
                previewHost.Dispose();UnityEngine.Object.Destroy(previewHost.gameObject);previewHost=null;await Until(()=>root.Q<Button>("friends-room-"+previewId)==null,"Departed room removed from UI");
                await Tap("friends-entry-back");if(report.discoveryOnly){Check(JsonUtility.ToJson(s.progress.data)==saved,"Discovery-only UI does not change player save");return;}await Tap("friends-open");Capture("entry");await Tap("friends-host");await Until(()=>club.Friends.Network?.Connected==true,"Host welcome");
                var host=club.Friends.Network;guest=new GameObject("Actual TLS guest").AddComponent<HeightLanSession>();guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                var uri=new Uri(host.Invite);await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",uri.Port,uri.AbsolutePath.Trim('/')),"朋友二号");await Until(()=>guest.Connected&&host.State.members.Count==2,"Guest welcome");
                for(int extra=2;extra<report.players;extra++){var n=new GameObject("Actual TLS guest "+extra).AddComponent<HeightLanSession>();extras.Add(n);n.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await n.Join(HeightLanSession.MakeInvite("127.0.0.1",uri.Port,uri.AbsolutePath.Trim('/')),"朋友"+(extra+1));await Until(()=>n.Connected,"Additional guest welcome");await n.SendCommand("confirm");await Until(()=>!n.CommandPending,"Additional confirmation");}
                Check(host.ClientId!=guest.ClientId&&host.State.hostId==host.ClientId,"Host identity is reserved before guests join");
                await guest.SendCommand("confirm");await Until(()=>!guest.CommandPending&&host.State.members.Count==report.players&&host.State.members.All(m=>m.id==host.ClientId||m.confirmed),"Confirm");await Frames();Capture("lobby");await Tap("friends-primary");
                for(int round=1;round<=3;round++)
                {
                    int expected=round;await Until(()=>host.State.phase==HeightMatchPhase.Building&&host.State.round==expected&&guest.State.phase==HeightMatchPhase.Building&&guest.State.round==expected&&extras.All(g=>g.State.phase==HeightMatchPhase.Building&&g.State.round==expected),"Common build "+round);
                    Check(club.Friends.Editing&&s.BuildCost==39,"Round "+round+" opens editable retained design with 39 match gold");await Frames();
                    if(report.phone){var panel=root.Q("friends-panel").worldBound;var tray=root.Q("part-browser").worldBound;Check(!panel.Overlaps(tray),"Phone build panel leaves the material scroll tray uncovered "+round);Check(panel.width<root.resolvedStyle.width*.4f,"Phone build panel preserves the central rocket view "+round);}
                    Capture("build-"+round);
                    if(round==1)
                    {
                        var valid=s.CaptureDesign();Check(club.RemoveCore(PartKind.Nozzle),"Remove nozzle to exercise invalid submission feedback");club.UI.Refresh();await Frames();
                        Check(!root.Q<Button>("friends-primary").enabledInHierarchy&&HeightWorkshopUI.Visible(root.Q("friends-status"))&&!string.IsNullOrEmpty(root.Q<Label>("friends-status").text),"Invalid submission shows a visible reason instead of only a disabled button");
                        s.RestoreDesign(valid);club.UI.Refresh();await Frames();Check(root.Q<Button>("friends-primary").enabledInHierarchy,"Repairing the design restores submission");
                    }
                    await Tap("friends-primary");await Until(()=>!host.CommandPending&&club.Friends.Member.submitted,"Host submit");Check(!s.CanEdit,"Submission disables local edits before common freeze");
                    var other=HeightMatchRules.Starter(s.shop.catalog);other.fill=.4f;await guest.SendCommand("submit",other);for(int e=0;e<extras.Count;e++){var copy=other.Copy();copy.fill=.45f+e*.05f;await extras[e].SendCommand("submit",copy);}
                    await Until(()=>host.State.phase==HeightMatchPhase.Flying&&guest.State.phase==HeightMatchPhase.Flying&&extras.All(g=>g.State.phase==HeightMatchPhase.Flying),"Synchronized replay "+round);
                    Check(host.Replays.Count==report.players&&guest.Replays.Count==report.players&&extras.All(g=>g.Replays.Count==report.players),"Round "+round+" transfers all actual authority trajectories: host="+host.Replays.Count+" guest="+guest.Replays.Count+" hostError="+host.Failure+" guestError="+guest.Failure);
                    Check(host.Replays.All(p=>guest.Replays[p.Key].score==p.Value.score&&extras.All(g=>g.Replays[p.Key].score==p.Value.score)),"Round "+round+" clients agree on quantized peak");await Frames(25);Capture("flight-"+round);
                    await Until(()=>host.State.phase==(expected==3?HeightMatchPhase.Complete:HeightMatchPhase.Results)&&guest.State.phase==host.State.phase&&extras.All(g=>g.State.phase==host.State.phase),"Result "+round);
                    Check(host.State.members.All(p=>guest.State.members.First(g=>g.id==p.id).totalPoints==p.totalPoints&&extras.All(g=>g.State.members.First(m=>m.id==p.id).totalPoints==p.totalPoints)),"Round "+round+" confirms the same totals on both clients");await Frames();Capture("results-"+round);
                    if(round<3)
                    {
                        await Tap("friends-primary");await Until(()=>!host.CommandPending&&host.State.members.First(m=>m.id==host.ClientId).nextReady,"Next ready");await Frames(10);
                        Check(host.State.phase==HeightMatchPhase.Results&&!club.Friends.Editing&&!s.CanEdit,"Next-ready never starts editing early");
                        if(round==1)
                        {
                            ((ObserverTlsConnection)typeof(HeightLanSession).GetField("connection",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(guest)).Dispose();
                            await Until(()=>!guest.Connected,"Guest physical socket dropped");string id=guest.ClientId;await Until(()=>guest.Connected&&!guest.CommandPending,"Guest resumed",15);Check(guest.ClientId==id&&host.State.members.Count==report.players,"Resume reuses authenticated identity without duplicate player");
                        }
                        await guest.SendCommand("next");foreach(var n in extras)await n.SendCommand("next");
                    }
                }
                Check(host.State.round==3&&(report.players!=2||host.State.members.Sum(m=>m.totalPoints)==12),"Exactly three rounds use approved room points");
                await Tap("friends-primary");Check(!club.Friends.Active&&s.CanEdit,"Return restores solo workshop editing");
                Check(JsonUtility.ToJson(s.progress.data)==saved&&JsonUtility.ToJson(s.CaptureDesign())==design,"Friend match does not change solo gold, progression or blueprint");
                Check(HeightWorkshopUI.Visible(root.Q("top-bar"))&&HeightWorkshopUI.Visible(root.Q("bottom")),"Solo toolbar and actions restore after match");Capture("returned-solo");
            }
            catch(Exception e){report.failure=e.ToString();report.hostDiagnostics=club?.Friends?.Network?.Diagnostics;report.guestDiagnostics=guest?.Diagnostics;if(folder!=null)Capture("failure");}
            finally
            {
                foreach(var extra in extras){extra.Dispose();if(extra)UnityEngine.Object.Destroy(extra.gameObject);}
                if(previewHost){previewHost.Dispose();UnityEngine.Object.Destroy(previewHost.gameObject);}
                guest?.Dispose();if(guest)UnityEngine.Object.Destroy(guest.gameObject);if(club?.Friends?.Active==true)club.Friends.Leave();
                if(s&&original!=null){s.ClearAssembly();s.progress=original;if(originalDesign?.saved==true)s.RestoreDesign(originalDesign);}
                if(mouse!=null)InputSystem.RemoveDevice(mouse);if(touch!=null)InputSystem.RemoveDevice(touch);mouse=null;touch=null;
                foreach(var d in devices)if(d.added)InputSystem.EnableDevice(d);InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldEditor;
                Application.logMessageReceived-=Log;report.passed=report.failure==null&&report.errors.Count==0;
                if(folder!=null)File.WriteAllText(Path.Combine(folder,report.discoveryOnly?"discovery-ui.json":"lan-three-rounds.json"),JsonUtility.ToJson(report,true));
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);Debug.Log("MATCH LAN passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
