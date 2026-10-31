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
    // Real room, TLS clients, authority scores and replay cameras; isolated temporary player save.
    [InitializeOnLoad]public static class HeightFriendUIValidation
    {
        [Serializable]sealed class Report{public bool passed,phone,build=false;public string failure;public List<string> checks=new List<string>(),errors=new List<string>(),warnings=new List<string>();public List<Layout> layouts=new List<Layout>();}
        [Serializable]sealed class Layout{public string view;public float width,height,fixedHudFraction;public int buttons;public List<string> issues=new List<string>();}
        static Report report;static HeightWorkshop club;static string folder;static bool running;
        static HeightFriendUIValidation(){EditorApplication.playModeStateChanged+=p=>
        {
            if(p==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.FriendUI.Armed",false)){SessionState.SetBool("JRC.FriendUI.Armed",false);EditorApplication.delayCall+=Run;}
            if(p==PlayModeStateChange.EnteredEditMode&&SessionState.GetBool("JRC.FriendUI.Restore",false)){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,SessionState.GetBool("JRC.FriendUI.OldPhone",false));SessionState.SetBool("JRC.FriendUI.Restore",false);}
        };}
        [MenuItem("Junkyard Rocket Club/Validation/Friends UI PC (no build)")]public static void PC()=>Start(false);
        [MenuItem("Junkyard Rocket Club/Validation/Friends UI Phone (no build)")]public static void Phone()=>Start(true);
        public static void Start(bool phone)
        {
            if(EditorApplication.isPlaying||running)throw new InvalidOperationException("Stop the current Play session before UI validation");
            HeightWorkshopEditor.Open();SessionState.SetBool("JRC.FriendUI.OldPhone",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));SessionState.SetBool("JRC.FriendUI.Restore",true);
            EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,phone);WorkshopPhonePreview.SetSize(phone?1704:1600,phone?786:900);
            SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.FriendUI.Armed",true);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();EditorApplication.isPlaying=true;
        }
        static async Task Frames(int count=4){for(int i=0;i<count;i++){int f=Time.frameCount;do{await Task.Yield();}while(Time.frameCount==f);}}
        static async Task Until(Func<bool> test,string name,float seconds=60){double end=EditorApplication.timeSinceStartup+seconds;while(!test()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name);await Frames(1);}}
        static void Check(bool test,string name){if(!test)throw new InvalidOperationException(name);report.checks.Add(name);}
        static VisualElement Root=>club.UI.Document.rootVisualElement;
        static Button MatchPrimary=>Root.Q<Button>("friends-primary")??Root.Q<Button>("primary");
        static async Task Press(string name)
        {
            if(name=="friends-primary"&&club.Friends.Editing)name="primary";
            var button=Root.Q<Button>(name);Check(button!=null&&HeightWorkshopUI.Visible(button)&&button.enabledInHierarchy,"Operable UI action: "+name);
            var commands=(Dictionary<Button,Action>)typeof(HeightWorkshopUI).GetField("commands",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(club.UI);commands[button]();club.UI.Refresh();await Frames();
        }
        static bool Inside(Rect r,Rect s)=>r.xMin>=s.xMin-1&&r.xMax<=s.xMax+1&&r.yMin>=s.yMin-1&&r.yMax<=s.yMax+1;
        static void Capture(string name)
        {var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.Destroy(image);}
        static void LayoutCheck(string view)
        {
            var safe=Root.Q("height-hud").worldBound;var row=new Layout{view=view,width=safe.width,height=safe.height};report.layouts.Add(row);
            var layer=Root.Q("friends-layer");var controls=layer.Query<Button>().ToList().Where(HeightWorkshopUI.Visible).ToList();if(club.UI.ModalOpen)controls=Root.Q("modal-dialog").Query<Button>().ToList().Where(HeightWorkshopUI.Visible).ToList();
            if(!club.UI.ModalOpen&&HeightWorkshopUI.Visible(Root.Q("top-bar")))controls.AddRange(Root.Q("top-bar").Query<Button>().ToList().Where(HeightWorkshopUI.Visible));
            if(club.Friends.Editing&&!club.UI.ModalOpen)controls.Add(Root.Q<Button>("primary"));
            controls=controls.Where(b=>b!=null).Distinct().ToList();
            foreach(var b in controls)
            {if(!Inside(b.worldBound,safe))row.issues.Add("outside-safe:"+b.name);if(b.worldBound.height<(report.phone?49:43))row.issues.Add("short-target:"+b.name+"/"+b.worldBound.height);}
            foreach(var b in controls.Where(b=>b.ClassListContains("friend-icon-button")))
            {var icon=b.Q<HeightIcon>();if(icon!=null&&b.resolvedStyle.paddingLeft<icon.layout.width+icon.resolvedStyle.left+4)row.issues.Add("icon-overlaps-caption:"+b.name);}
            var sheet=Root.Q("friends-panel");if(sheet!=null&&HeightWorkshopUI.Visible(sheet)&&!report.phone)
            {if(sheet.worldBound.width>safe.width*.9f||sheet.resolvedStyle.backgroundColor.a<.95f)row.issues.Add("sheet-not-in-centered-paper-panel");}
            var inspect=Root.Q("friends-inspector");if(inspect!=null&&HeightWorkshopUI.Visible(inspect)&&inspect.worldBound.width>safe.width*.45f)row.issues.Add("inspector-not-compact");
            foreach(var b in controls.Where(b=>b.ClassListContains("friend-button")&&!string.IsNullOrEmpty(b.text)))
            {float text=b.MeasureTextSize(b.text,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x;float available=b.worldBound.width-b.resolvedStyle.paddingLeft-b.resolvedStyle.paddingRight-2;if(text>available+3)row.issues.Add("button-text-clipped:"+b.name+"/"+text+"/"+available);}
            for(int i=0;i<controls.Count;i++)for(int j=i+1;j<controls.Count;j++)if(!controls[i].Contains(controls[j])&&!controls[j].Contains(controls[i])&&controls[i].worldBound.Overlaps(controls[j].worldBound))row.issues.Add("buttons-overlap:"+controls[i].name+"/"+controls[j].name);
            if(club.Friends.Editing&&!club.UI.ModalOpen)
            {var water=Root.Q<Slider>("friends-water");if(!HeightWorkshopUI.Visible(water)||!Inside(water.worldBound,safe))row.issues.Add("water-not-visible-in-safe-HUD");if(!HeightWorkshopUI.Visible(Root.Q("friends-build-rules")))row.issues.Add("rules-not-visible");}
            if(view=="11-flight"||view=="12-follow-self")
            {
                var core=new Rect(safe.x+safe.width*(report.phone?.30f:.28f),safe.y+safe.height*(report.phone?.23f:.22f),safe.width*(report.phone?.44f:.44f),safe.height*(report.phone?.48f:.54f));
                float area=0;foreach(var id in new[]{"friends-phase","friends-menu","friends-heights","friends-camera"}){var e=Root.Q(id);if(e==null||!HeightWorkshopUI.Visible(e))continue;area+=e.worldBound.width*e.worldBound.height;if(core.Overlaps(e.worldBound))row.issues.Add("fixed-HUD-in-core:"+id);}
                row.fixedHudFraction=area/(safe.width*safe.height);if(row.fixedHudFraction>.15f)row.issues.Add("fixed-HUD-area:"+row.fixedHudFraction);
            }
            row.buttons=controls.Count;
            if(view.Contains("building")&&!club.UI.ContextOpen)
            {var parts=Root.Q("selection-panel");var inspector=Root.Q("friends-inspector");if(inspector!=null&&HeightWorkshopUI.Visible(parts)&&parts.worldBound.Overlaps(inspector.worldBound))row.issues.Add("parts-overlap-inspector");}
            Capture(view);Check(row.issues.Count==0,"Safe area, target size and layout: "+view+" "+string.Join(",",row.issues));
        }
        static void Log(string message,string stack,LogType type)
        {if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);else if(type==LogType.Warning&&message.Contains("HeightFriendsStyles"))report.warnings.Add(message);}
        static async void Run()
        {
            running=true;report=new Report();Application.logMessageReceived+=Log;var peers=new List<HeightLanSession>();WorkshopSession s=null;ClubProgress original=null;SavedDesign design=null;string save=null;float best=0;string oldLocale=ClubLocale.Preference;bool hadName=PlayerPrefs.HasKey("JRC.Friends.PlayerName");string oldName=PlayerPrefs.GetString("JRC.Friends.PlayerName","");
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"Boot");s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;await Frames(12);report.phone=s.rig.touch;
                string project=Path.GetDirectoryName(Application.dataPath);int vp=project.IndexOf("/Library/VP/",StringComparison.Ordinal);if(vp>=0)project=project.Substring(0,vp);
                folder=Path.GetFullPath(Path.Combine(project,"../Design/MultiplayerV39/"+(report.phone?"Phone":"PC")));Directory.CreateDirectory(folder);
                original=s.progress;design=s.CaptureDesign();save=JsonUtility.ToJson(original.data);best=s.bestHeight;
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"friend-ui-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
                s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));s.ResetDesignHistory();
                if(report.phone){club.UI.EditorSafeArea=new Rect(Screen.width*59f/852,Screen.height*21f/393,Screen.width*(852-118f)/852,Screen.height*(393-21f)/393);WorkshopIOSDevice.EditorViewPoints=new Vector2(852,393);}
                club.UI.Refresh();await Frames();var soloMaterials=Root.Q("selection-panel").worldBound;string soloWalletTooltip=Root.Q("points").tooltip??"";var soloBrowserMode=Root.Q<ScrollView>("part-browser").mode;string soloCategoryParent=Root.Q("category-scroll").parent.name;await Press("friends-open");await Frames(12);LayoutCheck("01-entry");
                await Press("friends-manual");var inviteInput=Root.Q<TextField>("friends-invite");inviteInput.value="not-an-invite";Check(!Root.Q<Button>("friends-join").enabledInHierarchy,"Malformed invite cannot be joined");
                await Press("friends-entry-back");Root.Q<TextField>("friends-name").value="试飞搭子";await Press("friends-host");await Press("friends-mode-ClassicBudget");
                var password=Root.Q<TextField>("friends-create-password");Check(password.isPasswordField,"Room password is masked");password.value="abc";Check(!Root.Q<Button>("friends-create-confirm").enabledInHierarchy,"Short room passwords cannot be created");password.value="fixture-room-39";await Frames(10);LayoutCheck("01b-create-password");
                await Press("friends-create-confirm");await Until(()=>club.Friends.Network?.Connected==true,"Host connection");var net=club.Friends.Network;
                Check(net.HasPassword&&!net.Invite.Contains("fixture-room-39"),"Password stays out of copied invitation addresses");
                foreach(var wrong in new[]{"","incorrect"})
                {var rejected=new GameObject("Rejected password peer").AddComponent<HeightLanSession>();peers.Add(rejected);rejected.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await rejected.Join(net.Invite,"拒绝测试",wrong);await Until(()=>rejected.Failure!=null,"Password rejected");Check(!rejected.Connected&&net.State.members.Count==1,"Missing or incorrect password cannot enter the room");await rejected.LeaveRoom();peers.Remove(rejected);UnityEngine.Object.Destroy(rejected.gameObject);}
                Check(!MatchPrimary.enabledInHierarchy,"Host needs a second player");
                for(int i=0;i<3;i++)
                {
                    var peer=new GameObject("UI validation TLS peer "+i).AddComponent<HeightLanSession>();peers.Add(peer);peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await peer.Join(net.Invite,new[]{"松果","阿风","小鱼"}[i],"fixture-room-39");await Until(()=>peer.Connected,"Peer welcome");await Frames(6);
                    if(i==0){LayoutCheck("02-lobby-two");Check(net.State.members.Count==2,"Two real network members");}
                }
                await Until(()=>net.State.members.Count==4,"Four members");await Frames(8);LayoutCheck("03-lobby-four");
                var reconnecting=peers[0];string resumedId=reconnecting.ClientId;
                ((IDisposable)typeof(HeightLanSession).GetField("connection",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(reconnecting)).Dispose();
                await Until(()=>!reconnecting.Connected,"Connection interruption");await Until(()=>reconnecting.Connected,"Authenticated resume without re-entering password");
                Check(reconnecting.ClientId==resumedId&&net.State.members.Count==4,"Protected room reconnect preserves the authenticated identity");
                Check(Root.Query<VisualElement>(className:"friend-player-ticket").ToList().Count(e=>HeightWorkshopUI.Visible(e))==4,"Four visible lobby seats");
                var seats=net.State.members.ToDictionary(p=>p.id,p=>p.seat);var departing=peers[0];await departing.LeaveRoom();await Until(()=>net.State.members.Count==3,"Voluntary lobby departure");
                var replacement=new GameObject("Replacement UI validation peer").AddComponent<HeightLanSession>();replacement.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);peers[0]=replacement;await replacement.Join(net.Invite,"新松果","fixture-room-39");await Until(()=>replacement.Connected&&replacement.State.members.Count==4&&net.State.members.Count==4,"Replacement joins room");
                Check(net.State.members.Where(p=>seats.ContainsKey(p.id)).All(p=>p.seat==seats[p.id]),"Existing player numbers remain stable after another player leaves");
                Check(replacement.State.members.All(p=>net.State.members.Single(m=>m.id==p.id).seat==p.seat),"Late joiner sees the same authority-assigned player numbers");UnityEngine.Object.Destroy(departing.gameObject);await Frames(6);LayoutCheck("03b-lobby-replacement");
                foreach(var p in peers){await p.SendCommand("confirm");await Until(()=>!p.CommandPending,"Peer confirmation");}await Until(()=>MatchPrimary.enabledInHierarchy,"Host ready");
                await Press("friends-rules");LayoutCheck("04-rules");await Press("modal-close");
                ClubLocale.Select("en",false);club.UI.Refresh();await Frames(8);LayoutCheck("04b-lobby-English");ClubLocale.Select("de",false);club.UI.Refresh();await Frames(8);LayoutCheck("04c-lobby-German");ClubLocale.Select("zh-Hans",false);
                s.progress.data.uiScale=1.5f;club.UI.Refresh();await Frames(8);LayoutCheck("05-lobby-large");s.progress.data.uiScale=1;club.UI.Refresh();await Frames(5);
                await Press("friends-primary");await Until(()=>club.Friends.Editing,"Common build starts");club.UI.Refresh();await Frames(10);LayoutCheck("06-building");
                var bounds=club.Build.LocalBounds();int framed=0;
                for(int i=0;i<8;i++){var point=s.rig.view.WorldToViewportPoint(s.bottle.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));if(point.z>0&&club.UI.BenchArea.Contains(new Vector2(point.x,point.y)))framed++;}
                Check(framed==8,"Entire assembled rocket fits the unobstructed camera workspace");
                Check(Root.Q<ScrollView>("part-browser").mode==soloBrowserMode,"Multiplayer reuses single-player material scrolling mode");
                Check(Root.Q("selection-panel").worldBound==soloMaterials&&Root.Q("category-scroll").parent.name==soloCategoryParent,"Multiplayer keeps the single-player material tray bounds and category parent");
                Check(!(Root.Q("friends-build-info") is Button),"Round status is passive and does not duplicate the room menu");
                Root.Q<Slider>("friends-water").value=.5f;Check(Mathf.Abs(s.fill-.5f)<.001f,"Visible water slider changes the real blueprint water level");LayoutCheck("07-power");await Press("friends-build-rules");LayoutCheck("07a-build-rules");await Press("modal-close");club.Friends.SetFill(.35f);
                var starter=club.Friends.Submission();s.RestoreDesign(starter.Copy());
                var missing=starter.Copy();missing.pieces.RemoveAll(p=>s.shop.catalog.Any(d=>d.id==p.id&&d.kind==PartKind.Nozzle));Check(s.RestoreDesign(missing),"Restore missing-nozzle fixture");club.UI.Refresh();await Frames(6);Check(!MatchPrimary.enabledInHierarchy,"Cannot submit a rocket without a nozzle");LayoutCheck("07c-missing-nozzle");
                var over=starter.Copy();over.pieces.RemoveAll(p=>s.shop.catalog.Any(d=>d.id==p.id&&d.kind==PartKind.Nose));over.tape="R02";
                over.nodes.Add(new BuildNode{instanceId="ui-j1",definitionId="J01",parentId="root",socket="top"});over.nodes.Add(new BuildNode{instanceId="ui-b1",definitionId="B03",parentId="ui-j1",socket="upper"});over.nodes.Add(new BuildNode{instanceId="ui-j2",definitionId="J01",parentId="ui-b1",socket="top"});over.nodes.Add(new BuildNode{instanceId="ui-b2",definitionId="B03",parentId="ui-j2",socket="upper"});
                Check(s.RestoreDesign(over),"Restore over-budget assembly fixture");club.UI.Refresh();await Frames(6);Check(s.BuildCost>100&&!MatchPrimary.enabledInHierarchy,"Cannot submit a design over the 100-coin budget");LayoutCheck("07d-over-budget");s.RestoreDesign(starter.Copy());club.UI.Refresh();await Frames(8);
                ClubLocale.Select("de",false);club.UI.Refresh();await Frames(8);LayoutCheck("07b-building-German");ClubLocale.Select("zh-Hans",false);
                s.progress.data.uiScale=1.5f;club.UI.Refresh();await Frames(8);LayoutCheck("08-building-large");if(report.phone)Check(Root.Q<Label>("friends-build-round").text.Contains(Mathf.Max(0,100-s.BuildCost)+"/100"),"Compact header keeps match coins visible when the solo wallet is hidden");s.progress.data.uiScale=1;club.UI.Refresh();await Frames(6);
                await Press("friends-primary");await Until(()=>club.Friends.Member.submitted,"Authority accepts UI submit");await Frames(6);LayoutCheck("09-submitted");Check(!HeightWorkshopUI.Visible(Root.Q("selection-panel")),"Submitted design cannot still expose active installation controls");
                await Press("friends-primary");await Until(()=>club.Friends.Editing,"Withdraw submission");await Frames(6);Check(HeightWorkshopUI.Visible(Root.Q("selection-panel")),"Withdrawing restores actual assembly UI");
                for(int round=1;round<=3;round++)
                {
                    await Until(()=>net.State.phase==HeightMatchPhase.Building&&net.State.round==round,"Build round "+round);await Press("friends-primary");await Until(()=>club.Friends.Member.submitted,"Submit round "+round);
                    foreach(var p in peers){await p.SendCommand("submit",starter.Copy());await Until(()=>!p.CommandPending,"Peer submits");}
                    await Until(()=>net.State.phase==HeightMatchPhase.Countdown||net.State.phase==HeightMatchPhase.Flying,"Synchronized launch");
                    if(round==1&&net.State.phase==HeightMatchPhase.Countdown){await Frames(6);Check(HeightWorkshopUI.Visible(Root.Q("countdown-panel"))&&!HeightWorkshopUI.Visible(Root.Q("countdown-cancel"))&&Root.Q("friends-launch-cue")==null,"Multiplayer uses the single-player countdown without local cancellation");Check(!Root.Query<Button>(className:"friend-world-tag").ToList().Where(HeightWorkshopUI.Visible).Any(b=>b.worldBound.Overlaps(Root.Q("countdown-panel").worldBound)),"Player tags avoid the shared countdown");LayoutCheck("10-countdown");}
                    await Until(()=>net.State.phase==HeightMatchPhase.Flying,"Real replay playback");await Frames(15);
                    if(round==1)
                    {
                        LayoutCheck("11-flight");Check(Root.Query<Button>(className:"friend-world-tag").ToList().Any(HeightWorkshopUI.Visible),"World tags follow actual spectator actors");
                        await Press("friends-view-self");await Frames(8);LayoutCheck("12-follow-self");await Press("friends-view-wide");
                        var other=Root.Query<Button>(className:"friend-world-tag").ToList().First(b=>b.name!="friend-tag-"+club.Friends.Member.seat&&HeightWorkshopUI.Visible(b));await Press(other.name);Check(other.ClassListContains("friend-selected")&&!Root.Q("friends-view-wide").ClassListContains("friend-selected"),"Following another player does not claim all-player camera mode");await Press("friends-view-wide");
                    }
                    await Until(()=>net.State.phase==(round==3?HeightMatchPhase.Complete:HeightMatchPhase.Results),"Authority confirms results");await Frames(8);LayoutCheck(round==3?"15-final":"13-result-"+round);
                    var me=club.Friends.Member;Check(Root.Q<Label>("friends-metric").text.Contains(round==3?me.totalPoints.ToString():(me.roundScore*.1f).ToString("F1")),"Result metric matches authority round "+round);
                    if(round<3){await Press("friends-primary");await Until(()=>club.Friends.Member.nextReady,"Ready acknowledged");Check(!MatchPrimary.enabledInHierarchy,"Next-round ready waits for other players");foreach(var p in peers){await p.SendCommand("next");await Until(()=>!p.CommandPending,"Peer next ready");}}
                }
                s.progress.data.uiScale=1.5f;club.UI.Refresh();await Frames(8);LayoutCheck("16-final-large");s.progress.data.uiScale=1;club.UI.Refresh();await Frames(4);
                await Press("friends-menu");await Press("friends-match-data");Check(Root.Q("modal-body").Query<Label>().ToList().Any(l=>l.text.Contains((club.Friends.Member.totalHeight*.1f).ToString("F1"))),"Match data reads actual total height");await Press("modal-close");
                await Press("friends-primary");await Until(()=>club.Friends.InRoom,"Return to same room");foreach(var p in peers){await p.SendCommand("return-room");await Until(()=>!p.CommandPending,"Peer returns to room");}await Until(()=>net.State.phase==HeightMatchPhase.Lobby,"All return to room lobby");await Press("friends-leave");await Press("modal-confirm");await Until(()=>!club.Friends.Active,"Explicit exit to workshop");club.UI.Refresh();await Frames(10);LayoutCheck("17-workshop-restored");
                if(report.phone){WorkshopPhonePreview.SetSize(1334,750);club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=new Vector2(667,375);}
                var remoteHost=new GameObject("Guest UI validation authority").AddComponent<HeightLanSession>();peers.Add(remoteHost);remoteHost.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await remoteHost.Host("远端房主");await Until(()=>remoteHost.Connected,"Remote host ready");await club.Friends.Enter(false,remoteHost.Invite,"客人");await Until(()=>club.Friends.Network.Connected&&club.Friends.Network.State.members.Count==2,"Guest joins authority");club.UI.Refresh();await Frames(10);LayoutCheck("18-guest-small");
                await Press("friends-primary");await Until(()=>club.Friends.Member.confirmed,"Guest confirmation");await Press("friends-primary");await Until(()=>!club.Friends.Member.confirmed,"Guest cancels readiness");
                await remoteHost.LeaveRoom();await Until(()=>!club.Friends.Network.Connected,"Authority connection closed");club.UI.Refresh();await Frames(8);LayoutCheck("19-reconnecting");
                await Until(()=>club.Friends.Network.State.phase==HeightMatchPhase.Closed,"Reconnect window expires",40);club.UI.Refresh();await Frames(8);LayoutCheck("20-closed");await Press("friends-primary");await Until(()=>!club.Friends.Active,"Leave closed room");await Press("friends-entry-back");club.UI.Refresh();await Frames(6);
                Check(Inside(Root.Q("friends-open").worldBound,Root.Q("height-hud").worldBound),"Friends entry remains inside the restored single-player safe HUD");
                Check((Root.Q("points").tooltip??"")==soloWalletTooltip,"Wallet help returns to the single-player currency context");
                Check(!Root.Q("height-hud").ClassListContains("friend-match"),"Friend-specific styles removed after leaving");Check(HeightWorkshopUI.Visible(Root.Q("top-bar")),"Single-player tools restored after leaving");Check(JsonUtility.ToJson(original.data)==save,"Original player save and coins unchanged");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                if(club&&club.Friends.Active)club.Friends.Leave();foreach(var p in peers)if(p){await p.LeaveRoom();UnityEngine.Object.Destroy(p.gameObject);}
                if(s&&original!=null){s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=original;s.bestHeight=best;club.Back();if(design?.saved==true)s.RestoreDesign(design);s.ResetDesignHistory();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;}
                ClubLocale.Select(oldLocale,false);if(hadName)PlayerPrefs.SetString("JRC.Friends.PlayerName",oldName);else PlayerPrefs.DeleteKey("JRC.Friends.PlayerName");
                report.passed&=report.errors.Count==0&&report.warnings.Count==0;Application.logMessageReceived-=Log;
                if(folder!=null)File.WriteAllText(Path.Combine(folder,"ui-validation.json"),JsonUtility.ToJson(report,true));Debug.Log("FRIEND UI passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);running=false;EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
