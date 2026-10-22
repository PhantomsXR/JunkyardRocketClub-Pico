#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public sealed class WorkshopAssemblyValidation:MonoBehaviour
    {
        [Serializable] sealed class Result {public bool passed;public string error;public List<string> checks=new List<string>();public List<string> runtimeErrors=new List<string>();public int width,height;public float flightHeight;}
        const string Folder="Builds/Validation/Assembly";Result result=new Result();WorkshopSession s;WorkshopAssemblyInspection inspection;WorkshopMobileController phone;
        ClubProgress original;Touchscreen screen;InputSettings.BackgroundBehavior oldBackground;InputSettings.EditorInputBehaviorInPlayMode oldInput;float oldTime;
        public void Begin()
        {
            oldBackground=InputSystem.settings.backgroundBehavior;oldInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.logMessageReceived+=Log;StartCoroutine(Driver());
        }
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(text);}
        void Check(bool value,string message){if(!value)throw new Exception(message);result.checks.Add(message);}
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();inspection=s.inspection;phone=s.GetComponent<WorkshopMobileController>();original=s.progress;oldTime=Time.timeScale;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            if(phone)phone.CancelPointer();inspection.Close(true);if(screen!=null)InputSystem.RemoveDevice(screen);
            s.progress=original;Time.timeScale=oldTime;InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldInput;Application.logMessageReceived-=Log;
            result.passed=result.error==null&&result.runtimeErrors.Count==0;Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder+"/assembly-validation.json",JsonUtility.ToJson(result,true));File.WriteAllText(Folder+"/assembly-validation-"+result.width+"x"+result.height+".json",JsonUtility.ToJson(result,true));Debug.Log("Assembly validation "+(result.passed?"PASS":"FAIL")+" / "+result.checks.Count+" checks / "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id.StartsWith(id));
        WorkshopPart Add(string id)
        {var p=s.parts.FirstOrDefault(p=>!p.attached&&p.definition==D(id))??WorkshopPart.Spawn(D(id),s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Install "+id);return p;}
        Vector2 At(Vector3 world)=>s.rig.view.WorldToScreenPoint(world);
        Vector2 At(WorkshopPart part)=>At(part.GetComponent<Collider>().bounds.center);
        void Touch(int id,Phase phase,Vector2 at)=>InputSystem.QueueStateEvent(screen,new TouchState{touchId=id,phase=phase,position=at,pressure=phase==Phase.Ended||phase==Phase.Canceled?0:1});
        IEnumerator Tap(Vector2 at,int id=1)
        {Touch(id,Phase.Began,at);yield return null;yield return null;Touch(id,Phase.Ended,at);yield return null;yield return null;}
        IEnumerator Action(string text){yield return Tap(At(inspection.Panel.ActionPoint(text)));yield return new WaitForSecondsRealtime(.15f);}
        void Capture(string name)
        {var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Folder+"/"+name+".png",texture.EncodeToPNG());Destroy(texture);}
        IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);result.width=Screen.width;result.height=Screen.height;Check(phone&&s.rig.touch,"Touch preview uses the shared exploded inspector");
            string path=Path.GetFullPath(Folder+"/isolated-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.fill=.3f;s.launchPower=.65f;s.liquid=WorkshopAssets.Active.liquids[0];phone.SetView(PhoneView.Workbench,true);
            var bottle=Add("01");Add("03");Add("06");for(int i=0;i<3;i++)Add("04");
            screen=InputSystem.AddDevice<Touchscreen>("Assembly validation touches");yield return new WaitForSecondsRealtime(.6f);
            Check(!inspection.IsOpen&&inspection.Expansion==0&&!inspection.Panel.gameObject.activeSelf,"Installed rocket starts assembled with no component popup");
            string blueprint=JsonUtility.ToJson(s.CaptureDesign());yield return new WaitForEndOfFrame();Capture("01-default-assembled");
            yield return Tap(At(bottle));yield return new WaitForSecondsRealtime(.7f);
            Check(inspection.IsOpen&&inspection.Expansion==1&&phone.CurrentView==PhoneView.Inspection,"A real touchscreen tap opens the rocket and its inspection camera");
            Check(JsonUtility.ToJson(s.CaptureDesign())==blueprint,"Exploding the view does not alter saved assembly poses or cost");
            var fin=s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).OrderBy(p=>p.assemblyPosition.z).First();
            Check(Vector3.Distance(fin.transform.localPosition,fin.assemblyPosition)>.1f,"Exploded parts visibly separate while their logical mount stays intact");
            yield return Tap(At(fin));Check(inspection.Selected==fin,"Tapping an exploded part selects that exact instance");
            yield return new WaitForSecondsRealtime(.4f);yield return new WaitForEndOfFrame();Capture("02-exploded-selected");
            yield return Action("合拢");yield return new WaitForSecondsRealtime(.6f);
            Check(!inspection.IsOpen&&Vector3.Distance(fin.transform.localPosition,fin.assemblyPosition)<.001f&&Vector3.Distance(bottle.transform.position,s.buildPosition)<.001f,"Contextual close restores the assembled rocket exactly");
            yield return Tap(At(bottle));yield return new WaitForSecondsRealtime(.7f);inspection.Select(fin);yield return new WaitForSecondsRealtime(.4f);
            yield return Action("更换");Check(inspection.Mode==AssemblyInspectionMode.Replace&&inspection.Panel.FilteredCount==6,"Replacement opens all six fin styles in a virtualized catalogue");
            yield return new WaitForSecondsRealtime(.3f);var listPoint=At(inspection.Panel.LibraryPoint);Touch(19,Phase.Began,listPoint);yield return null;yield return null;
            Touch(19,Phase.Moved,listPoint+Vector2.up*100);yield return null;yield return null;Touch(19,Phase.Ended,listPoint+Vector2.up*100);yield return null;yield return null;
            Check(inspection.Panel.LibraryScrollOffset>20,"A real finger scrolls beyond the first four catalogue entries without replacing a part");inspection.Panel.Scroll(new Vector2(0,-1000));yield return null;
            yield return new WaitForSecondsRealtime(.3f);yield return Tap(At(inspection.Panel.CandidatePoint(D("05"))));
            Check(inspection.Candidate==D("05")&&fin.definition==D("04"),"Tapping a candidate previews it without committing or duplicating the original");
            yield return new WaitForEndOfFrame();Capture("03-replacement-library");
            yield return Action("取消");Check(fin.definition==D("04")&&fin.Visual.gameObject.activeSelf,"Cancel restores the original model and definition");
            int identity=fin.instanceNumber,count=s.parts.Count;float mass=s.Evaluate().dryMass;
            yield return Action("更换");inspection.PreviewReplacement(D("05"));yield return new WaitForSecondsRealtime(.2f);yield return Action("确认更换");
            Check(fin.definition==D("05")&&fin.instanceNumber==identity&&s.parts.Count==count&&Mathf.Abs(s.Evaluate().dryMass-mass-.010f)<.0001f,"Confirm changes this instance and physical mass once without spawning another part");
            s.UndoDesign();Check(fin.definition==D("04")&&fin.attached,"One undo restores the previous part definition and pose");
            inspection.Open();yield return new WaitForSecondsRealtime(.5f);inspection.Select(fin);yield return new WaitForSecondsRealtime(.4f);
            yield return Action("调整");Check(inspection.IsAdjusting&&inspection.Gizmo.Visible&&!s.EditingAssemblyPose,"Adjust shows simple tools without opening an idle transaction");
            var oldPosition=fin.assemblyPosition;var oldRotation=fin.assemblyRotation;
            yield return Action("旋转");yield return Action("精细调整");yield return Action("中心轴心");
            var pivot=inspection.Gizmo.Pivot;float a=35*Mathf.Deg2Rad,b=82*Mathf.Deg2Rad;
            var from=At(pivot+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.115f);var to=At(pivot+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*.115f);
            Touch(11,Phase.Began,from);yield return null;yield return null;Check(inspection.Gizmo.Dragging,"A real touch acquires the visible rotation ring");
            Touch(11,Phase.Moved,to);yield return null;yield return null;Touch(11,Phase.Ended,to);yield return null;yield return null;
            Check(Quaternion.Angle(fin.assemblyRotation,oldRotation)>25,"Ring rotation is continuous beyond the old 25 degree clamp");
            var beforeCancel=fin.assemblyRotation;Touch(12,Phase.Began,from);yield return null;yield return null;Touch(12,Phase.Moved,to);yield return null;yield return null;Touch(12,Phase.Canceled,to);yield return null;yield return null;
            Check(!inspection.Gizmo.Dragging&&Quaternion.Angle(fin.assemblyRotation,beforeCancel)<.01f,"OS cancellation releases the gizmo and restores the in-progress rotation");
            yield return new WaitForEndOfFrame();Capture("04-rotation-tool");yield return Action("返回");Check(!s.EditingAssemblyPose,"Returning after release keeps the pose committed and releases transform ownership");
            s.UndoDesign();Check(Quaternion.Angle(fin.assemblyRotation,oldRotation)<.01f&&Vector3.Distance(fin.assemblyPosition,oldPosition)<.001f,"Pose edit is restored by one undo");
            inspection.Open();yield return new WaitForSecondsRealtime(.5f);inspection.Select(fin);yield return new WaitForSecondsRealtime(.3f);
            var worldPosition=fin.transform.position;var worldRotation=fin.transform.rotation;count=s.parts.Count;
            yield return Action("卸下");yield return new WaitForSecondsRealtime(2.2f);
            Check(!fin.attached&&fin.workbenchLoose&&inspection.Selected==fin&&fin.gameObject.activeInHierarchy&&s.parts.Count==count,"Detach preserves the same visible selected object instead of destroying or returning it");
            Check(Vector3.Distance(fin.transform.position,worldPosition)<.001f&&Quaternion.Angle(fin.transform.rotation,worldRotation)<.01f&&s.Evaluate().finCount==2,"Detached object retains visible pose and is immediately excluded from rocket physics");
            yield return new WaitForEndOfFrame();Capture("05-detached-loose-part");
            yield return Action("拿起");fin.transform.position+=new Vector3(.08f,.04f,0);fin.body.position=fin.transform.position;yield return Action("取消");
            Check(!fin.attached&&Vector3.Distance(fin.transform.position,worldPosition)<.001f,"Cancelling loose-part manipulation restores its exact visible starting pose");
            yield return Action("拿起");yield return Action("返回");yield return new WaitForSecondsRealtime(.6f);
            Check(!fin.body.isKinematic&&fin.body.useGravity&&fin.workbenchLoose&&!fin.attached,"Placing a detached part hands it to real gravity and collision on the bench");
            s.UndoDesign();Check(!fin.attached&&Vector3.Distance(fin.transform.position,worldPosition)<.001f,"One undo restores the loose part rather than losing or duplicating it");
            inspection.Open();yield return new WaitForSecondsRealtime(.5f);inspection.Select(fin);yield return new WaitForSecondsRealtime(.3f);
            yield return Action("装回原位");Check(fin.attached&&fin.instanceNumber==identity,"Explicit reinstall reuses the original object and mounting pose");
            inspection.Close(true);var extra=new List<WorkshopPart>();for(int i=0;i<4;i++)extra.Add(Add("04"));inspection.Open();yield return new WaitForSecondsRealtime(.5f);
            Check(s.Evaluate().finCount==7&&s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==7,"More than three and more than six fins remain independent assembly instances");
            Check(extra.All(p=>Vector3.Distance(p.transform.localPosition,p.assemblyPosition)>.1f),"Additional instances receive exploded-layout positions without changing mount data");
            inspection.Close(true);foreach(var p in extra)s.Detach(p,true);inspection.Open();yield return new WaitForSecondsRealtime(.5f);inspection.Select(fin);yield return new WaitForSecondsRealtime(.3f);
            yield return Action("调整");s.BeginAssemblyPose(fin);s.QuickLaunch();Check(s.phase==SessionPhase.Build,"An actively edited pose cannot accidentally launch the rocket");inspection.CancelOperation();
            inspection.Close(true);phone.SetView(PhoneView.Workbench,true);yield return new WaitForSecondsRealtime(.5f);
            yield return Tap(At(phone.flow.primary.GetComponent<Collider>().bounds.center));Check(s.phase!=SessionPhase.Build&&!inspection.IsOpen&&inspection.Expansion==0,"Physical launch closes inspection before loading the real rocket");
            Time.timeScale=3;float until=Time.realtimeSinceStartup+40;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport!=null&&s.LastReport.landed,"The assembled design completes an actual PhysX flight and landing");result.flightHeight=s.lastHeight;
            s.Retry();while(s.IsTransferring)yield return null;Time.timeScale=1;yield return new WaitForSecondsRealtime(.3f);
            Check(!inspection.IsOpen&&s.bottle&&s.Evaluate().finCount==3,"Retry returns the complete design assembled without reopening inspection");
            Check(result.runtimeErrors.Count==0,"No runtime exceptions in assembly, UI or flight");
        }
    }
}
#endif
