using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class WorkshopDashboard:MonoBehaviour
    {
        public WorkshopFlow flow;
        public UIDocument document;
        Label comparisonLegend,comparisonAxis;VisualElement comparisonHost;FlightComparisonPlot comparisonPlot;
        Label reportDetail,goalCaption;VisualElement schematicHost,statsHost;
        Label heading,instruction,readout,summary,badge,goalLabel,wallet,fluid,pressure,stability,pressureCaption;
        RocketSchematic schematic;
        VisualElement progress;
        Label[] steps=new Label[4];
        WorkshopCRT crt;
        float desired,displayed;
        int previous=-1;
        public string Heading=>heading?.text;
        public bool IsBound=>heading!=null&&document.rootVisualElement.panel!=null;
        public void Setup(WorkshopFlow owner)
        {
            flow=owner;crt=GetComponent<WorkshopCRT>();if(crt)crt.Setup(owner);Bind();
        }
        void OnEnable(){if(flow)Bind();}
        void Bind()
        {
            document=GetComponent<UIDocument>();
            var root=document.rootVisualElement;
            WorkshopControlSkin.Apply(root,flow.session.rig.touch);
            comparisonHost=root.Q("comparison-plot");comparisonLegend=root.Q<Label>("comparison-legend");comparisonAxis=root.Q<Label>("comparison-axis");
            comparisonHost.Clear();comparisonPlot=new FlightComparisonPlot();comparisonPlot.style.flexGrow=1;comparisonHost.Add(comparisonPlot);
            reportDetail=root.Q<Label>("report-detail");goalCaption=root.Q<Label>("goal-caption");
            schematicHost=root.Q("schematic");statsHost=root.Q(className:"stats");
            root.style.unityFontDefinition=FontDefinition.FromSDFFont(WorkshopAssets.Active.uiFont);
            heading=root.Q<Label>("heading");instruction=root.Q<Label>("instruction");readout=root.Q<Label>("readout");
            summary=root.Q<Label>("summary");badge=root.Q<Label>("badge");progress=root.Q("progress");
            for(int i=0;i<4;i++)steps[i]=root.Q<Label>("step"+i);
            pressureCaption=root.Q<Label>("pressure-caption");fluid=root.Q<Label>("fluid");pressure=root.Q<Label>("pressure");stability=root.Q<Label>("stability");
            goalLabel=root.Q<Label>("goal");wallet=root.Q<Label>("wallet");var host=root.Q("schematic");host.Clear();schematic=new RocketSchematic();schematic.style.flexGrow=1;host.Add(schematic);

            BindControls();
        }
        public void Refresh(RocketSpec spec)
        {
            if(flow.session.heightWorkshop){flow.session.heightWorkshop.RefreshCRT(document);return;}
            if(heading==null||flow.session.progress==null)return;
            var s=flow.session;
            int stage=s.phase==SessionPhase.Build?0:s.phase==SessionPhase.Mounted||s.phase==SessionPhase.Pumping?1:s.phase==SessionPhase.Result?3:2;
            if(stage!=previous){previous=stage;heading.RemoveFromClassList("celebrate");if(stage==3&&s.LastWasRecord)heading.AddToClassList("celebrate");}
            for(int i=0;i<4;i++){steps[i].EnableInClassList("current",i==stage);steps[i].EnableInClassList("done",i<stage);}
            readout.EnableInClassList("telemetry",stage==2);readout.EnableInClassList("report",stage==3);
            bool ready=s.bottle!=null;
            ClubLocaleView.Set(heading,stage==0?(s.progress.data.activeMission+1)+" / "+WorkshopMission.All.Length+" · "+(s.progress.CampaignCompleted?"任务已全部完成":s.Mission.title):stage==1?"气压调校":s.phase==SessionPhase.Countdown?"准备起飞":s.phase==SessionPhase.Flying?"飞行遥测":s.LastReport!=null&&s.LastReport.missionSucceeded?"任务达成 · 试射报告":"试射报告");
            ClubLocaleView.Set(instruction,flow.instruction);RefreshMissionStrip();
            document.rootVisualElement.EnableInClassList("result",stage==3);
            schematicHost.style.display=statsHost.style.display=stage==3?DisplayStyle.None:DisplayStyle.Flex;
            if(goalCaption!=null)ClubLocaleView.Set(goalCaption,stage==3?"本次最高点":"目标最高点");
            if(reportDetail!=null)
            {reportDetail.style.display=stage==3?DisplayStyle.Flex:DisplayStyle.None;
             var report=s.LastReport;
             ClubLocaleView.Set(reportDetail,report==null?"":report.ObservationText+"\n"+
                 (report.landed?"落地速度 "+report.landingSpeed.ToString("F1")+" m/s":"未确认落地")+
                 (report.DetachedCount>0?" · 尾翼在 "+report.events.Find(e=>e.kind=="PART_DETACHED").time.ToString("F2")+" s 脱落":""));}
            ClubLocaleView.Set(badge,stage==0?(ready?"READY":"STANDBY"):stage==1?"PRESSURE":stage==2?"FLIGHT":"REPORT");
            ClubLocaleView.Set(fluid,(spec.capacityLitres*s.VisibleWaterFraction*1000).ToString("F0")+" ml");
            ClubLocaleView.Set(pressureCaption,stage==0?"预设气压":"当前气压");
            ClubLocaleView.Set(pressure,(stage==0?Mathf.Min(spec.strength*.85f,spec.strength*s.launchPower+(s.liquid?s.liquid.carbonation:0)):s.TelemetryPressure).ToString("F0")+" 格");
            ClubLocaleView.Set(stability,Mathf.RoundToInt(spec.stability*100)+" %");
            if(stage==0)
            {
                ClubLocaleView.Set(readout,(s.liquid?s.liquid.title:"清水")+" / "+Mathf.RoundToInt(s.fill*100)+"%\n"+(s.bottle?(s.HasCustomNozzle?"自选喷嘴":"原瓶口 · 可试射"):"请放入瓶体")+" · 尾翼 "+spec.finCount+"\n起飞质量 "+((spec.dryMass+spec.capacityLitres*s.fill*(spec.liquidDensity>0?spec.liquidDensity:1))*1000).ToString("F0")+" g · "+s.launchAngle.ToString("F0")+"°");
                desired=spec.stability;
            }
            else if(stage==1){ClubLocaleView.Set(readout,s.pressure.ToString("F0")+" / "+spec.strength.ToString("F0")+" 压力   ·   推荐 "+(spec.strength*.6f).ToString("F0")+"–"+(spec.strength*.8f).ToString("F0"));desired=Mathf.Clamp01(s.pressure/spec.strength);}
            else if(stage==2){ClubLocaleView.Set(readout,s.phase==SessionPhase.Countdown?"倒计时 "+Mathf.CeilToInt(s.CountdownRemaining):s.LiveHeight.ToString("F1")+" 米");desired=s.phase==SessionPhase.Countdown?1-s.CountdownRemaining/3:Mathf.Clamp01(s.LiveHeight/s.Mission.minimumHeight);}
            else {ClubLocaleView.Set(readout,s.LastReport==null?"":s.Mission.ResultText(s.LastReport)+"\n材料 "+s.LastReport.buildCost+" · 配重 "+(s.LastReport.retainedPayload*1000).ToString("F0")+" g");
                desired=s.LastReport!=null&&s.LastReport.missionSucceeded?1:Mathf.Clamp01(s.lastHeight/s.Mission.minimumHeight);}
            bool compare=stage==3&&s.ShowingComparison&&s.CanCompareReports;
            document.rootVisualElement.EnableInClassList("comparison-view",compare);
            comparisonHost.style.display=comparisonLegend.style.display=comparisonAxis.style.display=compare?DisplayStyle.Flex:DisplayStyle.None;
            int goal=s.progress.data.goals;
            if(goalLabel!=null)ClubLocaleView.Set(goalLabel,stage==3?s.lastHeight.ToString("F1")+" m":s.Mission.TargetText);
            goalLabel.style.fontSize=stage!=3&&s.Mission.kind==MissionKind.TargetRing?29:stage==3&&s.ShowingComparison?42:49;
            if(wallet!=null)ClubLocaleView.Set(wallet,"金币  "+s.progress.data.coins);
            schematic?.Set(s,spec);
            ClubLocaleView.Set(summary,stage==3&&s.LastReport!=null?s.RepeatSummary:s.Mission.BuildStatus(s.BuildCost,s.PayloadMass));
            if(stage==0)
            {
                ClubLocaleView.Set(instruction,s.Notice??s.Mission.RuleText);
                ClubLocaleView.Set(wallet,s.DesignLabel+(s.SelectedDesign.saved?(s.CurrentMatchesSaved?" · 已保存":" · 已修改"):" · 未保存"));
            }
            if(stage==3&&wallet!=null)ClubLocaleView.Set(wallet,"本次 +"+s.LastEarned+" 金币 · 余额 "+s.progress.data.coins);
            if(compare)
            {
                var before=s.PreviousReport;var after=s.LastReport;
                ClubLocaleView.Set(heading,"设计对比 · 两次实际试射");ClubLocaleView.Set(goalCaption,"上次 / 本次最高点");
                ClubLocaleView.Set(goalLabel,before.peak.ToString("F1")+" → "+after.peak.ToString("F1")+" m");
                ClubLocaleView.Set(readout,after.ChangesText(before,s.shop.catalog));reportDetail.style.display=DisplayStyle.None;
                ClubLocaleView.Set(comparisonLegend,"虚线："+(before.designLabel??"上次")+"    实线："+(after.designLabel??"本次"));
                comparisonPlot.Set(before,after);
                ClubLocaleView.Set(comparisonAxis,"时间 0–"+comparisonPlot.TimeLimit.ToString("F1")+" s    高度 0–"+comparisonPlot.HeightLimit.ToString("F0")+" m");
                ClubLocaleView.Set(summary,after.Comparison(before));ClubLocaleView.Set(instruction,after.ComparisonCaution(before,s.shop.catalog));
            }
            if(crt)crt.Refresh(s);
            progress.EnableInClassList("danger",stage==1&&s.pressure>spec.strength*.85f);
        }
        void Update()
        {
            if(progress==null)return;
            float next=Mathf.MoveTowards(displayed,desired,Time.unscaledDeltaTime*2);
            if(Mathf.Abs(next-displayed)>.0001f){displayed=next;progress.style.width=Length.Percent(displayed*100);}
        }
    }
}
