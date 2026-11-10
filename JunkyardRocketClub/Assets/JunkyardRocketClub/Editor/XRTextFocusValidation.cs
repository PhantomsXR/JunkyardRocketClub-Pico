#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string TextFocusArmed="JRC.XR.TextFocusValidation";
        [Serializable]sealed class TextFocusReport
        {public bool passed,buildRun,headsetValidated;public string failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        [InitializeOnLoadMethod]static void RegisterTextFocusValidation()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(TextFocusArmed,false)){SessionState.SetBool(TextFocusArmed,false);EditorApplication.delayCall+=RunTextFocusValidation;}};}
        static void ValidateTextFocus(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before isolated text-focus validation.");
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();if(!boot||!boot.xrTabletop)throw new InvalidOperationException("Open the authored XR scene first.");
            SessionState.SetString(TextFocusArmed+".id",id);SessionState.SetBool(TextFocusArmed,true);
            SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);
            busy=true;EditorApplication.isPlaying=true;
        }
        static async void RunTextFocusValidation()
        {
            var report=new TextFocusReport();TextField outside=null;
            void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.checks.Add(message);}
            bool Focused(TextField field)=>field.panel?.focusController.focusedElement is VisualElement element&&(element==field||field.Contains(element));
            void Click(TextField field){using(var evt=ClickEvent.GetPooled()){evt.target=field;field.SendEvent(evt);}}
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(message);};Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Workspace?.Keyboard!=null,"XR keyboard workspace did not boot");await Frames(20);
                var session=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var ui=session.heightWorkshop.UI;var workspace=session.Tabletop.Workspace;var root=ui.Document.rootVisualElement;
                Check(!workspace.Keyboard.isOpen,"Normal XR startup leaves the spatial keyboard closed");
                TextField Form(string name)
                {var body=ui.OpenModal("输入焦点验证");var field=new TextField("名称"){name=name,value="火箭",maxLength=24};body.Add(field);ui.ModalAction("返回",ui.CloseModal,"modal-close");ui.Refresh();return field;}
                var field=Form("focus-name");await Frames(15);
                Check(!Focused(field)&&!workspace.Keyboard.isOpen,"Opening an XR popover does not auto-focus its first text field or open the keyboard");
                field.Focus();await Frames(4);Check(!workspace.Keyboard.isOpen,"Programmatic focus alone cannot summon the spatial keyboard");field.Blur();
                using(var hover=PointerEnterEvent.GetPooled()){hover.target=field;field.SendEvent(hover);}await Frames(3);
                Check(!Focused(field)&&!workspace.Keyboard.isOpen,"Hovering over a text field does not start editing");
                Click(field);await Frames(5);Check(Focused(field)&&workspace.Keyboard.isOpen,"Explicit UI Toolkit pointer activation focuses the field and opens the native XRI keyboard");
                var key=workspace.Keyboard.GetComponentsInChildren<XRKeyboardKey>().First(k=>k.GetEffectiveCharacter()=="a");var before=field.value;
                var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};key.OnPointerDown(pointer);key.OnPointerClick(pointer);await Frames(3);
                Check(field.value.Length>before.Length,"Native spatial keyboard keys still write into the explicitly selected field");
                workspace.Keyboard.Close();await Frames(3);Check(!Focused(field)&&!workspace.Keyboard.isOpen,"Closing the keyboard releases the field's text focus");
                Click(field);await Frames(3);ui.CloseModal();await Frames(4);
                Check(!workspace.Keyboard.isOpen&&root.focusController?.focusedElement is not TextField,"Closing the popover closes the keyboard and leaves no stale text focus");
                field=Form("focus-reopened");await Frames(12);ui.Refresh();await Frames(5);
                Check(!Focused(field)&&!workspace.Keyboard.isOpen,"Reopening or refreshing a form does not resume the previous text edit");
                field.isReadOnly=true;Click(field);await Frames(2);Check(!workspace.Keyboard.isOpen,"Read-only text does not open an editing keyboard");field.isReadOnly=false;
                field.SetEnabled(false);Click(field);await Frames(2);Check(!workspace.Keyboard.isOpen,"Disabled fields cannot request the keyboard");field.SetEnabled(true);ui.CloseModal();
                outside=new TextField("外部字段"){name="focus-restore-source"};root.Add(outside);ui.Refresh();await Frames(4);workspace.OpenKeyboard(outside);await Frames(3);
                Check(Focused(outside)&&workspace.Keyboard.isOpen,"An explicitly selected source field can be edited before a nested popover opens");
                Form("focus-nested");await Frames(10);Check(!workspace.Keyboard.isOpen&&!Focused(outside),"Opening another popover releases the previous edit immediately");
                ui.CloseModal();await Frames(5);Check(!Focused(outside)&&!workspace.Keyboard.isOpen,"Closing a nested popover does not restore focus to an old text input");
                Check(report.errors.Count==0,"No runtime errors during explicit editing, keyboard close and popover focus transitions");report.passed=true;
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                outside?.RemoveFromHierarchy();Application.logMessageReceived-=log;
                var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityTextFocus"));Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"acceptance.json"),JsonUtility.ToJson(report,true));
                Write(new Job{id=SessionState.GetString(TextFocusArmed+".id","text-focus"),command="validate-text-focus"},report.passed,report.failure??string.Join("\n",report.checks));busy=false;EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
