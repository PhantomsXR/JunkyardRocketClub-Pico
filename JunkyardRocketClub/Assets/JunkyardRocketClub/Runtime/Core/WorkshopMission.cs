using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    public enum MissionKind { HeightWindow, Budget, Payload, TargetRing }

    public sealed class WorkshopMission
    {
        public readonly string id, title;
        public readonly MissionKind kind;
        public readonly float minimumHeight, maximumHeight, requiredPayload;
        public readonly int budget;
        public WorkshopMission(string id, string title, MissionKind kind, float minimumHeight,
            float maximumHeight = 0, int budget = 0, float requiredPayload = 0)
        { this.id=id;this.title=title;this.kind=kind;this.minimumHeight=minimumHeight;
          this.maximumHeight=maximumHeight;this.budget=budget;this.requiredPayload=requiredPayload; }

        public static readonly WorkshopMission[] All = {
            new WorkshopMission("height-window", "高度控制", MissionKind.HeightWindow, 25, 35),
            new WorkshopMission("budget", "节俭工程师", MissionKind.Budget, 20, budget:60),
            new WorkshopMission("payload", "带载试射", MissionKind.Payload, 20, requiredPayload:.026f),
            new WorkshopMission("target-ring", "穿环试射", MissionKind.TargetRing, 12)
        };
        public static readonly Vector3 RingCenter=new Vector3(1.4f,12,0);
        public const float RingRadius=.55f;
        // Sweep the rocket reference point across the horizontal plane, on ascent only.
        public static bool CrossesRing(Vector3 before,Vector3 after,out float miss)
        {
            miss=0;if(before.y>=RingCenter.y||after.y<RingCenter.y||after.y<=before.y)return false;
            var point=Vector3.Lerp(before,after,(RingCenter.y-before.y)/(after.y-before.y));
            miss=new Vector2(point.x-RingCenter.x,point.z-RingCenter.z).magnitude;return true;
        }
        public string TargetText => kind==MissionKind.TargetRing?"12 m · Ø 1.1 m":kind==MissionKind.HeightWindow ? "25–35 m" : "20 m";
        public string RuleText => kind==MissionKind.TargetRing?"上升时穿过侧向目标环 · 完整落地":kind==MissionKind.HeightWindow ? "最高点落在 25–35 米之间" :
            kind==MissionKind.Budget ? "达到 20 米 · 材料费用不超过 60" : "达到 20 米 · 携带至少 26 g 配重";
        public bool Succeeded(FlightReport report) => report.landed && report.peak>=minimumHeight &&
            (kind!=MissionKind.TargetRing || report.events.Exists(e=>e.kind=="RING_PASSED")) &&
            (kind!=MissionKind.HeightWindow || report.peak<=maximumHeight) &&
            (kind!=MissionKind.Budget || report.buildCost<=budget) &&
            (kind!=MissionKind.Payload || report.retainedPayload+.00001f>=requiredPayload);
        public string BuildStatus(int cost, float payload) => kind==MissionKind.TargetRing?"目标环偏右 1.4 m · 调整角度与气压":kind==MissionKind.Budget ?
            "材料 "+cost+" / "+budget+" · 可自由试射" : kind==MissionKind.Payload ?
            "配重 "+(payload*1000).ToString("F0")+" / 26 g · 取料架可借用" : "调节液量与气压，控制最高点";
        public string ResultText(FlightReport report)
        {
            if(!report.landed)return report.failure=="BOTTLE BURST"?"未起飞 · 瓶体爆裂":"飞行未确认落地 · 本次不判达成";
            if(Succeeded(report))return kind==MissionKind.TargetRing?"穿环达成 · 偏差 "+report.events.Find(e=>e.kind=="RING_PASSED").distance.ToString("F2")+" m":"任务达成";
            if(kind==MissionKind.TargetRing){var attempt=report.events.Find(e=>e.kind=="RING_MISSED");return attempt==null?"未到达目标环高度":"未穿过 · 离环心 "+attempt.distance.ToString("F2")+" m";}
            if(kind==MissionKind.HeightWindow&&report.peak>maximumHeight)return "飞得过高 · 超出 "+(report.peak-maximumHeight).ToString("F1")+" 米";
            if(kind==MissionKind.Budget&&report.buildCost>budget)return "材料超支 "+(report.buildCost-budget);
            if(kind==MissionKind.Payload&&report.retainedPayload+.00001f<requiredPayload)return "配重不足 · 还需 "+((requiredPayload-report.retainedPayload)*1000).ToString("F0")+" g";
            return "高度不足 · 还差 "+(minimumHeight-report.peak).ToString("F1")+" 米";
        }
    }
}
