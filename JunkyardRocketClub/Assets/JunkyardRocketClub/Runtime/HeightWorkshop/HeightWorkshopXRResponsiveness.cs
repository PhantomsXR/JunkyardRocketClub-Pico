using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        readonly Dictionary<string,VisualElement> xrNodes=new Dictionary<string,VisualElement>();
        readonly Dictionary<int,Button> xrHoverButtons=new Dictionary<int,Button>(),xrPressButtons=new Dictionary<int,Button>();
        bool xrRefreshing,xrRefreshPending,xrStateReady,xrLastHeld,xrLastPreparationHeld,xrLastFriends;
        SessionPhase xrLastPhase;HeightStep xrLastStep;int xrCoins,xrGoals,xrParts,xrLocale,xrCountdown=-1;
        float xrBest,xrFill,xrPressure,xrFallbackAt,xrLiveAt,xrReplayTextAt;string xrNotice,xrLiquid;
        XRAnchoredUIPokeFilter xrPoke;
        VisualElement UIElement(string name)
        {
            if(!xrWorkspace)return root.Q(name);
            if(xrNodes.TryGetValue(name,out var node)&&node.panel!=null&&node.panel==root.panel)return node;
            node=root.Q(name);if(node!=null)xrNodes[name]=node;return node;
        }
        bool XRPreparationHeld=>S.Tabletop?.Spatial?.PreparationHeld==true;
        bool XRHeld=>S.Tabletop?.Spatial?.Held;
        void RememberXRState()
        {
            xrStateReady=true;xrLastPhase=S.phase;xrLastStep=owner.Step;xrCoins=S.progress.data.coins;xrGoals=S.progress.data.goals;xrBest=S.progress.data.best;xrParts=S.parts.Count;
            xrNotice=S.Notice;xrLocale=ClubLocale.Generation;xrLastHeld=XRHeld;xrLastPreparationHeld=XRPreparationHeld;xrLastFriends=owner.Friends&&owner.Friends.Active;
            xrFill=S.fill;xrPressure=owner.PreparedPressure;xrLiquid=S.liquid?S.liquid.id:null;xrFallbackAt=Time.unscaledTime+.5f;
        }
        void TickXRResponsiveUI()
        {
            if(root==null||S.progress==null)return;
            BindXRNativeSurface();
            bool critical=!xrStateReady||xrRefreshPending||xrLastPhase!=S.phase||xrLastStep!=owner.Step||xrCoins!=S.progress.data.coins||xrGoals!=S.progress.data.goals||xrBest!=S.progress.data.best||xrParts!=S.parts.Count||xrNotice!=S.Notice||xrLocale!=ClubLocale.Generation||xrLastHeld!=XRHeld||xrLastPreparationHeld!=XRPreparationHeld||xrLastFriends!=(owner.Friends&&owner.Friends.Active);
            if(!xrPoke&&xrDocumentTouch)xrPoke=xrDocumentTouch.GetComponent<XRAnchoredUIPokeFilter>();
            bool gesture=XRPreparationHeld||xrPoke&&xrPoke.HasContact||xrReplayDragging||preparationPointer||browserPointer>=0;
            if(critical||Time.unscaledTime>=xrFallbackAt&&!gesture){xrRefreshPending=false;Refresh();}
            if(owner.CanAddPower&&(xrFill!=S.fill||xrPressure!=owner.PreparedPressure||xrLiquid!=(S.liquid?S.liquid.id:null)))
            {RefreshXRPreparationNow();xrFill=S.fill;xrPressure=owner.PreparedPressure;xrLiquid=S.liquid?S.liquid.id:null;}
            TickXRReplay(false);
            if(Time.unscaledTime<xrLiveAt)return;xrLiveAt=Time.unscaledTime+.05f;
            if(S.phase==SessionPhase.Flying||S.phase==SessionPhase.Result&&!owner.FlightCamera.ResultsReady)RefreshFlight(S.phase==SessionPhase.Result);
            if(S.phase==SessionPhase.Countdown){int n=Mathf.CeilToInt(S.CountdownRemaining);if(n!=xrCountdown){xrCountdown=n;Text("countdown",n.ToString());}}
            RefreshToast();if(owner.CanAssemble||owner.CanAddPower)RefreshMobileHud();
        }
        public void RefreshXRPreparationNow()
        {
            if(!xrWorkspace||!owner.CanAddPower)return;RefreshPreparation();RefreshPrimaryState(false,true,false,"");
            if(waterTab)Text("water-state",(S.liquid?S.liquid.title:"清水")+" · 起飞 "+(owner.Mass*1000).ToString("F0")+" g · 容器松手后归位");
        }
        void TickXRReplay(bool force)
        {
            var table=S.Tabletop;if(xrReplayTime==null||!table||!table.Reviewing)return;
            if(!xrReplayDragging)xrReplayTime.SetValueWithoutNotify(table.Duration>0?table.ReviewTime/table.Duration:0);
            if(!force&&Time.unscaledTime<xrReplayTextAt)return;xrReplayTextAt=Time.unscaledTime+.1f;
            xrReplayClock.text=table.ReviewTime.ToString("F1")+" / "+table.Duration.ToString("F1")+" 秒";xrReplayToggle.text=table.Playing?"暂停":"播放";
            (UIElement("xr-replay-detail") as Button)?.EnableInClassList("selected",table.DetailVisible);
        }
        void SetupXRContactFeedback()
        {
            Button ButtonFor(object target){var e=target as VisualElement;return e as Button??e?.GetFirstAncestorOfType<Button>();}
            void Set(Dictionary<int,Button> slots,int pointer,Button button,string style)
            {
                if(slots.TryGetValue(pointer,out var old)){if(old==button)return;slots.Remove(pointer);if(!slots.ContainsValue(old))old.RemoveFromClassList(style);}
                if(button!=null&&button.enabledInHierarchy){slots[pointer]=button;button.AddToClassList(style);}
            }
            root.RegisterCallback<PointerOverEvent>(e=>Set(xrHoverButtons,e.pointerId,ButtonFor(e.target),"xr-touch-hover"),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerOutEvent>(e=>Set(xrHoverButtons,e.pointerId,null,"xr-touch-hover"),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(e=>Set(xrPressButtons,e.pointerId,ButtonFor(e.target),"xr-touch-pressed"),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e=>Set(xrPressButtons,e.pointerId,null,"xr-touch-pressed"),TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(e=>{Set(xrPressButtons,e.pointerId,null,"xr-touch-pressed");Set(xrHoverButtons,e.pointerId,null,"xr-touch-hover");},TrickleDown.TrickleDown);
        }
        void ClearXRContactFeedback()
        {foreach(var b in xrHoverButtons.Values)b.RemoveFromClassList("xr-touch-hover");foreach(var b in xrPressButtons.Values)b.RemoveFromClassList("xr-touch-pressed");xrHoverButtons.Clear();xrPressButtons.Clear();}
    }
}
