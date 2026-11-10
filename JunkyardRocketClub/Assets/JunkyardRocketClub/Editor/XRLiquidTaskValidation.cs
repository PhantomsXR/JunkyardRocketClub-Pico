#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class LiquidTaskFlight
        {
            public FlightReport report;
            public List<string> changes;
            public SavedDesign returnedDesign;
            public bool researchComplete;
        }
        [Serializable]sealed class LiquidTaskMetrics {public bool baseline;public List<LiquidTaskFlight> flights=new();}
        static async Task VerifyLiquidTask(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            if(SessionState.GetBool("JRC.XR.SmallBottleOnly",false)){SessionState.SetBool("JRC.XR.SmallBottleOnly",false);await ProbeSmallBottle(s,ui,check);return;}
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLiquidTask"));Directory.CreateDirectory(folder);
            var metrics=new LiquidTaskMetrics{baseline=SessionState.GetBool("JRC.XR.LiquidTaskBaseline",false)};
            string file=Path.Combine(folder,metrics.baseline?"baseline.json":"verification.json");
            void Save()=>File.WriteAllText(file,JsonUtility.ToJson(metrics,true));
            var club=s.heightWorkshop;var weather=s.ActiveWeather;bool weatherEnabled=s.Tabletop.Weather.enabled;float speed=Time.timeScale;
            async Task Confirm()
            {
                await Frames(3);
                if(ui.PopoverOpen&&ui.Buttons.TryGetValue("confirm",out var button))
                {typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});await Frames(3);}
            }
            try
            {
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"liquid-task-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);
                s.progress.data.coins=5000;s.progress.data.tutorialSkipped=true;s.progress.data.heightFocusGoal="water-control";s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();
                s.ReloadFlightReports();s.Tabletop.Weather.enabled=false;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,null);Time.timeScale=3;
                s.ClearAssembly();s.phase=SessionPhase.Build;club.Back();ui.ClosePopover();
                foreach(var part in new[]{("B02",1),("P01",1),("F01",3),("U03",1),("U07",1)})check(club.Install(s.shop.catalog.First(p=>p.id==part.Item1),part.Item2),"Controlled liquid experiment installs "+part.Item1);
                await Frames(10);
                foreach(float fill in new[]{.30f,.40f,.50f})
                {
                    if(s.phase==SessionPhase.Result){s.Retry();await Frames(15);}
                    club.Advance();check(club.CanAddPower,"Liquid comparison enters preparation");
                    float pressure=metrics.flights.Count==1?49:48;
                    check(club.SetFill(fill)&&club.SetPressure(pressure),"Prepare a real liquid trial at pressure "+pressure);
                    ui.Refresh();await Frames(8);club.Advance();await Confirm();
                    await Until(()=>s.phase==SessionPhase.Flying,"Controlled liquid experiment did not launch",15);
                    await Until(()=>s.phase==SessionPhase.Result,"Controlled liquid experiment did not settle",55);
                    var row=new LiquidTaskFlight{report=s.LastReport,changes=s.LastReport.ChangesFrom(s.PreviousReport,s.shop.catalog),researchComplete=s.progress.data.heightResearch.Contains("water-control")};metrics.flights.Add(row);Save();
                    check(row.report.completed&&row.report.landed&&row.report.peak>=.5f&&string.IsNullOrEmpty(row.report.failure)&&row.report.DetachedCount==0,"Actual liquid-comparison flight completes intact: "+fill);
                    if(!metrics.baseline&&metrics.flights.Count==2)check(!row.researchComplete,"A simultaneous pressure and fill change does not falsely complete the experiment");
                    if(!metrics.baseline&&metrics.flights.Count==2)check(row.report.liquidComparisonReason=="气压不同：48 → 49"&&HeightExperimentGoals.ForReport(row.report).Result(row.report).Contains("气压不同"),"The existing goal text states the measured pressure mismatch instead of a generic retry instruction");
                    if(!metrics.baseline&&metrics.flights.Count==3)check(row.researchComplete&&row.report.researchCompleted.Contains("water-control"),"Two valid liquid-only trials complete the research despite an intervening pressure trial");
                    await Frames(8);
                }
                if(metrics.baseline)check(metrics.flights.Count==3,"Three actual launches and all snapshot differences captured before changing task logic");
                else
                {
                    var first=metrics.flights[0].report;var last=metrics.flights[2].report;
                    var research=HeightCareerRules.Active.research.First(r=>r.id=="water-control");
                    check(last.liquidComparisonBaselineId==first.flightId,"The award records the actual compatible earlier flight as its evidence");
                    check(last.comparisonType!="液量"&&last.ChangesFrom(metrics.flights[1].report,s.shop.catalog).Count==2,"The ordinary result comparison still accurately describes changes from the adjacent flight");
                    check(HeightExperimentGoals.ForReport(last).Meets(last)&&HeightExperimentGoals.ForReport(last).Result(last).StartsWith("✓"),"Goal success, completion text and the settlement receipt agree");
                    check(HeightExperimentGoals.Current(s.progress).id!="water-control","The current goal advances after liquid research is awarded");
                    FlightReport Clone(FlightReport report)=>JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(report));
                    var current=Clone(last);
                    void Reject(string label,Action<FlightReport> alter)
                    {
                        var candidate=Clone(first);alter(candidate);current.CaptureClubComparison(candidate,s.shop.catalog);current.CaptureLiquidComparison(new[]{candidate},s.shop.catalog);
                        check(!research.Meets(current),label);
                    }
                    Reject("Interrupted flights cannot serve as a liquid research baseline",r=>r.landed=false);
                    Reject("Incomplete flights cannot serve as a liquid research baseline",r=>r.completed=false);
                    Reject("A sub-0.5m trial cannot serve as a liquid research baseline",r=>r.peak=.49f);
                    Reject("A failed trial cannot serve as a liquid research baseline",r=>r.failure="FLIGHT INTERRUPTED");
                    Reject("A detached part invalidates the baseline",r=>r.events.Add(new FlightEvent{kind="PART_DETACHED"}));
                    Reject("Different physics versions cannot be paired",r=>r.physicsVersion--);
                    Reject("Changing pressure still cannot claim a liquid-only experiment",r=>r.launchSpec.pressure=49);
                    Reject("Changing the gas still cannot claim a liquid-only experiment",r=>{r.launchSpec.gasId="helium";r.design.gasId="helium";});
                    Reject("Changing liquid type still cannot claim a liquid-only experiment",r=>{r.liquidId="cola";r.design.liquid="cola";});
                    Reject("Changing a nozzle still cannot claim a liquid-only experiment",r=>r.design.pieces.First(p=>s.shop.catalog.First(d=>d.id==p.id).kind==PartKind.Nozzle).id="P02");
                    Reject("Changing a graph accessory still cannot claim a liquid-only experiment",r=>r.design.nodes.RemoveAt(0));
                    Reject("Identical liquid fractions cannot count as a liquid comparison",r=>{r.launchSpec.fill=last.launchSpec.fill;r.design.fill=last.design.fill;});
                    Reject("A report cannot count as its own baseline",r=>r.flightId=last.flightId);
                    current=Clone(last);current.CaptureClubComparison(first,s.shop.catalog);current.CaptureLiquidComparison(new[]{first},s.shop.catalog);
                    check(research.Meets(current)&&current.comparisonType=="液量","Consecutive valid liquid trials retain their existing success behavior");
                    var interrupted=Clone(metrics.flights[1].report);interrupted.landed=false;interrupted.failure="FLIGHT INTERRUPTED";
                    current.CaptureClubComparison(interrupted,s.shop.catalog);current.CaptureLiquidComparison(new[]{first,interrupted},s.shop.catalog);
                    check(research.Meets(current)&&current.liquidComparisonBaselineId==first.flightId,"An intervening failed trial does not erase a valid earlier baseline");
                    var shifted=Clone(first);shifted.design.pieces.First(p=>p.freePose).position+=Vector3.up*.01f;
                    current.CaptureClubComparison(shifted,s.shop.catalog);current.CaptureLiquidComparison(new[]{shifted},s.shop.catalog);check(!research.Meets(current),"A real 1cm mounting change is still distinguished from a liquid-only trial");
                    int coins=s.progress.data.coins;check(s.progress.SettleEconomy(last,s.shop.catalog)==0&&s.progress.data.coins==coins,"The research receipt cannot be claimed a second time");
                    s.progress.Save();var reloaded=new ClubProgress(s.progress.SavePath,true);
                    check(reloaded.data.heightResearch.Contains("water-control"),"Liquid research completion persists after save/reload");
                    var archived=FlightReportArchive.Read(s.progress.SavePath).flights.Last();check(archived.liquidComparisonBaselineId==first.flightId&&research.Meets(archived),"The archived result retains both the research evidence and completion");
                }
            }
            finally
            {
                Save();Time.timeScale=speed;s.Tabletop.Weather.enabled=weatherEnabled;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,weather);
                if(s.phase==SessionPhase.Result)s.Retry();else if(s.phase!=SessionPhase.Build){s.ClearAssembly();s.phase=SessionPhase.Build;}
                club.Back();ui.ClosePopover();await Frames(4);
            }
        }
    }
}
#endif
