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
        static async Task VerifyCatalogTagMovement(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var tip=ui.Popup;var source=tip.Source;var plane=ui.Surfaces.First(p=>p.Root.Contains(source));var offset=plane.Offset;
            var sourceBefore=ui.WorldPoint(source);var tagBefore=tip.Transform.position;
            try
            {
                plane.Offset+=new Vector3(.035f,0,.02f);ui.Refresh();await Frames(8);
                var delta=ui.WorldPoint(source)-sourceBefore;
                check(delta.magnitude>.02f&&Vector3.Distance(tip.Transform.position-tagBefore,delta)<.001f,"Moving a catalog item moves its tooltip by the same displacement without head-relative drift");
                var line=tip.Document.GetComponent<XRToolkitTagTether>().Line;
                var hook=tip.Transform.TransformPoint(new Vector3((18-tip.Size.x*.5f)/500,(18-tip.Size.y*.5f)/500,0));
                check(line.enabled&&Vector3.Distance(line.GetPosition(0),ui.WorldPoint(source)+Vector3.up*.002f)<.001f&&Vector3.Distance(line.GetPosition(line.positionCount-1),hook)<.001f,"The catalog tether remains attached to the moving source and the tooltip endpoint");
            }
            finally{plane.Offset=offset;ui.Refresh();await Frames(8);}
        }
        static async Task VerifyPartApproach(WorkshopSession s,XRToolkitWorkshopUI ui,XRPokeInteractor poke,NearFarInteractor near,Action<Vector3> move,Action away,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRPartApproach"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var club=s.heightWorkshop;var tray=table.Spatial.Materials;var control=table.Workspace.Controller;
            foreach(var d in s.shop.catalog)if(!s.progress.data.owned.Contains(d.id))s.progress.data.owned.Add(d.id);
            void Restore(){away();control.CancelSelection();ui.ClosePopover();tray.Clear();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));}
            Restore();await Frames(12);float scale=table.Layout.assemblyDisplayScale;
            foreach(var bottle in s.shop.catalog.Where(d=>d.kind==PartKind.Bottle))
            {
                check(club.Install(bottle,1),"Install bottle for constant-scale check: "+bottle.id);await Frames(4);
                check(Mathf.Abs(table.Assembly.Scale-scale)<.00001f,"Assembly stays at its authored scale with bottle "+bottle.id);
            }
            var large=s.shop.catalog.Where(d=>d.kind==PartKind.Fin).OrderByDescending(d=>d.finArea).First();
            for(int quantity=1;quantity<=4;quantity++)
            {
                check(club.Install(large,quantity),"Install large fin count "+quantity);await Frames(6);
                check(Mathf.Abs(table.Assembly.Scale-scale)<.00001f&&table.Assembly.DisplayRoot.GetComponentsInChildren<XRMountedPartHandle>().All(h=>Mathf.Abs(h.transform.localScale.x-scale)<.00001f),"All mounted parts retain the same scale after adding large fins ×"+quantity);
            }
            Restore();await Frames(8);club.RemoveCore(PartKind.Nose);var parallel=s.shop.catalog.First(d=>d.ability==ModuleAbility.Parallel);
            check(club.Build.Add(parallel,"root"),"A wide parallel module can be assembled");var bridge=club.Build.Nodes.First(n=>club.Build.Definition(n)==parallel);
            check(club.Build.Add(s.bottle.definition,bridge.instanceId+"/left")&&club.Build.Add(s.bottle.definition,bridge.instanceId+"/right"),"The wide assembly contains both side bottles");await Frames(8);
            check(Mathf.Abs(table.Assembly.Scale-scale)<.00001f,"Additional side bottles do not shrink the main rocket");
            CaptureUsabilityDetail(s,"wide-build-fixed-scale",table.Layout.assemblyAnchor.position,table.Layout.playSpaceAnchor.rotation*new Vector3(.28f,.24f,-.42f),folder,55);
            Restore();await Frames(12);
            var fin=table.Assembly.DisplayRoot.GetComponentsInChildren<XRPartHoverTarget>().Where(t=>t.Part&&t.Part.definition.kind==PartKind.Fin).OrderByDescending(t=>t.Shape.bounds.center.x).First();
            var point=fin.Shape.bounds.center;point.x=fin.Shape.bounds.max.x+.02f;move(point);await Frames(20);
            check(ui.ApproachedPart==fin&&fin.Highlighted&&ui.PartApproachTip.Visible,"Tracked fingertip proximity highlights the mounted fin and reveals its tooltip");
            check(!ui.AssemblyGoalTip.Visible&&!ui.AssemblyGoalTether.enabled,"Inspecting a part hides the goal label and its tether so contextual tags do not overlap");
            check(ui.PartApproachAction.Contains("整组")&&!ui.PopoverOpen&&s.parts.Count(p=>p&&p.attached&&p.definition.kind==PartKind.Fin)==3,"Mounted-fin approach describes the whole group without selecting or detaching it");
            var tip=ui.PartApproachTip;check(tip.Passive&&!tip.InputReady&&!tip.Document.GetComponent<Collider>().enabled&&tip.Root.Query<Button>().ToList().Count==0&&!tip.Root.Query<Label>().ToList().Any(l=>l.pickingMode!=PickingMode.Ignore),"The approach tooltip is completely passive and cannot steal hand input");
            check(Vector3.Dot(-tip.Transform.forward,(s.rig.view.transform.position-tip.Transform.position).normalized)>.999f,"Part tooltips face the user without roll");
            var visuals=fin.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial&&r.sharedMaterial.HasProperty("_BaseColor")).ToArray();var block=new MaterialPropertyBlock();bool painted=false;string paintReport="";
            foreach(var renderer in visuals){renderer.GetPropertyBlock(block,0);float delta=Vector4.Distance(block.GetColor("_BaseColor"),renderer.sharedMaterial.GetColor("_BaseColor"));painted|=block.HasProperty("_BaseColor")&&delta>.01f;paintReport+=renderer.name+" shader="+renderer.sharedMaterial.shader.name+" override="+block.HasProperty("_BaseColor")+" source="+renderer.sharedMaterial.GetColor("_BaseColor")+" actual="+block.GetColor("_BaseColor")+" liquidParent="+(bool)renderer.GetComponentInParent<WorkshopBottleLiquid>()+"\n";}
            File.WriteAllText(Path.Combine(folder,"mounted-feedback.txt"),paintReport);
            check(painted,"Mounted feedback visibly brightens the real mesh without replacing its material");
            CaptureUsabilityDetail(s,"mounted-fin-approach",(tip.Transform.position+fin.Shape.bounds.center)*.5f,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.44f,-.25f),folder,60);
            CaptureUsabilityDetail(s,"mounted-fin-tooltip-detail",tip.Transform.position,-tip.Transform.forward*.23f,folder,45);
            away();await Frames(5);check(!fin.Highlighted&&ui.ApproachedPart==null&&!tip.Visible,"Highlight and tooltip clear when the hand leaves");check(ui.AssemblyGoalTip.Visible&&ui.AssemblyGoalTether.enabled,"Leaving a part restores the current goal and disk tether");
            var sample=s.shop.catalog.First(d=>d.kind==PartKind.Nozzle);
            for(int i=0;i<XRDesktopMaterials.Capacity;i++)check(tray.Dispense(sample),"Fill reserved material slot "+i);
            move(point);await Frames(20);check(ui.ApproachedPart==fin&&ui.PartApproachAction.Contains("空间不足")&&!ui.PopoverOpen,"A full stock area shows a blocked detachment hint in place");
            away();tray.Clear();check(tray.Dispense(sample),"Create a loose material for proximity feedback");await Frames(5);var token=tray.Tokens.Single();var loose=token.GetComponent<XRPartHoverTarget>();
            var at=loose.Shape.bounds.center;at.y=loose.Shape.bounds.max.y+.02f;move(at);await Frames(20);
            check(ui.ApproachedPart==loose&&loose.Highlighted&&ui.PartApproachAction.Contains("抓取")&&!token.Grab.isSelected,"A loose material shows a grab-and-snap tooltip before selection");
            var tracking=s.rig.NativePresentation.TrackingSource;s.rig.NativePresentation.TrackingSource=new TrackingFixture{state=new XRLocalTrackingState{focused=false}};s.rig.NativePresentation.RefreshNow();await Frames(5);
            check(!loose.Highlighted&&ui.ApproachedPart==null&&!tip.Visible,"Tracking or focus loss immediately clears approach feedback");s.rig.NativePresentation.TrackingSource=tracking;s.rig.NativePresentation.RefreshNow();await Frames(4);
            move(at);await Frames(15);near.StartManualInteraction((IXRSelectInteractable)token.Grab);await Frames(6);
            check(table.Spatial.Held==token&&!loose.Highlighted&&tip.Visible&&ui.PartApproachTether.enabled&&!ui.PopoverOpen,"Grabbing retains a passive object-linked label while restoring the material colour");
            var beforeObject=loose.Shape.bounds.center;var beforeTip=tip.Transform.position;move(poke.GetAttachTransform(null).position+Vector3.right*.06f+Vector3.up*.035f);await Frames(8);
            check(Vector3.Distance(tip.Transform.position-beforeTip,loose.Shape.bounds.center-beforeObject)<.005f,"The held object's tooltip follows its full three-dimensional movement");
            var tether=ui.PartApproachTether;check(Vector3.Distance(loose.Shape.ClosestPoint(tether.GetPosition(0)),tether.GetPosition(0))<.001f&&tip.Root.Q("part-approach-tag")!=null,"The item-style tag is tethered directly to the object's surface");
            CaptureUsabilityDetail(s,"held-item-tag",(tip.Transform.position+loose.Shape.bounds.center)*.5f,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.4f,-.28f),folder,60);
            CaptureUsabilityDetail(s,"held-material-tooltip-detail",tip.Transform.position,-tip.Transform.forward*.23f,folder,45);
            near.EndManualInteraction();away();await Frames(45);
            var dock=ui.Surfaces.First(p=>p.Root.Contains(ui.Buttons["dock-menu"]));move(ui.ButtonWorldPoint("dock-menu")-dock.Transform.forward*.03f);await Frames(8);
            check(ui.ApproachedPart==null&&!tip.Visible,"Approaching actual UI keeps part feedback out of the way");Restore();await Frames(6);
        }
    }
}
#endif
