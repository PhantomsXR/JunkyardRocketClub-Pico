using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        void SetupExperimentGoals()
        {
            Bind("goal-note",ExperimentGoals);
            if(!Touch)return;
            var top=root.Q("top-bar");var brand=root.Q("brand");
            var button=ActionButton(top,"",ExperimentGoals,"goal-mobile","mobile-experiment-goal");
            top.Insert(top.IndexOf(brand),button);button.tooltip="查看目标、条件与奖励";
            Label(button,"","mobile-goal-title","mobile-goal-title").pickingMode=PickingMode.Ignore;
            var status=root.Q("autosave");status.RemoveFromHierarchy();button.Add(status);status.pickingMode=PickingMode.Ignore;
        }
        string ExperimentGoalCompact()
        {
            var goal=HeightExperimentGoals.Current(S.progress);var order=goal.research;
            if(order!=null&&order.maxCost<100000)return "成本 "+S.BuildCost+" / "+order.maxCost+" · +"+order.coins+" 金币";
            if(order!=null&&order.maxMass<1000)return "起飞 "+(owner.Mass*1000).ToString("F0")+" / "+(order.maxMass*1000).ToString("F0")+" g";
            if(order!=null&&order.maxBottles<100)return "瓶体 "+(S.bottle?1+owner.Build.Nodes.Count(n=>owner.Build.Definition(n).kind==PartKind.Bottle):0)+" / "+order.maxBottles+" · +"+order.coins+" 金币";
            return goal.coins>0?"飞过 "+goal.height.ToString("F0")+" m · +"+goal.coins+" 金币":"个人纪录 "+S.progress.data.best.ToString("F1")+" m";
        }
        void RefreshExperimentGoal()
        {
            var goal=HeightExperimentGoals.Current(S.progress);
            Text("goal-title",goal.title);Text("goal-data",S.progress.ClubStage.title+" · "+(goal.research==null?goal.conditions:ExperimentGoalCompact()));
            Text("mobile-goal-title","目标 · "+goal.title+" ›");
            root.Q("goal-note").tooltip=goal.conditions+" · 查看其他实验";
        }
        void ExperimentGoals()=>OpenClubProgression(1);
        void PickExperimentGoal(string id)
        {S.progress.data.heightFocusGoal=id;S.progress.Save();CloseModal();}
        void RefreshExperimentFeedback(FlightReport report)
        {
            var before=S.PreviousReport;Text("experiment-changes",report.ExperimentChangeText(before,S.shop.catalog));
            Text("experiment-measurements",report.ExperimentMeasurements(before));
            Text("experiment-moments",string.Join("\n",report.ExperimentMoments(S.shop.catalog).Select(m=>m.Caption)));
            Show("experiment-moments",report.events.Count>0);
            Text("experiment-caution",before==null?"这次作为基准，下次保留其余设置再比较。":report.ComparisonCaution(before,S.shop.catalog));
        }
    }
}
