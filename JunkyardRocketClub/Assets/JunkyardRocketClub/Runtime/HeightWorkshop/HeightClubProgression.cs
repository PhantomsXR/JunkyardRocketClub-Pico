using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    [Serializable] public sealed class HeightClubStage {public string id,title,description;public float height;}
    [Serializable] public sealed class HeightResearchBranch {public string id,title,badge,description;public int badgeCount=2;}
    [Serializable] public sealed class HeightPartUnlock {public string id;public int goals;}
    [Serializable] public sealed class ClubAchievementWork
    {
        public string id,flightId;public SavedDesign design;public float height,tilt;public int bottles,physicsVersion;
    }
    public sealed partial class ClubProgress
    {
        public static int RequiredMilestones(RocketPartDefinition part)=>Array.Find(HeightCareerRules.Active.partUnlocks,p=>p.id==part.id)?.goals??part.unlockGoal;
        public bool HasPartAccess(RocketPartDefinition part)=>Owns(part)||data.goals>=RequiredMilestones(part)||data.legacyHeightAccess>=part.unlockGoal;
        public static float PartUnlockHeight(RocketPartDefinition part)
        {int count=RequiredMilestones(part);return count<=0?0:HeightCareerRules.Active.milestones[Mathf.Clamp(count-1,0,HeightCareerRules.Active.milestones.Length-1)].height;}
        public static HeightClubStage StageAt(float height)=>HeightCareerRules.Active.stages.Last(s=>height>=s.height);
        public HeightClubStage ClubStage=>StageAt(data.best);
        public HeightClubStage NextClubStage=>HeightCareerRules.Active.stages.FirstOrDefault(s=>s.height>data.best);
        public int BranchCount(string branch)=>HeightCareerRules.Active.research.Count(r=>r.branch==branch&&data.heightResearch.Contains(r.id));
        public bool HasBadge(string id)
        {var branch=Array.Find(HeightCareerRules.Active.branches,b=>b.id==id);return branch!=null&&BranchCount(id)>=branch.badgeCount;}
        public string ClubTitle=>HasBadge(data.clubBadge)?Array.Find(HeightCareerRules.Active.branches,b=>b.id==data.clubBadge).badge:ClubStage.title;
        public bool EquipBadge(string id){if(!string.IsNullOrEmpty(id)&&!HasBadge(id))return false;data.clubBadge=id;Save();return true;}
        void InitializeClubProgression(bool legacy)
        {
            data.clubWorks??=new List<ClubAchievementWork>();
            data.clubWorks.RemoveAll(w=>w==null||w.design==null||!new[]{"record","steady","inventive"}.Contains(w.id));
            if(data.clubProgressionVersion>=1)return;
            // Preserve both owned designs and the old save's already-earned buying eligibility.
            data.legacyHeightAccess=legacy?data.goals:-1;
            foreach(var order in HeightCareerRules.Active.research)if(data.heightResearch.Contains(order.id))GrantResearchPart(order);
            foreach(var report in FlightReportArchive.Read(path).flights)RecordClubWork(report);
            data.clubProgressionVersion=1;
        }
        bool GrantResearchPart(HeightResearch order)
        {
            if(string.IsNullOrEmpty(order.rewardPart)||data.owned.Contains(order.rewardPart))return false;
            data.owned.Add(order.rewardPart);return true;
        }
        public string ResearchReward(HeightResearch order,RocketPartDefinition[] catalog)
        {
            var part=Array.Find(catalog,d=>d.id==order.rewardPart);
            return "首次 +"+order.coins+" 金币"+(part?" · "+part.title+"设计权":"");
        }
        public string PartAccessText(RocketPartDefinition part)
        {
            if(Owns(part))return "已永久拥有";
            if(HasPartAccess(part))return "可用金币购买设计权";
            var research=Array.Find(HeightCareerRules.Active.research,r=>r.rewardPart==part.id);
            return "飞过 "+PartUnlockHeight(part).ToString("F0")+" m 后可购买"+(research!=null?"；或完成「"+HeightExperimentGoals.Research(research).title+"」直接获得":"");
        }
        public string NextClubReward(RocketPartDefinition[] catalog)
        {
            var next=NextHeightMilestone;
            if(next==null)return "高度里程碑已完成 · 继续研究与收藏自己的作品";
            int goals=Array.FindIndex(HeightCareerRules.Active.milestones,m=>m==next)+1;
            var parts=catalog.Where(p=>!Owns(p)&&!HasPartAccess(p)&&RequiredMilestones(p)<=goals).Take(2).Select(p=>p.title).ToArray();
            return next.height.ToString("F0")+" m · +"+next.coins+" 金币"+(parts.Length>0?" · 开放 "+string.Join(" / ",parts):" · 继续研究可获得材料设计权");
        }
        void RecordClubWork(FlightReport report)
        {
            if(report?.design==null||!report.completed||!report.landed||!report.HasFlight||report.peak<.5f)return;
            void Keep(string id,Func<ClubAchievementWork,bool> better)
            {
                var previous=data.clubWorks.Find(w=>w.id==id);if(previous!=null&&!better(previous))return;
                data.clubWorks.RemoveAll(w=>w.id==id);data.clubWorks.Add(new ClubAchievementWork{id=id,flightId=report.flightId,design=report.design.Copy(),height=report.peak,tilt=report.maximumAscentTilt,bottles=report.BottleCount,physicsVersion=report.physicsVersion});
            }
            Keep("record",w=>report.peak>w.height);
            if(report.peak>=10&&report.DetachedCount==0&&string.IsNullOrEmpty(report.failure))Keep("steady",w=>report.maximumAscentTilt<w.tilt-.1f||Mathf.Abs(report.maximumAscentTilt-w.tilt)<=.1f&&report.peak>w.height);
            if(report.BottleCount>1&&report.BottleCount<int.MaxValue)Keep("inventive",w=>report.BottleCount>w.bottles||report.BottleCount==w.bottles&&report.peak>w.height);
        }
    }
    public sealed partial class FlightReport
    {
        public void CaptureClubComparison(FlightReport before,RocketPartDefinition[] catalog)
        {
            comparisonType=null;
            if(!ComparableExperiment(before)||!completed||!landed||!before.completed||!before.landed||peak<10||before.peak<10||DetachedCount>0||before.DetachedCount>0||!string.IsNullOrEmpty(failure)||!string.IsNullOrEmpty(before.failure))return;
            var changes=ChangesFrom(before,catalog);if(changes.Count==0)comparisonType="repeat";else if(changes.Count==1)comparisonType=changes[0];
        }
    }
}
