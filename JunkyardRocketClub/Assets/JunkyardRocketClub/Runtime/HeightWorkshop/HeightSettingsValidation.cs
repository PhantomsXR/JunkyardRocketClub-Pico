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
    public sealed class HeightSettingsValidation:MonoBehaviour
    {
        [Serializable] sealed class Report{public bool passed;public List<string> checks=new List<string>(),errors=new List<string>();public string failure;}
        Report report=new Report();HeightWorkshop club;WorkshopSession session;ClubProgress original;VisualElement root;Action<int,int> resize;
        Touchscreen touch;Mouse mouse;Keyboard keyboard;bool mobile,restoreInput,originalQuality;int pointer;Vector2 last;string folder;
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
            var b=root.Q(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Settle();var picked=root.panel.Pick(b.worldBound.center);Check(picked==b||b.Contains(picked),"Native pointer reaches "+name);yield return Gesture(b.worldBound.center,b.worldBound.center,1);
        }
        IEnumerator Drag(Slider slider,float position)
        {
            Check(HeightWorkshopUI.Visible(slider),"Slider is displayed: "+slider.name);slider.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(slider);yield return Settle();
            var lane=slider.Q("unity-drag-container").worldBound;var thumb=slider.Q("unity-dragger").worldBound;
            Vector2 to=new Vector2(Mathf.Lerp(lane.xMin+thumb.width*.5f,lane.xMax-thumb.width*.5f,position),thumb.center.y);yield return Gesture(thumb.center,to);
        }
        void Capture(string name){if(folder==null)return;var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();session=club.session;original=session.progress;originalQuality=WorkshopMobileQuality.High;root=club.UI.Document.rootVisualElement;mobile=club.UI.Touch;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/SettingsV13/"+(mobile?"Phone":"PC")));Directory.CreateDirectory(folder);
            session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-settings-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.owned=session.shop.catalog.Select(d=>d.id).ToList();session.progress.data.tutorialSkipped=true;session.ClearAssembly();club.Install(session.shop.catalog.First(d=>d.id=="B02"),1);club.Install(session.shop.catalog.First(d=>d.id=="P01"),1);
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;restoreInput=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(mobile)touch=InputSystem.AddDevice<Touchscreen>("Control skin touch validation");else {mouse=InputSystem.AddDevice<Mouse>("Settings mouse validation");keyboard=InputSystem.AddDevice<Keyboard>("Settings keyboard validation");}
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse&&device!=keyboard){paused.Add(device);InputSystem.DisableDevice(device);}
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            RestoreInput();WorkshopMobileQuality.Set(originalQuality);club.UI.CloseModal();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;session.ClearAssembly();session.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("SETTINGS DESIGN "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void RestoreInput()
        {
            if(!restoreInput)return;restoreInput=false;if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
        static bool Inside(Rect a,Rect b)=>a.xMin>=b.xMin-1&&a.yMin>=b.yMin-1&&a.xMax<=b.xMax+1&&a.yMax<=b.yMax+1;
        void Reachable(string name)
        {
            var e=root.Q(name);var p=root.panel.Pick(e.worldBound.center);Check(HeightWorkshopUI.Visible(e)&&(p==e||e.Contains(p)),"Visible and hittable "+name);
        }
        IEnumerator Run()
        {
            yield return Settle();int parts=session.parts.Count(p=>p.attached);float fill=session.fill,pressure=club.PreparedPressure;
            yield return Tap("settings-open");Check(root.Q("modal-dialog").ClassListContains("settings-dialog"),"Settings uses its dedicated visual shell");
            Check(root.Q<DropdownField>("settings-scale")==null&&root.Q("settings-scale").Children().Count()==3,"Scaling uses three visible segments instead of the default grey dropdown");
            Reachable("help-open");Capture("help");
            yield return Tap("settings-guide");Check(root.Q("modal-dialog").ClassListContains("settings-guide-dialog"),"Operation guide has its own readable layout");Capture("guide");yield return Tap("settings-guide-back");
            yield return Tap("help-open");Check(root.Q<HeightWaterRocketLesson>()!=null&&!HeightWorkshopUI.Visible(root.Q("modal-nav")),"Science lesson opens without leaking settings tabs");yield return Tap("principles-back");
            Check(root.Q("modal-dialog").ClassListContains("settings-dialog")&&!root.Q("modal-dialog").ClassListContains("principles-dialog"),"Returning from the lesson restores the settings shell");
            yield return Tap("settings-tab-1");Capture("display");
            yield return Tap("settings-scale-1");Check(Mathf.Approximately(session.progress.data.uiScale,1.25f)&&new ClubProgress(session.progress.SavePath,true).data.uiScale==1.25f,"125 percent segment applies and persists immediately");
            yield return Tap("settings-scale-2");Check(session.progress.data.uiScale==1.5f,"150 percent remains selectable by native input");Capture("display-large");yield return Tap("settings-scale-0");Check(session.progress.data.uiScale==1,"100 percent can be restored after zooming");
            yield return Tap("settings-reduce-motion");Check(session.progress.data.uiReduceMotion,"Native switch enables reduced motion");yield return Tap("settings-reduce-motion-copy");Check(!session.progress.data.uiReduceMotion,"Tapping switch text toggles once without a duplicate native action");
            yield return Tap("settings-contrast");Check(session.progress.data.uiHighContrast,"Native switch enables high contrast");Capture("display-contrast");yield return Tap("settings-contrast");
            if(mobile){yield return Tap("settings-hand-1");Check(session.progress.data.uiLeftHanded,"Left-hand segment applies immediately");yield return Tap("settings-hand-0");}
            yield return Tap("settings-tab-2");bool muted=session.progress.data.muted;yield return Tap("settings-muted");Check(session.progress.data.muted!=muted,"Sound switch changes actual audio preference");yield return Tap("settings-muted");Check(session.progress.data.muted==muted,"Sound preference can be restored");
            if(mobile){yield return Tap("settings-quality-1");Check(!WorkshopMobileQuality.High,"Battery segment selects the power-saving mode");yield return Tap("settings-quality-0");Check(WorkshopMobileQuality.High,"Smooth segment restores high quality");}Capture("sound");
            yield return Tap("settings-tab-3");yield return Tap("design-save");Check(root.Q<Button>("design-load").enabledInHierarchy,"Saving immediately enables the load action");yield return Tap("design-copy");int slot=session.progress.data.selectedDesign;yield return Tap("design-slot");Check(session.progress.data.selectedDesign!=slot,"Quick slot switch changes the active slot");
            yield return Tap("settings-research-open");Check(HeightWorkshopUI.Visible(root.Q(className:"settings-orders")),"Research orders expand on demand");Capture("experiments");
            yield return Tap("clear-settings");Check(!root.Q("modal-dialog").ClassListContains("settings-dialog")&&!HeightWorkshopUI.Visible(root.Q("modal-nav")),"Destructive action opens the existing confirmation without stale settings styling");yield return Tap("modal-close");Check(session.parts.Count(p=>p.attached)==parts,"Canceling clear keeps the complete rocket");
            if(!mobile)
            {
                yield return Tap("settings-open");InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Settle();Check(root.Q("modal-dialog").Contains(root.focusController.focusedElement as VisualElement),"PC keyboard focus remains inside settings");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Settle();Check(!club.UI.ModalOpen,"PC Escape dismisses settings once");
            }
            foreach(var size in mobile?new[]{new Vector2Int(1334,750),new Vector2Int(2532,1170),new Vector2Int(2034,1398),new Vector2Int(1335,1878)}:new[]{new Vector2Int(1600,900),new Vector2Int(1280,720)})
            foreach(float scale in new[]{1f,1.5f})foreach(bool left in mobile?new[]{false,true}:new[]{false})
            {
                resize(size.x,size.y);WorkshopIOSDevice.EditorViewPoints=mobile&&size.y>=1398?new Vector2(size.x/3f,size.y/3f):Vector2.zero;session.progress.data.uiScale=scale;session.progress.data.uiLeftHanded=left;club.UI.EditorSafeArea=new Rect(left?size.x*.06f:0,size.y*.025f,size.x*.94f,size.y*.975f);yield return Settle();
                yield return Tap("settings-open");var safe=root.Q("height-hud").worldBound;string label=size+" scale="+scale+" left="+left;
                Check(Inside(root.Q("modal-dialog").worldBound,safe),label+" settings fits safe area");Check(Inside(root.Q("modal-close").worldBound,safe)&&Inside(root.Q("modal-dismiss").worldBound,safe),label+" close actions stay inside safe area");Check(!root.Q("modal-dismiss").worldBound.Overlaps(root.Q("modal-nav").worldBound),label+" corner close never overlaps tab hit areas");Reachable("modal-close");Reachable("modal-dismiss");
                for(int i=0;i<4;i++)
                {
                    yield return Tap("settings-tab-"+i);Check(HeightWorkshopUI.Visible(root.Q("settings-page-"+i)),label+" tab "+i+" is displayed");
                    Check(root.Q("modal-nav").Children().All(e=>Inside(e.worldBound,safe)),label+" tab bar remains reachable");
                    if(i==1){var value=root.Q("settings-scale-0");value.GetFirstAncestorOfType<ScrollView>().ScrollTo(value);yield return Settle();Reachable("settings-scale-0");}
                    if(scale==1&&!left&&(i==0||i==1)){yield return new WaitForSecondsRealtime(.2f);yield return Settle();Capture(size.x+"x"+size.y+"-"+(i==0?"help":"display"));}
                }
                yield return Tap("modal-dismiss");Check(!club.UI.ModalOpen,label+" corner close returns to the workshop");
            }
            Check(session.parts.Count(p=>p.attached)==parts&&Mathf.Approximately(session.fill,fill)&&Mathf.Approximately(club.PreparedPressure,pressure),"Settings and help preserve rocket parts, water and pressure");
        }
    }
}
#endif
