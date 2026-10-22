#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
namespace JunkyardRocketClub
{
    // Full real-PhysX flights use an isolated save, including report archives and rewards.
    public sealed class WorkshopP0Validation:MonoBehaviour
    {
        [Serializable] sealed class Results
        {
            public bool passed;public string error;
            public List<string> checks=new List<string>();
            public List<FlightReport> flights=new List<FlightReport>();
            public List<string> runtimeErrors=new List<string>();
        }
        Results result=new Results();WorkshopSession s;float oldTime;ClubProgress original;
        readonly string folder="Builds/Validation/P0";
        void Check(bool condition,string message){if(!condition)throw new Exception(message);result.checks.Add(message);}
        void Log(string message,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception)result.runtimeErrors.Add(message);}
        public void Begin(){Application.logMessageReceived+=Log;StartCoroutine(Driver());}
        IEnumerator Driver()
        {
            yield return null;yield return null;
            s=FindAnyObjectByType<WorkshopSession>();oldTime=Time.timeScale;original=s.progress;
            var tests=Run();bool more=true;
            while(more)
            {
                object item=null;
                try{more=tests.MoveNext();if(more)item=tests.Current;}
                catch(Exception e){result.error=e.ToString();more=false;}
                if(more)yield return item;
            }
            Application.logMessageReceived-=Log;
            if(result.runtimeErrors.Count>0)result.error=(result.error??"")+string.Join("\n",result.runtimeErrors);
            result.passed=string.IsNullOrEmpty(result.error);Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/p0-validation.json",JsonUtility.ToJson(result,true));
            Time.timeScale=oldTime;s.progress=original;
            if(result.passed)Debug.Log("JRC P0 PASS: "+result.checks.Count+" checks, "+result.flights.Count+" real flights");
            else Debug.LogError("JRC P0 FAIL: "+result.error);
            UnityEditor.EditorApplication.isPlaying=false;
        }
        void CaptureTerminal(WorkshopFlow flow,string name)
        {
            var texture=flow.dashboard.GetComponent<WorkshopCRT>().Texture;var old=RenderTexture.active;
            RenderTexture.active=texture;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();
            File.WriteAllBytes(folder+"/"+name+".png",image.EncodeToPNG());Destroy(image);RenderTexture.active=old;
        }
        RocketPartDefinition D(string prefix)=>Array.Find(s.shop.catalog,d=>d.id.StartsWith(prefix));
        WorkshopPart Add(string prefix)
        {var p=WorkshopPart.Spawn(D(prefix),s,new Vector3(-2,1.2f,-1));Check(s.TryInstall(p,true),"Install "+prefix);return p;}
        void Build(bool nose=true,int weights=0,string weightType="22")
        {
            s.ClearAssembly();s.phase=SessionPhase.Build;s.pressure=0;s.fill=.3f;s.launchPower=.65f;s.liquid=WorkshopAssets.Active.liquids[0];
            Add("01");if(nose)Add("03");Add("06");for(int i=0;i<3;i++)Add("04");for(int i=0;i<weights;i++)Add(weightType);
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory(folder);
            string path=Path.GetFullPath(folder+"/test-save.json");
            foreach(var file in Directory.GetFiles(folder,"*.json*"))File.Delete(file);
            s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=new ClubProgress(path);s.bestHeight=0;s.rig.enabled=false;Time.timeScale=4;
            var flow=s.GetComponent<WorkshopFlow>();
            Check(flow.missionButton==null,"There is no physical task selector in the sequential campaign");
            Check(s.IsLoan(D("22"))&&!s.progress.Owns(D("22")),"Payload loan does not grant permanent ownership");
            int coins=s.progress.data.coins;var loan=s.shop.TakeDefinition(D("22"));
            Check(loan&&s.progress.data.coins==coins&&!s.progress.Owns(D("22")),"New save can borrow a weight without a purchase");
            var window=WorkshopMission.All[0];var budget=WorkshopMission.All[1];var payload=WorkshopMission.All[2];
            var sample=new FlightReport{landed=true,peak=30,buildCost=59,retainedPayload=.026f};
            Check(window.Succeeded(sample)&&budget.Succeeded(sample)&&payload.Succeeded(sample),"All three success rules accept valid data");
            sample.peak=36;Check(!window.Succeeded(sample),"Height task rejects flying above its interval");
            sample.peak=30;sample.buildCost=61;Check(!budget.Succeeded(sample),"Budget task rejects an over-budget successful flight");
            sample.retainedPayload=.025f;Check(!payload.Succeeded(sample),"Payload task rejects insufficient delivered mass");
            sample.landed=false;sample.peak=30;Check(!window.Succeeded(sample),"Timeout or unconfirmed landing cannot complete a task");
            var lowStability=new RocketFlight(new RocketSpec{hasNozzle=true,strength=100,pressure=50,stability=0});lowStability.CompleteFlight(null);
            Check(lowStability.failure==null,"Static stability does not fabricate a flight failure");
            var observed=new FlightReport();lowStability.velocity=Vector3.down;observed.Observe(lowStability,Vector3.down,Vector3.zero,false);
            Check(observed.maximumAscentTilt==0,"Nose-first descent is excluded from ascent diagnosis");
            // Two different starter designs solve both height and budget tasks.
            for(int mission=0;mission<3;mission++)
            {
                s.progress.data.activeMission=mission;
                Build(weights:mission==2?2:0);if(mission!=1)s.launchPower=.8f;
                Check(s.BuildCost>0,"Starter materials count toward build cost");
                flow.Refresh();Check(flow.dashboard.Heading.Contains(s.Mission.title),"CRT displays selected task");
                s.QuickLaunch();float timeout=Time.realtimeSinceStartup+20;
                while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<timeout)yield return null;
                Check(s.phase==SessionPhase.Result,"Real flight settles for "+s.Mission.title);
                var report=s.LastReport;result.flights.Add(report);
                Check(report.landed&&report.samples.Count>5&&report.duration>0&&report.poweredDuration>0,"Report contains measured flight and landing data");
                Check(report.missionSucceeded,"Reachable task: "+s.Mission.title+" at "+report.peak.ToString("F2")+" m");
                Check(report.events.Exists(e=>e.kind=="LANDED"),"Landing event recorded");
                Check(s.progress.RewardMission(report.flightId,report.missionId,true)==0,"First task reward cannot be paid twice");
                yield return null;flow.Refresh();
                var detail=flow.dashboard.document.rootVisualElement.Q<Label>("report-detail");
                Check(detail.resolvedStyle.display==DisplayStyle.Flex&&detail.text.Contains("上升倾角"),"Full report reaches the rendered CRT");
                Check(detail.worldBound.yMax<=flow.dashboard.document.rootVisualElement.Q("progress").worldBound.yMin,"Report rows fit above the progress rail");
                yield return new WaitForEndOfFrame();CaptureTerminal(flow,"task-"+mission+"-report");
                s.Retry();while(s.IsTransferring)yield return null;
            }
            for(int mission=0;mission<2;mission++)
            {
                s.progress.data.activeMission=mission;Build(false);s.QuickLaunch();float timeout=Time.realtimeSinceStartup+20;
                while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<timeout)yield return null;
                Check(s.phase==SessionPhase.Result&&s.LastReport.missionSucceeded,"Second starter solution without nose for task "+mission);
                result.flights.Add(s.LastReport);s.Retry();while(s.IsTransferring)yield return null;
            }
            s.progress.data.activeMission=2;Build(weights:1,weightType:"23");s.launchPower=.8f;s.QuickLaunch();
            float payloadTimeout=Time.realtimeSinceStartup+20;
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<payloadTimeout)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport.missionSucceeded,"Second payload solution with one heavy weight");
            result.flights.Add(s.LastReport);s.Retry();while(s.IsTransferring)yield return null;
            // Overload a starter fin joint without bursting the reinforced bottle.
            s.progress.data.activeMission=1;Build();Add("08");
            var planned=s.parts.Find(p=>p.attached&&p.definition.kind==PartKind.Fin);
            Vector3 pose=planned.assemblyPosition;Quaternion rotation=planned.assemblyRotation;
            s.Mount();while(s.IsTransferring)yield return null;s.pressure=84;s.Launch();
            float flightTimeout=Time.realtimeSinceStartup+20;
            while(s.phase!=SessionPhase.Flying&&Time.realtimeSinceStartup<flightTimeout)yield return null;
            Check(s.phase==SessionPhase.Flying,"Overload trial lifts off");
            var physics=s.bottle.GetComponent<RocketPhysics>();
            while(!planned.flightDetached&&s.phase==SessionPhase.Flying&&Time.realtimeSinceStartup<flightTimeout)yield return null;
            Check(planned.flightDetached&&!planned.body.isKinematic&&planned.body.useGravity,"Actual fin becomes independent dynamic debris");
            Check(planned.transform.parent!=s.bottle.transform&&s.Evaluate().finCount==2&&physics.CompoundPartCount==4,"Detached fin is removed from the rocket compound collider");
            var detached=s.CurrentReport.events.Find(e=>e.kind=="PART_DETACHED");
            Check(detached!=null&&Mathf.Abs(detached.massBefore-detached.massAfter-planned.definition.mass)<.0001f,"Loss of actual part mass is recorded");
            Check(detached.stabilityAfter<detached.stabilityBefore&&physics.CurrentSpec.stability==s.Evaluate().stability,"Live aerodynamic response uses the damaged assembly");
            var debris=planned.GetComponent<Collider>();
            Check(debris.enabled&&Physics.GetIgnoreCollision(debris,s.bottle.GetComponent<Collider>()),"Debris has a real collider without colliding with its source rocket");
            while(s.phase!=SessionPhase.Result&&Time.realtimeSinceStartup<flightTimeout)yield return null;
            Check(s.phase==SessionPhase.Result&&s.LastReport.DetachedCount==1,"Report counts an observed detachment exactly once");result.flights.Add(s.LastReport);
            s.Retry();while(s.IsTransferring)yield return null;
            Check(!planned.flightDetached&&planned.body.isKinematic&&planned.transform.parent==s.bottle.transform&&s.Evaluate().finCount==3,"Retry restores detached fin and original design");
            Check(Vector3.Distance(planned.assemblyPosition,pose)<.001f&&Quaternion.Angle(planned.assemblyRotation,rotation)<.01f,"Retry preserves the detached fin's actual placement");
            Check(!Physics.GetIgnoreCollision(debris,s.bottle.GetComponent<Collider>()),"Retry clears temporary debris collision exclusions");
            int originalMission=s.progress.data.activeMission;s.CycleMission();Check(s.progress.data.activeMission==originalMission,"Manual task selection cannot skip campaign progression");
            s.Mount();int lockedMission=s.progress.data.activeMission;s.CycleMission();Check(s.progress.data.activeMission==lockedMission,"Task is frozen during preparation");
            while(s.IsTransferring)yield return null;
            for(int i=0;i<30;i++)s.AddPump();
            Check(s.phase==SessionPhase.Result&&!s.LastReport.landed&&!s.LastReport.missionSucceeded&&!s.LastReport.HasFlight,"Burst report never invents airborne metrics or task success");
            result.flights.Add(s.LastReport);
            var archive=JsonUtility.FromJson<FlightReportArchive>(File.ReadAllText(folder+"/club-flight-reports.json"));
            Check(archive.flights.Count==8&&archive.flights[0].samples.Count>5&&archive.flights.Exists(f=>f.DetachedCount==1),"Persistent archive round-trips telemetry and structural events");
            var loaded=new ClubProgress(path);Check(loaded.data.completedMissions.Count==3&&loaded.data.activeMission==loaded.NextMissionIndex,"Task selection and three first completions survive reload");
            s.Retry();while(s.IsTransferring)yield return null;
            yield return null;
        }
    }
}
#endif
