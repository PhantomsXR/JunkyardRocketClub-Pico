#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifySurfacePolish(WorkshopSession s,XRToolkitWorkshopUI ui,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            var table=s.Tabletop;var club=s.heightWorkshop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            control.CancelSelection();ui.ClosePopover();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(15);
            var library=table.Workspace.UI.PaletteLibrary;var original=library.Active;
            foreach(var palette in library.candidates)foreach(bool contrast in new[]{false,true})
                check(Mathf.Approximately(palette.Resolve(XRUIColorRole.MaterialArea,contrast,true).a,.02f)&&Mathf.Approximately(palette.Resolve(XRUIColorRole.AssemblyArea,contrast,true).a,.02f),"Two-percent opacity in "+palette.name+" contrast="+contrast);
            check(Mathf.Approximately(tray.Tray.GetComponent<Renderer>().sharedMaterial.GetColor("_BaseColor").a,.02f)&&Mathf.Approximately(ui.Surfaces.SelectMany(p=>p.Root.Query<XRToolkitRing>().ToList()).First().Fill().a,.02f),"Live stock plate and assembly disk both use two-percent opacity");
            var head=s.rig.view.transform;var headPose=new Pose(head.position,head.rotation);head.rotation=Quaternion.Euler(18,47,28);
            foreach(string id in new[]{"settings-open","collection-open","friends-open","goal-open","ranking-open"})
            {ui.OpenUtility(id);await Frames(12);check(Mathf.Abs(Mathf.DeltaAngle(ui.Popup.Transform.eulerAngles.z,0))<.01f&&Mathf.Abs(Vector3.Dot(ui.Popup.Transform.right,Vector3.up))<.0001f,"Window excludes head roll: "+id);ui.ClosePopover();}
            ui.Information("说明","侧倾时也保持窗口水平。");await Frames(10);check(Mathf.Abs(Mathf.DeltaAngle(ui.Popup.Transform.eulerAngles.z,0))<.01f,"Information window excludes head roll");ui.ClosePopover();
            ui.SaveDesign();await Frames(12);var field=ui.Popup.Root.Q<TextField>("library-name");var input=field.Q("unity-text-input");
            check(input.resolvedStyle.borderTopLeftRadius>=input.layout.height*.5f&&ui.Buttons["library-save"].resolvedStyle.borderTopLeftRadius>=ui.Buttons["library-save"].layout.height*.5f,"Save name input and actions use capsule corners");
            var variant=UnityEngine.Object.Instantiate(original);
            try
            {
                variant.normal.windowInput=new Color(.12f,.42f,.28f,.75f);variant.normal.windowRule=new Color(.3f,.8f,.5f,.3f);variant.normal.windowControl=new Color(.8f,.5f,.2f);variant.normal.caret=Color.cyan;variant.normal.textSelection=new Color(.4f,.1f,.8f,.4f);
                library.SetActive(variant);ui.Refresh();await Frames(5);
                check(Vector4.Distance(input.resolvedStyle.backgroundColor,variant.normal.windowInput)<.001f&&field.textSelection.cursorColor==variant.normal.caret&&field.textSelection.selectionColor==variant.normal.textSelection,"Input fill, caret and selection follow the active palette");ui.ClosePopover();
                ui.OpenUtility("settings-open");await Frames(10);InvokeAuditButton(ui.Buttons["settings-tab-1"]);ui.MobileWindows.Refresh();await Frames(10);
                var scroll=ui.Popup.Root.Q<ScrollView>("modal-body");var rail=scroll.verticalScroller.slider.Q(className:"unity-base-slider__tracker");var thumb=scroll.verticalScroller.slider.Q("xr-scroll-thumb-ink");
                check(rail.resolvedStyle.width<=2.1f&&thumb.resolvedStyle.width<=4.1f,"Scrollbar rail and thumb paint stay at two and four pixels");
                check(Vector4.Distance(rail.resolvedStyle.backgroundColor,variant.normal.windowRule)<.001f&&Vector4.Distance(thumb.resolvedStyle.backgroundColor,variant.normal.windowControl)<.001f,"Both scrollbar paints follow the active palette");
                check(scroll.verticalScroller.resolvedStyle.backgroundColor.a==0&&scroll.verticalScroller.slider.resolvedStyle.backgroundColor.a==0,"The wide scrollbar touch lane has no painted background");ui.ClosePopover();
            }
            finally{library.SetActive(original);ui.Refresh();UnityEngine.Object.Destroy(variant);head.SetPositionAndRotation(headPose.position,headPose.rotation);}
            // Detach through the real mounted grip, then release away from every socket.
            var handle=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().First(h=>h.Part&&h.Part.attached&&h.Part.definition.kind==PartKind.Fin);
            move(handle.transform.position+Vector3.up*.025f);await Frames(3);handle.interactionManager.SelectEnter((IXRSelectInteractor)near,(IXRSelectInteractable)handle);
            var token=table.Spatial.Held;check(token&&token.Grab.isSelected&&token.ReturnToMaterialArea,"Native mounted grab transfers the detached bundle to a physical token");
            check(token.GetComponentsInChildren<Collider>().Count(c=>c.enabled)==1&&token.Grab.colliders.Count==1&&token.Grab.colliders[0]==token.GetComponent<BoxCollider>()&&token.gameObject.layer==LayerMask.NameToLayer("XR Materials")&&(token.GetComponent<BoxCollider>().excludeLayers.value&1)!=0,"Native pickup has one fitted collider and excludes hidden simulation furniture");
            var poke=s.rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();var target=tray.PickupPoint+Vector3.up*.35f;
            for(int i=0;i<3;i++){move(poke.GetAttachTransform(null).position+target-token.transform.position);await Frames(4);}
            token.Grab.interactionManager.SelectExit((IXRSelectInteractor)near,(IXRSelectInteractable)token.Grab);away();var body=token.GetComponent<Rigidbody>();var at=token.transform.position;float start=Time.time;
            await Until(()=>Time.time-start>=.14f,"Physical release did not advance",3);
            check(!token.Grab.isSelected&&!body.isKinematic&&body.useGravity&&token.transform.position.y<at.y-.015f&&body.linearVelocity.y<-.2f,"A detached bundle physically falls under gravity immediately after native release");
            body.isKinematic=true;body.useGravity=false;await Frames(2);check(!body.isKinematic&&body.useGravity,"Loose token recovers a stale XRI kinematic/gravity state after detach");
            await Until(()=>table.Spatial.Held==null,"Detached token did not return to stock",4);check(tray.Contains(token.transform.position)&&!body.isKinematic&&body.useGravity,"Returned bundle remains a dynamic gravity-enabled stock pickup");
            tray.Clear();control.CancelSelection();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(8);
        }
    }
}
#endif
