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
    // Play-mode integration tests: queued device events, rendered screenshots, real scene blockers.
    public sealed class WorkshopSpatialUIValidation:MonoBehaviour
    {
        [Serializable] public sealed class Report
        {public bool passed;public int width,height,frames;public string error;public List<string> checks=new List<string>(),errors=new List<string>(),screenshots=new List<string>();}
        public Report result=new Report();public bool Done {get;private set;}
        const string Folder="Builds/Validation/SpatialUI";
        WorkshopSession s;WorkshopAssemblyInspection inspection;WorkshopMobileController phone;Touchscreen screen;ClubProgress original;
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode input;float oldTime;GameObject blocker;
        Camera View=>s.rig.view;
        public void Begin()
        {
            background=InputSystem.settings.backgroundBehavior;input=InputSystem.settings.editorInputBehaviorInPlayMode;oldTime=Time.timeScale;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.logMessageReceived+=Log;StartCoroutine(Driver());
        }
        void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.errors.Add(text);}
        void Check(bool condition,string text){if(!condition)throw new Exception(text);result.checks.Add(text);}
        IEnumerator Driver()
        {
            yield return new WaitForSecondsRealtime(.6f);s=FindAnyObjectByType<WorkshopSession>();inspection=s.inspection;phone=s.GetComponent<WorkshopMobileController>();original=s.progress;
            result.width=Screen.width;result.height=Screen.height;int frame=Time.frameCount;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                bool more=false;object next=null;
                try{more=stack.Peek().MoveNext();if(more)next=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();break;}
                if(!more){stack.Pop();continue;}if(next is IEnumerator nested){stack.Push(nested);continue;}yield return next;
            }
            if(result.error!=null){yield return new WaitForEndOfFrame();Capture("failure");}
            phone.CancelPointer();inspection.Close(true);if(blocker)Destroy(blocker);if(screen!=null)InputSystem.RemoveDevice(screen);
            s.progress=original;Time.timeScale=oldTime;InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=input;Application.logMessageReceived-=Log;
            result.frames=Time.frameCount-frame;result.passed=result.error==null&&result.errors.Count==0;Done=true;Directory.CreateDirectory(Folder);
            File.WriteAllText(Folder+"/spatial-ui-"+result.width+"x"+result.height+".json",JsonUtility.ToJson(result,true));
            Debug.Log("Spatial UI playtest "+(result.passed?"PASS":"FAIL")+" / "+result.checks.Count+" / "+result.error);
        }
        RocketPartDefinition D(string id)=>s.shop.catalog.First(d=>d.id.StartsWith(id));
        WorkshopPart Add(string id)
        {var p=s.parts.FirstOrDefault(p=>!p.attached&&p.definition==D(id))??WorkshopPart.Spawn(D(id),s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Install "+id);return p;}
        Vector2 At(Vector3 world)=>View.WorldToScreenPoint(world);
        Vector2 At(WorkshopPart p)=>At(WorkshopArt.VisualBounds(p.Visual.gameObject).center);
        void Touch(int id,Phase phase,Vector2 at)=>InputSystem.QueueStateEvent(screen,new TouchState{touchId=id,phase=phase,position=at,pressure=phase==Phase.Ended||phase==Phase.Canceled?0:1});
        IEnumerator Tap(Vector2 point,int id=71)
        {Touch(id,Phase.Began,point);yield return null;yield return null;Touch(id,Phase.Ended,point);yield return null;yield return null;}
        IEnumerator Action(string text)
        {
            var world=inspection.Panel.ActionPoint(text);var point=At(world);
            Check(inspection.Panel.CanReceive(View.ScreenPointToRay(point)),"Visible action is reachable: "+text);
            Check(inspection.Panel.ActionFullyVisible(text),"Whole action is unclipped: "+text);
            yield return Tap(point);yield return new WaitForSecondsRealtime(.25f);
        }
        void Capture(string name)
        {
            Directory.CreateDirectory(Folder);string path=Folder+"/"+result.width+"x"+result.height+"-"+name+".png";
            var texture=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(path,texture.EncodeToPNG());Destroy(texture);result.screenshots.Add(path);
        }
        // Independent projection checks on rendered geometry, not ActionPoint-only assertions.
        Rect Projection(Bounds bounds)
        {
            Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;
            for(int i=0;i<8;i++)
            {var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var p=View.WorldToViewportPoint(corner);min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        void Layout(string context)
        {
            var panel=inspection.Panel;Check(panel.LayoutClear,context+": layout found clear space");
            var size=panel.WorldSize;Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;
            for(int i=0;i<4;i++)
            {var p=View.WorldToViewportPoint(panel.transform.position+panel.transform.right*size.x*((i&1)==0?-.5f:.5f)+panel.transform.up*size.y*((i&2)==0?-.5f:.5f));Check(p.z>0,context+": panel corner is in front");min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            var rect=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            Check(min.x>.025f&&max.x<.975f&&min.y>.035f&&max.y<.96f,context+": entire panel fits viewport");
            foreach(var p in s.parts.Where(p=>p.attached||p==inspection.Selected))
                Check(!rect.Overlaps(Projection(WorkshopArt.VisualBounds(p.Visual.gameObject))),context+": panel does not cover component #"+p.instanceNumber);
            Check(panel.transform.position.y-size.y*.5f>1.04f,context+": panel clears tabletop");
            if(inspection.Mode==AssemblyInspectionMode.Part)Check(panel.DetailsFullyVisible,context+": all component metrics fit without scrolling");
        }
        IEnumerator Drag(Vector2 from,Vector2 to,bool cancel=false,int id=82)
        {
            Touch(id,Phase.Began,from);yield return null;yield return null;
            Check(inspection.Gizmo.Dragging,"A real touch acquires the displayed manipulation control");
            for(int i=1;i<=10;i++){Touch(id,Phase.Moved,Vector2.Lerp(from,to,i/10f));yield return null;yield return null;}
            Touch(id,cancel?Phase.Canceled:Phase.Ended,to);yield return null;yield return null;yield return new WaitForSecondsRealtime(.2f);
        }
        IEnumerator Run()
        {
            Check(phone&&s.rig.touch,"Editor runs mobile input preview");Directory.CreateDirectory(Folder);
            string path=Path.GetFullPath(Folder+"/isolated-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.fill=.3f;s.launchPower=.65f;s.liquid=WorkshopAssets.Active.liquids[0];
            var bottle=Add("01");Add("03");Add("06");var fin=Add("04");Add("04");Add("04");phone.SetView(PhoneView.Workbench,true);
            screen=InputSystem.AddDevice<Touchscreen>("Spatial UI playtest touches");yield return new WaitForSecondsRealtime(.8f);
            Check(!inspection.IsOpen&&!inspection.Panel.gameObject.activeSelf,"Default assembled rocket has no component UI");
            yield return Tap(At(bottle));yield return new WaitForSecondsRealtime(.8f);
            Check(inspection.IsOpen&&!inspection.Selected&&!inspection.Panel.gameObject.activeSelf,"Tap opens exploded overview without an unsolicited inspector");
            foreach(var p in s.parts.Where(p=>p.attached).ToArray())
            {yield return Tap(At(p));yield return new WaitForSecondsRealtime(.2f);Check(inspection.Selected==p,"Touch selects visible instance #"+p.instanceNumber);Layout("Select #"+p.instanceNumber);}
            yield return Tap(At(fin));yield return new WaitForSecondsRealtime(.3f);yield return new WaitForEndOfFrame();Capture("selected");
            phone.ZoomBy(1.8f);yield return new WaitForSecondsRealtime(.7f);Layout("Near zoom");
            yield return Action("更换");yield return new WaitForSecondsRealtime(.7f);Layout("Near zoom catalogue");yield return Action("取消");
            phone.ZoomBy(.6f);yield return new WaitForSecondsRealtime(.7f);phone.ZoomBy(.7f);yield return new WaitForSecondsRealtime(.7f);Layout("Far zoom");phone.ZoomBy(1/.7f);yield return new WaitForSecondsRealtime(.7f);
            var contextStock=FindObjectsByType<WorkshopDisplayItem>().First(p=>p.definition&&p.name.StartsWith("Display "));
            phone.Inspect(contextStock.definition,contextStock.transform);yield return new WaitForSecondsRealtime(.7f);
            Check(!inspection.IsOpen&&!inspection.Panel.gameObject.activeSelf&&s.shop.inspector.gameObject.activeSelf,"Switching to supply inspection leaves exactly one information context");
            yield return Tap(At(s.shop.inspector.ActionWorldPoint("close")));yield return new WaitForSecondsRealtime(.5f);
            yield return Tap(At(bottle));yield return new WaitForSecondsRealtime(.7f);yield return Tap(At(fin));yield return new WaitForSecondsRealtime(.2f);
            // Block the real button while its pointer is captured: neither re-layout nor hidden clicking may rescue the press.
            Vector3 action=inspection.Panel.ActionPoint("更换");var ray=View.ScreenPointToRay(At(action));var panelAt=inspection.Panel.transform.position;var panelRotation=inspection.Panel.transform.rotation;var cameraAt=View.transform.position;
            Touch(73,Phase.Began,At(action));yield return null;yield return null;
            Check(inspection.HasPointerCapture,"Touch captures the UI before the blocker is introduced");cameraAt=View.transform.position;
            blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.name="Playtest opaque button occluder";blocker.transform.SetPositionAndRotation(action-ray.direction*.09f,inspection.Panel.transform.rotation);blocker.transform.localScale=new Vector3(.09f,.09f,.035f);
            yield return new WaitForSecondsRealtime(.8f);
            Check(!inspection.Panel.TryRayPoint(ray,out _),"Opaque foreground geometry rejects UI ray");
            Check(!inspection.BlocksRay(ray),"Occluded UI does not claim the world pointer");
            Check(Vector3.Distance(panelAt,inspection.Panel.transform.position)<.0001f&&Quaternion.Angle(panelRotation,inspection.Panel.transform.rotation)<.01f,"Held pointer freezes position AND orientation");
            Check(Vector3.Distance(cameraAt,View.transform.position)<.0001f,"UI press also freezes the phone inspection camera transition");
            Touch(73,Phase.Ended,At(action));yield return null;yield return null;Check(inspection.Mode==AssemblyInspectionMode.Part,"Releasing on an occluded button does not activate replacement");
            Destroy(blocker);yield return new WaitForSecondsRealtime(.5f);Layout("After blocker removed");
            var doc=inspection.Panel.GetComponent<UIDocument>();var button=doc.rootVisualElement.Query<Button>().ToList().First(b=>b.text=="更换");
            var padded=button.ChangeCoordinatesTo(doc.rootVisualElement,new Vector2(4,button.layout.height*.5f));var size=doc.worldSpaceSize;
            yield return Tap(At(inspection.Panel.transform.TransformPoint(new Vector3((padded.x-size.x*.5f)/500,(size.y*.5f-padded.y)/500,0))));yield return new WaitForSecondsRealtime(.3f);
            Check(inspection.Mode==AssemblyInspectionMode.Replace&&inspection.Panel.FilteredCount>3,"Tapping painted button padding opens a catalogue with more than three styles");Layout("Replacement");
            Check(doc.rootVisualElement.Query<ScrollView>().ToList().Count==1,"Catalogue has exactly one scroll container");
            var list=At(inspection.Panel.LibraryPoint);Touch(75,Phase.Began,list);yield return null;yield return null;
            Touch(75,Phase.Moved,list+Vector2.up*130);yield return null;yield return null;Touch(75,Phase.Ended,list+Vector2.up*130);yield return null;yield return null;
            Check(inspection.Panel.LibraryScrollOffset>20,"Real touch scroll reveals later styles without confirmation");
            var candidates=s.shop.catalog.Where(d=>d.kind==PartKind.Fin).ToArray();var later=candidates.Last();
            yield return Tap(At(inspection.Panel.CandidatePoint(later)));Check(inspection.Candidate==later&&fin.definition==D("04"),"Later catalogue item previews without changing original");
            yield return new WaitForEndOfFrame();Capture("replacement-scrolled");yield return Action("取消");
            Check(fin.definition==D("04")&&fin.Visual.gameObject.activeSelf,"Cancel restores original component");
            yield return Action("调整");Check(inspection.IsAdjusting&&!s.EditingAssemblyPose&&!inspection.Precise,"Simple adjustment starts without a pending transaction or precision toolbar");
            yield return Action("旋转");yield return new WaitForSecondsRealtime(.2f);
            var oldRotation=fin.assemblyRotation;var markerLocal=fin.transform.InverseTransformDirection(-View.transform.forward*.05f);var markerBefore=At(fin.transform.position+fin.transform.TransformDirection(markerLocal));
            var pivot=inspection.Gizmo.Pivot;var from=At(pivot);var to=from+new Vector2(42,26)*Screen.height/750f;
            yield return Drag(from,to);Check(Quaternion.Angle(fin.assemblyRotation,oldRotation)>15,"Free rotation accepts a continuous arbitrary angle");
            Check(At(fin.transform.position+fin.transform.TransformDirection(markerLocal)).x>markerBefore.x,"Visible front hemisphere follows a rightward drag instead of rotating backwards");
            Check(!s.EditingAssemblyPose&&!inspection.Pending,"Release commits adjustment without an extra Complete step");
            var committed=fin.assemblyRotation;from=At(inspection.Gizmo.Pivot);yield return Drag(from,from+new Vector2(-32,24)*Screen.height/750f,true);
            Check(Quaternion.Angle(fin.assemblyRotation,committed)<.01f&&!inspection.HasPointerCapture,"OS cancellation restores only the current gesture");
            yield return new WaitForEndOfFrame();Capture("simple-rotation");
            yield return Action("精细调整");Check(inspection.Precise,"Precision tools require an explicit request");Layout("Precision rotation");yield return new WaitForEndOfFrame();Capture("precision-rotation");yield return Action("收起精细调整");
            yield return Action("撤销");Check(Quaternion.Angle(fin.assemblyRotation,oldRotation)<.01f&&inspection.IsOpen&&inspection.IsAdjusting,"A real Undo button restores the last rotation without closing inspection");
            yield return Action("返回");
            inspection.Open();yield return new WaitForSecondsRealtime(.5f);yield return Tap(At(fin));yield return new WaitForSecondsRealtime(.2f);
            var before=fin.transform.position;int count=s.parts.Count;yield return Action("卸下");
            Check(!fin.attached&&fin.workbenchLoose&&s.parts.Count==count&&inspection.Selected==fin&&Vector3.Distance(fin.transform.position,before)<.001f,"Detach preserves the same selected object and visible pose");
            yield return Action("装回原位");Check(fin.attached,"Explicit reinstall preserves the original instance");
            inspection.Close(true);var extras=new List<WorkshopPart>();for(int i=0;i<9;i++)extras.Add(Add("04"));inspection.Open();yield return new WaitForSecondsRealtime(.8f);
            foreach(var p in s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).ToArray())
            {yield return Tap(At(p));yield return new WaitForSecondsRealtime(.15f);Check(inspection.Selected==p,"Twelve-piece layout selects instance #"+p.instanceNumber);Layout("Twelve-piece #"+p.instanceNumber);}
            yield return new WaitForEndOfFrame();Capture("twelve-components");
            yield return Tap(At(bottle));yield return new WaitForSecondsRealtime(.2f);yield return Action("更换");
            yield return Tap(At(inspection.Panel.CandidatePoint(D("10"))));yield return new WaitForSecondsRealtime(.2f);Check(inspection.Candidate==D("10"),"Real catalogue touch previews a taller bottle");Layout("Tall bottle preview");
            yield return Action("确认更换");Check(bottle.definition==D("10"),"Confirm replaces bottle while preserving accessory instances");Layout("Tall bottle with twelve fins");yield return new WaitForEndOfFrame();Capture("tall-bottle-twelve-components");
            // Orbit using blank-sky touch gestures, then verify a new real component selection.
            for(int orbit=0;orbit<2;orbit++)
            {
                var cameraBefore=View.transform.rotation;var sky=new Vector2(Screen.width*.68f,Screen.height*.93f);var end=sky+Vector2.right*Screen.width*(orbit==0?.10f:-.20f);
                Touch(91,Phase.Began,sky);yield return null;yield return null;Touch(91,Phase.Moved,end);yield return null;yield return null;Touch(91,Phase.Ended,end);yield return new WaitForSecondsRealtime(.7f);
                Check(Quaternion.Angle(cameraBefore,View.transform.rotation)>3,"Blank-space touch actually orbits camera "+orbit);
                yield return Tap(At(fin));yield return new WaitForSecondsRealtime(.2f);Check(inspection.Selected==fin,"Select after camera orbit "+orbit);Layout("Orbit "+orbit);
            }
            inspection.Close(true);foreach(var p in extras)s.Detach(p,true);inspection.Open();yield return new WaitForSecondsRealtime(.6f);yield return Tap(At(fin));yield return new WaitForSecondsRealtime(.2f);
            yield return Action("调整");yield return Action("移动");var oldPosition=fin.assemblyPosition;
            from=At(inspection.Gizmo.Pivot);yield return Drag(from,from+new Vector2(14,16)*Screen.height/750f);
            Check(s.ValidAssemblyPose(fin)&&Vector3.Distance(fin.assemblyPosition,oldPosition)>.001f&&!s.EditingAssemblyPose,"Surface move commits a valid new mounting point on release");
            var launch=At(phone.flow.primary.GetComponent<Collider>().bounds.center);
            Check(launch.x>20&&launch.x<Screen.width-20&&launch.y>30&&launch.y<Screen.height-30,"Physical launch key remains inside the inspection camera frame");
            yield return Tap(launch);Check(!inspection.IsOpen&&s.phase!=SessionPhase.Build,"Real touch on physical launch key directly leaves idle adjustment and closes inspection");
            Time.timeScale=3;float until=Time.realtimeSinceStartup+45;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<until)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport!=null&&s.LastReport.landed,"Edited assembly completes real flight and landing");s.Retry();while(s.IsTransferring)yield return null;Time.timeScale=oldTime;
            Check(!inspection.IsOpen&&s.bottle,"Retry returns to assembled workbench");
            var stock=FindObjectsByType<WorkshopDisplayItem>().First(p=>p.definition&&p.name.StartsWith("Display "));
            phone.Inspect(stock.definition,stock.transform);yield return new WaitForSecondsRealtime(.7f);
            Check(s.shop.inspectorMotion.LayoutClear,"Supply information uses the same clear-space layout");
            var close=s.shop.inspector.ActionWorldPoint("close");Check(s.shop.inspector.TryRayPoint(View.ScreenPointToRay(At(close)),out _),"Supply close action is visible and reachable");
            yield return new WaitForEndOfFrame();Capture("supply-information");yield return Tap(At(close));Check(phone.CurrentView==PhoneView.Workbench,"Actual touch closes supply information once");
            var can=FindAnyObjectByType<WorkshopLiquidContainer>();yield return new WaitForSecondsRealtime(.3f);yield return Tap(At(can.GetComponent<Collider>().bounds.center));yield return new WaitForSecondsRealtime(.7f);
            Check(s.shop.inspector.liquidDefinition==can.definition&&s.shop.inspectorMotion.LayoutClear,"Tapping liquid opens readable scene-owned information without intersection");
            yield return new WaitForEndOfFrame();Capture("liquid-information");
            yield return Tap(At(s.shop.inspector.ActionWorldPoint("close")));Check(phone.CurrentView==PhoneView.Workbench,"Actual touch closes liquid information once");
            Check(result.errors.Count==0,"No runtime errors during device input, layout, editing and flight");
        }
    }
}
#endif
