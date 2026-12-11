using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public enum HeightGoalOutcome { Pending, Completed, Missed }

    public sealed class HeightExperimentGoal
    {
        public string id,title,conditions;public float height;public int coins;public HeightResearch research;
        public bool commission,support;
        public ClubContractRule contractRule;
        public int contractProgress;
        string HeightCondition=>"高度 ≥"+height.ToString("0.#")+" m";
        public string RequiredConditions=>contractRule?.RequiredConditions??"必需 · "+(support?"用固定借用套件完整飞过 5 m":
            research!=null?string.Join(" · ",ResearchConditions()):HeightCondition);
        public string CompactRequirements
        {
            get
            {
                if(contractRule!=null)
                {
                    string mainRequirement=contractRule.RequiresIntactReturn?"耐用品无损坏、无丢失":contractRule.conditions;
                    return "必需 · "+HeightCondition+" · "+contractProgress+" / "+contractRule.flights+"\n"+mainRequirement;
                }
                if(research!=null)return "必需 · "+string.Join(" · ",ResearchConditions().Take(3));
                return id?.StartsWith("height:")==true?RequiredConditions+"\n"+conditions:RequiredConditions;
            }
        }
        IEnumerable<string> ResearchConditions()
        {
            yield return HeightCondition;
            if(research.requiresRecovery)
            {
                yield return "耐用品无损坏、无丢失";
                yield return "回收器实际展开";
                yield return "陆地着陆速度 ≤"+research.maxLandingSpeed.ToString("0.#")+" m/s";
            }
            if(research.maxTilt<180)yield return "上升倾角 ≤"+research.maxTilt.ToString("0.#")+"°";
            if(research.maxDetached<100||research.requiresRecovery)
                yield return research.maxDetached>0&&!research.requiresRecovery?"结构失效 ≤"+research.maxDetached+" 处":"无结构失效";
            if(research.maxSeparated<100||research.requiresRecovery)
                yield return research.maxSeparated>0&&!research.requiresRecovery?"自动分离 ≤"+research.maxSeparated+" 次":"不分离";
            if(!string.IsNullOrEmpty(research.comparison))
                yield return research.comparison=="repeat"?"同一构造和设置完整试飞并着陆两次":"仅改变"+research.comparison+"，完整试飞并着陆两次";
            if(research.maxCost<100000)yield return "构筑成本 ≤"+research.maxCost;
            if(research.maxMass<1000)yield return "起飞质量 ≤"+(research.maxMass*1000).ToString("0.#")+" g";
            if(research.minBottles>0)yield return "至少 "+research.minBottles+" 个瓶体";
            if(research.maxBottles<100)yield return "最多 "+research.maxBottles+" 个瓶体";
            if(research.minSeparated>0)yield return "至少自动分离 "+research.minSeparated+" 次";
            if(!string.IsNullOrEmpty(research.requiredPart))
            {
                string part=ClubMaterialCatalog.Get(research.requiredPart)?.title??research.requiredPart;
                if(!string.IsNullOrEmpty(research.alternativePart))
                    part+="或"+(ClubMaterialCatalog.Get(research.alternativePart)?.title??research.alternativePart);
                yield return "安装"+part;
            }
            if(research.minimumFins>0)yield return "同一安装座至少 "+research.minimumFins+" 片尾翼";
            if(research.minIgnitionDelay>0)yield return "副瓶经延时阀在 "+research.minIgnitionDelay.ToString("0.#")+" s 后实际启动";
            if(!string.IsNullOrEmpty(research.gasId))yield return "使用"+RocketGasDefinition.Get(research.gasId).title;
            if(research.requiresGasPhase)yield return "出现气体推进阶段";
        }
        public bool Meets(FlightReport report)=>report!=null&&report.HasFlight&&(support?report.supportFlight&&report.economyReward?.grant>0:commission?report.economyReward?.contractId==id&&report.economyReward.contract>0:research!=null?research.Meets(report):report.peak>=height);
        public HeightGoalOutcome Outcome(FlightReport report)
        {
            if(Meets(report))return HeightGoalOutcome.Completed;
            var receipt=report?.economyReward;
            return report?.HasFlight==true&&commission&&receipt!=null&&receipt.contractId==id&&!receipt.contractMissed?
                HeightGoalOutcome.Pending:HeightGoalOutcome.Missed;
        }
        public string Result(FlightReport report)
        {
            if(report==null||!report.HasFlight)return "未取得完整测量，调整后再试。";
            if(support)return Meets(report)?"✓ 支援任务完成 · +"+report.economyReward.grant+" 金币":"支援未完成 · 用固定借用套件完整飞过 5 m";
            if(commission)
            {
                var receipt=report.economyReward;
                var outcome=Outcome(report);
                if(outcome==HeightGoalOutcome.Completed)return "✓ 完成 · "+title;
                if(outcome==HeightGoalOutcome.Pending)return "委托进度 "+receipt.contractProgress+" / "+receipt.contractRequired+" · "+title;
                string reason=report.DetachedCount>0||!string.IsNullOrEmpty(report.failure)?"本项要求无结构失效":
                    contractRule?.RequiresIntactReturn==true&&report.MaterialLostCount>0?"耐用品有损坏或丢失":
                    contractRule==null?"":!ClubProgress.ValidEconomyFlight(report)?"需完成有效试飞并着陆":
                    report.peak<height?"高度还差 "+(height-report.peak).ToString("F1")+" m":RequiredConditions;
                return "本次未达标 · "+title+(string.IsNullOrEmpty(reason)?"":"\n"+reason);
            }
            var missing=new List<string>();
            if(report.peak<height)missing.Add("高度还差 "+(height-report.peak).ToString("F1")+" m");
            if(research!=null)
            {
                if(report.buildCost>research.maxCost)missing.Add("成本超出 "+(report.buildCost-research.maxCost));
                if(report.launchMass>research.maxMass)missing.Add("质量超出 "+((report.launchMass-research.maxMass)*1000).ToString("F0")+" g");
                if(report.maximumAscentTilt>research.maxTilt)missing.Add("上升倾角 "+report.maximumAscentTilt.ToString("F0")+"° / "+research.maxTilt.ToString("F0")+"°");
                if(report.DetachedCount>research.maxDetached)missing.Add("结构失效 "+report.DetachedCount+" 处");
                if(report.SeparatedCount>research.maxSeparated)missing.Add("本项要求不分离");
                if(research.requiresRecovery&&!report.SafeRecovery(research.maxLandingSpeed))
                    missing.Add(report.MaterialLostCount>0?"耐用品有损坏或丢失":"需展开回收器并以 ≤"+research.maxLandingSpeed.ToString("0.#")+" m/s 完整着陆在陆地 · "+report.LandingAssessment);
                if(research.requiresGasPhase&&report.gasPoweredDuration<=.01f)missing.Add("还需观察完整的气体推进阶段");
                if(!string.IsNullOrEmpty(research.requiredPart)&&!report.HasPart(research.requiredPart)&&!report.HasPart(research.alternativePart))missing.Add("还未安装本项实验部件");
                if(research.minimumFins>0&&Math.Max(report.FinsOnMount(research.requiredPart),report.FinsOnMount(research.alternativePart))<research.minimumFins)missing.Add("同一瓶体需要 "+research.minimumFins+" 片尾翼");
                if(research.minIgnitionDelay>0&&Math.Max(report.IgnitionThrough(research.requiredPart),report.IgnitionThrough(research.alternativePart))<research.minIgnitionDelay)missing.Add("副瓶需经延时阀在 "+research.minIgnitionDelay.ToString("F1")+" s 后实际启动");
                if(research.minBottles>0&&(report.BottleCount==int.MaxValue||report.BottleCount<research.minBottles))missing.Add("需要至少 "+research.minBottles+" 个瓶体");
                if(report.SeparatedCount<research.minSeparated)missing.Add("需要完成自动分离");
                if(!string.IsNullOrEmpty(research.gasId)&&RocketGasDefinition.Normalize(report.launchSpec.gasId)!=research.gasId)missing.Add("使用"+RocketGasDefinition.Get(research.gasId).title);
                if(!string.IsNullOrEmpty(research.comparison)&&!report.MeetsResearchComparison(research.comparison))missing.Add(research.comparison=="液量"&&!string.IsNullOrEmpty(report.liquidComparisonReason)?report.liquidComparisonReason:research.comparison=="repeat"?"保持同一造法与设置，完整复测一次":"只改变"+research.comparison+"，两次都完整飞过 "+research.height.ToString("0.#")+" m");
                if(research.maxBottles<100&&report.BottleCount>research.maxBottles)missing.Add("需要最多 "+research.maxBottles+" 个瓶体");
            }
            if(Meets(report))return "✓ 完成 · "+title;
            return "本次未达标 · "+title+"\n"+(missing.Count>0?string.Join(" · ",missing):RequiredConditions);
        }
        public string NextTry(FlightReport report,string flightAdvice)
        {
            if(support)return "支援任务只使用固定借用套件；攒够基础回收材料缺口和两次运营费后返回原蓝图。";
            // A structural failure takes priority over optimizing a challenge constraint.
            if(commission)return !report.HasFlight||report.DetachedCount>0||!string.IsNullOrEmpty(report.failure)?flightAdvice:
                report.economyReward?.contract>0?"委托已完成，可在金币与收藏中选择下一项实验。":conditions;
            if(research==null||!report.HasFlight||report.DetachedCount>0||!string.IsNullOrEmpty(report.failure))return flightAdvice;
            if(!string.IsNullOrEmpty(research.comparison))return research.comparison=="repeat"?"保留全部设置原样再飞，两次均完整离地至少 0.5 m。":"保留其余设置，只改变液量；比较两次完整离地的结果。";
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
                    conditions="个人纪录 "+progress.data.best.ToString("F1")+" m · 高度成就"};
        }
        public static HeightExperimentGoal Research(HeightResearch order)
        {
            string title=order.id=="budget"?"省料实验":order.id=="stable"?"稳稳升空":order.id=="light"?"轻装上阵":order.id=="single"?"单瓶挑战":order.id=="gas-baseline"?"气体接力":order.id=="rear-fin"?"尾翼后移实验":order.id=="sleeve"?"整流取舍":order.id=="valve"?"延时接力":order.id=="repeat"?"原样复测":order.id=="water-control"?"液量对照":order.id=="gas-nitrogen"?"氮气试验":order.id=="gas-helium"?"氦气试验":order.id=="double"?"双瓶协作":order.id=="separate"?"分离时机":order.title;
            return new HeightExperimentGoal{id=order.id,title=title,height=order.height,coins=order.coins,conditions=order.title,research=order};
        }
        public static HeightExperimentGoal Current(ClubProgress progress)
        {
            if(progress.SupportActive)return new HeightExperimentGoal{id="support",title="社团支援试飞",height=5,coins=4,support=true,conditions="固定借用套件完整飞过 5 m · 合格 +4 金币，不叠加普通委托。"};
            string selected=progress.data.heightFocusGoal;
            if(selected=="contract"&&progress.SelectedContract is ClubContract contract)
            {
                var rule=ClubEconomyRules.Active.Contract(contract.kind);
                return new HeightExperimentGoal{id=contract.id,title=rule.title,conditions=rule.RequiredConditions,height=rule.TargetHeight,coins=progress.ContractCoins(rule),
                    commission=true,contractRule=rule,contractProgress=contract.progress};
            }
            if(selected=="height")return Milestone(progress);
            var order=Array.Find(HeightCareerRules.Active.research,r=>r.id==selected&&!progress.data.heightResearch.Contains(r.id));
            if(order!=null)return Research(order);
            // Start with a simple height goal, then surface an attainable unfinished experiment.
            var next=Milestone(progress);
            if(progress.data.best>=10)
            {
                order=Array.Find(HeightCareerRules.Active.research,r=>!progress.data.heightResearch.Contains(r.id)&&r.unlockGoals<=progress.data.goals&&r.height<=next.height&&
                    (string.IsNullOrEmpty(r.requiredPart)||progress.data.owned.Contains(r.requiredPart)));
                if(order!=null)return Research(order);
            }
            return next;
        }
        public static HeightExperimentGoal ForReport(FlightReport report)
        {
            if(report==null)return null;
            if(report.supportFlight)return new HeightExperimentGoal{id="support",title="社团支援试飞",height=5,support=true};
            if(report.focusGoalId?.StartsWith("contract-")==true)
            {
                var rule=Array.Find(ClubEconomyRules.Active.contracts,c=>c.title==report.focusGoalTitle||c.title==report.economyReward?.contractTitle);
                return new HeightExperimentGoal{id=report.focusGoalId,title=report.focusGoalTitle,
                    conditions=rule?.RequiredConditions??"保留其余设置，继续完成当前实验委托。",commission=true,contractRule=rule,
                    height=rule?.TargetHeight??report.targetHeight};
            }
            var order=Array.Find(HeightCareerRules.Active.research,r=>r.id==report.focusGoalId);
            return order!=null?Research(order):new HeightExperimentGoal{id=report.focusGoalId,title=string.IsNullOrEmpty(report.focusGoalTitle)?"飞过 "+report.targetHeight.ToString("F0")+" m":report.focusGoalTitle,height=report.targetHeight};
        }
    }
}
