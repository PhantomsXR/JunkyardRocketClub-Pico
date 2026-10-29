using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        bool resultExpanded;
        void SetupResultPresentation()=>root.Q<Label>("result-height").RegisterCallback<GeometryChangedEvent>(_=>FitResultScore());
        void FitResultScore()
        {
            var label=root.Q<Label>("result-height");float available=label.contentRect.width,size=label.resolvedStyle.fontSize;
            if(available<=0||size<=0)return;float width=label.MeasureTextSize(label.text,0,TextElement.MeasureMode.Undefined,0,TextElement.MeasureMode.Undefined).x;
            if(width>0){float fit=UnityEngine.Mathf.Min(Touch?53:76,size*available/width);if(UnityEngine.Mathf.Abs(size-fit)>.2f)label.style.fontSize=fit;}
        }
        void ToggleResultDetails()
        {
            resultExpanded=!resultExpanded;root.Q("result-panel").EnableInClassList("result-expanded",resultExpanded);
            root.Q<Button>("result-details").text=resultExpanded?"返回成绩  ‹":"飞行详情  ›";
            if(resultExpanded)root.Q<UnityEngine.UIElements.ScrollView>("result-reading").scrollOffset=UnityEngine.Vector2.zero;
        }
        float HighlightPosterTime()
        {
            var e=highlightClip.report.events.Find(x=>x.kind=="BOTTLE_BURST"||x.kind=="TANK_BURST")??highlightClip.report.events.Find(x=>x.kind=="WATER_CONTACT");
            return UnityEngine.Mathf.Min(highlightClip.Duration,e!=null?highlightClip.EventTime(e)+.14f:highlightClip.flightAt+.4f);
        }
    }
}
