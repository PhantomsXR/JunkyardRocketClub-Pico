using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    public sealed class WorkshopPart : MonoBehaviour
    {
        public RocketPartDefinition definition;
        public WorkshopSession session;
        public XRGrabInteractable grab;
        public Rigidbody body;
        public bool attached;
        [System.NonSerialized] public bool flightDetached;
        public int slot=-1;
        public int instanceNumber;
        public Vector3 home;
        public Vector3 assemblyPosition;
        public Vector3 MountPosition=>assemblyPosition+(session&&session.heightWorkshop&&session.heightWorkshop.Build?session.heightWorkshop.Build.FinMountOffset(this):Vector3.zero);
        public Quaternion assemblyRotation=Quaternion.identity;
        internal string finGroup;
        internal bool SameFinGroup(WorkshopPart part)=>definition==part.definition&&(finGroup??"")==(part.finGroup??"");
        float outOfReach;
        Transform visual;
        Vector3 visualScale;
        Renderer[] renderers;
        MaterialPropertyBlock highlight;
        float snapBounce;
        bool guided;
        float pointerUntil;
        public void PointerHover(){pointerUntil=Time.unscaledTime+.1f;if(!WorkshopLooseLayout.UsesPointer(session)&&!attached&&!workbenchLoose)session.shop?.Inspect(definition,transform);}
        public bool workbenchLoose;
        [System.NonSerialized] public bool pointerParked;
        public Transform Visual=>visual;
        public bool IsGuided=>guided;
        public bool desktopHeld;
        public bool IsHeld=>desktopHeld||(grab&&grab.isSelected);
        public void Guide(bool value){guided=value;}
        public static WorkshopPart Spawn(RocketPartDefinition data,WorkshopSession owner,Vector3 location)
        {
            var go=Instantiate(WorkshopAssets.Active.partPrefab,owner.transform);
            go.name=data.title;var part=go.GetComponent<WorkshopPart>();part.Setup(data,owner,location);owner.Register(part);return part;
        }
        public void Setup(RocketPartDefinition data,WorkshopSession owner,Vector3 location)
        {
            definition=data;session=owner;home=location;transform.position=location;
            visual=WorkshopArt.PartVisual(data,transform).transform;visualScale=visual.localScale;
            WorkshopSpatialUI.InvalidateGeometry();
            renderers=visual.GetComponentsInChildren<Renderer>();highlight=new MaterialPropertyBlock();
            var box=GetComponent<BoxCollider>()??gameObject.AddComponent<BoxCollider>();
            box.size=data.kind==PartKind.Bottle?new Vector3(.15f,data.height+.04f,.15f):data.kind==PartKind.Fin?new Vector3(.15f,.19f,.03f):new Vector3(.13f,.1f,.13f);
            if(data.kind==PartKind.Weight){var bounds=WorkshopArt.VisualBounds(visual.gameObject);box.size=bounds.size;box.center=transform.InverseTransformPoint(bounds.center);}
            if(data.kind==PartKind.Fin)FitFinCollider(box);
            if(data.kind==PartKind.Nose||data.kind==PartKind.Nozzle)FitLooseCollider();
            body=GetComponent<Rigidbody>()??gameObject.AddComponent<Rigidbody>();body.mass=Mathf.Max(.005f,data.mass);body.interpolation=RigidbodyInterpolation.Interpolate;body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            body.isKinematic=true;body.useGravity=false;
            grab=GetComponent<XRGrabInteractable>()??gameObject.AddComponent<XRGrabInteractable>();grab.useDynamicAttach=true;grab.throwOnDetach=true;grab.movementType=XRBaseInteractable.MovementType.VelocityTracking;
            grab.selectEntered.AddListener(OnGrab);grab.selectExited.AddListener(OnRelease);
            grab.hoverEntered.AddListener(_=>{SetHighlight(true);if(!attached&&!workbenchLoose)session.shop?.Inspect(definition,transform);});grab.hoverExited.AddListener(_=>SetHighlight(grab.isHovered||grab.isSelected));
        }
        void OnGrab(SelectEnterEventArgs args)
        {
            if(session.Tabletop&&attached){if(session.heightWorkshop.CanAssemble){if(!session.Tabletop.Spatial)session.Tabletop.OpenWorkspace();session.heightWorkshop.SelectPart(this);}grab.interactionManager.SelectExit(args.interactorObject,grab);return;}
            if(!session.CanEdit){session.Notify("VENT PRESSURE BEFORE EDITING");return;}
            if(attached&&session.inspection&&!session.inspection.IsOpen)
            {session.inspection.Open();grab.interactionManager.SelectExit(args.interactorObject,grab);return;}
            session.inspection?.PrepareGrab(this);
            if(attached && definition.kind!=PartKind.Bottle&&!(session.heightWorkshop&&definition.kind==PartKind.Fin))session.Detach(this);
            session.shop?.Inspect(definition,transform);
            session.feedback.Play("grab",transform.position,Hand(args.interactorObject.transform));
            SetHighlight(true);
        }
        void OnRelease(SelectExitEventArgs args)
        {
            SetHighlight(grab.isHovered);
            if(session.Tabletop&&attached)return;
            if(!session.CanEdit)return;
            if(session.heightWorkshop&&attached&&definition.kind==PartKind.Fin){session.heightWorkshop.ArrangeFins(transform.localPosition.y);session.SaveBlueprint();return;}
            if(attached&&definition.kind==PartKind.Bottle){session.TryInstall(this,true);return;}
            if(!session.TryInstall(this)) {body.isKinematic=false;body.useGravity=true;}
        }
        public static XRNode? Hand(Transform source)
        {var hand=source.GetComponentInParent<WorkshopHand>();if(hand)return hand.node;
            var rig=source.GetComponentInParent<WorkshopRig>();if(rig){if(rig.NativeLeft&&source.IsChildOf(rig.NativeLeft))return XRNode.LeftHand;if(rig.NativeRight&&source.IsChildOf(rig.NativeRight))return XRNode.RightHand;}return null;}
        public void DesktopToggle()
        {
            if(session.heightWorkshop){if(session.heightWorkshop.CanAssemble)session.heightWorkshop.SelectPart(this);return;}
            if(!session.CanEdit){session.Notify("VENT PRESSURE BEFORE EDITING");return;}
            if(!attached&&!session.bottle&&definition.kind==PartKind.Bottle){session.TryInstall(this,true);return;}
            if((attached||workbenchLoose)&&session.inspection){session.inspection.Activate(this);return;}
            if(attached && definition.kind!=PartKind.Bottle)session.Detach(this);
            else session.TryInstall(this,true);
        }
        void Update()
        {
            if(!definition||!grab||!visual)return;
            // MR stock has its own XRSpatialPartToken. Keep parked simulation
            // parts hidden on headsets too, including the unattached tape roll.
            if(session.heightWorkshop&&(session.DedicatedTabletop||WorkshopLooseLayout.UsesPointer(session)))visual.gameObject.SetActive(!burstHidden&&(attached||flightDetached||IsHeld));
            SetHighlight(guided||grab.isHovered||grab.isSelected||Time.unscaledTime<pointerUntil);
            if(snapBounce>0){snapBounce=Mathf.Max(0,snapBounce-Time.deltaTime);float t=1-snapBounce/.28f;visual.localScale=visualScale*(1+.085f*Mathf.Sin(t*Mathf.PI*2)*Mathf.Exp(-t*3));}
            if(!attached && !workbenchLoose && !IsHeld && (transform.position.y<.15f || Vector3.Distance(transform.position,home)>3f))
            {outOfReach+=Time.deltaTime;if(outOfReach>2f)ReturnHome();}
            else outOfReach=0f;
            if(IsHeld && session.CanEdit)session.Preview(this);
        }
        Coroutine burst;bool burstHidden;
        public void PlayBurst(){if(burst!=null)StopCoroutine(burst);burst=StartCoroutine(Burst());}
        System.Collections.IEnumerator Burst()
        {
            for(float t=0;t<.28f;t+=Time.deltaTime)
            {
                foreach(var renderer in renderers){renderer.GetPropertyBlock(highlight);highlight.SetFloat("_Dissolve",t/.28f);renderer.SetPropertyBlock(highlight);}
                yield return null;
            }
            burstHidden=true;visual.gameObject.SetActive(false);burst=null;
        }
        public void ResetPresentation()
        {
            if(burst!=null){StopCoroutine(burst);burst=null;}
            burstHidden=false;visual.gameObject.SetActive(true);visual.localScale=visualScale;
            foreach(var r in renderers){r.GetPropertyBlock(highlight);highlight.SetFloat("_Dissolve",0);r.SetPropertyBlock(highlight);}
        }
        public void SnapFeedback(){snapBounce=.28f;}
        void LateUpdate(){SyncAssemblyPose();}
        public void SyncAssemblyPose()
        {
            if(!attached||flightDetached||definition.kind==PartKind.Bottle)return;
            if(session.heightWorkshop&&definition.kind==PartKind.Fin&&IsHeld){session.heightWorkshop.ArrangeFins(transform.localPosition.y);return;}
            // Separate interactable rigidbodies must follow the bottle after physics interpolation.
            transform.SetLocalPositionAndRotation(MountPosition+(session.inspection?session.inspection.OffsetFor(this):Vector3.zero),assemblyRotation);
            body.position=transform.position;body.rotation=transform.rotation;
        }
        void SetHighlight(bool active)
        {
            if(renderers==null)return;if(highlight==null)highlight=new MaterialPropertyBlock();
            foreach(var renderer in renderers)
            {
                // Retain liquid/transition properties already owned by another component.
                renderer.GetPropertyBlock(highlight);
                highlight.SetFloat("_Selection",active?1:0);renderer.SetPropertyBlock(highlight);
            }
        }
        public void ReturnHome()
        {
            if(grab.isSelected)return;
            workbenchLoose=false;flightDetached=false;attached=false;slot=-1;transform.SetParent(session.transform,false);transform.position=home;transform.rotation=Quaternion.identity;
            body.isKinematic=true;body.useGravity=false;body.detectCollisions=true;body.position=home;body.rotation=Quaternion.identity;outOfReach=0;
            WorkshopLooseLayout.Park(this);
            if(session.DedicatedTabletop&&visual)visual.gameObject.SetActive(false);
        }
        public void Lock(bool locked){if(grab)grab.enabled=!locked;}
        RocketPartDefinition attachmentBottle;Vector3 attachmentOffset;
        public void FitBottleAttachment(RocketPartDefinition bottle,Vector3 mountOffset)
        {
            if(attachmentBottle==bottle&&attachmentOffset==mountOffset)return;
            bool parallel=definition.ability==ModuleAbility.Parallel;
            bool fitted=parallel||definition.ability==ModuleAbility.FinExtension||definition.ability==ModuleAbility.Fairing;
            if(definition.kind!=PartKind.Tape&&!fitted)return;attachmentBottle=bottle;attachmentOffset=mountOffset;
            if(visual){visual.gameObject.SetActive(false);Destroy(visual.gameObject);}
            visual=(fitted?HeightModuleArt.Create(definition,transform,bottle,mountOffset):WorkshopPolishedArt.Reinforcement(bottle,transform,mountOffset.y)).transform;visualScale=visual.localScale;
            renderers=visual.GetComponentsInChildren<Renderer>();if(!parallel)FitLooseCollider();WorkshopSpatialUI.InvalidateGeometry();
        }
        public void ChangeDefinition(RocketPartDefinition value)
        {
            if(!value||value==definition)return;
            if(visual){visual.gameObject.SetActive(false);Destroy(visual.gameObject);}
            attachmentBottle=null;definition=value;name=value.title;visual=WorkshopArt.PartVisual(value,transform).transform;visualScale=visual.localScale;
            WorkshopSpatialUI.InvalidateGeometry();
            renderers=visual.GetComponentsInChildren<Renderer>();highlight=new MaterialPropertyBlock();
            body.mass=Mathf.Max(.005f,value.mass);var box=GetComponent<BoxCollider>();
            box.size=value.kind==PartKind.Bottle?new Vector3(.15f,value.height+.04f,.15f):value.kind==PartKind.Fin?new Vector3(.15f,.19f,.03f):new Vector3(.13f,.1f,.13f);
            box.center=Vector3.zero;if(value.kind==PartKind.Fin)FitFinCollider(box);
            if(value.kind==PartKind.Nose||value.kind==PartKind.Nozzle)FitLooseCollider();
            if(value.kind==PartKind.Weight){var bounds=WorkshopArt.VisualBounds(visual.gameObject);box.size=bounds.size;box.center=transform.InverseTransformPoint(bounds.center);}
        }
        void FitFinCollider(BoxCollider box)
        {
            // Variants have different prefab scales; keep the whole corrected fin grabbable.
            FitLooseCollider();
            box.size=Vector3.Max(box.size+Vector3.one*.006f,new Vector3(.008f,.008f,.03f));
        }
        public void FitLooseCollider()
        {
            bool found=false;var bounds=new Bounds();
            foreach(var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh||filter.name=="Selected silhouette")continue;var mesh=filter.sharedMesh.bounds;
                for(int i=0;i<8;i++)
                {
                    var corner=mesh.center+Vector3.Scale(mesh.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var local=transform.InverseTransformPoint(filter.transform.TransformPoint(corner));if(!found){bounds=new Bounds(local,Vector3.zero);found=true;}else bounds.Encapsulate(local);
                }
            }
            if(found){var box=GetComponent<BoxCollider>();box.center=bounds.center;box.size=Vector3.Max(bounds.size,Vector3.one*.008f);}
        }
    }
}
