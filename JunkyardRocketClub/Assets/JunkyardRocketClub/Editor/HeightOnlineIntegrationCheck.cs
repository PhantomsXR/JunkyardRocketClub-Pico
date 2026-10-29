#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Leaderboards;
using UnityEditor;
using UnityEngine;
using JunkyardRocketClub.Verification;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightOnlineIntegrationCheck
    {
        [Serializable] sealed class Results {public bool passed;public string failure,scope="Real UGS development; Unity Editor macOS; no Player build";public List<string> checks=new List<string>();public List<HeightDevelopmentVerifier.Evidence> simulations=new List<HeightDevelopmentVerifier.Evidence>();}
        [Serializable] sealed class Read {public int period,range;}
        [Serializable] sealed class Flight {public string flightId;}
        static Results result;static HeightOnlineRankingSource source;
        static HeightOnlineIntegrationCheck(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.OnlineIntegration",false)){SessionState.SetBool("JRC.OnlineIntegration",false);EditorApplication.delayCall+=Run;}};}
        [MenuItem("Junkyard Rocket Club/Online Rankings/Validate real cloud pipeline (no build)")]
        public static async void Run()
        {
            if(!EditorApplication.isPlaying)
            {HeightWorkshopEditor.Open();SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.OnlineIntegration",true);EditorApplication.isPlaying=true;return;}
            result=new Results();string originalProfile=null;
            try
            {
                for(int i=0;i<120&&(!UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.progress?.data.tutorialSkipped??true);i++)await Task.Delay(30);
                source=NewSource();await source.EnsureReadyAsync();originalProfile=AuthenticationService.Instance.Profile;source.Dispose();
                string suffix=Guid.NewGuid().ToString("N").Substring(0,8),profileA="jrcqa-a-"+suffix,profileB="jrcqa-b-"+suffix;
                await Switch(profileA);string playerA=source.PlayerId;
                var page=await source.CallAsync<HeightRankingPage>("read",new Read());Check(page.challenge!=null&&page.state==HeightRankingState.Ready,"Authenticated player reads real weekly challenge");
                var design=page.challenge.referenceDesign.Copy();string flightA=Guid.NewGuid().ToString("N");
                var report=new FlightReport{flightId=flightA,design=design,physicsVersion=FlightReport.CurrentPhysicsVersion,peak=99999};
                var ticket=await source.PrepareAsync(report,page.challenge,HeightRankingPeriod.Weekly);
                var duplicate=await source.PrepareAsync(report,page.challenge,HeightRankingPeriod.Weekly);Check(ticket.runId==duplicate.runId&&ticket.inputHash==duplicate.inputHash,"Duplicate prepare returns the same immutable ticket");
                var altered=design.Copy();altered.preparedPressure=49;await Rejects(()=>source.PrepareAsync(new FlightReport{flightId=Guid.NewGuid().ToString("N"),design=altered},page.challenge,HeightRankingPeriod.Weekly),"Server rejects excess pressure");
                altered=design.Copy();altered.fill=.5f;await Rejects(()=>source.PrepareAsync(new FlightReport{flightId=flightA,design=altered},page.challenge,HeightRankingPeriod.Weekly),"Existing ticket rejects a substituted blueprint");
                await Rejects(()=>LeaderboardsService.Instance.AddPlayerScoreAsync(page.challenge.id,999999),"Direct client score writes are forbidden");
                await Rejects(()=>CloudCodeService.Instance.CallEndpointAsync<object>("HeightVerification",new Dictionary<string,object>{{"op","claim"},{"payload","{}"}}),"Players cannot call trusted verification endpoint");
                await source.SubmitAsync(flightA);await source.SubmitAsync(flightA);Check(source.TryGetReceipt(flightA,out var pending)&&pending.state==HeightRankingReceiptState.Pending,"Duplicate submit remains one pending run");source.Dispose();
                var trusted=new HeightVerificationClient();var config=JsonUtility.FromJson<HeightVerifierCapabilities>(File.ReadAllText("../Backend/leaderboards/development.json"));
                var probe=new HeightVerifierRequest{runId=ticket.runId,leaseId=Guid.NewGuid().ToString("N"),capabilities=config};
                var leased=await trusted.Call<HeightVerificationJob>("claim",probe);Check(leased.runId==ticket.runId&&leased.status=="pending","Real Cloud Save queue grants the frozen job to a matching worker");
                var renewed=await trusted.Call<HeightVerificationJob>("renew",probe);Check(DateTime.Parse(renewed.leaseUntil)>=DateTime.Parse(leased.leaseUntil),"Real worker heartbeat renews the active lease");
                var released=await trusted.Call<HeightVerificationJob>("release",probe);Check(released.status=="pending"&&DateTime.Parse(released.leaseUntil).ToUniversalTime()<DateTime.UtcNow,"Transient release preserves a recoverable pending task");
                var backoff=await trusted.Call<HeightVerificationJob>("claim",new HeightVerifierRequest{runId=ticket.runId,leaseId=Guid.NewGuid().ToString("N"),capabilities=config});Check(string.IsNullOrEmpty(backoff.runId),"Real queue respects retry backoff instead of immediately hot-looping");
                var status=await trusted.Call<HeightVerificationJob>("status",probe);Check(status.inputHash==ticket.inputHash&&status.status=="pending","Restart status endpoint returns the immutable original input");
                await Task.Delay(4500);
                await Switch(profileB);Check(source.PlayerId!=playerA,"A second real UGS identity is isolated");
                await Rejects(()=>source.CallAsync<HeightRankingReceipt>("receipt",new Flight{flightId=flightA}),"Another player cannot read a private run receipt");
                string flightB=Guid.NewGuid().ToString("N");var second=await source.PrepareAsync(new FlightReport{flightId=flightB,design=design.Copy()},page.challenge,HeightRankingPeriod.Weekly);await source.SubmitAsync(flightB);source.Dispose();
                for(int i=0;i<2;i++){var verified=await HeightDevelopmentVerifier.VerifyNext(i==0?ticket.runId:second.runId);Check(verified!=null&&verified.status=="verified","Trusted worker completes real queued run "+(i+1));result.simulations.Add(verified);Save();}
                await Switch(profileA);var receiptA=await source.CallAsync<HeightRankingReceipt>("receipt",new Flight{flightId=flightA});
                Check(receiptA.state==HeightRankingReceiptState.Verified&&receiptA.height<10000&&receiptA.height>=0,"Canonical height comes from Unity re-simulation, ignoring forged local peak");
                var board=await source.CallAsync<HeightRankingPage>("read",new Read());Check(board.self!=null&&board.self.verified,"Verified self entry is readable");
                // Lookup by frozen work and both trusted receipts, not invented fixture competitors.
                await Switch(profileB);var receiptB=await source.CallAsync<HeightRankingReceipt>("receipt",new Flight{flightId=flightB});
                Check(receiptA.height==receiptB.height&&receiptA.rank==receiptB.rank,"Equal canonical decimetres share competition rank");
                var all=await source.CallAsync<HeightRankingPage>("read",new Read{period=1});Check(all.self!=null&&all.self.height==receiptB.height,"Weekly verification also updates the fixed-rule all-time record");
                var reRead=await source.CallAsync<HeightRankingReceipt>("submit",new Flight{flightId=flightB});Check(reRead.state==HeightRankingReceiptState.Verified,"Terminal verified receipt is idempotent");
                source.Dispose();var auth=AuthenticationService.Instance;string linkedPlayer=auth.PlayerId,receiver="jrcqa-link-"+suffix;
                auth.SignOut();auth.SwitchProfile(receiver);var code=await auth.GenerateSignInCodeAsync("JRC test device");
                auth.SwitchProfile(profileB);await auth.SignInAnonymouslyAsync();var device=await auth.GetSignInCodeInfoAsync(code.SignInCode);
                Check(device.Identifier=="JRC test device","Original device can inspect receiving device before authorizing");
                await auth.ConfirmCodeAsync(code.SignInCode);auth.SignOut();auth.SwitchProfile(receiver);await auth.SignInWithCodeAsync();
                Check(auth.IsSignedIn&&auth.PlayerId==linkedPlayer,"Code-Link signs a second SDK profile into the same real player identity");
                source=NewSource();await source.EnsureReadyAsync();var linkedPage=await source.CallAsync<HeightRankingPage>("read",new Read{period=1});
                Check(linkedPage.self!=null&&linkedPage.self.playerId==linkedPlayer,"Linked identity reads the same verified leaderboard record");
                result.passed=true;
            }
            catch(Exception e){result.failure=e.GetType().Name+": "+e.Message+"\n"+e.StackTrace;Debug.LogError("ONLINE INTEGRATION FAILED "+result.failure);}
            finally
            {
                source?.Dispose();
                if(originalProfile!=null){try{AuthenticationService.Instance.SignOut();AuthenticationService.Instance.SwitchProfile(originalProfile);await AuthenticationService.Instance.SignInAnonymouslyAsync();}catch(Exception e){result.passed=false;result.failure="Profile restore failed: "+e.GetType().Name;}}
                Save();Debug.Log("ONLINE INTEGRATION DONE passed="+result.passed+" checks="+result.checks.Count);EditorApplication.isPlaying=false;
            }
        }
        static HeightOnlineRankingSource NewSource()=>new HeightOnlineRankingSource(JsonUtility.FromJson<HeightOnlineRankingSettings>(Resources.Load<TextAsset>("HeightOnlineRankings").text));
        static async Task Switch(string profile){source?.Dispose();AuthenticationService.Instance.SignOut();AuthenticationService.Instance.SwitchProfile(profile);source=NewSource();await source.EnsureReadyAsync();}
        static void Check(bool yes,string description){if(!yes)throw new InvalidOperationException(description);result.checks.Add(description);Save();}
        static async Task Rejects(Func<Task> action,string description){bool rejected=false;try{await action();}catch(Unity.Services.Core.RequestFailedException){rejected=true;}Check(rejected,description);}
        static void Save(){Directory.CreateDirectory("../Design/LeaderboardV27");File.WriteAllText("../Design/LeaderboardV27/integration.json",JsonUtility.ToJson(result,true));}
    }
}
#endif
