namespace JunkyardRocketClub
{
    // Shared by the shipped mobile lesson and the MR presentation.
    public static class HeightWaterRocketLessonContent
    {
        public static readonly string[] Stages={"1 · 储能","2 · 喷射","3 · 惯性"};
        public static readonly string[] Titles={"空气储能，水提供喷射质量","水向下喷，火箭向上飞","喷射结束，还能继续上升"};
        public static readonly string[] Descriptions={"打气使瓶内空气压缩。水不靠燃烧提供能量；释放时，空气膨胀，把水从喷嘴推出。","水排出时，空气空间增大，压力逐渐降低；火箭也因为排出水而变轻。","水排尽后，余气还能提供短暂推力。压力平衡后，火箭依靠惯性爬升，再受重力与阻力影响回落。"};
        public static readonly string[] Keys={"空气储能 · 水是推进介质","喷流向下 ↓    火箭受推向上 ↑","惯性向上 ↑    重力向下 ↓"};
        public static string Tradeoff(float fill)=>fill<.2f?"水较少：可喷出的水少，整体也更轻。":fill>.6f?"水较多：更重，留给压缩空气的空间更小。":"水与空气需要取舍，通过试飞寻找合适的水量。";
    }
}
