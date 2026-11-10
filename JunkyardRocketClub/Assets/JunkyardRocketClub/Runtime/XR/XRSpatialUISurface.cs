using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    // One shared material, with dimensions and interaction data in vertex channels.
    // No camera copy, passthrough texture, per-control material or moving hit plane.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRSpatialUISurface : Image
    {
        public float Radius = 24;
        public float StrokeWidth=1.1f;
        public bool Refined;
        public bool Contrast;
        public bool Container;
        public bool WhiteOutline;
        public bool QuietOutline;
        public bool Circular,ReducedMotion;
        public int HalfCircle;
        public XRUIColorRole ColorRole=XRUIColorRole.Control;
        public float Hover, Press;
        public Vector2 Contact = new Vector2(.5f, .5f);

        public void Interaction(float hover, float press, Vector2 point)
        {
            if (Mathf.Abs(Hover-hover)<.002f && Mathf.Abs(Press-press)<.002f && (Contact-point).sqrMagnitude<.00001f) return;
            Hover=hover; Press=press; Contact=point; SetVerticesDirty();
        }

        public override bool IsRaycastLocationValid(Vector2 screenPoint,Camera eventCamera)
        {
            if(!base.IsRaycastLocationValid(screenPoint,eventCamera))return false;
            if(!Circular&&HalfCircle==0)return true;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screenPoint,eventCamera,out var point))return false;
            if(HalfCircle!=0)
            {
                var bounds=rectTransform.rect;var center=new Vector2(bounds.center.x,HalfCircle>0?bounds.yMin:bounds.yMax);
                return bounds.Contains(point)&&(point-center).sqrMagnitude<=bounds.width*bounds.width*.25f;
            }
            var rect=rectTransform.rect;float radius=Mathf.Min(rect.width,rect.height)*.5f;
            return (point-rect.center).sqrMagnitude<=radius*radius;
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); var r=GetPixelAdjustedRect();
            if(r.width<=0 || r.height<=0) return;
            var data=new Vector4(r.width,r.height,Circular?Mathf.Min(r.width,r.height)*.5f:Mathf.Min(Radius,Mathf.Min(r.width,r.height)*.5f),(Contrast?1:0)+(Container?2:0)+(WhiteOutline?4:0)+(QuietOutline?8:0)+(Circular?16:0)+(ReducedMotion?32:0)+(HalfCircle>0?64:HalfCircle<0?128:0));
            var state=new Vector4(Hover,Press,Contact.x,Contact.y);
            for(int i=0;i<4;i++)
            {
                var uv=new Vector2(i==1||i==2?1:0,i>=2?1:0);
                var v=UIVertex.simpleVert;v.position=new Vector3(Mathf.Lerp(r.xMin,r.xMax,uv.x),Mathf.Lerp(r.yMin,r.yMax,uv.y),0);
                v.color=color;v.uv0=uv;v.uv1=data;v.uv2=state;v.uv3=new Vector2(StrokeWidth,Refined?1:0);mesh.AddVert(v);
            }
            mesh.AddTriangle(0,2,1);mesh.AddTriangle(0,3,2);
        }
    }

    // Native uGUI owns pointer capture and click timing. This component is visual only.
    public sealed class XRUGUIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler
    {
        XRSpatialUISurface surface; Selectable control; TMP_Text[] text;
        Color rest;bool entered, held, selected, reducedMotion;float disabledAlpha=.60f;
        float hover, press; Vector2 point=new Vector2(.5f,.5f);
        sealed class Content {public Graphic graphic;public Vector3 scale;public Color color;}
        readonly System.Collections.Generic.List<Content> content=new System.Collections.Generic.List<Content>();
        bool contentReady;
        public bool Selected=>selected;
        public Color SolidInk=new Color(.035f,.045f,.055f);
        public void RefreshContentColours(){foreach(var item in content)if(item.graphic)item.color=item.graphic.color;}
        public void Setup(XRSpatialUISurface graphic, Selectable target)
        {surface=graphic;control=target;rest=graphic.color;}
        public void Appearance(Color fill,Color foreground,bool isSelected,bool contrast,bool reduceMotion,float disabledOpacity=.60f)
        {
            rest=fill;selected=isSelected;reducedMotion=reduceMotion;disabledAlpha=Mathf.Clamp01(disabledOpacity);
            if(!surface)return;surface.color=fill;surface.Contrast=contrast;surface.ReducedMotion=reduceMotion;surface.SetVerticesDirty();
            text=GetComponentsInChildren<TMP_Text>(true);
            foreach(var label in text)label.color=foreground;
        }
        void Contact(PointerEventData e)
        {
            if(!surface)return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(surface.rectTransform,e.position,e.pressEventCamera??e.enterEventCamera,out var local))
            {var r=surface.rectTransform.rect;point=new Vector2(Mathf.InverseLerp(r.xMin,r.xMax,local.x),Mathf.InverseLerp(r.yMin,r.yMax,local.y));}
        }
        public void OnPointerEnter(PointerEventData e){entered=true;Contact(e);}
        public void OnPointerExit(PointerEventData e){entered=false;}
        public void OnPointerMove(PointerEventData e){Contact(e);}
        public void OnPointerDown(PointerEventData e){if(control&&control.IsInteractable()){held=true;Contact(e);}}
        public void OnPointerUp(PointerEventData e){held=false;Contact(e);}
        void Update()
        {
            if(!surface)return;bool available=control&&control.IsInteractable();
            float speed=reducedMotion?1:1-Mathf.Exp(-24*Time.unscaledDeltaTime);
            float h=(entered||selected)&&available?1:0,p=held&&available?1:0;
            if(!Mathf.Approximately(hover,h))hover=Mathf.Lerp(hover,h,speed);
            if(!Mathf.Approximately(press,p))press=Mathf.Lerp(press,p,speed);
            surface.Interaction(hover,press,point);
            var fill=rest;if(!available)fill.a*=disabledAlpha;
            if(surface.color!=fill)surface.color=fill;
            if(!contentReady)
            {
                contentReady=true;
                foreach(var graphic in GetComponentsInChildren<Graphic>(true))
                    if(graphic!=surface&&surface.rectTransform.rect.Contains(surface.rectTransform.InverseTransformPoint(graphic.transform.position)))
                        content.Add(new Content{graphic=graphic,scale=graphic.transform.localScale,color=graphic.color});
            }
            float solid=hover*(1-press);
            foreach(var item in content)if(item.graphic)
            {
                var ink=Color.Lerp(item.color,new Color(SolidInk.r,SolidInk.g,SolidInk.b,item.color.a),surface.WhiteOutline?solid:0);if(!available)ink.a*=disabledAlpha;
                if(item.graphic.color!=ink)item.graphic.color=ink;
                var scale=item.scale*(reducedMotion?1:1-.10f*press);if(item.graphic.transform.localScale!=scale)item.graphic.transform.localScale=scale;
            }
        }
        void OnDisable(){entered=held=false;hover=press=0;if(surface)surface.Interaction(0,0,point);foreach(var item in content)if(item.graphic){item.graphic.color=item.color;item.graphic.transform.localScale=item.scale;}}
    }
}
