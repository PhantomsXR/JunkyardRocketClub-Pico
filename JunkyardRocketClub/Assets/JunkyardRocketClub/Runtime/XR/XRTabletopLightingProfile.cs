using UnityEngine;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR/Tabletop Lighting")]
    public sealed class XRTabletopLightingProfile:ScriptableObject
    {
        [Header("主光 · 柔和日光")]
        public Color keyColor=new Color(1,.95f,.86f);
        [Range(0,3)]public float keyIntensity=1.35f;
        public Vector3 keyEuler=new Vector3(45,-38,0);
        [Range(0,1)]public float shadowStrength=.76f;
        [Header("局部层次 · 保持草地亮部和天空补光")]
        [Range(0,1)]public float grassShadowInfluence=.58f;
        [Range(0,1)]public float propOcclusion=.82f;
        [Range(0,1)]public float treeBaseShade=.42f;
        [Header("烘焙地面接触遮蔽 · 红通道树根/墙脚，绿通道树冠")]
        public Texture2D contactShade;
        public Vector4 contactRect=new Vector4(-.8f,-.7f,1.6f,1.4f);
        [Range(0,.6f)]public float contactStrength=.34f,canopyShade=.18f;
        public void ApplyContactFrame(XRAssemblySceneLayout layout)
        {
            Shader.SetGlobalTexture("_JRCContactShade",contactShade?contactShade:Texture2D.blackTexture);
            Shader.SetGlobalMatrix("_JRCContactW2L",layout.diorama.Root.worldToLocalMatrix);
            Shader.SetGlobalVector("_JRCContactRect",contactRect);
            Shader.SetGlobalVector("_JRCContactStrength",contactShade?new Vector4(contactStrength,canopyShade,0,0):Vector4.zero);
        }
        [Header("天空 / 水平面 / 地面补光")]
        public Color sky=new Color(.43f,.52f,.60f),equator=new Color(.31f,.38f,.37f),ground=new Color(.18f,.20f,.16f);
        public Color fillColor=new Color(.80f,.90f,1);
        [Range(0,.5f)]public float fillIntensity=.14f;
        [Header("离线烘焙反射 · 运行时不捕获")]
        public Cubemap assemblyReflection,parkReflection;
        [Range(0,2)]public float assemblyIntensity=.78f,parkIntensity=.65f;
        [Header("仅 MR 使用的渲染配置")]
        public UniversalRenderPipelineAsset pipeline;
        public void Apply(XRAssemblySceneLayout layout)
        {
            ApplyContactFrame(layout);
            if(layout.backdropMaterial)RenderSettings.skybox=layout.backdropMaterial;
            if(layout.keyLight)
            {
                var light=layout.keyLight;light.enabled=true;light.type=LightType.Directional;light.color=keyColor;light.intensity=keyIntensity;light.transform.rotation=Quaternion.Euler(keyEuler);
                light.shadows=LightShadows.Soft;light.shadowStrength=shadowStrength;light.shadowBias=.035f;light.shadowNormalBias=.025f;light.shadowNearPlane=.02f;RenderSettings.sun=light;
            }
            if(layout.fillLight)
            {var light=layout.fillLight;light.enabled=true;light.type=LightType.Directional;light.color=fillColor;light.intensity=fillIntensity;light.transform.rotation=Quaternion.Euler(72,142,0);light.shadows=LightShadows.None;}
            var boot=Object.FindAnyObjectByType<WorkshopBoot>();
            if(boot&&boot.environmentInstance)foreach(var light in boot.environmentInstance.GetComponentsInChildren<Light>(true))if(light!=layout.keyLight&&light!=layout.fillLight)light.enabled=false;
            foreach(var renderer in layout.GetComponentsInChildren<Renderer>(true))
                if(renderer.sharedMaterials.Any(m=>m&&(m.shader.name=="JRC/XR/Meadow Surface"||m.shader.name=="JRC/XR/Interactive Meadow"||m.shader.name=="JRC/XR/Fluffy Groundcover"||m.shader.name=="JRC/XR/Sparse Ground Grass")))renderer.receiveShadows=true;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=sky;RenderSettings.ambientEquatorColor=equator;RenderSettings.ambientGroundColor=ground;RenderSettings.ambientIntensity=1;RenderSettings.fog=false;
            RenderSettings.reflectionIntensity=assemblyIntensity;RenderSettings.reflectionBounces=1;
            if(assemblyReflection){RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;RenderSettings.customReflectionTexture=assemblyReflection;}
        }
        public static void ConfigureProbe(ReflectionProbe probe,Cubemap texture,float intensity,int priority)
        {
            probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=texture;probe.intensity=intensity;probe.importance=priority;
            // Exterior tabletop: avoid projecting an imaginary enclosing room.
            probe.boxProjection=false;probe.blendDistance=.15f;probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;probe.resolution=128;
        }
        public static void PlaceProbes(XRAssemblySceneLayout layout,ReflectionProbe assembly,ReflectionProbe park)
        {
            var frame=layout.playSpaceAnchor;assembly.transform.SetParent(frame,false);assembly.transform.localPosition=frame.InverseTransformPoint(layout.assemblyAnchor.position)+new Vector3(.24f,.20f,-.08f);assembly.size=new Vector3(1.45f,1.25f,.90f);
            park.transform.SetParent(frame,false);park.transform.position=layout.diorama.Root.TransformPoint(new Vector3(0,.16f,0));float scale=layout.LandscapeDisplayScale;park.size=new Vector3(2.7f,1.8f,2.25f)*scale;
        }
    }
}
