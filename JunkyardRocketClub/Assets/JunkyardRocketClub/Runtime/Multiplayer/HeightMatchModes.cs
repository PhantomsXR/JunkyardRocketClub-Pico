using System;
using System.Collections.Generic;
using System.Linq;
namespace JunkyardRocketClub.Multiplayer
{
    // Zero preserves the existing three-round game and old serialized fixtures.
    public enum HeightMatchMode { ClassicBudget,HeightChallenge,Elimination,TeamCoop,Efficiency,ScrapDraft }
    public static class HeightMatchModes
    {
        public static readonly HeightMatchMode[] Choices={HeightMatchMode.HeightChallenge,HeightMatchMode.Elimination,HeightMatchMode.TeamCoop,HeightMatchMode.Efficiency,HeightMatchMode.ScrapDraft,HeightMatchMode.ClassicBudget};
        public static bool Valid(HeightMatchMode mode)=>Enum.IsDefined(typeof(HeightMatchMode),mode);
        public static string Name(HeightMatchMode m)=>m switch{HeightMatchMode.ScrapDraft=>"废品争夺赛",HeightMatchMode.HeightChallenge=>"高度争霸赛",HeightMatchMode.Elimination=>"改装淘汰赛",HeightMatchMode.TeamCoop=>"双人合作赛 · 2v2",HeightMatchMode.Efficiency=>"极限预算赛",_=>"三轮预算大师"};
        public static int Budget(HeightMatchMode m,int round)=>m==HeightMatchMode.ScrapDraft?300:m==HeightMatchMode.TeamCoop?200:m==HeightMatchMode.Elimination?100+30*Math.Max(0,round-1):100;
        public static int RoundLimit(HeightMatchMode m)=>m==HeightMatchMode.ClassicBudget?3:m==HeightMatchMode.Elimination?5:1;
        public static double BuildSeconds(HeightMatchMode m,int round)=>m==HeightMatchMode.TeamCoop?300:round==1?180:120;
        public static string Description(HeightMatchMode m)=>m switch
        {
            HeightMatchMode.ScrapDraft=>"共享有限材料，蛇形顺序轮流选取，共六轮。首轮选瓶身、第二轮选喷口，之后自由选材；尾翼一包三片。每手 15 秒，超时自动选择。选完后各自搭建 3 分钟，只能使用已选数量；拆下可再用，共同发射比最高高度。",
            HeightMatchMode.HeightChallenge=>"每人 100 金币，3 分钟 DIY。共同发射，以最高高度判胜；同高并列。",
            HeightMatchMode.Elimination=>"首轮 100 金币，此后每轮追加 30。保留主瓶改装，拆件退还全价；末位淘汰并可观赛。同高先比较低花费，再比较历史最高，仍相同则本轮不淘汰；最多 5 轮。未提交视为末位。",
            HeightMatchMode.TeamCoop=>"必须 4 人，A/B 两队各 2 人。每队共用 200 金币、5 分钟和一枚火箭。交接改装权，共享设计；改装者先提交，队友再确认同一版本。两队共同发射，以高度判胜。",
            HeightMatchMode.Efficiency=>"每人最多 100 金币，3 分钟。以最高高度 ÷ 实际装机金币排名（m/金币），拆下的部件不计费。同效率先比较高度，再比较低花费；仍相同并列。",
            _=>"每轮 100 金币，3 / 2 / 2 分钟，三轮累计积分。4 人 5/3/2/1；3 人 5/3/1；2 人 3/1。同高并列。总分相同依次比较总高度、单次最高。"
        };
        public static string ReplayKey(HeightMatchSnapshot s,HeightMatchMember p)=>s.mode==HeightMatchMode.TeamCoop?"team-"+p.team:p.id;
        public static IEnumerable<string> ReplayKeys(HeightMatchSnapshot s)=>s.members.Where(p=>p.submitted).Select(p=>ReplayKey(s,p)).Distinct();
        public static IEnumerable<HeightMatchMember> Competitors(HeightMatchSnapshot s)=>s.mode==HeightMatchMode.TeamCoop?s.members.GroupBy(p=>p.team).Select(g=>g.First()):s.members;
        // Negative means a ranks before b. Integer cross-products avoid rounded efficiency ties.
        public static int Compare(HeightMatchSnapshot s,HeightMatchMember a,HeightMatchMember b,bool final)
        {
            if(s.mode==HeightMatchMode.ClassicBudget&&final)
            {int c=b.totalPoints.CompareTo(a.totalPoints);if(c!=0)return c;c=b.totalHeight.CompareTo(a.totalHeight);return c!=0?c:b.bestHeight.CompareTo(a.bestHeight);}
            if(s.mode==HeightMatchMode.Elimination)
            {if(final){int c=b.eliminatedRound.CompareTo(a.eliminatedRound);if(a.eliminated!=b.eliminated)return a.eliminated?1:-1;if(c!=0)return c;}
                if(a.submitted!=b.submitted)return a.submitted?-1:1;
                int h=b.roundScore.CompareTo(a.roundScore);if(h!=0)return h;h=a.goldUsed.CompareTo(b.goldUsed);return h!=0?h:b.priorBest.CompareTo(a.priorBest);}
            if(a.submitted!=b.submitted)return a.submitted?-1:1;
            if(s.mode==HeightMatchMode.Efficiency)
            {long left=(long)a.roundScore*Math.Max(1,b.goldUsed),right=(long)b.roundScore*Math.Max(1,a.goldUsed);int c=right.CompareTo(left);if(c!=0)return c;int h=b.roundScore.CompareTo(a.roundScore);return h!=0?h:a.goldUsed.CompareTo(b.goldUsed);}
            return b.roundScore.CompareTo(a.roundScore);
        }
        public static int Place(HeightMatchSnapshot s,HeightMatchMember p,bool final)=>1+Competitors(s).Count(q=>Compare(s,q,p,final)<0);
        public static string Efficiency(HeightMatchMember p)=>p.submitted&&p.goldUsed>0?(p.roundScore*.1d/p.goldUsed).ToString("F2")+" m/金币":"—";
    }
}
