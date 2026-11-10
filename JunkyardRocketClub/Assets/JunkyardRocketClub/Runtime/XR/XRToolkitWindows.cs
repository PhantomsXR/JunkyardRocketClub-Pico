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
        FlightReport resultSource;string resultSignature;public ScrollView ResultScroll {get;private set;}
        public void OpenUtility(string id)
        {
            if(TutorialActive)return;
            if(id=="play-mode"){ShowPlayModes();return;}
            if(AvatarEditing&&id!="points")EndAvatarEditing();
            if(RoomMode&&new[]{"points","avatar-open","collection-open","ranking-open","goal-open","club-journey","economy","save-blueprint"}.Contains(id))return;
            if(!RoomMode&&(id=="voice-open"||id.StartsWith("room-",StringComparison.Ordinal)))return;
            if(id=="room-members"||id=="room-teams"){ShowRoomMembers(id=="room-teams");return;}
            if(id=="room-invite"){EnsureMobileSurface();mobileUI.InvokeSharedRoomInvite();return;}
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
                Result=NewSurface("settlement",new Vector2(600,520));Result.Root.AddToClassList("window");Theme(Result.Root,XRUIColorRole.WindowSurface,1);Theme(Result.Root,XRUIColorRole.WindowRule,2);Result.Transform.localScale*=.76f;var head=S.rig.view.transform;Result.Transform.position=FreeRoomActive?head.TransformPoint(Vector3.forward*.42f):Table.Layout.assemblyAnchor.position+Vector3.up*.28f;Result.Transform.rotation=Quaternion.LookRotation(Result.Transform.position-head.position,Vector3.up);FrameWindow(Result);
            }
            Show(Result,!PopoverOpen);var source=S.CurrentReport?.completed==true?S.CurrentReport:S.LastReport;if(source==null){if(DisplayedResult==null&&Result.Root.childCount==0)Text(Result.Root,"result-loading","正在整理飞行详情…");return;}
            string signature=source.flightId+"/"+source.peak+"/"+source.duration+"/"+source.earnedCoins+"/"+source.failure+"/"+(source.samples?.Count??0)+"/"+(source.events?.Count??0)+"/"+source.maximumHorizontalDistance+"/"+source.launchMass+"/"+source.maximumAscentTilt;
            if(resultSource==source&&signature==resultSignature&&DisplayedResult!=null)return;resultSource=source;resultSignature=signature;DisplayedResult=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(source));DisplayedResult.events??=new List<FlightEvent>();float scroll=ResultScroll?.scrollOffset.y??0;Forget(Result.Root);Result.Root.Clear();BuildResult(DisplayedResult);ResultScroll.scrollOffset=new Vector2(0,scroll);
        }
        void BuildResult(FlightReport report)
        {
            var copy=HeightSettlementContent.Build(Club,report,S.PreviousReport);
            var heading=new VisualElement();heading.AddToClassList("result-heading");Result.Root.Add(heading);Text(heading,"result-title","飞行详情",21);var badge=Text(heading,"result-status",copy.Status,13);badge.AddToClassList("status-badge");Theme(badge,XRUIColorRole.WindowSection,1);
            Text(Result.Root,"result-design",ClubLocale.Raw(copy.Title),14,true).AddToClassList("result-design");Rule(Result.Root,"result-heading-rule");
            var metrics=new VisualElement();metrics.AddToClassList("result-metrics");Result.Root.Add(metrics);var hero=new VisualElement();hero.AddToClassList("result-hero");metrics.Add(hero);
            Text(hero,"result-height-caption","最高高度",12,true);Text(hero,"result-height",copy.Height,38);Text(hero,"result-record",copy.Record,13,true);
            var grid=new VisualElement();grid.AddToClassList("metric-grid");metrics.Add(grid);
            void Metric(string id,string title,string value){var cell=new VisualElement();cell.AddToClassList("metric-cell");grid.Add(cell);Text(cell,id+"-caption",title,12,true);Text(cell,id,value,18);}
            Metric("result-duration","飞行时间",report.duration.ToString("F1")+" s");Metric("result-distance","水平距离",report.maximumHorizontalDistance.ToString("F1")+" m");Metric("result-mass","起飞质量",(report.launchMass*1000).ToString("F0")+" g");Metric("result-tilt","最大倾角",report.maximumAscentTilt.ToString("F0")+"°");
            Rule(Result.Root,"result-metrics-rule");ResultScroll=Body(Result);var body=ResultScroll;
            Section(body,"试飞分析","result-summary",copy.Summary);Section(body,"本次目标","result-goal",copy.Goal);if(copy.ShowGrowth)Section(body,"研究与成果","result-growth",copy.Growth);Section(body,"这次改了什么","experiment-changes",copy.Changes);Section(body,"实测对照","experiment-measurements",copy.Measurements);Text(body,"experiment-caution",copy.Caution,14,true);Section(body,"下次可以怎么改","result-detail",copy.NextTry);Plot(body,S.PreviousReport,report);Text(body,"plot-caption",copy.PlotCaption,14,true);if(copy.ShowMoments)Section(body,"关键时刻","experiment-moments",copy.Moments);Section(body,"飞行观察","result-observation",copy.Observation);Section(body,"本次收益 "+copy.Points,"reward-detail",copy.RewardDetails);Section(body,"社团与下一目标","result-next",copy.Next);
            void Emphasize(string id,XRUIColorRole role){var label=Result.Root.Q<Label>(id);if(label==null)return;themed.RemoveAll(t=>t.element==label&&t.kind==0);Theme(label,role);}
            bool comparable=report.ComparableExperiment(S.PreviousReport);float change=comparable?report.peak-S.PreviousReport.peak:0;
            Emphasize("result-record",report.wasRecord||change>.1f?XRUIColorRole.SocketReady:change<-.1f?XRUIColorRole.PressureWarning:XRUIColorRole.WindowMuted);
            if(comparable){Emphasize("experiment-measurements",XRUIColorRole.WindowText);if(report.ChangesFrom(S.PreviousReport,S.shop.catalog).Count==1)Emphasize("experiment-changes",XRUIColorRole.WindowText);}
            Emphasize("result-detail",XRUIColorRole.WindowText);
            BeginResultCounting(Result.Root.Q<Label>("result-height"),Result.Root.Q<Label>("result-record"),report.peak,copy.Height);
            Text(Result.Root,"result-scroll-hint","上下轻扫查看完整详情",12,true).AddToClassList("reading-hint");Rule(Result.Root,"result-footer-rule");var actions=new VisualElement();actions.AddToClassList("actions");actions.AddToClassList("result-actions");Result.Root.Add(actions);MakePrimary(Button(actions,"result-edit","返回改配",()=>S.Retry()));Button(actions,"result-save","保存蓝图",SaveDesign);
        }
        public bool ReopenResult(){if(S.phase!=SessionPhase.Result)return false;RefreshResult();return true;}
    }
}
