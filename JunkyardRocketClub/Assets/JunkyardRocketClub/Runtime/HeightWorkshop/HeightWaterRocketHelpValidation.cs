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
    public sealed class HeightWaterRocketHelpValidation:MonoBehaviour
    {
        [Serializable] sealed class Report{public bool passed;public List<string> checks=new List<string>(),errors=new List<string>(),trace=new List<string>();public string failure;}
        Report report=new Report();HeightWorkshop club;WorkshopSession session;ClubProgress original;VisualElement root;Action<int,int> resize;
        Touchscreen touch;Mouse mouse;Keyboard keyboard;bool mobile,restoreInput;int pointer;Vector2 last;
        readonly List<InputDevice> paused=new List<InputDevice>();InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        string folder;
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
        IEnumerator Tap(string name)
        {
            var b=root.Q<Button>(name);Check(b!=null&&HeightWorkshopUI.Visible(b)&&b.enabledInHierarchy,"Available action "+name);
            b.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(b);yield return Settle(3);
            var pick=root.panel.Pick(b.worldBound.center);Check(pick==b||b.Contains(pick),"Pointer can reach "+name);
            var at=ScreenPoint(b.worldBound.center);
            if(!mobile){InputSystem.QueueStateEvent(mouse,new MouseState{position=at});yield return null;yield return null;}
            pointer++;last=at;Send(Phase.Began,at);yield return null;yield return null;Send(Phase.Ended,at);yield return Settle(3);
        }
        IEnumerator Drag(Slider slider,float from,float to)
        {
            slider.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(slider);yield return Settle();
            var b=slider.Q("unity-drag-container").worldBound;Vector2 At(float n)=>ScreenPoint(new Vector2(Mathf.Lerp(b.xMin+12,b.xMax-12,n),b.center.y));
            pointer++;last=ScreenPoint(slider.Q("unity-dragger").worldBound.center);
            if(!mobile){InputSystem.QueueStateEvent(mouse,new MouseState{position=last});yield return null;yield return null;}
            Send(Phase.Began,last);yield return null;yield return null;
            for(int i=1;i<=12;i++){Send(Phase.Moved,At(Mathf.Lerp(from,to,i/12f)));yield return null;yield return null;}
            Send(Phase.Ended,last);yield return Settle();
        }
        void Capture(string name){if(folder==null)return;var t=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,name+".png"),t.EncodeToPNG());Destroy(t);}
        static bool Inside(Rect a,Rect b)=>a.xMin>=b.xMin-1&&a.yMin>=b.yMin-1&&a.xMax<=b.xMax+1&&a.yMax<=b.yMax+1;
        string Design=>JsonUtility.ToJson(session.CaptureDesign());
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.8f);club=FindAnyObjectByType<HeightWorkshop>();session=club.session;original=session.progress;root=club.UI.Document.rootVisualElement;mobile=club.UI.Touch;
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/WaterRocketHelpV11/"+(mobile?"Phone":"PC")));Directory.CreateDirectory(folder);
            session.progress=new ClubProgress(Path.Combine(Path.GetTempPath(),"jrc-help-"+Guid.NewGuid().ToString("N")+".json"),true);session.progress.data.owned=session.shop.catalog.Select(d=>d.id).ToList();session.progress.data.tutorialSkipped=true;
            UnityEditor.SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);
            session.ClearAssembly();club.Install(session.shop.catalog.First(d=>d.id=="B02"),1);club.Install(session.shop.catalog.First(d=>d.id=="P01"),1);
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;restoreInput=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if(mobile)touch=InputSystem.AddDevice<Touchscreen>("Water rocket help touch validation");else{mouse=InputSystem.AddDevice<Mouse>("Water rocket help mouse validation");keyboard=InputSystem.AddDevice<Keyboard>("Water rocket help keyboard validation");}
            foreach(var device in InputSystem.devices.ToArray())if(device.enabled&&device!=touch&&device!=mouse&&device!=keyboard){paused.Add(device);InputSystem.DisableDevice(device);}
            root.RegisterCallback<PointerDownEvent>(e=>report.trace.Add("down "+e.pointerType+" "+e.target+" "+e.position),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>report.trace.Add("up "+e.pointerType+" "+e.target+" "+e.position),TrickleDown.TrickleDown);
            var stack=new Stack<IEnumerator>();stack.Push(Run());while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){report.failure=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            RestoreInput();club.UI.CloseModal();club.UI.EditorSafeArea=null;WorkshopIOSDevice.EditorViewPoints=Vector2.zero;session.ClearAssembly();UnityEditor.SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);session.progress=original;Application.logMessageReceived-=Log;
            report.passed=report.failure==null&&report.errors.Count==0;File.WriteAllText(Path.Combine(folder,"validation.json"),JsonUtility.ToJson(report,true));Debug.Log("WATER ROCKET HELP "+(report.passed?"PASS":"FAIL")+" "+report.checks.Count+" / "+report.failure);UnityEditor.EditorApplication.isPlaying=false;
        }
        void RestoreInput()
        {
            if(!restoreInput)return;restoreInput=false;
            if(touch!=null&&touch.added)InputSystem.RemoveDevice(touch);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            foreach(var device in paused)if(device.added)InputSystem.EnableDevice(device);
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        void OnDestroy(){RestoreInput();Application.logMessageReceived-=Log;}
        IEnumerator Run()
        {
            yield return Settle();string before=Design;float pressure=club.PreparedPressure;float fill=session.fill;var bench=club.UI.BenchArea;
            Check(!club.UI.ModalOpen&&root.Q("water-rocket-lesson")==null,"First entry never opens a blocking introduction");
            Check(session.progress.data.waterRocketHelpIntroduced&&new ClubProgress(session.progress.SavePath,true).data.waterRocketHelpIntroduced,"First-entry acknowledgement persists to disk");
            Check(root.Q("settings-open").ClassListContains("help-new"),"First entry highlights the existing help button without adding a panel");
            if(mobile){yield return new WaitForSecondsRealtime(2.4f);yield return Settle();}
            Check(root.Q<Label>("autosave").text.Contains("看原理"),"First-entry hint uses the existing status line after routine notices expire");Capture("first-entry");
            yield return Tap("settings-open");Check(!root.Q("settings-open").ClassListContains("help-new"),"First pointer action dismisses the one-time nudge");
            yield return Tap("help-open");var lesson=root.Q<HeightWaterRocketLesson>();
            Check(lesson!=null&&club.UI.ModalOpen,"Help menu opens the water rocket lesson through native input");
            yield return Tap("principles-stage-1");Check(lesson.Stage==1&&!lesson.Playing,"Stage buttons allow manual learning and pause animation");
            yield return Tap("principles-play");yield return new WaitForSecondsRealtime(1);float water=root.Q<HeightWaterRocketDiagram>().LiquidFraction;
            Check(water<lesson.Fill,"The jet stage visibly drains the demonstration water");yield return Tap("principles-play");water=root.Q<HeightWaterRocketDiagram>().LiquidFraction;yield return new WaitForSecondsRealtime(.2f);
            Check(Mathf.Approximately(water,root.Q<HeightWaterRocketDiagram>().LiquidFraction),"Pausing freezes the current water level instead of jumping back");
            yield return Tap("principles-experiment-tab");yield return Drag(root.Q<Slider>("principles-fill"),.35f,.90f);
            Check(lesson.Fill>.65f&&lesson.Stage==0&&!lesson.Playing,"Native slider drag changes demonstration fill and returns to the storage stage: fill="+lesson.Fill+" stage="+lesson.Stage+" playing="+lesson.Playing);
            Check(root.Q<Label>("principles-tradeoff").text.Contains("更重")&&root.Q<Label>("principles-amount").text.Contains("空气"),"High-fill feedback explains both weight and lost air space");Capture("lesson-water-tradeoff");
            Check(Design==before&&session.fill==fill&&club.PreparedPressure==pressure,"Playing and adjusting the lesson never changes the actual rocket, water or pressure");
            yield return Tap("principles-animation-tab");yield return Tap("principles-stage-0");yield return Tap("principles-play");float deadline=Time.unscaledTime+20;while(lesson.Playing&&Time.unscaledTime<deadline)yield return null;
            Check(!lesson.Playing&&lesson.Stage==2&&root.Q<HeightWaterRocketDiagram>().LiquidFraction==0,"The approximately 15-second lesson stops after storage, jet and coast rather than looping forever");
            yield return Tap("principles-back");Check(root.Q("settings-scale")!=null&&!root.Q("modal-dialog").ClassListContains("principles-dialog"),"Returning to settings removes the lesson layout style");
            yield return Tap("help-open");yield return Tap("principles-sources");Check(root.Q("source-nasa-flight")!=null&&root.Q("source-nasa-experiment")!=null,"Sources provide the two NASA primary references without opening a browser automatically");
            yield return Tap("principles-return");yield return Tap("modal-close");
            Check(!club.UI.ModalOpen&&root.Q("water-rocket-lesson")==null&&club.UI.BenchArea==bench,"Closing help removes its animation and restores the original workbench area");
            session.progress=new ClubProgress(session.progress.SavePath,true);yield return Settle();Check(!root.Q("settings-open").ClassListContains("help-new"),"Loading the saved profile does not repeat the introduction nudge");
            session.progress.data.uiReduceMotion=true;yield return Tap("settings-open");yield return Tap("help-open");lesson=root.Q<HeightWaterRocketLesson>();yield return new WaitForSecondsRealtime(.2f);
            Check(!lesson.Playing&&lesson.Stage==0,"Reduced motion disables automatic playback");yield return Tap("principles-play");Check(lesson.Stage==1&&!lesson.Playing,"Reduced-motion next-step control advances without animation");yield return Tap("modal-close");session.progress.data.uiReduceMotion=false;
            if(!mobile)
            {
                yield return Tap("settings-open");yield return Tap("help-open");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Tab));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Settle();
                Check(root.Q("modal-dialog").Contains(root.focusController.focusedElement as VisualElement),"PC Tab focus stays inside the active help dialog");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return Settle();Check(!club.UI.ModalOpen,"PC Escape closes help without altering the design");
            }
            foreach(var size in mobile?new[]{new Vector2Int(1334,750),new Vector2Int(2532,1170),new Vector2Int(2034,1398),new Vector2Int(2670,1878),new Vector2Int(1335,1878)}:new[]{new Vector2Int(1600,900),new Vector2Int(1280,720)})
            foreach(float scale in new[]{1f,1.5f})foreach(bool left in mobile?new[]{false,true}:new[]{false})
            {
                resize(size.x,size.y);WorkshopIOSDevice.EditorViewPoints=mobile&&size.y>=1398?new Vector2(size.x/3f,size.y/3f):Vector2.zero;
                session.progress.data.uiScale=scale;session.progress.data.uiLeftHanded=left;club.UI.EditorSafeArea=new Rect(left?size.x*.06f:0,size.y*.025f,size.x*.94f,size.y*.975f);yield return Settle();
                yield return Tap("settings-open");yield return Tap("help-open");
                var safe=root.Q("height-hud").worldBound;string label=size+" scale="+scale+" left="+left;
                Check(Inside(root.Q("modal-dialog").worldBound,safe),label+" help stays inside safe area");
                Check(Inside(root.Q("modal-close").worldBound,safe),label+" close action stays reachable");
                Check(club.UI.BlocksPointer(session.rig.view.WorldToScreenPoint(session.bottle.transform.position)),label+" help blocks clicks into the rocket");
                yield return Tap("principles-stage-2");Check(root.Q<HeightWaterRocketLesson>().Stage==2,label+" native input reaches stage controls");
                if(scale==1&&!left){yield return new WaitForSecondsRealtime(.25f);yield return Settle();Capture(size.x+"x"+size.y+"-help");}yield return Tap("modal-close");
            }
            resize(mobile?1334:1600,mobile?750:900);WorkshopIOSDevice.EditorViewPoints=Vector2.zero;club.UI.EditorSafeArea=null;session.progress.data.uiScale=1;session.progress.data.uiLeftHanded=false;yield return Settle();
            club.UI.ChooseCategory(PartKind.Fin);yield return Settle();yield return Tap("part-F01");
            yield return Tap("settings-open");yield return Tap("help-open");yield return Tap("modal-close");
            Check(club.UI.ContextOpen&&club.UI.Selected.id=="F01"&&HeightWorkshopUI.Visible(root.Q("socket-0")),"Closing help preserves the selected material and its placement targets");
            yield return Tap("socket-0");Check(session.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==3,"Native installation works immediately after closing help");yield return Tap("undo");
            yield return Tap("primary");Check(club.Step==HeightStep.Power,"Preparation remains available after closing help");
            yield return Tap("principles-open");Check(root.Q<HeightWaterRocketLesson>()!=null,"Preparation provides its own contextual help entry");yield return Tap("modal-close");
            if(mobile)yield return Tap("water-tab");
            Check(HeightWorkshopUI.Visible(root.Q("water-slider")),"Actual water slider is visible before preparation input");
            yield return Drag(root.Q<Slider>("water-slider"),.3f,.7f);float share=session.fill;
            Check(share>.4f&&root.Q<Label>("air-space-readout").text.Contains(((1-share)*100).ToString("F0")+"%"),"Preparation water adjustment updates the actual remaining air-space readout");Capture("preparation-air-space");
        }
    }
}
#endif
