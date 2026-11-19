#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine.UIElements;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable] sealed class LaunchSaveProbe
        {
            public bool freshPending,afterSavePending,reloadedPending,serializedPending;
            public bool freshBaseline,afterSaveBaseline,reloadedBaseline;
            public bool restoredPending,launchBlocked;public string rejection;
        }
        static void ProbeRokidLaunchSave(Job job)
        {
            var path=Path.Combine(Application.temporaryCachePath,"rokid-launch-probe-"+Guid.NewGuid().ToString("N"),"save.json");
            var w=new ClubProgress(path,true);var p=new LaunchSaveProbe{freshPending=w.data.pendingMaterials!=null,freshBaseline=w.SelectedContract?.baseline!=null};
            w.Save();p.afterSavePending=w.data.pendingMaterials!=null;p.afterSaveBaseline=w.SelectedContract?.baseline!=null;
            var deserialized=JsonUtility.FromJson<ClubSave>(JsonUtility.ToJson(w.data));p.serializedPending=deserialized.pendingMaterials!=null;
            var reloaded=new ClubProgress(path,true);p.reloadedPending=reloaded.data.pendingMaterials!=null;p.reloadedBaseline=reloaded.SelectedContract?.baseline!=null;
            w.data=deserialized;p.restoredPending=w.data.pendingMaterials!=null;
            var flight=new FlightReport{flightId=Guid.NewGuid().ToString("N"),materials=new ClubMaterialFlight{gasId="air",fill=.76f,pressure=30,items=new List<ClubMaterialItem>{new ClubMaterialItem{id="root",definitionId="B02"},new ClubMaterialItem{id="nozzle",definitionId="P02",parentId="root"}}}};
            p.launchBlocked=!w.BeginMaterialFlight(flight,out p.rejection);
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRokidLaunch"));Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"save-probe.json"),JsonUtility.ToJson(p,true));Write(job,true,JsonUtility.ToJson(p));
        }
        static async Task VerifyRokidLaunchAndScale(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRokidLaunch"));Directory.CreateDirectory(folder);
            var table=s.Tabletop;var club=s.heightWorkshop;float speed=Time.timeScale;bool weatherEnabled=table.Weather.enabled;
            var weather=s.ActiveWeather;var priorScale=XRDisplayPolicy.RokidOverride;
            var reports=new List<FlightReport>();
            void InvokeConfirm(){if(ui.PopoverOpen&&ui.Buttons.TryGetValue("confirm",out var button))typeof(Clickable).GetMethod("Invoke",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(button.clickable,new object[]{null});}
            try
            {
                ui.ClosePopover();await Frames(30);XRDisplayPolicy.RokidOverride=false;ui.Refresh();await Frames(12);
                var ring=ui.Surfaces.Single(p=>p.Root.name=="rotation-ring");var tile=ui.Surfaces.Single(p=>p.Root.name=="dock-menu-plane");
                var anchor=table.Layout.assemblyAnchor;var anchorPose=new Pose(anchor.position,anchor.rotation);
                float baseAssembly=table.Assembly.Scale,baseRing=ring.Transform.lossyScale.x;
                var baseTileOffset=tile.Transform.position-anchor.position;var ringSize=ring.Size;float launch=table.Layout.FlightModelScale,flightDistance=table.Layout.FlightDistanceScale;
                var goal=ui.AssemblyGoalTip;var baseGoal=goal.Transform.position-ring.Transform.position;float goalScale=goal.Transform.lossyScale.x;
                CaptureUsabilityDetail(s,"01-original-workspace",anchor.position+Vector3.up*.08f,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.34f,-.53f),folder,68);
                ui.OpenUtility("goal-open");await Frames(15);var originalWindow=ui.Popup.Transform.lossyScale.x;var originalSize=ui.Popup.Size;
                ui.ClosePopover();await Until(()=>!ui.WindowFocused,"Original goal window did not close",5);await Task.Delay(1100);baseTileOffset=tile.Transform.position-anchor.position;
                XRDisplayPolicy.RokidOverride=true;ui.Refresh();await Frames(15);await Task.Delay(1100);
                check(Mathf.Abs(table.Assembly.Scale/baseAssembly-.7f)<.0001f,"Rokid assembly models have exactly 70 percent of the original fixed display scale");
                check(Mathf.Abs(ring.Transform.lossyScale.x/baseRing-.7f)<.0001f&&ring.Size==ringSize,"Assembly ring shrinks by 30 percent without changing its internal layout");
                var delta=tile.Transform.position-anchor.position;delta.y=baseTileOffset.y=0;
                check(Vector3.Distance(delta,baseTileOffset*.7f)<.0002f,"Existing desk buttons retain their relative layout at 70 percent radius");
                check(Mathf.Abs(goal.Transform.lossyScale.x/goalScale-.7f)<.0001f&&Vector3.Distance(goal.Transform.position-ring.Transform.position,baseGoal*.7f)<.0003f,"Goal tooltip shrinks and stays aligned with the scaled assembly workspace");
                check(Vector3.Distance(anchor.position,anchorPose.position)<.0001f&&Quaternion.Angle(anchor.rotation,anchorPose.rotation)<.01f,"Shrinking the workspace does not relocate its assembly anchor");
                check(table.Layout.FlightModelScale==launch&&table.Layout.FlightDistanceScale==flightDistance,"Launch-pad model scale and flight distance mapping remain unchanged");
                CaptureUsabilityDetail(s,"02-rokid-70-percent-workspace",anchor.position+Vector3.up*.08f,table.Layout.playSpaceAnchor.rotation*new Vector3(0,.34f,-.53f),folder,68);
                await tap("dock-menu");check(ui.MenuExpanded,"Native fingertip opens the menu at the smaller Rokid scale");await tap("dock-menu");check(!ui.MenuExpanded,"Original menu close interaction remains functional");
                ui.OpenUtility("goal-open");await Frames(15);await Task.Delay(700);
                check(Mathf.Abs(ui.Popup.Transform.lossyScale.x/originalWindow-.7f)<.001f&&ui.Popup.Size==originalSize,"Existing window content keeps its layout while the world-space window shrinks by 30 percent");
                ui.ClosePopover();await Until(()=>!ui.WindowFocused,"Scaled goal window did not close",5);

                var wallet=new ClubProgress(Path.Combine(Application.temporaryCachePath,"rokid-launch-regression-"+Guid.NewGuid().ToString("N"),"save.json"),true);
                wallet.data.coins=5000;wallet.data.tutorialSkipped=true;wallet.data.xrTutorialCompleted=true;wallet.data.waterRocketHelpIntroduced=true;wallet.data.owned=s.shop.catalog.Select(p=>p.id).ToList();
                var guard=new ClubProgress(Path.Combine(Application.temporaryCachePath,"rokid-snapshot-boundaries-"+Guid.NewGuid().ToString("N"),"save.json"),true);
                guard.data.contracts.First(c=>c.kind=="budget").progress=1;guard.RestoreSnapshot(JsonUtility.ToJson(guard.data));
                check(guard.data.contracts.First(c=>c.kind=="budget").progress==1,"Jobs that do not use a design baseline retain their legitimate progress after a JSON restore");
                guard.data.pendingMaterials=new ClubMaterialFlight{operating=1};guard.RestoreSnapshot(JsonUtility.ToJson(guard.data));int guardedCoins=guard.data.coins;
                check(guard.data.pendingMaterials!=null&&!guard.BeginMaterialFlight(new FlightReport{flightId="invalid-pending-boundary"},out _)&&guard.data.coins==guardedCoins,"An incomplete record with real costs is not forgiven or silently discarded as an empty JSON placeholder");
                s.progress=wallet;s.ReloadFlightReports();s.ClearAssembly();club.Back();table.Spatial.Materials.Clear();
                check(wallet.SelectContract(wallet.data.contracts.First(c=>c.kind=="repeat").id),"Select the production original-design repeat commission");
                var design=HeightWorkshop.RecoveryStarterDesign(s.shop.catalog);
                check(s.RestoreDesign(design),"Assemble a repeatable flight with the existing recovery component");await Frames(8);
                var restore=s.CaptureXRTutorialReturn();int coins=wallet.data.coins;
                s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"rokid-disposable-practice-"+Guid.NewGuid().ToString("N"),"save.json"),true);s.progress.IsolateEconomy();
                restore();await Frames(10);
                check(s.progress==wallet&&wallet.data.pendingMaterials==null&&wallet.SelectedContract.baseline==null,"Real tutorial return preserves semantic null material transactions and commission baselines");
                check(wallet.data.coins==coins&&wallet.SelectedContract.progress==0,"Tutorial return preserves money and unstarted repeat progress");
                table.Weather.enabled=false;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,null);Time.timeScale=3;
                for(int trial=0;trial<2;trial++)
                {
                    if(trial>0)
                    {
                        s.Retry();await Frames(10);s.ClearAssembly();club.Back();table.Spatial.Materials.Clear();
                        wallet=new ClubProgress(wallet.SavePath,true);s.progress=wallet;s.ReloadFlightReports();
                        check(wallet.SelectedContract.progress==1&&wallet.SelectedContract.baseline?.saved==true&&wallet.data.pendingMaterials==null,"Cold-loading between flights retains the actual baseline and clears only an empty pending record");
                        check(s.RestoreDesign(design),"Restore the same design for the second physical flight");await Frames(8);
                    }
                    ui.ClosePopover();club.Advance();check(club.SetFill(.3f)&&club.SetPressure(48),"Prepare identical water and pressure values for repeat flight "+(trial+1));
                    int before=wallet.data.coins;club.Advance();await Frames(4);InvokeConfirm();
                    await Until(()=>s.phase==SessionPhase.Flying||!string.IsNullOrEmpty(s.LastLaunchBlockReason),"Repeat flight never started",18);
                    check(s.phase==SessionPhase.Flying&&string.IsNullOrEmpty(s.LastLaunchBlockReason),"Countdown proceeds to actual physical flight after tutorial return, trial "+(trial+1));
                    check(!ui.WindowFocused&&s.CurrentReport.inventoryCharged&&wallet.data.pendingMaterials?.flightId==s.CurrentReport.flightId,"Liftoff charges once and does not open the coins/store window");
                    if(trial==0)
                    {
                        var clone=new ClubProgress(Path.Combine(Application.temporaryCachePath,"rokid-real-pending-"+Guid.NewGuid().ToString("N"),"save.json"),true);clone.RestoreSnapshot(JsonUtility.ToJson(wallet.data));int preserved=clone.data.coins;
                        check(clone.data.pendingMaterials?.flightId==s.CurrentReport.flightId&&!clone.BeginMaterialFlight(new FlightReport{flightId="duplicate"},out _)&&clone.data.coins==preserved,"Normalization preserves a real in-flight transaction and continues to reject a second launch without spending money");
                    }
                    check(wallet.data.coins<before,"Operating/material costs retain the existing charge rules");
                    await Until(()=>s.phase==SessionPhase.Result,"Repeat flight did not land and settle",60);await Frames(8);
                    var report=s.LastReport;reports.Add(report);File.WriteAllText(Path.Combine(folder,"repeat-flights.json"),JsonUtility.ToJson(new RokidRepeatFlights{flights=reports},true));
                    check(report.completed&&report.landed&&report.peak>=5&&string.IsNullOrEmpty(report.failure)&&report.DetachedCount==0,"Repeat trial meets the real complete-flight commission conditions");
                    check(wallet.data.pendingMaterials==null,"Real settlement releases the pending material transaction");
                    if(trial==0)check(wallet.SelectedContract.progress==1&&wallet.SelectedContract.baseline?.saved==true&&report.economyReward.contract==0,"First flight establishes a valid baseline without prematurely completing the commission");
                    else check(report.economyReward.contract>0&&wallet.data.completedContractKinds.Contains("repeat"),"The second unchanged real flight completes and rewards the original-design repeat commission");
                }

                // A genuinely unapproved charge still blocks safely. No free flight,
                // false result, shop popup, pressure reset or duplicate reward.
                s.Retry();await Frames(10);s.ClearAssembly();club.Back();table.Spatial.Materials.Clear();
                var gasDesign=design.Copy();gasDesign.gasId="helium";check(s.RestoreDesign(gasDesign),"Prepare the existing paid-gas approval boundary fixture");await Frames(8);
                ui.ClosePopover();club.Advance();club.SetPressure(48);int safeCoins=wallet.data.coins;var last=s.LastReport;club.Advance();await Frames(4);InvokeConfirm();
                await Until(()=>s.phase==SessionPhase.Countdown,"Paid fixture never entered countdown",12);s.CurrentReport.approvedPropellantCost=0;
                await Until(()=>s.phase==SessionPhase.Build,"Unapproved cost did not safely cancel countdown",12);await Frames(8);
                check(!ui.WindowFocused&&s.LastReport==last&&s.CurrentReport.completed==false,"A genuine preflight rejection does not open a shop or fabricate a flight result");
                check(wallet.data.coins==safeCoins&&wallet.data.pendingMaterials==null&&club.Step==HeightStep.Power&&club.PreparedPressure==48,"Rejected liftoff preserves funds, inventory and prepared pressure for retry");
                check(s.LastLaunchBlockReason.Contains("重新确认"),"The existing notification reports the actual preflight rejection reason");
                check(ui.NotificationHoldSeconds==5,"A cancelled liftoff uses the existing warning notification rather than a success cue");
            }
            finally
            {
                XRDisplayPolicy.RokidOverride=priorScale;Time.timeScale=speed;table.Weather.enabled=weatherEnabled;typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.ActiveWeather)).SetValue(s,weather);
                if(s.phase==SessionPhase.Result)s.Retry();else if(s.phase!=SessionPhase.Build){s.ClearAssembly();s.phase=SessionPhase.Build;}club.Back();ui.ClosePopover();ui.Refresh();
            }
        }
        [Serializable]sealed class RokidRepeatFlights {public List<FlightReport> flights;}
    }
}
#endif
