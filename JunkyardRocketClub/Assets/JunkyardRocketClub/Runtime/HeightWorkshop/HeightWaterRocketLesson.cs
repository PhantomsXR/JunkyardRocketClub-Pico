using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    // A self-contained illustration: neither its water control nor its clock touches a RocketSpec.
    public sealed class HeightWaterRocketLesson:VisualElement
    {
        readonly HeightWaterRocketDiagram diagram;
        readonly Label heading,explanation,amount,tradeoff,key;
        readonly Button[] stages=new Button[3];
        readonly Button playback;
        readonly Button animationTab,experimentTab;
        readonly VisualElement controls,experiment;
        readonly bool reducedMotion;
        float fill,elapsed,lastTick;
        bool playing,experimentOpen;
        int stage;
        public int Stage=>stage;
        public bool Playing=>playing;
        public float Fill=>fill;
        public HeightWaterRocketLesson(float initialFill,bool reduceMotion)
        {
            name="water-rocket-lesson";AddToClassList("principles-lesson");
            fill=initialFill;reducedMotion=reduceMotion;playing=!reduceMotion;
            var tabs=new VisualElement();tabs.AddToClassList("row");tabs.AddToClassList("principles-tabs");Add(tabs);
            animationTab=new Button(()=>SwitchExperiment(false)){text="原理动画",name="principles-animation-tab"};tabs.Add(animationTab);
            experimentTab=new Button(()=>SwitchExperiment(true)){text="水量取舍",name="principles-experiment-tab"};tabs.Add(experimentTab);
            controls=new VisualElement();controls.AddToClassList("row");controls.AddToClassList("principles-stages");Add(controls);
            string[] names={"1 · 储能","2 · 喷射","3 · 惯性"};
            for(int i=0;i<3;i++)
            {
                int value=i;stages[i]=new Button(()=>{playing=false;elapsed=value*5;SetStage(value);}){text=names[i],name="principles-stage-"+i};controls.Add(stages[i]);
            }
            playback=new Button(()=>
            {
                if(reducedMotion){playing=false;elapsed=((stage+1)%3)*5;SetStage((stage+1)%3);return;}
                if(elapsed>=15)elapsed=0;playing=!playing;lastTick=Time.unscaledTime;UpdatePresentation();
            }){name="principles-play"};controls.Add(playback);
            var main=new VisualElement();main.AddToClassList("principles-main");Add(main);
            var picture=new VisualElement();picture.AddToClassList("principles-picture");main.Add(picture);
            diagram=new HeightWaterRocketDiagram{name="principles-diagram"};picture.Add(diagram);
            HeightWorkshopUI.Label(picture,"金色：空气   蓝色：水","principles-legend");
            var copy=new VisualElement();copy.AddToClassList("principles-copy");main.Add(copy);
            heading=HeightWorkshopUI.Label(copy,"","principles-heading","principles-heading");
            explanation=HeightWorkshopUI.Label(copy,"","principles-explanation","principles-explanation");
            key=HeightWorkshopUI.Label(copy,"","principles-key");
            experiment=new VisualElement();experiment.AddToClassList("principles-experiment");Add(experiment);
            var readout=new VisualElement();readout.AddToClassList("row");experiment.Add(readout);
            HeightWorkshopUI.Label(readout,"试调水量","principles-control-label");
            amount=HeightWorkshopUI.Label(readout,"","principles-amount","principles-amount");
            var slider=new Slider(.05f,.85f){name="principles-fill",value=fill};experiment.Add(slider);
            WorkshopControlSkin.ApplySlider(slider);
            slider.RegisterValueChangedCallback(e=>{fill=Mathf.Round(e.newValue*100)/100;elapsed=0;playing=false;SetStage(0);});
            tradeoff=HeightWorkshopUI.Label(experiment,"","principles-tradeoff","principles-tradeoff");
            HeightWorkshopUI.Label(this,"原理示意 · 不改当前作品 · 资料：NASA Glenn","principles-note");
            lastTick=Time.unscaledTime;SetStage(0);
            schedule.Execute(Animate).Every(33);
            RegisterCallback<AttachToPanelEvent>(_=>lastTick=Time.unscaledTime);
        }
        void SwitchExperiment(bool show)
        {
            experimentOpen=show;playing=false;elapsed=0;stage=0;UpdatePresentation();
        }
        void Animate()
        {
            float now=Time.unscaledTime,dt=Mathf.Min(.1f,now-lastTick);lastTick=now;
            if(!playing||panel==null)return;
            elapsed=Mathf.Min(15,elapsed+dt);stage=Mathf.Min(2,(int)(elapsed/5));
            if(elapsed>=15)playing=false;UpdatePresentation();
        }
        void SetStage(int value){stage=value;UpdatePresentation();}
        void UpdatePresentation()
        {
            string[] titles={"空气储能，水提供喷射质量","水向下喷，火箭向上飞","喷射结束，还能继续上升"};
            string[] descriptions={
                "打气使瓶内空气压缩。水不靠燃烧提供能量；释放时，空气膨胀，把水从喷嘴推出。",
                "水排出时，空气空间增大，压力逐渐降低；火箭也因为排出水而变轻。",
                "水排尽后，余气还能提供短暂推力。压力平衡后，火箭依靠惯性爬升，再受重力与阻力影响回落。"};
            ClubLocaleView.Set(heading,titles[stage]);ClubLocaleView.Set(explanation,descriptions[stage]);
            ClubLocaleView.Set(key,stage==0?"空气储能 · 水是推进介质":stage==1?"喷流向下 ↓    火箭受推向上 ↑":"惯性向上 ↑    重力向下 ↓");
            controls.style.display=experimentOpen?DisplayStyle.None:DisplayStyle.Flex;
            experiment.style.display=experimentOpen?DisplayStyle.Flex:DisplayStyle.None;
            animationTab.EnableInClassList("selected",!experimentOpen);experimentTab.EnableInClassList("selected",experimentOpen);
            for(int i=0;i<3;i++)stages[i].EnableInClassList("selected",stage==i);
            ClubLocaleView.Set(playback,reducedMotion?"下一步":playing?"暂停":elapsed>=15?"重播":"播放");
            ClubLocaleView.Set(amount,"水 "+(fill*100).ToString("F0")+"% · 空气 "+((1-fill)*100).ToString("F0")+"%");
            ClubLocaleView.Set(tradeoff,fill<.2f?"水较少：可喷出的水少，整体也更轻。":fill>.6f?"水较多：更重，留给压缩空气的空间更小。":"水与空气需要取舍，通过试飞寻找合适的水量。");
            if(experimentOpen)
            {
                ClubLocaleView.Set(heading,"水与空气，需要取舍");ClubLocaleView.Set(explanation,tradeoff.text);
                ClubLocaleView.Set(key,"保持瓶体、喷嘴和压力相同，每次只改水量，再比较试飞记录。");
            }
            tradeoff.style.display=DisplayStyle.None;
            float phase=reducedMotion?0:Mathf.Clamp01((elapsed-stage*5)/5);
            diagram.Set(fill,stage,phase);
        }
    }

    public sealed class HeightWaterRocketDiagram:VisualElement
    {
        float fill,phase;int stage;
        public float LiquidFraction=>stage==0?fill:stage==1?fill*(1-phase):0;
        public HeightWaterRocketDiagram(){pickingMode=PickingMode.Ignore;AddToClassList("principles-diagram");generateVisualContent+=Draw;}
        public void Set(float water,int step,float progress){fill=water;stage=step;phase=progress;MarkDirtyRepaint();}
        void Draw(MeshGenerationContext context)
        {
            float scale=Mathf.Min(contentRect.width/200,contentRect.height/210);if(scale<=0)return;
            Vector2 Point(float x,float y)=>new Vector2((contentRect.width-200*scale)*.5f+x*scale,y*scale);
            var p=context.painter2D;var ink=new Color(.15f,.27f,.29f);var blue=new Color(.14f,.57f,.78f);var gold=new Color(.90f,.65f,.22f);
            p.lineWidth=2.2f*scale;p.lineJoin=LineJoin.Round;p.lineCap=LineCap.Round;
            void Polygon(List<Vector2> points,Color color,bool outline=false)
            {if(points.Count<3)return;p.BeginPath();p.MoveTo(Point(points[0].x,points[0].y));for(int i=1;i<points.Count;i++)p.LineTo(Point(points[i].x,points[i].y));p.ClosePath();if(outline){p.strokeColor=color;p.Stroke();}else{p.fillColor=color;p.Fill();}}
            void Line(Color color,params float[] coordinates)
            {p.strokeColor=color;p.BeginPath();p.MoveTo(Point(coordinates[0],coordinates[1]));for(int i=2;i<coordinates.Length;i+=2)p.LineTo(Point(coordinates[i],coordinates[i+1]));p.Stroke();}
            void Circle(float x,float y,float radius,Color color)
            {
                float k=radius*.5522848f;p.fillColor=color;p.BeginPath();p.MoveTo(Point(x+radius,y));p.BezierCurveTo(Point(x+radius,y+k),Point(x+k,y+radius),Point(x,y+radius));p.BezierCurveTo(Point(x-k,y+radius),Point(x-radius,y+k),Point(x-radius,y));p.BezierCurveTo(Point(x-radius,y-k),Point(x-k,y-radius),Point(x,y-radius));p.BezierCurveTo(Point(x+k,y-radius),Point(x+radius,y-k),Point(x+radius,y));p.ClosePath();p.Fill();
            }
            var shell=new List<Vector2>{new Vector2(82,14),new Vector2(118,14),new Vector2(132,26),new Vector2(136,38),new Vector2(136,112),new Vector2(126,129),new Vector2(111,140),new Vector2(111,156),new Vector2(89,156),new Vector2(89,140),new Vector2(74,129),new Vector2(64,112),new Vector2(64,38),new Vector2(68,26)};
            Polygon(shell,new Color(1f,.89f,.62f));
            float surface=Mathf.Lerp(140,20,LiquidFraction);
            var water=new List<Vector2>();
            for(int i=0;i<shell.Count;i++)
            {
                var a=shell[i];var b=shell[(i+1)%shell.Count];bool inside=a.y>=surface,nextInside=b.y>=surface;
                if(inside)water.Add(a);
                if(inside!=nextInside)water.Add(Vector2.Lerp(a,b,(surface-a.y)/(b.y-a.y)));
            }
            if(LiquidFraction>.001f)Polygon(water,blue);
            for(int i=0;i<9;i++)
            {
                float y=27+(i/3)*(Mathf.Max(12,surface-40)/3);if(y>surface-6)continue;
                Circle(80+(i%3)*20+Mathf.Sin(i*2+phase*6)*2,y,2.6f,gold);
            }
            Polygon(shell,ink,true);
            Polygon(new List<Vector2>{new Vector2(62,100),new Vector2(49,136),new Vector2(64,128)},ink);
            Polygon(new List<Vector2>{new Vector2(138,100),new Vector2(151,136),new Vector2(136,128)},ink);
            Line(ink,86,157,114,157);
            if(stage==0)
            {
                Line(gold,100,188,100,164);Line(gold,94,172,100,164,106,172);
                Line(ink,57,177,57,183,143,183,143,177);
            }
            if(stage==1&&LiquidFraction>.001f)
            {
                for(int i=-1;i<=1;i++)Line(blue,100+i*5,161,100+i*7+Mathf.Sin(phase*25+i)*2,185,100+i*10,205);
                Line(gold,168,120,168,44);Line(gold,159,55,168,44,177,55);
            }
            if(stage==2)
            {
                for(int i=0;i<4;i++)Line(ink,168,112-i*18,168,104-i*18);
                Line(ink,159,50,168,40,177,50);
                Line(new Color(.55f,.61f,.59f),38,54,38,106);Line(new Color(.55f,.61f,.59f),31,97,38,106,45,97);
            }
        }
    }
}
