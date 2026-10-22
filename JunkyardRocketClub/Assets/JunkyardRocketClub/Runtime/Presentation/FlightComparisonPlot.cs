using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class FlightComparisonPlot:VisualElement
    {
        FlightReport previous,current;
        public float TimeLimit {get;private set;}
        public float HeightLimit {get;private set;}
        public FlightComparisonPlot(){pickingMode=PickingMode.Ignore;generateVisualContent+=Draw;}
        public void Set(FlightReport before,FlightReport after)
        {
            if(previous==before&&current==after)return;previous=before;current=after;
            TimeLimit=Mathf.Max(1,before?.duration??0,after?.duration??0);
            HeightLimit=Mathf.Max(5,before?.peak??0,after?.peak??0)*1.1f;MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;float width=contentRect.width,height=contentRect.height;if(width<1||height<1)return;
            pen.strokeColor=new Color(.36f,.4f,.25f);pen.lineWidth=1;
            pen.BeginPath();pen.MoveTo(new Vector2(1,1));pen.LineTo(new Vector2(1,height-1));pen.LineTo(new Vector2(width-1,height-1));pen.Stroke();
            Plot(pen,previous,new Color(.34f,.8f,.77f),true,width,height);
            Plot(pen,current,new Color(1,.79f,.3f),false,width,height);
        }
        void Plot(Painter2D pen,FlightReport report,Color color,bool dashed,float width,float height)
        {
            if(report?.samples==null||report.samples.Count<2)return;
            Vector2 Point(FlightSample sample)=>new Vector2(2+Mathf.Clamp01(sample.time/TimeLimit)*(width-4),
                height-2-Mathf.Clamp01(sample.height/HeightLimit)*(height-4));
            pen.strokeColor=color;pen.lineWidth=2;
            for(int i=1;i<report.samples.Count;i++)
            {if(dashed&&(i/3)%2!=0)continue;pen.BeginPath();pen.MoveTo(Point(report.samples[i-1]));pen.LineTo(Point(report.samples[i]));pen.Stroke();}
        }
    }
}
