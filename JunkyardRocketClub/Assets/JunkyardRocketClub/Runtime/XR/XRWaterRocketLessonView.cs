using System;
using UnityEngine;
using UnityEngine.UI;
namespace JunkyardRocketClub
{
    public sealed class XRWaterRocketLessonView:MonoBehaviour
    {
        Action<int,float,float> render;float elapsed;bool playing,reduced;public float Fill {get;private set;}
        public void Setup(float fill,bool reduce,Action<int,float,float> draw){Fill=fill;reduced=reduce;playing=!reduce;render=draw;Draw();}
        public void SelectStage(int stage){playing=false;elapsed=Mathf.Clamp(stage,0,2)*5;Draw();}
        public void SetFill(float fill){Fill=fill;Draw();}
        public void Toggle(){if(reduced){elapsed=((int)(elapsed/5)+1)%3*5;playing=false;}else{if(elapsed>=15)elapsed=0;playing=!playing;}Draw();}
        void Update(){if(playing){elapsed=Mathf.Min(15,elapsed+Time.unscaledDeltaTime);if(elapsed>=15)playing=false;Draw();}}
        void Draw(){int stage=Mathf.Min(2,(int)(elapsed/5));render?.Invoke(stage,Fill,reduced?0:Mathf.Clamp01((elapsed-stage*5)/5));}
    }
    public sealed class XRWaterRocketDiagramGraphic:MaskableGraphic
    {
        float fill,phase;int stage;
        public void Set(float amount,int step,float progress){fill=amount;stage=step;phase=progress;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;
            void Box(float x,float y,float w,float h,Color tint){int n=mesh.currentVertCount;Vector2 p=r.min+new Vector2(x*r.width,y*r.height);Vector2 size=new Vector2(w*r.width,h*r.height);mesh.AddVert(p,tint,Vector2.zero);mesh.AddVert(p+Vector2.right*size.x,tint,Vector2.zero);mesh.AddVert(p+size,tint,Vector2.zero);mesh.AddVert(p+Vector2.up*size.y,tint,Vector2.zero);mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);}
            float water=stage==0?fill:stage==1?fill*(1-phase):0;var ink=new Color(.85f,.94f,1);
            Box(.2f,.23f,.6f,.68f,new Color(.90f,.65f,.22f,.5f));Box(.2f,.23f,.6f,.68f*water,new Color(.14f,.65f,.9f));
            Box(.18f,.22f,.02f,.7f,ink);Box(.8f,.22f,.02f,.7f,ink);Box(.2f,.91f,.6f,.01f,ink);Box(.43f,.14f,.14f,.09f,ink);
            if(stage==1)Box(.47f,.02f,.06f,.12f,new Color(.4f,.85f,1));
            if(stage>0){Box(.9f,.35f,.025f,.35f,ink);Box(.85f,.68f,.13f,.02f,ink);}
        }
    }
}
