using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    [Serializable] public sealed class WorkshopExhibit { public string missionId;public FlightReport report; }
    public sealed partial class WorkshopSession
    {
        public bool Repeating {get;private set;}
        public string RepeatSummary {get;private set;}="尚无完整复测";
        public void CycleLaunchAngle(XRNode? hand=null)
        {
            if(!CanChangeMission)return;BeginDesignEdit();launchAngle=launchAngle>=15?0:launchAngle+5;
            SaveBlueprint();Notify("发射角 "+launchAngle.ToString("F0")+"° · 向目标环方向倾斜");feedback.Play("tap",buildPosition,hand);
        }
        public void RepeatFlight(XRNode? hand=null)
        {
            if(phase!=SessionPhase.Result||IsPaused||Repeating||LastReport?.design==null)return;
            StartCoroutine(RepeatLaunch(hand));
        }
        IEnumerator RepeatLaunch(XRNode? hand)
        {
            var source=LastReport;Retry(hand,false);Repeating=true;
            float until=Time.realtimeSinceStartup+5;
            while(IsTransferring&&Time.realtimeSinceStartup<until)yield return null;
            Repeating=false;
            if(IsTransferring||IsPaused||phase!=SessionPhase.Build)yield break;
            if(source.automaticPressure){QuickLaunch(hand);yield break;}
            // Reproduce the measured manual pressure, rather than silently replacing it with a preset.
            Mount(hand);Repeating=true;until=Time.realtimeSinceStartup+5;
            while(IsTransferring&&Time.realtimeSinceStartup<until)yield return null;
            Repeating=false;
            if(IsTransferring||IsPaused||phase!=SessionPhase.Mounted)yield break;
            pressure=source.launchSpec.pressure;Launch(hand);
        }
        public static bool SameExperiment(FlightReport a,FlightReport b,RocketPartDefinition[] catalog)=>
            a!=null&&b!=null&&a.design!=null&&b.design!=null&&a.missionId==b.missionId&&a.physicsVersion==b.physicsVersion&&a.ChangesFrom(b,catalog).Count==0;
        public void RefreshRepeatSummary(List<FlightReport> reports)
        {
            int n=0,success=0;float min=float.MaxValue,max=0,sum=0;
            foreach(var report in reports)if(report.completed&&report.landed&&report.HasFlight&&SameExperiment(LastReport,report,shop.catalog))
            {n++;sum+=report.peak;min=Mathf.Min(min,report.peak);max=Mathf.Max(max,report.peak);if(report.missionSucceeded)success++;}
            RepeatSummary=n==0?"暂无完整复测":n==1?"同方案 1 次实测 · 原样复测可查看范围":
                "同方案 "+n+" 次 · "+min.ToString("F1")+"–"+max.ToString("F1")+" m · 均值 "+(sum/n).ToString("F1")+" · 达成 "+success+"/"+n;
        }
        void PreserveExhibit(FlightReport report)
        {
            if(!report.missionSucceeded||report.design==null)return;
            // The exhibit is an independent launch snapshot, including manual-pressure telemetry.
            var saved=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(report));
            saved.samples.Clear();
            var exhibit=progress.data.exhibits.Find(e=>e.missionId==report.missionId);
            if(exhibit==null){exhibit=new WorkshopExhibit{missionId=report.missionId};progress.data.exhibits.Add(exhibit);}
            exhibit.report=saved;progress.Save();
        }
        public bool RestoreExhibit(int index,XRNode? hand=null)
        {
            if(!CanChangeMission||index<0||index>=WorkshopMission.All.Length)return false;
            var exhibit=progress.data.exhibits.Find(e=>e.missionId==WorkshopMission.All[index].id);
            if(exhibit==null||!RestoreDesign(exhibit.report.design,hand))return false;
            progress.Save();
            Notify("已取回达成作品 · "+(exhibit.report.automaticPressure?"保留原预设":"手动气压需调至 "+exhibit.report.launchSpec.pressure.ToString("F0")+" 格"));return true;
        }
    }
}
