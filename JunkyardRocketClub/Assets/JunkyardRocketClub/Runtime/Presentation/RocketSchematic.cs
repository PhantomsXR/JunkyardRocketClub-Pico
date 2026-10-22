using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // A lightweight vector schematic, driven by the actual assembly rather than a prediction.
    public sealed class RocketSchematic:VisualElement
    {
        bool bottle,nozzle,nose;int fins;float fill;
        public RocketSchematic(){pickingMode=PickingMode.Ignore;generateVisualContent+=Draw;}
        public void Set(WorkshopSession session,RocketSpec spec)
        {
            bool hasNose=session.parts.Exists(p=>p.attached&&p.definition.kind==PartKind.Nose);
            float water=session.VisibleWaterFraction;
            if(bottle==(bool)session.bottle&&nozzle==session.HasCustomNozzle&&nose==hasNose&&fins==spec.finCount&&Mathf.Abs(fill-water)<.003f)return;
            bottle=session.bottle;nozzle=session.HasCustomNozzle;nose=hasNose;fins=spec.finCount;fill=water;MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;float w=contentRect.width,h=contentRect.height;if(w<1||h<1)return;
            pen.strokeColor=bottle?new Color(1,.79f,.30f):new Color(.36f,.36f,.23f);pen.lineWidth=1.8f;
            float cx=w*.5f,top=h*.17f,bottom=h*.85f,left=cx-w*.17f,right=cx+w*.17f;
            Path(pen,new Vector2(cx-w*.06f,top),new Vector2(left,top+h*.1f),new Vector2(left,bottom-h*.08f),new Vector2(cx-w*.07f,bottom),new Vector2(cx+w*.07f,bottom),new Vector2(right,bottom-h*.08f),new Vector2(right,top+h*.1f),new Vector2(cx+w*.06f,top),new Vector2(cx-w*.06f,top));
            if(nose)Path(pen,new Vector2(left,top+h*.1f),new Vector2(cx,top-h*.12f),new Vector2(right,top+h*.1f));
            if(nozzle)Path(pen,new Vector2(cx-w*.08f,bottom),new Vector2(cx-w*.08f,bottom+h*.05f),new Vector2(cx+w*.08f,bottom+h*.05f),new Vector2(cx+w*.08f,bottom));
            for(int side=-1;side<=1;side+=2)if(fins>0)Path(pen,new Vector2(cx+side*w*.17f,bottom-h*.24f),new Vector2(cx+side*w*.36f,bottom+h*.01f),new Vector2(cx+side*w*.17f,bottom-h*.04f));
            pen.strokeColor=new Color(.68f,.55f,.25f,.5f);pen.lineWidth=1;
            for(int i=0;i<4;i++){float y=Mathf.Lerp(top+h*.14f,bottom-h*.12f,i/3f);Path(pen,new Vector2(left,y),new Vector2(right,y));}
            float surface=Mathf.Lerp(bottom-h*.08f,top+h*.1f,fill);pen.strokeColor=new Color(.38f,.8f,.82f);pen.lineWidth=2.8f;if(bottle&&fill>.01f)Path(pen,new Vector2(left+2,surface),new Vector2(right-2,surface));
        }
        static void Path(Painter2D pen,params Vector2[] points){pen.BeginPath();pen.MoveTo(points[0]);for(int i=1;i<points.Length;i++)pen.LineTo(points[i]);pen.Stroke();}
    }
}
