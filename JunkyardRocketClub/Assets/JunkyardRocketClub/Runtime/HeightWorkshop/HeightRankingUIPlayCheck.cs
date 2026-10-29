#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    // Test data exists only in the Editor. Production defaults to an unavailable service.
    sealed class HeightRankingFixture:IHeightRankingSource
    {
        public event Action Changed;public HeightRankingState state=HeightRankingState.Ready;public bool empty,hold;public SavedDesign design;
        public HeightRankingReceipt receipt;public readonly List<TaskCompletionSource<HeightRankingPage>> pending=new List<TaskCompletionSource<HeightRankingPage>>();
        public void Raise()=>Changed?.Invoke();
        public bool TryGetReceipt(string id,out HeightRankingReceipt value){value=receipt;return value!=null;}
        public Task<HeightRankingPage> ReadAsync(HeightRankingPeriod p,HeightRankingRange r,CancellationToken c)
        {if(hold){var next=new TaskCompletionSource<HeightRankingPage>();pending.Add(next);return next.Task;}return Task.FromResult(Page(p,r));}
        public HeightRankingPage Page(HeightRankingPeriod p,HeightRankingRange range)
        {
            var challenge=new HeightRankingChallenge{id=p==HeightRankingPeriod.Weekly?"editor-week":"editor-all",title=p==HeightRankingPeriod.Weekly?"小瓶，大野心":"一直，向上",summary="相同材料，相同预算。\n你的设计能再高一点吗？",materialPool="基础材料池",budget=60,maximumPressure=48,materials="B02 瓶体、基础喷口、小纸板尾翼、轻质鼻锥、胶带",endsUtc=DateTimeOffset.UtcNow.AddDays(3).ToString("o"),rulesVersion="editor-test",referenceDesign=design};
            var self=new HeightRankingEntry{playerId="self",playerName="我",workName="稳稳号",rank=12,height=33.9f,verified=true,design=design,budgetUsed=56};
            string[] names={"松果","阿澈","小扳手","云杉","慢慢飞","纸飞机","石榴","北岸","小满","零件盒"};string[] works={"纸板追风号","瓶盖计划","借风一号","轻装上阵","午后实验","三片尾翼","汽水也能飞","不倒翁","再试一次","沿着风"};
            float[] heights={45.2f,43.8f,41.6f,39.4f,38.7f,37.1f,36.5f,35.9f,35,34.6f};
            var entries=range==HeightRankingRange.Top?Enumerable.Range(0,10).Select(i=>new HeightRankingEntry{playerId="editor-"+i,playerName=names[i],workName=works[i],height=heights[i],rank=i+1,verified=true,budgetUsed=56,design=design}).ToArray():Enumerable.Range(10,5).Select(i=>i==12?self:new HeightRankingEntry{playerId="editor-"+i,playerName=i==11?"山雀":"社员 "+i,workName="迎风计划",height=i==11?34.2f:34.6f-(i-10)*.6f,rank=i,verified=true,design=design,budgetUsed=52}).ToArray();
            return new HeightRankingPage{state=state,challenge=challenge,entries=empty?Array.Empty<HeightRankingEntry>():entries,self=empty?null:self,nextHeight=34.2f,previewData=true,updatedUtc=DateTimeOffset.UtcNow.ToString("o")};
        }
    }
    public sealed class HeightRankingUIPlayCheck:MonoBehaviour
    {
        [Serializable] sealed class Outcome {public bool passed;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        readonly Outcome outcome=new Outcome();WorkshopSession s;HeightWorkshop club;HeightWorkshopUI ui;VisualElement root;ClubProgress original;HeightRankingFixture source;
        Mouse mouse;Touchscreen touch;Keyboard keyboard;int finger;Action<int,int> resize;string folder;bool restored;float oldScale;
        readonly List<InputDevice> paused=new List<InputDevice>();InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        public void Begin(Action<int,int> setSize){resize=setSize;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        void Log(string message,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)outcome.errors.Add(message);}
        void Check(bool okay,string name){if(!okay){Capture("failure");throw new Exception(name);}outcome.checks.Add(name);}
        IEnumerator Frames(int count=6){ui.Refresh();for(int i=0;i<count;i++)yield return null;if(count>=6)yield return new WaitForSecondsRealtime(.16f);yield return new WaitForEndOfFrame();}
        IEnumerator Wait(Func<bool> done,string name,float seconds=30){float until=Time.realtimeSinceStartup+seconds;while(!done()&&Time.realtimeSinceStartup<until)yield return null;Check(done(),name);}
        void Capture(string name){if(folder==null)return;var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());Destroy(image);}
        Vector2 ScreenPoint(Vector2 p)=>new Vector2(p.x/root.resolvedStyle.width*Screen.width,Screen.height-p.y/root.resolvedStyle.height*Screen.height);
        IEnumerator Gesture(Vector2 a,Vector2 b)
        {
            UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            if(mouse!=null)mouse.MakeCurrent();if(touch!=null)touch.MakeCurrent();yield return Frames(3);
            float focusUntil=Time.realtimeSinceStartup+1.5f;while(UnityEditor.EditorWindow.focusedWindow?.GetType().Name!="GameView"&&Time.realtimeSinceStartup<focusUntil){UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();yield return null;}
            Check(UnityEditor.EditorWindow.focusedWindow?.GetType().Name=="GameView","Native input reaches focused Unity Game view");
            var first=ScreenPoint(a);finger++;if(mouse!=null){InputSystem.QueueStateEvent(mouse,new MouseState{position=first});yield return null;}
            if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=finger,phase=TouchPhase.Began,position=first,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=first,buttons=1});yield return null;yield return null;
            for(int i=1;i<=8;i++){var next=ScreenPoint(Vector2.Lerp(a,b,i/8f));if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=finger,phase=TouchPhase.Moved,position=next,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=next,buttons=1});yield return null;}
            var last=ScreenPoint(b);if(touch!=null)InputSystem.QueueStateEvent(touch,new TouchState{touchId=finger,phase=TouchPhase.Ended,position=last});else InputSystem.QueueStateEvent(mouse,new MouseState{position=last});yield return Frames();
        }
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available native button "+name);b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Frames();
            var picked=root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Pointer can reach "+name);yield return Gesture(b.worldBound.center,b.worldBound.center);
        }
        IEnumerator NativeKey(Key key)
        {yield return new WaitForSecondsRealtime(.17f);InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Frames();}
        bool Shown(string name)=>HeightWorkshopUI.Visible(root.Q(name));
        void Fits(string label)
        {
            var box=root.Q("modal-dialog").worldBound;var safe=root.Q("height-hud").worldBound;
            Check(box.xMin>=safe.xMin-1&&box.xMax<=safe.xMax+1&&box.yMin>=safe.yMin-1&&box.yMax<=safe.yMax+1,label+" sheet fits the safe area");
            foreach(var id in new[]{"ranking-close","ranking-week","ranking-all","ranking-top","ranking-near","ranking-refresh","ranking-join","ranking-rules"})
            {var e=root.Q(id);Check(e.worldBound.yMin>=box.yMin-1&&e.worldBound.yMax<=box.yMax+1&&e.worldBound.xMin>=box.xMin-1&&e.worldBound.xMax<=box.xMax+1,label+" action remains inside panel "+id);if(ui.Touch)Check(e.worldBound.height>=43.5f,label+" touch target >=44 "+id);}
            var scroll=root.Q<ScrollView>("ranking-scroll");Check(scroll.worldBound.height>=45,label+" leaves at least one full row visible");
            Check(scroll.worldBound.yMax<=root.Q("ranking-self").worldBound.yMin+1,label+" list and fixed self row do not overlap");
            var footer=root.Q("ranking-self");foreach(var text in footer.Query<Label>().ToList())if(HeightWorkshopUI.Visible(text))Check(text.worldBound.yMin>=footer.worldBound.yMin-1&&text.worldBound.yMax<=footer.worldBound.yMax+1,label+" self-row text fits "+text.text);
        }
        IEnumerator Run()
        {
            ui.SetRankingSource(null);yield return Tap("ranking-open");Check(ui.RankingOpen&&ui.ModalOpen,"Workshop club entry opens a modal input blocker");
            Check(root.Q("ranking-scroll").childCount==0||root.Q<ScrollView>("ranking-scroll").contentContainer.childCount==0,"Unavailable service never invents opponents");
            Check(!root.Q<Button>("ranking-join").enabledInHierarchy&&root.Q<Label>(className:"ranking-empty-title").text.Contains("尚未开放"),"Shipping fallback explains unopened ranking without pretending a network failure");Capture("unavailable");
            yield return Tap("ranking-rules");Check(root.Q<Label>("ranking-title").text=="规则与材料","Rules replace the list without nesting dialogs");yield return Tap("ranking-back");yield return Tap("ranking-close");Check(!ui.ModalOpen,"Close returns to the existing workshop");
            source=new HeightRankingFixture{design=s.CaptureDesign()};int joined=0;ui.RankingChallengeRequested=_=>joined++;ui.SetRankingSource(source);yield return Tap("ranking-open");yield return Frames();Fits("base");Capture("board");
            var scroll=root.Q<ScrollView>("ranking-scroll");float before=root.Q("ranking-self").worldBound.y;var bounds=scroll.worldBound;
            if(ui.Touch)yield return Gesture(new Vector2(bounds.center.x,bounds.yMax-14),new Vector2(bounds.center.x,bounds.yMin+16));
            else{InputSystem.QueueStateEvent(mouse,new MouseState{position=ScreenPoint(bounds.center),scroll=new Vector2(0,-300)});yield return Frames(12);}
            Check(ui.RankingOpen&&root.Q<Label>("ranking-title").text=="俱乐部排行榜"&&scroll.scrollOffset.y>1,"Real native scroll moves the list without opening a row");Check(Mathf.Abs(root.Q("ranking-self").worldBound.y-before)<.5f,"Self score stays pinned while scrolling");Capture("scrolled");
            yield return Tap("ranking-entry-5");Check(root.Q<Label>("ranking-title").text=="作品记录","An actual row click opens a read-only work detail");Capture("detail");source.Raise();yield return Frames();Check(root.Q<Label>("ranking-title").text=="作品记录","Incoming score updates do not interrupt a work being read");float saved=scroll.scrollOffset.y;
            yield return NativeKey(UnityEngine.InputSystem.Key.Escape);Check(root.Q<Label>("ranking-title").text=="俱乐部排行榜"&&Mathf.Abs(scroll.scrollOffset.y-saved)<1,"Escape returns to the same scroll position");
            yield return Tap("ranking-near");Check(root.Q<ScrollView>("ranking-scroll").contentContainer.childCount==5&&root.Q("ranking-entry-2").ClassListContains("mine"),"Nearby range includes highlighted self and neighboring players");Capture("near");
            yield return Tap("ranking-all");Check(root.Q("ranking-all").ClassListContains("selected")&&root.Q<Label>(className:"ranking-challenge-title").text=="一直，向上","Period tab updates challenge and selection");
            yield return Tap("ranking-rules");yield return Frames();Capture("rules");yield return Tap("ranking-back");
            string design=JsonUtility.ToJson(s.CaptureDesign());yield return Tap("ranking-join");Check(joined==1&&!ui.ModalOpen&&design==JsonUtility.ToJson(s.CaptureDesign()),"Challenge action forwards to its handler once without altering free build");
            source.state=HeightRankingState.Offline;yield return Tap("ranking-open");Check(ui.RankingOpen&&root.Q<Button>("ranking-join")!=null,"Workshop entry can reopen after challenge hand-off");Check(!root.Q<Button>("ranking-join").enabledInHierarchy&&Shown("ranking-banner"),"Offline cached ranks are labelled and cannot start an online challenge");Capture("offline");
            source.state=HeightRankingState.Ready;source.empty=true;source.Raise();yield return Frames();Check(Shown("ranking-empty")&&!Shown("ranking-scroll"),"Empty board has no stale rows");Capture("empty");
            source.empty=false;source.state=HeightRankingState.Error;source.Raise();yield return Frames();Check(Shown("ranking-reconnect")&&!Shown("ranking-scroll"),"Connection error exposes retry without showing stale entries");Capture("error");
            source.state=HeightRankingState.Ready;source.hold=true;source.Raise();yield return Frames();Check(root.Q<Label>(className:"ranking-empty-title").text=="正在取回排名","Loading state is cancellable and has no fabricated score");Capture("loading");
            yield return Tap("ranking-week");int newest=source.pending.Count-1;source.pending[newest].SetResult(source.Page(HeightRankingPeriod.Weekly,HeightRankingRange.Top));yield return Frames();
            source.pending[0].SetResult(source.Page(HeightRankingPeriod.AllTime,HeightRankingRange.Top));yield return Frames();Check(root.Q<Label>(className:"ranking-challenge-title").text=="小瓶，大野心","Late response cannot overwrite newer period selection");
            source.Raise();yield return Frames();yield return Tap("ranking-close");source.pending.Last().SetResult(source.Page(HeightRankingPeriod.AllTime,HeightRankingRange.Top));yield return Frames();Check(!ui.ModalOpen,"Closing cancels UI ownership of an in-flight request");source.hold=false;
            yield return Tap("ranking-open");
            var sizes=ui.Touch?new[]{new Vector2Int(1334,750),new Vector2Int(2532,1170),new Vector2Int(2034,1398)}:new[]{new Vector2Int(1600,900),new Vector2Int(1280,720),new Vector2Int(1024,768)};
            foreach(var size in sizes){resize(size.x,size.y);ui.EditorSafeArea=ui.Touch?new Rect(62,28,size.x-112,size.y-28):(Rect?)null;yield return Frames(12);Fits(size.ToString());Capture(size.x+"x"+size.y);}
            s.progress.data.uiScale=1.5f;yield return Frames(12);Fits("scale-150");Capture("scale-150");s.progress.data.uiScale=1;
            ui.EditorSafeArea=null;resize(ui.Touch?1334:1600,ui.Touch?750:900);yield return Frames(12);yield return Tap("ranking-close");
            Check(!Shown("result-ranking"),"Ordinary free-flight result has no fabricated leaderboard badge");
            Time.timeScale=5;club.Advance();club.SetFill(.3f);club.SetPressure(48);club.Advance();yield return Wait(()=>!s.IsTransferring,"Real rocket mounts");club.Advance();yield return Wait(()=>s.phase==SessionPhase.Result,"One actual flight settles");yield return Wait(()=>club.FlightCamera.ResultsReady&&club.Highlights.Ready,"Result camera and replay seal",15);Time.timeScale=1;yield return Frames();
            Check(!Shown("result-ranking"),"A completed local flight alone still has no official rank");
            source.receipt=new HeightRankingReceipt{flightId=s.LastReport.flightId,challengeId="editor-week",physicsVersion=s.LastReport.physicsVersion,state=HeightRankingReceiptState.Pending};source.Raise();yield return Frames();Check(Shown("result-ranking")&&root.Q<Button>("result-ranking").text.StartsWith("成绩验证中"),"Matching pending receipt appears as verification in progress");Capture("result-pending");
            source.receipt.state=HeightRankingReceiptState.Verified;source.receipt.rank=12;source.receipt.height=s.LastReport.peak;source.receipt.nextHeight=s.LastReport.peak+.3f;source.Raise();yield return Frames();Check(root.Q<Button>("result-ranking").text.Contains("第 12 名"),"Verified matching receipt displays official rank");
            Check(root.Q("result-actions").Query<Button>().ToList().Count(b=>HeightWorkshopUI.Visible(b))==3,"Result retains exactly three primary actions");Capture("result-ranked");
            Check(root.Q("result-ranking").worldBound.yMax<=root.Q("result-actions").worldBound.yMin+1,"Ranking line stays above the three primary actions");
            yield return Tap("result-details");Check(!Shown("result-ranking"),"Expanded analysis does not repeat the ranking badge");yield return Tap("result-details");Check(Shown("result-ranking"),"Returning to short result restores the verified rank");
            yield return Tap("result-ranking");Check(ui.RankingOpen&&root.Q("ranking-week").ClassListContains("selected")&&root.Q("ranking-near").ClassListContains("selected"),"Compact result rank opens matching period and nearby positions");yield return Tap("ranking-close");
            source.receipt.state=HeightRankingReceiptState.Rejected;source.Raise();yield return Frames();Check(Shown("result-ranking")&&root.Q<Button>("result-ranking").text.StartsWith("未通过核验"),"Rejected verification is explicit and never looks like an official rank");
            source.receipt.flightId="another-flight";source.Raise();yield return Frames();Check(!Shown("result-ranking"),"Receipt for another flight is never attached to current result");
            ui.SetRankingSource(null);Check(!Shown("result-ranking"),"Disconnecting the adapter clears a previous badge");
        }
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();s=club.session;ui=club.UI;root=ui.Document.rootVisualElement;original=s.progress;oldScale=Time.timeScale;
            folder=Path.GetFullPath("../Design/LeaderboardV26/UIRegression/"+(ui.Touch?"Phone":"PC"));Directory.CreateDirectory(folder);
            s.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-ranking-ui-"+Guid.NewGuid().ToString("N"),"save.json"),true);s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();
            s.phase=SessionPhase.Build;s.ClearAssembly();s.gasId="air";s.liquid=WorkshopAssets.Active.liquids.First(l=>l.id=="water");s.pressure=0;club.RestorePreparation(0);foreach(var item in new[]{"B02","P01","F01"})Check(club.Install(s.shop.catalog.First(d=>d.id==item),item=="F01"?3:1),"Prepare a real free build for UI regression "+item);ui.CancelSelection();
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard=InputSystem.AddDevice<Keyboard>("Ranking UI keys");if(ui.Touch)touch=InputSystem.AddDevice<Touchscreen>("Ranking UI touch");else mouse=InputSystem.AddDevice<Mouse>("Ranking UI mouse");foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=keyboard&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0){bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){outcome.failure=e.ToString();break;}if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;}
            Restore();outcome.passed=outcome.failure==null&&outcome.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(outcome,true));Debug.Log("RANKING UI "+(outcome.passed?"PASS":"FAIL")+" "+outcome.checks.Count+" / "+outcome.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void Restore()
        {
            if(restored||!s)return;restored=true;ui.RankingChallengeRequested=null;ui.SetRankingSource(null);ui.CloseModal();ui.EditorSafeArea=null;s.ClearAssembly();s.progress=original;Time.timeScale=oldScale;club.FlightCamera.ReturnToBench(true);
            foreach(var device in new InputDevice[]{keyboard,mouse,touch})if(device!=null&&device.added)InputSystem.RemoveDevice(device);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;Application.logMessageReceived-=Log;
        }
        void OnDestroy(){Restore();Application.logMessageReceived-=Log;}
    }
}
#endif
