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
    // Synthetic clips below test authority boundaries only. TLS flows use actual isolated PhysX.
    [InitializeOnLoad]public static class HeightMatchModesValidation
    {
        [Serializable]sealed class Report{public bool passed,phone,build=false;public string failure,stage;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;static HeightWorkshop club;static string folder;static bool running;
        static HeightMatchModesValidation(){EditorApplication.playModeStateChanged+=p=>
        {if(p==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Modes.Armed",false)){SessionState.SetBool("JRC.Modes.Armed",false);EditorApplication.delayCall+=Run;}
         if(p==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Modes.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Modes.OldPhone",false));SessionState.SetBool("JRC.Modes.Restore",false);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Four modes PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Four modes Phone (no build)")]public static void Phone()=>Start(true);
        public static void Start(bool phone)
        {
            if(EditorApplication.isPlaying||running)throw new InvalidOperationException("Stop current Play session first");
            HeightWorkshopEditor.Open();SessionState.SetBool("JRC.Modes.OldPhone",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Modes.Restore",true);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1704:1600,phone?786:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Modes.Armed",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static void Save(){if(folder!=null)File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));}
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);Save();}
        static async Task Frames(int n=3){for(int i=0;i<n;i++){int f=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==f);}}
        static async Task Until(Func<bool> test,string text,double seconds=60){double end=EditorApplication.timeSinceStartup+seconds;while(!test()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(text);await Frames(1);}}
        static VisualElement Root=>club.UI.Document.rootVisualElement;
        static void Invoke(string name){typeof(HeightWorkshopUI).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(club.UI,null);}
        static async Task Press(string name)
        {
            var b=Root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Operable "+report.stage+" "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);await Frames();var picked=Root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Hit test reaches "+name);
            var map=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);map[b]();await Frames();
        }
        static bool Inside(Rect r,Rect s)=>r.xMin>=s.xMin-1&&r.xMax<=s.xMax+1&&r.yMin>=s.yMin-1&&r.yMax<=s.yMax+1;
        static void Capture(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);
            var safe=Root.Q("height-hud").worldBound;var layer=club.UI.ModalOpen?Root.Q("modal-dialog"):Root.Q("friends-layer");
            var buttons=layer.Query<Button>().ToList().Where(HeightWorkshopUI.Visible).Where(b=>b.worldBound.Overlaps(safe)).ToArray();
            // Scrolled-off modal content is clipped by its viewport and not a fixed-screen control.
            foreach(var b in buttons.Where(b=>b.GetFirstAncestorOfType<ScrollView>()==null))Check(Inside(b.worldBound,safe),"Inside safe area "+name+" "+b.name);
        }
        static void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);}
        static async void Run()
        {
            running=true;report=new Report();Application.logMessageReceived+=Log;ClubProgress original=null;SavedDesign design=null;string save=null;float best=0;var peers=new List<HeightLanSession>();
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"Boot");var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;await Frames(12);report.phone=s.rig.touch;
                string project=Path.GetDirectoryName(Application.dataPath);int vp=project.IndexOf("/Library/VP/",StringComparison.Ordinal);if(vp>=0)project=project.Substring(0,vp);
                folder=Path.GetFullPath(Path.Combine(project,"../Design/MultiplayerV40/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                original=s.progress;save=JsonUtility.ToJson(original.data);design=s.CaptureDesign();best=s.bestHeight;
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"modes-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.progress.data.coins=0;s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));
                if(report.phone){club.UI.EditorSafeArea=new Rect(Screen.width*59f/852,Screen.height*21f/393,Screen.width*734f/852,Screen.height*372f/393);WorkshopIOSDevice.EditorViewPoints=new Vector2(852,393);}
                Rules(s.shop.catalog);report.stage="Rules passed";Save();
                foreach(var mode in HeightMatchModes.Choices.Where(m=>m!=HeightMatchMode.ClassicBudget&&m!=HeightMatchMode.ScrapDraft))
                {
                    report.stage=mode.ToString();Save();club.UI.Refresh();await Frames();Invoke("OpenFriends");await Frames();await Press("friends-host");await Press("friends-mode-"+mode);Capture(mode+"-picker");await Press("friends-create-confirm");
                    await Until(()=>club.Friends.Active&&club.Friends.Network.Connected,"Created room");var net=club.Friends.Network;
                    int count=mode==HeightMatchMode.TeamCoop?4:3;
                    for(int i=1;i<count;i++){var peer=new GameObject("Mode test peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(net.Invite,"朋友 "+i);await Until(()=>peer.Connected,"Peer joined");}
                    await Until(()=>net.State.members.Count==count,"Roster");Check(net.State.mode==mode,"Selected mode survives TLS handshake: "+mode);
                    foreach(var p in peers){await p.SendCommand("confirm");await Until(()=>!p.CommandPending,"Confirm ack");}await Frames();Capture(mode+"-lobby");await Press("friends-primary");await Until(()=>club.Friends.AssemblySurface,"Common start");await Frames(8);
                    Check(Root.Q("selection-panel").resolvedStyle.display==DisplayStyle.Flex,"Uses single-player assembly material panel: "+mode);
                    Check(s.progress.data.coins==HeightMatchModes.Budget(mode,1),"Mode budget in isolated workshop: "+mode);Capture(mode+"-assembly");
                    if(mode==HeightMatchMode.TeamCoop)
                    {
                        await Until(()=>!net.CommandPending&&club.Friends.Editing,"Draft sync");var mine=net.State.members.First(m=>m.id==net.ClientId);var mate=peers.First(p=>p.State.members.First(m=>m.id==p.ClientId).team==mine.team);
                        await mate.SendCommand("request-edit");await Until(()=>!mate.CommandPending,"Request ack");Invoke("ShowFriendBuildDetails");await Frames();Capture("TeamCoop-handover");await Press("friends-handover");
                        await Until(()=>!net.CommandPending&&net.State.teams.First(t=>t.number==mine.team).editorId==mate.ClientId,"Ownership handed over");await Frames(8);
                        Check(!club.Friends.Editing&&club.Friends.AssemblySurface,"Teammate sees same assembly UI, read-only without editing token");Capture("TeamCoop-shared-readonly");
                        var mt=mate.State.teams.First(t=>t.number==mine.team);var d=mt.draft.Copy();d.fill=.4f;await mate.SendCommand("draft",d,mt.revision);await Until(()=>!mate.CommandPending,"Shared draft ack");await Until(()=>Mathf.Abs(s.fill-.4f)<.001f,"Shared design actually restored on teammate");
                        Check(!net.State.teams.Any(t=>t.number!=mine.team&&t.draft?.saved==true),"Opposing team's draft is not sent to client");
                        await mate.SendCommand("submit",d,mate.State.teams.First(t=>t.number==mine.team).revision);await Until(()=>!mate.CommandPending,"Mate submits");await Frames(5);await Press("primary");await Until(()=>!net.CommandPending,"Own team approval");
                        var opponents=peers.Where(p=>p.State.members.First(m=>m.id==p.ClientId).team!=mine.team).ToArray();var first=opponents.First(p=>p.State.teams.First(t=>t.number!=mine.team).editorId==p.ClientId);var other=opponents.First(p=>p!=first);
                        var team=first.State.teams.First(t=>t.number!=mine.team);await first.SendCommand("submit",Expanded(s.shop.catalog),team.revision);await Until(()=>!first.CommandPending,"Other editor submits");await Until(()=>other.State.members.Any(m=>m.id==first.ClientId&&m.submitted),"Other team receives revision");
                        await other.SendCommand("submit",null,other.State.teams.First(t=>t.number!=mine.team).revision);await Until(()=>!other.CommandPending,"Other teammate confirms");
                    }
                    else
                    {
                        if(mode==HeightMatchMode.Elimination)
                        {
                            var d1=HeightMatchRules.Starter(s.shop.catalog);var d2=d1.Copy();d2.fill=.7f;
                            var c1=await HeightMatchSimulation.Run(d1,s.shop.catalog,WorkshopAssets.Active.matchWorld,"elimination-predict-1",System.Threading.CancellationToken.None);
                            var c2=await HeightMatchSimulation.Run(d2,s.shop.catalog,WorkshopAssets.Active.matchWorld,"elimination-predict-2",System.Threading.CancellationToken.None);
                            Check(c1.score!=c2.score,"Actual liquid-change physics provides distinct elimination heights");club.Friends.SetFill(c1.score<c2.score?d1.fill:d2.fill);
                            foreach(var p in peers){await p.SendCommand("submit",c1.score>c2.score?d1:d2);await Until(()=>!p.CommandPending,"Elimination peer submission");}
                        }
                        else foreach(var p in peers){await p.SendCommand("submit",HeightMatchRules.Starter(s.shop.catalog));await Until(()=>!p.CommandPending,"Peer submission");}
                        await Press("primary");
                    }
                    await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Real physics common flight",90);await Until(()=>peers.All(p=>p.State.phase==HeightMatchPhase.Flying),"Clients common flight");
                    int expected=mode==HeightMatchMode.TeamCoop?2:count;Check(net.Replays.Count==expected,"Exactly "+expected+" physical replay rockets: "+mode);
                    Check(peers.All(p=>p.Replays.Count==expected),"Every TLS client receives all actual trajectories: "+mode);Check(net.Replays.All(pair=>pair.Value.peak>.1f),"Real PhysX liftoff: "+mode);
                    foreach(var peer in peers)Check(peer.Replays.All(pair=>pair.Value.score==net.Replays[pair.Key].score&&pair.Value.inputHash==net.Replays[pair.Key].inputHash),"Identical authority scores and designs on client "+peer.ClientId);
                    await Frames(6);Capture(mode+"-flight");await Until(()=>net.State.phase==HeightMatchPhase.Results||net.State.phase==HeightMatchPhase.Complete,"Physical landing and settlement",110);await Frames(8);Capture(mode+"-result");
                    Check(mode==HeightMatchMode.Elimination?net.State.phase==HeightMatchPhase.Results:net.State.phase==HeightMatchPhase.Complete,"Correct round lifecycle: "+mode);
                    if(mode==HeightMatchMode.Efficiency)Check(Root.Q<Label>("friends-metric-unit")?.text.Contains("m/")==true,"Efficiency is primary result metric with separate readable unit");
                    if(mode==HeightMatchMode.Elimination)
                    {
                        Check(club.Friends.Member.eliminated,"Lowest physical rocket becomes spectator");foreach(var p in peers){await p.SendCommand("next");await Until(()=>!p.CommandPending,"Next round ready");}
                        await Until(()=>net.State.round==2&&net.State.phase==HeightMatchPhase.Building,"Survivors start next round without spectator approval");await Frames(8);
                        Check(!club.Friends.Editing&&!club.Friends.AssemblySurface,"Eliminated player cannot edit or submit next round");Capture("Elimination-spectator");Check(net.State.Budget==130,"Real TLS second round carries 130 gold allowance");
                        var upgrade=Expanded(s.shop.catalog);foreach(var n in upgrade.nodes.Where(n=>n.definitionId=="R02"))n.definitionId="R01";
                        Check(HeightMatchRules.Validate(upgrade,s.shop.catalog,out _,out int upgradeCost,130)&&upgradeCost>100,"Real second-round upgraded rocket costs more than 100 gold");
                        await peers[0].SendCommand("submit",upgrade);await Until(()=>!peers[0].CommandPending,"Upgraded submission accepted");await peers[1].SendCommand("submit",HeightMatchRules.Starter(s.shop.catalog));await Until(()=>!peers[1].CommandPending,"Other survivor submits");
                        await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Second round real physical flight",90);Check(net.Replays.Count==2&&peers.All(p=>p.Replays.Count==2),"Spectator and survivors receive exactly two survivor rockets");await Frames(8);Capture("Elimination-spectator-flight");
                        await Until(()=>net.State.phase==HeightMatchPhase.Complete,"Last survivor settles championship",110);await Frames(8);Capture("Elimination-final");Check(net.State.members.Count(p=>!p.eliminated)==1,"Actual multi-round elimination finishes with one survivor");
                    }
                    club.Friends.Leave();foreach(var p in peers){p.Dispose();UnityEngine.Object.Destroy(p.gameObject);}peers.Clear();await Frames(6);
                    Check(!club.Friends.Active&&s.progress.data.coins==0,"Leaving restores isolated free workshop rather than spending match coins");
                }
                Check(JsonUtility.ToJson(original.data)==save,"Permanent player save unchanged");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(club){club.Friends.Leave();var s=club.session;if(original!=null){s.ClearAssembly();s.progress=original;s.bestHeight=best;if(design?.saved==true)s.RestoreDesign(design);s.ResetDesignHistory();}club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;}
                foreach(var p in peers){p.Dispose();UnityEngine.Object.Destroy(p.gameObject);}Application.logMessageReceived-=Log;
                report.passed=report.failure==null&&report.errors.Count==0;report.stage="Finished";Save();running=false;Debug.Log("FOUR MODES phone="+report.phone+" passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);EditorApplication.isPlaying=false;
            }
        }
        sealed class Harness
        {
            public double time;public HeightMatchRoom room;public SavedDesign starter;readonly Dictionary<string,int> seq=new Dictionary<string,int>();
            public Harness(RocketPartDefinition[] catalog,HeightMatchMode mode,int count=4)
            {starter=HeightMatchRules.Starter(catalog);room=new HeightMatchRoom(catalog,()=>time,mode);for(int i=0;i<count;i++){string id="p"+i;room.Join(id,id,out _);seq[id]=0;Cmd(id,"confirm");}Cmd("p0","start");}
            public bool Cmd(string id,string action,SavedDesign d=null,int revision=-1)=>room.Command(id,++seq[id],action,room.State.round,d,out _,revision);
            public void Step(double dt){time+=dt;foreach(var p in room.State.members)room.Heartbeat(p.id);room.Tick();}
            public void SubmitAll(){foreach(var p in room.State.members.Where(p=>!p.eliminated).ToArray())Check(Cmd(p.id,"submit",starter),"Authority accepts surviving submission "+p.id);}
            public void Settle(params int[] scores)
            {
                var clips=new Dictionary<string,HeightMatchReplay>();int i=0;foreach(var pair in room.Frozen)clips[pair.Key]=Clip(room.State.runId,pair.Key,pair.Value,scores[Math.Min(i++,scores.Length-1)]);
                Check(room.SupplyReplays(room.State.runId,clips),"Authority validates frozen replay set");foreach(var p in room.State.members.ToArray())Cmd(p.id,"replay-ready");Step(3);Step(1);
            }
            public void Next(){foreach(var p in room.State.members.Where(p=>!p.eliminated).ToArray())Cmd(p.id,"next");}
        }
        static SavedDesign Expanded(RocketPartDefinition[] catalog)
        {
            var d=HeightMatchRules.Starter(catalog);d.pieces.RemoveAll(p=>p.id=="N01");
            for(int i=1;i<=2;i++)
            {
                d.nodes.Add(new BuildNode{instanceId="joint"+i,definitionId="J02",parentId=i==1?"root":"bottle1",socket="top"});
                d.nodes.Add(new BuildNode{instanceId="bottle"+i,definitionId="B07",parentId="joint"+i,socket="upper"});
                d.nodes.Add(new BuildNode{instanceId="tape"+i,definitionId="R02",parentId="bottle"+i,socket="body"});
            }
            d.nodes.Add(new BuildNode{instanceId="nose",definitionId="N02",parentId="bottle2",socket="top"});return d;
        }
        static HeightMatchReplay Clip(string run,string key,SavedDesign design,int score)
        {var clip=new HeightMatchReplay{runId=run+"-"+key,inputHash=HeightMatchRules.Hash(JsonUtility.ToJson(design)),score=score,peak=score*.1f,duration=1,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B02"}}};clip.frames.Add(new HeightMatchFrame{time=0,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity}}});clip.frames.Add(new HeightMatchFrame{time=1,height=score*.1f,poses=new[]{new HeightMatchPose{rotation=Quaternion.identity}}});return clip;}
        static void Rules(RocketPartDefinition[] catalog)
        {
            report.stage="Authority rules";
            var expanded=Expanded(catalog);Check(HeightMatchRules.Validate(expanded,catalog,out _,out int expandedCost,200)&&expandedCost>100,"Shared 200-gold allowance accepts genuine 100+ gold design");Check(!HeightMatchRules.Validate(expanded,catalog,out _,out _),"Same expensive design is rejected under solo 100-gold cap");
            var h=new Harness(catalog,HeightMatchMode.HeightChallenge,2);h.SubmitAll();h.Settle(120,110);Check(h.room.State.phase==HeightMatchPhase.Complete&&h.room.FinalOrder()[0].id=="p0","Height challenge ends after one flight, highest wins");
            h=new Harness(catalog,HeightMatchMode.Efficiency,2);var cheap=h.starter.Copy();cheap.tape=null;Check(h.Cmd("p0","submit",h.starter)&&h.Cmd("p1","submit",cheap),"Actual installed cost captured by authority");h.Settle(100,95);Check(h.room.FinalOrder()[0].id=="p1","95m cheaper design beats 100m costly design by height/gold efficiency");
            var a=new HeightMatchMember{submitted=true,roundScore=10,goldUsed=3};var b=new HeightMatchMember{submitted=true,roundScore=333333,goldUsed=100000};Check(HeightMatchModes.Compare(h.room.State,a,b,false)<0,"Exact rational efficiency comparison avoids display-rounding ties");
            h=new Harness(catalog,HeightMatchMode.Elimination);h.SubmitAll();h.Settle(400,300,200,100);Check(h.room.State.members.Single(p=>p.id=="p3").eliminated,"Only last-place player eliminated");h.Next();Check(h.room.State.round==2&&h.room.State.Budget==130,"Next round adds 30 to retained allowance");Check(!h.Cmd("p3","submit",h.starter),"Eliminated spectator cannot submit");var different=h.starter.Copy();different.pieces.First(p=>p.id=="B02").id="B03";Check(!h.Cmd("p0","submit",different),"Elimination cannot replace original main bottle");h.SubmitAll();h.Settle(400,300,200);h.Next();Check(h.room.State.Budget==160&&h.room.State.members.Count(p=>!p.eliminated)==2,"Three-player round eliminates another player");h.SubmitAll();h.Settle(400,300);Check(h.room.State.phase==HeightMatchPhase.Complete&&h.room.FinalOrder()[0].id=="p0","Last survivor wins elimination");
            h=new Harness(catalog,HeightMatchMode.Elimination,2);for(int round=1;round<=5;round++){h.SubmitAll();h.Settle(0,0);if(round<5)h.Next();}Check(h.room.State.phase==HeightMatchPhase.Complete&&h.room.State.members.All(p=>!p.eliminated),"Exact last-place ties never arbitrarily eliminate a seat; capped at five rounds");
            h=new Harness(catalog,HeightMatchMode.TeamCoop,2);Check(h.room.State.phase==HeightMatchPhase.Lobby,"2v2 cannot start with two players");
            h=new Harness(catalog,HeightMatchMode.TeamCoop);Check(h.room.State.Budget==200&&h.room.State.teams.Count==2,"Co-op has two shared 200-gold designs");var team=h.room.State.teams[0];string editor=team.editorId,mate=h.room.State.members.First(p=>p.team==1&&p.id!=editor).id;var d=team.draft.Copy();d.fill=.4f;int rev=team.revision;
            Check(!h.Cmd(mate,"draft",d,rev),"Non-editor cannot overwrite shared draft");Check(h.Cmd(editor,"draft",d,rev),"Editor can publish shared design");Check(!h.Cmd(editor,"draft",d,rev),"Stale revision cannot overwrite current draft");Check(!h.Cmd(mate,"submit",null,team.revision),"Teammate cannot lock draft before editor submits");
            Check(h.Cmd(mate,"request-edit")&&h.Cmd(editor,"pass-edit"),"Both teammates can take turns assembling actual shared rocket");Check(!h.Cmd(editor,"draft",d,team.revision),"Previous editor loses write authority");Check(h.Cmd(mate,"submit",d,team.revision),"New editor submits shared design");Check(!h.Cmd(editor,"submit",null,rev),"Old version cannot be approved");Check(h.Cmd(editor,"submit",null,team.revision),"Partner confirms exact current version");Check(h.room.Frozen.Count==1,"Two partners freeze exactly one physical rocket");
            Check(h.Cmd(editor,"unready")&&h.room.Frozen.Count==0&&h.room.State.members.Where(p=>p.team==1).All(p=>!p.submitted),"Either teammate can withdraw both approvals before freeze");
            Check(h.Cmd(mate,"submit",d,team.revision)&&h.Cmd(editor,"submit",null,team.revision),"Withdrawn team can re-approve the same shared design");
            foreach(var t in h.room.State.teams.Where(t=>t.number==2)){var partner=h.room.State.members.First(p=>p.team==2&&p.id!=t.editorId);Check(h.Cmd(t.editorId,"submit",t.draft,t.revision)&&h.Cmd(partner.id,"submit",null,t.revision),"Opponent team confirms its shared design");}
            Check(h.room.Frozen.Count==2,"2v2 launches two rockets, not four");h.Settle(400,300);Check(h.room.State.members.Where(p=>p.team==1).All(p=>p.roundScore==400),"Team partners receive identical height");
            h=new Harness(catalog,HeightMatchMode.ClassicBudget,2);for(int round=1;round<=3;round++){h.SubmitAll();h.Settle(400,300);if(round<3)h.Next();}Check(h.room.State.phase==HeightMatchPhase.Complete&&h.room.State.members.First().totalPoints==9,"Legacy three-round budget points mode retained");
        }
    }
}
#endif
