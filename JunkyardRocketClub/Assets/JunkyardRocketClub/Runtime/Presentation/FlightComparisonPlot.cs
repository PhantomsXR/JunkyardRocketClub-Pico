using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class FlightComparisonPlot:VisualElement
    {
        FlightReport previous,current;Color? paletteAxis,paletteCurrent,palettePrevious;
        Label heightLabel,timeLabel;
        readonly Label[] momentLabels=new Label[3];
        public bool ShowMoments {get;set;}
        public bool PaperTheme {get;set;}
        public float TimeLimit {get;private set;}
        public float HeightLimit {get;private set;}
        public FlightComparisonPlot()
        {
            pickingMode=PickingMode.Ignore;generateVisualContent+=Draw;heightLabel=Axis();heightLabel.style.left=4;heightLabel.style.top=0;timeLabel=Axis();timeLabel.style.right=2;timeLabel.style.bottom=1;
            for(int i=0;i<3;i++)
            {
                var label=momentLabels[i]=Axis();label.style.width=16;label.style.height=16;label.style.fontSize=10;label.style.unityTextAlign=TextAnchor.MiddleCenter;
                label.style.backgroundColor=new Color(.96f,.91f,.8f);label.style.color=new Color(.45f,.21f,.1f);label.style.borderTopLeftRadius=8;label.style.borderTopRightRadius=8;label.style.borderBottomLeftRadius=8;label.style.borderBottomRightRadius=8;label.style.display=DisplayStyle.None;
            }
            RegisterCallback<GeometryChangedEvent>(_=>PositionMoments());
        }
        Label Axis(){var label=new Label{pickingMode=PickingMode.Ignore};label.style.position=Position.Absolute;label.style.fontSize=11;Add(label);return label;}
        public void Set(FlightReport before,FlightReport after)
        {
            if(previous==before&&current==after)return;previous=before;current=after;
            TimeLimit=HeightSettlementContent.PlotTimeLimit(before,after);
            HeightLimit=HeightSettlementContent.PlotHeightLimit(before,after);ClubLocaleView.Set(heightLabel,HeightLimit.ToString("F0")+" m");ClubLocaleView.Set(timeLabel,"0 → "+TimeLimit.ToString("F1")+" s");heightLabel.style.color=timeLabel.style.color=PaperTheme?new Color(.25f,.33f,.29f):new Color(.8f,.86f,.75f);PositionMoments();MarkDirtyRepaint();
        }
        public void ApplyPalette(XRUIColorPalette palette,bool contrast,bool reduceTransparency)
        {
            paletteAxis=palette.Resolve(XRUIColorRole.ChartGrid,contrast,reduceTransparency);paletteCurrent=palette.Resolve(XRUIColorRole.ChartCurrent,contrast,reduceTransparency);palettePrevious=palette.Resolve(XRUIColorRole.ChartPrevious,contrast,reduceTransparency);
            foreach(var label in this.Query<Label>().ToList()){label.style.color=palette.Resolve(XRUIColorRole.WindowText,contrast,reduceTransparency);if(System.Array.IndexOf(momentLabels,label)>=0)label.style.backgroundColor=palette.Resolve(XRUIColorRole.WindowSurface,contrast,reduceTransparency);}MarkDirtyRepaint();
        }
        void PositionMoments()
        {
            var moments=ShowMoments&&current?.HasFlight==true?current.ExperimentMoments():null;
            for(int i=0;i<3;i++)
            {
                var label=momentLabels[i];bool visible=moments!=null&&i<moments.Count;label.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;if(!visible)continue;
                var e=moments[i].measurement;ClubLocaleView.Set(label,(i+1).ToString());
                label.style.left=Mathf.Clamp(2+Mathf.Clamp01(e.time/TimeLimit)*(contentRect.width-4)-8,2,Mathf.Max(2,contentRect.width-18));
                label.style.top=Mathf.Clamp(contentRect.height-2-Mathf.Clamp01(e.height/HeightLimit)*(contentRect.height-4)-8,2,Mathf.Max(2,contentRect.height-18));
            }
        }
        void Draw(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;float width=contentRect.width,height=contentRect.height;if(width<1||height<1)return;
            pen.strokeColor=paletteAxis??(PaperTheme?new Color(.38f,.43f,.40f):new Color(.36f,.4f,.25f));pen.lineWidth=1;
            pen.BeginPath();pen.MoveTo(new Vector2(1,1));pen.LineTo(new Vector2(1,height-1));pen.LineTo(new Vector2(width-1,height-1));pen.Stroke();
            Plot(pen,previous,palettePrevious??(PaperTheme?new Color(.16f,.40f,.38f):new Color(.34f,.8f,.77f)),true,width,height);
            Plot(pen,current,paletteCurrent??(PaperTheme?new Color(.78f,.25f,.10f):new Color(1,.79f,.3f)),false,width,height);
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
