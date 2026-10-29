#if UNITY_EDITOR
using System;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightOnlineRankingEditor
    {
        static HeightOnlineRankingEditor(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.OnlineCheck",false)){SessionState.SetBool("JRC.OnlineCheck",false);EditorApplication.delayCall+=CheckConnection;}};}
        [MenuItem("Junkyard Rocket Club/Online Rankings/Check development connection (no build)")]
        public static async void CheckConnection()
        {
            if(!EditorApplication.isPlaying){HeightWorkshopEditor.Open();SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.OnlineCheck",true);EditorApplication.isPlaying=true;return;}
            var folder=Path.GetFullPath("../Design/LeaderboardV26");Directory.CreateDirectory(folder);
            try
            {
                var settings=JsonUtility.FromJson<HeightOnlineRankingSettings>(Resources.Load<TextAsset>("HeightOnlineRankings").text);
                using(var source=new HeightOnlineRankingSource(settings))
                {
                    await source.EnsureReadyAsync();
                    var page=await source.CallAsync<HeightRankingPage>("read",new Request());
                    File.WriteAllText(Path.Combine(folder,"connection.json"),JsonUtility.ToJson(page,true));
                    Debug.Log("ONLINE RANKING CONNECTED project="+Application.cloudProjectId+" environment="+settings.environment+" rows="+page.entries.Length);
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(folder,"connection-error.txt"),e.ToString());Debug.LogError("ONLINE RANKING connection failed: "+e.GetType().Name+" / "+e.Message);}
        }
        [Serializable] sealed class Request {public int period,range;}
    }
}
#endif
