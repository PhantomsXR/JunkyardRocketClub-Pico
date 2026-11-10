#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using JunkyardRocketClub.Verification;
namespace JunkyardRocketClub.Editor
{
    // Uses the actual WorkshopSession/RocketPhysics pipeline in a separate PhysX scene.
    // A trusted operator explicitly starts this development worker. It never runs in a Player.
    public sealed class HeightTrustedSimulation:MonoBehaviour
    {
        static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly MethodInfo Tick=typeof(RocketPhysics).GetMethod("FixedUpdate",Private),Lift=typeof(WorkshopSession).GetMethod("Liftoff",Private),Finish=typeof(WorkshopSession).GetMethod("Finish",Private);
        WorkshopSession s;HeightWorkshop club;ClubProgress original;SavedDesign originalDesign;
        Scene home,isolated;Transform uiParent;GameObject panel;RocketPhysics physics;
        float oldScale,oldStep,oldBest;bool oldEnabled,restored;
        public bool Done {get;private set;}
        public string Failure {get;private set;}
        public int Score {get;private set;}
        public float Spread {get;private set;}
        public float[] Peaks {get;private set;}
        public static string Hash(string text){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();}
        public void Begin(HeightVerificationJob job){StartCoroutine(Driver(job));}
        void Require(bool yes,string message){if(!yes)throw new InvalidOperationException(message);}
        IEnumerator Driver(HeightVerificationJob job)
        {
            s=FindAnyObjectByType<WorkshopSession>();club=s.heightWorkshop;
            original=s.progress;originalDesign=s.CaptureDesign();oldBest=s.bestHeight;oldScale=Time.timeScale;oldStep=Time.fixedDeltaTime;oldEnabled=s.enabled;
            var stack=new System.Collections.Generic.Stack<IEnumerator>();stack.Push(Run(job));
            while(stack.Count>0)
            {
                bool more=false;object current=null;
                try{more=stack.Peek().MoveNext();if(more)current=stack.Peek().Current;}catch(Exception e){Failure=e.Message;break;}
                if(!more){stack.Pop();continue;}if(current is IEnumerator nested){stack.Push(nested);continue;}yield return current;
            }
            yield return LeaveIsolation();Restore();Done=true;
        }
        IEnumerator Run(HeightVerificationJob job)
        {
            Require(s.CanEdit&&!club.Rankings.Participating,"Verifier requires an idle free workshop");
            Require(job.physicsVersion==FlightReport.CurrentPhysicsVersion&&job.catalogHash==Hash(Resources.Load<TextAsset>("HeightParts").text)&&job.rulesHash==Hash(Resources.Load<TextAsset>("HeightCareerRules").text)&&job.environmentHash=="HeightWorkshop-6000.6.5f1-p12-fixed72-v1"&&Application.unityVersion=="6000.6.5f1","Verifier version mismatch");
            Require(job.inputHash==Hash(job.inputJson),"Frozen input hash mismatch");
            var input=JsonUtility.FromJson<SavedDesign>(job.inputJson);
            var path=Path.Combine(Application.temporaryCachePath,"jrc-trusted-"+Guid.NewGuid().ToString("N"),"save.json");Directory.CreateDirectory(Path.GetDirectoryName(path));
            s.progress=new ClubProgress(path,true);s.progress.data.owned=s.shop.catalog.Select(d=>d.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;
            Require(s.ValidateDesign(input),"Frozen design fails Unity structural validation");
            Time.timeScale=1;Time.fixedDeltaTime=HeightCareerRules.Active.fixedStep;Peaks=new float[2];
            for(int repetition=0;repetition<Peaks.Length;repetition++)
            {
                ResetBench();yield return null;Require(s.RestoreDesign(input),"Cannot restore frozen design");yield return null;
                club.Advance();Require(club.SetFill(input.fill,false)&&club.SetPressure(input.preparedPressure,false),"Cannot restore propulsion");club.Advance();
                float until=Time.realtimeSinceStartup+10;while(s.IsTransferring&&Time.realtimeSinceStartup<until)yield return null;
                Require(!s.IsTransferring&&s.phase==SessionPhase.Mounted,"Mount timeout");
                Require(club.Mass<=HeightCareerRules.Active.maximumMass,"Challenge mass limit exceeded");
                home=s.gameObject.scene;isolated=SceneManager.CreateScene("Trusted ranking "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                panel=club.UI.Document.gameObject;uiParent=panel.transform.parent;panel.transform.SetParent(null,true);
                foreach(var root in home.GetRootGameObjects())if(root!=gameObject&&root!=panel)SceneManager.MoveGameObjectToScene(root,isolated);
                SceneManager.SetActiveScene(isolated);s.enabled=false;Lift.Invoke(s,null);physics=s.bottle.GetComponent<RocketPhysics>();physics.enabled=false;
                var model=(RocketFlight)typeof(WorkshopSession).GetField("flight",Private).GetValue(s);int steps=0;
                while(!model.finished&&steps<7200)
                {
                    for(int i=0;i<72&&!model.finished&&steps<7200;i++){Tick.Invoke(physics,null);isolated.GetPhysicsScene().Simulate(Time.fixedDeltaTime);physics.Snapshot();steps++;}
                    yield return null;
                }
                Require(model.finished&&float.IsFinite(model.peak)&&model.peak>=0,"Simulation did not complete");
                if(s.phase!=SessionPhase.Result)Finish.Invoke(s,new object[]{model.peak,model.failure,null});Peaks[repetition]=s.LastReport.peak;
                yield return LeaveIsolation();
            }
            Spread=Mathf.Abs(Peaks[0]-Peaks[1]);Score=(int)Math.Round(Peaks[0]*10,MidpointRounding.AwayFromZero);
            Require(Spread<=.05f&&Score==(int)Math.Round(Peaks[1]*10,MidpointRounding.AwayFromZero),"Repeated simulation is inconsistent");
        }
        void ResetBench()
        {
            if(physics){physics.Stop();physics.enabled=true;physics=null;}
            s.phase=SessionPhase.Build;s.pressure=0;typeof(HeightWorkshop).GetProperty("Step").SetValue(club,HeightStep.Assembly);
            s.ClearAssembly();club.RestorePreparation(0);club.FlightCamera.ReturnToBench(true);
        }
        IEnumerator LeaveIsolation()
        {
            if(isolated.IsValid()&&isolated.isLoaded){SceneManager.SetActiveScene(home);foreach(var root in isolated.GetRootGameObjects())SceneManager.MoveGameObjectToScene(root,home);var unload=SceneManager.UnloadSceneAsync(isolated);while(unload!=null&&!unload.isDone)yield return null;}
            isolated=default;if(panel&&uiParent)panel.transform.SetParent(uiParent,true);if(s)s.enabled=oldEnabled;if(physics)physics.enabled=true;
        }
        void Restore()
        {
            if(restored||!s)return;restored=true;ResetBench();s.progress=original;s.bestHeight=oldBest;
            if(originalDesign?.saved==true)s.RestoreDesign(originalDesign);s.ReloadFlightReports();Time.timeScale=oldScale;Time.fixedDeltaTime=oldStep;s.enabled=oldEnabled;
        }
        void OnDestroy(){Restore();}
    }
}
#endif
