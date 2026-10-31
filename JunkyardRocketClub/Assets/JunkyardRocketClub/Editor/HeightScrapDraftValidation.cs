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
    [InitializeOnLoad]public static class HeightScrapDraftValidation
    {
        [Serializable]sealed class Report{public bool passed,phone,build=false;public string stage,failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;static string folder;static HeightWorkshop club;static bool running;
        static HeightScrapDraftValidation(){EditorApplication.playModeStateChanged+=s=>
        {if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Scrap.Armed",false)){SessionState.SetBool("JRC.Scrap.Armed",false);EditorApplication.delayCall+=Run;}
         if(s==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.Scrap.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.Scrap.OldPhone",false));SessionState.SetBool("JRC.Scrap.Restore",false);}};}
        [MenuItem("Junkyard Rocket Club/Validation/Scrap draft PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Scrap draft Phone (no build)")]public static void Phone()=>Start(true);
        public static void Start(bool phone)
        {
            if(EditorApplication.isPlaying||running)throw new InvalidOperationException("Stop the current test first");HeightWorkshopEditor.Open();
            SessionState.SetBool("JRC.Scrap.OldPhone",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.Scrap.Restore",true);EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1704:1600,phone?786:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Scrap.Armed",true);EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static void Save(){if(folder!=null)File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));}
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.checks.Add(message);Save();}
        static async Task Frames(int n=4){for(int i=0;i<n;i++){int f=Time.frameCount;do{await Task.Yield();}while(f==Time.frameCount);}}
        static async Task Until(Func<bool> test,string message,double seconds=60){double end=EditorApplication.timeSinceStartup+seconds;while(!test()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(message+" stage="+report.stage+" network="+club?.Friends?.Network?.Failure);await Frames(1);}}
        static VisualElement Root=>club.UI.Document.rootVisualElement;
        static async Task Press(string id)
        {
            var b=Root.Q<Button>(id);Check(b!=null&&b.enabledInHierarchy&&HeightWorkshopUI.Visible(b),"Enabled UI command "+id);b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);await Frames(6);
            var hit=Root.panel.Pick(b.worldBound.center);Check(hit==b||b.Contains(hit),"Panel hit reaches "+id);
            var map=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);map[b]();await Frames();
        }
        static void Invoke(string name)=>typeof(HeightWorkshopUI).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(club.UI,null);
        static bool Inside(Rect r,Rect s)=>r.xMin>=s.xMin-1&&r.yMin>=s.yMin-1&&r.xMax<=s.xMax+1&&r.yMax<=s.yMax+1;
        static async Task Capture(string name)
        {
            await Frames(20);var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),texture.EncodeToPNG());UnityEngine.Object.Destroy(texture);
            var safe=Root.Q("height-hud").worldBound;var host=club.UI.ModalOpen?Root.Q("modal-dialog"):Root.Q("friends-layer");
            foreach(var b in host.Query<Button>().ToList().Where(HeightWorkshopUI.Visible).Where(b=>b.GetFirstAncestorOfType<ScrollView>()==null))Check(Inside(b.worldBound,safe),"Safe fixed control "+name+" "+b.name);
        }
        static void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(m);}
        static string Materials(HeightMatchSnapshot s)=>JsonUtility.ToJson(new Manifest{pool=s.draftPool,players=s.members.Select(p=>new Allocation{id=p.id,items=p.materials}).ToList(),step=s.draftStep});
        [Serializable]sealed class Manifest{public List<HeightDraftStock> pool;public List<Allocation> players;public int step;}
        [Serializable]sealed class Allocation{public string id;public List<HeightDraftMaterial> items;}
        static string Choice(HeightMatchSnapshot state)
        {
            int round=HeightScrapDraft.PickRound(state);var current=state.members.First(p=>p.id==state.DraftTurn);
            if(round==6)return state.draftPool.Where(p=>HeightScrapDraft.Available(state,p)&&p.definitionId=="U04").Select(p=>p.definitionId).FirstOrDefault()??HeightScrapDraft.AutoPick(state,current);
            return HeightScrapDraft.AutoPick(state,current);
        }
        static async void Run()
        {
            running=true;report=new Report();Application.logMessageReceived+=Log;var peers=new List<HeightLanSession>();ClubProgress original=null;SavedDesign originalDesign=null;float originalBest=0;string saved=null;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"Boot");var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;await Frames(12);report.phone=s.rig.touch;
                string project=Path.GetDirectoryName(Application.dataPath);int at=project.IndexOf("/Library/VP/",StringComparison.Ordinal);if(at>=0)project=project.Substring(0,at);folder=Path.GetFullPath(Path.Combine(project,"../Design/MultiplayerV41/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                original=s.progress;originalDesign=s.CaptureDesign();originalBest=s.bestHeight;saved=JsonUtility.ToJson(original.data);
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"scrap-fixture-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.progress.data.coins=0;s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));
                if(report.phone){club.UI.EditorSafeArea=new Rect(Screen.width*59f/852,Screen.height*21f/393,Screen.width*734f/852,Screen.height*372f/393);WorkshopIOSDevice.EditorViewPoints=new Vector2(852,393);}
                report.stage="Authority rules";Rules(s.shop.catalog);report.stage="Create";club.UI.Refresh();await Frames();Invoke("OpenFriends");await Frames();await Press("friends-host");await Press("friends-mode-ScrapDraft");await Capture("01-mode-picker");await Press("friends-create-confirm");
                await Until(()=>club.Friends.Network?.Connected==true,"Room created");var net=club.Friends.Network;
                for(int i=0;i<3;i++){var peer=new GameObject("Scrap peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(net.Invite,"选材搭子 "+(i+1));await Until(()=>peer.Connected,"Peer connected");await peer.SendCommand("confirm");await Until(()=>!peer.CommandPending,"Ready ack");}
                await Until(()=>net.State.members.Count==4&&net.State.members.All(p=>p.id==net.State.hostId||p.confirmed),"Roster ready");await Capture("02-lobby");await Press("friends-primary");await Until(()=>net.State.phase==HeightMatchPhase.Drafting,"Draft begins");
                Check(!club.Friends.Editing&&!club.Friends.AssemblySurface,"Drafting cannot edit or submit rocket");await Capture("03-shared-pool");await Press("friends-draft-inventory");await Capture("04-empty-inventory");await Press("modal-close");
                report.stage="Real TLS draft";bool timeout=false,reconnected=false;var all=new[]{net}.Concat(peers).ToArray();
                while(net.State.phase==HeightMatchPhase.Drafting)
                {
                    int step=net.State.draftStep;string turn=net.State.DraftTurn;await Until(()=>all.All(p=>p.State.draftStep==step),"Common draft step");
                    Check(all.All(p=>Materials(p.State)==Materials(net.State)),"Shared pool and allocations agree at turn "+step);
                    var current=all.Single(p=>p.ClientId==turn);
                    if(!timeout&&current!=net)
                    {
                        timeout=true;await Until(()=>net.State.draftStep>step,"Real 15-second timeout advances turn",20);Check(net.State.members.First(p=>p.id==turn).materials.Sum(m=>m.quantity)>0,"Timeout awards actual material, cannot stall draft");continue;
                    }
                    if(!reconnected&&current!=net)
                    {
                        reconnected=true;string id=current.ClientId,manifest=Materials(net.State);typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(current).GetType().GetMethod("Dispose").Invoke(typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(current),null);
                        await Until(()=>!current.Connected,"Disconnect detected",5);await Until(()=>current.Connected,"Draft reconnect",12);Check(current.ClientId==id&&Materials(current.State)==manifest,"Reconnect retains identity, turn and chosen materials");
                    }
                    string chosen=Choice(net.State);
                    if(current==net)
                    {
                        if(HeightScrapDraft.PickRound(net.State)==3){await Press("friends-draft-filter-fin");await Capture("05-fin-packs");}
                        await Press("friends-draft-pick-"+chosen);await Press("friends-primary");
                        if(HeightScrapDraft.PickRound(net.State)>=3&&Root.Q<Button>("friends-draft-filter-all")!=null&&HeightWorkshopUI.Visible(Root.Q("friends-draft-filter-all")))await Press("friends-draft-filter-all");
                    }
                    else{await current.SendCommand("draft-pick/"+chosen,null,current.State.draftStep);await Until(()=>!current.CommandPending,"Pick acknowledged");Check(current.Failure==null,"Authority accepts current player's choice");}
                    await Until(()=>net.State.draftStep>step,"Choice advances exactly once");
                }
                await Until(()=>all.All(p=>p.State.phase==HeightMatchPhase.Building),"Shared build begins");await Frames(12);Check(net.State.draftStep==24,"Four players receive exactly six selections each");Check(club.Friends.Editing,"Single assembly opens only after draft completes");
                Check(s.progress.data.owned.All(id=>HeightScrapDraft.Owned(club.Friends.Member,id)>0),"Workshop unlocks only drafted definitions");Check(HeightScrapDraft.ValidateInventory(s.CaptureDesign(),club.Friends.Member,out _),"Starter uses selected main bottle and nozzle");
                var fin=s.shop.catalog.First(p=>p.id=="F01");Check(club.Friends.MaterialOwned(fin)==3,"One fin pick grants exactly three pieces");string before=JsonUtility.ToJson(s.CaptureDesign());Check(!club.Install(fin,4)&&before==JsonUtility.ToJson(s.CaptureDesign()),"Four-fin install rejected atomically before removing old parts");Check(club.Install(fin,3),"Can install the three drafted fins");
                club.UI.ChooseCategory(PartKind.Fin);await Frames();Check(Root.Q<Label>("status-F01").text.Contains("3"),"Material tile shows selected and installed quantities");foreach(var tile in Root.Query<Label>(className:"tile-state").ToList().Where(HeightWorkshopUI.Visible))Check(tile.MeasureTextSize(tile.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x<=tile.worldBound.width+1,"Full inventory quantity text fits material tile");await Capture("06-limited-assembly");
                Check(!club.Friends.CanAddMaterial(fin),"Direct extra-piece path cannot exceed allocation");club.RemoveCore(PartKind.Fin);Check(club.Friends.MaterialsRemaining>=3&&club.Install(fin,3),"Detach returns stock and permits reinstalling selected fins");
                Invoke("ShowFriendBuildDetails");await Frames();await Press("friends-build-inventory");await Capture("07-inventory");await Press("modal-close");
                report.stage="Real physics flight";
                foreach(var peer in peers){var member=peer.State.members.First(m=>m.id==peer.ClientId);await peer.SendCommand("submit",HeightScrapDraft.Starter(member));await Until(()=>!peer.CommandPending,"Remote limited blueprint submitted");Check(peer.Failure==null,"Remote selected starter passes authority inventory check");}
                await Press("primary");await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Four actual PhysX flights",90);await Until(()=>all.All(p=>p.Replays.Count==4),"All trajectories received");
                Check(net.Replays.Count==4&&net.Replays.Values.All(c=>c.peak>.1f),"Four actual rockets launch using independently drafted designs");Check(peers.All(p=>p.Replays.All(k=>k.Value.inputHash==net.Replays[k.Key].inputHash&&k.Value.score==net.Replays[k.Key].score&&JsonUtility.ToJson(k.Value)==JsonUtility.ToJson(net.Replays[k.Key]))),"All TLS clients share identical authority trajectories and scores");await Capture("08-flight");
                await Until(()=>net.State.phase==HeightMatchPhase.Complete,"Landing and height settlement",110);await Capture("09-results");Check(net.State.members.All(p=>p.roundPoints==0),"Scrap mode ranks height without legacy round points");
                club.Friends.Leave();await Frames();Check(!club.Friends.Active&&s.progress.data.coins==0,"Leaving restores free-workshop progress and coins");Check(club.Install(fin,4)&&club.UI.InstalledCount(fin)==4,"Solo assembly retains unlimited owned-material reuse after leaving draft");Check(JsonUtility.ToJson(original.data)==saved,"Permanent player save unchanged");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(club){club.Friends.Leave();var s=club.session;if(original!=null){s.ClearAssembly();s.progress=original;s.bestHeight=originalBest;if(originalDesign?.saved==true)s.RestoreDesign(originalDesign);s.ResetDesignHistory();}club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;}
                foreach(var peer in peers){peer.Dispose();UnityEngine.Object.Destroy(peer.gameObject);}Application.logMessageReceived-=Log;report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0;report.stage="Finished";Save();running=false;
                Debug.Log("SCRAP DRAFT passed="+report.passed+" phone="+report.phone+" checks="+report.checks.Count+" failure="+report.failure);SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);EditorApplication.isPlaying=false;
            }
        }
        sealed class Harness
        {
            public double now;public HeightMatchRoom room;public Dictionary<string,int> seq=new Dictionary<string,int>();
            public Harness(RocketPartDefinition[] catalog,int count=4,HeightMatchMode mode=HeightMatchMode.ScrapDraft)
            {room=new HeightMatchRoom(catalog,()=>now,mode);for(int i=0;i<count;i++){string id="p"+i;room.Join(id,id,out _);seq[id]=0;Cmd(id,"confirm");}Cmd("p0","start");}
            public bool Cmd(string id,string action,SavedDesign design=null,int? step=null)=>room.Command(id,++seq[id],action,room.State.round,design,out _,step??room.State.draftStep);
            public void Step(double seconds){now+=seconds;foreach(var p in room.State.members)room.Heartbeat(p.id);room.Tick();}
        }
        static void Rules(RocketPartDefinition[] catalog)
        {
            for(int players=2;players<=4;players++)
            {
                var h=new Harness(catalog,players);var state=h.room.State;Check(state.phase==HeightMatchPhase.Drafting&&state.draftOrder.Distinct().Count()==players,"Authority creates common random order "+players+"p");
                var order=state.draftOrder.ToArray();Check(!h.Cmd(order[1],"draft-pick/B01"),"Out-of-turn pick rejected");Check(!h.Cmd(order[0],"draft-pick/F01"),"Mandatory bottle round cannot steal another category");Check(!h.Cmd(order[0],"draft-pick/B01",step:99),"Stale draft turn rejected");Check(!h.Cmd(order[0],"submit",HeightMatchRules.Starter(catalog)),"Cannot submit or edit during draft");
                string first=state.DraftTurn;Check(h.Cmd(first,"draft-pick/B01"),"Current player can choose a bottle");int seq=h.seq[first];Check(h.room.Command(first,seq,"draft-pick/B01",1,null,out _,0)&&state.draftStep==1,"Duplicate command does not consume another shared item");
                while(state.phase==HeightMatchPhase.Drafting)
                {
                    int step=state.draftStep,round=HeightScrapDraft.PickRound(state);string expected=round%2==1?order[step%players]:order[players-1-step%players];Check(state.DraftTurn==expected,"Snake order "+players+"p step "+step);
                    string pick=Choice(state);Check(h.Cmd(state.DraftTurn,"draft-pick/"+pick),"Atomic authorized pick step "+step);
                }
                Check(state.draftStep==players*6&&state.phase==HeightMatchPhase.Building,"Six common selections then shared build phase "+players+"p");
                Check(state.draftPool.All(stock=>stock.initial*stock.packSize==stock.remaining*stock.packSize+state.members.Sum(p=>HeightScrapDraft.Owned(p,stock.definitionId))),"No shared stock duplicated or lost "+players+"p");
                foreach(var p in state.members)
                {
                    var d=HeightScrapDraft.Starter(p);Check(HeightMatchRules.Validate(d,catalog,out _,out _,state.Budget)&&HeightScrapDraft.ValidateInventory(d,p,out _),"Every player has legal bottle and nozzle "+players+"p "+p.id);
                    var illegal=d.Copy();illegal.tape=p.materials.Any(m=>m.definitionId=="R02")?"R01":"R02";if(HeightScrapDraft.Owned(p,illegal.tape)==0)Check(!h.Cmd(p.id,"submit",illegal),"Authority rejects unselected tape");
                    if(HeightScrapDraft.Owned(p,"F01")==3)
                    {
                        var over=d.Copy();var body=catalog.First(x=>x.id==d.pieces[0].id);
                        for(int i=0;i<4;i++)over.pieces.Add(new BlueprintPart{id="F01",slot=10+i,freePose=true,position=Quaternion.Euler(0,i*90,0)*new Vector3(.067f,-body.height*.25f,0),rotation=Quaternion.Euler(0,i*90,0)});
                        Check(HeightMatchRules.Validate(over,catalog,out _,out _,state.Budget)&&!h.Cmd(p.id,"submit",over),"Authority rejects physically legal but over-allocation fourth fin");
                    }
                    int fins=HeightScrapDraft.Owned(p,"F01");var duplicate=d.Copy();for(int i=0;i<fins+1;i++)duplicate.pieces.Add(new BlueprintPart{id="F01"});Check(!HeightScrapDraft.ValidateInventory(duplicate,p,out _),"Inventory counts every fin instance");
                }
            }
            var timer=new Harness(catalog,2);int oldStep=timer.room.State.draftStep;string current=timer.room.State.DraftTurn;timer.Step(15);Check(timer.room.State.draftStep==oldStep+1,"Timeout picks one material and advances once");Check(!timer.Cmd(current,"draft-pick/B01",step:oldStep),"Late timed-out pick cannot consume next turn");
            while(timer.room.State.phase==HeightMatchPhase.Drafting)timer.Step(15);Check(timer.room.State.members.All(p=>HeightScrapDraft.ValidateInventory(HeightScrapDraft.Starter(p),p,out _)),"All-timeout draft still gives every player a usable rocket");
            var gone=new Harness(catalog,2);gone.room.Disconnect("p1");gone.Step(10);Check(gone.room.Resume("p1"),"Draft participant can reconnect within grace window");gone.room.Disconnect("p0");gone.now+=31;gone.room.Heartbeat("p1");gone.room.Tick();Check(gone.room.State.phase==HeightMatchPhase.Closed,"Lost host closes draft without a champion");
            foreach(var mode in HeightMatchModes.Choices.Where(m=>m!=HeightMatchMode.ScrapDraft&&m!=HeightMatchMode.TeamCoop))Check(new Harness(catalog,2,mode).room.State.phase==HeightMatchPhase.Building,"Existing mode still starts direct assembly: "+mode);
        }
    }
}
#endif
