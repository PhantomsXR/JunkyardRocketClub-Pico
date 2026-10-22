using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub
{
    // Follow the inspected object with smoothing; a grabbed/pinned card stays in world space.
    [DefaultExecutionOrder(160)]
    public sealed class WorkshopMovablePanel:MonoBehaviour
    {
        public WorkshopSession session;public Transform target;
        public bool Pinned {get;private set;}
        public bool Dragging {get;private set;}
        public bool PointerCaptured {get;set;}
        public bool LayoutClear {get;private set;}
        readonly WorkshopSpatialUI spatial=new WorkshopSpatialUI();bool positioned;Vector3 baseScale;
        public XRGrabInteractable grab;
        BoxCollider handleCollider;
        public void Setup(WorkshopSession owner)
        {
            session=owner;var body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            var handle=handleCollider=gameObject.AddComponent<BoxCollider>();handle.center=new Vector3(-.19f,.30f,-.005f);handle.size=new Vector3(.46f,.07f,.035f);
            grab=gameObject.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.movementType=XRGrabInteractable.MovementType.Kinematic;
            grab.selectEntered.AddListener(_=>{Pinned=true;Dragging=true;});grab.selectExited.AddListener(_=>Dragging=false);
        }
        public void Track(Transform source)
        {
            if(target!=source)positioned=false;target=source;
            // Phone composition explicitly sets its authored scale on each inspection.
            // Repeated desktop/XR hover must not adopt a previous collision-fit scale as the new base.
            if(session&&session.rig.touch)baseScale=Vector3.zero;
        }
        public void SetPinned(bool value){Pinned=value;}
        public void BeginDrag(){Pinned=true;Dragging=true;}
        public void EndDrag(){Dragging=false;}
        public void RefreshPose(float dt)
        {
            if(!session||!session.rig.view||Dragging||PointerCaptured||!target)return;
            var doc=GetComponent<UIDocument>();if(!doc)return;
            if(baseScale==Vector3.zero)baseScale=transform.localScale;
            var size=Vector2.Scale(doc.worldSpaceSize,new Vector2(transform.lossyScale.x,transform.lossyScale.y))/500;
            LayoutClear=positioned&&Quaternion.Angle(transform.rotation,session.rig.view.transform.rotation)<4&&spatial.IsClear(session.rig.view,transform,size,target);
            if(!LayoutClear)
            {
                transform.localScale=baseScale;size=Vector2.Scale(doc.worldSpaceSize,new Vector2(transform.lossyScale.x,transform.lossyScale.y))/500;
                LayoutClear=spatial.Place(session.rig.view,transform,size,target,WorkshopArt.VisibleModelBounds(target.gameObject),false,out var position,out var rotation,out float ratio);
                if(LayoutClear){transform.localScale*=ratio;transform.SetPositionAndRotation(position,rotation);positioned=true;}
            }
            doc.rootVisualElement.style.visibility=LayoutClear?Visibility.Visible:Visibility.Hidden;
            if(handleCollider)handleCollider.enabled=LayoutClear;
        }
        void LateUpdate(){RefreshPose(Time.unscaledDeltaTime);}
    }
}
