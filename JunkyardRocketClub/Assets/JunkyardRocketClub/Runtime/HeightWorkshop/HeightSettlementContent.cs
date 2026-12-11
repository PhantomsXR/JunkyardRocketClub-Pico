using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Shared settlement copy for mobile and MR. This only reads the completed
    // report/progress; displaying or scrolling results never grants rewards.
    [Serializable]
    public sealed class HeightSettlementContent
    {
        public string Title,Status,Height,Record,Summary,Goal,Next,Growth,Changes,Measurements,Caution,NextTry,Moments,Observation,Points,RewardBreakdown,RewardDetails,PlotCaption,FlightMetrics;
        public bool ShowGrowth,ShowMoments;
        public HeightGoalOutcome GoalOutcome;
        public static float PlotTimeLimit(FlightReport before,FlightReport after)=>Mathf.Max(1,before?.duration??0,after?.duration??0);
        public static float PlotHeightLimit(FlightReport before,FlightReport after)=>Mathf.Max(5,before?.peak??0,after?.peak??0)*1.1f;
        static string EconomySummary(FlightReport report)
        {
            int spent=(report.materials?.operating??0)+(report.materials?.propellant??0)+(report.materials?.purchasedCost??0);
            return (report.supportFlight?"支援奖励 +":"试飞收入 +")+report.earnedCoins+" · 发射支出 −"+spent;
        }
        static string RecoverySummary(FlightReport report)
        {
            if(report.materials==null)return "";
            var items=report.materials.items;
            string summary="\n回收 "+items.Count(i=>i.state==MaterialReturn.Recovered)+" · 损失 "+report.MaterialLostCount+" · 消耗 "+report.MaterialConsumedCount;
            var missing=items.Where(i=>i.state==MaterialReturn.Damaged||i.state==MaterialReturn.Lost).GroupBy(i=>i.definitionId)
                .Select(g=>(ClubMaterialCatalog.Get(g.Key)?.title??g.Key)+" ×"+g.Count());
            string names=string.Join("、",missing);return summary+(names.Length>0?"\n需补充："+names:"");
        }
        public static HeightSettlementContent Build(HeightWorkshop owner,FlightReport report,FlightReport before)
        {
            var s=owner.session;var progress=s.progress;var catalog=s.shop.catalog;var focus=HeightExperimentGoals.ForReport(report);var reward=report.economyReward;
            string summary=report.Advice(s.Mission);
            var goalOutcome=focus.Outcome(report);
            if(focus.commission&&goalOutcome!=HeightGoalOutcome.Missed&&string.IsNullOrEmpty(report.BottleImpactStatus))summary=focus.Result(report);
            string status=report.supportFlight?"支援试飞":owner.Tutorial&&owner.Tutorial.JustCompleted?"已掌握试飞技巧":report.failure=="BOTTLE BURST"?"瓶体爆裂":report.DetachedCount>0?"有部件脱落":!string.IsNullOrEmpty(report.BottleImpactStatus)?report.BottleImpactStatus:report.MaterialLostCount>0?"有材料损失":report.wasRecord?"新的个人纪录":report.peak<.4f?"还没离架":report.WaterLanding?"落水回收":"试飞完成";
            float delta=report.peak-report.previousBestHeight;
            string evidence=!report.landed?"本次飞行提前结束，保留已有峰值。":report.DetachedCount>0?"有 "+report.DetachedCount+" 处结构失效。":report.SeparatedCount>0?"按预设完成了 "+report.SeparatedCount+" 次分离。":report.maximumAscentTilt>30?"上升出现明显偏斜。":"上升结构完整，没有明显翻滚。";
            string[] parts=(report.designRewards??new List<string>()).Select(id=>Array.Find(catalog,p=>p.id==id)?.title).Where(t=>t!=null).ToArray();
            int count=report.researchCompleted?.Count??0;bool advanced=ClubProgress.StageAt(report.previousBestHeight)!=progress.ClubStage;
            string research=string.Join("\n",(report.researchCompleted??new List<string>()).Select(id=>Array.Find(HeightCareerRules.Active.research,r=>r.id==id)).Where(r=>r!=null).Select(r=>HeightExperimentGoals.Research(r).title+" · "+progress.ResearchReward(r,catalog)));
            return new HeightSettlementContent
            {
                Title=report.design?.name??s.ActiveDesignName,Status=status,Height=report.peak.ToString("F1")+" m",
                Record=report.wasRecord?(report.previousBestHeight>.1f?"新纪录 +"+Mathf.Max(0,delta).ToString("F1")+" m":"第一份飞行纪录"):report.ComparableExperiment(before)?"较上次 "+(report.peak-before.peak).ToString("+0.0;-0.0;0.0")+" m":"个人纪录 "+progress.data.best.ToString("F1")+" m",
                Summary=summary,Goal=focus.Result(report),GoalOutcome=goalOutcome,Next=progress.ClubTitle+" · 下一次 · "+HeightExperimentGoals.Current(progress).title+"\n"+progress.NextClubReward(catalog),
                Growth=(advanced?"社团晋级 · "+progress.ClubStage.title:"")+(count>0?(advanced?"\n":"")+"完成 "+count+" 项研究":"")+(parts.Length>0?" · 获得 "+string.Join("、",parts)+"材料":""),ShowGrowth=advanced||count>0,
                Changes=report.ExperimentChangeText(before,catalog),Measurements=report.ExperimentMeasurements(before),Caution=before==null?"这次作为基准，下次保留其余设置再比较。":report.ComparisonCaution(before,catalog),
                NextTry="下次 · "+focus.NextTry(report,summary),Moments=string.Join("\n",report.ExperimentMoments(catalog).Select(m=>m.Caption)),ShowMoments=report.events.Count>0,
                Observation=evidence+"\n"+report.LandingAssessment+"\n"+report.MaterialSummary,Points="+"+report.earnedCoins+" 金币",
                RewardBreakdown=EconomySummary(report),
                RewardDetails=EconomySummary(report)+RecoverySummary(report),
                PlotCaption=before!=null?"实测高度 / 时间 · 实线本次，虚线上次":"首次实测高度 / 时间",
                FlightMetrics="飞行时间 "+report.duration.ToString("F1")+" s · 接地 "+report.landingSpeed.ToString("F1")+" m/s\n最大倾角 "+report.maximumAscentTilt.ToString("F0")+"° · 起飞质量 "+(report.launchMass*1000).ToString("F0")+" g"
            };
        }
    }
}
