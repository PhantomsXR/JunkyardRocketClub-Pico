using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using System.Collections.Generic;

namespace JunkyardRocketClub
{
    public sealed class WorkshopRig : MonoBehaviour
    {
        public Camera view;
        public HeightWorkshop heightWorkshop;
        public WorkshopHand left,right;
        public bool desktop;
        public bool touch;
        float yaw,pitch;
        float seatLift;
        Material fadeMaterial;
        bool teleporting;
        public XROrigin NativeOrigin {get;private set;}
        public Transform NativeLeft {get;private set;}
        public Transform NativeRight {get;private set;}
        public Transform NativeLeftHand {get;private set;}
        public Transform NativeRightHand {get;private set;}
        public XRLocalHandPresentation NativePresentation {get;private set;}
        readonly List<XRHandSubsystem> handSubsystems=new List<XRHandSubsystem>();
        public bool IsInteractorTracked(Transform source)
        {
            if(NativePresentation&&NativeOrigin&&source&&source.IsChildOf(NativeOrigin.transform))return NativePresentation.IsTracked(source);
            if(desktop)return true;
            // The Editor's isolated validation interactor is not a tracked rig hand.
            if(Simulated&&(!NativeOrigin||!source.IsChildOf(NativeOrigin.transform)))return true;
            bool leftHand=NativeLeftHand&&source.IsChildOf(NativeLeftHand),rightHand=NativeRightHand&&source.IsChildOf(NativeRightHand);
            if(leftHand||rightHand)
            {SubsystemManager.GetSubsystems(handSubsystems);return handSubsystems.Exists(s=>s.running&&(leftHand?s.leftHand.isTracked:s.rightHand.isTracked));}
            var node=NativeLeft&&source.IsChildOf(NativeLeft)?XRNode.LeftHand:XRNode.RightHand;
            return InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked,out bool tracked)&&tracked;
        }
        public bool Simulated {get;private set;}
        public void SetupNative(XROrigin origin,bool simulated=false)
        {
            Simulated=simulated;NativeOrigin=origin;view=origin.Camera;
            gameObject.AddComponent<XRInteractionManager>();
            // XROrigin owns tracking mode/height; preserve its authored configuration.
            NativeLeft=origin.transform.Find("Camera Offset/Left Controller");NativeRight=origin.transform.Find("Camera Offset/Right Controller");
            var modality=origin.GetComponent<XRInputModalityManager>();
            if(modality&&modality.leftController)NativeLeft=modality.leftController.transform;
            if(modality&&modality.rightController)NativeRight=modality.rightController.transform;
            NativeLeftHand=modality&&modality.leftHand?modality.leftHand.transform:null;NativeRightHand=modality&&modality.rightHand?modality.rightHand.transform:null;
            // Tabletop keeps the tracking space stationary. Prefab interactors and actions stay intact.
            var locomotion=origin.transform.Find("Locomotion");if(locomotion)locomotion.gameObject.SetActive(false);
            var capsule=origin.GetComponent<CharacterController>();if(capsule)capsule.enabled=false;
            touch=false;desktop=!WorkshopPlatform.WantsXR&&!simulated;
            // The SDK owns authored component enablement. Tracking policy gates
            // untracked sources and restores them when tracking arrives; a desktop
            // fallback must not permanently disable a cold-starting XR rig.
            NativePresentation=gameObject.AddComponent<XRLocalHandPresentation>();NativePresentation.Setup(this);
        }
        public void Setup()
        {
            gameObject.AddComponent<XRInteractionManager>();
            var origin=gameObject.AddComponent<XROrigin>();
            var offset=new GameObject("Tracking space");offset.transform.SetParent(transform,false);
            var cameraGo=new GameObject("XR Camera");cameraGo.tag="MainCamera";cameraGo.transform.SetParent(offset.transform,false);
            view=cameraGo.AddComponent<Camera>();view.nearClipPlane=.05f;view.farClipPlane=500f;
            view.clearFlags=CameraClearFlags.Skybox;cameraGo.AddComponent<AudioListener>();
            origin.Camera=view;origin.CameraFloorOffsetObject=offset;origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Floor;
            var driver=cameraGo.AddComponent<TrackedPoseDriver>();
            driver.positionInput=new InputActionProperty(new InputAction("Head position",InputActionType.Value,"<XRHMD>/centerEyePosition",expectedControlType:"Vector3"));
            driver.rotationInput=new InputActionProperty(new InputAction("Head rotation",InputActionType.Value,"<XRHMD>/centerEyeRotation",expectedControlType:"Quaternion"));
            driver.trackingStateInput=new InputActionProperty(new InputAction("Head tracking",InputActionType.Value,"<XRHMD>/trackingState",expectedControlType:"Integer"));
            left=CreateHand(offset.transform,true);right=CreateHand(offset.transform,false);
            var fade=WorkshopArt.Shape("Comfort teleport fade",PrimitiveType.Quad,view.transform,new Vector3(0,0,.055f),new Vector3(.3f,.3f,1),WorkshopArt.CreamMat);
            fadeMaterial=new Material(WorkshopAssets.Get<Material>("Materials/Fade"));fade.GetComponent<Renderer>().sharedMaterial=fadeMaterial;
            touch=WorkshopPlatform.TouchControls;desktop=!touch&&!WorkshopPlatform.WantsXR;
            if(desktop||touch)
            {
                driver.enabled=false;view.transform.localPosition=new Vector3(0,1.70f,0);
                transform.position=new Vector3(0,0,-1.25f);pitch=14;view.fieldOfView=74;view.transform.localRotation=Quaternion.Euler(pitch,0,0);
                if(desktop){var previews=view.gameObject.AddComponent<WorkshopDesktopGloves>();previews.Setup();}
                left.gameObject.SetActive(false);right.gameObject.SetActive(false);
            }
        }
        WorkshopHand CreateHand(Transform parent,bool isLeft)
        {
            var go=new GameObject(isLeft?"Left hand":"Right hand");go.SetActive(false);go.transform.SetParent(parent,false);
            var hand=go.AddComponent<WorkshopHand>();hand.Setup(isLeft);go.SetActive(true);return hand;
        }
        WorkshopMovablePanel pressedPanel;
        WorkshopPart pressedPart;WorkshopLiquidContainer pressedCan;Vector2 pressPoint;bool dragging;float dragDistance;
        void Update()
        {
            if(heightWorkshop||!desktop || !view || Keyboard.current==null) return;
            if(heightWorkshop&&heightWorkshop.FlightCamera&&heightWorkshop.FlightCamera.Active)return;
            var mouse=Mouse.current;var keyboard=Keyboard.current;
            if(mouse!=null&&mouse.rightButton.isPressed)
            {
                var delta=mouse.delta.ReadValue();yaw+=delta.x*.12f;pitch=Mathf.Clamp(pitch-delta.y*.12f,-70,75);
                view.transform.localRotation=Quaternion.Euler(pitch,yaw,0);
            }
            var direction=Vector3.zero;
            if(keyboard.wKey.isPressed)direction+=Vector3.forward;if(keyboard.sKey.isPressed)direction+=Vector3.back;
            if(keyboard.aKey.isPressed)direction+=Vector3.left;if(keyboard.dKey.isPressed)direction+=Vector3.right;
            transform.position+=Quaternion.Euler(0,yaw,0)*direction*Time.deltaTime*1.5f;
            if(mouse==null)return;
            if(heightWorkshop&&HeightPointer(mouse))return;
            var ray=view.ScreenPointToRay(mouse.position.ReadValue());
            var assembly=FindAnyObjectByType<WorkshopAssemblyInspection>();
            if(assembly&&assembly.HasPointerCapture)
            {if(mouse.leftButton.isPressed)assembly.PointerMove(ray,-1);if(mouse.leftButton.wasReleasedThisFrame)assembly.PointerUp(ray,-1);return;}
            if(assembly&&assembly.BlocksRay(ray))
            {if(mouse.leftButton.wasPressedThisFrame)assembly.PointerDown(ray,-1);if(Mathf.Abs(mouse.scroll.ReadValue().y)>.1f)assembly.Panel.ScrollAtRay(ray,new Vector2(0,-mouse.scroll.ReadValue().y*.5f));return;}
            if(assembly&&mouse.leftButton.wasPressedThisFrame&&assembly.PointerDown(ray,-1))return;
            if(pressedPanel&&mouse.leftButton.isPressed)pressedPanel.transform.position=ray.GetPoint(dragDistance);
            if(pressedPart&&mouse.leftButton.isPressed)
            {
                if(!dragging&&Vector2.Distance(pressPoint,mouse.position.ReadValue())>8&&pressedPart.session.CanEdit&&!pressedPart.attached)
                {
                    dragging=true;if(pressedPart.attached&&pressedPart.definition.kind!=PartKind.Bottle)pressedPart.session.Detach(pressedPart);
                    pressedPart.desktopHeld=true;pressedPart.body.isKinematic=true;pressedPart.body.useGravity=false;pressedPart.body.detectCollisions=false;
                }
                if(dragging)
                {
                    dragDistance=Mathf.Clamp(dragDistance+mouse.scroll.ReadValue().y*.001f,.35f,3.0f);
                    var position=ray.GetPoint(dragDistance);pressedPart.body.position=position;pressedPart.transform.position=position;
                    float turn=(keyboard.eKey.isPressed?1:0)-(keyboard.qKey.isPressed?1:0);
                    pressedPart.transform.Rotate(view.transform.forward,turn*Time.deltaTime*60,Space.World);pressedPart.body.rotation=pressedPart.transform.rotation;
                    pressedPart.session.Preview(pressedPart);pressedPart.PointerHover();
                }
            }
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                if(pressedPanel){pressedPanel.EndDrag();pressedPanel=null;}
                if(pressedPart)
                {
                    pressedPart.desktopHeld=false;pressedPart.body.detectCollisions=true;
                    if(dragging){if(!pressedPart.session.TryInstall(pressedPart,pressedPart.attached&&pressedPart.definition.kind==PartKind.Bottle)){pressedPart.body.isKinematic=false;pressedPart.body.useGravity=true;}}
                    else pressedPart.DesktopToggle();
                }
                else if(pressedCan)pressedCan.DesktopPour();
                pressedPart=null;pressedCan=null;dragging=false;
            }
            if(!Physics.Raycast(ray,out var hit,12f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))return;
            var screen=hit.collider.GetComponentInParent<WorkshopScreenInput>();
            if(screen){screen.HoverHit(hit);if(mouse.leftButton.wasPressedThisFrame)screen.PressHit(hit);return;}
            var button=hit.collider.GetComponentInParent<WorkshopButton>();var part=hit.collider.GetComponentInParent<WorkshopPart>();
            var pump=hit.collider.GetComponentInParent<WorkshopPump>();
            var item=hit.collider.GetComponentInParent<WorkshopDisplayItem>();var can=hit.collider.GetComponentInParent<WorkshopLiquidContainer>();
            if(button)button.Hover();else if(part&&part.session.CanEdit)part.PointerHover();else if(item)item.Hover();else if(can)can.Hover();
            if(mouse.leftButton.wasPressedThisFrame)
            {
                var panel=hit.collider.GetComponent<WorkshopMovablePanel>();if(panel){pressedPanel=panel;dragDistance=Vector3.Dot(panel.transform.position-ray.origin,ray.direction);panel.BeginDrag();return;}
                var powerProp=hit.collider.GetComponentInParent<HeightPowerProp>();
                if(powerProp)powerProp.Use();else if(button)button.Press(null);else if(item)item.Take();else if(pump)pump.Use();
                else if(part){pressedPart=part;pressPoint=mouse.position.ReadValue();dragDistance=Vector3.Dot(part.transform.position-ray.origin,ray.direction);}
                else if(can)pressedCan=can;
            }
        }

        WorkshopPart heightFin;float finStartY,finPointerY;
        bool HeightPointer(Mouse mouse)
        {
            var ray=view.ScreenPointToRay(mouse.position.ReadValue());
            if(heightFin)
            {
                var plane=new Plane(view.transform.forward,heightFin.transform.position);
                if(plane.Raycast(ray,out float d)&&heightWorkshop.CanAssemble)heightWorkshop.ArrangeFins(finStartY+ray.GetPoint(d).y-finPointerY);
                if(mouse.leftButton.wasReleasedThisFrame){heightFin=null;heightWorkshop.session.SaveBlueprint();}return true;
            }
            if(heightWorkshop.UI.BlocksPointer(mouse.position.ReadValue()))return true;
            if(mouse.leftButton.wasPressedThisFrame&&heightWorkshop.CanAssemble&&Physics.Raycast(ray,out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                var p=hit.collider.GetComponentInParent<WorkshopPart>();
                if(p&&p.attached&&p.definition.kind==PartKind.Fin){heightFin=p;finStartY=p.assemblyPosition.y;finPointerY=hit.point.y;heightWorkshop.session.BeginDesignEdit();heightWorkshop.SelectPart(p);return true;}
            }
            return false;
        }
        public void Teleport(Vector3 destination)
        {
            if(heightWorkshop&&heightWorkshop.session.Tabletop)return;
            if(teleporting)return;
            StartCoroutine(TeleportFade(destination));
        }
        System.Collections.IEnumerator TeleportFade(Vector3 destination)
        {
            teleporting=true;
            for(float t=0;t<.08f;t+=Time.unscaledDeltaTime){fadeMaterial.color=new Color(0,0,0,t/.08f);yield return null;}
            fadeMaterial.color=Color.black;
            var horizontalHead=view.transform.position-transform.position;horizontalHead.y=0;
            transform.position=destination+Vector3.up*seatLift-horizontalHead;
            for(float t=0;t<.08f;t+=Time.unscaledDeltaTime){fadeMaterial.color=new Color(0,0,0,1-t/.08f);yield return null;}
            fadeMaterial.color=new Color(0,0,0,0);teleporting=false;
        }
        public void SetSeatLift(float value){transform.position+=Vector3.up*(value-seatLift);seatLift=value;}
    }

    [DefaultExecutionOrder(-100)]
    public sealed class WorkshopHand : MonoBehaviour
    {
        public XRNode node;
        public bool tracked;
        public bool triggerHeld;
        public XRDirectInteractor direct;
        public XRRayInteractor distanceGrab;
        InputAction position,rotation,tracking,grip,trigger,thumb;
        LineRenderer laser;MeshRenderer[] gloveRenderers;
        bool wasTrigger;
        float nextTurn;
        bool turnLatched;
        WorkshopAssemblyInspection assembly;
        public void Setup(bool left)
        {
            node=left?XRNode.LeftHand:XRNode.RightHand;
            var binding=left?"<XRController>{LeftHand}":"<XRController>{RightHand}";
            position=new InputAction("Hand position",InputActionType.Value,binding+"/devicePosition",expectedControlType:"Vector3");
            rotation=new InputAction("Hand rotation",InputActionType.Value,binding+"/deviceRotation",expectedControlType:"Quaternion");
            tracking=new InputAction("Hand tracked",InputActionType.Button,binding+"/isTracked");
            grip=new InputAction("Grab",InputActionType.Button,binding+"/gripPressed");
            trigger=new InputAction("Use",InputActionType.Button,binding+"/triggerPressed");
            thumb=new InputAction("Turn",InputActionType.Value,binding+"/primary2DAxis",expectedControlType:"Vector2");
            var collider=gameObject.AddComponent<SphereCollider>();collider.isTrigger=true;collider.radius=.075f;
            var rb=gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            direct=gameObject.AddComponent<XRDirectInteractor>();direct.physicsTriggerInteraction=QueryTriggerInteraction.Collide;
            direct.selectInput=new XRInputButtonReader("Grab",null,false,XRInputButtonReader.InputSourceMode.InputAction){inputActionPerformed=grip};
            direct.activateInput=new XRInputButtonReader("Use",null,false,XRInputButtonReader.InputSourceMode.InputAction){inputActionPerformed=trigger};
            var rayGo=new GameObject("Short reach grab ray");rayGo.transform.SetParent(transform,false);
            distanceGrab=rayGo.AddComponent<XRRayInteractor>();distanceGrab.maxRaycastDistance=8f;distanceGrab.raycastTriggerInteraction=QueryTriggerInteraction.Collide;distanceGrab.useForceGrab=true;distanceGrab.enableUIInteraction=true;
            distanceGrab.uiPressInput=new XRInputButtonReader("UI Press",null,false,XRInputButtonReader.InputSourceMode.InputAction){inputActionPerformed=trigger};
            distanceGrab.selectInput=new XRInputButtonReader("Distance grab",null,false,XRInputButtonReader.InputSourceMode.InputAction){inputActionPerformed=grip};
            var group=gameObject.AddComponent<XRInteractionGroup>();group.AddGroupMember(direct);group.AddGroupMember(distanceGrab);
            if(WorkshopAssets.Active.glovePrefab){var glove=Instantiate(WorkshopAssets.Active.glovePrefab,transform);glove.name="Controller glove";glove.transform.localScale=new Vector3(left?-1:1,1,1);}
            gloveRenderers=GetComponentsInChildren<MeshRenderer>();
            laser=WorkshopArt.Line("Menu pointer",transform,new[]{Vector3.zero,Vector3.forward*3},WorkshopArt.Teal,.004f);
        }
        void OnEnable(){ position?.Enable();rotation?.Enable();tracking?.Enable();grip?.Enable();trigger?.Enable();thumb?.Enable();wasTrigger=false; }
        void OnDisable(){if(assembly)assembly.CancelPointer(node==XRNode.LeftHand?-21:-22);position?.Disable();rotation?.Disable();tracking?.Disable();grip?.Disable();trigger?.Disable();thumb?.Disable();triggerHeld=false;tracked=false;}
        void OnDestroy(){position?.Dispose();rotation?.Dispose();tracking?.Dispose();grip?.Dispose();trigger?.Dispose();thumb?.Dispose();}
        void Update()
        {
            if(position==null)return;
            tracked=tracking.IsPressed();foreach(var renderer in gloveRenderers)renderer.enabled=tracked;direct.enabled=tracked;distanceGrab.enabled=tracked;
            if(!tracked){if(assembly)assembly.CancelPointer(node==XRNode.LeftHand?-21:-22);triggerHeld=false;wasTrigger=true;laser.enabled=false;return;}
            transform.localPosition=position.ReadValue<Vector3>();transform.localRotation=rotation.ReadValue<Quaternion>();
            triggerHeld=trigger.IsPressed();laser.enabled=!direct.hasSelection&&!distanceGrab.hasSelection;
            if(!assembly)assembly=FindAnyObjectByType<WorkshopAssemblyInspection>();
            var pointerRay=new Ray(transform.position,transform.forward);bool assemblyInput=false;
            if(assembly&&assembly.IsOpen)
            {
                if(triggerHeld&&!wasTrigger)assemblyInput=assembly.PointerDown(pointerRay,(node==XRNode.LeftHand?-21:-22));
                if(assembly.HasPointerCapture){assemblyInput=true;if(triggerHeld)assembly.PointerMove(pointerRay,(node==XRNode.LeftHand?-21:-22));if(!triggerHeld&&wasTrigger)assembly.PointerUp(pointerRay,(node==XRNode.LeftHand?-21:-22));}
                if(assembly.BlocksRay(pointerRay))assemblyInput=true;
            }
            var heightClub=GetComponentInParent<WorkshopRig>().heightWorkshop;float uiDistance=3;
            if(heightClub&&!direct.hasSelection&&!distanceGrab.hasSelection&&heightClub.UI.RayInput(pointerRay,triggerHeld&&!wasTrigger,out uiDistance))assemblyInput=true;
            var length=assemblyInput&&heightClub?uiDistance:3f;
            if(!assemblyInput&&!direct.hasSelection&&!distanceGrab.hasSelection && Physics.Raycast(transform.position,transform.forward,out var hit,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                length=hit.distance;
                var part=hit.collider.GetComponentInParent<WorkshopPart>();if(part&&(part.attached||part.workbenchLoose)&&triggerHeld&&!wasTrigger&&!assemblyInput)part.session.inspection?.Activate(part);
                var button=hit.collider.GetComponentInParent<WorkshopButton>();
                if(button){button.Hover();if(triggerHeld&&!wasTrigger)button.Press(node);}
                var screen=hit.collider.GetComponentInParent<WorkshopScreenInput>();if(screen){screen.HoverHit(hit);if(triggerHeld&&!wasTrigger)screen.PressHit(hit);}
                var pump=hit.collider.GetComponentInParent<WorkshopPump>();if(pump&&triggerHeld&&!wasTrigger)pump.Use(node);
                var powerProp=hit.collider.GetComponentInParent<HeightPowerProp>();if(powerProp&&triggerHeld&&!wasTrigger)powerProp.Use();
                var can=hit.collider.GetComponentInParent<WorkshopLiquidContainer>();if(can)can.Hover();
                var stock=hit.collider.GetComponentInParent<WorkshopDisplayItem>();if(stock){stock.Hover();if(triggerHeld&&!wasTrigger)stock.Take();}
            }
            laser.SetPosition(1,Vector3.forward*length);
            wasTrigger=triggerHeld;
            if(Mathf.Abs(thumb.ReadValue<Vector2>().x)<.35f)turnLatched=false;
            if(node==XRNode.RightHand && !turnLatched && Mathf.Abs(thumb.ReadValue<Vector2>().x)>.75f && Time.unscaledTime>nextTurn)
            {
                var rig=GetComponentInParent<WorkshopRig>();
                rig.transform.RotateAround(rig.view.transform.position,Vector3.up,Mathf.Sign(thumb.ReadValue<Vector2>().x)*30f);
                nextTurn=Time.unscaledTime+.4f;turnLatched=true;
            }
        }
    }
}
