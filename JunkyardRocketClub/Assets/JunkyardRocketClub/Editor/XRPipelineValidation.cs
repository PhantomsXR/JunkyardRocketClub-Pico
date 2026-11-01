#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRTabletopEditor
    {
        const string PipelineKey="JRC.XR.AcceptancePipeline";
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Validate all (no build)")]
        public static void ValidateAll()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||running)return;
            SessionState.SetString(PipelineKey,"loop");SessionState.SetBool("JRC.XR.SoloOnly",false);Validate();
        }
        static void CompletePipelineStage(string stage,bool passed)
        {
            if(SessionState.GetString(PipelineKey,"")!=stage)return;
            if(!passed){SessionState.SetString(PipelineKey,"failed");WritePipelineResult(new Report{stage="Finished",passed=false,failure=stage+" validation failed; see its acceptance report"});return;}
            if(stage=="loop"){SessionState.SetString(PipelineKey,"simulator-next");return;}
            SessionState.SetString(PipelineKey,"done");var result=new Report{stage="Finished",passed=true};result.checks.Add("Full single-player and multiplayer loop passed");result.checks.Add("Official XRI simulator passed");result.checks.Add("No player build requested or executed");WritePipelineResult(result);
        }
        static void AdvancePipeline()
        {
            string stage=SessionState.GetString(PipelineKey,"");
            if(stage!="simulator-next")return;
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||running)return;
            try
            {
                SessionState.SetString(PipelineKey,"simulator");ValidateSimulator();
            }
            catch(Exception e){SessionState.SetString(PipelineKey,"failed");WritePipelineResult(new Report{stage="Finished",failure=e.ToString(),passed=false});Debug.LogException(e);}
        }
        static void WritePipelineResult(Report result)
        {
            var directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletop/UnityValidation"));Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"pipeline-acceptance.json"),JsonUtility.ToJson(result,true));
        }
    }
}
#endif
