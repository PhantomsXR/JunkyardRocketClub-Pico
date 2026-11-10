using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    // A native uGUI graphic, sharing report data rather than the mobile plot view.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRFlightPlotGraphic:MaskableGraphic
    {
        FlightReport report,previous;
        public float TimeLimit=>HeightSettlementContent.PlotTimeLimit(previous,report);
        public float HeightLimit=>HeightSettlementContent.PlotHeightLimit(previous,report);
        Color grid,currentColor,previousColor;
        public void Setup(FlightReport current,FlightReport prior){report=current;previous=prior;ApplyPalette(Resources.Load<XRUIColorPaletteLibrary>(XRUIColorPaletteLibrary.ResourcePath)?.Active,false);}
        public void ApplyPalette(XRUIColorPalette palette,bool contrast)
        {
            var fallback=palette?null:new XRUIColorSet();
            grid=palette?palette.Resolve(XRUIColorRole.ChartGrid,contrast,false):fallback.chartGrid;
            currentColor=palette?palette.Resolve(XRUIColorRole.ChartCurrent,contrast,false):fallback.chartCurrent;
            previousColor=palette?palette.Resolve(XRUIColorRole.ChartPrevious,contrast,false):fallback.chartPrevious;SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();if(report==null)return;var r=rectTransform.rect;float duration=TimeLimit,height=HeightLimit;
            for(int i=0;i<=4;i++)Segment(mesh,new Vector2(r.xMin,r.yMin+r.height*i/4),new Vector2(r.xMax,r.yMin+r.height*i/4),1,grid);
            Draw(mesh,previous,duration,height,r,previousColor,true);Draw(mesh,report,duration,height,r,currentColor,false);
        }
        static void Draw(VertexHelper mesh,FlightReport report,float duration,float height,Rect r,Color color,bool dashed)
        {
            if(report?.samples==null)return;
            for(int i=1;i<report.samples.Count;i++){if(dashed&&(i/3)%2!=0)continue;var a=report.samples[i-1];var b=report.samples[i];Segment(mesh,new Vector2(r.xMin+Mathf.Clamp01(a.time/duration)*r.width,r.yMin+Mathf.Clamp01(a.height/height)*r.height),new Vector2(r.xMin+Mathf.Clamp01(b.time/duration)*r.width,r.yMin+Mathf.Clamp01(b.height/height)*r.height),2.5f,color);}
        }
        static void Segment(VertexHelper mesh,Vector2 a,Vector2 b,float width,Color color)
        {
            var tangent=(b-a).normalized;var normal=new Vector2(-tangent.y,tangent.x)*width*.5f;var points=new[]{a-normal,a+normal,b+normal,b-normal};int index=mesh.currentVertCount;
            foreach(var point in points)mesh.AddVert(point,color,Vector2.zero);mesh.AddTriangle(index,index+1,index+2);mesh.AddTriangle(index,index+2,index+3);
        }
    }
}
