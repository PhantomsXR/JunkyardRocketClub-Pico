using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        VisualElement xrReplayBar;Slider xrReplayTime;Label xrReplayClock;Button xrReplayToggle;
        bool xrReplayDragging;
        void SetupXRStages()
        {
            // Reflow the existing mobile controls, preserving their callbacks and
            // hierarchy within each field, rather than shrinking a phone side panel.
            var water=root.Q("water-group");var waterLeft=new VisualElement();var waterRight=new VisualElement();
            waterLeft.AddToClassList("xr-prep-column");waterRight.AddToClassList("xr-prep-column");
            var waterNodes=new[]{water.Q(className:"liquid-caption"),root.Q("liquid-kind"),water.Q(className:"readout-row"),water.Q(className:"air-space-track")};
            var waterActions=new[]{root.Q("water-slider"),water.Q(className:"water-presets"),root.Q("water-state")};
            foreach(var node in waterNodes)if(node!=null)waterLeft.Add(node);foreach(var node in waterActions)if(node!=null)waterRight.Add(node);water.Add(waterLeft);water.Add(waterRight);
            var pressure=root.Q("pressure-group");var pressureLeft=new VisualElement();var pressureRight=new VisualElement();pressureLeft.AddToClassList("xr-prep-column");pressureRight.AddToClassList("xr-prep-column");
            foreach(var node in new[]{pressure.Q(className:"readout-row"),root.Q("pressure-slider"),pressure.Q(className:"pressure-scale"),root.Q("pressure-risk")})if(node!=null)pressureLeft.Add(node);
            foreach(var node in new[]{pressure.Q(className:"pump-actions"),root.Q("gas-experiments")})if(node!=null)pressureRight.Add(node);pressure.Add(pressureLeft);pressure.Add(pressureRight);
            xrReplayBar=new VisualElement{name="xr-replay-controls"};xrReplayBar.AddToClassList("xr-replay-bar");
            root.Q("result-panel").Insert(0,xrReplayBar);
            xrReplayClock=Label(xrReplayBar,"","subtle","xr-replay-clock");
            xrReplayTime=new Slider(0,1){name="xr-replay-time"};xrReplayBar.Add(xrReplayTime);
            xrReplayTime.RegisterCallback<PointerDownEvent>(_=>xrReplayDragging=true,TrickleDown.TrickleDown);
            xrReplayTime.RegisterCallback<PointerUpEvent>(_=>xrReplayDragging=false);
            xrReplayTime.RegisterCallback<PointerCancelEvent>(_=>xrReplayDragging=false);
            xrReplayTime.RegisterCallback<PointerCaptureOutEvent>(_=>xrReplayDragging=false);
            xrReplayTime.RegisterValueChangedCallback(e=>{if(S.Tabletop&&S.Tabletop.Reviewing)S.Tabletop.Seek(e.newValue*S.Tabletop.Duration);});
            var actions=new VisualElement();actions.AddToClassList("row");xrReplayBar.Add(actions);
            xrReplayToggle=ActionButton(actions,"播放",()=>S.Tabletop.TogglePlayback(),"xr-replay-toggle");
            ActionButton(actions,"适配高度",()=>S.Tabletop.FitReplay(),"xr-replay-fit");
            ActionButton(actions,"观察结构",()=>S.Tabletop.ToggleDetail(),"xr-replay-detail");
            WorkshopControlSkin.Apply(xrReplayBar,true);
        }
        void RefreshXRStages()
        {
            if(xrReplayBar==null)SetupXRStages();
            // Phone flight mode hides navigation; XR keeps its stable spatial location.
            foreach(var name in new[]{"top-bar","points","ranking-open","collection-open","friends-open","settings-open","goal-mobile"})Show(name,true);
            root.Q("top-bar").SetEnabled(S.phase!=SessionPhase.Countdown&&S.phase!=SessionPhase.Flying);
            hud.EnableInClassList("xr-launch",S.phase==SessionPhase.Mounted||S.phase==SessionPhase.Pumping);
            var goal=root.Q("goal-mobile");if(goal!=null){goal.style.width=160;goal.style.minWidth=0;goal.style.flexGrow=0;}
            var table=S.Tabletop;bool review=table&&table.Reviewing;
            xrReplayBar.style.display=review&&!resultExpanded?DisplayStyle.Flex:DisplayStyle.None;
            if(review)TickXRReplay(true);
            if(owner.CanAddPower&&waterTab)Text("water-state",(S.liquid?S.liquid.title:"清水")+" · 起飞 "+(owner.Mass*1000).ToString("F0")+" g · 容器松手后归位");
            Show("bottom",!modalOpen&&!CollectionOpen&&!XRMaterialPopoverOpen&&S.phase!=SessionPhase.Countdown&&S.phase!=SessionPhase.Flying&&S.phase!=SessionPhase.Result);
        }
        public Vector3 XRSurfacePoint(string name,Vector2 fraction)
        {
            var element=root.Q(name);var matrix=XRLocalToRoot(element);
            return XRRootPointToWorld(matrix.MultiplyPoint3x4(new Vector3(element.layout.width*fraction.x,element.layout.height*fraction.y,0)));
        }
    }
}
