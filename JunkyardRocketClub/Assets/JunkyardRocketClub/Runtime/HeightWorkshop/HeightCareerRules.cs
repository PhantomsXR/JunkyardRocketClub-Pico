using System;
using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class HeightMilestone { public string title; public float height; public int coins; }
    [Serializable] public sealed class HeightResearch
    {
        public string id,title,requiredPart,branch,rewardPart,gasId,comparison;public float height,maxMass=1000,maxTilt=180,minIgnitionDelay;public int minimumFins,unlockGoals,minBottles,minSeparated;public bool requiresGasPhase;
        public int coins,maxCost=100000,maxDetached=100,maxSeparated=100,maxBottles=100;
        // The goal card and settlement deliberately share the same rule.
        public bool Meets(FlightReport report)=>report!=null&&report.HasFlight&&report.peak>=height&&report.buildCost<=maxCost&&
            report.launchMass<=maxMass&&report.maximumAscentTilt<=maxTilt&&report.DetachedCount<=maxDetached&&
            report.SeparatedCount<=maxSeparated&&(maxBottles>=100||report.BottleCount<=maxBottles)&&
            (!requiresGasPhase||report.gasPoweredDuration>.01f)&&(string.IsNullOrEmpty(requiredPart)||report.HasPart(requiredPart))&&
            (minimumFins<=0||report.FinsOnMount(requiredPart)>=minimumFins)&&(minIgnitionDelay<=0||report.IgnitionThrough(requiredPart)>=minIgnitionDelay)&&
            (minBottles<=0||report.BottleCount<int.MaxValue&&report.BottleCount>=minBottles)&&report.SeparatedCount>=minSeparated&&
            (string.IsNullOrEmpty(gasId)||RocketGasDefinition.Normalize(report.launchSpec.gasId)==gasId)&&
            (string.IsNullOrEmpty(comparison)||report.comparisonType==comparison);
    }
    [Serializable] public sealed class HeightCareerRules
    {
        public int version=1, initialCoins=35, launchGrant=3, grantLimit=6;
        public float recordMultiplier=8, maximumMass=2, maximumPressure=220, pressureStep=8, fixedStep=1f/72;
        public HeightMilestone[] milestones=Array.Empty<HeightMilestone>();
        public HeightResearch[] research=Array.Empty<HeightResearch>();
        public HeightClubStage[] stages=Array.Empty<HeightClubStage>();
        public HeightResearchBranch[] branches=Array.Empty<HeightResearchBranch>();
        public HeightPartUnlock[] partUnlocks=Array.Empty<HeightPartUnlock>();
        static HeightCareerRules active;
        public static HeightCareerRules Active
        {
            get
            {
                if(active!=null)return active;
                var source=Resources.Load<TextAsset>("HeightCareerRules");
                if(!source)throw new InvalidOperationException("HeightCareerRules.json is missing.");
                active=JsonUtility.FromJson<HeightCareerRules>(source.text);
                if(active.version!=1||active.milestones.Length==0||active.fixedStep<=0||active.pressureStep<=0)
                    throw new InvalidOperationException("Invalid height career configuration.");
                return active;
            }
        }
    }
    [Serializable] public sealed class HeightReward
    {
        public int grant,record,milestones,research;
        public float previousBest;
        public int Total=>grant+record+milestones+research;
    }
    public sealed partial class ClubProgress
    {
        public HeightReward LastHeightReward {get;private set;}=new HeightReward();
        public HeightMilestone NextHeightMilestone=>Array.Find(HeightCareerRules.Active.milestones,m=>data.best<m.height);
        public bool CanBuy(RocketPartDefinition part)=>Owns(part)||data.coins>=UnlockPrice(part)&&(HeightEconomy?HasPartAccess(part):data.goals>=part.unlockGoal);
        void InitializeHeightCareer()
        {
            // Upgrade the old height save in place. Purchases, coins and blueprints survive;
            // previously reached milestones are marked claimed without retroactive rewards.
            bool legacy=data.heightRulesVersion>=2||data.settled.Count>0||data.owned.Count>0||data.best>0||data.blueprint.Count>0;
            data.heightMilestones??=new List<float>();data.heightResearch??=new List<string>();
            if(data.heightRulesVersion<2)
            {
                bool existing=data.settled.Count>0||data.blueprint.Count>0||data.best>0||data.owned.Count>0||data.coins>0;
                if(!existing)data.coins=HeightCareerRules.Active.initialCoins;
                foreach(var m in HeightCareerRules.Active.milestones)if(data.best>=m.height&&!data.heightMilestones.Contains(m.height))data.heightMilestones.Add(m.height);
                data.heightRulesVersion=2;
            }
            data.goals=Array.FindAll(HeightCareerRules.Active.milestones,m=>data.best>=m.height).Length;
            InitializeClubProgression(legacy);
        }
        public int SettleHeight(string flightId,float height,bool valid)
        {
            if(string.IsNullOrEmpty(flightId)||data.settled.Contains(flightId)||!float.IsFinite(height)||height<0)return 0;
            LastHeightReward=new HeightReward{previousBest=data.best};
            data.settled.Add(flightId);
            var rules=HeightCareerRules.Active;var reward=LastHeightReward;
            if(data.heightGrantCount<rules.grantLimit){reward.grant=rules.launchGrant;data.heightGrantCount++;}
            if(valid)
            {
                float improvement=Mathf.Max(0,height-data.best);
                reward.record=Mathf.FloorToInt(rules.recordMultiplier*Mathf.Sqrt(improvement));
                data.best=Mathf.Max(data.best,height);
                foreach(var m in rules.milestones)if(data.best>=m.height&&!data.heightMilestones.Contains(m.height))
                {data.heightMilestones.Add(m.height);reward.milestones+=m.coins;}
                data.goals=Array.FindAll(rules.milestones,m=>data.best>=m.height).Length;
            }
            data.coins=Mathf.Min(100000,data.coins+reward.Total);Save();return reward.Total;
        }
        public int RewardHeightResearch(FlightReport report)
        {
            if(report==null||!report.HasFlight||!data.settled.Contains(report.flightId))return 0;
            report.researchCompleted??=new List<string>();report.designRewards??=new List<string>();
            int earned=0;
            foreach(var order in HeightCareerRules.Active.research)
                if(order.Meets(report)&&!data.heightResearch.Contains(order.id))
                {data.heightResearch.Add(order.id);earned+=order.coins;report.researchCompleted.Add(order.id);if(GrantResearchPart(order))report.designRewards.Add(order.rewardPart);}
            RecordClubWork(report);LastHeightReward.research+=earned;data.coins=Mathf.Min(100000,data.coins+earned);Save();return earned;
        }
    }
}
