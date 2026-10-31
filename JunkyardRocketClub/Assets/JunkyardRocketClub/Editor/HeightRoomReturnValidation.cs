#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]public static class HeightRoomReturnValidation
    {
        [Serializable]sealed class Report{public bool passed,phone,build=false;public string stage,failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;static string folder;static HeightWorkshop club;static bool running;
        static HeightRoomReturnValidation(){EditorApplication.playModeStateChanged+=p=>
        {if(p==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Return.Armed",false)){SessionState.SetBool("JRC.Return.Armed",false);EditorApplication.delayCall+=Run;}
         if(p==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Return.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Return.OldPhone",false));SessionState.SetBool("JRC.Return.Restore",false);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Return to room PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Return to room Phone (no build)")]public static void Phone()=>Start(true);
        static void Start(bool phone)
        {
            if(EditorApplication.isPlaying||running)throw new InvalidOperationException("Stop previous Play session first");HeightWorkshopEditor.Open();
            SessionState.SetBool("JRC.Return.OldPhone",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Return.Restore",true);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1704:1600,phone?786:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Return.Armed",true);EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static void Save(){if(folder!=null)File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));}
        static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);report.checks.Add(name);Save();}
        static async Task Frames(int n=5){for(int i=0;i<n;i++){int f=Time.frameCount;do{await Task.Yield();}while(f==Time.frameCount);}}
        static async Task Until(Func<bool> test,string name,double seconds=60){double end=EditorApplication.timeSinceStartup+seconds;while(!test()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name+" phase="+club?.Friends?.Network?.State?.phase);await Frames(1);}}
        static VisualElement Root=>club.UI.Document.rootVisualElement;
        static async Task Press(string name)
        {
            var b=Root.Q<Button>(name);Check(b!=null&&b.enabledInHierarchy&&HeightWorkshopUI.Visible(b),"Enabled UI command "+name);b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);await Frames();var hit=Root.panel.Pick(b.worldBound.center);Check(hit==b||b.Contains(hit),"Panel hit reaches "+name);
            ((Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI))[b]();await Frames();
        }
        static async Task Capture(string name)
        {
            await Frames(20);var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());UnityEngine.Object.Destroy(t);
            var safe=Root.Q("height-hud").worldBound;var host=club.UI.ModalOpen?Root.Q("modal-dialog"):Root.Q("friends-layer");
            foreach(var b in host.Query<Button>().ToList().Where(HeightWorkshopUI.Visible).Where(b=>b.GetFirstAncestorOfType<ScrollView>()==null))Check(b.worldBound.xMin>=safe.xMin-1&&b.worldBound.yMin>=safe.yMin-1&&b.worldBound.xMax<=safe.xMax+1&&b.worldBound.yMax<=safe.yMax+1,"Safe-area control "+name+" "+b.name);
        }
        static void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);}
        static async void Run()
        {
            report=new Report();running=true;Application.logMessageReceived+=Log;ClubProgress original=null;SavedDesign originalDesign=null;float best=0;string save=null;var peers=new List<HeightLanSession>();
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"Boot");var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;await Frames(12);report.phone=s.rig.touch;
                string project=Path.GetDirectoryName(Application.dataPath);int at=project.IndexOf("/Library/VP/",StringComparison.Ordinal);if(at>=0)project=project.Substring(0,at);folder=Path.GetFullPath(Path.Combine(project,"../Design/MultiplayerV42/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                original=s.progress;originalDesign=s.CaptureDesign();best=s.bestHeight;save=JsonUtility.ToJson(original.data);s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"return-room-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.progress.data.coins=0;s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));
                if(report.phone){club.UI.EditorSafeArea=new Rect(Screen.width*59f/852,Screen.height*21f/393,Screen.width*734f/852,Screen.height*372f/393);WorkshopIOSDevice.EditorViewPoints=new Vector2(852,393);}
                report.stage="All mode authority rules";Rules(s.shop.catalog);report.stage="Real repeated match";
                await club.Friends.Enter(true,null,"房主", "room42",HeightMatchMode.HeightChallenge);var net=club.Friends.Network;var matchProgress=s.progress;
                var peer=new GameObject("Persistent room peer").AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(net.Invite,"朋友","room42");await Until(()=>peer.Connected&&net.State.members.Count==2,"Guest joined");
                string room=net.State.roomId,host=net.State.hostId,invite=net.Invite,guest=peer.ClientId;var seats=net.State.members.ToDictionary(p=>p.id,p=>p.seat);string oldRun=null,oldHash=null;
                for(int match=1;match<=2;match++)
                {
                    await Until(()=>peer.State.phase==HeightMatchPhase.Lobby&&peer.State.matchIndex==match,"Guest receives current room epoch");
                    await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending&&net.State.members.First(p=>p.id==guest).confirmed,"Guest ready");await Press("friends-primary");await Until(()=>club.Friends.Editing&&peer.State.phase==HeightMatchPhase.Building&&peer.State.matchIndex==match,"All clients receive new assembly phase");
                    Check(Mathf.Abs(s.fill-.35f)<.001f,"New match resets assembly instead of retaining last match water setting "+match);if(match==1)club.Friends.SetFill(.2f);
                    await peer.SendCommand("submit",HeightMatchRules.Starter(s.shop.catalog));await Until(()=>!peer.CommandPending,"Guest submits");Check(peer.Failure==null,"Guest submission is acknowledged in current match");await Press("primary");await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Common real flight",90);
                    if(match==1){oldRun=net.State.runId;oldHash=net.Replays[net.ClientId].inputHash;}else Check(net.State.runId!=oldRun&&net.Replays[net.ClientId].inputHash!=oldHash,"Second match produces new actual replay and input hash");
                    await Until(()=>net.State.phase==HeightMatchPhase.Complete,"Common settled result",110);await Capture("0"+match+"-result");var completedState=JsonUtility.FromJson<HeightMatchSnapshot>(JsonUtility.ToJson(net.State));Check(Root.Q<Button>("friends-primary").text=="返回房间","Default result action returns to room "+match);Check(club.Friends.Member.totalHeight==club.Friends.Member.roundScore,"Only current match height is counted "+match);
                    if(match==1)
                    {
                        int score=club.Friends.Member.roundScore;await peer.SendCommand("return-room");await Until(()=>!peer.CommandPending&&net.State.members.First(p=>p.id==guest).returnedToRoom,"Guest returns first");Check(net.State.phase==HeightMatchPhase.Complete&&!club.Friends.InRoom&&club.Friends.Member.roundScore==score,"Other player returning does not dismiss local result");
                        var connection=typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(peer);((IDisposable)connection).Dispose();await Until(()=>!peer.Connected,"Disconnect after match",5);await Until(()=>peer.Connected,"Reconnect after match",15);Check(peer.ClientId==guest&&peer.State.members.First(p=>p.id==guest).returnedToRoom,"Post-match reconnect keeps identity and room-return state");
                    }
                    await Press("friends-primary");await Until(()=>club.Friends.InRoom,"Default stays in multiplayer room");Check(club.Friends.Active&&s.progress==matchProgress&&net.State.roomId==room&&net.Invite==invite&&net.State.hostId==host,"Return preserves room, host, invite and isolated match session "+match);
                    if(match==2)
                    {
                        await Capture("04-waiting-room");Check(net.State.phase==HeightMatchPhase.Complete&&!Root.Q<Button>("friends-primary").enabledInHierarchy,"Host waits in room without forcing guest out of result");await peer.LeaveRoom();await Until(()=>net.State.phase==HeightMatchPhase.Lobby&&net.State.members.Count==1,"Completed guest departure resets remaining room");
                    }
                    else await Until(()=>net.State.phase==HeightMatchPhase.Lobby,"All returned open ready room");
                    typeof(HeightLanSession).GetMethod("HandleClient",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(net,new object[]{JsonUtility.ToJson(new HeightLanMessage{type="error",sequence=1,error="旧请求",state=completedState})});
                    Check(net.State.phase==HeightMatchPhase.Lobby&&net.State.matchIndex==match+1&&net.Failure==null,"Delayed previous-match error cannot roll back room or show stale failure "+match);
                    Check(net.State.matchIndex==match+1&&net.State.members.All(p=>p.totalHeight==0&&p.totalPoints==0&&!p.eliminated&&!p.submitted&&!p.confirmed),"New room lobby clears only previous match data "+match);Check(net.Replays.Count==0,"Old replay cache cleared on return "+match);await Capture("03-room-"+match);
                    if(match==1)Check(net.State.members.All(p=>seats[p.id]==p.seat),"Authenticated identities and seats survive room return");
                }
                var newcomer=new GameObject("New peer in reused room").AddComponent<HeightLanSession>();peers.Add(newcomer);newcomer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await newcomer.Join(invite,"新朋友","room42");await Until(()=>newcomer.Connected&&net.State.members.Count==2,"Same password room accepts new guest");Check(newcomer.ClientId!=guest&&net.HasPassword,"Reused password room accepts a fresh authenticated player");
                var authority=(HeightMatchRoom)typeof(HeightLanSession).GetField("room",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(net);authority.Abort("验证房间关闭");await Until(()=>net.State.phase==HeightMatchPhase.Closed,"Closed room notification");await Capture("05-closed");Check(Root.Q<Button>("friends-primary").text=="返回房间列表","Closed room default is room browser, not workshop");await Press("friends-primary");await Until(()=>!club.Friends.Active&&Root.Q("modal-dialog").ClassListContains("friends-entry-dialog"),"Closed room returns directly to browser");await Capture("06-room-browser");await Press("friends-entry-back");
                await club.Friends.Enter(true,null,"主动退出验证",null,HeightMatchMode.HeightChallenge);await Until(()=>club.Friends.Network.Connected,"Explicit leave room ready");await Frames();await Press("friends-leave");Check(club.Friends.Active,"Opening exit confirmation does not leave room");await Capture("07-explicit-exit");await Press("modal-close");Check(club.Friends.Active,"Cancel exit keeps room active");await Press("friends-leave");await Press("modal-confirm");await Until(()=>!club.Friends.Active,"Explicit confirmed exit restores solo");Check(s.progress.data.coins==0&&JsonUtility.ToJson(original.data)==save,"Solo coins and permanent save remain intact");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(club){club.Friends.Leave();var s=club.session;if(original!=null){s.ClearAssembly();s.progress=original;s.bestHeight=best;if(originalDesign?.saved==true)s.RestoreDesign(originalDesign);s.ResetDesignHistory();}club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;}
                foreach(var p in peers){p.Dispose();UnityEngine.Object.Destroy(p.gameObject);}Application.logMessageReceived-=Log;report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0;report.stage="Finished";Save();running=false;Debug.Log("RETURN ROOM passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);EditorApplication.isPlaying=false;
            }
        }
        sealed class Harness
        {
            public HeightMatchRoom room;public double time;public Dictionary<string,int> seq=new Dictionary<string,int>();readonly RocketPartDefinition[] catalog;
            public Harness(RocketPartDefinition[] catalog,HeightMatchMode mode){this.catalog=catalog;room=new HeightMatchRoom(catalog,()=>time,mode);int n=mode==HeightMatchMode.TeamCoop?4:2;for(int i=0;i<n;i++){string id="p"+i;room.Join(id,id,out _);seq[id]=0;Cmd(id,"confirm");}Cmd("p0","start");}
            public bool Cmd(string id,string action,SavedDesign d=null,int? index=null,int revision=-1)=>room.Command(id,++seq[id],action,room.State.round,d,out _,revision,index??room.State.matchIndex);
            void Step(double dt){time+=dt;foreach(var p in room.State.members)room.Heartbeat(p.id);room.Tick();}
            public void Finish()
            {
                while(room.State.phase!=HeightMatchPhase.Complete)
                {
                    var s=room.State;if(s.phase==HeightMatchPhase.Drafting){Step(15);continue;}
                    if(s.phase==HeightMatchPhase.Building)
                    {
                        if(s.mode==HeightMatchMode.TeamCoop)foreach(var t in s.teams){Cmd(t.editorId,"submit",t.draft,revision:t.revision);Cmd(s.members.First(p=>p.team==t.number&&p.id!=t.editorId).id,"submit",revision:t.revision);}
                        else foreach(var p in s.members.Where(p=>!p.eliminated).ToArray())Cmd(p.id,"submit",s.mode==HeightMatchMode.ScrapDraft?HeightScrapDraft.Starter(p):HeightMatchRules.Starter(catalog));
                    }
                    if(s.phase==HeightMatchPhase.Computing)
                    {var clips=new Dictionary<string,HeightMatchReplay>();int score=200;foreach(var d in room.Frozen){var r=new HeightMatchReplay{runId=s.runId+"-"+d.Key,inputHash=HeightMatchRules.Hash(JsonUtility.ToJson(d.Value)),score=score,peak=score*.1f,duration=1,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B02"}}};r.frames.Add(new HeightMatchFrame{time=0,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity}}});r.frames.Add(new HeightMatchFrame{time=1,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity}}});clips.Add(d.Key,r);score-=10;}room.SupplyReplays(s.runId,clips);foreach(var p in s.members)Cmd(p.id,"replay-ready");Step(3);Step(1);}
                    if(s.phase==HeightMatchPhase.Results)foreach(var p in s.members.Where(p=>!p.eliminated).ToArray())Cmd(p.id,"next");
                    if(s.phase==HeightMatchPhase.Closed)throw new InvalidOperationException("Authority fixture unexpectedly closed: "+s.reason);
                }
            }
        }
        static void Rules(RocketPartDefinition[] catalog)
        {
            foreach(var mode in HeightMatchModes.Choices)
            {
                var h=new Harness(catalog,mode);h.Finish();var s=h.room.State;string room=s.roomId,host=s.hostId;var seats=s.members.ToDictionary(p=>p.id,p=>p.seat);int score=s.members[0].roundScore;
                Check(h.Cmd("p1","return-room")&&s.phase==HeightMatchPhase.Complete&&s.members[1].returnedToRoom&&s.members[0].roundScore==score,"Independent room return preserves other result: "+mode);Check(!h.Cmd("p0","start"),"Cannot start while another player is still reviewing result: "+mode);
                foreach(var p in s.members.Where(p=>!p.returnedToRoom).ToArray())Check(h.Cmd(p.id,"return-room"),"Player returns to existing room: "+mode+" "+p.id);
                Check(s.phase==HeightMatchPhase.Lobby&&s.roomId==room&&s.hostId==host&&s.members.All(p=>seats[p.id]==p.seat),"Room identity and seats retained: "+mode);Check(s.matchIndex==2&&s.members.All(p=>p.totalPoints==0&&p.roundScore==0&&!p.eliminated&&p.materials.Count==0)&&s.teams.Count==0&&s.draftPool.Count==0&&h.room.Frozen.Count==0,"All prior match-owned data reset: "+mode);
                foreach(var p in s.members)h.Cmd(p.id,"confirm");Check(h.Cmd("p0","start"),"Can start another match in same room: "+mode);
                if(mode==HeightMatchMode.ScrapDraft)Check(!h.Cmd(s.DraftTurn,"draft-pick/B01",index:1,revision:0)&&s.draftStep==0,"Previous-match draft packet cannot consume new-match stock");
                else Check(!h.Cmd("p0","submit",HeightMatchRules.Starter(catalog),index:1)&&h.room.Frozen.Count==0,"Previous-match submission cannot enter new match: "+mode);
            }
            var exit=new Harness(catalog,HeightMatchMode.HeightChallenge);exit.Finish();exit.Cmd("p0","return-room");exit.room.Disconnect("p1",true);exit.room.Tick();Check(exit.room.State.phase==HeightMatchPhase.Lobby&&exit.room.State.members.Count==1,"Voluntary completed guest departure does not destroy room");Check(exit.room.Join("new","新朋友",out _),"Room accepts replacement player after match");
            var lost=new Harness(catalog,HeightMatchMode.HeightChallenge);lost.Finish();lost.Cmd("p0","return-room");lost.room.Disconnect("p1");lost.time+=31;lost.room.Heartbeat("p0");lost.room.Tick();Check(lost.room.State.phase==HeightMatchPhase.Lobby&&lost.room.State.members.Count==1,"Expired post-match guest cannot block returning players forever");
        }
    }
}
#endif
