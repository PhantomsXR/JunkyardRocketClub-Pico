#if UNITY_EDITOR
using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task<XRDirectInteractor> VerifyAutomaticNearPickup(WorkshopSession session,XRSpatialPartToken token,Action<bool,string> check)
        {
            var bench=session.Tabletop.Spatial;var ui=session.heightWorkshop.UI;var collider=token.GetComponent<BoxCollider>();var home=token.transform.position;
            var hand=Hand(collider.bounds.center+Vector3.up*.3f);
            hand.selectInput.inputSourceMode=XRInputButtonReader.InputSourceMode.ManualValue;
            hand.selectActionTrigger=XRBaseInputInteractor.InputTriggerType.StateChange;
            await Frames(6);hand.selectInput.QueueManualState(true,1);await Frames(6);
            check(!hand.hasSelection&&!bench.Held,"A grip outside physical reach cannot remotely grab a desk material");
            hand.selectInput.QueueManualState(false,0);await Frames(3);hand.transform.position=collider.bounds.center;Physics.SyncTransforms();await Frames(8);
            check(hand.interactablesHovered.Any(i=>i.transform==token.transform)&&!hand.hasSelection,"Physical hand proximity discovers the material without grabbing on hover");
            hand.selectInput.QueueManualState(true,1);await Until(()=>token.Grab.isSelected&&bench.Held==token,"Near grip input did not automatically acquire the material",6);
            check(token.Grab.interactorsSelecting.Any(i=>i.transform==hand.transform),"Native direct-interactor grip input acquires the material without manual selection calls");
            var target=ui.XRTargets().First();hand.transform.position+=target.position-token.transform.position;Physics.SyncTransforms();await Frames(18);
            check(Vector3.Distance(token.transform.position,target.position)<.015f,"Native grab tracking carries the life-size material to its socket without teleporting the object in test code");
            hand.selectInput.QueueManualState(false,0);hand.enabled=false;await Until(()=>!bench.Held,"Disabling the tracked interactor did not return its held material",6);await Frames(6);
            check(!session.bottle&&token&&bench.Materials.Tokens.Contains(token)&&!token.ReleasedForSocket&&Vector3.Distance(token.transform.position,home)<.005f,"Tracking cancellation at a valid socket returns the pickup without installing or consuming it");
            hand.transform.position=collider.bounds.center;hand.enabled=true;Physics.SyncTransforms();await Frames(8);
            hand.selectInput.QueueManualState(true,1);await Until(()=>token.Grab.isSelected&&bench.Held==token,"Returned material could not be picked up after tracking resumed",6);
            check(token.Grab.isSelected&&ui.XRTargets().Any(),"Tracking recovery restores near grabbing and compatible assembly targets");
            return hand;
        }
    }
}
#endif
