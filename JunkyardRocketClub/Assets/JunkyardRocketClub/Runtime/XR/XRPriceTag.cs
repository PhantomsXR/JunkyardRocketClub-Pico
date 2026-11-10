using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRPriceTagGraphic:MaskableGraphic
    {
        public Vector3 Eyelet=>new Vector3(rectTransform.rect.xMin+18,rectTransform.rect.yMin+18,0);
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;var points=new[]{new Vector2(r.xMin+22,r.yMin),new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMax),new Vector2(r.xMin,r.yMax),new Vector2(r.xMin,r.yMin+22)};
            mesh.AddVert(r.center,color,Vector2.zero);foreach(var p in points)mesh.AddVert(p,color,Vector2.zero);
            for(int i=0;i<points.Length;i++)mesh.AddTriangle(0,i+1,(i+1)%points.Length+1);
            void Edge(Vector2 a,Vector2 b,float thickness,Color ink)
            {var n=(b-a).normalized;var side=new Vector2(-n.y,n.x)*thickness*.5f;int start=mesh.currentVertCount;mesh.AddVert(a-side,ink,Vector2.zero);mesh.AddVert(a+side,ink,Vector2.zero);mesh.AddVert(b+side,ink,Vector2.zero);mesh.AddVert(b-side,ink,Vector2.zero);mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);}
            for(int i=0;i<points.Length;i++)Edge(points[i],points[(i+1)%points.Length],.9f,new Color(1,1,1,.55f));
            var eye=(Vector2)Eyelet;for(int i=0;i<24;i++){float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;Edge(eye+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*5,eye+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*5,1.1f,new Color(1,1,1,.8f));}
        }
    }
    public sealed class XRTagTether:MonoBehaviour
    {
        public RectTransform Source {get;private set;}public XRPriceTagGraphic Tag {get;private set;}
        public LineRenderer Rope {get;private set;}Material material;bool closing;float closeAt;Vector3 closePosition;CanvasGroup group;
        public void Dismiss()
        {if(closing)return;closing=true;closeAt=Time.unscaledTime;closePosition=transform.position;group=gameObject.GetComponent<CanvasGroup>();if(!group)group=gameObject.AddComponent<CanvasGroup>();group.interactable=false;group.blocksRaycasts=false;}
        public void Setup(RectTransform source,XRPriceTagGraphic tag)
        {
            Source=source;Tag=tag;var go=new GameObject("Material tag · soft tether");go.layer=2;go.transform.SetParent(transform.parent,false);
            Rope=go.AddComponent<LineRenderer>();Rope.useWorldSpace=true;Rope.positionCount=25;Rope.startWidth=Rope.endWidth=.0007f;Rope.numCapVertices=4;
            material=new Material(Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Sprites/Default"));material.color=new Color(.88f,.92f,.95f,1);Rope.sharedMaterial=material;
            Rope.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;LateUpdate();
        }
        void LateUpdate()
        {
            if(closing)
            {
                float t=Mathf.Clamp01((Time.unscaledTime-closeAt)/.14f);group.alpha=1-Mathf.SmoothStep(0,1,t);transform.position=closePosition+Vector3.up*(t*.006f);
                if(Rope)Rope.startWidth=Rope.endWidth=.0007f*group.alpha;
                if(t>=1){Destroy(gameObject);return;}
            }
            if(!Rope)return;Rope.enabled=Source&&Tag&&Source.gameObject.activeInHierarchy&&gameObject.activeInHierarchy;if(!Rope.enabled)return;
            var a=Source.position+Vector3.up*.002f;var b=Tag.rectTransform.TransformPoint(Tag.Eyelet);
            for(int i=0;i<Rope.positionCount;i++){float t=i/(float)(Rope.positionCount-1);Rope.SetPosition(i,Vector3.Lerp(a,b,t)-Vector3.up*(Mathf.Sin(t*Mathf.PI)*.009f));}
        }
        void OnDisable(){if(Rope)Rope.enabled=false;}
        void OnDestroy(){if(Rope)Destroy(Rope.gameObject);if(material)Destroy(material);}
    }
}
