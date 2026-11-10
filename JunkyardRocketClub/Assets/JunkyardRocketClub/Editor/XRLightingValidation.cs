#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyTabletopLighting(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var layout=s.Tabletop.Layout;var style=layout.lighting;var rig=layout.GetComponent<XRTabletopLighting>();
            check(style&&rig&&style.pipeline&&QualitySettings.renderPipeline==style.pipeline,"The MR scene selects its dedicated mobile forward lighting pipeline");
            check(style.pipeline.supportsMainLightShadows&&style.pipeline.shadowDistance<=4&&style.pipeline.mainLightShadowmapResolution==1024&&style.pipeline.shadowCascadeCount==1&&!style.pipeline.supportsAdditionalLightShadows,"Tabletop shadows use one short-range 1024 map and no additional-light shadow maps");
            var shadowLights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.isActiveAndEnabled&&l.shadows!=LightShadows.None&&l.intensity>0).ToArray();
            check(shadowLights.Length==1&&shadowLights[0]==layout.keyLight&&RenderSettings.sun==layout.keyLight,"Only the warm tabletop key casts realtime shadows");
            check(UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l=>l.isActiveAndEnabled&&l.intensity>0)==2,"Hidden legacy workshop lamps do not contribute to MR lighting");
            check(layout.GetComponentsInChildren<Renderer>(true).Where(r=>r.sharedMaterials.Any(m=>m&&(m.shader.name=="JRC/XR/Meadow Surface"||m.shader.name=="JRC/XR/Interactive Meadow"||m.shader.name=="JRC/XR/Fluffy Groundcover"||m.shader.name=="JRC/XR/Sparse Ground Grass"))).All(r=>r.receiveShadows),"Meadow ground, feathered border and grass renderers all receive tabletop shadows");
            check(layout.lightingPreview&&layout.previewReflection&&layout.previewReflection.transform.IsChildOf(layout.lightingPreview.transform),"The scene retains its serialized authored reflection-preview references");
            check(layout.fillLight.type==LightType.Directional&&layout.fillLight.intensity<=.2f&&layout.fillLight.shadows==LightShadows.None,"Cool fill is gentle, shadowless and independent of table placement distance");
            check(style.assemblyReflection&&style.parkReflection&&style.assemblyReflection.width==128&&style.parkReflection.width==128&&style.assemblyReflection.mipmapCount>=7&&style.parkReflection.mipmapCount>=7,"Both reflection maps are persisted, mip-filtered 128 cubemaps");
            check(RenderSettings.defaultReflectionMode==DefaultReflectionMode.Custom&&RenderSettings.customReflectionTexture==style.assemblyReflection,"Loose materials and flight models have the baked environment fallback");
            var probes=UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Where(p=>p.isActiveAndEnabled).ToArray();
            File.WriteAllText(Path.Combine(LightingOutput,"runtime-probes.txt"),string.Join("\n",probes.Select(p=>ParentPath(p.transform)+" mode="+p.mode+" texture="+p.customBakedTexture+" box="+p.boxProjection)));
            check(probes.Length==2&&probes.All(p=>p.mode==ReflectionProbeMode.Custom&&p.customBakedTexture&&!p.boxProjection),"Exactly two active baked probes cover the open tabletop without projecting an enclosing room");
            check(!layout.lightingPreview.activeInHierarchy&&!UnityEngine.Object.FindObjectsByType<WorkshopEnvironmentReflection>(FindObjectsSortMode.None).Any(),"Editor probes and runtime six-camera reflection capture are disabled for MR");
            check(!QualitySettings.realtimeReflectionProbes,"MR lighting does not enable realtime reflection capture globally");
            var camera=s.rig.view.GetUniversalAdditionalCameraData();check(camera.renderShadows,"The native XR camera renders the tabletop shadow map");
            foreach(var name in new[]{"JRC/XR/Meadow Surface","JRC/XR/Interactive Meadow","JRC/XR/Meadow Point Grass","JRC/XR/Sparse Ground Grass"})
            {
                var shader=Shader.Find(name);check(shader&&shader.isSupported&&!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),"Meadow lighting shader compiles: "+name);
            }
            var fluffy=AssetDatabase.LoadAssetAtPath<Material>(VegetationFolder+"/FluffyGroundcover.mat");
            check(fluffy&&fluffy.shader.name=="JRC/XR/Sparse Ground Grass"&&layout.GetComponent<XRMeadowField>().fluffyCover.receiveShadows,"Sparse grass receives the existing tabletop tree and building shadows");
            var meadow=layout.GetComponent<XRMeadowField>().style;
            var leaves=AssetDatabase.FindAssets("t:Material",new[]{VegetationFolder}).Select(g=>AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).Where(m=>m.shader.name=="Shader Graphs/Leaves").ToArray();
            check(leaves.Length>0&&leaves.All(m=>m.GetColor("_EmissionColor")==meadow.foliageLight&&Mathf.Approximately(m.GetFloat("_EmissionPower"),1.2f)&&Vector3.Distance((Vector4)m.GetColor("_Color"),(Vector4)Color.Lerp(meadow.foliageMid,meadow.foliageShade,style.treeBaseShade))<.001f),"Tree bases gain a deeper Meadow shade while the original bright canopy colour is preserved");
            var cedar=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Cedar.mat");
            check(Mathf.Approximately(cedar.GetFloat("_OcclusionStrength"),style.propOcclusion)&&cedar.GetTexture("_OcclusionMap"),"Building seams and overhangs retain their baked AO with stronger local occlusion");
            check(style.sky==new Color(.43f,.52f,.60f)&&style.equator==new Color(.31f,.38f,.37f)&&style.ground==new Color(.18f,.20f,.16f)&&style.keyIntensity*Mathf.Sin(style.keyEuler.x*Mathf.Deg2Rad)>=1.16f*Mathf.Sin(50*Mathf.Deg2Rad)&&style.keyIntensity*Mathf.Sin(style.keyEuler.x*Mathf.Deg2Rad)<=1.1f*1.16f*Mathf.Sin(50*Mathf.Deg2Rad),"Ambient fill stays unchanged and direct daylight receives a modest compensation for the deeper local shadows");
            check(style.contactShade&&style.contactShade.width==256&&Shader.GetGlobalTexture("_JRCContactShade")==style.contactShade,"A single baked contact field anchors tree roots, canopy shade and the building footprint without a fullscreen AO pass");
            var water=AssetDatabase.LoadAssetAtPath<Material>(ParkFolder+"/Materials/Pond.mat");var mobile=AssetDatabase.LoadAssetAtPath<Material>("Assets/JunkyardRocketClub/Art/Materials/Lakeside/Lake.mat");check(water.shader==mobile.shader&&water.GetFloat("_TabletopMode")==1,"The pond retains the existing mobile water shader and tabletop coordinates");
            var contrast=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLightingContrast/brightness.json"));
            if(File.Exists(contrast)){var measured=JsonUtility.FromJson<ContactContrastPixels>(File.ReadAllText(contrast));check(measured.sceneBrightnessRatio>=.99f&&measured.brightSurfaceRatio>=.99f&&measured.darkenedFraction>.005f,"Matched-view pixels show stronger local shadows while retaining overall daylight and bright surfaces");}
            s.RestoreDesign(HeightMatchRules.Starter(s.shop.catalog));await Frames(15);var assembly=s.Tabletop.Assembly;
            CaptureUsabilityDetail(s,"live-assembly-reflections",layout.assemblyAnchor.position+Vector3.up*.15f,layout.playSpaceAnchor.rotation*new Vector3(.30f,.26f,-.46f),LightingOutput,55);
            CaptureUsabilityDetail(s,"live-park-lighting",layout.diorama.Root.TransformPoint(new Vector3(0,.06f,0)),layout.playSpaceAnchor.rotation*new Vector3(.45f,.65f,-.90f),LightingOutput,58);
            File.WriteAllText(Path.Combine(LightingOutput,"renderers.txt"),string.Join("\n",layout.diorama.Root.GetComponentsInChildren<MeshRenderer>(true).Select(r=>r.name+" cast="+r.shadowCastingMode+" receive="+r.receiveShadows+" materials="+string.Join(",",r.sharedMaterials.Where(m=>m).Select(m=>m.name+" shader="+m.shader.name+" shadowPass="+m.FindPass("ShadowCaster"))))));
            var old=new Pose(layout.playSpaceAnchor.position,layout.playSpaceAnchor.rotation);var head=new Pose(s.rig.view.transform.position,s.rig.view.transform.rotation);var localA=layout.playSpaceAnchor.InverseTransformPoint(rig.AssemblyProbe.transform.position);var localP=layout.playSpaceAnchor.InverseTransformPoint(rig.ParkProbe.transform.position);
            try
            {
                layout.Place(new Pose(old.position+new Vector3(1.4f,.12f,-.8f),Quaternion.Euler(0,73,0)*old.rotation));await Frames(20);
                check(Vector3.Distance(rig.AssemblyProbe.transform.position,layout.playSpaceAnchor.TransformPoint(localA))<.001f&&Vector3.Distance(rig.ParkProbe.transform.position,layout.playSpaceAnchor.TransformPoint(localP))<.001f,"Both baked reflection volumes follow translated and rotated palm placement");
                check(Shader.GetGlobalMatrix("_JRCContactW2L")==layout.diorama.Root.worldToLocalMatrix,"The contact field follows scene position and rotation in landscape coordinates");
                check(probes.All(p=>p.mode==ReflectionProbeMode.Custom&&p.customBakedTexture)&&!QualitySettings.realtimeReflectionProbes,"Moving the scene never recaptures reflection maps");
                check(Vector3.Distance(head.position,s.rig.view.transform.position)<.0001f&&Quaternion.Angle(head.rotation,s.rig.view.transform.rotation)<.01f,"Relighting and scene placement preserve the tracked head pose");
                check(layout.keyLight.transform.rotation==Quaternion.Euler(style.keyEuler),"The daylight direction stays stable in world space after table rotation");
            }
            finally{layout.Place(old);}
            int trees=layout.diorama.Root.GetComponentsInChildren<MeshRenderer>(true).Count(r=>r.sharedMaterials.Any(m=>m&&m.name.Contains("Tree")));check(trees>0,"Existing Meadow/GHIBLI foliage remains present");
            await Frames(12);
        }
    }
}
#endif
