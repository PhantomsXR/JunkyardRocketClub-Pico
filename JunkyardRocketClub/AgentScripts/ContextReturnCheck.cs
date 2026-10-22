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
public static class ContextReturnCheck
{
    public static async Task<string> Run()
    {
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();var original=s.progress;
        var natives=InputSystem.devices.OfType<Mouse>().Where(m=>m.enabled).ToArray();var previous=Mouse.current;var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        Mouse mouse=null;var checks=new List<string>();string error=null;
        void Check(bool b,string text){if(!b)throw new Exception(text);checks.Add(text);}
        async Task Tap(Vector3 world,int delay=700){Vector2 p=s.rig.view.WorldToScreenPoint(world);InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(delay);}
        try
        {
            foreach(var m in natives)InputSystem.DisableDevice(m);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();
            var path=Path.GetFullPath("Builds/Validation/ContinuousAssembly/context-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);s.progress=new ClubProgress(path);s.progress.data.goals=8;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();foreach(var p in s.parts.ToArray())UnityEngine.Object.Destroy(p.gameObject);s.parts.Clear();await Task.Delay(100);s.phase=SessionPhase.Build;s.pressure=0;
            var bottle=WorkshopPart.Spawn(s.shop.catalog.First(d=>d.id.StartsWith("01")),s,Vector3.one);s.TryInstall(bottle,true);
            s.shop.ChooseCategory(PartKind.Fin);phone.SetView(PhoneView.Supplies,true);await Task.Delay(200);var view=s.rig.view.transform.position;
            var stock=UnityEngine.Object.FindObjectsByType<WorkshopDisplayItem>().First(p=>p.name.StartsWith("Display ")&&p.definition.id.StartsWith("04"));
            await Tap(stock.GetComponent<Collider>().bounds.center);Check(phone.NeedsWorkbenchView&&s.shop.inspectorMotion.LayoutClear,"Explicit shelf context opens visible info");Check(Vector3.Distance(view,s.rig.view.transform.position)<.001f,"Shelf selection does not zoom into a part");
            Check(s.shop.inspector.GetComponent<UIDocument>().rootVisualElement.Q<Button>("take").text.Contains("工作台"),"Cross-context action explains workbench transition");
            await Tap(s.shop.inspector.ActionWorldPoint("close"));Check(phone.CurrentView==PhoneView.Supplies&&Vector3.Distance(view,s.rig.view.transform.position)<.001f,"Closing material info returns to same shelf view");
            await Tap(stock.GetComponent<Collider>().bounds.center);await Tap(s.shop.inspector.ActionWorldPoint("take"),1500);
            var workbench=new Vector3(-.12f,1.36f+Mathf.Sin(15*Mathf.Deg2Rad)*2.15f,.16f-Mathf.Cos(15*Mathf.Deg2Rad)*2.15f);
            Check(s.parts.Count(p=>p.attached&&p.definition.kind==PartKind.Fin)==1&&s.inspection.IsOpen,"Confirmed shelf action installs a real fin");Check(Vector3.Distance(workbench,s.rig.view.transform.position)<.01f,"Only explicit workbench action changes context");
            phone.SetView(PhoneView.Overview,true);await Task.Delay(350);var can=UnityEngine.Object.FindObjectsByType<WorkshopLiquidContainer>().First(p=>p.definition.id=="cola");
            await Tap(can.GetComponent<Collider>().bounds.center,1200);Check(s.shop.inspector.liquidDefinition==can.definition&&s.shop.inspectorMotion.LayoutClear,"Liquid still has its explicit readable close-up");
            await Tap(s.shop.inspector.ActionWorldPoint("close"),1500);Check(phone.CurrentView==PhoneView.Workbench&&Vector3.Distance(workbench,s.rig.view.transform.position)<.01f,"Closing liquid close-up restores usable workbench navigation");
        }
        catch(Exception e){error=e.ToString();}
        finally{phone.CancelPointer();if(mouse!=null)InputSystem.RemoveDevice(mouse);foreach(var m in natives)InputSystem.EnableDevice(m);if(previous!=null)previous.MakeCurrent();s.progress=original;InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;}
        var json=Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=error==null,error,checks},Newtonsoft.Json.Formatting.Indented);File.WriteAllText("Builds/Validation/ContinuousAssembly/context-return.json",json);return json;
    }
}
