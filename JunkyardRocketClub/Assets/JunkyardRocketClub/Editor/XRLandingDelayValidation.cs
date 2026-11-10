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
        [Serializable] sealed class LandingDelayCase
        {
            public string name,bottle,surface,failure,pendingAfterSupport;
            public float pressure,peak,duration,firstSupport=-1,settlementDelay=-1,groundEvent=-1,waterEvent=-1;
            public bool landed,settled,inventoryCharged,padConsumed;
            public ClubMaterialFlight materials;public List<FlightEvent> events;
        }
        [Serializable] sealed class LandingDelayMetrics{public bool baseline;public List<LandingDelayCase> cases=new();}
        static async Task VerifyLandingDelay(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            bool baseline=SessionState.GetBool("JRC.XR.LandingDelayBaseline",false);
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLandingDelay"));Directory.CreateDirectory(folder);
            var metrics=new LandingDelayMetrics{baseline=baseline};var club=s.heightWorkshop;var table=s.Tabletop;
            float oldTime=Time.timeScale;bool weatherEnabled=table.Weather.enabled;var weather=s.ActiveWeather;
            var progress=s.progress;s.progress.data.coins=5000;s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();
            void Save()=>File.WriteAllText(Path.Combine(folder,baseline?"baseline-flights.json":"fixed-flights.json"),JsonUtility.ToJson(metrics,true));
            async Task Click(string id)
            {await Until(()=>ui.Buttons.TryGetValue(id,out var button)&&ui.IsReady(button),"Landing button unavailable: "+id,8);typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui.Buttons[id].clickable,new object[]{null});await Frames(3);}
            try
            {
                table.Weather.enabled=false;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,null);Time.timeScale=3;
                if(SessionState.GetBool("JRC.XR.LandingEdgeOnly",false))
                {
                    s.ClearAssembly();club.Back();foreach(var entry in new[]{("B02",1),("U01",1),("U03",1),("F01",3),("U07",1),("W01",1),("P01",1),("U08",1)})check(club.Install(s.shop.catalog.First(p=>p.id==entry.Item1),entry.Item2),"Edge-case reproduction installs "+entry.Item1);
                    await VerifyLandingContactEdges(s,s.CaptureDesign(),baseline,check);return;
                }
                var cases=baseline?new[]{("B02",80f,true),("B01",75f,true),("B03",105f,true)}:new[]{("B02",48f,true),("B01",75f,true),("B02",80f,true),("B03",105f,true),("B02",80f,false)};
                foreach(var entry in cases)
                {
                    if(s.phase==SessionPhase.Result){s.Retry();await Frames(6);}ui.ClosePopover();s.ClearAssembly();s.phase=SessionPhase.Build;club.Back();s.fill=s.pressure=0;
                    var row=new LandingDelayCase{name=entry.Item1+"-"+entry.Item2+"-pad-"+entry.Item3,bottle=entry.Item1,pressure=entry.Item2};metrics.cases.Add(row);Save();
                    bool Add(string id,int count=1)=>club.Install(s.shop.catalog.First(p=>p.id==id),count);
                    check(Add(entry.Item1)&&Add("P01")&&Add("F01",3)&&Add("W01")&&Add("U01")&&Add("U03")&&Add("U07")&&(!entry.Item3||Add("U08")),row.name+": the reported spring, extended three-fin, parachute, weight, small-nozzle and honeycomb design assembles");
                    await Frames(8);var launched=s.bottle;check(launched!=null,row.name+": assembled root exists before preparation");
                    var probe=launched.gameObject.AddComponent<XRLandingDelayProbe>();probe.session=s;
                    File.WriteAllText(Path.Combine(folder,"prepared-design.json"),JsonUtility.ToJson(s.CaptureDesign(),true));
                    club.Advance();club.SetFill(.35f);club.SetPressure(entry.Item2);ui.Refresh();await Frames(8);club.Advance();await Frames(3);
                    if(ui.PopoverOpen&&ui.Buttons.ContainsKey("confirm"))await Click("confirm");
                    await Until(()=>s.phase==SessionPhase.Flying,"Reported design did not launch",14);
                    File.WriteAllText(Path.Combine(folder,"liftoff-state.txt"),"phase="+s.phase+" bottle="+(s.bottle?s.bottle.name:"null")+" launched="+(launched?launched.name:"null")+" report="+(s.CurrentReport!=null)+" parts="+s.parts.Count);
                    check(s.bottle==launched&&launched,row.name+": prepared root persists into real flight");
                    float deadline=Time.realtimeSinceStartup+50;bool pendingCaptured=false;
                    while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<deadline)
                    {
                        if(probe.firstSupport>=0&&!pendingCaptured&&s.CurrentReport.duration-probe.firstSupport>2.2f)
                        {row.pendingAfterSupport=string.Join(";",s.CurrentReport.materials.items.Where(i=>i.state==MaterialReturn.InFlight).Select(i=>i.id+":"+i.definitionId));pendingCaptured=true;Save();}
                        await Frames(1);
                    }
                    row.settled=s.phase==SessionPhase.Result;var report=s.LastReport??s.CurrentReport;row.duration=report.duration;row.peak=report.peak;row.failure=report.failure;row.landed=report.landed;row.inventoryCharged=report.inventoryCharged;
                    row.firstSupport=probe.firstSupport;row.surface=probe.surface;row.groundEvent=report.events.Where(e=>e.kind=="GROUND_CONTACT").Select(e=>e.time).DefaultIfEmpty(-1).First();row.waterEvent=report.events.Where(e=>e.kind=="WATER_CONTACT").Select(e=>e.time).DefaultIfEmpty(-1).First();
                    float contact=new[]{row.firstSupport,row.groundEvent,row.waterEvent}.Where(t=>t>=0).DefaultIfEmpty(-1).Min();row.settlementDelay=contact<0?-1:row.duration-contact;row.materials=report.materials?.Copy();row.events=report.events.ToList();row.padConsumed=report.materials?.items.Any(i=>i.definitionId=="U08"&&i.state==MaterialReturn.Consumed)==true;Save();
                    check(row.settled,row.name+": the real XR launch eventually produces a completed report");
                    if(!baseline)
                    {
                        check(row.landed&&row.settlementDelay>=0&&row.settlementDelay<2.25f,row.name+": support contact reaches settlement within the existing landing grace period");
                        check(row.inventoryCharged&&row.materials!=null&&!row.materials.items.Any(i=>i.state==MaterialReturn.InFlight),row.name+": material accounting completes with no perpetually airborne items");
                        check(row.materials.items.Single(i=>i.definitionId=="U01").state==MaterialReturn.Recovered,row.name+": the stationary spring is recovered without delaying landing");
                    }
                    UnityEngine.Object.Destroy(probe);await Frames(5);
                }
                if(baseline)check(metrics.cases.Count>0,"Baseline contact, duration, pending materials and settlement diagnostics were recorded before changing physics");
                await ProbeLandingMatrix(s,s.LastReport.design,baseline,check);
                await VerifyLandingContactEdges(s,s.LastReport.design,baseline,check);
            }
            finally
            {
                Time.timeScale=oldTime;table.Weather.enabled=weatherEnabled;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,weather);
                if(s.phase==SessionPhase.Result)s.Retry();else if(s.phase!=SessionPhase.Build){s.ClearAssembly();s.phase=SessionPhase.Build;}
                club.Back();ui.ClosePopover();await Frames(5);
            }
        }
    }
}
#endif
