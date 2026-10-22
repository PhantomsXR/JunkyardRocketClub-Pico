using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using JunkyardRocketClub;
using Phase=UnityEngine.InputSystem.TouchPhase;

public static class ContinuousAssemblyCheck
{
    public static Task<string> Run()=>RunInternal(false);
    public static Task<string> Stress()=>RunInternal(true);
    public static Task<string> Touch()=>RunInternal(false,true);
    public static Task<string> StressTouch()=>RunInternal(true,true);
    static async Task<string> RunInternal(bool stress,bool touchInput=false)
    {
        const string folder="Builds/Validation/ContinuousAssembly";Directory.CreateDirectory(folder);
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();var inspection=s.inspection;var panel=inspection.Panel;
        var original=s.progress;var native=InputSystem.devices.OfType<Mouse>().Where(m=>m.enabled).ToArray();var previous=Mouse.current;
        var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        Mouse mouse=null;Touchscreen touchscreen=null;var checks=new List<string>();string error=null;Vector3 baseline=default;Quaternion rotation=default;float maxMove=0,maxTurn=0;int frame=Time.frameCount;
        void Begin(Vector2 p){if(touchInput)InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=81,phase=Phase.Began,position=p,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});}
        void Move(Vector2 p){if(touchInput)InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=81,phase=Phase.Moved,position=p,pressure=1});else InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});}
        void End(Vector2 p){if(touchInput)InputSystem.QueueStateEvent(touchscreen,new TouchState{touchId=81,phase=Phase.Ended,position=p});else InputSystem.QueueStateEvent(mouse,new MouseState{position=p});}
        void Check(bool value,string message){if(!value)throw new Exception(message);checks.Add(message);}
        async Task Tap(Vector3 world,int delay=300)
        {
            if(!float.IsFinite(world.sqrMagnitude))throw new Exception("No materialized click target");var at=(Vector2)s.rig.view.WorldToScreenPoint(world);
            Begin(at);await Task.Delay(70);End(at);await Task.Delay(delay);
        }
        void Stable(string action){var d=Vector3.Distance(baseline,s.rig.view.transform.position);var a=Quaternion.Angle(rotation,s.rig.view.transform.rotation);maxMove=Mathf.Max(d,maxMove);maxTurn=Mathf.Max(a,maxTurn);Check(d<.001f&&a<.05f,action+" keeps the camera");}
        async Task Shot(string name){ScreenCapture.CaptureScreenshot(folder+"/"+(s.rig.touch?"mobile":"pc")+"-"+Screen.width+"x"+Screen.height+(stress?"-stress":"")+(touchInput?"-touch":"")+"-"+name+".png");await Task.Delay(100);}
        async Task ChooseInstance(WorkshopPart part)
        {
            for(int tries=0;tries<40;tries++)
            {
                var root=panel.GetComponent<UIDocument>().rootVisualElement;var button=root.Query<Button>(className:"part-tile").ToList().FirstOrDefault(b=>ReferenceEquals(b.userData,part));
                if(button!=null){var b=WorkshopSpatialUI.ElementBounds(root,button);if(WorkshopSpatialUI.ElementContains(root,button,b.min+Vector2.one)&&WorkshopSpatialUI.ElementContains(root,button,b.max-Vector2.one)){await Tap(panel.InstancePoint(part));return;}}
                Vector2 p=s.rig.view.WorldToScreenPoint(panel.LibraryPoint);
                if(touchInput){Begin(p+Vector2.down*30);await Task.Delay(70);Move(p+Vector2.up*80);await Task.Delay(80);End(p+Vector2.up*80);await Task.Delay(120);}
                else{InputSystem.QueueStateEvent(mouse,new MouseState{position=p,scroll=Vector2.down*120});await Task.Delay(130);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(70);}
            }
            throw new Exception("Could not reach instance #"+part.instanceNumber);
        }
        try
        {
            foreach(var m in native)InputSystem.DisableDevice(m);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse=InputSystem.AddDevice<Mouse>("Continuous assembly input");mouse.MakeCurrent();
            if(touchInput){Check(phone&&s.rig.touch,"Actual Touchscreen runs mobile route");touchscreen=InputSystem.AddDevice<Touchscreen>();touchscreen.MakeCurrent();}
            var path=Path.GetFullPath(folder+"/isolated-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();foreach(var p in s.parts.ToArray())UnityEngine.Object.Destroy(p.gameObject);s.parts.Clear();s.phase=SessionPhase.Build;s.pressure=0;
            await Task.Delay(100);
            RocketPartDefinition Def(string id)=>s.shop.catalog.First(d=>d.id.StartsWith(id));
            WorkshopPart Add(string id)=>WorkshopPart.Spawn(Def(id),s,new Vector3(-.8f,1.2f,.1f));
            var bottle=Add("01");var nose=Add("03");var nozzle=Add("06");var first=Add("04");Add("04");Add("04");
            if(phone)phone.SetView(PhoneView.Workbench,true);await Task.Delay(300);Physics.SyncTransforms();
            foreach(var p in s.parts)
            {
                var vp=s.rig.view.WorldToViewportPoint(p.GetComponent<Collider>().bounds.center);Check(vp.x>0&&vp.x<1&&vp.y>0&&vp.y<1,"Starter instance in view #"+p.instanceNumber);
                var ray=s.rig.view.ScreenPointToRay(s.rig.view.WorldToScreenPoint(p.GetComponent<Collider>().bounds.center));
                var hit=Physics.RaycastAll(ray,20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide).OrderBy(h=>h.distance).Select(h=>h.collider.GetComponentInParent<WorkshopPart>()).FirstOrDefault(part=>part);
                Check(hit==p,"Starter centre ray identifies correct instance #"+p.instanceNumber);
            }
            await Shot("01-separated");baseline=s.rig.view.transform.position;rotation=s.rig.view.transform.rotation;
            await Tap(bottle.GetComponent<Collider>().bounds.center,800);
            if(phone)
            {Check(s.shop.inspector.gameObject.activeSelf&&s.shop.inspectorMotion.LayoutClear,"Bottle data is readable without focus");Stable("Inspect bottle");await Tap(s.shop.inspector.ActionWorldPoint("take"),500);}
            Check(s.bottle==bottle&&!inspection.IsOpen,"Bottle installs while default rocket remains closed");Stable("Install bottle");
            await Tap(first.GetComponent<Collider>().bounds.center,800);Check(inspection.IsOpen&&inspection.Selected==first&&panel.LayoutClear,"Loose fin opens existing component float tag");Stable("Select loose fin");await Shot("02-loose-tag");
            await Tap(panel.ActionPoint("装入火箭"),500);Check(first.attached&&inspection.IsOpen&&inspection.Selected==first,"Install loose fin keeps inspection active");Stable("Install first fin");
            for(int n=2;n<=3;n++){await Tap(panel.ActionPoint("再装一件"),500);Check(s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==n,"Continuous fin installation count "+n);Check(inspection.IsOpen&&panel.LayoutClear,"Tag remains readable after repeat "+n);Stable("Repeat fin "+n);}
            await Shot("03-three-fins");
            await Tap(panel.ActionPoint("组件"),650);Check(inspection.Mode==AssemblyInspectionMode.SelectPart&&panel.LayoutClear,"Local instance list is visible");await ChooseInstance(nose);Check(inspection.Selected==nose&&!nose.attached,"List selects nose by exact instance");Stable("Select from list");await Tap(panel.ActionPoint("装入火箭"),500);Check(nose.attached,"Nose installs from instance list without camera round trip");
            await Tap(panel.ActionPoint("组件"),650);await ChooseInstance(nozzle);await Tap(panel.ActionPoint("装入火箭"),500);Check(nozzle.attached,"Nozzle installs in same view");Stable("Install nozzle");
            await Tap(panel.ActionPoint("组件"),650);var middle=s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).OrderBy(p=>p.instanceNumber).ElementAt(1);await ChooseInstance(middle);Check(inspection.Selected==middle,"Select exact second same-type instance");await Shot("04-exact-selection");
            await Tap(panel.ActionPoint("卸下"),650);Check(!middle.attached&&middle.workbenchLoose&&middle.gameObject.activeInHierarchy,"Removed instance persists on parts riser");Stable("Remove");Check(panel.LayoutClear,"Removed part info remains accessible");await Shot("05-removed");
            await Tap(panel.ActionPoint("装回原位"),500);Check(middle.attached,"Restore reuses same instance");Stable("Restore");
            await Tap(panel.ActionPoint("调整"));await Tap(panel.ActionPoint("旋转"));var old=middle.assemblyRotation;var point=(Vector2)s.rig.view.WorldToScreenPoint(inspection.Gizmo.Pivot);
            Begin(point);await Task.Delay(70);Check(inspection.Gizmo.Dragging,"Free rotation captures pointer");Move(point+new Vector2(38,24));await Task.Delay(100);End(point+new Vector2(38,24));await Task.Delay(300);
            Check(Quaternion.Angle(old,middle.assemblyRotation)>10&&!s.EditingAssemblyPose,"Free rotation commits continuously");Stable("Rotate");await Tap(panel.ActionPoint("撤销"),500);Check(Quaternion.Angle(old,middle.assemblyRotation)<.1f,"Undo restores rotation");Stable("Undo");
            if(stress)
            {
                await Tap(panel.ActionPoint("返回"));
                for(int n=4;n<=WorkshopSession.MaxAccessoryCount;n++)
                {await Tap(panel.ActionPoint("再装一件"));Check(s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==n,"Repeated assembly reaches "+n+" fins");Check(panel.LayoutClear,"Repeat tag remains visible at "+n);Stable("Repeat "+n);if(n==7||n==12)await Shot("capacity-"+n);}
                int count=s.parts.Count;await Tap(panel.ActionPoint("再装一件"));Check(s.parts.Count==count,"Capacity limit creates no stray item");
                foreach(var fin in s.parts.Where(p=>p.attached&&p.definition.kind==PartKind.Fin).OrderBy(p=>p.instanceNumber).ToArray())
                {await Tap(panel.ActionPoint("组件"),350);Check(panel.LayoutClear,"Instance selector remains visible with 12 fins");await ChooseInstance(fin);Check(inspection.Selected==fin,"Select precise fin #"+fin.instanceNumber+" among 12");Stable("Select among 12");}
                await Shot("all-instances");
            }
            Check(Time.frameCount-frame>100,"Editor processed actual pointer frames");await Shot("06-complete");
        }
        catch(Exception e){error=e.ToString();await Shot("failure");}
        finally
        {
            if(phone)phone.CancelPointer();inspection.CancelPointer();if(touchscreen!=null)InputSystem.RemoveDevice(touchscreen);if(mouse!=null)InputSystem.RemoveDevice(mouse);foreach(var m in native)InputSystem.EnableDevice(m);if(previous!=null)previous.MakeCurrent();
            s.progress=original;InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;
        }
        var json=Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=error==null,error,input=touchInput?"Touchscreen":"Mouse",platform=s.rig.touch?"mobile-preview":"native-desktop",resolution=Screen.width+"x"+Screen.height,maxMove,maxTurn,frames=Time.frameCount-frame,checks},Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(folder+"/"+(s.rig.touch?"mobile":"pc")+"-"+Screen.width+"x"+Screen.height+(stress?"-stress":"")+(touchInput?"-touch":"")+".json",json);return json;
    }
}
