#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRTabletopEditor
    {
        static async Task ValidateSoloWorkspace(WorkshopSession s)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var ui=club.UI;var root=ui.Document.rootVisualElement;
            Check(table.Spatial&&!table.ToolsOpen&&!table.Console.Document.gameObject.activeInHierarchy,"Embodied workshop starts without a floating screen");
            table.OpenWorkspace();
            Check(ui.XRWorkspaceEnabled&&table.Workspace&&table.ToolsOpen,"Full production single-player UI opens as the XR workspace");
            Check(table.Workspace.Tablet.GetComponent<XRGrabInteractable>().colliders.Count==1,"Native XRI tablet grab uses only the dedicated handle");
            var tabletGrab=table.Workspace.Tablet.GetComponent<XRGrabInteractable>();Check(tabletGrab.interactionManager.TryGetInteractableForCollider(tabletGrab.colliders[0],out UnityEngine.XR.Interaction.Toolkit.Interactables.IXRInteractable registered)&&ReferenceEquals(registered,tabletGrab),"Native tablet handle collider is registered with its XRI grab interactable");
            Check(table.Workspace.Keyboard,"Official XRI Spatial Keyboard prefab instantiated");
            foreach(var kind in new[]{PartKind.Bottle,PartKind.Nose,PartKind.Fin,PartKind.Connector,PartKind.Nozzle,PartKind.Tape,PartKind.Weight,PartKind.Utility})
            {Check(ui.ActivateCommand("category-"+kind),"Production catalog category accessible: "+kind);await Frames(2);}
            var material=s.shop.catalog.First(p=>p.id=="F01");ui.Select(material);await Frames(12);
            Check(ui.XRTargets().Any()&&table.Spatial.Sockets.Count>0,"Compatible assembly interfaces have native 3D select targets");
            Check(s.parts.Where(p=>p.attached).All(p=>p.grab&&!p.grab.trackPosition&&!p.grab.trackRotation),"Installed components expose native XRI selection");
            ui.CancelSelection();await Frames();
            Check(ui.ActivateCommand("collection-open")&&ui.CollectionOpen,"Full blueprint library opens in XR");
            Check(ui.ActivateCommand("library-new"),"Blueprint save action is reachable");
            var field=root.Q<TextField>("library-name");
            Check(field!=null,"Production blueprint name field exists");
            table.Workspace.OpenKeyboard(field);await Frames(4);
            Check(EventSystem.current&&EventSystem.current.GetComponent<XRUIInputModule>(),"Native UGUI input module supports the official keyboard alongside UI Toolkit");
            var key=table.Workspace.Keyboard.GetComponentsInChildren<XRKeyboardKey>().First(k=>k.GetEffectiveCharacter()=="a");
            var before=field.value;var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            key.OnPointerDown(pointer);key.OnPointerClick(pointer);
            Check(field.value.Length>before.Length,"Actual official keyboard key emits text into the production field");
            string clipboard=GUIUtility.systemCopyBuffer;try{GUIUtility.systemCopyBuffer="XR 单人蓝图 01";Check(ui.ActivateCommand("xr-paste-library-name"),"Headset text field exposes an explicit paste action");}finally{GUIUtility.systemCopyBuffer=clipboard;}

            Check(field.value=="XR 单人蓝图 01"&&table.Workspace.Keyboard.gameObject.activeInHierarchy,"Spatial keyboard updates the actual UI Toolkit field");
            table.Workspace.CloseKeyboard();Check(ui.ActivateCommand("library-save"),"Named blueprint saved through production UI");await Frames();
            Check(club.Library.Designs.Any(d=>d.name=="XR 单人蓝图 01"),"XR blueprint persists with its full Unicode name");
            Check(ui.ActivateCommand("library-more")&&ui.ActivateCommand("library-duplicate"),"Blueprint duplicate action works in XR");await Frames();
            Check(club.Library.Designs.Count==2,"Duplicate preserves the source blueprint");
            ui.ActivateCommand("library-more");Check(ui.ActivateCommand("library-export-open"),"Blueprint sharing page reachable");await Frames();
            var code=root.Q<TextField>("blueprint-code");Check(code!=null&&code.value.Length>100,"Production blueprint export includes real encoded design");
            Check(ui.ActivateCommand("library-import")&&club.Library.Designs.Count==3,"Blueprint import creates an independent design");ui.CloseModal();
            ui.ActivateCommand("library-more");ui.ActivateCommand("library-delete");ui.ActivateCommand("modal-confirm");await Frames();
            Check(club.Library.Designs.Count==2&&ui.ActivateCommand("library-undo-delete")&&club.Library.Designs.Count==3,"Recoverable blueprint deletion and restore work in XR");
            var thumbnailCamera=UnityEngine.Object.FindObjectsByType<Camera>().First(c=>c.name=="Blueprint thumbnail camera");Check(thumbnailCamera.stereoTargetEye==StereoTargetEyeMask.None&&!thumbnailCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().allowXRRendering,"Blueprint thumbnails stay monoscopic in the XR workshop");
            await CaptureTablet(s,"00b-blueprint-library");ui.ActivateCommand("library-close");
            Check(ui.ActivateCommand("settings-open"),"Production settings open in XR");await Frames();
            Check(ui.ActivateCommand("settings-tab-1"),"Interface accessibility settings reachable");await Frames();
            Check(root.Q<DropdownField>("settings-language")!=null,"Existing localization selector preserved");
            await CaptureTablet(s,"00c-accessibility-settings");ui.CloseModal();Check(ui.ActivateCommand("goal-note"),"Experiment goals reachable");await Frames();ui.CloseModal();
            ui.XRGuide();await Frames();Check(root.Q<Label>("modal-title").text.Contains("XR"),"XR-specific interaction guide replaces desktop-only instructions");ui.CloseModal();
            ui.ChooseCategory(PartKind.Fin);ui.CancelSelection();await Frames(12);await CaptureTablet(s,"00-solo-workspace");
            ui.ChooseCategory(PartKind.Fin);ui.CancelSelection();await Frames();
            var hand=TestHand(table.Workspace.CloseLatch.transform.position);try{hand.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)table.Workspace.CloseLatch);await Frames(3);Check(!table.ToolsOpen,"Native close latch returns from the dossier to the embodied workbench");if(hand.hasSelection)hand.EndManualInteraction();}finally{UnityEngine.Object.Destroy(hand.gameObject);}

        }
        static async Task CaptureTablet(WorkshopSession s,string name)
        {
            await Frames(8);var tablet=s.Tabletop.Workspace.Tablet;var go=new GameObject("XR validation tablet camera");var camera=go.AddComponent<Camera>();camera.CopyFrom(s.rig.view);camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;camera.fieldOfView=48;
            camera.transform.SetPositionAndRotation(tablet.position-tablet.forward*1.2f,tablet.rotation);var texture=new RenderTexture(1200,1200,24);camera.targetTexture=texture;camera.Render();var old=RenderTexture.active;RenderTexture.active=texture;var png=new Texture2D(1200,1200,TextureFormat.RGB24,false);png.ReadPixels(new Rect(0,0,1200,1200),0,0);png.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),png.EncodeToPNG());RenderTexture.active=old;UnityEngine.Object.Destroy(png);texture.Release();UnityEngine.Object.Destroy(texture);UnityEngine.Object.Destroy(go);
        }
    }
}
#endif
