#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class HeightItemInteractionValidation:MonoBehaviour
    {
        [Serializable] sealed class Report {public bool passed;public List<string> checks=new List<string>(),errors=new List<string>(),trace=new List<string>();public string failure;}
        Report report=new Report();HeightWorkshop club;WorkshopSession session;ClubProgress original;VisualElement root;ScrollView browser;
        Action<int,int> resize;Touchscreen touch;Mouse mouse,previewMouse;InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        bool inputSettingsSaved;
        string folder;int id;Vector2 last;bool mobile;
        readonly List<InputDevice> pausedDevices=new List<InputDevice>();
        RocketPartDefinition D(string key)=>session.shop.catalog.First(d=>d.id==key);
        void Check(bool okay,string message){if(!okay){if(folder!=null)Capture("failure");for(int p=0;p<32;p++){var capture=PointerCaptureHelper.GetCapturingElement(root.panel,p);if(capture!=null)report.trace.Add("FAIL capture "+p+" "+capture);}throw new Exception(message);}report.checks.Add(message);}
        void Log(string m,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(m);}
        public void Begin(Action<int,int> setSize){resize=setSize;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Settle(int frames=8){club.UI.Refresh();for(int i=0;i<frames;i++)yield return null;yield return new WaitForEndOfFrame();}
        Vector2 ScreenPoint(Vector2 panel)=>new Vector2(panel.x/root.resolvedStyle.width*Screen.width,Screen.height-panel.y/root.resolvedStyle.height*Screen.height);
        void Send(Phase phase,Vector2 point)
        {
            if(mobile)InputSystem.QueueStateEvent(touch,new TouchState{touchId=id,phase=phase,position=point,delta=point-last,pressure=phase==Phase.Ended||phase==Phase.Canceled?0:1});
            else InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)(phase==Phase.Began||phase==Phase.Moved?1:0)});
            last=point;
        }
        IEnumerator TapPoint(Vector2 point)
        {id++;last=point;Send(Phase.Began,point);yield return null;yield return null;Send(Phase.Ended,point);yield return null;yield return null;yield return Settle(3);}
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available pointer action "+name);
            var scroller=b.GetFirstAncestorOfType<ScrollView>();scroller?.ScrollTo(b);yield return Settle(3);
            var picked=root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Pointer hits "+name+" (actual "+picked+")");
            yield return TapPoint(ScreenPoint(b.worldBound.center));
        }
        IEnumerator Swipe(Vector2 from,Vector2 to,int steps=10,bool cancel=false)
        {
            id++;last=ScreenPoint(from);Send(Phase.Began,last);yield return null;yield return null;
            for(int i=1;i<=steps;i++){Send(Phase.Moved,ScreenPoint(Vector2.Lerp(from,to,i/(float)steps)));yield return null;yield return null;}
            Send(cancel?Phase.Canceled:Phase.Ended,last);yield return null;yield return null;yield return new WaitForSecondsRealtime(.25f);
        }
        void Capture(string name){var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
        int Attached=>session.parts.Count(p=>p.attached);
        int Fins=>session.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin);
        WorkshopPart VisibleFin()=>session.parts.FirstOrDefault(p=>p.attached&&p.definition.kind==PartKind.Fin&&Physics.Raycast(session.rig.view.ScreenPointToRay(session.rig.view.WorldToScreenPoint(p.GetComponent<Collider>().bounds.center)),out var hit,20)&&hit.collider.GetComponentInParent<WorkshopPart>()==p);
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();session=club.session;root=club.UI.Document.rootVisualElement;browser=root.Q<ScrollView>("part-browser");mobile=club.UI.Touch;original=session.progress;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/ItemInteractionV9/"+(mobile?"Phone":"PC")));Directory.CreateDirectory(folder);
            session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-items-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.owned=session.shop.catalog.Select(d=>d.id).ToList();session.progress.data.coins=10000;session.progress.data.tutorialSkipped=true;
            session.ClearAssembly();club.Install(D("B02"),1);club.Install(D("P01"),1);
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;inputSettingsSaved=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(mobile)touch=InputSystem.AddDevice<Touchscreen>("Workshop real touch event validation");else mouse=InputSystem.AddDevice<Mouse>("Workshop pointer event validation");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){pausedDevices.Add(device);InputSystem.DisableDevice(device);}
            root.RegisterCallback<PointerDownEvent>(e=>report.trace.Add("down "+e.pointerId+" "+e.pointerType+" "+e.target+" "+e.position),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>report.trace.Add("up "+e.pointerId+" "+e.pointerType+" "+e.target+" offset="+browser.scrollOffset),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerMoveEvent>(e=>report.trace.Add("move "+e.pointerId+" "+e.pointerType+" "+e.target+" offset="+browser.scrollOffset),TrickleDown.TrickleDown);
            root.Q<Button>("placement-cancel").clicked+=()=>report.trace.Add("cancel clicked; context="+club.UI.ContextOpen);
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            RestoreInput();
            club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;session.ClearAssembly();session.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log($"ITEM INTERACTION {(report.passed?"PASS":"FAIL")} {report.checks.Count} / {report.failure}");UnityEditor.EditorApplication.isPlaying=false;
        }
        void RestoreInput()
        {
            if(!inputSettingsSaved)return;inputSettingsSaved=false;
            if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
            if(previewMouse!=null&&previewMouse.added)InputSystem.RemoveDevice(previewMouse);
            foreach(var device in pausedDevices)if(device.added)InputSystem.EnableDevice(device);
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
        IEnumerator Run()
        {
            club.UI.ChooseCategory(PartKind.Bottle);yield return Settle();
            Check(browser.mode==(mobile?ScrollViewMode.Horizontal:ScrollViewMode.Vertical),"Browser scroll direction matches its layout");
            if(mobile)
            {
                Check(browser.horizontalScroller.highValue>100,"Eight bottle cards overflow and expose a horizontal scroll range: "+browser.horizontalScroller.highValue);
                var camera=session.rig.view.transform;var position=camera.position;var rotation=camera.rotation;int attached=Attached;
                foreach(string start in new[]{"image","text","gap"})
                {
                    browser.scrollOffset=Vector2.zero;yield return Settle();var viewport=browser.contentViewport.worldBound;
                    var tile=root.Q("part-pages").Children().Last(b=>b.worldBound.xMax<viewport.xMax&&b.worldBound.xMin>viewport.xMin);
                    Vector2 from=start=="gap"?new Vector2(tile.worldBound.xMax+3,tile.worldBound.center.y):tile.Q(start=="image"?"":null,className:start=="image"?"part-thumb":"tile-name").worldBound.center;
                    yield return Swipe(from,new Vector2(viewport.xMin+8,from.y),start=="text"?24:8);
                    Check(browser.scrollOffset.x>20,"Touch starting on "+start+" scrolls cards: "+browser.scrollOffset);
                    Check(!club.UI.ContextOpen&&Attached==attached,"Swiping "+start+" never selects or installs");
                    Check(Vector3.Distance(camera.position,position)<.001f&&Quaternion.Angle(camera.rotation,rotation)<.01f,"Swiping "+start+" does not move the scene camera");
                }
                for(int i=0;i<5&&browser.scrollOffset.x<browser.horizontalScroller.highValue-2;i++)
                {var v=browser.contentViewport.worldBound;yield return Swipe(new Vector2(v.xMax-12,v.center.y),new Vector2(v.xMin+12,v.center.y));}
                Check(browser.scrollOffset.x>browser.horizontalScroller.highValue-8,"Continuous swipes reach the last bottle");
                float saved=browser.scrollOffset.x;club.UI.ChooseCategory(PartKind.Fin);yield return Settle();club.UI.ChooseCategory(PartKind.Bottle);yield return Settle();Check(Mathf.Abs(browser.scrollOffset.x-saved)<8,"Each category restores its browsing position");
                var area=browser.contentViewport.worldBound;yield return Swipe(new Vector2(area.xMin+20,area.center.y),new Vector2(area.xMax-20,area.center.y),8,true);
                yield return Tap("part-B01");Check(club.UI.ContextOpen&&HeightWorkshopUI.Visible(root.Q("placement-bar")),"Touch cancellation leaves browsing and selection usable");club.UI.CancelSelection();
            }
            else
            {
                Check(browser.verticalScroller.highValue>0,"PC bottle grid has a vertical scrolling range");var point=ScreenPoint(browser.contentViewport.worldBound.center);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,scroll=new Vector2(0,-120)});yield return null;yield return null;yield return Settle();
                Check(browser.scrollOffset.y>0,"Native mouse wheel scrolls the PC grid");
                browser.scrollOffset=Vector2.zero;yield return Settle();
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point,scroll=new Vector2(3.5f,-15.5f)});yield return null;yield return null;yield return Settle();
                Check(browser.scrollOffset.y>0,"Fractional two-axis trackpad-style scroll events scroll the PC grid");
            }
            club.UI.ChooseCategory(PartKind.Fin);yield return Settle();yield return Tap("part-F01");
            Check(club.UI.ContextOpen&&!HeightWorkshopUI.Visible(root.Q("install")),"Owned parts have no duplicate install button");
            Check(root.Q("part-pages").Children().All(HeightWorkshopUI.Visible),"Selecting a part keeps every card visible");
            if(mobile)
            {yield return Tap("placement-count");yield return Tap("quantity-choice-2");Check(root.Q<Button>("placement-count").text=="2 片对称","Symmetry control changes the requested group size");yield return Tap("placement-count");yield return Tap("quantity-choice-3");}
            yield return Tap("socket-0");Check(Fins==3&&!club.UI.ContextOpen,"One tap on the highlighted position installs the symmetric group and closes the inspector");
            yield return Tap("part-F01");Check(HeightWorkshopUI.Visible(root.Q("socket-layer")),"An already installed palette item still prepares a new placement");club.UI.CancelSelection();
            yield return Tap("undo");Check(Fins==0,"One undo removes the whole symmetric group");
            yield return Tap("part-F01");yield return Tap(mobile?"placement-targets":"socket-list");yield return Tap("target-0");Check(Fins==3,"Accessible location list performs the same installation");
            var fin=VisibleFin();
            Check(fin!=null,"A real installed fin is visible for world selection");yield return TapPoint(session.rig.view.WorldToScreenPoint(fin.GetComponent<Collider>().bounds.center));
            Check(HeightWorkshopUI.Visible(root.Q("part-context"))&&HeightWorkshopUI.Visible(root.Q("replace-part")),"Tapping the actual rocket edits its selected part");
            Check(!HeightWorkshopUI.Visible(root.Q("edit-controls")),"Detailed adjustment controls start collapsed");
            yield return Tap("selection-adjust");Check(HeightWorkshopUI.Visible(root.Q("move-up")),"Adjust reveals only relevant positioning controls");
            yield return Tap("selection-adjust");yield return Tap("replace-part");yield return Tap("part-F02");yield return Tap("socket-0");
            Check(Fins==3&&session.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).All(p=>p.definition.id=="F02"),"Replace chooses the requested material and replaces the complete existing group");
            fin=VisibleFin();Check(fin!=null,"The replaced fin can be selected on the rocket");yield return TapPoint(session.rig.view.WorldToScreenPoint(fin.GetComponent<Collider>().bounds.center));
            yield return Tap("remove-core");Check(Fins==0,"The simple remove action removes the selected group");
            club.UI.ChooseCategory(PartKind.Tape);yield return Settle();yield return Tap("part-R01");yield return Tap("socket-0");Check(session.reinforced,"Tape installs through the same two-step flow");
            var seam=session.bottle.transform.Find("Reinforced seam");Check(seam!=null,"Installed tape has a visible seam");yield return TapPoint(session.rig.view.WorldToScreenPoint(WorkshopArt.VisibleModelBounds(seam.gameObject).center));
            Check(club.UI.Selected.kind==PartKind.Tape&&HeightWorkshopUI.Visible(root.Q("remove-core")),"Tapping the actual main-bottle tape opens its own edit actions");yield return Tap("remove-core");Check(!session.reinforced,"Main-bottle tape can be removed without a palette edit shortcut");
            if(mobile){yield return Responsive();yield return PhoneMousePreview();}else yield return DesktopDrag();
            Capture("finished-workshop");
        }
        IEnumerator DesktopDrag()
        {
            club.UI.ChooseCategory(PartKind.Fin);yield return Settle();
            var tile=root.Q("part-F01");var from=ScreenPoint(tile.worldBound.center);id++;last=from;Send(Phase.Began,from);yield return null;yield return null;
            Send(Phase.Moved,from+Vector2.right*30);yield return Settle();
            Check(club.UI.ContextOpen&&HeightWorkshopUI.Visible(root.Q("socket-0")),"PC mouse drag starts placement");
            var to=ScreenPoint(root.Q("socket-0").worldBound.center);Send(Phase.Moved,to);yield return null;yield return null;Send(Phase.Ended,to);yield return Settle();
            Check(Fins==3&&!club.UI.ContextOpen,"PC drag and drop installs once without a trailing click");yield return Tap("undo");Check(Fins==0,"One undo reverses PC drag installation");
            from=ScreenPoint(tile.worldBound.center);last=from;Send(Phase.Began,from);yield return null;yield return null;Send(Phase.Moved,from+Vector2.right*30);yield return Settle();
            club.UI.SendMessage("OnApplicationFocus",false);Send(Phase.Ended,last);yield return Settle();Check(Fins==0&&!club.UI.ContextOpen,"Focus loss cancels PC dragging without installing");
            yield return Tap("part-F01");yield return Tap("socket-0");Check(Fins==3,"Click installation works again after canceled PC dragging");
        }
        IEnumerator PhoneMousePreview()
        {
            club.UI.ChooseCategory(PartKind.Bottle);yield return Settle();previewMouse=InputSystem.AddDevice<Mouse>("Touch preview mouse pan validation");
            try
            {
                var area=browser.contentViewport.worldBound;var from=ScreenPoint(new Vector2(area.xMax-12,area.center.y));var to=ScreenPoint(new Vector2(area.xMin+12,area.center.y));int before=Attached;
                InputSystem.QueueStateEvent(previewMouse,new MouseState{position=from,buttons=1});yield return null;yield return null;
                for(int i=1;i<=12;i++){InputSystem.QueueStateEvent(previewMouse,new MouseState{position=Vector2.Lerp(from,to,i/12f),buttons=1});yield return null;yield return null;}
                InputSystem.QueueStateEvent(previewMouse,new MouseState{position=to});yield return Settle();
                Check(browser.scrollOffset.x>20,"Mouse dragging also pans the material row in Unity touch preview");
                Check(!club.UI.ContextOpen&&Attached==before,"Preview mouse panning never selects or installs a part");
            }
            finally{if(previewMouse!=null&&previewMouse.added)InputSystem.RemoveDevice(previewMouse);previewMouse=null;}
        }
        IEnumerator Responsive()
        {
            foreach(var size in new[]{new Vector2Int(1334,750),new Vector2Int(2034,1398),new Vector2Int(2670,1878),new Vector2Int(1335,1878)})
            foreach(float scale in new[]{1f,1.5f})foreach(bool left in new[]{false,true})
            {
                resize(size.x,size.y);WorkshopIOSDevice.EditorViewPoints=size.x==1334?Vector2.zero:new Vector2(size.x/3f,size.y/3f);
                session.progress.data.uiScale=scale;session.progress.data.uiLeftHanded=left;club.UI.EditorSafeArea=new Rect(left?size.x*.06f:0, size.y*.025f,size.x*.94f,size.y*.975f);
                club.UI.CancelSelection();club.UI.ChooseCategory(PartKind.Fin);yield return Settle();yield return Tap("part-F01");
                var safe=root.Q("height-hud").worldBound;var bar=root.Q("placement-bar").worldBound;
                Check(bar.xMin>=safe.xMin-1&&bar.yMin>=safe.yMin-1&&bar.xMax<=safe.xMax+1&&bar.yMax<=safe.yMax+1,$"{size} scale {scale} left {left} placement strip fits safe area");
                foreach(string name in new[]{"placement-cancel","placement-targets","placement-info"})
                {var b=root.Q(name);Check(safe.Contains(b.worldBound.center)&&bar.Contains(b.worldBound.center),$"{size} scale {scale} left {left} reachable "+name+" control="+b.worldBound+" bar="+bar+" safe="+safe);}
                if(scale==1&&!left)Capture(size.x+"x"+size.y+"-placement");
                var v=browser.contentViewport.worldBound;float before=browser.scrollOffset.x;
                yield return Swipe(new Vector2(v.xMax-10,v.center.y),new Vector2(v.xMin+10,v.center.y));
                Check(browser.scrollOffset.x>before+5||browser.horizontalScroller.highValue<5,$"{size} scale {scale} left {left} catalog still scrolls while placing");
                yield return Tap("placement-cancel");Check(!club.UI.ContextOpen,"Cancel placement returns to browsing without changing the rocket");
            }
        }
    }
}
#endif
