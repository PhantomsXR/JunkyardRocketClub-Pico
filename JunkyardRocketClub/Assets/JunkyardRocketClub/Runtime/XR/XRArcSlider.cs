using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    // Native uGUI pointer capture, fed by the native XRI poke input module.
    public sealed class XRArcSlider:Slider
    {
        public float StartAngle,EndAngle,Radius=350;
        public bool Dragging {get;private set;}
        public Action Begin,Commit;public XRArcSliderGraphic Arc;
        public Vector2 LocalPoint(float t)
        {float a=Mathf.Lerp(StartAngle,EndAngle,t)*Mathf.Deg2Rad;return new Vector2(Mathf.Sin(a),-Mathf.Cos(a))*Radius;}
        public Vector3 WorldPoint(float t)=>transform.TransformPoint(LocalPoint(t));
        public float ReadValue(Vector2 point)=>Mathf.Clamp01(Mathf.DeltaAngle(StartAngle,Mathf.Atan2(point.x,-point.y)*Mathf.Rad2Deg)/(EndAngle-StartAngle));
        void Read(PointerEventData e)
        {
            if(!IsActive()||!IsInteractable()||e.button!=PointerEventData.InputButton.Left)return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera??e.enterEventCamera,out var point))normalizedValue=ReadValue(point);
        }
        public override void OnPointerDown(PointerEventData e){base.OnPointerDown(e);if(IsInteractable()&&e.button==PointerEventData.InputButton.Left){Dragging=true;Begin?.Invoke();Read(e);}}
        public override void OnDrag(PointerEventData e){if(Dragging)Read(e);}
        public override void OnPointerUp(PointerEventData e){base.OnPointerUp(e);if(Dragging){Dragging=false;Commit?.Invoke();}}
        public override void OnPointerEnter(PointerEventData e){base.OnPointerEnter(e);if(Arc){Arc.Hover=true;Arc.SetVerticesDirty();}}
        public override void OnPointerExit(PointerEventData e){base.OnPointerExit(e);if(Arc){Arc.Hover=false;Arc.SetVerticesDirty();}}
        protected override void OnDisable(){if(Dragging){Dragging=false;Commit?.Invoke();}base.OnDisable();}
    }
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRArcSliderGraphic:MaskableGraphic,ICanvasRaycastFilter
    {
        public XRArcSlider Owner;public Color Energy=Color.white;public bool Hover;
        public bool PressureScale;public float SafeEnd=.77f,DangerStart=.95f;
        public Color SafeColor=Color.white,WarningColor=new Color(1,.57f,.17f),DangerColor=new Color(1,.22f,.15f);
        public Color ColourAt(float t)
        {
            if(!PressureScale)return Energy;
            if(SafeEnd>=.999f)return SafeColor;
            float warning=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Max(0,SafeEnd-.04f),Mathf.Min(1,SafeEnd+.04f),t));
            var colour=Color.Lerp(SafeColor,WarningColor,warning);
            if(DangerStart<.999f)colour=Color.Lerp(colour,DangerColor,Mathf.SmoothStep(0,1,Mathf.InverseLerp(DangerStart-.035f,Mathf.Min(1,DangerStart+.035f),t)));
            return colour;
        }
        public bool IsRaycastLocationValid(Vector2 point,Camera camera)
        {
            if(!Owner||!Owner.IsInteractable()||!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,point,camera,out var local))return false;
            return Vector2.Distance(local,Owner.LocalPoint(Owner.ReadValue(local)))<=22;
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();if(!Owner)return;
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color first,Color last)
            {int n=mesh.currentVertCount;mesh.AddVert(a,first,Vector2.zero);mesh.AddVert(b,last,Vector2.zero);mesh.AddVert(c,last,Vector2.zero);mesh.AddVert(d,first,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);}
            void Band(float amount,float width,bool filled)
            {
                if(amount<=0)return;int segments=Mathf.Max(1,Mathf.CeilToInt(50*amount));
                for(int i=0;i<segments;i++)
                {
                    float a=i/(float)segments*amount,b=(i+1)/(float)segments*amount;var pa=Owner.LocalPoint(a);var pb=Owner.LocalPoint(b);var na=pa.normalized*width;var nb=pb.normalized*width;
                    var ca=ColourAt(a);var cb=ColourAt(b);ca.a*=filled?1:.55f;cb.a*=filled?1:.55f;
                    Quad(pa-na,pb-nb,pb+nb,pa+na,ca,cb);
                }
                var capStart=ColourAt(0);var capEnd=ColourAt(amount);capStart.a*=filled?1:.55f;capEnd.a*=filled?1:.55f;
                Disc(Owner.LocalPoint(0),width,capStart);Disc(Owner.LocalPoint(amount),width,capEnd);
            }
            void Disc(Vector2 point,float radius,Color ink)
            {int n=mesh.currentVertCount;mesh.AddVert(new Vector3(point.x,point.y,0),ink,Vector2.zero);for(int i=0;i<=32;i++){float a=i*Mathf.PI/16;mesh.AddVert(new Vector3(point.x+Mathf.Cos(a)*radius,point.y+Mathf.Sin(a)*radius,0),ink,Vector2.zero);if(i>0)mesh.AddTriangle(n,n+i,n+i+1);}}
            Band(1,6,false);Band(Owner.normalizedValue,6,true);
            var p=Owner.LocalPoint(Owner.normalizedValue);if(Hover||Owner.Dragging)Disc(p,21,new Color(1,1,1,.13f));Disc(p,14,Color.white);Disc(p,8,Color.Lerp(Color.white,ColourAt(Owner.normalizedValue),.75f));
        }
    }
}
