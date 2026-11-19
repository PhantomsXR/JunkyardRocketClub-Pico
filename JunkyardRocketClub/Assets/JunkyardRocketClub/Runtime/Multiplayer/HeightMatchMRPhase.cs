using System.Linq;
namespace JunkyardRocketClub.Multiplayer
{
    // Presentation only: match authority, readiness and scoring remain shared.
    public static class HeightMatchMRPhase
    {
        public static bool Native(HeightMatchPhase phase)=>phase is HeightMatchPhase.Computing or HeightMatchPhase.Buffering or HeightMatchPhase.Countdown or HeightMatchPhase.Flying or HeightMatchPhase.Results or HeightMatchPhase.Complete or HeightMatchPhase.Closed;
    }
    public static class HeightMatchResultCopy
    {
        public static string Caption(HeightMatchSnapshot s)=>s.mode==HeightMatchMode.Efficiency?"你的高度／金币效率":s.mode==HeightMatchMode.TeamCoop?"你们的最高高度":s.mode==HeightMatchMode.ClassicBudget&&s.phase==HeightMatchPhase.Complete?"你的总积分":"你的本轮最高";
        public static string Metric(HeightMatchSnapshot s,HeightMatchMember p)=>s.mode==HeightMatchMode.Efficiency?(p.submitted&&p.goldUsed>0?(p.roundScore*.1d/p.goldUsed).ToString("F2"):"—"):s.mode==HeightMatchMode.ClassicBudget&&s.phase==HeightMatchPhase.Complete?p.totalPoints+" 积分":p.submitted?(p.roundScore*.1f).ToString("F1")+" m":"—";
        public static string Place(HeightMatchSnapshot s,HeightMatchMember p)=>p.eliminated?"第 "+p.eliminatedRound+" 轮淘汰":!p.submitted?"未提交设计":(s.phase==HeightMatchPhase.Complete?"本局第 ":"本轮第 ")+HeightMatchModes.Place(s,p,s.phase==HeightMatchPhase.Complete)+" 名";
        public static string Bonus(HeightMatchSnapshot s,HeightMatchMember p)=>s.mode==HeightMatchMode.Efficiency?"高度 "+(p.roundScore*.1f).ToString("F1")+" m\n花费 "+p.goldUsed+" 金币":s.mode==HeightMatchMode.ClassicBudget?s.phase==HeightMatchPhase.Complete?"最高 "+(p.bestHeight*.1f).ToString("F1")+" m":"+"+p.roundPoints+" 积分":s.mode==HeightMatchMode.Elimination?s.reason??"保留原火箭继续改装":s.mode==HeightMatchMode.ScrapDraft?"共享材料 · 自己的造法":"花费 "+p.goldUsed+" / "+s.Budget+" 金币";
        public static string MetricHeading(HeightMatchSnapshot s)=>s.mode==HeightMatchMode.Efficiency?"效率":s.mode==HeightMatchMode.ClassicBudget&&s.phase==HeightMatchPhase.Complete?"总积分":"最高高度";
        public static string SecondaryHeading(HeightMatchSnapshot s)=>s.mode==HeightMatchMode.ClassicBudget?s.phase==HeightMatchPhase.Complete?"最高高度":"本轮积分":s.mode==HeightMatchMode.ScrapDraft?"已选材料":"金币";
        public static string RowMetric(HeightMatchSnapshot s,HeightMatchMember p)=>s.mode==HeightMatchMode.Efficiency?HeightMatchModes.Efficiency(p):s.mode==HeightMatchMode.ClassicBudget&&s.phase==HeightMatchPhase.Complete?p.totalPoints.ToString():p.submitted||p.eliminated?(p.roundScore*.1f).ToString("F1")+" m":"未提交";
        public static string RowSecondary(HeightMatchSnapshot s,HeightMatchMember p)=>s.mode==HeightMatchMode.ClassicBudget?s.phase==HeightMatchPhase.Complete?(p.bestHeight*.1f).ToString("F1")+" m":"+"+p.roundPoints:s.mode==HeightMatchMode.ScrapDraft?p.materials.Sum(m=>m.quantity).ToString():p.goldUsed.ToString();
        public static bool HasTotal(HeightMatchSnapshot s)=>s.mode==HeightMatchMode.ClassicBudget&&s.phase!=HeightMatchPhase.Complete;
    }
}
