#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using System.Threading;
using JunkyardRocketClub.Verification;
namespace JunkyardRocketClub.Editor
{
    public static class HeightDevelopmentVerifier
    {
        [Serializable] public sealed class Evidence
        {public string runId,inputHash,status,reason;public int score;public float[] peaks;public float spread;}
        [MenuItem("Junkyard Rocket Club/Online Rankings/Verify next development run (no build)")]
        public static async void Next()
        {
            try{var evidence=await VerifyNext();Debug.Log("ONLINE VERIFIER "+(evidence==null?"queue empty":evidence.status+" score="+evidence.score));}
            catch(Exception e){Debug.LogError("ONLINE VERIFIER "+e.GetType().Name+": "+e.Message);}
        }
        public static async Task<Evidence> VerifyNext(string targetRunId=null)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode before running the development verifier");
            var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();
            if(!s||!s.CanEdit||s.heightWorkshop.Rankings.Participating)throw new InvalidOperationException("Return to an idle free workshop before verification");
            var world=HeightVerificationWorld.Capture(s);
            using var cancellation=CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
            void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)cancellation.Cancel();}
            EditorApplication.playModeStateChanged+=Changed;
            try
            {
                var versions=new HeightVerifierCapabilities{physicsVersion=FlightReport.CurrentPhysicsVersion,catalogHash=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightParts").text),rulesHash=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightCareerRules").text),environmentHash=world.revision};
                var journal=new HeightVerificationJournal(Path.GetFullPath("../.local/leaderboard/worker-development/checkpoint.json"));
                var worker=new HeightVerificationWorker(new HeightVerificationClient(),new HeightVerificationSimulation(world,s.shop.catalog),journal,versions);
                var finished=await worker.RunOnce(cancellation.Token,targetRunId);
                if(finished==null)return null;
                var evidence=new Evidence{runId=finished.job.runId,inputHash=finished.job.inputHash,status=finished.job.status,peaks=finished.result?.peaks,spread=finished.result?.repeatSpread??0,score=finished.result?.score??0,reason=finished.job.reason};
                Directory.CreateDirectory("../Design/LeaderboardV26/Verification");File.WriteAllText("../Design/LeaderboardV26/Verification/"+evidence.runId+".json",JsonUtility.ToJson(evidence,true));
                return evidence;
            }
            finally{EditorApplication.playModeStateChanged-=Changed;UnityEngine.Object.Destroy(world);}
        }
    }
}
#endif
