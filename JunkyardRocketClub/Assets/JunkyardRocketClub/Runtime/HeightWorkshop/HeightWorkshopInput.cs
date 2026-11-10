using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch=UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

namespace JunkyardRocketClub
{
    // Screen input is an adapter only. All edits go through the same workshop commands.
    public sealed class HeightWorkshopInput:MonoBehaviour
    {
        HeightWorkshop owner;Camera view;WorkshopPart fin;Vector2 start;
        int pointer=int.MinValue;bool blocked,orbit,touchEnabled;float initialY,pointerY,span,yaw,pitch=9,distance=1,lastAspect;Vector3 lastSize;Rect lastArea;bool editingFin,lastFriendFraming;Vector2 down;Vector2Int lastViewport;
        public void Setup(HeightWorkshop workshop)
        {
            owner=workshop;view=owner.session.rig.view;
            if(owner.session.rig.touch){EnhancedTouchSupport.Enable();touchEnabled=true;}
        }
        bool CanNavigate=>owner&&!owner.session.rig.NativeOrigin&&owner.session.phase==SessionPhase.Build&&!owner.session.IsTransferring&&(!owner.Friends||!owner.Friends.Active||owner.Friends.AssemblySurface);
        public bool PointerDown(int id,Vector2 position)
        {
            if(pointer!=int.MinValue||!CanNavigate)return false;
            blocked=owner.UI.BlocksPointer(position);if(blocked)return false;
            pointer=id;start=down=position;orbit=true;
            if(owner.CanAssemble&&Physics.Raycast(view.ScreenPointToRay(position),out var hit,12,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide))
            {
                var part=hit.collider.GetComponentInParent<WorkshopPart>();
                if(part&&part.attached)
                {
                    orbit=false;
                    var seam=part==owner.session.bottle&&owner.session.reinforced?part.transform.Find("Reinforced seam"):null;
                    if(seam)
                    {
                        var tapeBounds=WorkshopArt.VisibleModelBounds(seam.gameObject);tapeBounds.Expand(.012f);
                        if(tapeBounds.Contains(hit.point)){owner.UI.SelectReinforcement();return true;}
                    }
                    owner.SelectPart(part);
                    if(part.definition.kind==PartKind.Fin)
                    {fin=part;initialY=part.assemblyPosition.y;pointerY=hit.point.y;}
                }
            }
            return true;
        }
        public void PointerMove(int id,Vector2 position)
        {
            if(pointer!=id||!CanNavigate)return;
            if(fin&&owner.CanAssemble)
            {
                if(!editingFin){if(Vector2.Distance(position,down)<10)return;editingFin=true;owner.session.BeginHeightAssemblyBatch();}
                var ray=view.ScreenPointToRay(position);var plane=new Plane(view.transform.forward,fin.transform.position);
                if(plane.Raycast(ray,out float d))
                {float y=initialY+ray.GetPoint(d).y-pointerY;if(owner.Build.OwnsPart(fin))owner.Build.MoveNode(owner.Build.PartId(fin),Vector3.up*(y-fin.assemblyPosition.y));else owner.ArrangeFins(y);}
            }
            else if(orbit)
            {
                var delta=position-start;yaw=Mathf.Clamp(yaw-delta.x*.12f,-60,60);pitch=Mathf.Clamp(pitch+delta.y*.08f,0,55);Reframe();
            }
            start=position;
        }
        public void PointerUp(int id)
        {if(pointer!=id)return;if(editingFin)owner.session.EndHeightAssemblyBatch();editingFin=false;fin=null;pointer=int.MinValue;orbit=blocked=false;}
        public void Zoom(float ratio)
        {if(!CanNavigate||!float.IsFinite(ratio)||ratio<=0)return;distance=Mathf.Clamp(distance/ratio,.65f,2.8f);Reframe();}
        public void ResetView(){yaw=0;pitch=9;distance=1;Reframe();}
        void Reframe()
        {
            if(!view||!owner.UI||owner.session.rig.NativeOrigin)return;
            var bounds=owner.session.bottle?WorkshopArt.VisibleModelBounds(owner.session.bottle.gameObject):new Bounds(owner.session.buildPosition,Vector3.one*.3f);
            if(owner.Friends&&owner.Friends.Active&&owner.session.bottle)
            {
                var local=owner.Build.LocalBounds();var bottle=owner.session.bottle.transform;
                bounds=new Bounds(bottle.TransformPoint(local.center),Vector3.zero);
                for(int i=0;i<8;i++)bounds.Encapsulate(bottle.TransformPoint(local.center+Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            }
            var pivot=bounds.center;
            var area=owner.UI.BenchArea;view.fieldOfView=40;
            float tangent=Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
            float depth=Mathf.Max(.58f,Mathf.Max(bounds.size.y/(2*tangent*area.height),Mathf.Max(bounds.size.x,bounds.size.z)/(2*tangent*view.aspect*area.width))*(owner.Friends&&owner.Friends.Active?1.30f:owner.session.rig.touch?1.24f:1.12f))*distance;
            var rotation=Quaternion.Euler(pitch,yaw,0);var position=pivot+rotation*Vector3.back*depth;
            position-=rotation*new Vector3((area.center.x-.5f)*2*depth*tangent*view.aspect,(area.center.y-.5f)*2*depth*tangent,0);
            view.transform.SetPositionAndRotation(position,rotation);lastArea=area;lastAspect=view.aspect;
        }
        void LateUpdate()
        {
            if(!CanNavigate)return;bool friend=owner.Friends&&owner.Friends.Active;var size=owner.Build.LocalBounds().size;
            if(friend!=lastFriendFraming){lastFriendFraming=friend;Reframe();}
            if((size-lastSize).sqrMagnitude>.00001f||lastArea!=owner.UI.BenchArea||!Mathf.Approximately(lastAspect,view.aspect)){lastSize=size;Reframe();}
        }
        void Update()
        {
            var viewport=new Vector2Int(Screen.width,Screen.height);
            if(lastViewport!=viewport){lastViewport=viewport;Cancel();span=0;owner.UI.CancelMaterialGesture();}
            if(!CanNavigate){Cancel();return;}
            if(touchEnabled)
            {
                var touches=Touch.activeTouches;
                if(touches.Count>=2)
                {
                    Cancel();float next=Vector2.Distance(touches[0].screenPosition,touches[1].screenPosition);
                    if(span>10&&!owner.UI.BlocksPointer(touches[0].screenPosition)&&!owner.UI.BlocksPointer(touches[1].screenPosition))Zoom(next/span);
                    span=next;return;
                }
                span=0;
                foreach(var t in touches)
                {
                    if(t.phase==TouchPhase.Began)PointerDown(t.touchId,t.screenPosition);
                    else if(t.phase==TouchPhase.Moved)PointerMove(t.touchId,t.screenPosition);
                    else if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled){PointerUp(t.touchId);if(t.phase==TouchPhase.Canceled)owner.UI.CancelMaterialGesture();}
                }
            }
            // Mouse also supports the editor's touch preview; UI Toolkit owns button activation.
            var mouse=Mouse.current;if(mouse==null)return;var position=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame)PointerDown(-1,position);
            else if(mouse.leftButton.isPressed)PointerMove(-1,position);
            if(mouse.leftButton.wasReleasedThisFrame)PointerUp(-1);
            if(Mathf.Abs(mouse.scroll.ReadValue().y)>.1f&&!owner.UI.BlocksPointer(position))Zoom(Mathf.Exp(mouse.scroll.ReadValue().y*.001f));
        }
        void Cancel(){if(pointer!=int.MinValue)PointerUp(pointer);}
        void OnApplicationFocus(bool focused){if(!focused)Cancel();}
        void OnApplicationPause(bool paused){if(paused)Cancel();}
        void OnDisable(){Cancel();if(touchEnabled){EnhancedTouchSupport.Disable();touchEnabled=false;}}
    }
}
