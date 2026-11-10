using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace JunkyardRocketClub
{
    // Only the presentation/placement coordinate frame changes. Flight records,
    // material spending and the water-rocket solver keep their normal units.
    [DefaultExecutionOrder(280)]
    public sealed class XRFreeRoomMode:MonoBehaviour
    {
        public bool Active=>table&&S.progress!=null&&S.heightWorkshop.PermanentProgress.data.xrFreeRoom&&!S.heightWorkshop.Friends.Active&&!S.heightWorkshop.Rankings.Participating&&!(table.Tutorial&&table.Tutorial.Active);
        public bool Placing=>ghost&&S.phase==SessionPhase.Build;
        public bool Placed {get;private set;}
        public float RocketHeight {get;private set;}
        public Transform LaunchAnchor {get;private set;}
        public XRGrabInteractable RocketGrab=>grab;
        public float ModelScale=>Mathf.Clamp(table.Layout.assemblyDisplayScale,.15f,1);
        public float DistanceScale=>.08f;
        public Vector3 LaunchPoint=>LaunchAnchor.position;
        XRTabletopWorkshop table;WorkshopSession S=>table.Session;
        XRToolkitWorkshopUI UI=>table.Workspace.UI.Toolkit;
        GameObject ghost;MeshRenderer[] modelRenderers;XRGrabInteractable grab;Rigidbody body;Transform rootBottle;
        Pose home,placedPose;bool applied,promptPending,cancelling;GameObject simulationFloor;LineRenderer footprint;Material footprintInk;
        readonly List<Collider> launchHardware=new();
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;var point=new GameObject("Free MR · world-locked launch origin");point.transform.SetParent(transform,false);LaunchAnchor=point.transform;LaunchAnchor.SetPositionAndRotation(table.Layout.assemblyAnchor.position,table.Layout.playSpaceAnchor.rotation);
        }
        public bool Choose(bool free)
        {
            if(S.heightWorkshop.Friends.Active||S.heightWorkshop.Rankings.Participating||table.Tutorial&&table.Tutorial.Active||!S.CanEdit||S.IsTransferring||table.Spatial.Held||table.Spatial.PreparationHeld||UI.AvatarEditing||UI.PowerDragging)return false;
            CancelPlacement();S.progress.data.xrFreeRoom=free;S.progress.Save();ApplyMode();UI.RefreshFreeRoomMode();return true;
        }
        void ApplyMode()
        {
            bool active=Active;if(table.SceneTransition)table.SceneTransition.SetVisible(!active);else if(table.Diorama.Root&&table.Diorama.Root.gameObject.activeSelf==active)table.Diorama.Root.gameObject.SetActive(!active);
            if(active!=applied)
            {
                applied=active;
                // The hidden simulation stand is irrelevant to a room launch and
                // must not catch the rocket or its fins while it lifts off.
                if(active)
                {
                    void Suspend(GameObject source){if(!source)return;foreach(var c in source.GetComponentsInChildren<Collider>(true))if(c.enabled&&!c.GetComponentInParent<WorkshopPart>()){launchHardware.Add(c);c.enabled=false;}}
                    var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();if(boot){Suspend(boot.environmentInstance);Suspend(boot.benchInstance);}
                    var stand=S.GetComponent<WorkshopLaunchStand>();if(stand)foreach(var c in stand.Surfaces)if(c.enabled){launchHardware.Add(c);c.enabled=false;}
                    if(!simulationFloor){simulationFloor=new GameObject("Free MR · isolated simulation floor");simulationFloor.transform.SetParent(transform,false);simulationFloor.transform.position=new Vector3(0,-.05f,5.5f);simulationFloor.AddComponent<BoxCollider>().size=new Vector3(200,.1f,200);}
                    simulationFloor.SetActive(true);
                }
                else {foreach(var c in launchHardware)if(c)c.enabled=true;launchHardware.Clear();if(simulationFloor)simulationFloor.SetActive(false);}
            }
        }
        sealed class GripFilter:IXRSelectFilter,IXRHoverFilter
        {
            readonly XRFreeRoomMode mode;public GripFilter(XRFreeRoomMode value){mode=value;}public bool canProcess=>true;
            public bool Process(IXRSelectInteractor actor,IXRSelectInteractable item)=>mode.Placing&&!mode.UI.WindowFocused&&actor is not XRPokeInteractor&&actor is not XRSocketInteractor;
            public bool Process(IXRHoverInteractor actor,IXRHoverInteractable item)=>mode.Placing&&!mode.UI.WindowFocused&&actor is not XRPokeInteractor&&actor is not XRSocketInteractor;
        }
        public void BeginPlacement()
        {
            if(!Active||!S.heightWorkshop.CanMount||!S.bottle||table.Spatial.Held)return;
            CancelPlacement();UI.ClosePopover();Placed=false;
            ghost=new GameObject("Free MR · carry the assembled rocket");ghost.layer=LayerMask.NameToLayer("XR Materials");ghost.transform.SetParent(transform,false);ghost.transform.SetPositionAndRotation(table.Layout.assemblyAnchor.position,table.Assembly.Rotation);
            foreach(var part in S.parts.Where(p=>p&&p.attached))
            {
                var at=new GameObject("Room rocket · "+part.definition.id).transform;at.SetParent(ghost.transform,false);
                XRPartGeometry.CreateMounted(part,S,at);at.SetPositionAndRotation(table.Assembly.Map(part.transform.position),table.Assembly.Rotation*part.transform.rotation);at.localScale=Vector3.one*ModelScale;
                if(part.definition.kind==PartKind.Bottle){var fill=new GameObject("Room rocket water");fill.transform.SetParent(at,false);var liquid=fill.AddComponent<WorkshopBottleLiquid>();liquid.SetupPlayback(part.definition.height,WorkshopPolishedArt.BottleRadius(part.definition)*.965f);liquid.SetPlaybackFraction(S.fill);}
                if(part==S.bottle)rootBottle=at;
            }
            modelRenderers=ghost.GetComponentsInChildren<MeshRenderer>(true);
            foreach(var c in ghost.GetComponentsInChildren<Collider>(true)){c.enabled=false;Destroy(c);}
            var bounds=XRPartGeometry.BoundsIn(ghost,ghost.transform);var box=ghost.AddComponent<BoxCollider>();box.center=bounds.center;box.size=Vector3.Max(bounds.size+Vector3.one*.005f,Vector3.one*.03f);
            body=ghost.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            grab=ghost.AddComponent<XRGrabInteractable>();grab.colliders.Clear();grab.colliders.Add(box);grab.useDynamicAttach=true;grab.throwOnDetach=false;grab.forceGravityOnDetach=false;grab.movementType=XRBaseInteractable.MovementType.Kinematic;
            var filter=new GripFilter(this);grab.selectFilters.Add(filter);grab.hoverFilters.Add(filter);
            grab.selectEntered.AddListener(e=>{Placed=false;UI.ClosePopover();S.feedback.Play("grab",ghost.transform.position,WorkshopPart.Hand(e.interactorObject.transform));});
            grab.selectExited.AddListener(e=>
            {
                if(cancelling||!ghost)return;
                if(e.isCanceled||!S.rig.IsInteractorTracked(e.interactorObject.transform)){ghost.transform.SetPositionAndRotation(home.position,home.rotation);return;}
                SetDown();
            });
            home=new Pose(ghost.transform.position,ghost.transform.rotation);
            var line=new GameObject("Room placement · base outline");line.layer=2;line.transform.SetParent(ghost.transform,false);footprint=line.AddComponent<LineRenderer>();footprint.useWorldSpace=true;footprint.loop=true;footprint.positionCount=48;footprint.startWidth=footprint.endWidth=.0012f;footprintInk=new Material(Shader.Find("Universal Render Pipeline/Unlit"));footprintInk.color=Color.white;footprint.sharedMaterial=footprintInk;footprint.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            UI.RefreshFreeRoomMode();
        }
        void SetDown()
        {
            var heading=Vector3.ProjectOnPlane(ghost.transform.forward,Vector3.up);if(heading.sqrMagnitude<.001f)heading=Vector3.ProjectOnPlane(S.rig.view.transform.forward,Vector3.up);
            var yaw=Quaternion.LookRotation(heading.normalized,Vector3.up);var before=RocketBounds();var basePoint=new Vector3(before.center.x,before.min.y,before.center.z);
            ghost.transform.rotation=yaw*S.LaunchRotation;var bounds=RocketBounds();ghost.transform.position+=new Vector3(basePoint.x-bounds.center.x,basePoint.y-bounds.min.y,basePoint.z-bounds.center.z);
            bounds=RocketBounds();RocketHeight=bounds.size.y;LaunchAnchor.SetPositionAndRotation(new Vector3(rootBottle.position.x,bounds.min.y,rootBottle.position.z),yaw);
            placedPose=new Pose(ghost.transform.position,ghost.transform.rotation);body.position=ghost.transform.position;body.rotation=ghost.transform.rotation;body.isKinematic=true;body.useGravity=false;Placed=true;promptPending=true;S.feedback.Play("snap",LaunchPoint);
        }
        Bounds RocketBounds()
        {
            var renderers=modelRenderers;var bounds=new Bounds(rootBottle.position,Vector3.zero);bool first=true;
            foreach(var renderer in renderers)if(renderer.enabled&&renderer.gameObject.activeInHierarchy){if(first){bounds=renderer.bounds;first=false;}else bounds.Encapsulate(renderer.bounds);}return bounds;
        }
        public void Reposition(){if(!ghost)return;UI.ClosePopover();Placed=false;promptPending=false;}
        public void Launch()
        {
            if(!Active||!Placed||!S.heightWorkshop.CanMount||grab&&grab.isSelected)return;
            UI.ClosePopover();DestroyGhost();S.heightWorkshop.LaunchFreeRoom();
        }
        public void CancelPlacement()
        {Placed=false;promptPending=false;DestroyGhost();if(table&&table.Workspace?.UI?.Toolkit)UI.CloseFreeRoomPlacement();}
        void DestroyGhost()
        {
            if(!ghost)return;cancelling=true;
            foreach(var actor in grab.interactorsSelecting.ToArray())grab.interactionManager.SelectExit(actor,grab);
            ghost.SetActive(false);Destroy(ghost);ghost=null;modelRenderers=null;grab=null;rootBottle=null;footprint=null;if(footprintInk)Destroy(footprintInk);footprintInk=null;cancelling=false;
        }
        void Update()
        {
            ApplyMode();if(!Active&&ghost){CancelPlacement();return;}
            if(!ghost)return;
            if(promptPending&&!grab.isSelected){promptPending=false;UI.ShowFreeRoomLaunch();}
            if(footprint)
            {
                var bounds=RocketBounds();var center=new Vector3(bounds.center.x,bounds.min.y-.002f,bounds.center.z);float radius=Mathf.Max(.05f,new Vector2(bounds.extents.x,bounds.extents.z).magnitude+.012f);
                for(int i=0;i<48;i++){float a=i/48f*Mathf.PI*2;footprint.SetPosition(i,center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius);}
            }
        }
        void LateUpdate(){if(body&&grab&&!grab.isSelected){if(Placed)ghost.transform.SetPositionAndRotation(placedPose.position,placedPose.rotation);body.position=ghost.transform.position;body.rotation=ghost.transform.rotation;body.isKinematic=true;body.useGravity=false;}}
        void OnDestroy(){DestroyGhost();foreach(var c in launchHardware)if(c)c.enabled=true;if(LaunchAnchor)Destroy(LaunchAnchor.gameObject);if(simulationFloor)Destroy(simulationFloor);}
    }
}
