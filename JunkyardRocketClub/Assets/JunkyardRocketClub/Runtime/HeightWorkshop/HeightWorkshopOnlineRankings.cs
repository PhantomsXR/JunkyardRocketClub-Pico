using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        Button rankingRetryUpload;
        public void RefreshOnlineChallenge()
        {
            var entry=root.Q<Button>("ranking-open");
            if(entry!=null){ClubLocaleView.Set(entry,owner.Rankings&&owner.Rankings.Participating?"挑战中":"俱乐部");entry.tooltip=owner.Rankings&&owner.Rankings.Participating?owner.Rankings.Challenge.title+" · 打开排行榜可返回自由工坊":"俱乐部排行榜";}
            if(rankingRetryUpload==null)
                rankingRetryUpload=ActionButton(root.Q("result-ranking-row"),"重试提交",()=>owner.Rankings.RetrySubmission(),"ranking-retry-upload","ranking-receipt");
            bool active=owner.Rankings&&owner.Rankings.Participating&&S.LastReport!=null&&S.phase==SessionPhase.Result;
            rankingRetryUpload.style.display=active&&!owner.Rankings.Source.TryGetReceipt(S.LastReport.flightId,out _)?DisplayStyle.Flex:DisplayStyle.None;
            RebuildBrowserForOnlineChallenge();Refresh();
        }
        void RebuildBrowserForOnlineChallenge(){builtCategory=(PartKind)(-1);ChooseCategory(category);}
    }
}
