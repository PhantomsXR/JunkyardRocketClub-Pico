using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        public Canvas ResultCanvas {get;private set;}
        public ScrollRect ResultDetailsScroll {get;private set;}
        XRHeadFollowPanel resultFollow;bool resultPositioned;
        FlightReport resultSource,resultSnapshot,resultBeforeSnapshot;string resultSignature;
        public FlightReport DisplayedResult=>Toolkit?Toolkit.DisplayedResult:resultSnapshot;
        void ResetResultSnapshot(){resultPositioned=false;resultSource=resultSnapshot=resultBeforeSnapshot=null;resultSignature=null;ResultDetailsScroll=null;}
        void BuildFlightResult()
        {
            resultDismissed=false;ResultCanvas.transform.localScale=Vector3.one*.76f;var root=(RectTransform)ResultCanvas.transform;root.pivot=new Vector2(.5f,.5f);
            resultFollow.ChestFollow=true;resultFollow.ChestDrop=.16f;resultFollow.Distance=.38f;resultFollow.enabled=false;if(!resultPositioned){resultFollow.Snap();resultPositioned=true;}
            root.sizeDelta=phasePanel.sizeDelta=new Vector2(600,520);RefreshResultData(true);
        }
        void RefreshResultData(bool force=false)
        {
            if(S.phase!=SessionPhase.Result||!ResultPresentationReady)return;
            var source=S.CurrentReport?.completed==true?S.CurrentReport:S.LastReport;
            if(source==null)
            {
                if(force&&resultSnapshot==null){Clear(phasePanel);MakeText(phasePanel,"result-loading","正在整理飞行详情…",Vector2.zero,new Vector2(520,48),18,XRUIColorRole.SecondaryText);}
                return;
            }
            var signature=source.flightId+"/"+source.completedUtc+"/"+source.peak+"/"+source.duration+"/"+source.earnedCoins+"/"+source.maximumHorizontalDistance+"/"+source.launchMass+"/"+source.maximumAscentTilt+"/"+(source.events?.Count??0)+"/"+(source.samples?.Count??0)+"/"+(source.researchCompleted?.Count??0)+"/"+(source.designRewards?.Count??0)+"/"+source.failure+"/"+source.wasRecord+"/"+source.previousBestHeight+"/"+source.design?.name;
            if(!force&&resultSource==source&&signature==resultSignature&&ResultDetailsScroll)return;
            float scroll=resultSnapshot!=null&&resultSnapshot.flightId==source.flightId&&ResultDetailsScroll?ResultDetailsScroll.verticalNormalizedPosition:1;
            resultSource=source;resultSignature=signature;resultSnapshot=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(source));resultSnapshot.events??=new List<FlightEvent>();
            resultBeforeSnapshot=S.PreviousReport==null?null:JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(S.PreviousReport));
            Clear(phasePanel);BuildResultContents(resultSnapshot,HeightSettlementContent.Build(Club,resultSnapshot,resultBeforeSnapshot));
            ResultDetailsScroll.verticalNormalizedPosition=scroll;
        }
        void BuildResultContents(FlightReport report,HeightSettlementContent copy)
        {
            MakeText(phasePanel,"result-title","飞行详情",new Vector2(-150,229),new Vector2(236,32),24);
            var badge=Box(phasePanel,"Settlement status",new Vector2(185,229),new Vector2(166,28),ColorFor(XRUIColorRole.WindowSection),false);badge.GetComponent<XRSpatialUISurface>().WhiteOutline=false;badge.GetComponent<XRSpatialUISurface>().ColorRole=XRUIColorRole.WindowSection;badge.GetComponent<XRSpatialUISurface>().color=ColorFor(XRUIColorRole.WindowSection);
            MakeText(badge,"result-status",copy.Status,Vector2.zero,new Vector2(152,26),15).alignment=TextAlignmentOptions.Center;
            MakeText(phasePanel,"result-design",ClubLocale.Raw(copy.Title),new Vector2(-68,199),new Vector2(400,26),16,XRUIColorRole.SecondaryText);
            WindowRule(phasePanel,"Result heading rule",181);
            MakeText(phasePanel,"result-height-caption","最高高度",new Vector2(-167,164),new Vector2(200,22),13,XRUIColorRole.SecondaryText);
            MakeText(phasePanel,"result-height",copy.Height,new Vector2(-167,131),new Vector2(200,54),40);
            MakeText(phasePanel,"result-record",copy.Record,new Vector2(-167,96),new Vector2(200,32),14,XRUIColorRole.SecondaryText);
            void Metric(string id,string title,string value,float x,float y)
            {MakeText(phasePanel,id+"-caption",title,new Vector2(x,y+14),new Vector2(134,20),13,XRUIColorRole.SecondaryText);MakeText(phasePanel,id,value,new Vector2(x,y-7),new Vector2(134,28),19);}
            Metric("result-duration","飞行时间",report.duration.ToString("F1")+" s",44,152);
            Metric("result-distance","水平距离",report.maximumHorizontalDistance.ToString("F1")+" m",195,152);
            Metric("result-mass","起飞质量",(report.launchMass*1000).ToString("F0")+" g",44,104);
            Metric("result-tilt","最大倾角",report.maximumAscentTilt.ToString("F0")+"°",195,104);
            WindowRule(phasePanel,"Result metrics rule",74);

            const float viewportHeight=228,width=520;
            var host=Rect(phasePanel,"Result reading area",new Vector2(0,-50),new Vector2(548,viewportHeight));
            var viewport=Rect(host,"Viewport",Vector2.zero,new Vector2(548,viewportHeight));viewport.gameObject.AddComponent<RectMask2D>();
            var content=Rect(viewport,"Expanded flight details",Vector2.zero,new Vector2(548,viewportHeight));content.anchorMin=content.anchorMax=new Vector2(.5f,1);content.pivot=new Vector2(.5f,1);content.anchoredPosition=Vector2.zero;
            var scroll=host.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.inertia=false;scroll.scrollSensitivity=24;ResultDetailsScroll=scroll;
            var hit=host.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            float cursor=10;
            TMP_Text Text(string id,string value,int size=16,bool heading=false)
            {
                var label=MakeText(content,id,value,Vector2.zero,new Vector2(width,32),size,heading?XRUIColorRole.Text:XRUIColorRole.SecondaryText);
                label.alignment=TextAlignmentOptions.TopLeft;label.fontWeight=heading?FontWeight.Medium:FontWeight.Regular;
                float height=Mathf.Max(24,Mathf.Ceil(label.GetPreferredValues(label.text,width-16,float.PositiveInfinity).y)+6);
                var r=label.rectTransform;r.anchorMin=r.anchorMax=new Vector2(.5f,1);r.pivot=new Vector2(.5f,1);r.anchoredPosition=new Vector2(0,-cursor);r.sizeDelta=new Vector2(width,height);cursor+=height+6;return label;
            }
            void Section(string title,string id,string value)
            {if(string.IsNullOrEmpty(value))return;if(cursor>12){cursor+=6;var divider=WindowGraphic(content,id+"-rule",Vector2.zero,new Vector2(width,.6f),XRUIColorRole.WindowRule).rectTransform;divider.anchorMin=divider.anchorMax=divider.pivot=new Vector2(.5f,1);divider.anchoredPosition=new Vector2(0,-cursor);cursor+=12;}Text(id+"-heading",title,17,true);Text(id,value);}
            Section("试飞分析","result-summary",copy.Summary);
            Section("本次目标","result-goal",copy.Goal);
            if(copy.ShowGrowth)Section("研究与成果","result-growth",copy.Growth);
            Section("这次改了什么","experiment-changes",copy.Changes);
            Section("实测对照","experiment-measurements",copy.Measurements);
            Text("experiment-caution",copy.Caution);
            Section("下次可以怎么改","result-detail",copy.NextTry);
            cursor+=8;Text("plot-heading","高度 / 时间",18,true);
            var chartRect=Rect(content,"Flight details plot",Vector2.zero,new Vector2(488,156));chartRect.anchorMin=chartRect.anchorMax=new Vector2(.5f,1);chartRect.pivot=new Vector2(.5f,1);chartRect.anchoredPosition=new Vector2(0,-cursor-24);
            var chart=chartRect.gameObject.AddComponent<XRFlightPlotGraphic>();chart.Setup(report,resultBeforeSnapshot);chart.ApplyPalette(ActivePalette,HighContrast);chart.raycastTarget=false;
            var heightAxis=MakeText(content,"plot-height-limit",chart.HeightLimit.ToString("F0")+" m",Vector2.zero,new Vector2(width,24),14,XRUIColorRole.SecondaryText);heightAxis.rectTransform.anchorMin=heightAxis.rectTransform.anchorMax=new Vector2(.5f,1);heightAxis.rectTransform.pivot=new Vector2(.5f,1);heightAxis.rectTransform.anchoredPosition=new Vector2(0,-cursor);
            var moments=report.ExperimentMoments();
            for(int i=0;i<moments.Count&&i<3;i++)
            {
                var e=moments[i].measurement;var marker=MakeText(chartRect,"plot-moment-"+(i+1),(i+1).ToString(),new Vector2(Mathf.Clamp(e.time/chart.TimeLimit*488-244,-230,230),Mathf.Clamp(-156+Mathf.Clamp01(e.height/chart.HeightLimit)*156,-142,-14)),new Vector2(24,24),14,XRUIColorRole.Text);
                marker.rectTransform.anchorMin=marker.rectTransform.anchorMax=new Vector2(.5f,1);marker.alignment=TextAlignmentOptions.Center;marker.fontWeight=FontWeight.Bold;
            }
            cursor+=188;
            var timeAxis=Text("plot-time-limit","0 → "+chart.TimeLimit.ToString("F1")+" s",14);timeAxis.alignment=TextAlignmentOptions.TopRight;
            Text("plot-caption",copy.PlotCaption,15);
            if(copy.ShowMoments&&!string.IsNullOrEmpty(copy.Moments))Section("关键时刻","experiment-moments",copy.Moments);
            Section("飞行观察","result-observation",copy.Observation);
            Section("本次收益 "+copy.Points,"reward-detail",copy.RewardDetails);
            Text("result-points",copy.Points,20,true);
            Section("社团与下一目标","result-next",copy.Next);
            content.sizeDelta=new Vector2(548,cursor+8);
            var rail=WindowGraphic(phasePanel,"Result scroll rail",new Vector2(282,-50),new Vector2(2,viewportHeight),XRUIColorRole.WindowRule).rectTransform;
            var thumb=WindowGraphic(rail,"Result scroll position",Vector2.zero,new Vector2(2,32),XRUIColorRole.WindowControl).rectTransform;
            void PositionIndicator(Vector2 _)
            {
                float h=Mathf.Max(24,viewportHeight*viewportHeight/content.rect.height);thumb.sizeDelta=new Vector2(2,h);thumb.anchoredPosition=new Vector2(0,(Mathf.Clamp01(scroll.verticalNormalizedPosition)-.5f)*(viewportHeight-h));
            }
            scroll.onValueChanged.AddListener(PositionIndicator);scroll.verticalNormalizedPosition=1;PositionIndicator(Vector2.up);
            MakeText(phasePanel,"result-scroll-hint","上下滑动查看完整详情",new Vector2(0,-180),new Vector2(540,18),12,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
            WindowRule(phasePanel,"Result footer rule",-197);
            MakeButton(phasePanel,"result-edit","返回改配",()=>Club.Advance(),new Vector2(-132,-226),new Vector2(240,46));
            MakeButton(phasePanel,"result-save","保存蓝图",ShowSaveDesign,new Vector2(132,-226),new Vector2(240,46));
        }
    }
}
