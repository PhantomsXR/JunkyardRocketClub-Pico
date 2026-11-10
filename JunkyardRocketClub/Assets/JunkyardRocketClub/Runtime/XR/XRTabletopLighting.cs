using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Baked cubemaps follow the placed content. No runtime six-camera capture,
    // UI/hand reflections, reflection recaptures or realtime-GI updates.
    public sealed class XRTabletopLighting:MonoBehaviour
    {
        XRAssemblySceneLayout layout;XRTabletopLightingProfile profile;ReflectionProbe assemblyProbe,parkProbe;
        RenderPipelineAsset previousPipeline;Texture previousReflection,previousContact;Vector4 previousContactStrength,previousContactRect;Matrix4x4 previousContactMatrix;DefaultReflectionMode previousMode;bool initialized;int revision=-1;
        public ReflectionProbe AssemblyProbe=>assemblyProbe;
        public ReflectionProbe ParkProbe=>parkProbe;
        public void Configure(XRAssemblySceneLayout owner,XRTabletopLightingProfile style)
        {
            if(!initialized){previousPipeline=QualitySettings.renderPipeline;previousReflection=RenderSettings.customReflectionTexture;previousMode=RenderSettings.defaultReflectionMode;previousContact=Shader.GetGlobalTexture("_JRCContactShade");previousContactStrength=Shader.GetGlobalVector("_JRCContactStrength");previousContactRect=Shader.GetGlobalVector("_JRCContactRect");previousContactMatrix=Shader.GetGlobalMatrix("_JRCContactW2L");initialized=true;}
            layout=owner;profile=style;var preview=layout.playSpaceAnchor.Find("Authored lighting · baked reflections");if(preview)preview.gameObject.SetActive(false);if(profile.pipeline)QualitySettings.renderPipeline=profile.pipeline;profile.Apply(layout);
            if(!assemblyProbe){assemblyProbe=new GameObject("Assembly · baked PBR reflection").AddComponent<ReflectionProbe>();parkProbe=new GameObject("Park · baked PBR reflection").AddComponent<ReflectionProbe>();}
            XRTabletopLightingProfile.ConfigureProbe(assemblyProbe,profile.assemblyReflection,profile.assemblyIntensity,20);XRTabletopLightingProfile.ConfigureProbe(parkProbe,profile.parkReflection,profile.parkIntensity,10);
            XRTabletopLightingProfile.PlaceProbes(layout,assemblyProbe,parkProbe);
        }
        void LateUpdate()
        {
            if(!layout||!assemblyProbe)return;profile.ApplyContactFrame(layout);var arena=layout.GetComponent<XRSharedArenaLayout>();int current=arena?arena.DimensionRevision:0;
            if(current!=revision){revision=current;XRTabletopLightingProfile.PlaceProbes(layout,assemblyProbe,parkProbe);}
        }
        void OnDestroy()
        {
            if(profile&&Shader.GetGlobalTexture("_JRCContactShade")==profile.contactShade){Shader.SetGlobalTexture("_JRCContactShade",previousContact?previousContact:Texture2D.blackTexture);Shader.SetGlobalVector("_JRCContactStrength",previousContactStrength);Shader.SetGlobalVector("_JRCContactRect",previousContactRect);Shader.SetGlobalMatrix("_JRCContactW2L",previousContactMatrix);}
            if(initialized&&profile&&QualitySettings.renderPipeline==profile.pipeline)QualitySettings.renderPipeline=previousPipeline;
            if(profile&&RenderSettings.customReflectionTexture==profile.assemblyReflection){RenderSettings.customReflectionTexture=previousReflection;RenderSettings.defaultReflectionMode=previousMode;}
            if(assemblyProbe)Destroy(assemblyProbe.gameObject);if(parkProbe)Destroy(parkProbe.gameObject);
        }
    }
}
