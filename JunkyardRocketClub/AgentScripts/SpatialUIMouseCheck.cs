using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class SpatialUIMouseCheck
{
    [Serializable] public sealed class Report {public bool passed;public string error;public int frames;public List<string> checks=new List<string>();}
    public static async Task<string> Run()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Start Editor Play Mode first.");
        var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var phone=s.GetComponent<WorkshopMobileController>();
        var original=s.progress;var previousMouse=Mouse.current;var background=InputSystem.settings.backgroundBehavior;var editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
        Mouse mouse=null;GameObject blocker=null;var report=new Report();int frame=Time.frameCount;
        var nativeMice=InputSystem.devices.OfType<Mouse>().Where(x=>x.enabled).ToArray();
        void Check(bool pass,string text){if(!pass)throw new Exception(text);report.checks.Add(text);}
        Vector2 At(Vector3 p)=>s.rig.view.WorldToScreenPoint(p);
        void Pointer(Vector2 point,bool down=false,Vector2 scroll=default)=>InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)(down?1:0),scroll=scroll});
        async Task Click(Vector3 world){var at=At(world);Pointer(at,true);await Task.Delay(70);Pointer(at);await Task.Delay(180);}
        try
        {
            Check(phone&&s.rig.touch,"Editor mouse drives the same touch-preview game");
            foreach(var device in nativeMice)InputSystem.DisableDevice(device);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Directory.CreateDirectory("Builds/Validation/SpatialUI");string path=Path.GetFullPath("Builds/Validation/SpatialUI/mouse-save.json");
            foreach(var suffix in new[]{"",".bak",".tmp"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            s.progress=new ClubProgress(path);s.progress.data.goals=8;s.progress.data.coins=10000;foreach(var d in s.shop.catalog)s.progress.data.owned.Add(d.id);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;
            WorkshopPart Add(string id){var d=s.shop.catalog.First(x=>x.id.StartsWith(id));var p=WorkshopPart.Spawn(d,s,new Vector3(-.5f,1.3f,0));Check(s.TryInstall(p,true),"Install "+id);return p;}
            var bottle=Add("01");var fin=Add("04");Add("04");Add("04");phone.SetView(PhoneView.Workbench,true);
            mouse=InputSystem.AddDevice<Mouse>("Spatial UI editor mouse");mouse.MakeCurrent();await Task.Delay(250);
            await Click(bottle.GetComponent<Collider>().bounds.center);await Task.Delay(500);Check(s.inspection.IsOpen&&!s.inspection.Selected,"Mouse opens overview without popup");
            await Click(WorkshopArt.VisualBounds(fin.Visual.gameObject).center);await Task.Delay(700);ScreenCapture.CaptureScreenshot("Builds/Validation/SpatialUI/mouse-fin.png");Check(s.inspection.Selected==fin&&s.inspection.Panel.LayoutClear,"Mouse selects the visible fin (selected="+(s.inspection.Selected?s.inspection.Selected.name:"none")+", layout="+s.inspection.Panel.LayoutClear+")");
            await Click(s.inspection.Panel.ActionPoint("更换"));Check(s.inspection.Mode==AssemblyInspectionMode.Replace,"Mouse button opens replacement catalogue");
            float zoom=phone.Zoom;Pointer(At(s.inspection.Panel.LibraryPoint),false,Vector2.down*120);await Task.Delay(150);
            Check(s.inspection.Panel.LibraryScrollOffset>5&&Mathf.Abs(zoom-phone.Zoom)<.0001f,"Mouse wheel scrolls catalogue without zooming camera");
            await Click(s.inspection.Panel.ActionPoint("取消"));Check(s.inspection.Mode==AssemblyInspectionMode.Part,"Mouse cancels replacement");
            var world=s.inspection.Panel.ActionPoint("更换");var point=At(world);Pointer(point,true);await Task.Delay(100);
            blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.name="Mouse playtest blocker";blocker.transform.SetPositionAndRotation(world-(world-s.rig.view.transform.position).normalized*.09f,s.inspection.Panel.transform.rotation);blocker.transform.localScale=new Vector3(.09f,.09f,.03f);
            await Task.Delay(750);Pointer(point);await Task.Delay(120);Check(s.inspection.Mode==AssemblyInspectionMode.Part,"Mouse release on blocked button cannot activate it");UnityEngine.Object.Destroy(blocker);await Task.Delay(180);
            await Click(s.inspection.Panel.ActionPoint("调整"));await Click(s.inspection.Panel.ActionPoint("旋转"));
            var old=fin.assemblyRotation;point=At(s.inspection.Gizmo.Pivot);Pointer(point,true);await Task.Delay(70);Check(s.inspection.Gizmo.Dragging,"Mouse acquires free rotation tool");
            Pointer(point+new Vector2(40,25),true);await Task.Delay(100);Pointer(point+new Vector2(40,25));await Task.Delay(180);
            Check(Quaternion.Angle(old,fin.assemblyRotation)>15&&!s.EditingAssemblyPose,"Mouse release commits arbitrary rotation");
            await Click(s.inspection.Panel.ActionPoint("撤销"));Check(Quaternion.Angle(old,fin.assemblyRotation)<.01f&&s.inspection.IsOpen,"Mouse Undo restores pose and retains inspection");
            Check(Time.frameCount-frame>20,"Editor player loop advanced during real Mouse device events");report.passed=true;
        }
        catch(Exception e){report.error=e.ToString();}
        finally
        {
            phone.CancelPointer();s.inspection.Close(true);if(blocker)UnityEngine.Object.Destroy(blocker);if(mouse!=null)InputSystem.RemoveDevice(mouse);if(previousMouse!=null)previousMouse.MakeCurrent();
            foreach(var device in nativeMice)InputSystem.EnableDevice(device);
            s.progress=original;InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;report.frames=Time.frameCount-frame;
        }
        string json=JsonUtility.ToJson(report,true);File.WriteAllText("Builds/Validation/SpatialUI/editor-mouse.json",json);return json;
    }
}
