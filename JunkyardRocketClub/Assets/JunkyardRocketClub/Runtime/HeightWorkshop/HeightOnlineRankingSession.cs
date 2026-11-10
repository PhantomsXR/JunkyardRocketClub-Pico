using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Challenge saves are isolated from the player's career and free workshop blueprint.
    public sealed class HeightOnlineRankingSession:MonoBehaviour
    {
        HeightWorkshop owner;
        HeightOnlineRankingSource source;
        ClubProgress freeProgress;
        SavedDesign freeDesign;
        float freeBest;
        HeightRankingChallenge challenge;
        HeightRankingTicket ticket;
        string submitted;
        public bool IdentityBusy {get;set;}
        public bool Participating=>challenge!=null;
        public ClubProgress PermanentProgress=>freeProgress??S.progress;
        public HeightRankingChallenge Challenge=>challenge;
        public bool Allows(RocketPartDefinition part)=>!Participating||challenge.allowedParts!=null&&challenge.allowedParts.Contains(part.id);
        public HeightOnlineRankingSource Source=>source;
        WorkshopSession S=>owner.session;
        public void Setup(HeightWorkshop workshop)
        {
            owner=workshop;
            ReconnectSource();if(owner.UI)owner.UI.RankingChallengeRequested=Enter;
        }
        public void ReconnectSource()
        {
            source?.Dispose();var text=Resources.Load<TextAsset>("HeightOnlineRankings");
            source=new HeightOnlineRankingSource(text?JsonUtility.FromJson<HeightOnlineRankingSettings>(text.text):null);
            owner.UI?.SetRankingSource(source);
        }
        public void Enter(HeightRankingChallenge selected)
        {
            if(selected?.referenceDesign==null)return;
            if(S.phase==SessionPhase.Result)S.Retry();
            if(!S.CanEdit||owner.Step!=HeightStep.Assembly){S.Notify("请先返回组装台，再参加挑战");return;}
            if(Participating)Leave();
            S.SaveBlueprint();freeProgress=S.progress;freeDesign=S.CaptureDesign();freeBest=S.bestHeight;
            // Loan materials never unlock the real career inventory or pay out real coins.
            S.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"height-ranked-session-"+Guid.NewGuid().ToString("N")+".json"),true);
            S.progress.IsolateEconomy();
            S.progress.data.coins=0;S.progress.data.owned=new System.Collections.Generic.List<string>();
            S.progress.data.tutorialSkipped=true;S.progress.data.waterRocketHelpIntroduced=true;
            S.bestHeight=0;S.ClearAssembly();S.ReloadFlightReports();challenge=selected;ticket=null;submitted=null;
            if(!S.RestoreDesign(selected.referenceDesign)){Leave();S.Notify("挑战蓝图无法读取，请刷新排行榜");return;}
            S.ResetDesignHistory();owner.UI?.RefreshOnlineChallenge();S.Notify("已进入标准挑战 · 水 / 空气或氮气 · 60 预算 · 48 气压");
        }
        public void Leave()
        {
            if(!Participating)return;
            if(S.phase==SessionPhase.Result)S.Retry();
            if(owner.Step==HeightStep.Power)owner.Back();
            if(!S.CanEdit){S.Notify("返回组装台后可退出挑战");return;}
            S.ClearAssembly();S.progress=freeProgress;S.bestHeight=freeBest;challenge=null;ticket=null;submitted=null;
            if(freeDesign?.saved==true)S.RestoreDesign(freeDesign);
            S.ReloadFlightReports();S.shop.Refresh();S.ResetDesignHistory();owner.UI?.RefreshOnlineChallenge();S.Notify("已返回自由工坊，原设计已恢复");
        }
        public async Task LockAsync(FlightReport report)
        {
            if(!Participating)return;
            ticket=await source.PrepareAsync(report,challenge,challenge.id.EndsWith("-all",StringComparison.Ordinal)?HeightRankingPeriod.AllTime:HeightRankingPeriod.Weekly);
            if(ticket.flightId!=report.flightId||ticket.physicsVersion!=FlightReport.CurrentPhysicsVersion)throw new InvalidOperationException("挑战物理版本已更新，请刷新排行榜");
        }
        void Update()
        {
            if(!Participating||ticket==null||S.phase!=SessionPhase.Result||S.LastReport?.flightId!=ticket.flightId||submitted==ticket.flightId)return;
            submitted=ticket.flightId;Submit(submitted);
        }
        async void Submit(string flight)
        {
            try{await source.SubmitAsync(flight);if(this)owner.UI?.RefreshOnlineChallenge();}
            catch(OperationCanceledException){}
            catch{if(this){S.Notify("挑战成绩尚未送达，联网后点“重试提交”");owner.UI?.RefreshOnlineChallenge();}}
        }
        public void RetrySubmission(){if(ticket!=null&&S.LastReport?.flightId==ticket.flightId)Submit(ticket.flightId);}
        void OnDestroy(){source?.Dispose();if(freeProgress!=null&&owner&&owner.session)S.progress=freeProgress;}
    }
}
