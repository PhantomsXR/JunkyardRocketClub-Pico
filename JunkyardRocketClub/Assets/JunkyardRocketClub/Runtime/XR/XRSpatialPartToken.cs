using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub
{
    // A reusable material sample. It is never a simulation part and cannot bypass Build validation.
    public sealed class XRSpatialPartToken:MonoBehaviour
    {
        public XRSpatialWorkbench Bench {get;private set;}
        public RocketPartDefinition Definition {get;private set;}
        public XRGrabInteractable Grab {get;private set;}
        public bool ReleasedForSocket {get;private set;}
        Vector3 home;Quaternion homeRotation;float returnAt;bool committed;
        public void Setup(XRSpatialWorkbench owner,RocketPartDefinition definition,Vector3 location)
        {
            Bench=owner;Definition=definition;home=location;homeRotation=Quaternion.identity;transform.position=home;
            var art=WorkshopArt.PartVisual(definition,transform);
            var bounds=WorkshopArt.VisualBounds(art);float longest=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            art.transform.localScale*=Mathf.Clamp(.15f/Mathf.Max(.01f,longest),.25f,1.2f);
            var placed=WorkshopArt.VisualBounds(art);art.transform.position-=new Vector3(placed.center.x-transform.position.x,placed.min.y-transform.position.y,placed.center.z-transform.position.z);
            var collider=gameObject.AddComponent<BoxCollider>();var fit=WorkshopArt.VisualBounds(art);collider.center=transform.InverseTransformPoint(fit.center);collider.size=Vector3.Max(fit.size,Vector3.one*.065f);
            var body=gameObject.AddComponent<Rigidbody>();body.useGravity=false;body.isKinematic=true;
            Grab=gameObject.AddComponent<XRGrabInteractable>();Grab.useDynamicAttach=true;Grab.throwOnDetach=false;Grab.movementType=XRBaseInteractable.MovementType.Kinematic;
            Grab.selectEntered.AddListener(e=>{if(e.interactorObject is XRSocketInteractor)return;committed=false;ReleasedForSocket=false;returnAt=0;Bench.PickMaterial(this);Bench.Table.Session.feedback.Play("grab",transform.position,WorkshopPart.Hand(e.interactorObject.transform));});
            Grab.selectExited.AddListener(e=>
            {
                if(e.interactorObject is XRSocketInteractor)return;
                // A lost tracked pose cancels a placement; it is not an intentional release.
                bool tracked=Bench.Table.Session.rig.desktop||Bench.Table.Session.rig.Simulated;
                var rig=Bench.Table.Session.rig;var node=rig.NativeLeft&&e.interactorObject.transform.IsChildOf(rig.NativeLeft)?XRNode.LeftHand:XRNode.RightHand;
                if(InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.isTracked,out bool state))tracked=state;
                ReleasedForSocket=tracked&&!committed;returnAt=Time.unscaledTime+(ReleasedForSocket?.22f:.01f);
            });
            Grab.hoverEntered.AddListener(_=>Bench.Describe(this));
        }
        public void Complete()
        {committed=true;ReleasedForSocket=false;returnAt=Time.unscaledTime+.04f;}
        public void ReturnHome()
        {
            ReleasedForSocket=false;returnAt=0;
            if(Grab.isSelected)foreach(var interactor in Grab.interactorsSelecting.ToArray())Grab.interactionManager.SelectExit(interactor,Grab);
            transform.SetPositionAndRotation(home,homeRotation);var body=GetComponent<Rigidbody>();if(!body.isKinematic)body.linearVelocity=Vector3.zero;
        }
        void Update(){if(returnAt>0&&Time.unscaledTime>=returnAt&&!Grab.isSelected){ReturnHome();Bench.ReleaseMaterial(this);}}
    }
}
