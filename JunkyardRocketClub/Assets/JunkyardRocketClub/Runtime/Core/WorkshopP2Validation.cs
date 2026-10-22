#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    public sealed class WorkshopP2Validation:MonoBehaviour
    {
        [Serializable] sealed class Results {public bool passed;public string error;public List<string> checks=new List<string>();public List<FlightReport> flights=new List<FlightReport>();public List<string> runtimeErrors=new List<string>();public List<string> observations=new List<string>();}
        Results result=new Results();WorkshopSession s;ClubProgress original;float oldTime;
        const string Folder="Builds/Validation/P2";
        void Check(bool value,string message){if(!value)throw new Exception(message);result.checks.Add(message);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(message);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            yield return null;yield return null;s=FindAnyObjectByType<WorkshopSession>();original=s.progress;oldTime=Time.timeScale;
            var stack=new Stack<IEnumerator>();stack.Push(Run());
            while(stack.Count>0)
            {
                object item=null;bool more=false;try{more=stack.Peek().MoveNext();if(more)item=stack.Peek().Current;}catch(Exception e){result.error=e.ToString();stack.Clear();break;}
                if(!more){stack.Pop();continue;}if(item is IEnumerator nested){stack.Push(nested);continue;}yield return item;
            }
            Application.logMessageReceived-=Log;if(result.runtimeErrors.Count>0)result.error=(result.error??"")+string.Join("\n",result.runtimeErrors);
            result.passed=string.IsNullOrEmpty(result.error);Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/p2-validation.json",JsonUtility.ToJson(result,true));
            s.progress=original;Time.timeScale=oldTime;
            if(result.passed)Debug.Log("JRC P2 PASS: "+result.checks.Count+" checks, "+result.flights.Count+" real flights");else Debug.LogError("JRC P2 FAIL: "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        void Add(string prefix)
        {var d=Array.Find(s.shop.catalog,x=>x.id.StartsWith(prefix));var p=WorkshopPart.Spawn(d,s,new Vector3(-2,1.2f,-1));Check(s.TryInstall(p,true),"Install "+prefix);}
        IEnumerator WaitFlight()
        {
            float until=Time.realtimeSinceStartup+20;
            while((s.phase!=SessionPhase.Result||s.Repeating)&&Time.realtimeSinceStartup<until)yield return null;
            Check(s.phase==SessionPhase.Result&&!s.Repeating&&s.LastReport.landed,"Trial completes with actual contact landing");result.flights.Add(s.LastReport);
        }
        void Capture(WorkshopFlow flow,string name)
        {
            var texture=flow.dashboard.GetComponent<WorkshopCRT>().Texture;var old=RenderTexture.active;RenderTexture.active=texture;
            var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
            File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);RenderTexture.active=old;
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory(Folder);foreach(var file in Directory.GetFiles(Folder,"*.json*"))File.Delete(file);
            var center=WorkshopMission.RingCenter;float miss;
            Check(WorkshopMission.CrossesRing(center-Vector3.up*3,center+Vector3.up*4,out miss)&&miss<.001f,"Swept crossing catches a fast segment through the ring");
            Check(!WorkshopMission.CrossesRing(center+Vector3.up,center-Vector3.up,out miss),"Descending through the ring cannot complete the ascent challenge");
            Check(WorkshopMission.CrossesRing(center+Vector3.right-Vector3.up,center+Vector3.right+Vector3.up,out miss)&&miss>WorkshopMission.RingRadius,"Crossing the height outside the disk is measured as a miss");
            var fake=new FlightReport{peak=30,landed=true};Check(!WorkshopMission.All[3].Succeeded(fake),"Height alone cannot grant a ring success");fake.events.Add(new FlightEvent{kind="RING_PASSED"});fake.landed=false;Check(!WorkshopMission.All[3].Succeeded(fake),"Passing a ring without landing cannot grant success");
            var observed=new FlightReport();var flight=new RocketFlight(new RocketSpec{hasNozzle=true});flight.peak=10;flight.elapsed=1;flight.velocity=Vector3.up;observed.Observe(flight,Vector3.up,Vector3.zero,false);
            flight.elapsed=2;flight.velocity=Vector3.down;observed.Observe(flight,Vector3.down,Vector3.zero,false);flight.elapsed=3;flight.velocity=Vector3.up;observed.Observe(flight,Vector3.down,Vector3.zero,false);
            Check(observed.maximumAscentTilt==0,"Landing rebound cannot corrupt the first ascent tilt measurement");
            string path=Path.GetFullPath(Folder+"/test-save.json");s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.progress=new ClubProgress(path);s.ReloadFlightReports();s.rig.enabled=false;s.bestHeight=0;Time.timeScale=4;
            var platform=GameObject.Find("Launch platform").GetComponent<MeshCollider>();Check(platform&&platform.bounds.max.y<.3f,"Launch platform collider matches the visible thin disk");
            var flow=s.GetComponent<WorkshopFlow>();Check(flow.angleButton==null&&flow.dashboard.IsBound,"Angle and stored works are available from the existing CRT");
            s.fill=.3f;s.launchPower=.8f;s.launchAngle=0;s.liquid=WorkshopAssets.Active.liquids[0];Add("01");Add("03");Add("06");for(int i=0;i<3;i++)Add("04");
            s.QuickLaunch();yield return WaitFlight();var baseline=s.LastReport;
            Check(baseline.missionSucceeded&&s.progress.data.exhibits.Count==1,"A real successful trial preserves a task exhibit");Check(s.progress.data.exhibits.Count==1,"Preserved design is available in the works menu");
            var exhibit=s.progress.data.exhibits[0];Check(exhibit.report!=baseline&&exhibit.report.design!=baseline.design,"Exhibit report is an independent snapshot");
            s.RepeatFlight();s.RepeatFlight();yield return WaitFlight();var repeated=s.LastReport;
            Check(WorkshopSession.SameExperiment(baseline,repeated,s.shop.catalog)&&repeated.flightId!=baseline.flightId,"Repeat launches the unchanged setup as a new recorded flight");
            Check(FlightReportArchive.Read(path).flights.Count==2&&s.RepeatSummary.Contains("2 次"),"Double clicking repeat launches once; summary counts two measured trials");
            flow.Refresh();yield return new WaitForEndOfFrame();Capture(flow,"repeat-report");
            s.Retry();while(s.IsTransferring)yield return null;
            s.CycleLaunchAngle();s.StoreDesign();Check(s.SelectedDesign.launchAngle==5&&s.CurrentMatchesSaved,"Saved designs include launch angle");s.CycleLaunchAngle();s.UndoDesign();Check(s.launchAngle==5,"Angle changes are undoable");
            Check(s.RestoreExhibit(0)&&s.launchAngle==0,"Exhibit retrieval restores the actual launch design");s.UndoDesign();Check(s.launchAngle==5,"Retrieving an exhibit is undoable");s.RestoreExhibit(0);
            s.progress.data.activeMission=3;bool solved=false;float solvedAngle=0;
            for(int i=0;i<4;i++)
            {
                s.progress.data.activeMission=3;s.launchAngle=i*5;s.SaveBlueprint();flow.Refresh();Check(s.CanChangeMission,"Ring task permits angle adjustment before launch");
                s.QuickLaunch();float until=Time.realtimeSinceStartup+20;
                while(s.phase!=SessionPhase.Countdown&&Time.realtimeSinceStartup<until)yield return null;
                foreach(var collider in Physics.OverlapSphere(s.launchPosition,.65f))if(!collider.transform.IsChildOf(s.bottle.transform))result.observations.Add("Angle "+s.launchAngle+" near "+collider.name+" bounds "+collider.bounds);
                Check(Quaternion.Angle(s.bottle.body.rotation,s.LaunchRotation)<.1f,"Cradle applies the chosen angle before liftoff");
                flow.flightPresentation.Refresh();Check(Mathf.Abs(flow.flightPresentation.LowerHeight-12)<.001f,"Ring target uses the real challenge altitude");
                yield return WaitFlight();var report=s.LastReport;
                var crossing=report.events.Find(e=>e.kind=="RING_PASSED"||e.kind=="RING_MISSED");
                Check(crossing!=null&&report.events.FindAll(e=>e.kind=="RING_PASSED"||e.kind=="RING_MISSED").Count==1,"One actual ascent crossing is recorded per flight");
                Check(report.missionSucceeded==(crossing.kind=="RING_PASSED")&&((crossing.distance<=WorkshopMission.RingRadius)==report.missionSucceeded),"Settlement agrees with the measured crossing distance");
                if(i==0)Check(!report.missionSucceeded,"Vertical launch misses the offset ring despite adequate altitude");
                if(report.missionSucceeded){solved=true;solvedAngle=s.launchAngle;flow.Refresh();yield return new WaitForEndOfFrame();Capture(flow,"ring-report");}
                s.Retry();while(s.IsTransferring)yield return null;
            }
            Check(solved,"Starter materials have at least one real solution to the offset ring challenge");
            Check(s.progress.data.exhibits.Count==2,"Two completed objectives preserve independent task samples");
            {
                var camera=s.rig.view;var oldPosition=camera.transform.position;var oldRotation=camera.transform.rotation;
                camera.transform.position=new Vector3(-3.0f,1.7f,.55f);camera.transform.LookAt(new Vector3(-2.28f,1.5f,1.65f));
                var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
                var target=new RenderTexture(1600,1000,24);camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                var picture=new Texture2D(1600,1000,TextureFormat.RGB24,false);picture.ReadPixels(new Rect(0,0,1600,1000),0,0);picture.Apply();
                File.WriteAllBytes(Folder+"/showcase-workshop.png",picture.EncodeToPNG());camera.targetTexture=oldTarget;camera.transform.SetPositionAndRotation(oldPosition,oldRotation);RenderTexture.active=oldActive;target.Release();Destroy(target);Destroy(picture);
            }
            s.progress.data.activeMission=0;
            Check(s.RestoreExhibit(3)&&s.launchAngle==solvedAngle&&s.progress.data.activeMission==0,"Ring sample restores angle without changing the active campaign task");
            s.UndoDesign();Check(s.progress.data.activeMission==0&&s.launchAngle==15,"Undoing sample retrieval restores angle and leaves campaign progress intact");s.RestoreExhibit(3);
            var reload=new ClubProgress(path);Check(reload.data.exhibits.Count==2&&reload.data.launchAngle==solvedAngle,"Exhibits and launch angle survive save reload");
            // Keep manual and automatic preparations separate while reproducing actual manual pressure.
            s.launchAngle=0;s.progress.data.activeMission=0;s.Mount();while(s.IsTransferring)yield return null;s.pressure=baseline.launchSpec.pressure;s.Launch();yield return WaitFlight();var manual=s.LastReport;
            Check(!manual.automaticPressure&&!WorkshopSession.SameExperiment(manual,baseline,s.shop.catalog),"Manual and automatic trials are not pooled together");
            s.RepeatFlight();yield return WaitFlight();Check(!s.LastReport.automaticPressure&&Mathf.Abs(s.LastReport.launchSpec.pressure-manual.launchSpec.pressure)<.01f&&s.RepeatSummary.Contains("2 次"),"Manual repetition preserves measured pressure and has its own summary");
            var interrupted=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(s.LastReport));interrupted.flightId="interrupted";interrupted.landed=false;
            var older=JsonUtility.FromJson<FlightReport>(JsonUtility.ToJson(s.LastReport));older.physicsVersion=0;
            Check(!WorkshopSession.SameExperiment(older,s.LastReport,s.shop.catalog)&&s.LastReport.ComparisonCaution(older,s.shop.catalog).Contains("模型已更新"),"Older physics reports are identified and excluded from current repeat statistics");
            var reports=FlightReportArchive.Read(path).flights;reports.Add(interrupted);reports.Add(older);s.RefreshRepeatSummary(reports);Check(s.RepeatSummary.Contains("2 次"),"Incomplete flights are excluded from the measured range");
            flow.Refresh();yield return new WaitForEndOfFrame();Capture(flow,"manual-repeat-report");
        }
    }
}
#endif
