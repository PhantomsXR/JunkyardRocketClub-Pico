#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static async Task VerifyRokidOpenXR(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check,Func<string,Task> tap)
        {
            var table=s.Tabletop;var camera=s.rig.view;var facade=table.Workspace.UI;
            var snapshot=XRRokidSetup.Capture();var opticalOverride=XRDisplayPolicy.OpticalSeeThroughOverride;
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRokid"));Directory.CreateDirectory(folder);
            try
            {
                var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(XRRokidSetup.ProfilePath);
                check(profile&&profile.scriptingDefines.Contains("JRC_XR")&&profile.scriptingDefines.Contains("JRC_ROKID"),"Separate Android Rokid profile declares XR and optical-display platform symbols");
                check(profile.scenes.Length==1&&profile.scenes[0].path.EndsWith("XRAssemblyWorkshop.unity"),"Rokid uses the existing MR tabletop scene");
                check((int)PlayerSettings.Android.minSdkVersion>=32&&PlayerSettings.Android.targetArchitectures==AndroidArchitecture.ARM64,"Existing Android API 32 and ARM64 settings meet the vendor minimum without downgrading Quest");
                var plugin=(PluginImporter)AssetImporter.GetAtPath("Packages/com.rokid.openxr/Runtime/Android/openxr_loader.aar");
                check(plugin&&plugin.GetCompatibleWithPlatform(BuildTarget.Android),"Official Rokid native loader/manifest is available only on Android");
                check(XRRokidSetup.IncludeNative(XRRokidSetup.NativePluginPath)==XRRokidSetup.IsRokidActive,"Native-plugin inclusion follows the active device profile and enabled Rokid runtime feature");
                check(!plugin.GetCompatibleWithEditor()&&!plugin.GetCompatibleWithAnyPlatform(),"Rokid Android native binaries cannot load in Editor or other platforms");
                XRRokidSetup.ApplyRokid();
                var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                var enabled=settings.GetFeatures<OpenXRFeature>().Where(f=>f&&f.enabled).Select(f=>f.GetType().Name).OrderBy(x=>x).ToArray();
                check(enabled.SequenceEqual(XRRokidSetup.RokidFeatures.OrderBy(x=>x)),"Rokid enables only the official device profiles, Unity hand subsystem and standard hand interaction");
                check(!settings.GetFeatures<OpenXRFeature>().Any(f=>f&&f.enabled&&(f.GetType().FullName.Contains("Meta")||f.GetType().Name.Contains("Composition"))),"Quest-specific camera, passthrough, composition and interaction features are disabled in Rokid configuration");
                XRRokidSetup.RestoreQuest();
                check(!XRRokidSetup.IncludeNative(XRRokidSetup.NativePluginPath),"Restoring Quest excludes the Rokid loader and its Android manifest even while the Rokid profile is selected");
                var quest=JsonUtility.FromJson<XRRokidSetup.FeatureSnapshot>(File.ReadAllText(XRRokidSetup.BaselinePath));
                check(JsonUtility.ToJson(quest)==JsonUtility.ToJson(XRRokidSetup.Capture()),"Quest restoration exactly matches the saved pre-adaptation feature settings");
                XRRokidSetup.Restore(snapshot);
                check(JsonUtility.ToJson(snapshot)==JsonUtility.ToJson(XRRokidSetup.Capture()),"Switching away from Rokid restores the exact prior Android feature selection");
                File.WriteAllText(Path.Combine(folder,"configuration.json"),JsonUtility.ToJson(new RokidConfigReport{unity=Application.unityVersion,enabledFeatures=enabled,headsetValidated=false,buildRun=false},true));

                XRDisplayPolicy.OpticalSeeThroughOverride=false;table.Layout.ApplyBackdrop(camera);ui.Refresh();await Frames(40);
                var originalPalette=facade.ActivePalette;var storedPalette=facade.PaletteLibrary.Active;
                var surfaces=ui.Surfaces.ToDictionary(p=>p,p=>(p.Transform.position,p.Transform.rotation,p.Transform.localScale,p.Size));
                var anchors=new[]{table.Layout.assemblyAnchor,table.Layout.materialAnchor,table.Layout.playSpaceAnchor};var positions=anchors.Select(a=>a.position).ToArray();
                float assemblyScale=table.Layout.assemblyDisplayScale,launchScale=table.Layout.launchDisplayScale,distanceScale=table.Layout.flightDistanceScale;
                XRDisplayPolicy.OpticalSeeThroughOverride=true;table.Layout.ApplyBackdrop(camera);ui.Refresh();await Frames(8);
                check(camera.clearFlags==CameraClearFlags.SolidColor&&camera.backgroundColor==Color.clear,"OST tabletop renders a transparent background instead of the workshop sky");
                check(!camera.GetComponent<XRQuestPassthrough>()||!camera.GetComponent<XRQuestPassthrough>().Requested,"Rokid tabletop does not request Quest camera passthrough");
                check(facade.ActivePalette&&facade.ActivePalette.opticalSeeThrough,"OST selects an existing optical-see-through palette");
                check(facade.PaletteLibrary.Active==storedPalette,"OST palette selection does not mutate the user's shared palette asset");
                check(surfaces.All(p=>Vector3.Distance(p.Key.Transform.position,p.Value.position)<.0002f&&Quaternion.Angle(p.Key.Transform.rotation,p.Value.rotation)<.01f&&Vector3.Distance(p.Key.Transform.localScale,p.Value.localScale)<.0001f&&p.Key.Size==p.Value.Size),"All existing UI surface positions, rotations, sizes and scales remain unchanged");
                check(anchors.Select((a,i)=>Vector3.Distance(a.position,positions[i])<.0001f).All(x=>x),"Assembly, material and tabletop anchors retain their original positions");
                check(table.Layout.assemblyDisplayScale==assemblyScale&&table.Layout.launchDisplayScale==launchScale&&table.Layout.flightDistanceScale==distanceScale,"Rocket assembly, launch display and flight physics presentation scales remain unchanged");
                var cyan=Resources.Load<XRUIColorPalette>("XRUI/Palettes/OST-Cyan");
                check(XRDisplayPolicy.Palette(cyan)==cyan,"Existing alternative OST palettes are respected");
                var goal=ui.AssemblyGoalTip;CaptureUsabilityDetail(s,"01-rokid-ost-tabletop",goal.Transform.position,-goal.Transform.forward*.47f,folder,52);
                await tap("dock-menu");check(ui.MenuExpanded,"Existing native Unity XRI fingertip input opens the unchanged menu under the OST policy");
                await tap("dock-menu");check(!ui.MenuExpanded,"Existing menu close interaction and animation remain functional");
                ui.OpenUtility("goal-open");await Frames(18);check(ui.WindowFocused,"Existing goal window opens through the same UI Toolkit route");
                ui.ClosePopover();await Until(()=>!ui.WindowFocused,"Existing goal window did not close",5);
                check(!ui.WindowFocused,"Existing window close animation completes without a new input layer");
                check(table.FreeRoom.Choose(true),"Existing single-player free MR mode remains available");await Frames(5);table.Layout.ApplyBackdrop(camera);
                check(camera.backgroundColor==Color.clear&&camera.clearFlags==CameraClearFlags.SolidColor,"Free MR also keeps the optical background transparent");
                check(!camera.GetComponent<XRQuestPassthrough>()||!camera.GetComponent<XRQuestPassthrough>().Requested,"Free MR on OST does not create a video-passthrough dependency");
                check(table.FreeRoom.Choose(false),"Return from free MR to the original tabletop workshop");await Frames(8);
                XRDisplayPolicy.OpticalSeeThroughOverride=false;table.Layout.ApplyBackdrop(camera);ui.Refresh();await Frames(5);
                check(facade.ActivePalette==originalPalette,"Leaving OST restores the original VST palette");
                check(camera.clearFlags==(table.Layout.backdropMaterial?CameraClearFlags.Skybox:CameraClearFlags.SolidColor),"Editor/Quest tabletop keeps the original workshop backdrop behavior");
            }
            finally
            {
                XRRokidSetup.Restore(snapshot);XRDisplayPolicy.OpticalSeeThroughOverride=opticalOverride;
                if(table.FreeRoom.Active)table.FreeRoom.Choose(false);table.Layout.ApplyBackdrop(camera);ui.ClosePopover();ui.Refresh();
            }
        }
        [Serializable] sealed class RokidConfigReport {public string unity;public string[] enabledFeatures;public bool headsetValidated,buildRun;}
        static void WriteRokidStatus(Job job)
        {
            var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            var enabled=settings.GetFeatures<OpenXRFeature>().Where(f=>f&&f.enabled).Select(f=>f.GetType().Name).OrderBy(x=>x).ToArray();
            bool expected=XRRokidSetup.IsRokidActive&&XRRokidSetup.RokidFeatures.All(enabled.Contains)&&enabled.All(f=>XRRokidSetup.RokidFeatures.Contains(f)||XRRokidSetup.OptionalRokidFeatures.Contains(f))&&XRRokidSetup.IncludeNative(XRRokidSetup.NativePluginPath);
#if JRC_ROKID
            bool compiled=true;
#else
            bool compiled=false;
#endif
            var report=new RokidProfileStatus{active=BuildProfile.GetActiveBuildProfile()?.name,compiledRokid=compiled,nativeIncluded=XRRokidSetup.IncludeNative(XRRokidSetup.NativePluginPath),enabledFeatures=enabled,opticalDisplay=XRDisplayPolicy.OpticalSeeThrough,passed=expected&&compiled&&XRDisplayPolicy.OpticalSeeThrough};
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRokid"));Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"active-profile.json"),JsonUtility.ToJson(report,true));
            Write(job,report.passed,JsonUtility.ToJson(report));
        }
        [Serializable] sealed class RokidProfileStatus {public string active;public bool compiledRokid,nativeIncluded,opticalDisplay,passed;public string[] enabledFeatures;}
    }
}
#endif
