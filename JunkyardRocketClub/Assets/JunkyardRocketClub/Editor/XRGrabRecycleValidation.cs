#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyGrabRecycle(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            var table=s.Tabletop;var control=table.Workspace.Controller;var tray=table.Spatial.Materials;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRGrabRecycle"));Directory.CreateDirectory(folder);
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            var selector=near.GetComponent<XRHandGrabSelect>();check(selector&&ReferenceEquals(near.selectInput.bypass,selector),"The native hand keeps pinch input with an installed whole-hand grip reader");
            float grip=0;selector.GripStrengthSource=()=>grip;near.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;
            async Task Align(XRSpatialPartToken token)
            {for(int i=0;i<3;i++){move(poke.GetAttachTransform(null).position+token.GetComponent<Collider>().bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(5);}}
            async Task RecycleHeld(XRSpatialPartToken token)
            {
                for(int i=0;i<3;i++){var box=token.GetComponent<Collider>().bounds;var target=tray.RecyclePoint+Vector3.up*(box.extents.y+.045f);move(poke.GetAttachTransform(null).position+target-box.center);await Frames(5);}
                check(tray.IsOverRecycle(token)&&table.Spatial.PlacementHint.Contains("回收"),"Holding the material above the recycle zone offers a release-to-recycle hint");
                grip=0;near.selectInput.QueueManualState(false,0);await Frames(14);away();await Frames(12);
                check(!token&&!table.Spatial.Held,"A native tracked release recycles the whole held token and clears hand ownership");
            }
            try
            {
                away();ui.ClosePopover();control.CancelSelection();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(12);
                check(XRHandGrabSelect.FingerCurl(Vector3.zero,Vector3.up,Vector3.up*2)<.01f&&XRHandGrabSelect.FingerCurl(Vector3.zero,Vector3.up,Vector3.up*.4f)>.99f,"Joint-based closure distinguishes an extended finger from a curled finger independent of hand orientation");
                var sample=s.shop.catalog.First(d=>d.kind==PartKind.Nozzle);
                foreach(bool wholeHand in new[]{false,true})
                {
                    check(tray.Dispense(sample),"Dispense a sample for "+(wholeHand?"whole-hand grab":"native pinch"));await Frames(8);var token=tray.Tokens.Single();await Align(token);
                    if(wholeHand)grip=1;else near.selectInput.QueueManualState(true,1);await Frames(12);
                    check(table.Spatial.Held==token&&token.Grab.interactorsSelecting.Contains(near),(wholeHand?"Whole-hand closure":"Native pinch")+" acquires the real material through native XRI casting");
                    if(wholeHand)
                    {
                        grip=.55f;await Frames(5);check(token.Grab.interactorsSelecting.Contains(near),"Grip release hysteresis tolerates partial finger relaxation");
                        near.selectInput.QueueManualState(true,1);await Frames(3);grip=0;await Frames(5);check(token.Grab.interactorsSelecting.Contains(near),"Changing from grip to pinch does not drop the material");
                        grip=1;near.selectInput.QueueManualState(false,0);await Frames(5);check(token.Grab.interactorsSelecting.Contains(near),"Changing from pinch back to grip keeps the same native selection");
                    }
                    var tip=ui.PartApproachTip;check(tip!=null&&tip.Visible,"Both acquisition gestures retain the object-linked tooltip");
                    var head=s.rig.view.transform;var pose=new Pose(head.position,head.rotation);head.position+=new Vector3(.12f,.05f,.04f);head.rotation*=Quaternion.Euler(0,25,12);await Frames(5);
                    check(Vector3.Dot(-tip.Transform.forward,(head.position-tip.Transform.position).normalized)>.999f&&Mathf.Abs(Vector3.Dot(tip.Transform.right,Vector3.up))<.001f,"The object tooltip faces a moving user while remaining free of roll");head.SetPositionAndRotation(pose.position,pose.rotation);
                    await RecycleHeld(token);check(tray.Count==0&&s.progress.Owns(sample),"Recycling frees stock capacity without removing permanent material ownership");
                }
                s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));control.ChooseCategory(PartKind.Bottle);ui.EnsureMaterialsVisible();await Frames(35);
                var originalCategory=control.Category;var originalPage=ui.MaterialPage;var originalRow=ui.Surfaces.Where(p=>p.Root.name.StartsWith("part-")).Select(p=>p.Transform).ToArray();
                var mounted=table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().Where(h=>h.Part&&h.Part.definition.kind==PartKind.Fin).OrderByDescending(h=>h.GetComponent<Collider>().bounds.center.x).First();
                var bounds=mounted.GetComponent<Collider>().bounds;move(poke.GetAttachTransform(null).position+new Vector3(bounds.max.x+.005f,bounds.center.y,bounds.center.z)-near.nearInteractionCaster.effectiveCastOrigin.position);await Frames(10);grip=1;await Frames(12);
                var group=table.Spatial.Held;check(group&&group.AssemblyQuantity==3&&group.Grab.interactorsSelecting.Contains(near),"Whole-hand grab detaches the installed fins as one complete three-member group");
                check(control.Category==originalCategory&&ui.MaterialPage==originalPage&&ui.MaterialsExpanded&&originalRow.All(t=>t),"Physical detachment preserves the current catalog category, page, expansion and row instances");
                CaptureUsabilityDetail(s,"group-grab-billboard",ui.PartApproachTip.Transform.position,-ui.PartApproachTip.Transform.forward*.38f,folder,60);
                await RecycleHeld(group);check(tray.Available==10,"Recycling a three-member detached group releases all three stock slots");
                control.CancelSelection();tray.Clear();var parallel=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);
                Vector3 firstPosition=default;float modelScale=table.Assembly.Scale;
                for(int i=0;i<10;i++)
                {
                    check(tray.Dispense(i<8?sample:parallel),"Available logical slot "+(i+1)+" accepts "+(i<8?"a nozzle":"a wide parallel component"));await Frames(4);
                    if(i==0)firstPosition=tray.Tokens[0].transform.position;
                }
                check(tray.Count==10&&!tray.Dispense(parallel),"Only the ten-component count limit rejects the eleventh component");
                check(Mathf.Abs(table.Assembly.Scale-modelScale)<.0001f&&tray.Tokens.All(t=>Mathf.Abs(t.transform.localScale.x-modelScale)<.0001f),"Adaptive stock arrangement never shrinks the assembled rocket or the loose components");
                check(Vector3.Distance(Vector3.ProjectOnPlane(tray.Tokens[0].transform.position-firstPosition,Vector3.up),Vector3.zero)<.01f,"Growing the stock area does not repack an existing material");
                var label=ui.Surfaces.First(p=>p.Root.name=="material-recycle");check(label.Passive&&!label.InputReady&&!label.Document.GetComponent<Collider>().enabled,"The recycle region has a passive tabletop label and cannot steal UI or object input");
                CaptureUsabilityDetail(s,"stock-and-recycle",tray.PickupPoint,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.72f,-.50f),folder,65);
                tray.Clear();control.CancelSelection();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(8);
                // The same real cast must not select through loss of hand tracking.
                check(tray.Dispense(sample),"Create a tracking-loss cancellation sample");await Frames(5);var lost=tray.Tokens.Single();await Align(lost);grip=1;await Frames(8);
                var tracking=s.rig.NativePresentation.TrackingSource;s.rig.NativePresentation.TrackingSource=new TrackingFixture{state=new XRLocalTrackingState{focused=false}};s.rig.NativePresentation.RefreshNow();await Frames(12);
                check(!lost.Grab.interactorsSelecting.Contains(near),"Tracking loss releases the whole-hand native selection");
                grip=0;s.rig.NativePresentation.TrackingSource=tracking;s.rig.NativePresentation.RefreshNow();away();await Frames(30);check(lost&&tray.Count==1,"Tracking loss returns the material instead of recycling or installing it");
            }
            finally{grip=0;selector.GripStrengthSource=null;near.selectInput.QueueManualState(false,0);away();tray.Clear();control.CancelSelection();ui.ClosePopover();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
        }
    }
}
#endif
