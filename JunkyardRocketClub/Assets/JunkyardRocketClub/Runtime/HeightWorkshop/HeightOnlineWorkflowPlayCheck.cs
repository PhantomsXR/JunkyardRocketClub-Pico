#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class HeightOnlineWorkflowPlayCheck:MonoBehaviour
    {
        [Serializable] sealed class Outcome {public bool passed;public string failure;public List<string> checks=new List<string>();}
        WorkshopSession s;HeightWorkshop club;HeightWorkshopUI ui;VisualElement root;
        Mouse mouse;Touchscreen touch;int finger;string folder,profile;float scale;readonly Outcome result=new Outcome();
        Func<string,Task<bool>> verify;InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;bool inputChanged;readonly List<InputDevice> pausedDevices=new List<InputDevice>();
        public void Begin(Func<string,Task<bool>> verifier){verify=verifier;Run();}
        void Check(bool okay,string text){if(!okay)throw new InvalidOperationException(text);result.checks.Add(text);Save();}
        void Save(){if(folder!=null)File.WriteAllText(Path.Combine(folder,"workflow.json"),JsonUtility.ToJson(result,true));}
        async Task Wait(Func<bool> ready,string text,int milliseconds=30000)
        {float until=Time.realtimeSinceStartup+milliseconds/1000f;while(!ready()&&Time.realtimeSinceStartup<until)await Task.Delay(30);Check(ready(),text);}
        async Task Capture(string name){await Task.Delay(150);ScreenCapture.CaptureScreenshot(Path.Combine(folder,name+".png"));await Task.Delay(200);}
        async Task Tap(string id)
        {
            var button=root.Q<Button>(id);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Available action: "+id);
            button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);await Task.Delay(160);
            var point=button.worldBound.center;var pick=root.panel.Pick(point);Check(pick==button||button.Contains(pick),"Pointer reaches "+id);
            UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            Vector2 pixel=new Vector2(point.x/root.resolvedStyle.width*Screen.width,Screen.height-point.y/root.resolvedStyle.height*Screen.height);
            if(touch!=null){touch.MakeCurrent();finger++;InputSystem.QueueStateEvent(touch,new TouchState{touchId=finger,phase=TouchPhase.Began,position=pixel,pressure=1});}
            else{mouse.MakeCurrent();InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel});await Task.Delay(50);InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel,buttons=1});}
            await Task.Delay(80);
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=finger,phase=TouchPhase.Ended,position=pixel});else InputSystem.QueueStateEvent(mouse,new MouseState{position=pixel});
            await Task.Delay(180);
        }
        void Fits(string name)
        {
            var box=root.Q("modal-dialog").worldBound;var safe=root.Q("height-hud").worldBound;
            Check(box.xMin>=safe.xMin-1&&box.xMax<=safe.xMax+1&&box.yMin>=safe.yMin-1&&box.yMax<=safe.yMax+1,name+" fits safe area");
            foreach(var id in new[]{"ranking-account","ranking-close","ranking-join"})
            {var b=root.Q(id);if(b==null||!HeightWorkshopUI.Visible(b))continue;Check(b.worldBound.xMin>=box.xMin-1&&b.worldBound.xMax<=box.xMax+1&&b.worldBound.yMin>=box.yMin-1&&b.worldBound.yMax<=box.yMax+1,id+" fits panel");if(ui.Touch)Check(b.worldBound.height>=43.5f,id+" has 44pt touch target");}
        }
        async void Run()
        {
            try
            {
                await Task.Delay(150);s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;ui=club.UI;root=ui.Document.rootVisualElement;scale=Time.timeScale;
                folder=Path.GetFullPath("../Design/LeaderboardV26/"+(ui.Touch?"Phone":"PC"));Directory.CreateDirectory(folder);
                background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;inputChanged=true;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                if(ui.Touch){touch=InputSystem.AddDevice<Touchscreen>();touch.MakeCurrent();ui.EditorSafeArea=new Rect(70,22,Screen.width-140,Screen.height-42);}else{mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();}
                foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=mouse&&device!=touch){pausedDevices.Add(device);InputSystem.DisableDevice(device);}
                await club.Rankings.Source.EnsureReadyAsync();var auth=AuthenticationService.Instance;profile=auth.Profile;
                auth.SignOut();auth.SwitchProfile("jrc-flow-"+(ui.Touch?"m":"p")+Guid.NewGuid().ToString("N").Substring(0,8));club.Rankings.ReconnectSource();
                var source=club.Rankings.Source;await source.EnsureReadyAsync();var free=s.progress;var owned=free.data.owned.ToArray();int coins=free.data.coins;var design=s.CaptureDesign();
                await Tap("ranking-open");await Wait(()=>root.Q<Button>("ranking-join")?.enabledInHierarchy==true,"Real cloud challenge becomes joinable");await Task.Delay(200);Fits("Real board");await Capture("online-board");
                await Tap("ranking-account");await Wait(()=>root.Q<Button>("ranking-account-receive")?.enabledInHierarchy==true,"Real account panel is available");await Capture("account");
                await Tap("modal-close");await Wait(()=>root.Q<Button>("ranking-join")?.enabledInHierarchy==true,"Returns from account to leaderboard");
                await Tap("ranking-join");Check(club.Rankings.Participating&&s.progress!=free,"Native UI joins an isolated standard challenge");
                Check(s.BuildCost<=60&&club.PreparedPressure<=48&&s.gasId=="air","Standard challenge reference obeys server rules");
                Check(root.Q("part-F03")==null&&root.Q("part-F01")!=null,"Challenge palette does not expose unavailable materials");
                await Capture("challenge-bench");club.Advance();club.Advance();
                await Wait(()=>club.Step==HeightStep.Launch&&s.phase==SessionPhase.Mounted,"Actual mount locks the frozen blueprint with Cloud Code");
                Time.timeScale=5;club.Advance();await Wait(()=>s.phase==SessionPhase.Result,"Actual client flight reaches settlement",45000);Time.timeScale=1;
                string flight=s.LastReport.flightId;
                await Wait(()=>source.TryGetReceipt(flight,out var r)&&r.state==HeightRankingReceiptState.Pending,"Settlement automatically submits one pending run");
                await Wait(()=>HeightWorkshopUI.Visible(root.Q("result-ranking")),"Pending verification is visible in the result");await Task.Delay(80);var resultBounds=root.Q("result-panel").worldBound;var hudBounds=root.Q("height-hud").worldBound;Check(resultBounds.xMin>=hudBounds.xMin-1&&resultBounds.xMax<=hudBounds.xMax+1,"Result entrance keeps horizontal centering: "+resultBounds+" within "+hudBounds);await Capture("pending-result");
                var challenge=club.Rankings.Challenge;var ticket=await source.PrepareAsync(s.LastReport,challenge,HeightRankingPeriod.Weekly);float localPeak=s.LastReport.peak;
                club.Rankings.Leave();Check(!club.Rankings.Participating&&s.progress==free,"Leaving challenge restores the original career instance");
                Check(coins==free.data.coins&&owned.SequenceEqual(free.data.owned),"Ranked loans and rewards never modify career money or inventory");
                Check(JsonUtility.ToJson(s.CaptureDesign())==JsonUtility.ToJson(design),"Original free-workshop blueprint is restored exactly");
                Check(await verify(ticket.runId),"Trusted worker verifies the actual UI flight twice");
                var board=await source.ReadAsync(HeightRankingPeriod.Weekly,HeightRankingRange.AroundPlayer,CancellationToken.None);
                Check(board.self!=null&&board.self.verified&&Mathf.Abs(board.self.height-localPeak)<=.1f,"Real UI flight appears as canonical self score");
                await Tap("ranking-open");await Wait(()=>root.Q("ranking-entry-1")!=null,"Verified records render from real backend");await Task.Delay(200);Fits("Verified board");await Capture("verified-board");await Tap("ranking-close");result.passed=true;
            }
            catch(Exception e){result.failure=e.GetType().Name+": "+e.Message+"\n"+e.StackTrace;Debug.LogError("ONLINE WORKFLOW FAILED "+result.failure);await Capture("failure");}
            finally
            {
                if(club&&club.Rankings.Participating)club.Rankings.Leave();
                if(profile!=null){try{AuthenticationService.Instance.SignOut();AuthenticationService.Instance.SwitchProfile(profile);await AuthenticationService.Instance.SignInAnonymouslyAsync();club.Rankings.ReconnectSource();}catch{result.passed=false;result.failure="Original profile restore failed";}}
                if(ui){ui.CloseModal();ui.EditorSafeArea=null;}Time.timeScale=scale;foreach(var device in pausedDevices)if(device.added)InputSystem.EnableDevice(device);if(inputChanged){InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;}if(mouse!=null)InputSystem.RemoveDevice(mouse);if(touch!=null)InputSystem.RemoveDevice(touch);
                Save();Debug.Log("ONLINE WORKFLOW DONE passed="+result.passed+" checks="+result.checks.Count);UnityEditor.EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
