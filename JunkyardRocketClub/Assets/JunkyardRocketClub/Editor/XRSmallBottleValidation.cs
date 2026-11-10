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
        [Serializable]sealed class SmallBottleTrial
        {
            public FlightReport report;public SavedDesign afterRetry;public string[] looseParts;public bool bottleReturned;
        }
        [Serializable]sealed class SmallBottleMetrics {public List<SmallBottleTrial> trials=new();}
        static async Task ProbeSmallBottle(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSmallBottle"));Directory.CreateDirectory(folder);
            bool verify=SessionState.GetBool("JRC.XR.SmallBottleVerify",false);
            var metrics=new SmallBottleMetrics();void Save()=>File.WriteAllText(Path.Combine(folder,verify?"verification.json":"baseline.json"),JsonUtility.ToJson(metrics,true));
            var club=s.heightWorkshop;var weather=s.ActiveWeather;bool weatherEnabled=s.Tabletop.Weather.enabled;float speed=Time.timeScale;
            try
            {
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"small-bottle-"+Guid.NewGuid().ToString("N"),"height-save.json"),true);
                s.progress.data.coins=5000;s.progress.data.tutorialSkipped=true;s.progress.data.heightFocusGoal="water-control";s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.ReloadFlightReports();
                s.Tabletop.Weather.enabled=false;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,null);Time.timeScale=3;
                foreach(float fill in new[]{.24f,.34f})
                {
                    s.ClearAssembly();s.phase=SessionPhase.Build;club.Back();ui.ClosePopover();
                    check(club.Install(s.shop.catalog.First(p=>p.id=="B01"),1)&&club.Install(s.shop.catalog.First(p=>p.id=="P01"),1),"Assemble the reported small bottle and narrow nozzle without added accessories");await Frames(10);
                    club.Advance();check(club.SetFill(fill)&&club.SetPressure(45),"Prepare the reported liquid fraction at pressure 45");await Frames(8);club.Advance();await Frames(3);
                    if(ui.PopoverOpen&&ui.Buttons.TryGetValue("confirm",out var button)){typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});await Frames(3);}
                    await Until(()=>s.phase==SessionPhase.Flying,"Small bottle did not launch",15);
                    await Until(()=>s.phase==SessionPhase.Result,"Small bottle did not settle",55);await Frames(8);
                    var row=new SmallBottleTrial{report=s.LastReport};metrics.trials.Add(row);Save();
                    if(verify)
                    {
                        var report=row.report;var root=report.materials.items.Single(i=>i.id=="root");
                        check(report.landed&&string.IsNullOrEmpty(report.failure)&&!report.events.Any(e=>e.kind=="BOTTLE_BURST"),"The reported flight lands without an in-air bottle burst");
                        check(root.state==MaterialReturn.Damaged&&root.reason=="接地冲击","The small bottle's recorded loss is an actual landing impact");
                        var copy=HeightSettlementContent.Build(club,report,s.PreviousReport);
                        check(copy.Status=="瓶体落地损坏"&&copy.Summary.Contains("补充瓶体"),"Existing result status and advice explain the bottle's landing damage");
                        if(metrics.trials.Count==1)check(copy.Goal.Contains("已记录基准"),"The existing goal line explains that the first flight established a baseline");
                        else check(report.researchCompleted.Contains("water-control")&&copy.Goal.StartsWith("✓"),"24 to 34 percent at pressure 45 completes liquid research even when landing damages materials");
                    }

                    s.Retry();await Frames(16);row.bottleReturned=s.bottle;row.afterRetry=s.CaptureDesign();row.looseParts=s.Tabletop.Spatial.Materials.Tokens.Select(t=>t.Definition.id).ToArray();Save();
                    check(row.report.completed,"The reported configuration produces a completed settlement");
                    if(verify)check(!row.bottleReturned,"A bottle confirmed damaged by impact is removed when returning to assembly");
                    if(verify)check(s.Notice=="瓶体落地损坏 · 请补充瓶体","Returning to assembly uses the existing notice to identify the damaged bottle");

                }
                if(verify)
                {
                    s.ClearAssembly();club.Back();s.Tabletop.Spatial.Materials.Clear();await Frames(4);
                    check(club.Install(s.shop.catalog.First(p=>p.id=="B01"),1)&&club.Install(s.shop.catalog.First(p=>p.id=="P01"),1),"Prepare an individually recovered-nozzle reconciliation fixture");await Frames(4);
                    var partial=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(s.LastReport));partial.design=s.CaptureDesign();partial.materials=s.CaptureMaterialManifest();
                    foreach(var item in partial.materials.items){item.state=item.id=="root"?MaterialReturn.Damaged:MaterialReturn.Recovered;item.reason="接地冲击";}
                    typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.LastReport)).SetValue(s,partial);s.phase=SessionPhase.Result;s.Retry();await Frames(12);
                    check(!s.bottle&&!s.parts.Any(p=>p&&p.attached),"A damaged bottle cannot leave a nozzle falsely attached to an absent root");
                    check(s.Tabletop.Spatial.Materials.Tokens.Count(t=>t&&t.Definition.id=="P01")==1,"An intact nozzle is returned exactly once as a loose floating material");
                    check(s.Notice=="瓶体落地损坏 · 请补充瓶体","Recovering an intact nozzle does not hide the damaged-bottle notice");
                    s.Tabletop.Spatial.Materials.Clear();check(club.Install(s.shop.catalog.First(p=>p.id=="B01"),1)&&club.Install(s.shop.catalog.First(p=>p.id=="P01"),1),"Prepare an intact-material reconciliation fixture");await Frames(4);
                    partial.design=s.CaptureDesign();partial.materials=s.CaptureMaterialManifest();foreach(var item in partial.materials.items){item.state=MaterialReturn.Recovered;item.reason="陆地回收";}
                    typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.LastReport)).SetValue(s,partial);s.phase=SessionPhase.Result;s.Retry();await Frames(12);
                    check(s.bottle&&s.parts.Any(p=>p&&p.attached&&p.definition.id=="P01"),"A recovered bottle and nozzle remain assembled on return");
                    check(s.Notice=="已返回组装","An intact return does not display a stale damage warning");
                    var finDamage=new FlightReport{materials=new ClubMaterialFlight{items=new List<ClubMaterialItem>{new ClubMaterialItem{definitionId="F01",state=MaterialReturn.Damaged}}}};
                    check(finDamage.MaterialDamageNotice.Contains("损坏")&&finDamage.MaterialDamageNotice.Contains(ClubMaterialCatalog.Get("F01").title),"Accessory damage notices identify the affected existing material");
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
