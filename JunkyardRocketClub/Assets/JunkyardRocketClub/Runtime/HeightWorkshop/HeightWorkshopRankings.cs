using System;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        IHeightRankingSource rankingSource;CancellationTokenSource rankingCancel;int rankingRequest;
        VisualElement rankingView,rankingBody,rankingDetail,rankingFooter,rankingEmpty,rankingBanner,rankingAside,rankingList;
        ScrollView rankingScroll;HeightRankingPage rankingPage;HeightRankingPeriod rankingPeriod;HeightRankingRange rankingRange;
        Button rankingBack,rankingJoin,rankingWeek,rankingAll,rankingTop,rankingNear,rankingRefresh,rankingReceiptButton;
        string rankingScreen="board";VisualElement rankingPreviousFocus;
        public bool RankingOpen=>rankingView!=null&&modalOpen;
        public Action<HeightRankingChallenge> RankingChallengeRequested {get;set;}
        public void SetRankingSource(IHeightRankingSource source)
        {
            if(rankingSource!=null)rankingSource.Changed-=RankingChanged;
            rankingSource=source??new HeightRankingUnavailableSource();rankingSource.Changed+=RankingChanged;
            if(RankingOpen)ReadRankings();RefreshRankingReceipt();
        }
        void RankingChanged(){if(RankingOpen&&rankingScreen=="board")ReadRankings();RefreshRankingReceipt();}
        void SetupRankings()
        {
            root.styleSheets.Add(Resources.Load<StyleSheet>("HeightRankingStyles"));
            var top=root.Q("top-bar");var entry=ActionButton(top,"俱乐部",()=>OpenRankings(),"ranking-open","hud-button");
            entry.PlaceBehind(root.Q("collection-open"));entry.Add(new HeightIcon("trophy"));entry.AddToClassList("icon-button");entry.tooltip="俱乐部排行榜";
            var receiptRow=RankingElement(root.Q(className:"result-summary-copy"),"result-ranking-row","result-ranking-row");
            var details=root.Q("result-details");details.RemoveFromHierarchy();receiptRow.Add(details);
            rankingReceiptButton=ActionButton(receiptRow,"",OpenRankingForResult,"result-ranking","ranking-receipt");rankingReceiptButton.PlaceBehind(details);
            rankingReceiptButton.Add(new HeightIcon("trophy"));rankingReceiptButton.style.display=DisplayStyle.None;
            SetRankingSource(null);
        }
        Button RankingButton(VisualElement parent,string text,Action action,string name,string style,string icon=null)
        {
            var button=ActionButton(parent,text,action,name,style);
            if(icon!=null){button.Add(new HeightIcon(icon));button.AddToClassList("ranking-with-icon");}return button;
        }
        VisualElement RankingElement(VisualElement parent,string name,string style)
        {var e=new VisualElement{name=name};e.AddToClassList(style);parent.Add(e);return e;}
        public void OpenRankings()
        {
            if(owner.Rankings&&owner.Rankings.IdentityBusy){S.Notify("正在恢复排行榜账号，请稍候");return;}
            if(S.phase==SessionPhase.Flying||S.phase==SessionPhase.Countdown||S.IsTransferring)return;
            CloseMobileCategories();CancelSelection();if(CollectionOpen)collection.Close();
            OpenModal("俱乐部排行榜");root.Q("modal-dialog").AddToClassList("ranking-dialog");
            rankingView=RankingElement(root.Q("modal-dialog"),"ranking-view","ranking-shell");rankingScreen="board";
            var head=RankingElement(rankingView,"ranking-header","ranking-header");
            rankingBack=RankingButton(head,"",RankingBack,"ranking-back","ranking-close","back");rankingBack.tooltip="返回排行榜";rankingBack.style.display=DisplayStyle.None;
            var mark=RankingElement(head,null,"ranking-mark");mark.Add(new HeightIcon("trophy"));
            var titles=RankingElement(head,null,"ranking-titles");Label(titles,"JUNKYARD ROCKET CLUB","ranking-eyebrow");Label(titles,"俱乐部排行榜","ranking-title","ranking-title");
            RankingButton(head,"账号",OpenRankingAccount,"ranking-account","ranking-close","account");
            var close=RankingButton(head,Touch?"":"返回工作台",CloseModal,"ranking-close","ranking-close","close");close.tooltip="关闭排行榜，返回工作台";
            var tabs=RankingElement(rankingView,"ranking-periods","ranking-tabs");rankingWeek=RankingButton(tabs,"每周挑战",()=>ChangeRankingPeriod(HeightRankingPeriod.Weekly),"ranking-week","ranking-tab");rankingAll=RankingButton(tabs,"长期纪录",()=>ChangeRankingPeriod(HeightRankingPeriod.AllTime),"ranking-all","ranking-tab");
            rankingBody=RankingElement(rankingView,"ranking-body","ranking-body");rankingAside=RankingElement(rankingBody,"ranking-challenge","ranking-aside");
            rankingList=RankingElement(rankingBody,"ranking-list","ranking-list");var filter=RankingElement(rankingList,null,"ranking-filter");
            rankingTop=RankingButton(filter,"前 10 名",()=>ChangeRankingRange(HeightRankingRange.Top),"ranking-top","ranking-filter-button");rankingNear=RankingButton(filter,"我的附近",()=>ChangeRankingRange(HeightRankingRange.AroundPlayer),"ranking-near","ranking-filter-button");
            Label(filter,"","ranking-updated","ranking-updated");rankingRefresh=RankingButton(filter,"",ReadRankings,"ranking-refresh","ranking-refresh","redo");rankingRefresh.tooltip="刷新排行榜";
            rankingBanner=RankingElement(rankingList,"ranking-banner","ranking-banner");
            var columns=RankingElement(rankingList,"ranking-columns","ranking-columns");Label(columns,"名次","ranking-position");Label(columns,"玩家 / 作品","ranking-column-name");Label(columns,"最高高度","ranking-column-height");
            rankingScroll=new ScrollView(ScrollViewMode.Vertical){name="ranking-scroll",horizontalScrollerVisibility=ScrollerVisibility.Hidden};rankingScroll.AddToClassList("ranking-scroll");rankingList.Add(rankingScroll);
            rankingEmpty=RankingElement(rankingList,"ranking-empty","ranking-empty");rankingFooter=RankingElement(rankingList,"ranking-self","ranking-self");
            rankingDetail=RankingElement(rankingView,"ranking-detail","ranking-detail");rankingDetail.style.display=DisplayStyle.None;
            Label(rankingView,"点选记录查看作品 · 相同成绩并列","ranking-footnote");
            WorkshopControlSkin.Apply(rankingView,Touch);RefreshRankingLayout();ReadRankings();
        }
        void ChangeRankingPeriod(HeightRankingPeriod period){rankingPeriod=period;ReadRankings();}
        void ChangeRankingRange(HeightRankingRange range){rankingRange=range;ReadRankings();}
        async void ReadRankings()
        {
            if(!RankingOpen)return;
            rankingCancel?.Cancel();rankingCancel?.Dispose();rankingCancel=new CancellationTokenSource();var token=rankingCancel.Token;int request=++rankingRequest;
            var period=rankingPeriod;var range=rankingRange;RankingBoard();rankingPage=null;RenderRankingLoading();
            try
            {
                var response=await rankingSource.ReadAsync(period,range,token);
                if(token.IsCancellationRequested||request!=rankingRequest||!RankingOpen)return;
                rankingPage=response??new HeightRankingPage{state=HeightRankingState.Error};RenderRankings();
            }
            catch(OperationCanceledException){}
            catch(Exception)
            {if(token.IsCancellationRequested||request!=rankingRequest||!RankingOpen)return;rankingPage=new HeightRankingPage{state=HeightRankingState.Error};RenderRankings();}
        }
        void RankingSelected()
        {
            rankingWeek.EnableInClassList("selected",rankingPeriod==HeightRankingPeriod.Weekly);rankingAll.EnableInClassList("selected",rankingPeriod==HeightRankingPeriod.AllTime);
            rankingTop.EnableInClassList("selected",rankingRange==HeightRankingRange.Top);rankingNear.EnableInClassList("selected",rankingRange==HeightRankingRange.AroundPlayer);
        }
        void RenderRankingLoading()
        {
            RankingSelected();Clear(rankingScroll.contentContainer);Clear(rankingFooter);Clear(rankingBanner);Clear(rankingEmpty);
            rankingScroll.style.display=DisplayStyle.None;rankingFooter.style.display=DisplayStyle.None;rankingBanner.style.display=DisplayStyle.None;
            root.Q("ranking-columns").style.display=DisplayStyle.None;rankingEmpty.style.display=DisplayStyle.Flex;
            Label(rankingEmpty,"正在取回排名","ranking-empty-title");Label(rankingEmpty,"你可以随时返回工作台。","ranking-copy");BuildRankingChallenge(null);
            Text("ranking-updated","");
        }
        static bool ValidRankingEntry(HeightRankingEntry row)=>row!=null&&row.verified&&row.rank>0&&float.IsFinite(row.height)&&row.height>=0&&!string.IsNullOrEmpty(row.playerId);
        void RenderRankings()
        {
            if(!RankingOpen||rankingPage==null)return;RankingSelected();Clear(rankingScroll.contentContainer);Clear(rankingFooter);Clear(rankingEmpty);Clear(rankingBanner);
            var page=rankingPage;BuildRankingChallenge(page.challenge);var rows=(page.entries??Array.Empty<HeightRankingEntry>()).Where(ValidRankingEntry).Take(rankingRange==HeightRankingRange.Top?10:21).ToArray();
            bool readable=page.state==HeightRankingState.Ready||page.state==HeightRankingState.Offline;
            rankingScroll.style.display=readable&&rows.Length>0?DisplayStyle.Flex:DisplayStyle.None;root.Q("ranking-columns").style.display=readable&&rows.Length>0?DisplayStyle.Flex:DisplayStyle.None;
            rankingBanner.style.display=page.state==HeightRankingState.Offline||page.previewData?DisplayStyle.Flex:DisplayStyle.None;
            if(page.previewData)Label(rankingBanner,"编辑器测试数据 · 非在线排名","ranking-cache-copy");
            if(page.state==HeightRankingState.Offline)Label(rankingBanner,"当前离线 · 以下为上次查看的排名"+RankingTimestamp(page.updatedUtc),"ranking-cache-copy");
            Text("ranking-updated",page.state==HeightRankingState.Ready?"已更新"+RankingTimestamp(page.updatedUtc):"");
            foreach(var row in rows)
            {
                var entry=row;var b=ActionButton(rankingScroll.contentContainer,"",()=>ShowRankingEntry(entry),"ranking-entry-"+rankingScroll.contentContainer.childCount,"ranking-entry");
                b.EnableInClassList("mine",page.self!=null&&row.playerId==page.self.playerId);
                Label(b,row.rank.ToString(),"ranking-position").EnableInClassList("ranking-medal",row.rank<=3);
                string player=string.IsNullOrWhiteSpace(row.playerName)?"社员":row.playerName;
                Label(b,player.Substring(0,1),"ranking-avatar");var copy=RankingElement(b,null,"ranking-entry-copy");Label(copy,player,"ranking-player");Label(copy,string.IsNullOrWhiteSpace(row.workName)?"未命名作品":ClubLocale.Raw(row.workName),"ranking-work");
                Label(b,row.height.ToString("F1")+" m","ranking-height");b.Add(new HeightIcon("forward"));
                b.Query<VisualElement>().ForEach(e=>{if(e!=b)e.pickingMode=PickingMode.Ignore;});b.tooltip="查看 "+player+" 的作品";
            }
            rankingEmpty.style.display=readable&&rows.Length>0?DisplayStyle.None:DisplayStyle.Flex;
            if(page.state==HeightRankingState.Unavailable)
            {Label(rankingEmpty,"俱乐部排行榜尚未开放","ranking-empty-title");Label(rankingEmpty,"先打磨你的设计，个人纪录照常保存。","ranking-copy");}
            else if(page.state==HeightRankingState.Error)
            {Label(rankingEmpty,"暂时没连上俱乐部","ranking-empty-title");Label(rankingEmpty,"试飞照常。稍后再来看看排名。","ranking-copy");RankingButton(rankingEmpty,"重新连接",ReadRankings,"ranking-reconnect","ranking-secondary","redo");}
            else if(rows.Length==0)
            {Label(rankingEmpty,rankingRange==HeightRankingRange.AroundPlayer&&!ValidRankingEntry(page.self)?"还没有你的挑战成绩":"第一份纪录，等你来写。","ranking-empty-title");Label(rankingEmpty,"完成有效挑战并验证后，才会显示正式排名。","ranking-copy");}
            rankingFooter.style.display=DisplayStyle.Flex;
            if(readable&&ValidRankingEntry(page.self))
            {
                Label(rankingFooter,"我","ranking-tiny-label");Label(rankingFooter,page.self.rank+" 名","ranking-my-rank");var copy=RankingElement(rankingFooter,null,"ranking-my-copy");Label(copy,rankingPeriod==HeightRankingPeriod.Weekly?"我的本周最佳":"我的长期最佳","ranking-my-title");
                string hint=page.state==HeightRankingState.Offline?"上次同步的成绩":page.nextHeight.HasValue&&float.IsFinite(page.nextHeight.Value)?"距上一名还差 "+Mathf.Max(0,page.nextHeight.Value-page.self.height).ToString("F1")+" m":"继续刷新自己的纪录";
                Label(copy,hint,"ranking-my-hint");Label(rankingFooter,page.self.height.ToString("F1")+" m","ranking-my-height");
            }
            else
            {var copy=RankingElement(rankingFooter,null,"ranking-my-copy");Label(copy,"尚未参与排名","ranking-my-title");Label(copy,"自由试飞成绩不计入挑战榜","ranking-my-hint");Label(rankingFooter,"个人纪录 "+S.progress.data.best.ToString("F1")+" m","ranking-local-height");}
            RefreshRankingLayout();
        }
        static string RankingTimestamp(string utc)
        {return DateTimeOffset.TryParse(utc,out var time)?" · "+time.ToLocalTime().ToString("HH:mm"):"";}
        void BuildRankingChallenge(HeightRankingChallenge challenge)
        {
            Clear(rankingAside);Label(rankingAside,rankingPeriod==HeightRankingPeriod.Weekly?"本周挑战":"标准挑战 · 长期纪录","ranking-kicker");
            Label(rankingAside,challenge?.title??"一起，向上","ranking-challenge-title");Label(rankingAside,challenge?.summary??"相同材料，相同预算。\n用设计超越自己的纪录。","ranking-challenge-copy");
            if(!Touch){VisualElement art=challenge?.referenceDesign!=null?new Image{image=thumbnails.Get(challenge.referenceDesign),scaleMode=ScaleMode.ScaleToFit}:new HeightIcon("Bottle");art.AddToClassList("ranking-challenge-art");rankingAside.Add(art);}
            var chips=RankingElement(rankingAside,null,"ranking-chips");Label(chips,challenge?.materialPool??"共同材料池","ranking-chip");Label(chips,challenge!=null?"预算 "+challenge.budget:"同预算","ranking-chip");
            if(challenge!=null)Label(chips,"气压 ≤ "+challenge.maximumPressure.ToString("F0"),"ranking-chip");
            string end="个人解锁不影响参赛材料";
            if(challenge!=null&&DateTimeOffset.TryParse(challenge.endsUtc,out var deadline)&&rankingPeriod==HeightRankingPeriod.Weekly)
            {var remaining=deadline-DateTimeOffset.UtcNow;end=(remaining.TotalSeconds>0?"距结束 "+Math.Max(0,(int)remaining.TotalDays)+" 天 "+remaining.Hours+" 小时":"本期已结束")+"\n"+end;}
            Label(rankingAside,end,"ranking-deadline");RankingElement(rankingAside,null,"ranking-aside-spacer");
            bool active=challenge!=null&&rankingPage?.state==HeightRankingState.Ready&&RankingChallengeRequested!=null&&(!DateTimeOffset.TryParse(challenge.endsUtc,out var expires)||rankingPeriod==HeightRankingPeriod.AllTime||expires>DateTimeOffset.UtcNow);
            if(owner.Rankings&&owner.Rankings.Participating)
            {RankingButton(rankingAside,"返回自由工坊",()=>{CloseModal();owner.Rankings.Leave();},"ranking-leave","ranking-primary","back");return;}
            rankingJoin=RankingButton(rankingAside,active?"参加挑战":"挑战暂未开放",()=>{var item=rankingPage?.challenge;if(item==null||RankingChallengeRequested==null)return;CloseModal();RankingChallengeRequested(item);},"ranking-join","ranking-primary","play");rankingJoin.SetEnabled(active);
            RankingButton(rankingAside,"规则与材料",ShowRankingRules,"ranking-rules","ranking-rules","help");
        }
        void RankingBoard()
        {
            rankingScreen="board";rankingBody.style.display=DisplayStyle.Flex;root.Q("ranking-periods").style.display=DisplayStyle.Flex;rankingDetail.style.display=DisplayStyle.None;rankingBack.style.display=DisplayStyle.None;Text("ranking-title","俱乐部排行榜");
        }
        void RankingBack()
        {if(rankingScreen=="board"){CloseModal();return;}RankingBoard();if(rankingPreviousFocus?.panel!=null)rankingPreviousFocus.Focus();}
        void RankingDetail(string title)
        {
            rankingPreviousFocus=root.focusController?.focusedElement as VisualElement;rankingScreen=title;rankingBody.style.display=DisplayStyle.None;root.Q("ranking-periods").style.display=DisplayStyle.None;
            Clear(rankingDetail);rankingDetail.style.display=DisplayStyle.Flex;rankingBack.style.display=DisplayStyle.Flex;Text("ranking-title",title);rankingBack.Focus();
        }
        void ShowRankingEntry(HeightRankingEntry entry)
        {
            RankingDetail("作品记录");var art=RankingElement(rankingDetail,null,"ranking-preview");
            if(entry.design!=null){art.Add(new Image{image=thumbnails.Get(entry.design),scaleMode=ScaleMode.ScaleToFit});}else art.Add(new HeightIcon("Bottle"));
            var scroll=new ScrollView(ScrollViewMode.Vertical){name="ranking-detail-scroll",horizontalScrollerVisibility=ScrollerVisibility.Hidden};scroll.AddToClassList("ranking-detail-copy");rankingDetail.Add(scroll);
            Label(scroll,"第 "+entry.rank+" 名 · "+entry.playerName,"ranking-kicker");Label(scroll,entry.workName==null?"未命名作品":ClubLocale.Raw(entry.workName),"ranking-detail-title");Label(scroll,entry.height.ToString("F1")+" m","ranking-detail-height");Label(scroll,"同规则下的已验证成绩。","ranking-copy");
            var specs=RankingElement(scroll,null,"ranking-specs");foreach(var item in new[]{"气体\n"+entry.gas,"装水比例\n"+(entry.fill*100).ToString("F0")+"%","结构\n"+entry.structure,"预算使用\n"+entry.budgetUsed+" / "+(rankingPage.challenge?.budget.ToString()??"—")})Label(specs,item,"ranking-spec");
            WorkshopControlSkin.Apply(rankingDetail,Touch);
        }
        void ShowRankingRules()
        {
            RankingDetail("规则与材料");var scroll=new ScrollView(ScrollViewMode.Vertical){name="ranking-rules-scroll",horizontalScrollerVisibility=ScrollerVisibility.Hidden};scroll.AddToClassList("ranking-rule-scroll");rankingDetail.Add(scroll);
            Label(scroll,"每个人，从同一张工作台开始。","ranking-detail-title");var c=rankingPage?.challenge;
            Label(scroll,c==null?"挑战将在开放后公布材料与规则。":"共同材料池："+c.materialPool+"\n预算 "+c.budget+" · 气压上限 "+c.maximumPressure.ToString("F0")+"\n气体："+c.gasDescription+" · 液体："+c.liquidDescription,"ranking-rule-copy");
            Label(scroll,"可反复试飞，保留本期最高的已验证成绩。\n同分并列；规则发生变化时单独开榜。\n正式挑战需要在线确认；离线时仍可自由试飞。","ranking-rule-copy");
            if(c!=null)Label(scroll,"本期材料\n"+c.materials,"ranking-rule-copy");WorkshopControlSkin.Apply(rankingDetail,Touch);
        }
        void RefreshRankingLayout()
        {
            if(!RankingOpen)return;float height=hud.resolvedStyle.height,width=hud.resolvedStyle.width;
            var account=root.Q<Button>("ranking-account");if(account!=null){ClubLocaleView.Set(account,width<560?"":"账号");account.tooltip="排行榜账号与设备关联";}
            rankingView.EnableInClassList("ranking-touch",Touch);rankingView.EnableInClassList("ranking-short",height<650||Touch);rankingView.EnableInClassList("ranking-narrow",width<670);rankingView.EnableInClassList("ranking-tight",height<340);rankingView.EnableInClassList("ranking-tiny",width<560);
        }
        void ResetRankingPresentation()
        {
            rankingRequest++;rankingCancel?.Cancel();rankingCancel?.Dispose();rankingCancel=null;
            if(rankingView!=null){Clear(rankingView);rankingView.RemoveFromHierarchy();rankingView=null;}rankingPage=null;rankingPreviousFocus=null;
        }
        void OpenRankingForResult()
        {
            var report=S.LastReport;
            if(report!=null&&rankingSource.TryGetReceipt(report.flightId,out var receipt)&&receipt!=null&&receipt.flightId==report.flightId&&receipt.physicsVersion==report.physicsVersion)
            {rankingPeriod=receipt.period;rankingRange=HeightRankingRange.AroundPlayer;}
            OpenRankings();
        }
        void RefreshRankingReceipt()
        {
            if(rankingReceiptButton==null)return;var report=S.LastReport;HeightRankingReceipt receipt=null;
            bool found=report!=null&&rankingSource!=null&&rankingSource.TryGetReceipt(report.flightId,out receipt)&&receipt!=null&&receipt.flightId==report.flightId&&receipt.physicsVersion==report.physicsVersion&&!string.IsNullOrEmpty(receipt.challengeId);
            bool valid=!resultExpanded&&found&&(receipt.state==HeightRankingReceiptState.Rejected||receipt.state==HeightRankingReceiptState.Pending||receipt.state==HeightRankingReceiptState.Verified&&receipt.rank>0&&float.IsFinite(receipt.height)&&receipt.height>=0);
            rankingReceiptButton.style.display=valid?DisplayStyle.Flex:DisplayStyle.None;if(!valid)return;
            string text=receipt.state==HeightRankingReceiptState.Rejected?"未通过核验 · 本次成绩未入榜":receipt.state==HeightRankingReceiptState.Pending?"成绩验证中 · 确认后显示排名":(receipt.period==HeightRankingPeriod.Weekly?"本周第 ":"长期第 ")+receipt.rank+" 名";
            if(receipt.state==HeightRankingReceiptState.Verified&&receipt.nextHeight.HasValue&&float.IsFinite(receipt.nextHeight.Value))text+=" · 距上一名 "+Mathf.Max(0,receipt.nextHeight.Value-receipt.height).ToString("F1")+" m";
            rankingReceiptButton.tooltip=text;
            if(Touch&&root.Q(className:"result-summary-copy").resolvedStyle.width<360)text=receipt.state==HeightRankingReceiptState.Rejected?"未通过核验":receipt.state==HeightRankingReceiptState.Pending?"成绩验证中":(receipt.period==HeightRankingPeriod.Weekly?"本周第 ":"长期第 ")+receipt.rank+" 名";
            ClubLocaleView.Set(rankingReceiptButton,text);rankingReceiptButton.EnableInClassList("pending",receipt.state==HeightRankingReceiptState.Pending);
        }
        void ReleaseRankingSource()
        {rankingCancel?.Cancel();rankingCancel?.Dispose();if(rankingSource!=null)rankingSource.Changed-=RankingChanged;}
    }
}
