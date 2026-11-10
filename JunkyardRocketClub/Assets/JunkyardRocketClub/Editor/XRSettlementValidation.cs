#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static readonly string SettlementOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSettlementParity"));
        static async Task VerifyCompleteSettlement(WorkshopSession s,Action<bool,string> check)
        {
            if(UnityEditor.SessionState.GetBool(WindowPolishValidation,false))await VerifyResultRecovery(s,check);
            Directory.CreateDirectory(SettlementOutput);var ui=s.Tabletop.Workspace.UI;var canvas=ui.ResultCanvas;var scroll=ui.ResultDetailsScroll;
            var copy=HeightSettlementContent.Build(s.heightWorkshop,s.LastReport,s.PreviousReport);var labels=canvas.GetComponentsInChildren<TMP_Text>(true).ToDictionary(t=>t.name);
            var expected=new Dictionary<string,string>{{"result-design",copy.Title},{"result-height",copy.Height},{"result-status",copy.Status},{"result-record",copy.Record},{"result-summary",copy.Summary},{"result-goal",copy.Goal},{"result-next",copy.Next},{"experiment-changes",copy.Changes},{"experiment-measurements",copy.Measurements},{"experiment-caution",copy.Caution},{"result-detail",copy.NextTry},{"result-observation",copy.Observation},{"result-points",copy.Points},{"reward-detail",copy.RewardDetails},{"plot-caption",copy.PlotCaption}};
            if(copy.ShowGrowth)expected.Add("result-growth",copy.Growth);if(copy.ShowMoments&&!string.IsNullOrEmpty(copy.Moments))expected.Add("experiment-moments",copy.Moments);
            check(expected.All(p=>labels.TryGetValue(p.Key,out var label)&&label.text==ClubLocale.Translate(p.Key=="result-design"?ClubLocale.Raw(p.Value):p.Value)),"MR directly renders every shared mobile settlement section, including goals, experiment comparison, evidence and the full reward explanation");
            check(scroll&&scroll.verticalNormalizedPosition>.99f&&scroll.content.rect.height>scroll.viewport.rect.height*3&&!canvas.GetComponentsInChildren<Button>(true).Any(b=>b.name=="result-details"||b.name=="reward-details"),"All flight details start expanded inside a scrollable reading area without extra Details or Reward buttons");
            check(scroll.content.GetComponentsInChildren<TMP_Text>().All(t=>t.rectTransform.rect.height+.5f>=t.GetPreferredValues(t.text,t.rectTransform.rect.width-16,float.PositiveInfinity).y),"Dynamic settlement paragraphs have enough height for their full wrapped text");
            var plot=scroll.content.GetComponentInChildren<XRFlightPlotGraphic>();var mobile=new FlightComparisonPlot{ShowMoments=true};mobile.Set(s.PreviousReport,s.LastReport);
            check(Mathf.Approximately(plot.HeightLimit,mobile.HeightLimit)&&Mathf.Approximately(plot.TimeLimit,mobile.TimeLimit)&&labels.ContainsKey("plot-height-limit")&&labels.ContainsKey("plot-time-limit")&&s.LastReport.ExperimentMoments().All(m=>labels.ContainsKey("plot-moment-"+m.number)),"MR and mobile share identical chart ranges, axis units and numbered flight moments");
            int coins=s.progress.data.coins;var report=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(s.LastReport));
            report.wasRecord=true;report.previousBestHeight=10;report.peak=15;
            check(HeightSettlementContent.Build(s.heightWorkshop,report,null).Record=="新纪录 +5.0 m"&&HeightSettlementContent.Build(s.heightWorkshop,report,null).Changes.Contains("第一份基准"),"First-flight and new-record settlements retain the mobile wording and correct delta");
            report.wasRecord=false;report.failure="BOTTLE BURST";check(HeightSettlementContent.Build(s.heightWorkshop,report,null).Status=="瓶体爆裂","Failure settlements retain the mobile bottle-burst status");report.failure=null;
            var before=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(report));before.physicsVersion=report.physicsVersion-1;var legacy=HeightSettlementContent.Build(s.heightWorkshop,report,before);
            check(legacy.Caution.Contains("模型已更新")&&!legacy.Measurements.Contains("较上次"),"Different-physics reports retain the mobile warning instead of claiming a controlled comparison");
            var research=HeightCareerRules.Active.research.First();var part=s.shop.catalog.First();report.researchCompleted=new List<string>{research.id};report.designRewards=new List<string>{part.id};var earned=HeightSettlementContent.Build(s.heightWorkshop,report,null);
            check(earned.ShowGrowth&&earned.Growth.Contains(part.title)&&earned.RewardDetails.Contains(HeightExperimentGoals.Research(research).title)&&earned.RewardDetails.Contains("不重复")&&s.progress.data.coins==coins,"Research/design-right rewards are fully explained and formatting never grants coins again");
            var editPose=new Pose(ui.Buttons["result-edit"].transform.position,ui.Buttons["result-edit"].transform.rotation);var savePose=new Pose(ui.Buttons["result-save"].transform.position,ui.Buttons["result-save"].transform.rotation);var titlePose=labels["result-height"].transform.position;
            CaptureUsabilityDetail(s,"01-expanded-top",canvas.transform.position,-canvas.transform.forward*.35f,SettlementOutput,60);
            var poke=s.rig.NativeLeftHand.GetComponentsInChildren<XRPokeInteractor>(true).First();
            void Finger(Vector3 p){s.rig.NativeLeftHand.position+=p-poke.GetAttachTransform(null).position;Physics.SyncTransforms();}
            var normal=-canvas.transform.forward;var start=scroll.viewport.TransformPoint(new Vector3(0,-70,0));
            Finger(start+normal*.06f);await Frames(24);
            for(int i=0;i<=15;i++){Finger(start+normal*Mathf.Lerp(.04f,-.004f,i/15f));await Frames(2);}
            for(int i=0;i<=30;i++){Finger(scroll.viewport.TransformPoint(new Vector3(0,Mathf.Lerp(-70,92,i/30f),0))-normal*.004f);await Frames(2);}
            Finger(scroll.viewport.TransformPoint(new Vector3(0,92,0))+normal*.06f);await Frames(8);Finger(Vector3.down*3);await Frames(6);
            check(scroll.verticalNormalizedPosition<.97f&&scroll.content.anchoredPosition.y>20,"A real native fingertip drag scrolls the world-anchored flight report");
            scroll.verticalNormalizedPosition=.5f;await Frames(4);CaptureUsabilityDetail(s,"02-expanded-experiment",canvas.transform.position,-canvas.transform.forward*.35f,SettlementOutput,60);
            scroll.verticalNormalizedPosition=0;await Frames(4);Canvas.ForceUpdateCanvases();
            var reward=labels["reward-detail"];bool rewardVisible=!reward.canvasRenderer.cull;
            check(rewardVisible&&Vector3.Distance(editPose.position,ui.Buttons["result-edit"].transform.position)<.0001f&&Vector3.Distance(savePose.position,ui.Buttons["result-save"].transform.position)<.0001f&&labels["result-height"].transform.position==titlePose,"Scrolling reaches reward details while the headline and both actions stay fixed");
            CaptureUsabilityDetail(s,"03-expanded-rewards",canvas.transform.position,-canvas.transform.forward*.35f,SettlementOutput,60);
            scroll.verticalNormalizedPosition=1;await Frames(4);
            File.WriteAllText(Path.Combine(SettlementOutput,"content.json"),JsonUtility.ToJson(copy,true));
        }
    }
}
#endif
