namespace JunkyardRocketClub
{
    public static class ClubText
    {
        static readonly string[] Names={"轻量瓶","耐压瓶","纸杯头锥","小尾翼","大尾翼","细喷嘴","宽喷嘴","接缝胶带","纤细瓶","加长瓶","加固瓶","竞速瓶","圆头锥","尖头锥","竞速头锥","纸板尾翼","后掠尾翼","短尾翼","竞速尾翼","均衡喷嘴","高速喷嘴","小配重","大配重","加固胶带"};
        public static string Part(RocketPartDefinition p){return int.TryParse(p.id.Length>=2?p.id.Substring(0,2):"",out var n)&&n>0&&n<=Names.Length?Names[n-1]:p.title;}
        public static string Advice(string failure)=>failure=="BOTTLE BURST"?"瓶体爆裂：减少打气，或换耐压瓶。":failure=="LOW THRUST"?"推力不足：少装液体，或换宽喷嘴。":failure=="FIN DETACHED"?"尾翼脱落：降低压力，或换强韧尾翼。":failure=="UNSTABLE BUILD"||failure=="SPIRAL"?"飞行偏斜：把尾翼移到下部并均匀分布。":"改变液体、尾翼位置或气压，比较下一次飞行。";
    }
}
