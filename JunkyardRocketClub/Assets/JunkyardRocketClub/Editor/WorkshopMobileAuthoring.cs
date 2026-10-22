using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopMobileAuthoring
    {
        const string Root="Assets/JunkyardRocketClub/";
        [MenuItem("Junkyard Rocket Club/Mobile/Prepare Assets")]
        public static void PrepareAssets()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before preparing phone assets.");
            WorkshopP0Tools.BakeFonts();AssetDatabase.Refresh();var assets=AssetDatabase.LoadAssetAtPath<WorkshopAssets>(Root+"Data/WorkshopAssets.asset");
            assets.mobileUI=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Root+"UI/WorkshopMobile.uxml");assets.mobileStyles=AssetDatabase.LoadAssetAtPath<StyleSheet>(Root+"UI/WorkshopMobile.uss");
            string path=Root+"UI/PhonePanelSettings.asset";var panel=AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if(!panel){panel=ScriptableObject.CreateInstance<PanelSettings>();AssetDatabase.CreateAsset(panel,path);}
            panel.renderMode=PanelRenderMode.ScreenSpaceOverlay;panel.scaleMode=PanelScaleMode.ScaleWithScreenSize;panel.referenceResolution=new Vector2Int(960,540);panel.screenMatchMode=PanelScreenMatchMode.MatchWidthOrHeight;panel.match=.5f;panel.clearColor=false;
            assets.mobilePanel=panel;EditorUtility.SetDirty(panel);
            const string pipelinePath="Assets/Settings/Phone_RPAsset.asset";
            if(!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath))
                if(!AssetDatabase.CopyAsset("Assets/Settings/Mobile_RPAsset.asset",pipelinePath))throw new InvalidOperationException("Cannot copy the mobile render pipeline.");
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            pipeline.renderScale=.85f;pipeline.msaaSampleCount=2;pipeline.supportsHDR=false;pipeline.supportsCameraOpaqueTexture=true;pipeline.supportsCameraDepthTexture=true;pipeline.shadowDistance=18;
            var serialized=new SerializedObject(pipeline);serialized.FindProperty("m_MainLightShadowsSupported").boolValue=true;serialized.FindProperty("m_MainLightShadowmapResolution").intValue=1024;serialized.ApplyModifiedPropertiesWithoutUndo();
            assets.phonePipeline=pipeline;EditorUtility.SetDirty(pipeline);EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
            Debug.Log("Phone UI and phone-only URP assets prepared; Quest pipeline unchanged.");
        }
        [MenuItem("Junkyard Rocket Club/Mobile/Touch Preview (next Play)")]
        public static void TogglePreview(){EditorPrefs.SetBool(WorkshopPlatform.PreviewKey,!EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));}
        [MenuItem("Junkyard Rocket Club/Mobile/Touch Preview (next Play)",true)]
        public static bool PreviewChecked(){Menu.SetChecked("Junkyard Rocket Club/Mobile/Touch Preview (next Play)",EditorPrefs.GetBool(WorkshopPlatform.PreviewKey,false));return !EditorApplication.isPlaying;}
    }
}
