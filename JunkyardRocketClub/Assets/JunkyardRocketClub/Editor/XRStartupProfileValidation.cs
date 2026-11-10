#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [MenuItem("Junkyard Rocket Club/XR Hologram/Profile staged tabletop startup (no build)")]
        public static void ProfileTabletopStartup()=>ProfileTabletopStartup("menu");
        static void ProfileTabletopStartup(string id)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before profiling startup.");
            foreach(var flag in FreePlayValidationFlags)SessionState.SetBool(flag,false);
            SessionState.SetBool("JRC.XR.StartupProfileOnly",true);ValidateDedicatedUI(id);
        }
        [Serializable]sealed class StartupStage{public string name;public double milliseconds;}
        [Serializable]sealed class StartupProfile{public bool ready,sharedFont;public int hiddenCatalogCards;public double totalInitializationCpuMs,largestStageMs,averageFrameMs,maxFrameMs;public StartupStage[] stages;}
        static async Task VerifyStartupProfile(WorkshopSession s,Action<bool,string> check)
        {
            var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();await Until(()=>boot.Ready,"Staged startup did not complete",10);
            var stages=boot.InitializationMilliseconds.Select(p=>new StartupStage{name=p.Key,milliseconds=p.Value}).ToArray();
            check(stages.Length>=6&&boot.Ready&&boot.xrAssemblyLayout.gameObject.activeInHierarchy,"MR startup yields across measured stages before revealing the completed tabletop");
            check(s.DedicatedTabletop&&s.shop.DisplayCount==0&&s.Tabletop.RuntimeFont==ClubLocaleFonts.TMP,"MR startup skips hidden legacy catalogue cards and reuses the existing CJK font atlas");
            var supplies=s.GetComponentsInChildren<WorkshopLiquidContainer>(true);
            check(supplies.Length>0&&supplies.All(c=>c.GetComponentsInChildren<Renderer>(true).Any(r=>r.enabled&&!r.forceRenderingOff)),"Staged initialization restores docked liquid visuals while the legacy environment remains hidden");
            var frames=new float[90];for(int i=0;i<frames.Length;i++){await Frames(1);frames[i]=Time.unscaledDeltaTime*1000;}
            var report=new StartupProfile{ready=boot.Ready,sharedFont=s.Tabletop.RuntimeFont==ClubLocaleFonts.TMP,hiddenCatalogCards=s.shop.DisplayCount,totalInitializationCpuMs=stages.Sum(p=>p.milliseconds),largestStageMs=stages.Max(p=>p.milliseconds),averageFrameMs=frames.Average(),maxFrameMs=frames.Max(),stages=stages};
            var path=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRStartupPerformance"));Directory.CreateDirectory(path);File.WriteAllText(Path.Combine(path,"profile.json"),JsonUtility.ToJson(report,true));
        }
    }
}
#endif
