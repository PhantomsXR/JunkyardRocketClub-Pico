#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string UIProfileArmed="JRC.XR.UIResponseProfile";
        [Serializable]sealed class UIResponseProfile{public bool passed,buildRun,headsetValidated;public int samples,idleRefreshes;public double refreshMeanMs,refreshAllocatedBytes;public string failure;}
        [InitializeOnLoadMethod]static void RegisterUIResponseProfile()
        {EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(UIProfileArmed,false)){SessionState.SetBool(UIProfileArmed,false);EditorApplication.delayCall+=RunUIResponseProfile;}};}
        static void ProfileXRUI(string id,string command)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before profiling UI.");
            SessionState.SetString(UIProfileArmed+".id",id);SessionState.SetString(UIProfileArmed+".command",command);SessionState.SetBool(UIProfileArmed,true);SessionState.SetBool("JRC.XR.PalmFixtureNext",true);SessionState.SetBool("JRC.XR.SimulateNext",false);SessionState.SetBool("JRC.TutorialFixtureBoot",true);SessionState.SetBool("JRC.WaterRocketHelpFixtureBoot",true);busy=true;EditorApplication.isPlaying=true;
        }
        static async void RunUIResponseProfile()
        {
            var result=new UIResponseProfile();string command=SessionState.GetString(UIProfileArmed+".command","profile-ui-response");
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.heightWorkshop?.UI!=null,"UI did not boot",15);await Frames(30);
                var ui=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>().heightWorkshop.UI;
                for(int i=0;i<8;i++)ui.Refresh();await Frames(5);
                result.samples=80;long allocated=GC.GetAllocatedBytesForCurrentThread();var time=System.Diagnostics.Stopwatch.StartNew();for(int i=0;i<result.samples;i++)ui.Refresh();time.Stop();result.refreshAllocatedBytes=(GC.GetAllocatedBytesForCurrentThread()-allocated)/(double)result.samples;result.refreshMeanMs=time.Elapsed.TotalMilliseconds/result.samples;
                int before=ui.FullRefreshCount;float until=Time.unscaledTime+2;await Until(()=>Time.unscaledTime>=until,"Idle sample did not complete",5);result.idleRefreshes=ui.FullRefreshCount-before;result.passed=true;
            }
            catch(Exception e){result.failure=e.ToString();}
            finally
            {
                string output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRMaterialSpatial/UnityUIResponse"));Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,command=="profile-ui-baseline"?"baseline.json":"optimized.json"),JsonUtility.ToJson(result,true));busy=false;Write(new Job{id=SessionState.GetString(UIProfileArmed+".id","menu"),command=command},result.passed,JsonUtility.ToJson(result));EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
