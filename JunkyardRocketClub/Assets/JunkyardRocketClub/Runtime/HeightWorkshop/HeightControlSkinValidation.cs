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
    public sealed class HeightControlSkinValidation:MonoBehaviour
    {
        [Serializable] sealed class Report{public bool passed;public List<string> checks=new List<string>(),errors=new List<string>();public string failure;}
        Report report=new Report();HeightWorkshop club;WorkshopSession session;ClubProgress original;VisualElement root;Action<int,int> resize;
        Touchscreen touch;Mouse mouse;bool mobile,restoreInput;int pointer;Vector2 last;string folder;
        readonly List<InputDevice> paused=new List<InputDevice>();InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        void Check(bool okay,string message){if(!okay){Capture("failure");throw new Exception(message);}report.checks.Add(message);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)report.errors.Add(message);}
        public void Begin(Action<int,int> setSize){resize=setSize;Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Settle(int frames=8){club.UI.Refresh();for(int i=0;i<frames;i++)yield return null;yield return new WaitForEndOfFrame();}
        Vector2 ScreenPoint(Vector2 panel)=>new Vector2(panel.x/root.resolvedStyle.width*Screen.width,Screen.height-panel.y/root.resolvedStyle.height*Screen.height);
        void Send(Phase phase,Vector2 point)
        {
            if(mobile)InputSystem.QueueStateEvent(touch,new TouchState{touchId=pointer,phase=phase,position=point,delta=point-last,pressure=phase==Phase.Ended?0:1});
            else InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)(phase==Phase.Ended?0:1)});last=point;
        }
        IEnumerator Gesture(Vector2 from,Vector2 to,int steps=12)
        {
            pointer++;last=ScreenPoint(from);
            if(!mobile){InputSystem.QueueStateEvent(mouse,new MouseState{position=last});yield return null;yield return null;}
            Send(Phase.Began,last);yield return null;yield return null;
            for(int i=1;i<=steps;i++){Send(Phase.Moved,ScreenPoint(Vector2.Lerp(from,to,i/(float)steps)));yield return null;yield return null;}
            Send(Phase.Ended,last);yield return Settle();
        }
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Settle();var picked=root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Native pointer reaches "+name);yield return Gesture(b.worldBound.center,b.worldBound.center,1);
        }
        IEnumerator Drag(Slider slider,float position)
        {
            Check(HeightWorkshopUI.Visible(slider),"Slider is displayed: "+slider.name);slider.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(slider);yield return Settle();
            var lane=slider.Q("unity-drag-container").worldBound;var thumb=slider.Q("unity-dragger").worldBound;
            Vector2 to=new Vector2(Mathf.Lerp(lane.xMin+thumb.width*.5f,lane.xMax-thumb.width*.5f,position),thumb.center.y);yield return Gesture(thumb.center,to);
        }
        void Audit(Slider slider)
        {
            var track=slider.Q("unity-tracker").worldBound;var thumb=slider.Q("unity-dragger").worldBound;
            Check(slider.ClassListContains("club-value-slider")&&slider.fill,"Value slider uses filled native track: "+slider.name);
            Check(Mathf.Abs(track.center.y-thumb.center.y)<1.6f,"Knob and track share a centre line: "+slider.name+" delta="+Mathf.Abs(track.center.y-thumb.center.y));
            Check(thumb.width>=26&&thumb.height>=24&&thumb.width<36,"Value knob has compact, consistent proportions: "+slider.name);
            Check(slider.Q("unity-drag-container").worldBound.height>= (mobile?49:43),"Slider retains a large input lane: "+slider.name);
        }
        void Audit(Scroller scroller,bool horizontal)
        {
            var slider=scroller.Q<Slider>();var thumb=slider.Q("unity-dragger").worldBound;
            Check(!slider.ClassListContains("club-value-slider")&&!slider.fill&&slider.Q(className:"club-slider-grip")==null,"Scrollbar never receives a value knob or value fill");
            Check(horizontal?thumb.height<=6&&thumb.width>=24:thumb.width<=8&&thumb.height>=20,"Scrollbar uses a slim capsule: "+thumb);
            Check(!HeightWorkshopUI.Visible(scroller.Q(className:"unity-scroller__low-button"))&&!HeightWorkshopUI.Visible(scroller.Q(className:"unity-scroller__high-button")),"Scrollbar arrows and button frames are absent");
        }
        void Capture(string name){if(folder==null)return;var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();session=club.session;original=session.progress;root=club.UI.Document.rootVisualElement;mobile=club.UI.Touch;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/ControlsV12/"+(mobile?"Phone":"PC")));Directory.CreateDirectory(folder);
            session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-controls-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.owned=session.shop.catalog.Select(d=>d.id).ToList();session.progress.data.tutorialSkipped=true;session.ClearAssembly();club.Install(session.shop.catalog.First(d=>d.id=="B02"),1);club.Install(session.shop.catalog.First(d=>d.id=="P01"),1);
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;restoreInput=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(mobile)touch=InputSystem.AddDevice<Touchscreen>("Control skin touch validation");else mouse=InputSystem.AddDevice<Mouse>("Control skin mouse validation");
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            RestoreInput();club.UI.CloseModal();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;session.ClearAssembly();session.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("CONTROL SKIN "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void RestoreInput()
        {
            if(!restoreInput)return;restoreInput=false;if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
        IEnumerator Run()
        {
            yield return Settle();
            foreach(var doc in FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))Check(doc.rootVisualElement.ClassListContains("club-controls"),"Shared skin installed on active document "+doc.name);
            foreach(var value in root.Query<Slider>().ToList().Where(s=>s.GetFirstAncestorOfType<Scroller>()==null))Check(value.fill&&value.ClassListContains("club-value-slider"),"Static parameter skinned: "+value.name);
            club.UI.ChooseCategory(PartKind.Bottle);yield return Settle();var browser=root.Q<ScrollView>("part-browser");Audit(mobile?browser.horizontalScroller:browser.verticalScroller,mobile);int count=session.parts.Count(p=>p.attached);
            if(mobile){var b=browser.contentViewport.worldBound;yield return Gesture(new Vector2(b.xMax-15,b.center.y),new Vector2(b.xMin+15,b.center.y));Check(browser.scrollOffset.x>20,"Native horizontal material swipe still scrolls");}
            else
            {var at=ScreenPoint(browser.contentViewport.worldBound.center);InputSystem.QueueStateEvent(mouse,new MouseState{position=at,scroll=new Vector2(0,-120)});yield return Settle();Check(browser.scrollOffset.y>0,"Native PC wheel still scrolls the material catalog");}
            Check(!club.UI.ContextOpen&&session.parts.Count(p=>p.attached)==count,"Browsing never selects or installs a part");Capture("material-scrollbar");
            yield return Tap("settings-open");yield return Tap("settings-tab-3");yield return Tap("settings-research-open");var modal=root.Q<ScrollView>("modal-body");yield return Settle();Audit(modal.verticalScroller,false);
            var scrollSlider=modal.verticalScroller.Q<Slider>();var thumb=scrollSlider.Q("unity-dragger").worldBound;var lane=scrollSlider.Q("unity-drag-container").worldBound;
            yield return Gesture(thumb.center,new Vector2(thumb.center.x,lane.yMax-thumb.height*.5f-2));Check(modal.scrollOffset.y>20,"Native scrollbar thumb drag scrolls settings");Capture("settings-scrollbar");yield return Tap("modal-close");
            for(int i=0;i<12;i++)Check(club.Library.SaveAs("控件样本 "+(i+1))!=null,"Temporary blueprint fixture "+i);
            yield return Tap("collection-open");var archive=root.Q<ScrollView>(className:"archive-scroll");yield return Settle();Audit(archive.verticalScroller,false);
            var listSlider=archive.verticalScroller.Q<Slider>();var listThumb=listSlider.Q("unity-dragger").worldBound;var listLane=listSlider.Q("unity-drag-container").worldBound;
            yield return Gesture(listThumb.center,new Vector2(listThumb.center.x,listLane.yMax-listThumb.height*.5f-2));Check(archive.scrollOffset.y>20,"Native thumb drag scrolls the blueprint library");Capture("library-scrollbar");yield return Tap("library-close");
            Check(club.Build.Add(session.shop.catalog.First(d=>d.id=="J04"),"root",1),"Temporary quick-release fixture");var node=club.Build.Nodes.Last();club.UI.SelectInstance(session.parts.First(p=>club.Build.PartId(p)==node.instanceId));yield return Settle();yield return Tap("selection-adjust");
            var delay=root.Q<Slider>("stage-delay");delay.GetFirstAncestorOfType<ScrollView>().ScrollTo(delay);yield return Settle();Audit(delay);Check(delay.Q("unity-drag-container").worldBound.width>=50,"Timing label leaves usable space for the slider track");yield return Drag(delay,.65f);Check(delay.value>1.5f,"Native drag changes the labelled delay slider");Capture("timing-delay");
            var time=root.Q<Slider>("stage-time");time.GetFirstAncestorOfType<ScrollView>().ScrollTo(time);yield return Settle();Audit(time);yield return Drag(time,.7f);Check(time.value>4,"Native drag changes the labelled separation slider");Capture("timing-separation");yield return Tap("remove-module");
            club.UI.OpenWaterRocketPrinciples();yield return Settle();yield return Tap("principles-experiment-tab");var demo=root.Q<Slider>("principles-fill");Audit(demo);float actual=session.fill,pressure=club.PreparedPressure;
            yield return Drag(demo,.82f);Check(demo.value>.65f,"Native drag updates the skinned demonstration slider");Check(session.fill==actual&&club.PreparedPressure==pressure,"Decorative grip and fill do not change demo isolation");Capture("help-slider");yield return Tap("modal-close");
            session.progress.data.uiHighContrast=true;club.UI.OpenWaterRocketPrinciples();yield return Settle();yield return Tap("principles-experiment-tab");Audit(root.Q<Slider>("principles-fill"));Capture("high-contrast-slider");yield return Tap("modal-close");session.progress.data.uiHighContrast=false;
            yield return Tap("primary");if(mobile)yield return Tap("water-tab");var water=root.Q<Slider>("water-slider");Audit(water);yield return Drag(water,.05f);float low=session.fill;yield return Drag(water,.75f);Check(session.fill>low+.4f,"Native water slider spans low and high values");Capture("water-slider");
            if(mobile)yield return Tap("pressure-tab");var air=root.Q<Slider>("pressure-slider");Audit(air);yield return Drag(air,.99f);Check(club.PreparedPressure>club.WeakestBottle*1.23f&&air.ClassListContains("control-danger"),"Pressure fill follows the actual danger state");Capture("pressure-danger");
            club.SetFill(0);yield return Settle();Check(!air.enabledInHierarchy,"Unavailable pressure slider remains visibly disabled");Capture("pressure-disabled");club.SetFill(.3f);club.Back();
            foreach(var size in mobile?new[]{new Vector2Int(1334,750),new Vector2Int(2532,1170),new Vector2Int(2034,1398),new Vector2Int(1335,1878)}:new[]{new Vector2Int(1600,900),new Vector2Int(1280,720)})
            foreach(float scale in new[]{1f,1.5f})
            {
                resize(size.x,size.y);WorkshopIOSDevice.EditorViewPoints=mobile&&size.y>=1398?new Vector2(size.x/3f,size.y/3f):Vector2.zero;session.progress.data.uiScale=scale;club.UI.EditorSafeArea=new Rect(size.x*.04f,size.y*.025f,size.x*.96f,size.y*.975f);yield return Settle();
                club.UI.OpenWaterRocketPrinciples();yield return Settle();yield return Tap("principles-experiment-tab");demo=root.Q<Slider>("principles-fill");demo.GetFirstAncestorOfType<ScrollView>().ScrollTo(demo);yield return Settle();Audit(demo);yield return Drag(demo,.65f);Check(demo.value>.5f,size+" scale="+scale+" slider remains usable with safe insets");
                if(scale==1)Capture(size.x+"x"+size.y+"-slider");yield return Tap("modal-close");
            }
        }
    }
}
#endif
