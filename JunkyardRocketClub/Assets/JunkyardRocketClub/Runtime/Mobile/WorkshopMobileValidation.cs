#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class WorkshopMobileValidation:MonoBehaviour
    {
        [Serializable] sealed class Result {public bool passed;public string error;public List<string> checks=new List<string>();public List<string> runtimeErrors=new List<string>();public float flightHeight;public bool nativeInputSystemTouches=true;public List<string> touchTrace=new List<string>();}
        InputSettings.BackgroundBehavior oldBackground;InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
        Result result=new Result();WorkshopSession s;WorkshopMobileController phone;ClubProgress original;Touchscreen touchscreen;float oldTime;
        public void Begin(){oldBackground=InputSystem.settings.backgroundBehavior;oldEditorInput=InputSystem.settings.editorInputBehaviorInPlayMode;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;var view=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GameView");UnityEditor.EditorWindow.GetWindow(view).Focus();Application.logMessageReceived+=Log;StartCoroutine(Drive());}
        void Log(string text,string trace,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(text);}
        void Check(bool condition,string message){if(!condition)throw new Exception(message);result.checks.Add(message);}
        IEnumerator Drive()
        {
            yield return null;yield return null;
            s=FindAnyObjectByType<WorkshopSession>();phone=FindAnyObjectByType<WorkshopMobileController>();original=s.progress;oldTime=Time.timeScale;
            var steps=Run();bool more=true;
            while(more)
            {
                object value=null;try{more=steps.MoveNext();if(more)value=steps.Current;}catch(Exception e){result.error=e.ToString();more=false;}
                if(more)yield return value;
            }
            if(phone)phone.CancelPointer();if(touchscreen!=null)InputSystem.RemoveDevice(touchscreen);
            Time.timeScale=oldTime;if(s)s.progress=original;InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldEditorInput;Application.logMessageReceived-=Log;
            if(result.runtimeErrors.Count>0)result.error=(result.error??"")+string.Join("\n",result.runtimeErrors);
            result.passed=string.IsNullOrEmpty(result.error);Directory.CreateDirectory("Builds/Validation/Phone");File.WriteAllText("Builds/Validation/Phone/mobile-validation.json",JsonUtility.ToJson(result,true));
            Debug.Log("Phone validation "+(result.passed?"PASS":"FAIL")+": "+result.checks.Count+" checks "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string prefix)=>Array.Find(s.shop.catalog,d=>d.id.StartsWith(prefix));
        WorkshopPart P(string prefix)=>s.parts.Find(p=>p.definition.id.StartsWith(prefix)&&!p.attached);
        Vector2 Position(WorkshopPart p)=>s.rig.view.WorldToScreenPoint(p.GetComponent<Collider>().bounds.center);
        Vector2 UI(string name)
        {
            var point=phone.hud.Root.Q<Button>(name).worldBound.center;var size=phone.hud.Root.layout.size;
            return new Vector2(point.x/size.x*Screen.width,Screen.height-point.y/size.y*Screen.height);
        }
        void Touch(int id,Phase phase,Vector2 point)=>InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=id,phase=phase,position=point,pressure=phase==Phase.Ended||phase==Phase.Canceled?0:1});
        IEnumerator Tap(int id,Vector2 point)
        {Touch(id,Phase.Began,point);yield return null;yield return null;
            result.touchTrace.Add("id="+id+" position="+point+" pointer="+phone.PointerId+" paused="+s.IsPaused+" screen="+Screen.width+"x"+Screen.height+" device="+touchscreen.primaryTouch.position.ReadValue()+" active="+UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches.Count+" hits="+string.Join(",",Array.ConvertAll(Physics.RaycastAll(s.rig.view.ScreenPointToRay(point),20),h=>h.collider.name)));
            Touch(id,Phase.Ended,point);yield return null;yield return null;}
        IEnumerator Run()
        {
            Check(phone&&s.rig.touch&&!s.rig.desktop,"Phone uses touch camera instead of desktop or XR controls");
            Check(!s.rig.left.gameObject.activeSelf&&!s.rig.right.gameObject.activeSelf,"XR hands are inactive on phone");
            Check(!s.rig.view.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>().enabled,"Phone camera does not wait for headset tracking");
            string save="Builds/Validation/Phone/touch-save.json";Directory.CreateDirectory(Path.GetDirectoryName(save));if(File.Exists(save))File.Delete(save);if(File.Exists(save+".bak"))File.Delete(save+".bak");
            s.progress=new ClubProgress(save);s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.fill=.3f;s.liquid=WorkshopAssets.Active.liquids[0];s.launchAngle=0;s.launchPower=.65f;
            foreach(var p in s.parts)p.ReturnHome();phone.hud.HideSelection();phone.hud.ClosePanels();phone.SetView(PhoneView.Workbench,true);
            touchscreen=InputSystem.AddDevice<Touchscreen>("Phone Validation Touchscreen");yield return null;yield return null;
            var iPhone=WorkshopMobileUI.SafePanelRect(new Rect(141,63,2250,1107),new Vector2(2532,1170),new Vector2(960,540));
            Check(iPhone.x>50&&iPhone.xMax<910&&iPhone.y==0&&iPhone.height<540,"iPhone notch and home indicator produce inset logical safe area");
            var android=WorkshopMobileUI.SafePanelRect(new Rect(80,0,2240,1080),new Vector2(2400,1080),new Vector2(960,540));
            Check(Mathf.Abs(android.x-32)<.01f&&Mathf.Abs(android.width-896)<.01f,"Android cutout safe area scales independently of pixel density");
            Check(phone.hud.Root.Query<Button>().ToList().Count==1&&phone.hud.Root.Q<Button>("back").resolvedStyle.display==DisplayStyle.None,"Idle workbench has no screen overlay; only contextual back navigation exists");
            Check(phone.flow.primary.gameObject.activeInHierarchy&&phone.flow.undoButton.gameObject.activeInHierarchy&&phone.flow.resetButton.gameObject.activeInHierarchy,"Physical launch, undo and reset pads remain in the scene");
            yield return new WaitForSecondsRealtime(.5f);
            var handbook=FindAnyObjectByType<WorkshopChecklist>();yield return Tap(27,s.rig.view.WorldToScreenPoint(handbook.transform.position));
            Check(phone.CurrentView==PhoneView.Handbook,"The physical workshop notebook opens its own readable scene view");
            phone.SetView(PhoneView.Workbench,true);yield return null;
            var bottle=P("01");yield return Tap(3,Position(bottle));Check(s.bottle==bottle,"Real touchscreen tap installs the bottle");
            var fin=P("04");yield return Tap(4,Position(fin));Check(fin.attached,"Real touchscreen tap installs a fin");
            yield return null;var oldPose=fin.assemblyPosition;var oldRotation=fin.assemblyRotation;
            var at=Position(fin);Check(!phone.hud.BlocksWorldPoint(at),"Assembly remains unobstructed without a persistent inspector");
            Touch(5,Phase.Began,at);yield return null;yield return null;
            Touch(5,Phase.Moved,at+new Vector2(-25,45));yield return null;yield return null;
            Check(s.TouchDragging&&fin.IsHeld&&!fin.body.detectCollisions,"Real drag owns the part and temporarily suspends collision");
            Touch(5,Phase.Canceled,at+new Vector2(-25,45));yield return null;yield return null;
            Check(!s.TouchDragging&&!fin.IsHeld&&fin.attached&&fin.body.detectCollisions&&Vector3.Distance(fin.assemblyPosition,oldPose)<.001f&&Quaternion.Angle(fin.assemblyRotation,oldRotation)<.01f,"OS touch cancellation restores exact assembly pose and releases ownership");
            at=Position(fin);Touch(6,Phase.Began,at);yield return null;yield return null;Touch(6,Phase.Moved,at+new Vector2(-20,35));yield return null;yield return null;
            phone.SendMessage("OnApplicationFocus",false);Check(!s.TouchDragging&&!fin.IsHeld&&fin.attached,"Focus loss cancels an in-progress drag without a stuck part");
            Touch(6,Phase.Canceled,at);yield return null;yield return null;
            Check(s.BeginTouchDrag(fin),"Part can be grabbed again after a cancelled gesture");
            var desired=s.bottle.transform.TransformPoint(new Vector3(.03f,-.06f,-.09f));fin.transform.position=desired;fin.body.position=desired;s.EndTouchDrag(false);
            Check(fin.attached&&Vector3.Distance(fin.assemblyPosition,oldPose)>.01f,"Free attachment commits a new continuous azimuth and height");
            s.UndoDesign();Check(fin.attached&&Vector3.Distance(fin.assemblyPosition,oldPose)<.001f,"One undo restores the complete pre-drag pose");
            phone.hud.HideSelection();yield return null;
            Vector2 a=new Vector2(Screen.width*.43f,Screen.height*.58f),b=new Vector2(Screen.width*.61f,Screen.height*.58f);float zoom=phone.Zoom;
            Touch(10,Phase.Began,a);Touch(11,Phase.Began,b);yield return null;yield return null;
            Touch(10,Phase.Moved,a-Vector2.right*40);Touch(11,Phase.Moved,b+Vector2.right*40);yield return null;yield return null;
            Check(phone.Zoom<zoom&&phone.PointerId==int.MinValue,"Two real fingers zoom without a stray world tap");
            Touch(10,Phase.Ended,a);Touch(11,Phase.Ended,b);yield return null;yield return null;
            phone.SetView(PhoneView.Workbench,true);yield return null;
            var finAt=Position(fin);Touch(12,Phase.Began,finAt);yield return new WaitForSecondsRealtime(.6f);Touch(12,Phase.Ended,finAt);yield return null;yield return null;
            Check(phone.CurrentView==PhoneView.Inspection&&s.shop.inspector.gameObject.activeSelf&&s.shop.inspector.DataText.Contains("质量"),"Real long press opens the selected part's scene-owned data docket");
            yield return new WaitForSecondsRealtime(.7f);
            var panel=s.shop.inspector;var takeAt=(Vector2)s.rig.view.WorldToScreenPoint(panel.ActionWorldPoint("take"));
            Check(panel.TryRayPoint(s.rig.view.ScreenPointToRay(takeAt),out _),"Scene docket maps its real plane to UI coordinates");
            yield return Tap(13,takeAt);Check(!fin.attached&&phone.CurrentView==PhoneView.Workbench,"Real touch on the world docket detaches its own selected part");
            s.UndoDesign();Check(fin.attached,"Scene docket edit remains undoable");yield return new WaitForSecondsRealtime(.6f);
            phone.SetView(PhoneView.Supplies,true);yield return new WaitForSecondsRealtime(.2f);
            var sample=Array.Find(FindObjectsByType<WorkshopDisplayItem>(FindObjectsSortMode.None),x=>x.name.StartsWith("Display ")&&x.definition==D("01"));
            var sampleAt=(Vector2)s.rig.view.WorldToScreenPoint(sample.GetComponent<Collider>().bounds.center);
            yield return Tap(14,sampleAt);Check(phone.CurrentView==PhoneView.Inspection&&s.shop.inspector.definition==D("01"),"Real touch selects a material from the physical shelf");
            yield return new WaitForSecondsRealtime(.7f);
            int before=s.parts.Count;takeAt=s.rig.view.WorldToScreenPoint(panel.ActionWorldPoint("take"));
            yield return Tap(15,takeAt);Check(phone.CurrentView==PhoneView.Workbench&&s.parts.Count>=before&&s.parts.Exists(p=>p.definition==D("01")&&!p.attached),"Real touch acquires a shelf item through its paper docket and normal inventory");
            yield return new WaitForSecondsRealtime(.7f);
            var screen=FindAnyObjectByType<WorkshopScreenInput>();var crtAt=(Vector2)s.rig.view.WorldToScreenPoint(screen.transform.position);
            yield return Tap(16,crtAt);Check(phone.CurrentView==PhoneView.Terminal,"Touching the real CRT enters its readable near view");
            yield return new WaitForSecondsRealtime(.7f);
            var uv=phone.flow.dashboard.ControlUV("调校");
            var controlAt=(Vector2)s.rig.view.WorldToScreenPoint(screen.transform.TransformPoint(new Vector3((uv.x-.5f)*.764f,(uv.y-.5f)*.573f,-.02f)));
            yield return Tap(17,controlAt);Check(phone.flow.dashboard.MenuOpen,"Real touch activates the CRT's own tuning controls");
            yield return new WaitForSecondsRealtime(.3f);
            uv=phone.flow.dashboard.ControlUV("液量 "+Mathf.RoundToInt(s.fill*100)+"%  ›");
            controlAt=s.rig.view.WorldToScreenPoint(screen.transform.TransformPoint(new Vector3((uv.x-.5f)*.764f,(uv.y-.5f)*.573f,-.02f)));
            float fill=s.fill;yield return Tap(18,controlAt);Check(Mathf.Approximately(s.fill,.5f),"CRT tuning changes liquid exactly once without a duplicate phone menu");
            var back=UI("back");Check(phone.hud.BlocksWorldPoint(back),"Contextual back respects the safe-area touch region");
            Touch(26,Phase.Began,back);yield return null;yield return null;Touch(26,Phase.Canceled,back);yield return null;yield return null;
            Check(phone.CurrentView==PhoneView.Terminal,"A cancelled back gesture does not navigate or leave input stuck");
            yield return Tap(19,back);Check(phone.CurrentView==PhoneView.Workbench,"Real touch leaves the near view through contextual back");
            phone.flow.dashboard.ToggleMenu();yield return new WaitForSecondsRealtime(.7f);
            var water=Array.Find(FindObjectsByType<WorkshopLiquidContainer>(FindObjectsSortMode.None),x=>x.definition.id=="water");
            yield return Tap(24,s.rig.view.WorldToScreenPoint(water.GetComponent<Collider>().bounds.center));
            Check(phone.CurrentView==PhoneView.Inspection&&panel.liquidDefinition==water.definition&&panel.DataText.Contains("喷射效率"),"Real touch inspects a physical liquid can and its actual parameters");
            yield return new WaitForSecondsRealtime(.7f);yield return Tap(25,s.rig.view.WorldToScreenPoint(panel.ActionWorldPoint("take")));
            Check(phone.CurrentView==PhoneView.Workbench&&s.liquid==water.definition&&Mathf.Approximately(s.fill,.3f),"Liquid docket confirms actual fluid selection and 30 percent filling");
            s.SelectLiquid(WorkshopAssets.Active.liquids[0]);s.fill=.3f;s.launchPower=.65f;s.RefreshUI();yield return new WaitForSecondsRealtime(.7f);
            var launchAt=(Vector2)s.rig.view.WorldToScreenPoint(phone.flow.primary.GetComponent<Collider>().bounds.center);
            yield return Tap(20,launchAt);Check(s.phase!=SessionPhase.Build,"Real touch presses the physical launch pad");
            float countdownDeadline=Time.realtimeSinceStartup+15;
            while(s.phase!=SessionPhase.Countdown&&Time.realtimeSinceStartup<countdownDeadline)yield return null;
            Check(s.phase==SessionPhase.Countdown&&phone.CurrentView==PhoneView.Workbench,"Countdown keeps the real cancel pad in the workbench view");
            yield return Tap(22,launchAt);while(s.IsTransferring)yield return null;
            result.touchTrace.Add("After cancellation phase="+s.phase+" fins="+s.Evaluate().finCount+" button="+phone.flow.primary.Available);
            Check(s.phase==SessionPhase.Build&&s.bottle&&s.Evaluate().finCount==1,"Touching the same physical pad cancels countdown and returns the intact design");
            yield return new WaitForSecondsRealtime(.7f);yield return Tap(23,s.rig.view.WorldToScreenPoint(phone.flow.primary.GetComponent<Collider>().bounds.center));
            float end=Time.realtimeSinceStartup+120;Time.timeScale=4;
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<end)yield return null;
            Time.timeScale=1;yield return null;Check(s.phase==SessionPhase.Result&&s.LastReport!=null&&s.LastReport.landed,"Phone flight uses live PhysX and reaches a landed report");result.flightHeight=s.lastHeight;
            Check(phone.CurrentView==PhoneView.Terminal,"Landing presents the report on the scene CRT");
            yield return new WaitForSecondsRealtime(.7f);
            uv=phone.flow.dashboard.ControlUV(phone.flow.primary.label.text);
            controlAt=s.rig.view.WorldToScreenPoint(screen.transform.TransformPoint(new Vector3((uv.x-.5f)*.764f,(uv.y-.5f)*.573f,-.02f)));
            yield return Tap(21,controlAt);while(s.IsTransferring)yield return null;yield return null;
            Check(s.phase==SessionPhase.Build&&s.bottle&&s.Evaluate().finCount==1,"Real touch on CRT retry retains the complete design");
            Check(phone.CurrentView==PhoneView.Workbench,"Retry restores the workbench camera");
            Check(FindAnyObjectByType<WorkshopCRT>().Texture.width==620,"Phone CRT uses its own resolution independently of Quest");
        }
    }
}
#endif
