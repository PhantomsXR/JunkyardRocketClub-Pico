#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRTabletopEditor
    {
        [MenuItem("Junkyard Rocket Club/XR Tabletop/Validate native simulator (no build)")]
        public static void ValidateSimulator()
        {
            if(EditorApplication.isPlaying||running)return;
            SessionState.SetBool("JRC.XR.CheckSimulator",true);Play();
        }
        static async void RunSimulatorCheck()
        {
            var result=new Report{stage="Simulator"};
            Application.LogCallback log=(message,stack,type)=>{if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)result.errors.Add(message);};
            Application.logMessageReceived+=log;
            try
            {
                await Until(()=>UnityEngine.Object.FindAnyObjectByType<WorkshopSession>()?.Tabletop?.Spatial!=null,"Native simulator boot");await Frames(30);
                var s=UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();
                void Verify(bool ok,string message){if(!ok)throw new InvalidOperationException(message);result.checks.Add(message);}
                Verify(s.rig.Simulated&&!s.rig.desktop,"Official simulator drives the native rig rather than the desktop mouse bridge");
                Verify(UnityEngine.Object.FindAnyObjectByType<XRDeviceSimulator>(),"Official XRI Device Simulator prefab instantiated");
                Verify(InputSystem.devices.OfType<XRSimulatedController>().Count()==2&&InputSystem.devices.OfType<XRSimulatedHMD>().Count()==1,"Native simulated HMD and two controller devices are active");
                Verify(s.rig.NativeOrigin.GetComponentsInChildren<NearFarInteractor>().Count(i=>i.enabled)==2,"Both native near-far controller interactors remain enabled");
                Verify(s.rig.view.transform.position.y>1.3f&&s.rig.view.transform.position.y<2.1f,"Simulated eye height is appropriate for the standing workbench");
                Verify(!s.Tabletop.ToolsOpen&&!s.Tabletop.Console.Document.gameObject.activeInHierarchy,"Simulator starts in the embodied scene without a flat gameplay panel");
                folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletop/UnityValidation"));await Capture("07-native-simulator");
            }
            catch(Exception e){result.failure=e.ToString();}
            finally
            {
                Application.logMessageReceived-=log;result.stage="Finished";result.passed=result.failure==null&&result.errors.Count==0;
                var path=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRTabletop/UnityValidation/simulator-acceptance.json"));Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,JsonUtility.ToJson(result,true));Debug.Log("XR SIMULATOR passed="+result.passed+" "+result.failure);CompletePipelineStage("simulator",result.passed);EditorApplication.isPlaying=false;
            }
        }
    }
}
#endif
