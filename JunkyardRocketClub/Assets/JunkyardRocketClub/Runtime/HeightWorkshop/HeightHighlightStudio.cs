using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        HeightHighlightCard highlightPreviewCard;Label highlightTimeReadout,highlightShapeReadout;VisualElement highlightRangeBand;
        readonly List<Texture2D> highlightThumbnails=new List<Texture2D>();
        static string ClipTime(float seconds)=>Mathf.FloorToInt(seconds/60).ToString("00")+":"+(seconds%60).ToString("00.0");
        void HighlightTab(bool style)
        {
            Show("highlight-cut-options",!style);Show("highlight-style-options",style);
            root.Q("highlight-tab-clip").EnableInClassList("selected",!style);root.Q("highlight-tab-style").EnableInClassList("selected",style);
        }
        void RefreshHighlightReadouts()
        {
            if(highlightClip==null)return;
            if(highlightTimeReadout!=null)ClubLocaleView.Set(highlightTimeReadout,ClipTime(highlightAt)+" / "+ClipTime(highlightClip.Duration));
            if(highlightShapeReadout!=null)ClubLocaleView.Set(highlightShapeReadout,"片段 "+(highlightEnd-highlightStart).ToString("F1")+" s  ·  "+(highlightSlow?"半速":"原速")+"\n"+(highlightPortrait.value?"9:16 竖版":"16:9 横版")+"  ·  含游戏音效");
            if(highlightRangeBand!=null){highlightRangeBand.style.left=Length.Percent(highlightStart/highlightClip.Duration*100);highlightRangeBand.style.width=Length.Percent((highlightEnd-highlightStart)/highlightClip.Duration*100);}
            root.Q("highlight-landscape")?.EnableInClassList("selected",!highlightPortrait.value);root.Q("highlight-vertical")?.EnableInClassList("selected",highlightPortrait.value);
        }
        float HighlightHeight(float time)=>Mathf.Max(0,highlightClip.frames[highlightClip.FrameIndex(time)].focus.y-highlightClip.origin.y);
        string HighlightCaption(float time)
        {
            var e=highlightClip.report.events.LastOrDefault(x=>time>=highlightClip.EventTime(x)&&time-highlightClip.EventTime(x)<1.1f);
            if(e==null)return time<highlightClip.flightAt?"准备升空":"";
            switch(e.kind){case "BOTTLE_BURST":case "TANK_BURST":return "瓶体爆裂";case "AUTO_SEPARATED":return "自动分离";case "STAGE_STARTED":return "副瓶启动";case "PART_DETACHED":return "尾翼脱落";case "CONNECTION_FAILED":return "连接失效";case "WATER_CONTACT":return "落入湖中";case "GAS_DISCHARGE_STARTED":return RocketGasDefinition.Get(highlightClip.report.launchSpec.gasId).title+"接力";case "APOGEE":return "到达最高点";case "PROPULSION_ENDED":return "推进结束";default:return "";}
        }
        void ClearHighlightFilmstrip(){foreach(var t in highlightThumbnails)if(t)Destroy(t);highlightThumbnails.Clear();}
        void BuildHighlightFilmstrip()
        {
            ClearHighlightFilmstrip();var strip=root.Q("highlight-strip");
            using(var thumbnails=new HeightHighlightRenderer(highlightClip,S.rig.view,192,108))
            {
                for(int i=0;i<6;i++){thumbnails.Render(highlightClip.Duration*i/5f);var texture=thumbnails.Read();highlightThumbnails.Add(texture);var image=new Image{image=texture,scaleMode=ScaleMode.ScaleAndCrop,pickingMode=PickingMode.Ignore};image.AddToClassList("film-frame");strip.Insert(i,image);}
            }
        }
    }
}
