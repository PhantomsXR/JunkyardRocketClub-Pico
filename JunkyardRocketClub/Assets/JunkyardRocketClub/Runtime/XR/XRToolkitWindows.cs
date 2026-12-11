using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        [System.Flags] enum ResultReward { None=0, Record=1, Task=2, Unlock=4 }
        string rewardAudioFlight;
        ResultReward rewardAudioPending;
        float nextRewardAudio;

        ResultReward RewardsFor(FlightReport report)
        {
            if(!ClubProgress.ValidEconomyFlight(report)||!S.progress.data.settled.Contains(report.flightId))return ResultReward.None;
            var reward=report.wasRecord?ResultReward.Record:ResultReward.None;
            var progress=S.progress.data;
            if(report.economyReward?.contract>0||report.supportFlight&&report.economyReward?.grant>0||
                report.missionSucceeded&&!string.IsNullOrEmpty(report.focusGoalId)&&report.focusGoalId!="record"||
                report.researchCompleted?.Any(progress.heightResearch.Contains)==true)
                reward|=ResultReward.Task;
            if(report.designRewards?.Any(progress.materialGrants.Contains)==true)reward|=ResultReward.Unlock;
            return reward;
        }
        internal bool HandlesResultRewardAudio(FlightReport report)=>!TutorialActive&&!RoomMode&&RewardsFor(report)!=ResultReward.None;

        void TickResultRewardAudio()
        {
            if(S.phase!=SessionPhase.Result){rewardAudioPending=ResultReward.None;return;}
            var report=S.CurrentReport;
            if(!ResultWindowOpen||PopoverOpen||S.IsPaused||report==null||report!=resultSource||
                !Result.Visible||!Result.InputReady||Result.IntroAt>=0||Result.ViewFitPending)return;
            if(rewardAudioFlight!=report.flightId)
            {
                rewardAudioFlight=report.flightId;
                rewardAudioPending=RewardsFor(report);
                nextRewardAudio=Time.unscaledTime;
            }
            if(rewardAudioPending==ResultReward.None||Time.unscaledTime<nextRewardAudio)return;
            var current=(rewardAudioPending&ResultReward.Record)!=0?ResultReward.Record:
                (rewardAudioPending&ResultReward.Task)!=0?ResultReward.Task:ResultReward.Unlock;
            rewardAudioPending&=~current;
            string cue=current==ResultReward.Record?"record":current==ResultReward.Task?"ui-task-complete":"ui-material-unlocked";
            nextRewardAudio=Time.unscaledTime+S.feedback.XRRewardAudio(cue,Result.Transform.position)+.12f;
        }
        FlightReport resultSource;string resultSignature;public ScrollView ResultScroll {get;private set;}
        public void OpenUtility(string id)
        {
            if(TutorialActive)return;
            if(id=="play-mode"){ShowPlayModes();return;}
            if(AvatarEditing&&id!="points")EndAvatarEditing();
            if(RoomMode&&new[]{"points","avatar-open","collection-open","ranking-open","goal-open","club-journey","economy","save-blueprint"}.Contains(id))return;
            if(!RoomMode&&(id=="voice-open"||id.StartsWith("room-",StringComparison.Ordinal)))return;
            if(id=="room-members"||id=="room-teams"){ShowRoomMembers(id=="room-teams");return;}
            if(id=="room-invite"){if(!MemberInviteAvailable)return;EnsureMobileSurface();bool copied=mobileUI.InvokeSharedRoomInvite();memberInviteCopiedUntil=copied?Time.unscaledTime+2.5f:0;S.Notify(copied?"邀请地址已复制":"房间尚未连接");return;}
            if(TryOpenNativeRoomDialog(id))return;
            if(id=="voice-open"){OpenRoomVoice();return;}
            if(id=="avatar-open"){OpenAvatarBuilder();return;}
            if(id=="points"){OpenMobileWindow("economy");return;}
            OpenMobileWindow(id);
        }
        public void SaveDesign()=>OpenMobileWindow("save-blueprint");
        public void Installed(WorkshopPart part)
        {
            var node=Club.Build.Nodes.FirstOrDefault(n=>n.instanceId==Club.Build.PartId(part));
            bool movable=node!=null||part.definition.kind==PartKind.Fin||part.definition.kind==PartKind.Weight;
            int actions=1+(movable?4:part==S.bottle?1:0)+(node!=null&&(part.definition.ability==ModuleAbility.Separation||part.definition.ability==ModuleAbility.DelayValve)||part.definition.id=="P04"?1:0);
            var w=Window("已装 · "+part.definition.title,Mathf.Clamp(160+51*actions,260,500));var body=Body(w);Text(body,"installed-description",part.definition.description);
            if(node!=null||part.definition.kind==PartKind.Fin||part.definition.kind==PartKind.Weight)
            {
                Button(body,"part-up","上移",()=>Controller.MoveSelected(Vector3.up*.02f));Button(body,"part-down","下移",()=>Controller.MoveSelected(Vector3.down*.02f));
                Button(body,"part-left",node!=null?"左移":"旋转 −",()=>{if(node!=null)Controller.MoveSelected(Vector3.left*.01f);else Controller.RotateSelected(-5);});
                Button(body,"part-right",node!=null?"右移":"旋转 +",()=>{if(node!=null)Controller.MoveSelected(Vector3.right*.01f);else Controller.RotateSelected(5);});
            }
            else if(part==S.bottle)Button(body,"installed-parts","已装部件",InstalledParts);
            if(node!=null&&(part.definition.ability==ModuleAbility.Separation||part.definition.ability==ModuleAbility.DelayValve))Button(body,"part-timing","自动时序",()=>Timing(node));else if(part.definition.id=="P04")Button(body,"nozzle-mode","切换喷嘴工况",()=>Club.CycleNozzle());
            Button(body,"quick-detach","快拆",()=>Controller.Detach());
        }
        void InstalledParts()
        {
            var w=Window("已装部件",480);var body=Body(w);foreach(var group in S.parts.Where(p=>p.attached&&p!=S.bottle).GroupBy(p=>p.definition.kind)){var part=group.First();Button(body,"installed-"+part.definition.id,part.definition.title+" · "+group.Count()+" 件",()=>Controller.SelectInstance(part));}
            if(S.reinforced)Button(body,"detach-tape","加固带 · 快拆",()=>Controller.TryDetachReinforcement());
        }
        void Timing(BuildNode node)
        {
            var definition=Club.Build.Definition(node);bool valve=definition.ability==ModuleAbility.DelayValve;
            if(!valve&&definition.ability!=ModuleAbility.Separation)return;
            var w=Window("自动时序",valve?260:380);var body=Body(w);float delay=node.delay,separation=node.separation;bool split=node.autoSeparate;
            var start=new Slider("启动延时 / s",0,3){name="stage-delay",value=delay,showInputField=true};body.Add(start);Track(start);start.RegisterValueChangedCallback(e=>delay=e.newValue);
            if(!valve)
            {
                var at=new Slider("分离时刻 / s",.2f,8){name="stage-time",value=separation,showInputField=true};body.Add(at);Track(at);at.RegisterValueChangedCallback(e=>separation=e.newValue);
                Button(body,"stage-split",split?"自动分离 · 开":"自动分离 · 关",()=>{split=!split;ClubLocaleView.Set(Buttons["stage-split"],split?"自动分离 · 开":"自动分离 · 关");});
            }
            Text(body,"timing-message",valve?"预设开启延时，始终保持连接。串联阀门延时累加。":"预设自动执行，起飞后不能改变。",14,true);
            var apply=Button(body,"stage-apply","应用时序",()=>
            {
                float startAt=Mathf.Round(delay*10)/10,splitAt=Mathf.Round(separation*10)/10;
                if(!valve&&splitAt<startAt+.2f){Set("timing-message","分离至少要晚于启动 0.2 s；当前设定未应用。");return;}
                if(Club.Build.SetTiming(node.instanceId,startAt,splitAt,!valve&&split)){S.Notify("自动时序已保存，起飞后锁定。");ClosePopover();}
            });MakePrimary(apply);

        }
        void Plot(VisualElement parent,FlightReport before,FlightReport report){var plot=new FlightComparisonPlot{ShowMoments=true,PaperTheme=false};plot.style.height=170;plot.style.flexShrink=0;parent.Add(plot);plot.Set(before,report);plot.ApplyPalette(facade.ActivePalette,S.progress.data.uiHighContrast,S.progress.data.uiReduceTransparency);}
        FlightReport settlementArrival;float settlementArrivedAt=-1;
        void ObserveSettlement()
        {
            if(S.phase!=SessionPhase.Result){settlementArrival=null;settlementArrivedAt=-1;return;}
            if(RoomMode||TutorialActive)return;
            var completed=S.CurrentReport??S.LastReport;
            if(completed==null||settlementArrival==completed)return;
            settlementArrival=completed;settlementArrivedAt=Time.unscaledTime;
            // A terminal flight result owns focus, including zero-sample pressure
            // failures. Preparation dialogs cannot cover its recovery actions.
            ClosePopover();MenuExpanded=MaterialsExpanded=false;ClearPartApproach();
        }
        void RefreshResult()
        {
            if(TutorialActive||RoomMode||AvatarEditing){if(Result!=null){Show(Result,false);}return;}
            if(S.phase!=SessionPhase.Result||!ResultReady)return;
            if(Result==null)
            {
                Result=NewSurface("settlement",new Vector2(600,520));Result.Root.AddToClassList("window");Theme(Result.Root,XRUIColorRole.WindowSurface,1);Theme(Result.Root,XRUIColorRole.WindowRule,2);Result.Transform.localScale*=.76f;var head=S.rig.view.transform;Result.Transform.position=FreeRoomActive?head.TransformPoint(Vector3.forward*.42f):Table.Layout.assemblyAnchor.position+Vector3.up*(.28f*XRDisplayPolicy.WorkspaceScale);Result.Transform.rotation=Quaternion.LookRotation(Result.Transform.position-head.position,Vector3.up);FrameWindow(Result);
            }
            Show(Result,!PopoverOpen);var source=S.CurrentReport?.completed==true?S.CurrentReport:S.LastReport;if(source==null){if(DisplayedResult==null&&Result.Root.childCount==0)Text(Result.Root,"result-loading","正在整理飞行详情…");return;}
            var reward=source.economyReward;
            string signature=source.flightId+"/"+source.peak+"/"+source.duration+"/"+source.earnedCoins+"/"+source.failure+"/"+(source.samples?.Count??0)+"/"+(source.events?.Count??0)+"/"+source.maximumHorizontalDistance+"/"+source.launchMass+"/"+source.maximumAscentTilt+
                "/"+source.landed+"/"+source.wasRecord+"/"+source.previousBestHeight+"/"+source.missionSucceeded+"/"+source.focusGoalId+"/"+source.focusGoalTitle+
                "/"+reward?.contractId+"/"+reward?.contractProgress+"/"+reward?.contractRequired+"/"+reward?.contract+"/"+reward?.contractMissed+"/"+reward?.grant+
                "/"+string.Join(",",source.researchCompleted??Enumerable.Empty<string>())+"/"+string.Join(",",source.designRewards??Enumerable.Empty<string>());
            if(resultSource==source&&signature==resultSignature&&DisplayedResult!=null)return;
            float scroll=DisplayedResult?.flightId==source.flightId?ResultScroll?.scrollOffset.y??0:0;
            resultSource=source;
            resultSignature=signature;
            DisplayedResult=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(source));
            DisplayedResult.events??=new List<FlightEvent>();
            DisplayedResult.samples??=new List<FlightSample>();
            Forget(Result.Root);
            Result.Root.Clear();
            BuildResult(DisplayedResult);
            ResultScroll.scrollOffset=new Vector2(0,scroll);
        }
        void BuildResult(FlightReport report)
        {
            var before=S.PreviousReport;
            var copy=HeightSettlementContent.Build(Club,report,before);
            var heading=new VisualElement();
            heading.AddToClassList("result-heading");
            Result.Root.Add(heading);
            Text(heading,"result-title","飞行结算",21);
            Text(heading,"result-design",ClubLocale.Raw(copy.Title),15,true).AddToClassList("result-design");
            Rule(Result.Root,"result-heading-rule");

            ResultScroll=Body(Result);
            var body=ResultScroll;
            var overview=new VisualElement{name="result-overview"};
            overview.AddToClassList("result-overview");
            body.Add(overview);
            // Give the summary one viewport. A swipe anywhere over it reveals the report.
            body.contentViewport.RegisterCallback<GeometryChangedEvent>(e=>overview.style.minHeight=e.newRect.height);
            BuildResultOverview(overview,report,before,copy);
            BuildResultDetails(body,report,before,copy);

            Text(Result.Root,"result-scroll-hint","向下滑看试飞分析",15,true).AddToClassList("reading-hint");
            Rule(Result.Root,"result-footer-rule");
            var actions=new VisualElement();
            actions.AddToClassList("actions");
            actions.AddToClassList("result-actions");
            Result.Root.Add(actions);
            MakePrimary(Button(actions,"result-edit","返回改配",()=>S.Retry()));
            Button(actions,"result-save","保存蓝图",SaveDesign);
        }
        void BuildResultOverview(VisualElement overview,FlightReport report,FlightReport before,HeightSettlementContent copy)
        {
            bool burst=report.failure=="BOTTLE BURST";
            bool showHeight=!burst&&report.peak>=.4f;
            var rewards=RewardsFor(report);
            bool record=showHeight&&(rewards&ResultReward.Record)!=0;
            bool firstRecord=record&&report.previousBestHeight<=.1f;
            string title=burst?"瓶体爆裂":!showHeight?"还没离架":firstRecord?"第一份飞行纪录":record?"个人新纪录":"最高高度";
            var status=Text(overview,"result-status",title,showHeight?23:44);
            status.AddToClassList("result-main-title");
            if(record||!showHeight)
            {
                themed.RemoveAll(t=>t.element==status);
                Theme(status,record?XRUIColorRole.SocketCandidate:XRUIColorRole.PressureWarning);
            }
            if(showHeight)
            {
                var height=Text(overview,"result-height",copy.Height,66);
                height.AddToClassList("result-main-height");
                string comparison="";
                if(record&&!firstRecord)
                    comparison="原纪录 "+report.previousBestHeight.ToString("F1")+" m · 提高 "+(report.peak-report.previousBestHeight).ToString("F1")+" m";
                else if(!record&&report.landed&&before?.landed==true&&report.ComparableExperiment(before))
                    comparison="较上次 "+(report.peak-before.peak).ToString("+0.0;-0.0;0.0")+" m";
                else if(!record&&report.previousBestHeight>.1f)
                    comparison="个人纪录 "+report.previousBestHeight.ToString("F1")+" m";
                var delta=string.IsNullOrEmpty(comparison)?null:Text(overview,"result-record",comparison,18,true);
                BeginResultCounting(height,delta,report.peak,copy.Height);
            }
            string highlight=burst?"下次先降低充气压力":ResultHighlight(report,rewards);
            Rule(overview,"result-outcome-rule");
            XRUIColorRole? ink=highlight.StartsWith("本次未达标 · ",System.StringComparison.Ordinal)?XRUIColorRole.PressureDanger:
                highlight.StartsWith("委托进度 ",System.StringComparison.Ordinal)?XRUIColorRole.PressureWarning:null;
            var outcome=Text(overview,"result-outcome",highlight,20,ink:ink);
            outcome.AddToClassList("result-outcome");
            if(highlight.StartsWith("✓",System.StringComparison.Ordinal))
            {
                themed.RemoveAll(t=>t.element==outcome&&t.kind==0);
                Theme(outcome,(rewards&ResultReward.Unlock)!=0?XRUIColorRole.SocketAvailable:XRUIColorRole.SocketReady);
            }
        }
        string ResultHighlight(FlightReport report,ResultReward rewards)
        {
            var focus=HeightExperimentGoals.ForReport(report);
            var research=(report.researchCompleted??Enumerable.Empty<string>())
                .Select(id=>HeightCareerRules.Active.research.FirstOrDefault(order=>order.id==id)).Where(order=>order!=null).ToArray();
            var stock=S.progress.data.materialGrants;
            var grants=(report.designRewards??Enumerable.Empty<string>()).Where(id=>stock.Contains(id))
                .Select(id=>S.shop.catalog.FirstOrDefault(part=>part.id==id)).Where(part=>part).ToArray();
            bool GrantsPart(HeightResearch order,RocketPartDefinition part)=>order.rewardPart==part.id||
                ClubEconomyRules.Active.tools.Any(tool=>tool.research==order.id&&tool.part==part.id);
            if((rewards&ResultReward.Unlock)!=0&&grants.Length>0)
            {
                var order=research.FirstOrDefault(r=>r.id==focus.id&&grants.Any(part=>GrantsPart(r,part)))??
                    research.FirstOrDefault(r=>grants.Any(part=>GrantsPart(r,part)));
                var part=order==null?grants[0]:grants.First(p=>GrantsPart(order,p));
                string completion=order==null?"✓ ":"✓ 完成 · "+HeightExperimentGoals.Research(order).title+" · ";
                return completion+"已解锁 "+part.title+" ×"+ClubMaterialCatalog.ResearchQuantity(part.id)+" 已入库";
            }

            var receipt=report.economyReward;
            if((rewards&ResultReward.Task)!=0)
            {
                if(focus.support&&receipt?.grant>0)return "✓ 任务完成 · "+focus.title+" · +"+receipt.grant+" 金币";
                if(receipt?.contract>0)return "✓ 任务完成 · "+receipt.contractTitle+" · +"+receipt.contract+" 金币";
                var completed=research.FirstOrDefault(r=>r.id==focus.id)??research.FirstOrDefault();
                return "✓ 任务完成 · "+(completed!=null?HeightExperimentGoals.Research(completed).title:focus.title);
            }
            if(!report.landed||report.peak<.4f||!string.IsNullOrEmpty(report.failure)||report.DetachedCount>0||report.BottleImpactStatus!=null)
                return report.Advice(S.Mission);
            if(focus.commission&&receipt?.contractId==focus.id&&receipt.contractRequired>0)
                return receipt.contractMissed?"本次未达标 · "+focus.title:
                    "委托进度 "+receipt.contractProgress+" / "+receipt.contractRequired+" · "+focus.title;
            if(focus.height>report.peak)return "高度还差 "+(focus.height-report.peak).ToString("F1")+" m";
            if(focus.research!=null&&focus.Outcome(report)==HeightGoalOutcome.Missed)return "本次未达标 · "+focus.title;
            return "保留设计，再做一次原样复测。";
        }
        void BuildResultDetails(ScrollView body,FlightReport report,FlightReport before,HeightSettlementContent copy)
        {
            if(report.HasFlight)
            {
                Section(body,"这次改了什么","experiment-changes",copy.Changes);
                Section(body,"实测对照","experiment-measurements",copy.Measurements);
                Text(body,"experiment-caution",copy.Caution,14,true);
            }
            Section(body,"试飞分析","result-summary",copy.Summary);
            if(report.HasFlight)
            {
                var grid=new VisualElement();
                grid.AddToClassList("metric-grid");
                body.Add(grid);
                void Metric(string id,string title,string value)
                {
                    var cell=new VisualElement();
                    cell.AddToClassList("metric-cell");
                    grid.Add(cell);
                    Text(cell,id+"-caption",title,14,true);
                    Text(cell,id,value,19);
                }
                Metric("result-duration","飞行时间",report.duration.ToString("F1")+" s");
                Metric("result-distance","水平距离",report.maximumHorizontalDistance.ToString("F1")+" m");
                Metric("result-mass","起飞质量",(report.launchMass*1000).ToString("F0")+" g");
                Metric("result-tilt","最大倾角",report.maximumAscentTilt.ToString("F0")+"°");
                Plot(body,before,report);
                Text(body,"plot-caption",copy.PlotCaption,14,true);
            }
            if(copy.ShowMoments)Section(body,"关键时刻","experiment-moments",copy.Moments);
            Section(body,"本次目标","result-goal",copy.Goal,copy.GoalOutcome switch
            {
                HeightGoalOutcome.Completed=>XRUIColorRole.MemberReady,
                HeightGoalOutcome.Missed=>XRUIColorRole.PressureDanger,
                _=>XRUIColorRole.PressureWarning
            });
            if(copy.ShowGrowth)Section(body,"研究与成果","result-growth",copy.Growth);
            Section(body,"飞行观察","result-observation",copy.Observation);
            Section(body,"本次收益 "+copy.Points,"reward-detail",copy.RewardDetails);
            Section(body,"下次可以怎么改","result-detail",copy.NextTry);
            Section(body,"社团与下一目标","result-next",copy.Next);
        }
        public bool ReopenResult(){if(S.phase!=SessionPhase.Result)return false;RefreshResult();return true;}
    }
}
