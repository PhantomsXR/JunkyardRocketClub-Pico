using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch=UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase=UnityEngine.InputSystem.TouchPhase;
namespace JunkyardRocketClub
{
    public enum PhoneView { Workbench, Supplies, Terminal, Flight, Overview, Inspection, Handbook }
    [DefaultExecutionOrder(120)]
    public sealed class WorkshopMobileController:MonoBehaviour
    {
        public WorkshopSession session {get;private set;}
        public WorkshopFlow flow {get;private set;}
        public WorkshopMobileUI hud {get;private set;}
        public PhoneView CurrentView {get;private set;}=PhoneView.Workbench;
        public int PointerId=>pointerId;
        public bool Dragging=>session&&session.TouchDragging;
        public float Zoom=>zoom;
        Camera cameraView;int navigationId=int.MinValue;int pointerId=int.MinValue;Vector2 start,last;bool moved,multi,enabledTouch;
        float previousPinch,yaw,pitch=22,distance=1.65f,zoom=1;
        float inspectionClearance,nextClearanceCheck;
        float resultViewAt;
        Transform materialSource;float materialSide=1,materialFitAt;bool materialFlipped;
        PhoneView materialBaseView=PhoneView.Workbench;
        public bool NeedsWorkbenchView=>materialBaseView!=PhoneView.Workbench&&materialBaseView!=PhoneView.Inspection;
        Vector3 pivot;Plane dragPlane;
        WorkshopPart part;WorkshopDisplayItem stock;WorkshopLiquidContainer can;WorkshopButton key;
        WorkshopScreenInput screen;WorkshopPump pump;RaycastHit downHit;SessionPhase previousPhase;
        WorkshopChecklist handbook;WorkshopPartCard card;float pressedAt;bool inspectedPress,assemblyPress;
        public RocketPartDefinition InspectedDefinition=>session.shop.inspector&&session.shop.inspector.gameObject.activeSelf?session.shop.inspector.definition:null;
        public void Setup(WorkshopSession owner,WorkshopFlow workshop)
        {
            session=owner;flow=workshop;cameraView=owner.rig.view;cameraView.fieldOfView=58;
            var ui=new GameObject("Phone contextual navigation");ui.transform.SetParent(transform,false);hud=ui.AddComponent<WorkshopMobileUI>();hud.Setup(this);
            foreach(var b in new[]{flow.primary,flow.undoButton,flow.resetButton})if(b)b.gameObject.SetActive(true);
            var book=FindAnyObjectByType<WorkshopChecklist>();if(book){var surface=book.gameObject.AddComponent<BoxCollider>();surface.size=new Vector3(.30f,.35f,.012f);surface.isTrigger=true;}
            SetView(PhoneView.Workbench,true);previousPhase=session.phase;
        }
        void OnEnable(){EnhancedTouchSupport.Enable();enabledTouch=true;}
        void OnDisable(){CancelPointer();if(enabledTouch){EnhancedTouchSupport.Disable();enabledTouch=false;}}
        void OnApplicationPause(bool paused){if(paused)CancelPointer();}
        void OnApplicationFocus(bool focused){if(!focused)CancelPointer();}
        public void SetView(PhoneView view,bool immediate=false)
        {
            CancelPointer();CurrentView=view;zoom=1;
            if(view!=PhoneView.Inspection&&session.inspection)session.inspection.Close();
            if(view!=PhoneView.Inspection)CloseInspection();
            switch(view)
            {
                case PhoneView.Workbench:pivot=new Vector3(-.12f,1.36f,.16f);yaw=0;pitch=15;distance=2.15f;break;
                case PhoneView.Supplies:pivot=new Vector3(-1.30f,1.46f,.65f);yaw=-12;pitch=8;distance=1.65f;break;
                case PhoneView.Terminal:pivot=flow.dashboard.GetComponent<WorkshopCRT>().screen.transform.position; yaw=-13;pitch=0;distance=.90f;break;
                case PhoneView.Handbook:pivot=FindAnyObjectByType<WorkshopChecklist>().transform.position;yaw=0;pitch=58;distance=.62f;break;
                case PhoneView.Inspection:break;
                case PhoneView.Flight:pivot=session.launchPosition;yaw=-28;pitch=10;distance=3.25f;break;
                default:pivot=new Vector3(0,1.3f,2.1f);yaw=0;pitch=15;distance=4.5f;break;
            }
            if(immediate)MoveCamera(1);
        }
        public void CloseInspection(){if(session&&session.shop){session.shop.inspectorMotion?.SetPinned(false);session.shop.DismissInspector();}}
        public void Inspect(RocketPartDefinition definition,Transform source)
        {
            if(!definition||!source)return;
            var actual=source.GetComponent<WorkshopPart>();if(actual&&session.bottle&&(actual.attached||actual.workbenchLoose)&&session.inspection){session.inspection.Activate(actual);return;}
            if(CurrentView!=PhoneView.Inspection)materialBaseView=CurrentView;
            materialSource=null;session.shop.inspector.transform.localScale=Vector3.one*.8f;
            CurrentView=PhoneView.Inspection;session.shop.Inspect(definition,source,true);session.shop.inspectorMotion.SetPinned(true);
        }
        public void EnterAssemblyInspection()
        {
            bool enterFromElsewhere=CurrentView!=PhoneView.Workbench&&CurrentView!=PhoneView.Inspection;
            CancelPointer();CurrentView=PhoneView.Inspection;CloseInspection();
            inspectionClearance=0;nextClearanceCheck=0;
            if(enterFromElsewhere){pivot=new Vector3(-.12f,1.36f,.16f);yaw=0;pitch=15;distance=2.15f;zoom=1;}
            // Selecting, installing and adjusting share the player's current view.
        }
        public void CloseMaterialInfo()
        {
            if(session.shop.inspector.liquidDefinition){SetView(PhoneView.Workbench);return;}
            CancelPointer();CloseInspection();CurrentView=session.inspection&&session.inspection.IsOpen?PhoneView.Inspection:materialBaseView;
        }
        public void InstalledFromMaterial(WorkshopPart piece)
        {
            if(NeedsWorkbenchView)SetView(PhoneView.Workbench);else CloseMaterialInfo();
            materialBaseView=PhoneView.Workbench;
            if(piece&&piece.definition.kind!=PartKind.Bottle&&session.bottle){if(!session.inspection.IsOpen)session.inspection.Open();session.inspection.Select(piece);}
        }
        void ComposeInspection(Transform source)
        {
            materialBaseView=PhoneView.Workbench;
            materialSource=source;materialSide=1;materialFlipped=false;materialFitAt=Time.unscaledTime+.18f;
            inspectionClearance=0;nextClearanceCheck=materialFitAt;
            var panel=session.shop.inspector;var motion=session.shop.inspectorMotion;motion.SetPinned(true);
            // A scene-owned material docket beside the object, with its own camera composition.
            panel.transform.position=source.position+new Vector3(.43f,.10f,-.03f);
            panel.transform.rotation=Quaternion.Euler(8,0,0);panel.transform.localScale=Vector3.one*.80f;
            pivot=new Vector3(source.position.x+.24f,Mathf.Max(1.32f,source.position.y+.08f),source.position.z);yaw=0;pitch=8;distance=1.12f;zoom=1;
            panel.Refresh();
        }
        public void TakeInspected()
        {
            var panel=session.shop.inspector;
            if(panel.liquidDefinition){var source=session.shop.inspectorMotion.target.GetComponent<WorkshopLiquidContainer>();if(source)source.DesktopPour();}
            else if(panel.definition){var piece=session.shop.InstallDefinition(panel.definition);if(piece)InstalledFromMaterial(piece);return;}
            SetView(PhoneView.Workbench);
        }
        public void ZoomBy(float ratio){if(float.IsFinite(ratio)&&ratio>0)zoom=Mathf.Clamp(zoom/ratio,.60f,1.85f);}
        void Update()
        {
            if(!session||session.progress==null||!hud)return;
            if(session.IsPaused){CancelPointer();return;}
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){CancelPointer();hud.ClosePanels();SetView(PhoneView.Workbench);}
            var touches=Touch.activeTouches;int live=0;Vector2 a=default,b=default;
            for(int i=0;i<touches.Count;i++)if(touches[i].phase!=Phase.Ended&&touches[i].phase!=Phase.Canceled){if(live==0)a=touches[i].screenPosition;else if(live==1)b=touches[i].screenPosition;live++;}
            if(live>=2)
            {
                if(assemblyPress||part||card||screen||key||can||pump||stock||handbook)
                {
                    for(int i=0;i<touches.Count;i++){var t=touches[i];if(t.touchId!=pointerId)continue;
                        if(t.phase==Phase.Ended)PointerUp(t.touchId,t.screenPosition);else if(t.phase==Phase.Canceled)CancelPointer();else PointerMove(t.touchId,t.screenPosition);}
                    return;
                }
                bool overHUD=hud.BlocksWorldPoint(a)||hud.BlocksWorldPoint(b);float span=Vector2.Distance(a,b);
                if(!multi){CancelPointer();multi=true;previousPinch=span;}
                else if(!overHUD&&previousPinch>10)ZoomBy(span/previousPinch);
                previousPinch=span;return;
            }
            if(multi){if(live==0)multi=false;return;}
            if(touches.Count>0)
            {
                for(int i=0;i<touches.Count;i++)
                {
                    var t=touches[i];if(t.phase==Phase.Began)PointerDown(t.touchId,t.screenPosition);
                    else if(t.phase==Phase.Moved||t.phase==Phase.Stationary)PointerMove(t.touchId,t.screenPosition);
                    else if(t.phase==Phase.Ended)PointerUp(t.touchId,t.screenPosition);
                    else if(t.phase==Phase.Canceled&&(t.touchId==pointerId||t.touchId==navigationId))CancelPointer();
                }
            }
#if UNITY_EDITOR
            else if(Mouse.current!=null)
            {
                var mouse=Mouse.current;var p=mouse.position.ReadValue();
                if(mouse.leftButton.wasPressedThisFrame)PointerDown(-1,p);
                else if(mouse.leftButton.isPressed)PointerMove(-1,p);
                if(mouse.leftButton.wasReleasedThisFrame)PointerUp(-1,p);
                if(Mathf.Abs(mouse.scroll.ReadValue().y)>.1f&&!hud.BlocksWorldPoint(p))
                {
                    var ray=cameraView.ScreenPointToRay(p);
                    if(session.inspection&&session.inspection.BlocksRay(ray))session.inspection.Panel.ScrollAtRay(ray,new Vector2(0,-mouse.scroll.ReadValue().y*.5f));
                    else if(!assemblyPress&&!card)ZoomBy(Mathf.Exp(mouse.scroll.ReadValue().y*.001f));
                }
            }
#endif
        }
        public bool PointerDown(int id,Vector2 point)
        {
            if(!session||!hud||session.IsPaused||pointerId!=int.MinValue||navigationId!=int.MinValue)return false;
            if(hud.BlocksWorldPoint(point)){navigationId=id;return false;}
            pointerId=id;start=last=point;moved=false;pressedAt=Time.unscaledTime;inspectedPress=false;
            if(session.inspection&&session.inspection.PointerDown(cameraView.ScreenPointToRay(point),id)){assemblyPress=true;return true;}
            if(CurrentView==PhoneView.Inspection&&session.shop.inspector.TryRayPoint(cameraView.ScreenPointToRay(point),out _)){card=session.shop.inspector;session.shop.inspectorMotion.PointerCaptured=true;return true;}
            // Material reading owns this view. A miss during reframing must never
            // activate a launch key, pump or stock item behind the paper.
            if(CurrentView==PhoneView.Inspection&&session.shop.inspector.gameObject.activeSelf)return true;
            var hits=Physics.RaycastAll(cameraView.ScreenPointToRay(point),20,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
            Array.Sort(hits,(x,y)=>x.distance.CompareTo(y.distance));
            foreach(var hit in hits)
            {
                var collider=hit.collider;
                part=collider.GetComponentInParent<WorkshopPart>();stock=collider.GetComponentInParent<WorkshopDisplayItem>();can=collider.GetComponentInParent<WorkshopLiquidContainer>();
                handbook=collider.GetComponentInParent<WorkshopChecklist>();key=collider.GetComponentInParent<WorkshopButton>();screen=collider.GetComponentInParent<WorkshopScreenInput>();pump=collider.GetComponentInParent<WorkshopPump>();
                if(part||stock||can||key||screen||pump||handbook){downHit=hit;break;}
                if(!collider.isTrigger)break;
            }
            if(part){dragPlane=new Plane(-cameraView.transform.forward,part.transform.position);}
            return true;
        }
        public void PointerMove(int id,Vector2 point)
        {
            if(id!=pointerId||!session)return;
            if(assemblyPress){session.inspection.PointerMove(cameraView.ScreenPointToRay(point),id);return;}
            var delta=point-last;last=point;
            if(!moved&&!inspectedPress&&part&&Time.unscaledTime-pressedAt>.45f)
            {var selected=part;inspectedPress=true;Inspect(selected.definition,selected.transform);return;}
            float threshold=18*Mathf.Max(.7f,Screen.height/540f);
            if(Vector2.Distance(start,point)>threshold)moved=true;
            if(part&&moved&&session.CanEdit&&!inspectedPress&&!(part.attached&&session.inspection))
            {
                if(!session.TouchDragging&&!session.BeginTouchDrag(part))return;
                var ray=cameraView.ScreenPointToRay(point);Vector3 position=part.transform.position;
                if(dragPlane.Raycast(ray,out float t))position=ray.GetPoint(t);
                if(session.bottle&&session.bottle!=part)
                {
                    // Ray/cylinder intersection gives real azimuth, rather than fixed attachment slots.
                    var c=session.bottle.transform.position;var o=ray.origin-c;var d=ray.direction;
                    float aa=d.x*d.x+d.z*d.z,bb=2*(o.x*d.x+o.z*d.z),cc=o.x*o.x+o.z*o.z-.095f*.095f;
                    float discriminant=bb*bb-4*aa*cc;
                    if(aa>.0001f&&discriminant>=0){float near=(-bb-Mathf.Sqrt(discriminant))/(2*aa);var onBottle=ray.GetPoint(near);if(near>0&&Mathf.Abs(onBottle.y-c.y)<session.bottle.definition.height*.5f+.12f)position=onBottle;}
                }
                part.transform.position=position;part.body.position=position;part.body.rotation=part.transform.rotation;
                session.Preview(part);
            }
            else if(moved&&!part&&!stock&&!can&&!key&&!screen&&!pump&&!card&&!handbook)
            {
                yaw=Mathf.Clamp(yaw-delta.x/Mathf.Max(1,Screen.width)*110,-65,65);
                pitch=Mathf.Clamp(pitch+delta.y/Mathf.Max(1,Screen.height)*65,-12,65);
            }
        }
        public void PointerUp(int id,Vector2 point)
        {
            if(id==navigationId){bool activate=hud.BlocksWorldPoint(point);navigationId=int.MinValue;if(activate&&!session.IsPaused)SetView(PhoneView.Workbench);return;}
            if(id!=pointerId)return;
            if(assemblyPress){session.inspection.PointerUp(cameraView.ScreenPointToRay(point),id);ClearPointer();return;}
            if(session.TouchDragging)session.EndTouchDrag(hud.BlocksWorldPoint(point));
            else if(!moved&&!inspectedPress&&!session.IsPaused)
            {
                if(card){if(card.TryRayPoint(cameraView.ScreenPointToRay(point),out var panelPoint))card.ActivateAt(panelPoint);}
                else if(part&&!session.bottle&&!part.attached)Inspect(part.definition,part.transform);
                else if(part&&(part.attached||part.workbenchLoose)&&session.inspection)session.inspection.Activate(part);
                else if(part&&session.CanEdit&&!part.attached)Inspect(part.definition,part.transform);
                else if(part)Inspect(part.definition,part.transform);
                else if(stock)Inspect(stock.definition,stock.transform);
                else if(can){var source=can;SetView(PhoneView.Inspection);session.shop.InspectLiquid(source.definition,source.transform,true);ComposeInspection(source.transform);}
                else if(key){if(key==flow.primary)flow.Refresh();key.Press(null);}
                else if(screen){if(CurrentView!=PhoneView.Terminal)SetView(PhoneView.Terminal);else screen.PressHit(downHit);}
                else if(pump)pump.Use();
                else if(handbook)SetView(PhoneView.Handbook);
            }
            ClearPointer();
        }
        public void CancelPointer(){if(session&&session.TouchDragging)session.EndTouchDrag(true);if(session&&session.inspection)session.inspection.CancelPointer(pointerId);ClearPointer();}
        void ClearPointer(){if(session&&session.shop&&session.shop.inspectorMotion)session.shop.inspectorMotion.PointerCaptured=false;navigationId=int.MinValue;pointerId=int.MinValue;part=null;stock=null;can=null;key=null;screen=null;pump=null;card=null;handbook=null;moved=false;assemblyPress=false;}
        void LateUpdate()
        {
            if(!session||!cameraView)return;
            if(session.phase!=previousPhase)
            {
                if(session.phase==SessionPhase.Countdown)SetView(PhoneView.Flight);
                if(session.phase==SessionPhase.Flying&&CurrentView!=PhoneView.Flight)SetView(PhoneView.Flight);
                if(session.phase==SessionPhase.Build&&previousPhase!=SessionPhase.Build)SetView(PhoneView.Workbench);
                if(session.phase==SessionPhase.Result)resultViewAt=Time.unscaledTime+1.15f;previousPhase=session.phase;
            }
            if(session.phase==SessionPhase.Result&&CurrentView==PhoneView.Flight&&Time.unscaledTime>=resultViewAt)SetView(PhoneView.Terminal);
            if(CurrentView==PhoneView.Flight&&session.bottle)
                pivot=session.bottle.transform.position;
            // Flight translation must keep up with the actual rocket, including fast descent.
            // Countdown already established this offset; no camera impulses are added.
            MoveCamera(CurrentView==PhoneView.Flight&&session.phase!=SessionPhase.Countdown?1:1-Mathf.Exp(-Time.unscaledDeltaTime*8));
            if(CurrentView!=PhoneView.Inspection&&session.shop.inspector)session.shop.inspector.gameObject.SetActive(false);
        }
        void MoveCamera(float blend)
        {
            if(assemblyPress||card)return;
            float y=yaw*Mathf.Deg2Rad,p=pitch*Mathf.Deg2Rad;
            float framedDistance=distance*zoom;
            if(CurrentView==PhoneView.Inspection&&session.inspection&&session.inspection.IsOpen)
            {
                // Reserve the stable workbench view; content changes cannot drive the camera.
                framedDistance=Mathf.Max(distance*.85f,framedDistance);
            }
            else if(CurrentView==PhoneView.Inspection&&materialSource&&session.shop.inspector.gameObject.activeSelf)
            {
                var doc=session.shop.inspector.GetComponent<UnityEngine.UIElements.UIDocument>();
                var bounds=WorkshopArt.VisibleModelBounds(materialSource.gameObject);float tangent=Mathf.Tan(cameraView.fieldOfView*.5f*Mathf.Deg2Rad);
                float paperHeight=doc.worldSpaceSize.y*.8f/500,paperWidth=doc.worldSpaceSize.x*.8f/500;
                framedDistance=Mathf.Max(framedDistance,.18f+Mathf.Max(Mathf.Max(bounds.size.y,paperHeight)/(2*tangent*.72f),(bounds.size.x+paperWidth+.12f)/(2*tangent*cameraView.aspect*.82f)));
                if(!session.shop.inspectorMotion.LayoutClear&&Time.unscaledTime>=nextClearanceCheck)
                {
                    // A rack end or CRT can occupy the preferred side. Reframe once to
                    // the other side, then back off; never leave an invisible inspector.
                    if(!materialFlipped){materialFlipped=true;materialSide=-1;materialFitAt=Time.unscaledTime+.22f;}
                    else if(Time.unscaledTime>=materialFitAt)inspectionClearance=Mathf.Min(2.6f,Mathf.Max(distance,inspectionClearance+.12f));
                    nextClearanceCheck=Time.unscaledTime+.20f;
                }
                pivot=new Vector3(materialSource.position.x+materialSide*.24f,Mathf.Max(1.32f,materialSource.position.y+.08f),materialSource.position.z);
                framedDistance=Mathf.Max(framedDistance,inspectionClearance);
            }
            var offset=new Vector3(Mathf.Sin(y)*Mathf.Cos(p),Mathf.Sin(p),-Mathf.Cos(y)*Mathf.Cos(p))*framedDistance;
            cameraView.transform.position=Vector3.Lerp(cameraView.transform.position,pivot+offset,blend);
            cameraView.transform.rotation=Quaternion.Slerp(cameraView.transform.rotation,Quaternion.LookRotation(pivot-cameraView.transform.position),blend);
        }
    }
}
