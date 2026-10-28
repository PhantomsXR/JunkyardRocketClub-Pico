using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class HeightWorkshopUI
    {
        bool preparationPointer;Slider waterSlider,pressureSlider;VisualElement liquidPicker;
        void SetupPreparation()
        {
            if(Touch)root.Q(className:"power-tabs").Add(root.Q("principles-open"));
            liquidPicker=root.Q("liquid-kind");
            foreach(var kind in WorkshopAssets.Active.liquids)
            {var liquid=kind;ActionButton(liquidPicker,liquid.title,()=>{if(!owner.CanAddPower||liquid==S.liquid)return;S.BeginHeightAssemblyBatch();try{S.SelectLiquid(liquid);}finally{S.EndHeightAssemblyBatch();}Toast("更换液体，已泄压。质量与流动特性已更新。");RefreshPreparation();},"liquid-"+liquid.id,"liquid-choice");}
            waterSlider=root.Q<Slider>("water-slider");pressureSlider=root.Q<Slider>("pressure-slider");
            foreach(var slider in new[]{waterSlider,pressureSlider})
            {
                slider.RegisterCallback<PointerDownEvent>(_=>{if(!owner.CanAddPower)return;preparationPointer=true;S.BeginDesignEdit();},TrickleDown.TrickleDown);
                slider.RegisterCallback<PointerUpEvent>(_=>EndPreparationGesture());slider.RegisterCallback<PointerCaptureOutEvent>(_=>EndPreparationGesture());
            }
            waterSlider.RegisterValueChangedCallback(e=>
            {
                if(!owner.CanAddPower)return;float value=Mathf.Round(e.newValue*100)/100;if(Mathf.Abs(value-S.fill)<.001f)return;
                if(!preparationPointer)S.BeginDesignEdit();float pressure=owner.PreparedPressure;owner.SetFill(value,false);if(!preparationPointer)S.SaveBlueprint();if(pressure>0)Toast("改变水量，已泄压。再加压即可。");RefreshPreparation();
            });
            pressureSlider.RegisterValueChangedCallback(e=>
            {if(!owner.CanAddPower)return;if(!preparationPointer)S.BeginDesignEdit();owner.SetPressure(e.newValue,false);if(!preparationPointer)S.SaveBlueprint();RefreshPreparation();});
        }
        void EndPreparationGesture(){if(!preparationPointer)return;preparationPointer=false;S.SaveBlueprint();}
        void RefreshPreparation()
        {
            foreach(var kind in WorkshopAssets.Active.liquids){var choice=liquidPicker.Q<Button>("liquid-"+kind.id);choice.EnableInClassList("selected",S.liquid==kind);choice.SetEnabled(owner.CanAddPower);}
            waterSlider.SetValueWithoutNotify(S.fill);waterSlider.SetEnabled(owner.CanAddPower);pressureSlider.highValue=owner.PressureLimit;pressureSlider.SetValueWithoutNotify(owner.PreparedPressure);pressureSlider.SetEnabled(owner.CanAddPower&&S.fill>.01f);
            Text("fill-readout",(S.fill*100).ToString("F0")+" %");Text("power-readout",owner.PreparedPressure.ToString("F0")+" 格");Text("water-state",(S.liquid?S.liquid.title:"清水")+" · 起飞 "+(owner.Mass*1000).ToString("F0")+" g · 调整液量会泄压");
            root.Q("water-share").style.width=Length.Percent(S.fill*100);root.Q("air-share").style.width=Length.Percent((1-S.fill)*100);
            Text("air-space-readout","装液量\n空气空间 "+((1-S.fill)*100).ToString("F0")+"%");
            Button("water-tab","液量 "+(S.fill*100).ToString("F0")+"%",true);Button("pressure-tab","压力 "+owner.PreparedPressure.ToString("F0")+"格",true);
            root.Q("water-tab").EnableInClassList("selected",waterTab);root.Q("pressure-tab").EnableInClassList("selected",!waterTab);
            Show("water-group",!Touch||waterTab);Show("pressure-group",!Touch||!waterTab);
            var risk=root.Q<Label>("pressure-risk");risk.text=(owner.PressureRisk.StartsWith("安全")?"✓ ":"! ")+owner.PressureRisk;bool danger=owner.PressureRisk.StartsWith("危险"),edge=owner.PressureRisk.StartsWith("边缘");risk.EnableInClassList("danger",danger);risk.EnableInClassList("edge",edge);
            pressureSlider.EnableInClassList("control-danger",danger);pressureSlider.EnableInClassList("control-edge",edge);
            float safe=Mathf.Clamp01(owner.WeakestBottle/Mathf.Max(1,owner.PressureLimit)),edgeEnd=Mathf.Clamp01(owner.WeakestBottle*1.23f/Mathf.Max(1,owner.PressureLimit));root.Q(className:"safe-band").style.width=Length.Percent(safe*100);root.Q(className:"edge-band").style.width=Length.Percent((edgeEnd-safe)*100);
            root.Q("pressure-marker").style.left=Length.Percent(Mathf.Clamp01(owner.PreparedPressure/Mathf.Max(1,owner.PressureLimit))*100);
            Button("pump","打气 +"+HeightCareerRules.Active.pressureStep.ToString("F0"),owner.CanAddPower&&S.fill>.01f&&owner.PreparedPressure<owner.PressureLimit);Button("vent",null,owner.CanAddPower&&owner.PreparedPressure>0);
        }
        void PreflightDetails()
        {
            var body=OpenModal("发射前，最后看一眼。");var spec=S.Evaluate();Label(body,"起飞质量 "+(owner.Mass*1000).ToString("F0")+" g / "+(HeightCareerRules.Active.maximumMass*1000).ToString("F0")+" g","modal-copy");
            Label(body,S.bottle?"主瓶体："+S.bottle.definition.title:"! 缺少主瓶体","modal-copy");Label(body,S.HasCustomNozzle?"✓ 主喷嘴就绪":"! 缺少有效喷嘴","modal-copy");
            Label(body,owner.Build.Preflight(out var error)?"✓ 结构连接完整":"! "+error,"modal-copy");
            Label(body,"稳定倾向："+(spec.stability>.75f?"偏稳":spec.stability>.4f?"需要观察":"容易偏斜")+"。尾翼后置距离、对称性和配重共同影响姿态。","modal-copy");
            if(owner.Mass>HeightCareerRules.Active.maximumMass)Label(body,"! 超出 "+((owner.Mass-HeightCareerRules.Active.maximumMass)*1000).ToString("F0")+" g，请回工坊减少负重。","error-copy");
            Label(body,"自动事件","modal-subheading");var timed=owner.Build.Nodes.Where(n=>owner.Build.Definition(n).ability==ModuleAbility.Separation).ToArray();
            if(timed.Length==0)Label(body,"无。装上快拆结构后，可在所选部件里设定启动和分离时序。","modal-copy");
            foreach(var n in timed)
            {var node=n;Label(body,FriendlyNode(node)+"：延时 "+node.delay.ToString("F1")+" s · "+(node.autoSeparate?"在 "+node.separation.ToString("F1")+" s 分离":"不自动分离"),"modal-copy");if(owner.CanAssemble)ActionButton(body,"编辑这条分支",()=>{CloseModal();SelectNode(node.instanceId);},null,"secondary-button");}
            if(Touch&&owner.CanAddPower)
            {Label(body,"气泵辅助","modal-subheading");ActionButton(body,"打气 +"+HeightCareerRules.Active.pressureStep.ToString("F0"),()=>{S.BeginDesignEdit();owner.Pump();RefreshPreparation();},"pump-extra","secondary-button");ActionButton(body,"泄压",()=>{S.BeginDesignEdit();owner.ReleasePressure();RefreshPreparation();},"vent-extra","secondary-button");}
            Label(body,"起飞后，结构、压力与自动事件全部锁定，只能观赛。压力为虚构游戏单位。","modal-copy");ModalAction("返回",CloseModal,"modal-close");
        }
        void SelectNode(string id)
        {var part=S.parts.FirstOrDefault(p=>owner.Build.PartId(p)==id);if(part)SelectInstance(part);}
        void RefreshTiming()
        {
            var n=owner.Build.Nodes.FirstOrDefault(n=>n.instanceId==nodeKey);if(n==null)return;
            root.Q<Slider>("stage-delay").SetValueWithoutNotify(n.delay);root.Q<Toggle>("stage-separate").SetValueWithoutNotify(n.autoSeparate);root.Q<Slider>("stage-time").SetValueWithoutNotify(n.separation);
            Text("timing-message","预设自动执行，起飞后不能改变。");
        }
        void ApplyTiming()
        {
            float delay=Mathf.Round(root.Q<Slider>("stage-delay").value*10)/10,at=Mathf.Round(root.Q<Slider>("stage-time").value*10)/10;
            if(at<delay+.2f){Text("timing-message","分离至少要晚于启动 0.2 s；当前设定未应用。");return;}
            if(owner.Build.SetTiming(nodeKey,delay,at,root.Q<Toggle>("stage-separate").value)){Toast("自动时序已保存，起飞后锁定。");RefreshTiming();}
        }
        void RefreshFlight(bool landed)
        {
            float height=landed?S.lastHeight:Mathf.Max(0,S.LiveHeight),prior=S.CurrentReport?.previousBestHeight??S.progress.data.best;
            bool water=S.CurrentReport?.WaterLanding==true;
            Text("live-height",height.ToString("F1")+" m");Text("flight-state",landed?(S.LastFailure=="BOTTLE BURST"?"瓶体爆裂":water?"已落水":"已落地"):S.IsSettling?(water?"落水，正在停稳":"触地，正在停稳"):S.LiveVelocity.y>0?"↑ 仍在上升":"↓ 正在回落");
            Text("flight-record","本次最高 "+Mathf.Max(height,S.LivePeak).ToString("F1")+" m\n原纪录 "+prior.ToString("F1")+" m");
            float target=S.CurrentReport?.targetHeight??0;Text("ruler-top",Mathf.Max(25,Mathf.Ceil(Mathf.Max(height,target)/25)*25).ToString("F0")+" m");Text("ruler-target",target>0?target.ToString("F0")+" m 目标":"个人纪录");
            bool beat=height>prior+.3f&&height>1;Show("record-beat",beat);Text("record-beat","新纪录！再高一点。");
            root.Q("view-follow").EnableInClassList("selected",!owner.FlightCamera.Wide);root.Q("view-wide").EnableInClassList("selected",owner.FlightCamera.Wide);
        }
        void RefreshResult()
        {
            var report=S.LastReport;if(report==null)return;
            Text("result-title",report.design?.name??S.ActiveDesignName);Text("result-message",owner.Tutorial&&owner.Tutorial.JustCompleted?"已掌握试飞技巧！":report.failure=="BOTTLE BURST"?"气压超过了瓶体极限。":S.LastWasRecord?"这堆破烂，真行。":report.peak<.4f?"先让它离地。":"又收集到一点线索。");
            Text("result-height",report.peak.ToString("F1")+" m");float delta=report.peak-report.previousBestHeight;
            Text("result-record",report.wasRecord?"新纪录 ↑ "+Mathf.Max(0,delta).ToString("F1")+" m":delta<-.01f?"距离纪录 "+(-delta).ToString("F1")+" m":"与纪录持平");
            Text("result-goal",report.targetHeight>0?(report.peak>=report.targetHeight?"✓ 跨过了 ":"未达到 ")+report.targetHeight.ToString("F0")+" m 目标":"继续探索更高的造法");
            var next=S.progress.NextHeightMilestone;Text("result-next","上次纪录 "+report.previousBestHeight.ToString("F1")+" m\n"+(next==null?"所有里程碑已完成，继续刷新纪录。":"下一站 "+next.height.ToString("F0")+" m · 还差 "+Mathf.Max(0,next.height-report.peak).ToString("F1")+" m"));
            Text("result-points","+"+report.earnedCoins+" 金币");var reward=S.progress.LastHeightReward;
            Text("reward-detail","首达 +"+reward.milestones+"     纪录 +"+reward.record+"     资助 +"+reward.grant+"     研究 +"+reward.research);
            string evidence=!report.landed?"本次飞行提前结束，保留已有峰值。":report.DetachedCount>0?"有 "+report.DetachedCount+" 处结构失效。":report.SeparatedCount>0?"按预设完成了 "+report.SeparatedCount+" 次分离。":report.maximumAscentTilt>30?"上升出现明显偏斜。":"上升结构完整，没有明显翻滚。";
            Text("result-observation",report.WaterLanding?"已落入湖中，火箭经水的阻力与浮力停稳。":evidence);Text("result-detail",report.Advice(S.Mission));
            plot.Set(S.PreviousReport,report);Text("plot-caption",S.PreviousReport!=null?"实测高度 / 时间 · 实线本次，虚线上次":"首次实测高度 / 时间");
            Button("retry-same",null,owner.PrimaryAvailable);Button("result-modify",null,owner.PrimaryAvailable);Button("result-save",null,owner.PrimaryAvailable);
            if(lastReportId!=report.flightId){lastReportId=report.flightId;confirmRisk=false;}
        }
        void RewardDetails()
        {
            var r=S.progress.LastHeightReward;Information("本次收益 +"+S.LastEarned,"首次里程碑 +"+r.milestones+"\n纪录改进 +"+r.record+"\n试验资助 +"+r.grant+"\n研究订单 +"+r.research+"\n\n相同高度不会重复领取纪录与里程碑奖励。恢复日志也不会重新发放金币。");
        }
    }
}
