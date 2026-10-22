#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub.Editor
{
    public static class WorkshopEditorPolish
    {
        [MenuItem("Junkyard Rocket Club/Apply Editor presentation")]
        public static void Apply()
        {
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            pipeline.supportsHDR=true;pipeline.msaaSampleCount=4;pipeline.renderScale=1;
            pipeline.supportsCameraDepthTexture=true;pipeline.supportsCameraOpaqueTexture=true;
            var data=new SerializedObject(pipeline);
            data.FindProperty("m_MainLightShadowsSupported").boolValue=true;
            data.FindProperty("m_MainLightShadowmapResolution").intValue=2048;
            data.FindProperty("m_ShadowDistance").floatValue=35;
            data.FindProperty("m_ShadowCascadeCount").intValue=2;
            data.FindProperty("m_Cascade2Split").floatValue=.23f;
            data.FindProperty("m_ShadowDepthBias").floatValue=.3f;
            data.FindProperty("m_ShadowNormalBias").floatValue=.25f;
            data.FindProperty("m_SoftShadowsSupported").boolValue=true;
            data.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.renderPipeline=pipeline;
            EditorUtility.SetDirty(pipeline);
            WorkshopFontBuilder.Bake();
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
