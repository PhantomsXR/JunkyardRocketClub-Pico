using System;
using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed class HeightExperimentGoal
    {
        public string id,title,conditions;public float height;public int coins;public HeightResearch research;
        public bool Meets(FlightReport report)=>report!=null&&report.HasFlight&&(research!=null?research.Meets(report):report.peak>=height);
        public string Result(FlightReport report)
        {
            if(report==null||!report.HasFlight)return "未取得完整测量，调整后再试。";
            var missing=new List<string>();
            if(report.peak<height)missing.Add("高度还差 "+(height-report.peak).ToString("F1")+" m");
            if(research!=null)
            {
                if(report.buildCost>research.maxCost)missing.Add("成本超出 "+(report.buildCost-research.maxCost));
                if(report.launchMass>research.maxMass)missing.Add("质量超出 "+((report.launchMass-research.maxMass)*1000).ToString("F0")+" g");
                if(report.maximumAscentTilt>research.maxTilt)missing.Add("上升倾角 "+report.maximumAscentTilt.ToString("F0")+"° / "+research.maxTilt.ToString("F0")+"°");
                if(report.DetachedCount>research.maxDetached)missing.Add("结构失效 "+report.DetachedCount+" 处");
                if(report.SeparatedCount>research.maxSeparated)missing.Add("本项要求不分离");
                if(research.requiresGasPhase&&report.gasPoweredDuration<=.01f)missing.Add("还需观察完整的气体推进阶段");
                if(!string.IsNullOrEmpty(research.requiredPart)&&!report.HasPart(research.requiredPart))missing.Add("还未安装本项实验部件");
                if(research.minimumFins>0&&report.FinsOnMount(research.requiredPart)<research.minimumFins)missing.Add("同一瓶体需要 "+research.minimumFins+" 片尾翼");
                if(research.minIgnitionDelay>0&&report.IgnitionThrough(research.requiredPart)<research.minIgnitionDelay)missing.Add("副瓶需经延时阀在 "+research.minIgnitionDelay.ToString("F1")+" s 后实际启动");
                if(research.minBottles>0&&(report.BottleCount==int.MaxValue||report.BottleCount<research.minBottles))missing.Add("需要至少 "+research.minBottles+" 个瓶体");
                if(report.SeparatedCount<research.minSeparated)missing.Add("需要完成自动分离");
                if(!string.IsNullOrEmpty(research.gasId)&&RocketGasDefinition.Normalize(report.launchSpec.gasId)!=research.gasId)missing.Add("使用"+RocketGasDefinition.Get(research.gasId).title);
                if(!string.IsNullOrEmpty(research.comparison)&&report.comparisonType!=research.comparison)missing.Add(research.comparison=="repeat"?"保持同一造法与设置，完整复测一次":"只改变"+research.comparison+"，两次都完整飞过 10 m");
                if(report.BottleCount>research.maxBottles)missing.Add("瓶体 "+report.BottleCount+" / "+research.maxBottles);
            }
            return missing.Count==0?"✓ 完成 · "+title:title+"\n"+string.Join(" · ",missing);
        }
        public string NextTry(FlightReport report,string flightAdvice)
        {
            // A structural failure takes priority over optimizing a challenge constraint.
            if(research==null||!report.HasFlight||report.DetachedCount>0||!string.IsNullOrEmpty(report.failure))return flightAdvice;
            if(!string.IsNullOrEmpty(research.comparison))return research.comparison=="repeat"?"用原样再飞保留全部设置；两次均完整飞过 10 m 即可。":"保留其余设置，只改变液量；高低都可以，比较两次完整试飞的结果。";
            if(!string.IsNullOrEmpty(research.gasId))return "在准备步骤的高级气体实验中选择"+RocketGasDefinition.Get(research.gasId).title+"，再重新充气试飞。";
            if(research.id=="double")return "用短连接器接上第二个瓶体，保留连接，比较增重与储气空间。";
            if(research.id=="separate")return "设置快拆结构的自动分离；先保证完整飞行，再微调分离时机。";
            if(research.id=="gas-baseline")return "保持瓶体、喷口和气压，只改一档水量；比较水流与气体推进各持续多久。";
            if(research.id=="rear-fin")return !report.HasPart("U03")||report.FinsOnMount("U03")<3?
                "在同一瓶体装好延长座和 3 片尾翼，保持水量与气压再试。":"保持其余设置，拆下延长座再试；比较上升倾角和最高点。";
            if(research.id=="sleeve")return !report.HasPart("U04")?"先给瓶体安装整流套，记录高度与起飞质量。":
                "保持水量、气压和其他部件，拆下整流套再试；比较减阻是否抵得上增重。";
            if(research.id=="valve")return !report.HasPart("J05")?"用延时阀连接副瓶，并给副瓶安装独立喷口。":
                "只把延时改变 0.2 秒再试；比较第二次启动的高度，以及最终最高点。";
            if(report.BottleCount>research.maxBottles)return "先保留一个瓶体，拆下额外瓶体与连接架，再观察高度。";
            if(report.buildCost>research.maxCost)return "先拆下一种非必要部件，把成本降到 "+research.maxCost+" 内；保留动力设置再试。";
            if(report.launchMass>research.maxMass)return "先减少一点液量，让起飞质量回到 "+(research.maxMass*1000).ToString("F0")+" g 内；保留其余设置，观察高度变化。";
            return flightAdvice;
        }
    }
    public static class HeightExperimentGoals
    {
        public static HeightExperimentGoal Milestone(ClubProgress progress)
        {
            var next=progress.NextHeightMilestone;
            return next==null?new HeightExperimentGoal{id="record",title="刷新个人纪录",height=progress.data.best+.1f,conditions="超过 "+progress.data.best.ToString("F1")+" m · 继续改进自己的作品"}:
                new HeightExperimentGoal{id="height:"+next.height.ToString(System.Globalization.CultureInfo.InvariantCulture),title="飞过 "+next.height.ToString("F0")+" m",height=next.height,coins=next.coins,
                    conditions="个人纪录 "+progress.data.best.ToString("F1")+" m · 首达 +"+next.coins+" 金币"};
        }
        public static HeightExperimentGoal Research(HeightResearch order)
        {
            string title=order.id=="budget"?"省料实验":order.id=="stable"?"稳稳升空":order.id=="light"?"轻装上阵":order.id=="single"?"单瓶挑战":order.id=="gas-baseline"?"气体接力":order.id=="rear-fin"?"尾翼后移实验":order.id=="sleeve"?"整流取舍":order.id=="valve"?"延时接力":order.id=="repeat"?"原样复测":order.id=="water-control"?"液量对照":order.id=="gas-nitrogen"?"氮气试验":order.id=="gas-helium"?"氦气试验":order.id=="double"?"双瓶协作":order.id=="separate"?"分离时机":order.title;
            return new HeightExperimentGoal{id=order.id,title=title,height=order.height,coins=order.coins,conditions=order.title,research=order};
        }
        public static HeightExperimentGoal Current(ClubProgress progress)
        {
            string selected=progress.data.heightFocusGoal;
            if(selected=="height")return Milestone(progress);
            var order=Array.Find(HeightCareerRules.Active.research,r=>r.id==selected&&!progress.data.heightResearch.Contains(r.id));
            if(order!=null)return Research(order);
            // Start with a simple height goal, then surface an attainable unfinished experiment.
            var next=Milestone(progress);
            if(progress.data.best>=10)
            {
                order=Array.Find(HeightCareerRules.Active.research,r=>!progress.data.heightResearch.Contains(r.id)&&r.unlockGoals<=progress.data.goals&&r.height<=next.height);
                if(order!=null)return Research(order);
            }
            return next;
        }
        public static HeightExperimentGoal ForReport(FlightReport report)
        {
            if(report==null)return null;
            var order=Array.Find(HeightCareerRules.Active.research,r=>r.id==report.focusGoalId);
            return order!=null?Research(order):new HeightExperimentGoal{id=report.focusGoalId,title=string.IsNullOrEmpty(report.focusGoalTitle)?"飞过 "+report.targetHeight.ToString("F0")+" m":report.focusGoalTitle,height=report.targetHeight};
        }
    }
}
