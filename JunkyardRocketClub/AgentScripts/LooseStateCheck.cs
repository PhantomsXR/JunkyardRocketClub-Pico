using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using JunkyardRocketClub;
public static class LooseStateCheck
{
    public static async Task<string> Run()
    {
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var i=s.inspection;var phone=s.GetComponent<WorkshopMobileController>();var old=s.progress;
        var natives=InputSystem.devices.OfType<Mouse>().Where(m=>m.enabled).ToArray();var previous=Mouse.current;var bg=InputSystem.settings.backgroundBehavior;var ed=InputSystem.settings.editorInputBehaviorInPlayMode;
        var checks=new List<string>();string error=null;Mouse mouse=null;
        void Check(bool b,string msg){if(!b)throw new Exception(msg);checks.Add(msg);}
        async Task Tap(string text){var p=(Vector2)s.rig.view.WorldToScreenPoint(i.Panel.ActionPoint(text));InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);InputSystem.QueueStateEvent(mouse,new MouseState{position=p});await Task.Delay(250);}
        try
        {
            foreach(var m in natives)InputSystem.DisableDevice(m);InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse=InputSystem.AddDevice<Mouse>();mouse.MakeCurrent();var path=Path.GetFullPath("Builds/Validation/ContinuousAssembly/loose-save.json");foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);s.progress=new ClubProgress(path);s.progress.data.goals=8;
            foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);s.ClearAssembly();foreach(var existing in s.parts.ToArray())UnityEngine.Object.Destroy(existing.gameObject);s.parts.Clear();await Task.Delay(100);s.phase=SessionPhase.Build;s.pressure=0;
            WorkshopPart Part(string id)=>WorkshopPart.Spawn(s.shop.catalog.First(d=>d.id.StartsWith(id)),s,new Vector3(-1,1.2f,0));
            var b=Part("01");s.TryInstall(b,true);var a=Part("04");var c=Part("04");if(phone)phone.SetView(PhoneView.Workbench,true);i.Open();i.Select(a);await Task.Delay(500);
            var staged=a.transform.position;await Tap("自由摆放");Check(i.Mode==AssemblyInspectionMode.Loose,"Loose transform mode opens");await Tap("取消");Check(i.Mode==AssemblyInspectionMode.Part&&Vector3.Distance(staged,a.transform.position)<.001f,"Cancel retains original staged pose");
            i.Select(c);await Task.Delay(350);Check(a.pointerParked&&Vector3.Distance(a.transform.position,c.transform.position)>.2f,"Switching after cancel separates previous staged part");
            await Tap("自由摆放");var p=(Vector2)s.rig.view.WorldToScreenPoint(i.Gizmo.Pivot);InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=1});await Task.Delay(70);Check(i.Gizmo.Dragging,"Loose move tool captures real pointer");
            InputSystem.QueueStateEvent(mouse,new MouseState{position=p+new Vector2(100,-90),buttons=1});await Task.Delay(100);InputSystem.QueueStateEvent(mouse,new MouseState{position=p+new Vector2(100,-90)});await Task.Delay(200);await Tap("返回");await Task.Delay(750);
            Check(!c.attached&&!c.pointerParked&&!c.body.isKinematic&&c.body.useGravity,"Free placement keeps real gravity and dynamic body");var at=c.transform.position;
            i.Select(a);await Task.Delay(350);Check(Vector3.Distance(at,c.transform.position)<.08f,"Selecting another supply does not reclaim manually placed part");i.InstallSelected();await Task.Delay(150);s.UndoDesign();await Task.Delay(300);
            Check(!c.pointerParked&&!c.body.isKinematic&&c.body.useGravity,"Undo retains free-placement ownership and physics");
        }
        catch(Exception e){error=e.ToString();}
        finally{if(phone)phone.CancelPointer();i.CancelPointer();if(mouse!=null)InputSystem.RemoveDevice(mouse);foreach(var m in natives)InputSystem.EnableDevice(m);if(previous!=null)previous.MakeCurrent();s.progress=old;InputSystem.settings.backgroundBehavior=bg;InputSystem.settings.editorInputBehaviorInPlayMode=ed;}
        var json=Newtonsoft.Json.JsonConvert.SerializeObject(new{passed=error==null,error,checks},Newtonsoft.Json.Formatting.Indented);File.WriteAllText("Builds/Validation/ContinuousAssembly/loose-state.json",json);return json;
    }
}
