#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using JunkyardRocketClub.Multiplayer;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad]public static class HeightPhysicsNetworkValidation
    {
        [Serializable]sealed class Report
        {public bool passed,playerBuild=false,nativeClicksTested=false;public string scope="One Editor, four actual TLS peers, programmatic room actions and live workshop presentation",failure;public List<string> checks=new List<string>(),errors=new List<string>();}
        static Report report;
        static HeightPhysicsNetworkValidation(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.Physics.Network",false)){SessionState.SetBool("JRC.Physics.Network",false);EditorApplication.delayCall+=Run;}};}
        public static void Start()
        {if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.Physics.Network",true);EditorApplication.isPlaying=true;}
        static async Task Until(Func<bool> f,string name,float seconds=30)
        {double end=EditorApplication.timeSinceStartup+seconds;while(!f()){if(EditorApplication.timeSinceStartup>end)throw new TimeoutException(name);await Task.Yield();}}
        static void Check(bool f,string name){if(!f)throw new InvalidOperationException(name);report.checks.Add(name);}
        static void Log(string text,string stack,LogType type){if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)report.errors.Add(text);}
        static async void Run()
        {
            report=new Report();Application.logMessageReceived+=Log;WorkshopSession s=null;ClubProgress original=null;SavedDesign design=null;string fixtureJson=null;var guests=new List<HeightLanSession>();
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.Friends!=null,"Boot");s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();var club=s.heightWorkshop;
                original=s.progress;design=s.CaptureDesign();s.progress=new ClubProgress(Path.Combine(Application.temporaryCachePath,"physics-wire-"+Guid.NewGuid().ToString("N")+".json"),true);s.progress.data.owned=s.shop.catalog.Select(p=>p.id).ToList();s.progress.data.tutorialSkipped=true;s.progress.data.waterRocketHelpIntroduced=true;s.ClearAssembly();s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));fixtureJson=JsonUtility.ToJson(s.progress.data);
                await club.Friends.Enter(true,null,"共同物理验证");var host=club.Friends.Network;var invite=new Uri(host.Invite);
                for(int i=0;i<3;i++)
                {
                    var guest=new GameObject("Shared physics TLS guest "+i).AddComponent<HeightLanSession>();guests.Add(guest);guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/')),"玩家"+(i+2));await Until(()=>guest.Connected,"Welcome");await guest.SendCommand("confirm");await Until(()=>!guest.CommandPending,"Confirmed");
                }
                Check(host.State.members.Count==4&&host.State.members.Where(m=>m.id!=host.ClientId).All(m=>m.confirmed),"Four authenticated peers accept the common physics/rules signature");
                await host.SendCommand("start");
                for(int round=1;round<=3;round++)
                {
                    int expected=round;await Until(()=>club.Friends.Editing&&host.State.round==expected&&guests.All(g=>g.State.phase==HeightMatchPhase.Building&&g.State.round==expected),"Building");
                    await club.Friends.Submit();for(int i=0;i<guests.Count;i++){var input=HeightMatchRules.Starter(s.shop.catalog);input.fill=.4f+i*.05f;await guests[i].SendCommand("submit",input);}
                    await Until(()=>host.State.phase==HeightMatchPhase.Flying&&guests.All(g=>g.State.phase==HeightMatchPhase.Flying),"Flying");
                    Check(host.Replays.Count==4&&guests.All(g=>g.Replays.Count==4),"Round "+round+" transfers four full authority trajectories");
                    foreach(var replay in host.Replays)
                    {
                        var hash=HeightMatchRules.Hash(Convert.ToBase64String(HeightMatchReplayCodec.Encode(replay.Value)));
                        Check(guests.All(g=>HeightMatchRules.Hash(Convert.ToBase64String(HeightMatchReplayCodec.Encode(g.Replays[replay.Key])))==hash),"Round "+round+" all peers agree on poses, wind response, liquid and score for "+replay.Key);
                    }
                    await Until(()=>GameObject.Find("Friend spectator camera")!=null,"Live spectator");Check(GameObject.Find("Friend flight · presentation only")!=null,"Round "+round+" uses the actual workshop replay presentation");
                    var endPhase=round==3?HeightMatchPhase.Complete:HeightMatchPhase.Results;await Until(()=>host.State.phase==endPhase&&guests.All(g=>g.State.phase==endPhase),"Results");
                    Check(guests.All(g=>g.State.members.All(m=>m.totalPoints==host.State.members.First(h=>h.id==m.id).totalPoints)),"Round "+round+" all confirmed totals agree");
                    if(round<3){await host.SendCommand("next");foreach(var guest in guests)await guest.SendCommand("next");}
                }
                club.Friends.Leave();Check(!club.Friends.Active&&s.CanEdit&&JsonUtility.ToJson(s.progress.data)==fixtureJson,"Leave restores solo editing and its untouched progress");
            }
            catch(Exception e){report.failure=e.ToString();}
            finally
            {
                foreach(var guest in guests){guest.Dispose();if(guest)UnityEngine.Object.Destroy(guest.gameObject);}if(s?.heightWorkshop?.Friends?.Active==true)s.heightWorkshop.Friends.Leave();
                if(s&&original!=null){s.ClearAssembly();s.phase=SessionPhase.Build;s.progress=original;if(design?.saved==true)s.RestoreDesign(design);s.ResetDesignHistory();}
                Application.logMessageReceived-=Log;report.passed=string.IsNullOrEmpty(report.failure)&&report.errors.Count==0;var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MultiplayerV36"));Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"four-peer-network.json"),JsonUtility.ToJson(report,true));
                SessionState.SetBool("JRC.TutorialFixtureBoot",false);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",false);Debug.Log("SHARED PHYSICS NETWORK passed="+report.passed+" checks="+report.checks.Count+" failure="+report.failure);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
