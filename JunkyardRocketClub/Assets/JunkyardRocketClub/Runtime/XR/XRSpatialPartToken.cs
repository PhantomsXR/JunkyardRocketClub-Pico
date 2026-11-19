using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace JunkyardRocketClub
{
    // A reusable material sample. It is never a simulation part and cannot bypass Build validation.
    public sealed partial class XRSpatialPartToken:MonoBehaviour
    {
        public XRNode? FeedbackHand {get;private set;}
        sealed class PickupFilter:IXRSelectFilter,IXRHoverFilter
        {
            readonly XRSpatialWorkbench bench;
            public PickupFilter(XRSpatialWorkbench owner){bench=owner;}
            public bool canProcess=>true;
            public bool Process(IXRSelectInteractor interactor,IXRSelectInteractable interactable)
                =>interactor is not XRPokeInteractor&&(interactor is XRSocketInteractor||!bench.Held||bench.Held.Grab==interactable);
            public bool Process(IXRHoverInteractor interactor,IXRHoverInteractable interactable)=>interactor is not XRPokeInteractor;
        }
        public XRSpatialWorkbench Bench {get;private set;}
        public RocketPartDefinition Definition {get;private set;}
        public XRGrabInteractable Grab {get;private set;}
        public bool ReleasedForSocket {get;private set;}
        // These previews describe the hand's release position, before the body can drift.
        internal bool ReleasedTo(XRAssemblySocket socket)=>ReleasedForSocket&&
            ((Definition.kind!=PartKind.Fin&&Definition.kind!=PartKind.Bottle)||releaseSocket==socket);
        internal Vector3? FinReleasePosition {get;private set;}
        public int AssemblyQuantity {get;set;}=1;
        public bool ReturnToMaterialArea {get;set;}
        public bool Floating=>!Stowing&&!Grab.isSelected&&!ReleasedForSocket&&returnAt<=0&&!committed;
        public BuildNode DetachedNode {get;set;}
        public bool HasCoreMount {get;set;}
        public Vector3 CorePosition {get;set;}
        public Quaternion CoreRotation {get;set;}
        public float CoreBottleHeight {get;set;}
        public readonly System.Collections.Generic.List<BuildNode> DetachedNodes=new();
        public readonly System.Collections.Generic.List<BlueprintPart> CoreMounts=new();
        public int VisibleQuantity=>artRoot?artRoot.childCount:0;
        public void RememberMounts(System.Collections.Generic.IReadOnlyList<WorkshopPart> parts)
        {
            var graph=Bench.Table.Session.heightWorkshop.Build;
            foreach(var part in parts)
            {
                string id=graph.PartId(part);
                if(id!=null)DetachedNodes.Add(graph.Nodes.First(n=>n.instanceId==id).Copy());
                else if(part.definition.kind==PartKind.Fin||part.definition.kind==PartKind.Weight)CoreMounts.Add(new BlueprintPart{id=part.definition.id,finGroup=part.finGroup,position=part.assemblyPosition,rotation=part.assemblyRotation,slot=part.slot,freePose=true});
            }
            DetachedNode=DetachedNodes.FirstOrDefault();HasCoreMount=CoreMounts.Count>0;
            if(HasCoreMount){CorePosition=CoreMounts[0].position;CoreRotation=CoreMounts[0].rotation;CoreBottleHeight=Bench.Table.Session.bottle.definition.height;}
        }
        public Bounds LocalVisualBounds {get;private set;}
        Vector3 home;Quaternion homeRotation;float returnAt,lostAt;bool committed,cancelled,recycled,pickingFromMount;
        XRHologramPalette palette;XRHologramAppearance appearance;Transform artRoot;
        XRAssemblySocket releaseSocket;
        readonly System.Collections.Generic.List<Collider> assemblyContacts=new();
        void IgnoreAssemblyContacts(bool ignore)
        {
            var own=GetComponent<Collider>();if(!own)return;
            if(ignore&&Bench.Table.Assembly.DisplayRoot)
                foreach(var other in Bench.Table.Assembly.DisplayRoot.GetComponentsInChildren<Collider>(true))
                    if(other&&!other.isTrigger&&!Physics.GetIgnoreCollision(own,other)){Physics.IgnoreCollision(own,other,true);assemblyContacts.Add(other);}
            if(!ignore){foreach(var other in assemblyContacts)if(other)Physics.IgnoreCollision(own,other,false);assemblyContacts.Clear();}
        }
        void OnDestroy(){IgnoreAssemblyContacts(false);}
        public bool Projected=>palette&&!(Bench.Held==this&&Bench.Table.Session.progress.Owns(Definition));
        public void SetProjection(XRHologramPalette value)
        {palette=value;appearance=gameObject.AddComponent<XRHologramAppearance>();appearance.Setup(artRoot,palette.Projection);RefreshAppearance();}
        public void RefreshAppearance()
        {if(appearance&&palette)appearance.SetProjected(Projected,Bench.Table.Session.progress.Owns(Definition)?palette.Projection:palette.LockedProjection);}
        public void Setup(XRSpatialWorkbench owner,RocketPartDefinition definition,Vector3 location,int quantity=1)
        {
            Bench=owner;Definition=definition;homeRotation=Quaternion.identity;transform.position=location;
            float scale=owner.Table.Assembly.Active?owner.Table.Assembly.Scale:1f;transform.localScale=Vector3.one*scale;
            AssemblyQuantity=quantity;var art=XRPartGeometry.CreatePickup(definition,transform,quantity);
            artRoot=art.transform;
            // Pickup art is presentation only. Primitive neck/thread colliders can
            // extend beyond the visible shape; the fitted root box is the sole body.
            foreach(var decoration in art.GetComponentsInChildren<Collider>(true)){decoration.enabled=false;Destroy(decoration);}
            int layer=LayerMask.NameToLayer("XR Materials");if(layer>=0)gameObject.layer=layer;
            // Scale only the pickup presentation, using the same scale as the assembly.
            // Move the pickup root to rest its bounds on the desk; moving the mesh
            // inside it would offset the interface when the socket takes the object.
            var placed=XRPartGeometry.VisibleBounds(art.transform);
            LocalVisualBounds=new Bounds(transform.InverseTransformPoint(placed.center),placed.size/scale);
            transform.position+=new Vector3(location.x-placed.center.x,location.y-placed.min.y,location.z-placed.center.z);home=transform.position;
            var collider=gameObject.AddComponent<BoxCollider>();collider.excludeLayers=1<<LayerMask.NameToLayer("Default");var fit=XRPartGeometry.VisibleBounds(art.transform);collider.center=transform.InverseTransformPoint(fit.center);collider.size=Vector3.Max(fit.size+Vector3.one*.004f,Vector3.one*.025f)/scale;
            var body=gameObject.AddComponent<Rigidbody>();body.mass=Mathf.Max(.005f,definition.mass);body.useGravity=true;body.isKinematic=false;
            body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.linearDamping=.12f;body.angularDamping=.35f;
            Grab=gameObject.AddComponent<XRGrabInteractable>();Grab.enabled=false;Grab.colliders.Clear();Grab.colliders.Add(collider);Grab.useDynamicAttach=true;Grab.throwOnDetach=true;Grab.forceGravityOnDetach=true;Grab.movementType=XRBaseInteractable.MovementType.Kinematic;
            if(owner.Materials){var filter=new PickupFilter(owner);Grab.selectFilters.Add(filter);Grab.hoverFilters.Add(filter);}
            Grab.selectEntered.AddListener(e=>{if(e.interactorObject is XRSocketInteractor)return;FeedbackHand=WorkshopPart.Hand(e.interactorObject.transform);Grab.throwOnDetach=true;Grab.forceGravityOnDetach=true;releaseSocket=null;FinReleasePosition=null;IgnoreAssemblyContacts(true);var pickedBody=GetComponent<Rigidbody>();pickedBody.isKinematic=true;pickedBody.useGravity=false;committed=cancelled=recycled=false;ReleasedForSocket=false;returnAt=lostAt=0;Bench.PickMaterial(this);BeginStowGesture(e.interactorObject);Bench.Table.Session.feedback.GrabXRMaterial(transform.position,FeedbackHand,pickingFromMount);});
            Grab.selectExited.AddListener(e=>
            {
                if(e.interactorObject is XRSocketInteractor)return;
                // A lost tracked pose cancels a placement; it is not an intentional release.
                bool tracked=!e.isCanceled&&Bench.Table.Session.rig.IsInteractorTracked(e.interactorObject.transform);
                // The fin socket follows the hand only up to the point of release.
                if(Definition.kind==PartKind.Fin)FinReleasePosition=transform.position;
                // Socket capture always wins, including a guard band around its rim.
                bool socketCapture=tracked&&!committed&&Bench.TryReleaseSocket(this,out releaseSocket);
                if(!socketCapture&&TryStowRelease(e.interactorObject,tracked))return;
                if(tracked&&!committed&&!socketCapture&&Bench.Held==this&&
                    Bench.FinPlacementIssue==XRFinPlacementIssue.Overlap&&!Bench.Materials.IsOverRecycle(this))
                    Bench.Table.Session.feedback.FinOverlapAudio(transform.position);
                Grab.throwOnDetach=tracked;
                cancelled=!tracked;ReleasedForSocket=tracked&&!committed;returnAt=Time.unscaledTime+(ReleasedForSocket?.22f:.02f);
                if(ReleasedForSocket&&socketCapture){Grab.throwOnDetach=false;Grab.forceGravityOnDetach=false;}
            });
            Grab.hoverEntered.AddListener(_=>Bench.Describe(this));Grab.enabled=true;
            gameObject.AddComponent<XRPartHoverTarget>().Setup(owner.Table,Grab,definition,null,this);
        }
        internal void SelectFromMount(IXRSelectInteractor interactor)
        {
            pickingFromMount=true;
            try{Grab.interactionManager.SelectEnter(interactor,Grab);}
            finally{pickingFromMount=false;}
        }
        public void Complete()
        {committed=true;ReleasedForSocket=false;returnAt=Time.unscaledTime+.04f;}
        public void ReturnHome()
        {
            ReleasedForSocket=false;returnAt=0;releaseSocket=null;FinReleasePosition=null;IgnoreAssemblyContacts(false);
            if(Grab.isSelected)foreach(var interactor in Grab.interactorsSelecting.ToArray())Grab.interactionManager.SelectExit(interactor,Grab);
            RestoreLooseGravity();transform.SetPositionAndRotation(home,homeRotation);var body=GetComponent<Rigidbody>();if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}body.position=home;body.rotation=homeRotation;lostAt=0;HoldFloating();
            RefreshAppearance();
        }
        public void SetHome(Vector3 point,Quaternion? rotation=null)
        {if(rotation.HasValue)homeRotation=rotation.Value;home=point;if(!Grab.isSelected&&returnAt<=0){RestoreLooseGravity();transform.SetPositionAndRotation(home,homeRotation);var body=GetComponent<Rigidbody>();body.position=home;body.rotation=homeRotation;HoldFloating();}}
        // Keep loose previews and their return homes in the same presentation
        // frame, including temporarily hidden solo materials during a room visit.
        public void RelocatePresentation(Pose before,Pose after)
        {
            if(Grab.isSelected||Stowing)return;
            var turn=after.rotation*Quaternion.Inverse(before.rotation);
            home=after.position+turn*(home-before.position);homeRotation=turn*homeRotation;
            transform.SetPositionAndRotation(after.position+turn*(transform.position-before.position),turn*transform.rotation);
            var body=GetComponent<Rigidbody>();body.position=transform.position;body.rotation=transform.rotation;
            if(!body.isKinematic){body.linearVelocity=turn*body.linearVelocity;body.angularVelocity=turn*body.angularVelocity;}
        }
        void Update()
        {
            if(Stowing){AnimateStow();return;}
            if(Grab&&!Grab.isSelected&&!ReleasedForSocket&&returnAt<=0&&Bench.Table.Assembly.Active)
            {
                float scale=Bench.Table.Assembly.Scale;
                if(!Mathf.Approximately(transform.localScale.x,scale))
                {
                    float bottom=transform.TransformPoint(LocalVisualBounds.center-Vector3.up*LocalVisualBounds.extents.y).y;
                    transform.localScale=Vector3.one*scale;var offset=Vector3.up*(bottom-transform.TransformPoint(LocalVisualBounds.center-Vector3.up*LocalVisualBounds.extents.y).y);
                    transform.position+=offset;home+=offset;var scaledBody=GetComponent<Rigidbody>();scaledBody.position=transform.position;
                    GetComponent<BoxCollider>().size=Vector3.Max(LocalVisualBounds.size+Vector3.one*.004f/scale,Vector3.one*.025f/scale);
                }
            }
            if(Grab.isSelected)return;
            if(returnAt>0&&Time.unscaledTime>=returnAt)
            {
                returnAt=0;if(committed&&Bench.Materials){if(recycled)Bench.Materials.Recycle(this);else Bench.Materials.Consume(this);return;}
                ReleasedForSocket=false;releaseSocket=null;RestoreLooseGravity();Bench.Materials.Reanchor(this);ReturnHome();Bench.ReleaseMaterial(this);
            }
            if(committed||Projected)return;
            var body=GetComponent<Rigidbody>();float surface=Bench.Materials.SurfaceHeight;
            // Idle previews remain anchored; released objects retain real gravity
            // for the socket grace period, then return within reach automatically.
            if(Floating)HoldFloating();
        }
        void HoldFloating()
        {
            var body=GetComponent<Rigidbody>();if(!body)return;
            if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            body.useGravity=false;body.isKinematic=true;body.detectCollisions=true;
        }
        void RestoreLooseGravity()
        {
            if(Stowing)return;
            if(Grab.isSelected){SampleStowGesture();return;}
            if(committed)return;
            var body=GetComponent<Rigidbody>();if(!body)return;
            if(body.isKinematic)body.isKinematic=false;if(!body.useGravity)body.useGravity=true;if(!body.detectCollisions)body.detectCollisions=true;
        }
        void LateUpdate()
        {
            // Retain the released part in the capture zone until XRI performs selection.
            // The hand is never moved or force-released, and a tracking-loss release cannot install.
            if(Stowing)return;
            if(Grab.isSelected){SampleStowGesture();return;}
            if(committed)return;
            if(!ReleasedForSocket||!releaseSocket){if(Floating)HoldFloating();else RestoreLooseGravity();return;}
            var body=GetComponent<Rigidbody>();body.useGravity=false;if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            transform.SetPositionAndRotation(releaseSocket.transform.position,releaseSocket.transform.rotation);body.position=transform.position;body.rotation=transform.rotation;
        }
    }
}
