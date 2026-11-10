using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub
{
    // Native uGUI pointer capture; the centre is a true raycast hole. No collider,
    // ray interaction, inertia, simulation rotation or camera movement is involved.
    public sealed class XRRocketTurntable:MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IInitializePotentialDragHandler,IBeginDragHandler,IDragHandler,IPointerEnterHandler,IPointerExitHandler
    {
        XRTabletopWorkshop table;XRTurntableGraphic graphic;int pointer=int.MinValue;float last,pending;Transform source;
        readonly HashSet<int> hovering=new HashSet<int>();
        bool wasAvailable;
        public bool IsDragging=>pointer!=int.MinValue;
        public bool Counting=>table&&table.Session.phase==SessionPhase.Countdown;
        public bool CanRotate=>table&&table.Session.bottle&&table.Assembly.Active&&(table.Session.heightWorkshop.CanAssemble||table.Session.heightWorkshop.CanAddPower)&&!table.Session.IsTransferring&&!table.Spatial.Held&&!table.Spatial.PreparationHeld&&!table.Workspace.Controller.InputBlocked&&!table.Workspace.UI.QuickDetachMode;
        public void Setup(XRTabletopWorkshop owner,XRTurntableGraphic image){table=owner;graphic=image;image.Owner=this;}
        bool Read(PointerEventData e,out float angle)
        {
            angle=0;if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(graphic.rectTransform,e.position,e.pressEventCamera??e.enterEventCamera,out var p))return false;
            if(p.magnitude<graphic.InnerRadius*.65f||p.magnitude>graphic.OuterRadius*1.5f)return false;
            angle=Mathf.Atan2(p.x,p.y)*Mathf.Rad2Deg;return true;
        }
        public Vector3 WorldPoint(float degrees)
        {float a=degrees*Mathf.Deg2Rad;return graphic.rectTransform.TransformPoint(new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*(graphic.InnerRadius+graphic.OuterRadius)*.5f);}
        public void OnPointerDown(PointerEventData e)
        {
            if(IsDragging||!CanRotate||!Read(e,out last))return;table.Workspace.UI.DismissHoverPreview();pointer=e.pointerId;pending=0;
            var module=EventSystem.current.currentInputModule as XRUIInputModule;source=(module?.GetInteractor(pointer) as Component)?.transform;
            graphic.Held=true;graphic.ContactAngle=last;graphic.SetVerticesDirty();
        }
        public void OnBeginDrag(PointerEventData e){}
        public void OnInitializePotentialDrag(PointerEventData e){e.useDragThreshold=false;}
        public void OnDrag(PointerEventData e)
        {
            if(e.pointerId!=pointer||!CanRotate||!Read(e,out float angle))return;float delta=Mathf.DeltaAngle(last,angle);last=angle;
            if(Mathf.Abs(delta)>28)return;pending+=delta;
            if(Mathf.Abs(pending)>=1.5f){table.Assembly.RotateView(pending);pending=0;}
            graphic.ContactAngle=angle;graphic.SetVerticesDirty();
        }
        public void OnPointerUp(PointerEventData e){if(e.pointerId==pointer)Cancel();}
        public void OnPointerEnter(PointerEventData e){hovering.Add(e.pointerId);graphic.Hover=true;graphic.SetVerticesDirty();}
        public void OnPointerExit(PointerEventData e){hovering.Remove(e.pointerId);graphic.Hover=hovering.Count>0;graphic.SetVerticesDirty();}
        void Cancel(){pointer=int.MinValue;source=null;pending=0;if(graphic){graphic.Held=false;graphic.SetVerticesDirty();}}
        void Update(){bool available=CanRotate;if(IsDragging&&(!available||source&&!table.Session.rig.IsInteractorTracked(source)))Cancel();if(graphic){graphic.raycastTarget=available;if(wasAvailable!=available){wasAvailable=available;graphic.SetVerticesDirty();}}}
        void OnDisable(){Cancel();hovering.Clear();if(graphic)graphic.Hover=false;}
    }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRTurntableGraphic:MaskableGraphic,ICanvasRaycastFilter
    {
        public XRRocketTurntable Owner;public bool Held,Hover;public float ContactAngle;
        public float InnerRadius=>210;public float OuterRadius=>262;
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera camera)
        {if(!Owner||!Owner.CanRotate||!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screenPoint,camera,out var p))return false;return p.magnitude>=InnerRadius&&p.magnitude<=OuterRadius;}
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Band(float inner,float outer,Color tint)
            {
                for(int i=0;i<144;i++)
                {float a=i*Mathf.PI/72,b=(i+1)*Mathf.PI/72;int n=mesh.currentVertCount;var start=new Vector2(Mathf.Sin(a),Mathf.Cos(a));var end=new Vector2(Mathf.Sin(b),Mathf.Cos(b));mesh.AddVert(start*inner,tint,Vector2.zero);mesh.AddVert(start*outer,tint,Vector2.zero);mesh.AddVert(end*outer,tint,Vector2.zero);mesh.AddVert(end*inner,tint,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);}
            }
            float intensity=Owner&&(Owner.CanRotate||Owner.Counting)?1:.25f;
            Band(InnerRadius,OuterRadius,new Color(1,1,1,(Held?.10f:Hover?.045f:.015f)*intensity));
            Band(235,236.7f,new Color(1,1,1,(Held?1:Hover?.92f:.68f)*intensity));
            for(int i=0;i<8;i++)
            {float a=i*Mathf.PI/4;var direction=new Vector2(Mathf.Sin(a),Mathf.Cos(a));var side=new Vector2(direction.y,-direction.x)*.65f;int n=mesh.currentVertCount;mesh.AddVert(direction*231-side,new Color(1,1,1,.4f*intensity),Vector2.zero);mesh.AddVert(direction*241-side,new Color(1,1,1,.4f*intensity),Vector2.zero);mesh.AddVert(direction*241+side,new Color(1,1,1,.4f*intensity),Vector2.zero);mesh.AddVert(direction*231+side,new Color(1,1,1,.4f*intensity),Vector2.zero);mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);}
            if(Held)
            {float a=ContactAngle*Mathf.Deg2Rad;var center=new Vector2(Mathf.Sin(a),Mathf.Cos(a))*236;for(int i=0;i<24;i++){float x=i*Mathf.PI/12,y=(i+1)*Mathf.PI/12;int n=mesh.currentVertCount;mesh.AddVert(center,Color.white,Vector2.zero);mesh.AddVert(center+new Vector2(Mathf.Cos(x),Mathf.Sin(x))*4,Color.white,Vector2.zero);mesh.AddVert(center+new Vector2(Mathf.Cos(y),Mathf.Sin(y))*4,Color.white,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);}}
        }
    }
}
