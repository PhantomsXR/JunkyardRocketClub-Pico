using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using JunkyardRocketClub;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

public static class SupplyInspectorCheck
{
    [Serializable] public class Result{public string id,view,visibility;public bool active,clear,ray;public Vector3 camera,card;public Vector2 size;public Vector3 scale;}
    [Serializable] public class Report{public List<Result> results;}
    public static Task<string> Run()=>RunKind(PartKind.Bottle);
    public static Task<string> Noses()=>RunKind(PartKind.Nose);
    public static Task<string> Fins()=>RunKind(PartKind.Fin);
    public static Task<string> Nozzles()=>RunKind(PartKind.Nozzle);
    public static Task<string> Weights()=>RunKind(PartKind.Weight);
    public static Task<string> Tape()=>RunKind(PartKind.Tape);
    public static async Task<string> AllCatalogue()
    {
        int count=0;
        foreach(PartKind kind in Enum.GetValues(typeof(PartKind)))
        {
            var result=Newtonsoft.Json.Linq.JArray.Parse(await RunKind(kind));
            foreach(var row in result)if(!(bool)row["active"]||!(bool)row["clear"]||!(bool)row["ray"]||(string)row["visibility"]!="Visible")throw new Exception("Catalogue info failed: "+row["id"]);
            count+=result.Count;
        }
        string json="{\"passed\":true,\"count\":"+count+"}";File.WriteAllText("Builds/Validation/ContinuousAssembly/catalogue-info.json",json);return json;
    }
    public static Task<string> Bench()=>ExtrasGroup(0);
    public static Task<string> Rack()=>ExtrasGroup(1);
    public static Task<string> Liquids()=>ExtrasGroup(2);
    public static async Task<string> ClickThrough()
    {
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();
        var old=Mouse.current;var mice=InputSystem.devices.OfType<Mouse>().Where(x=>x.enabled).ToArray();
        var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        foreach(var m in mice)InputSystem.DisableDevice(m);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();var probe=GameObject.CreatePrimitive(PrimitiveType.Cube);probe.name="Temporary click-through probe";probe.transform.localScale=Vector3.one*.04f;
        int count=0;probe.AddComponent<WorkshopButton>().Configure(_=>count++,null);
        async Task Tap(){var p=new Vector2(Screen.width*.12f,Screen.height*.12f);probe.transform.position=s.rig.view.ScreenPointToRay(p).GetPoint(.65f);Physics.SyncTransforms();InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(180);}
        try
        {
            var target=UnityEngine.Object.FindObjectsByType<WorkshopLiquidContainer>().First();
            phone.SetView(PhoneView.Inspection);s.shop.InspectLiquid(target.definition,target.transform,true);phone.SendMessage("ComposeInspection",target.transform);await Task.Delay(1000);
            await Tap();if(count!=0||phone.CurrentView!=PhoneView.Inspection)throw new Exception("Material inspection clicked through to scene action");
            phone.SetView(PhoneView.Workbench,true);await Task.Delay(100);await Tap();if(count!=1)throw new Exception("Control probe is not reachable in normal scene view");
            const string result="{\"passed\":true,\"inspectionBlocksSceneAction\":true,\"workbenchAllowsSceneAction\":true}";File.WriteAllText("Builds/Validation/SupplyInspector/click-through.json",result);return result;
        }
        finally{phone.CancelPointer();UnityEngine.Object.Destroy(probe);InputSystem.RemoveDevice(mouse);foreach(var m in mice)InputSystem.EnableDevice(m);if(old!=null)old.MakeCurrent();InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;}
    }
    static async Task<string> ExtrasGroup(int group)
    {
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();var records=new List<object>();
        var old=Mouse.current;var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        var nativeMice=InputSystem.devices.OfType<Mouse>().Where(x=>x.enabled).ToArray();foreach(var device in nativeMice)InputSystem.DisableDevice(device);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var mouse=InputSystem.AddDevice<Mouse>("Every physical supply");mouse.MakeCurrent();
        string downDebug="";
        async Task Click(Vector3 point,int wait=1200){Vector2 p=s.rig.view.WorldToScreenPoint(point);var cp=s.rig.view.transform.position;var pp=s.shop.inspector.transform.position;InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);if(wait==250)downDebug="pointer="+phone.PointerId+", captured="+s.shop.inspectorMotion.PointerCaptured+", HUD="+phone.hud.BlocksWorldPoint(p)+", cameraDelta="+Vector3.Distance(cp,s.rig.view.transform.position)+", panelDelta="+Vector3.Distance(pp,s.shop.inspector.transform.position)+", queued="+p+", actual="+Mouse.current.position.ReadValue()+", nowRay="+s.shop.inspector.TryRayPoint(s.rig.view.ScreenPointToRay(p),out _);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(wait);}
        Vector3 VisiblePoint(Component target,string id)
        {
            var b=target.GetComponent<Collider>().bounds;
            for(int y=0;y<3;y++)for(int x=0;x<3;x++)for(int z=0;z<3;z++)
            {
                var p=b.center+Vector3.Scale(b.extents,new Vector3((x-1)*.7f,(y-1)*.7f,(z-1)*.7f));var vp=s.rig.view.WorldToViewportPoint(p);if(vp.z<=0||vp.x<.03f||vp.x>.97f||vp.y<.08f||vp.y>.9f)continue;
                foreach(var hit in Physics.RaycastAll(s.rig.view.ScreenPointToRay(s.rig.view.WorldToScreenPoint(p)),20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide).OrderBy(h=>h.distance))
                {
                    var stock=hit.collider.GetComponentInParent<WorkshopDisplayItem>();var part=hit.collider.GetComponentInParent<WorkshopPart>();var can=hit.collider.GetComponentInParent<WorkshopLiquidContainer>();
                    if(stock||part||can){if(hit.collider.transform.IsChildOf(target.transform)||stock&&stock.definition.id==id||part&&part.definition.id==id||can&&can.definition.id==id)return p;break;}
                    if(!hit.collider.isTrigger)break;
                }
            }
            throw new Exception("No visible click target for "+target.name+" at "+s.rig.view.WorldToViewportPoint(b.center));
        }
        async Task Record(string id)
        {
            var panel=s.shop.inspector;var doc=panel.GetComponent<UIDocument>();bool visible=panel.gameObject.activeSelf&&s.shop.inspectorMotion.LayoutClear&&doc.rootVisualElement.resolvedStyle.visibility==Visibility.Visible&&!string.IsNullOrEmpty(panel.DataText);
            bool zoom=false;if(visible){phone.ZoomBy(100);await Task.Delay(700);zoom=panel.gameObject.activeSelf&&s.shop.inspectorMotion.LayoutClear&&doc.rootVisualElement?.resolvedStyle.visibility==Visibility.Visible;}
            bool close=false,closeRay=false;string blockers="";if(visible){ScreenCapture.CaptureScreenshot("Builds/Validation/SupplyInspector/Extra-"+id.Replace(' ','_')+".png");await Task.Delay(100);var world=panel.ActionWorldPoint("close");var ray=s.rig.view.ScreenPointToRay(s.rig.view.WorldToScreenPoint(world));closeRay=panel.TryRayPoint(ray,out _);blockers=string.Join(",",Physics.RaycastAll(ray,Vector3.Distance(ray.origin,world),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide).Where(h=>!h.collider.transform.IsChildOf(panel.transform)).Select(h=>h.collider.name));await Click(world,250);close=!panel.gameObject.activeSelf;}
            var uiClose=doc.rootVisualElement?.Q<Button>("close");var cached=(Button)typeof(WorkshopPartCard).GetField("close",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(panel);
            records.Add(new{id,visible,zoom,close,closeRay,blockers,downDebug,sameButton=ReferenceEquals(uiClose,cached),view=phone.CurrentView.ToString(),layout=s.shop.inspectorMotion.LayoutClear});
            File.WriteAllText("Builds/Validation/SupplyInspector/Extras-"+group+".json",Newtonsoft.Json.JsonConvert.SerializeObject(records,Newtonsoft.Json.Formatting.Indented));
            if(!visible||!zoom||!close)throw new Exception("Physical supply failed: "+id+", visible="+visible+", zoom="+zoom+", close="+close+", view="+phone.CurrentView);
        }
        try
        {
            foreach(var stock in UnityEngine.Object.FindObjectsByType<WorkshopDisplayItem>().Where(x=>!x.name.StartsWith("Display ")&&(group==0?x.name.StartsWith("Bench"):group==1&&x.name.StartsWith("Rack"))).OrderBy(x=>x.name))
            {
                phone.SetView(stock.name.StartsWith("Bench")?PhoneView.Workbench:PhoneView.Supplies,true);phone.ZoomBy(.60f);await Task.Delay(350);await Click(VisiblePoint(stock,stock.definition.id));await Record(stock.name);
            }
            foreach(var can in UnityEngine.Object.FindObjectsByType<WorkshopLiquidContainer>().Where(x=>group==2).OrderBy(x=>x.definition.id))
            {
                phone.SetView(PhoneView.Overview,true);phone.ZoomBy(.60f);await Task.Delay(350);await Click(VisiblePoint(can,can.definition.id));await Record("Liquid "+can.definition.id);
            }
        }
        finally{phone.CancelPointer();InputSystem.RemoveDevice(mouse);foreach(var device in nativeMice)InputSystem.EnableDevice(device);if(old!=null)old.MakeCurrent();InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;}
        string json=Newtonsoft.Json.JsonConvert.SerializeObject(records,Newtonsoft.Json.Formatting.Indented);File.WriteAllText("Builds/Validation/SupplyInspector/Extras-"+group+".json",json);return json;
    }
    static async Task<string> RunKind(PartKind kind)
    {
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();var results=new List<Result>();
        var old=Mouse.current;var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        var nativeMice=InputSystem.devices.OfType<Mouse>().Where(x=>x.enabled).ToArray();foreach(var device in nativeMice)InputSystem.DisableDevice(device);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var mouse=InputSystem.AddDevice<Mouse>("Supply inspector regression");mouse.MakeCurrent();Directory.CreateDirectory("Builds/Validation/SupplyInspector");
        try
        {
            s.shop.ChooseCategory(kind);phone.SetView(PhoneView.Supplies,true);await Task.Delay(180);
            int pages=Mathf.CeilToInt(s.shop.catalog.Count(x=>x.kind==kind)/(float)s.shop.ItemsPerPage);
            for(int page=0;page<pages;page++)
            {
            foreach(var stock in UnityEngine.Object.FindObjectsByType<WorkshopDisplayItem>().Where(p=>p.name.StartsWith("Display ")&&p.definition.kind==kind).OrderBy(p=>p.definition.id).ToArray())
            {
                phone.SetView(PhoneView.Supplies,true);await Task.Delay(80);
                var p=(Vector2)s.rig.view.WorldToScreenPoint(stock.GetComponent<Collider>().bounds.center);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(900);
                var panel=s.shop.inspector;var doc=panel.GetComponent<UIDocument>();var close=panel.ActionWorldPoint("close");
                bool hit=panel.TryRayPoint(s.rig.view.ScreenPointToRay(s.rig.view.WorldToScreenPoint(close)),out _);
                results.Add(new Result{id=stock.definition.id,view=phone.CurrentView.ToString(),active=panel.gameObject.activeSelf&&panel.definition==stock.definition&&!string.IsNullOrEmpty(panel.DataText),clear=s.shop.inspectorMotion.LayoutClear,visibility=doc.rootVisualElement.resolvedStyle.visibility.ToString(),camera=s.rig.view.transform.position,card=panel.transform.position,size=doc.worldSpaceSize,scale=panel.transform.localScale,ray=hit});
                ScreenCapture.CaptureScreenshot("Builds/Validation/SupplyInspector/"+stock.definition.id+".png");await Task.Delay(50);
                if(hit){p=s.rig.view.WorldToScreenPoint(close);InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(60);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(90);if(panel.gameObject.activeSelf)throw new Exception("Close did not dismiss "+stock.definition.id);}
            }
            if(page+1<pages){s.shop.Next();await Task.Delay(180);}
            }
        }
        finally{phone.CancelPointer();InputSystem.RemoveDevice(mouse);foreach(var device in nativeMice)InputSystem.EnableDevice(device);if(old!=null)old.MakeCurrent();InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;}
        var json=Newtonsoft.Json.JsonConvert.SerializeObject(results.Select(r=>new {r.id,r.view,r.active,r.clear,r.visibility,r.ray,camera=r.camera.ToString(),card=r.card.ToString(),r.size.x,r.size.y,scale=r.scale.ToString()}),Newtonsoft.Json.Formatting.Indented);File.WriteAllText("Builds/Validation/SupplyInspector/"+kind+".json",json);return json;
    }
}
