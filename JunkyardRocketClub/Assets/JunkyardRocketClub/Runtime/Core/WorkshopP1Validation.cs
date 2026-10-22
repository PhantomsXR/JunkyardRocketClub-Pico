#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class WorkshopP1Validation:MonoBehaviour
    {
        [Serializable] sealed class Results
        {public bool passed;public string error;public List<string> checks=new List<string>();public List<FlightReport> flights=new List<FlightReport>();public List<string> runtimeErrors=new List<string>();}
        Results result=new Results();WorkshopSession s;ClubProgress original;float oldTime;
        const string Folder="Builds/Validation/P1";
        void Check(bool condition,string message){if(!condition)throw new Exception(message);result.checks.Add(message);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(message);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();original=s.progress;oldTime=Time.timeScale;
            var tests=Run();bool more=true;
            while(more){object item=null;try{more=tests.MoveNext();if(more)item=tests.Current;}catch(Exception e){result.error=e.ToString();more=false;}if(more)yield return item;}
            Application.logMessageReceived-=Log;if(result.runtimeErrors.Count>0)result.error=(result.error??"")+string.Join("\n",result.runtimeErrors);
            result.passed=string.IsNullOrEmpty(result.error);Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/p1-validation.json",JsonUtility.ToJson(result,true));
            s.progress=original;Time.timeScale=oldTime;
            if(result.passed)Debug.Log("JRC P1 PASS: "+result.checks.Count+" checks, "+result.flights.Count+" real flights");else Debug.LogError("JRC P1 FAIL: "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        RocketPartDefinition D(string prefix)=>Array.Find(s.shop.catalog,d=>d.id.StartsWith(prefix));
        WorkshopPart Add(string prefix){var p=WorkshopPart.Spawn(D(prefix),s,new Vector3(-2,1.2f,-1));Check(s.TryInstall(p,true),"Install "+prefix);return p;}
        void Capture(WorkshopFlow flow,string name)
        {
            var texture=flow.dashboard.GetComponent<WorkshopCRT>().Texture;var old=RenderTexture.active;RenderTexture.active=texture;
            var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
            File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);RenderTexture.active=old;
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);foreach(var file in Directory.GetFiles(Folder,"*.json*"))File.Delete(file);
            string path=Path.GetFullPath(Folder+"/test-save.json");s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;
            s.progress=new ClubProgress(path);s.ReloadFlightReports();s.rig.enabled=false;s.bestHeight=0;Time.timeScale=4;
            var flow=s.GetComponent<WorkshopFlow>();
            Check(flow.designButton==null&&flow.storeButton==null&&flow.loadButton==null&&flow.dashboard.IsBound,"Blueprint tools are consolidated in the CRT instead of extra physical keys");
            Check(!s.CanLoadDesign&&!s.CanStoreDesign,"Empty slots cannot load and an empty stand cannot store");
            s.fill=.3f;s.launchPower=.65f;s.liquid=WorkshopAssets.Active.liquids[0];Add("01");Add("03");Add("06");for(int i=0;i<3;i++)Add("04");
            s.RenameDesign("轻量号");s.StoreDesign();Check(s.SelectedDesign.saved&&s.CurrentMatchesSaved,"Slot A stores the actual current design");
            int coins=s.progress.data.coins;var savedA=s.SelectedDesign.Copy();
            var fin=s.parts.Find(p=>p.attached&&p.definition.kind==PartKind.Fin);Vector3 defaultPose=fin.assemblyPosition;
            s.Detach(fin);fin.transform.position=s.bottle.transform.TransformPoint(new Vector3(.04f,-.037f,.054f));fin.transform.rotation=Quaternion.Euler(0,-53.47f,12);
            Check(s.TryInstall(fin),"Continuous pose accepted for blueprint test");s.SelectDesign();s.SelectLiquid(WorkshopAssets.Active.liquids[1]);s.fill=.5f;s.launchPower=.8f;
            s.RenameDesign("稳稳号");s.StoreDesign();var savedB=s.SelectedDesign.Copy();
            Check(savedB.pieces.Exists(p=>p.freePose&&Mathf.Abs(p.position.y+.037f)<.001f),"Slot B persists a non-grid attachment pose");
            s.SelectDesign();Check(s.LoadDesign()&&s.CurrentMatchesSaved&&Mathf.Abs(s.fill-.3f)<.001f&&s.liquid.id=="water"&&s.launchPower==.65f,"Load A restores geometry, liquid, fill and pressure");
            Check(s.progress.data.coins==coins,"Blueprint loading never spends coins");
            s.UndoDesign();Check(s.liquid.id=="cola"&&Mathf.Abs(s.fill-.5f)<.001f&&s.parts.Exists(p=>p.attached&&Mathf.Abs(p.assemblyPosition.y+.037f)<.001f),"Loading can be undone to the previous working design");
            Check(s.LoadDesign(),"Reload baseline A after undo");
            s.bottle.desktopHeld=true;Check(!s.CanLoadDesign&&!s.CanStoreDesign,"Holding a part blocks load and store");s.bottle.desktopHeld=false;
            var valid=s.SelectedDesign.pieces;var before=s.bottle;
            s.SelectedDesign.pieces=new List<BlueprintPart>{new BlueprintPart{id="missing"}};
            Check(!s.LoadDesign()&&s.bottle==before,"Invalid blueprints leave the current rocket untouched");s.SelectedDesign.pieces=valid;
            s.SelectDesign();s.LoadDesign();Check(s.CurrentMatchesSaved&&s.liquid.id=="cola","Both slots can be restored independently");
            s.SelectDesign();s.LoadDesign();s.StoreDesign();
            var loaded=new ClubProgress(path);Check(loaded.data.designs[0].saved&&loaded.data.designs[1].saved&&loaded.data.designs[0].name=="轻量号"&&loaded.data.designs[1].name=="稳稳号","Two names and independent snapshots survive reload");
            string legacy=Path.GetFullPath(Folder+"/legacy-save.json");File.WriteAllText(legacy,"{\"version\":1,\"coins\":19,\"water\":0.3,\"launchPower\":0.65}");
            var migrated=new ClubProgress(legacy);Check(migrated.data.coins==19&&migrated.data.designs.Length==2&&!migrated.data.designs[0].saved,"Old saves acquire empty slots without losing progress");
            s.progress.data.activeMission=0;
            for(int trial=0;trial<2;trial++)
            {
                if(trial==1){s.SelectDesign();s.RenameDesign("稳稳号");s.launchPower=.8f;s.StoreDesign();}
                s.QuickLaunch();int selected=s.progress.data.selectedDesign;s.SelectDesign();s.StoreDesign();
                Check(s.progress.data.selectedDesign==selected,"Blueprint controls cannot interrupt launch preparation");
                float timeout=Time.realtimeSinceStartup+20;
                while(s.phase!=SessionPhase.Countdown&&s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<timeout)yield return null;
                flow.flightPresentation.Refresh();Check(flow.flightPresentation.TargetsVisible&&Mathf.Abs(flow.flightPresentation.LowerHeight-25)<.001f&&Mathf.Abs(flow.flightPresentation.UpperHeight-35)<.001f,"Target rings use exactly the mission's world heights");
                while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<timeout)yield return null;
                Check(s.phase==SessionPhase.Result&&s.LastReport.landed,"Actual blueprint trial lands");result.flights.Add(s.LastReport);
                var report=s.LastReport;
                Check(report.design!=null&&report.design.pieces.Count==6&&report.designLabel.Contains(trial==0?"A":"B"),"Each flight stores a complete independent launch design");
                Check(report.events.FindAll(e=>e.kind=="PROPULSION_ENDED").Count==1&&report.events.FindAll(e=>e.kind=="APOGEE").Count==1,"Propulsion end and apogee are measured once");
                Check(report.events.Exists(e=>e.kind=="TARGET_HEIGHT")== (report.peak>=25),"Height cue agrees with the actual peak");
                flow.flightPresentation.Refresh();Check(!flow.flightPresentation.TargetsVisible,"Target rings hide after landing");
                if(trial==0){Check(!s.CanCompareReports,"One flight cannot fabricate a comparison");s.Retry();while(s.IsTransferring)yield return null;}
            }
            var a=result.flights[0];var b=result.flights[1];
            Check(b.peak>a.peak+1&&b.ChangesFrom(a,s.shop.catalog).Count==1&&b.ChangesText(a,s.shop.catalog).Contains("气压"),"Two real trials isolate a pressure change and its measured result");
            s.ToggleComparison();flow.Refresh();yield return null;
            var root=flow.dashboard.document.rootVisualElement;Check(s.ShowingComparison&&root.ClassListContains("comparison-view")&&root.Q("comparison-plot").resolvedStyle.display==DisplayStyle.Flex,"Comparison page and actual trajectories render on CRT");
            Check(root.Q<Label>("comparison-axis").text.Contains("s")&&root.Q<Label>("comparison-legend").text.Contains("A"),"Comparison shows shared units and the two design identities");
            Check(root.Q("comparison-plot").worldBound.yMax<root.Q("comparison-axis").worldBound.yMin&&root.Q("comparison-axis").worldBound.yMax<root.Q("summary").worldBound.yMin,"Plot, axes and result rows do not overlap");
            yield return new WaitForEndOfFrame();Capture(flow,"pressure-comparison");
            s.ToggleComparison();flow.Refresh();yield return new WaitForEndOfFrame();Capture(flow,"flight-report");
            Check(!s.ShowingComparison&&root.Q("report-detail").resolvedStyle.display==DisplayStyle.Flex,"Player can return to the flight report");
            s.Retry();while(s.IsTransferring)yield return null;s.progress.data.activeMission=0;s.SelectDesign();s.LoadDesign();s.SelectLiquid(Array.Find(WorkshopAssets.Active.liquids,l=>l.id=="soda"));
            Check(!s.CurrentMatchesSaved,"Working edits are distinguished from the saved design");
            s.QuickLaunch();float liquidTimeout=Time.realtimeSinceStartup+20;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<liquidTimeout)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport.landed,"Rebalanced soda completes a real flight");var soda=s.LastReport;result.flights.Add(soda);
            Check(soda.launchMass>a.launchMass&&Mathf.Abs(soda.peak-a.peak)>.1f,"Soda tradeoff changes actual launch mass and trajectory");
            Check(soda.ChangesFrom(a,s.shop.catalog).Count==1&&soda.ChangesText(a,s.shop.catalog).Contains("液体"),"Liquid-driven pressure changes are not miscounted as another player edit");
            Check(soda.ChangesFrom(b,s.shop.catalog).Count==2&&soda.ComparisonCaution(b,s.shop.catalog).Contains("综合"),"Multiple player edits receive a combined-effect caution");
            Check(D("15").mass>D("03").mass&&D("15").drag<D("03").drag&&D("19").mass>D("04").mass,"Racing parts now trade mass for drag and strength");
            var sodaDefinition=Array.Find(WorkshopAssets.Active.liquids,l=>l.id=="soda");var cola=Array.Find(WorkshopAssets.Active.liquids,l=>l.id=="cola");
            Check(sodaDefinition.density>1&&sodaDefinition.flowEfficiency<1&&sodaDefinition.flowEfficiency>cola.flowEfficiency,"Liquids have distinct pressure, mass and discharge tradeoffs");
            string archivePath=Folder+"/club-flight-reports.json";string archiveJson=File.ReadAllText(archivePath);
            var archive=FlightReportArchive.Read(path);Check(archive.flights.Count==3&&archive.flights[0].design.power==.65f&&archive.flights[1].design.power==.8f,"Archived design snapshots do not alias later slot edits");
            File.WriteAllText(archivePath,"{broken");Check(FlightReportArchive.Read(path).flights.Count==2,"Damaged report archive recovers its valid backup");File.WriteAllText(archivePath,archiveJson);
            s.ReloadFlightReports();Check(s.LastReport.flightId==soda.flightId&&s.PreviousReport.flightId==b.flightId&&s.CanCompareReports,"Recent measured trials remain comparable after reload");
            s.ToggleComparison();flow.Refresh();yield return new WaitForEndOfFrame();Capture(flow,"multiple-changes-comparison");
            // Verify that the old final milestone remains attainable after racing-part tuning.
            s.Retry();while(s.IsTransferring)yield return null;s.ClearAssembly();s.fill=.5f;s.liquid=WorkshopAssets.Active.liquids[0];
            Add("12");Add("14");Add("06");for(int i=0;i<3;i++)Add("19");
            s.Mount();while(s.IsTransferring)yield return null;s.pressure=200;s.Launch();
            float finalTimeout=Time.realtimeSinceStartup+25;while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<finalTimeout)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport.landed&&s.lastHeight>=160&&s.LastReport.DetachedCount==0,"Legacy final milestone remains reachable with a complete physical flight");
            result.flights.Add(s.LastReport);
        }
    }
}
#endif
