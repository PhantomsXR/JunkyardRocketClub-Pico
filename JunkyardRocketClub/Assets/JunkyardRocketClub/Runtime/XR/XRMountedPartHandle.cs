using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // The mounted presentation never moves on its own. A successful free-mode
    // grab reserves stock space, detaches atomically and hands the hand to a token.
    public sealed class XRMountedPartHandle:XRGrabInteractable
    {
        WorkshopPart part;public WorkshopPart Part=>part;XRTabletopWorkshop table;float blockedUntil;
        public void Setup(WorkshopPart actual,XRTabletopWorkshop owner)
        {part=actual;table=owner;trackPosition=false;trackRotation=false;throwOnDetach=false;movementType=MovementType.Kinematic;selectEntered.AddListener(Grabbed);gameObject.AddComponent<XRPartHoverTarget>().Setup(owner,this,actual.definition,actual,null); }
        public override bool IsHoverableBy(IXRHoverInteractor interactor)=>interactor is not XRPokeInteractor&&base.IsHoverableBy(interactor);
        public override bool IsSelectableBy(IXRSelectInteractor interactor)
            =>table&&part&&part.attached&&table.Session.heightWorkshop.CanAssemble&&!table.Spatial.Held&&!table.Workspace.Controller.InputBlocked&&Time.unscaledTime>=blockedUntil&&interactor is not XRSocketInteractor&&interactor is not XRPokeInteractor&&base.IsSelectableBy(interactor);
        void Grabbed(SelectEnterEventArgs e)
        {
            var actor=e.interactorObject;var manager=interactionManager;var controller=table.Workspace.Controller;
            if(actor is XRPokeInteractor){manager.SelectExit(actor,this);return;}
            var pose=new Pose(transform.position,transform.rotation);
            if(!controller.TryDetachToMaterials(part,out var token,WorkshopPart.Hand(actor.transform))){blockedUntil=Time.unscaledTime+.4f;manager.SelectExit(actor,this);return;}
            manager.SelectExit(actor,this);enabled=false;
            if(actor is XRPokeInteractor)return;
            token.transform.SetPositionAndRotation(pose.position,pose.rotation);var body=token.GetComponent<Rigidbody>();body.position=pose.position;body.rotation=pose.rotation;
            manager.SelectEnter(actor,token.Grab);
        }
    }
}
