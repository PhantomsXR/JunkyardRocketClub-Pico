#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace JunkyardRocketClub.Editor
{
    [InitializeOnLoad] public static class HeightIPhoneEditor
    {
        static HeightIPhoneEditor()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("JRC.iPhoneValidation",false))
                {SessionState.SetBool("JRC.iPhoneValidation",false);EditorApplication.delayCall+=()=>new GameObject("iPhone adaptive layout validation").AddComponent<HeightIPhoneValidation>().Begin(WorkshopPhonePreview.SetSize);}
                if(state==PlayModeStateChange.EnteredEditMode){EditorPrefs.SetBool("JRC.iPhonePreview",false);WorkshopIOSDevice.EditorViewPoints=Vector2.zero;}
            };
        }
        [MenuItem("Junkyard Rocket Club/Validation/iPhone Duo layouts (no build)")]
        public static void Run()
        {
            if(EditorApplication.isPlaying)return;HeightWorkshopEditor.Open();EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,true);
            EditorPrefs.SetBool("JRC.iPhonePreview",true);WorkshopPhonePreview.SetSize(2034,1398);SessionState.SetBool("JRC.iPhoneValidation",true);EditorApplication.isPlaying=true;
        }
    }
}
#endif
