#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string InteractionFixesValidation="JRC.XR.InteractionFixesValidation";
        static readonly string InteractionFixesOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRInteractionFixes"));
        [MenuItem("Junkyard Rocket Club/XR Hologram/Validate UI priority and proportions (no build)")]
        public static void ValidateInteractionFixes()=>ValidateInteractionFixes("menu");
        static void ValidateInteractionFixes(string id)
        {
            foreach(var flag in FreePlayValidationFlags)SessionState.SetBool(flag,false);
            SessionState.SetBool(FreePlayKey,false);SessionState.SetBool(InteractionFixesValidation,true);ValidateDedicatedUI(id);
        }
        static async Task VerifyInteractionFixes(WorkshopSession s,Action<bool,string> check,Action<Vector3> move,Action away,
            Func<string,bool,Task> tap,Func<string,float,float,Task> drag,Func<string,Task> grabInstall)
        {
            Directory.CreateDirectory(InteractionFixesOutput);var table=s.Tabletop;var ui=table.Workspace.UI;var club=s.heightWorkshop;
            var finger=s.rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();
            var near=s.rig.NativeLeftHand.GetComponentsInChildren<NearFarInteractor>(true).First();
            var arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            check(near.GetComponent<XRUIObjectPriority>()&&s.rig.NativeRightHand.GetComponentInChildren<XRUIObjectPriority>(true),"Both native hands have independent UI/object arbitration without disabling their interactors");
            await VerifyAdaptiveBefore(s,check,move,away);
            check(Mathf.Abs(arena.fieldWidthMetres-1.8f)<.001f&&table.Assembly.Scale<=table.Layout.assemblyDisplayScale,"The shared arena uses the configured size and assembly respects its display upper limit");
            var camera=s.rig.view;var cameraPose=new Pose(camera.transform.position,camera.transform.rotation);var anchor=table.Layout.assemblyAnchor.position;
            var materialsRoot=ui.Buttons["part-B01"].GetComponentInParent<XRRadialReveal>(true).transform.parent;
            var menuRoot=ui.Buttons["settings-open"].GetComponentInParent<XRRadialReveal>(true).transform.parent;
            bool Visible(Transform root)=>root.GetComponentsInChildren<CanvasGroup>().Any(g=>g.alpha>.01f);
            async Task Settle(){away();await Frames(65);}
            await Settle();await tap("dock-materials",false);await Settle();await tap("part-B01",false);
            check(ui.MaterialPopover,"A real native material click opens the source tag before the menu switch");
            bool overlapped=false;var switching=tap("dock-menu",false);
            while(!switching.IsCompleted){overlapped|=Visible(materialsRoot)&&Visible(menuRoot);await Frames(1);}await switching;await Settle();
            check(!overlapped&&ui.MenuExpanded&&!ui.MaterialsExpanded&&!ui.PopoverOpen,"Menu replaces the material row after its exit, with no overlapping visible rows or stale material tag");
            check(Mathf.Abs(Vector3.ProjectOnPlane(ui.ButtonWorldPoint("settings-open")-anchor,table.Layout.playSpaceAnchor.up).magnitude-.295f)<.002f,"The menu occupies the same 29.5 cm row radius instead of moving to an outer ring");
            CaptureDedicatedUI(s,"01-menu-replaces-materials",InteractionFixesOutput);
            await tap("dock-materials",false);await Settle();check(ui.MaterialsExpanded&&!ui.MenuExpanded&&!menuRoot.gameObject.activeInHierarchy,"Switching back restores only the material row");
            await VerifyMaterialRowWorkflow(s,check,tap);
            await tap("dock-materials",false);await Settle();

            var obstacle=new GameObject("Regression · overlapping grabbable");obstacle.AddComponent<Rigidbody>().isKinematic=true;
            var collider=obstacle.AddComponent<BoxCollider>();collider.size=Vector3.one*.035f;
            var grab=obstacle.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.throwOnDetach=false;
            var button=ui.Buttons["dock-materials"];var point=button.transform.position;var normal=-button.GetComponentInParent<Canvas>().transform.forward;
            bool stolen=false;int clicks=0;UnityEngine.Events.UnityAction counted=()=>clicks++;button.onClick.AddListener(counted);
            void MoveConflict(float distance)
            {move(point+normal*distance);obstacle.transform.position=near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();stolen|=grab.isSelected;}
            try
            {
                near.selectInput.QueueManualState(false,0);MoveConflict(.075f);await Frames(24);
                for(int i=0;i<=10;i++){MoveConflict(Mathf.Lerp(.075f,.03f,i/10f));await Frames(2);}
                check(ui.BlocksObjectInteraction(finger),"The real UI shape reserves this hand before contact despite an overlapping grabbable");
                near.selectInput.QueueManualState(true,1);await Frames(8);
                for(int i=0;i<=18;i++){MoveConflict(Mathf.Lerp(.03f,-.011f,i/18f));await Frames(2);}
                for(int i=1;i<=18;i++){MoveConflict(Mathf.Lerp(-.011f,.03f,i/18f));await Frames(2);}
                check(!stolen&&!grab.isSelected&&clicks==1&&ui.MaterialsExpanded,"A simultaneous pinch cannot steal a native UI click; the menu action commits exactly once");
                near.selectInput.QueueManualState(false,0);away();await Frames(10);
                obstacle.transform.position=table.Layout.materialAnchor.position+Vector3.up*.10f;Physics.SyncTransforms();
                s.rig.NativeLeftHand.position+=collider.bounds.center-near.nearInteractionCaster.effectiveCastOrigin.position;Physics.SyncTransforms();await Frames(16);
                check(!ui.BlocksObjectInteraction(finger),"Moving the finger away from UI restores object input");
                near.selectInput.QueueManualState(true,1);await Until(()=>grab.isSelected,"Native grabbing did not recover outside UI",6);
                move(point+normal*.01f);await Frames(8);check(grab.isSelected,"An already-held object remains held when passing over UI; arbitration never force-drops it");
            }
            finally
            {
                button.onClick.RemoveListener(counted);near.selectInput.QueueManualState(false,0);away();await Frames(8);UnityEngine.Object.Destroy(obstacle);await Frames(5);
            }
            ui.Controller.CancelSelection();await grabInstall("B01");await grabInstall("P01");await grabInstall("F01");await Settle();
            check(club.AssemblyReady&&s.bottle.transform.localScale==Vector3.one,"Scaled material pickups still install through native sockets while the simulation bottle retains unit scale");
            await VerifyTallAssemblyAndFlightPresentation(s,check);
            VerifyAdaptiveAssembly(s,check);
            var copy=table.Assembly.DisplayRoot.Cast<Transform>().First(t=>t.name=="Assembly display · B01");
            var model=WorkshopArt.VisibleModelBounds(copy.gameObject);var production=WorkshopArt.VisibleModelBounds(s.bottle.Visual.gameObject);
            check(Mathf.Abs(model.size.y/production.size.y-table.Assembly.Scale)<.025f,"The displayed bottle uses the fitted uniform scale without changing catalogue dimensions");
            var source=s.bottle.transform.position;var mapped=table.Assembly.Map(source+Vector3.up*.1f)-table.Assembly.Map(source);
            check(Vector3.Distance(mapped,table.Assembly.Rotation*Vector3.up*.1f*table.Assembly.Scale)<.0001f,"Assembly socket mapping applies the same fitted scale as the displayed model");
            check(camera.transform.position==cameraPose.position&&Quaternion.Angle(camera.transform.rotation,cameraPose.rotation)<.001f&&table.Layout.assemblyAnchor.position==anchor,"Proportion changes preserve the tracked camera and near assembly anchor");
            CaptureDedicatedUI(s,"02-smaller-rocket-larger-scene",InteractionFixesOutput);
            await tap("primary",false);await Until(()=>club.CanAddPower,"Preparation did not open",8);await Settle();
            await VerifyPreparationWorkflow(s,check,tap);
            await drag("water-slider",ui.Sliders["water-slider"].value,.42f);await drag("pressure-slider",ui.Sliders["pressure-slider"].value,.60f);
            check(club.PowerReady,"Native water and pressure drags still update the production preparation model");
            await VerifyTeleportTransfer(s,check,tap);await Until(()=>s.phase==SessionPhase.Countdown&&table.Flights.Count>0,"Mount did not automatically start countdown",12);await Frames(3);
            VerifyMountedCountdown(s,check);
            await tap("countdown-cancel",true);await Until(()=>club.CanAddPower&&!s.IsTransferring,"Cancel did not return to preparation",12);
            check(club.CanAddPower,"Native countdown cancel remains reachable after display-scale changes");
            club.SetFill(.30f);club.SetPressure(32);await Frames(8);await tap("primary",false);
            await Until(()=>s.phase==SessionPhase.Result&&ui.ResultPresentationReady&&table.Reviewing,"Production flight did not reach results",60);await Settle();
            check(table.Flights.Count>0&&s.LastReport!=null,"The real production flight completes and provides its recorded report");
            check(table.Flights.First().Clip.frames.Any(frame=>frame.waterThrust>.001f),"The live MR recording retains the short water-thrust phase for visible propulsion feedback");
            check(table.Reviewing&&table.Duration>0,"The recorded production flight remains available behind the simplified results window");
            await VerifyHeadResult(s,check,tap);
            if(SessionState.GetBool(MobileParityValidation,false))await VerifyStaticDangerAndBurst(s,check,tap);
        }
    }
}
#endif
