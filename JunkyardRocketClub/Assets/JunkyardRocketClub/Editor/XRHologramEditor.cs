#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace JunkyardRocketClub.Editor
{
    // Fixed local development commands prepare and validate without building.
    // Only the explicit build-quest-ui commands produce an Android player.
    [InitializeOnLoad]
    public static partial class XRHologramEditor
    {
        const string Hands="Assets/Samples/XR Interaction Toolkit/3.6.1/Hands Interaction Demo";
        const string RigPath="Assets/JunkyardRocketClub/Prefabs/Tabletop/XRHologramOrigin.prefab";
        static readonly string Request=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/XRHologramRequest.json"));
        static readonly string Response=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/XRHologramResponse.json"));
        [Serializable]sealed class Job{public string id,command;}
        [Serializable]sealed class Result{public string id,command,message;public bool passed,playing;}
        static bool busy;static double next;
        static XRHologramEditor(){EditorApplication.update+=Poll;EditorApplication.delayCall+=Poll;Debug.Log("XR_HOLOGRAM_EDITOR_READY "+Request);}
        static void Poll()
        {
            if(AssetDatabase.IsAssetImportWorkerProcess()||busy||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.5;
            Job job;
            if(File.Exists(Request)){job=JsonUtility.FromJson<Job>(File.ReadAllText(Request));File.Delete(Request);}
            else if(SessionState.GetBool("JRC.Hologram.FinishPrepare",false)){SessionState.SetBool("JRC.Hologram.FinishPrepare",false);job=new Job{id=SessionState.GetString("JRC.Hologram.PrepareId","menu"),command="prepare"};}
            else return;
            if(job==null)return;
            try
            {
                if(job.command=="fix-quest-min-api")
                {
                    var profile=UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();bool quest=!profile||profile.name.IndexOf("Quest",StringComparison.OrdinalIgnoreCase)>=0;
                    if(quest&&PlayerSettings.Android.minSdkVersion<AndroidSdkVersions.AndroidApiLevel32){PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel32;if(profile){EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);}}
                    int minimum=(int)PlayerSettings.Android.minSdkVersion;Write(job,minimum>=32,"Effective Android minimum API: "+minimum+"; active profile: "+(profile?profile.name:"Global")+"; no build");
                }
                else if(job.command=="validate-workshop-polish"){XRQuestPassthroughSetup.Ensure();SessionState.SetBool("JRC.XR.WorkshopPolishOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="resolve-mr-passthrough"){UnityEditor.PackageManager.Client.Resolve();Write(job,true,"Resolving official Meta OpenXR passthrough dependencies; no build");}
                else if(job.command=="validate-voice-continuity"){SessionState.SetBool("JRC.XR.VoiceContinuityOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-environment-continuity"){SessionState.SetBool("JRC.XR.EnvironmentContinuityOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-weather"){XRWeatherAssets.Ensure();SessionState.SetBool("JRC.XR.WeatherOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="status")Write(job,true,EditorSceneManager.GetActiveScene().path);
                else if(job.command=="build-profile-status"){XRBuildProfiles.ApplyCurrent();var profile=UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile();Write(job,true,"Role="+XRBuildProfiles.Current+"; profile="+(profile?profile.name:"Global")+"; macros="+(profile?string.Join(",",profile.scriptingDefines):"")+"; bundle="+PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android));}
                else if(job.command=="rokid-activate"){XRRokidSetup.EnsureBaseline();UnityEditor.Build.Profile.BuildProfile.SetActiveBuildProfile(AssetDatabase.LoadAssetAtPath<UnityEditor.Build.Profile.BuildProfile>(XRRokidSetup.ProfilePath));UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();Write(job,true,"Activated the Rokid OpenXR profile; no build");}
                else if(job.command=="rokid-status"){WriteRokidStatus(job);}
                else if(job.command=="rokid-launch-probe"){ProbeRokidLaunchSave(job);}
                else if(job.command=="validate-rokid-launch-scale"){SessionState.SetBool("JRC.XR.RokidLaunchScaleOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="capture-mr-room-phases"){SessionState.SetBool("JRC.XR.CaptureMRRoomPhasesOnly",true);SessionState.SetBool("JRC.XR.MRRoomPhasesOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-mr-room-phases"){SessionState.SetBool("JRC.XR.MRRoomPhasesOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-rokid-menu-fov"){SessionState.SetBool("JRC.XR.RokidMenuFovOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-rokid-openxr"){SessionState.SetBool("JRC.XR.RokidOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-brief-notifications"){SessionState.SetBool("JRC.XR.BriefNotificationsOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="probe-small-bottle"||job.command=="validate-small-bottle"){SessionState.SetBool("JRC.XR.SmallBottleVerify",job.command=="validate-small-bottle");SessionState.SetBool("JRC.XR.SmallBottleOnly",true);SessionState.SetBool("JRC.XR.LiquidTaskOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="probe-liquid-task"||job.command=="validate-liquid-task"){SessionState.SetBool("JRC.XR.LiquidTaskBaseline",job.command=="probe-liquid-task");SessionState.SetBool("JRC.XR.LiquidTaskOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="meadow-relief-inspect"){InspectMeadowRelief();Write(job,true,"Production landscape geometry inspected; no build");}
                else if(job.command=="meadow-relief-apply"){ApplyMeadowRelief();Write(job,true,"Decorative relief, varied shore and layered meadow baked; functional anchors preserved; no build");}
                else if(job.command=="validate-meadow-relief"){SessionState.SetBool("JRC.XR.MeadowReliefOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="probe-part-highlights"){SessionState.SetBool("JRC.XR.PartHighlightBaseline",true);SessionState.SetBool("JRC.XR.PartHighlightOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-part-highlights"){SessionState.SetBool("JRC.XR.PartHighlightBaseline",false);SessionState.SetBool("JRC.XR.PartHighlightOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="probe-landing-delay"){SessionState.SetBool("JRC.XR.LandingDelayBaseline",true);SessionState.SetBool("JRC.XR.LandingDelayOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="probe-landing-edgecases"){SessionState.SetBool("JRC.XR.LandingEdgeOnly",true);SessionState.SetBool("JRC.XR.LandingDelayBaseline",true);SessionState.SetBool("JRC.XR.LandingDelayOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-landing-edgecases"){SessionState.SetBool("JRC.XR.LandingEdgeOnly",true);SessionState.SetBool("JRC.XR.LandingDelayBaseline",false);SessionState.SetBool("JRC.XR.LandingDelayOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-landing-delay"){SessionState.SetBool("JRC.XR.LandingDelayBaseline",false);SessionState.SetBool("JRC.XR.LandingDelayOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="terrain-ground-graybox"){BuildTerrainGraybox();Write(job,true,"Native Terrain graybox, tabletop preview and transform verification saved; no production scene changes or build");}
                else if(job.command=="terrain-ground-blend"){BuildTerrainSurfaceBlend();Write(job,true,"Sand and grass blend applied to the Terrain study and tabletop preview; heights preserved; no production scene changes or build");}
                else if(job.command=="terrain-ground-probe"){ProbeTerrainTransform();Write(job,true,"Native Terrain transform behaviour measured without scene changes");}
                else if(job.command=="soft-grass-preview"){ReviewSoftGrass(false);Write(job,true,"Grass baseline captured; no build");}
                else if(job.command=="assembly-ground-blend"){ApplyAssemblyGroundBlend();Write(job,true,"XRAssemblyWorkshop sand/grass materials blended; existing meshes, transforms and Terrain assets preserved; no build");}
                else if(job.command=="assembly-water-shore-blend"){ApplyAssemblyWaterShoreBlend();Write(job,true,"XRAssemblyWorkshop water shore fades over a narrow sand bed; placement, Terrain and mobile water material preserved; no build");}
                else if(job.command=="soft-grass-apply"){ReviewSoftGrass(true);Write(job,true,"Soft grass applied and GPU previews checked; no build");}
                else if(job.command=="validate-tabletop-relocation"){SessionState.SetBool("JRC.XR.RelocationOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-material-ui-restore"){SessionState.SetBool("JRC.XR.MaterialUiRestoreOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="polish-bake-reflections"){BakePresentationReflections();Write(job,true,"Distinct scene reflections baked with temporary static capture flags restored; no build");}
                else if(job.command=="import-xr-presentation-audio"){ImportXRPresentationAudio();Write(job,true,"XR-only Foley and layered soundscape imported; no build");}
                else if(job.command=="validate-avatar-scene-polish"){SessionState.SetBool("JRC.XR.AvatarScenePolishOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-room-entry-performance"){SessionState.SetBool("JRC.XR.RoomEntryPerformanceOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-audio-visual-polish"){SessionState.SetBool("JRC.XR.AudioVisualOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-room-presence-polish"){SessionState.SetBool("JRC.XR.RoomPresencePolishOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-room-layout"){SessionState.SetBool("JRC.XR.RoomLayoutOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-room-launch"){SessionState.SetBool("JRC.XR.RoomLaunchOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-room-modes"){SessionState.SetBool("JRC.XR.RoomModesOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-ui-fov"){SessionState.SetBool("JRC.XR.ViewFitOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-flight-motion"){SessionState.SetBool("JRC.XR.FlightMotionOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-experience-feedback"){SessionState.SetBool("JRC.XR.ExperienceFeedbackOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="repair-match-world-revision"){RepairMatchWorldRevision();Write(job,true,"Verified the legacy world checksum and resealed the current physics revision; no geometry or runtime validation changed");}
                else if(job.command=="validate-material-stow"){SessionState.SetBool("JRC.XR.MaterialStowOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-workshop-fixes"){SessionState.SetBool("JRC.XR.WorkshopFixesOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-free-room-logic"){SessionState.SetBool("JRC.XR.FreeRoomLogicOnly",true);SessionState.SetBool("JRC.XR.FreeRoomOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-free-room"){SessionState.SetBool("JRC.XR.FreeRoomOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-first-run-tutorial"){SessionState.SetBool("JRC.XR.FirstRunTutorialOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-ui-r08"){SessionState.SetBool("JRC.XR.UIR08",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-ui-r07"){SessionState.SetBool("JRC.XR.UIR07",true);ValidateToolkitUI(job.id);}
                else if(job.command=="build-quest-ui-diagnostics"||job.command=="build-quest-ui-release"){var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{AssemblyScene},target=BuildTarget.Android,locationPathName="Build/Quest3S-UIFix.apk",options=job.command=="build-quest-ui-diagnostics"?BuildOptions.Development:BuildOptions.None,extraScriptingDefines=new[]{"JRC_XR"}});Write(job,build.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded,build.summary.result+" "+build.summary.totalErrors+" errors "+build.summary.totalTime);}
                else if(job.command=="stop"){EditorApplication.isPlaying=false;Write(job,true,"Editor Play Mode stop requested; no build");}
                else if(job.command=="resolve-packages"){UnityEditor.PackageManager.Client.Resolve();Write(job,true,"Resolving project package references");}
                else if(job.command=="lighting-measure-contrast"){MeasureContactContrast();Write(job,true,"Matched-view contact contrast measured; no build");}
                else if(job.command=="lighting-rebake"){RelightTabletop();Write(job,true,"Tabletop relit and reflection cubemaps baked; no build");}
                else if(job.command=="validate-assembly-goal-ui"){SessionState.SetBool("JRC.XR.AssemblyGoalOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-tabletop-lighting"){SessionState.SetBool("JRC.XR.LightingOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="lighting-inspect"){InspectLighting();Write(job,true,"Authored lighting baseline captured; no build");}
                else if(job.command=="refresh"){AssetDatabase.Refresh();Write(job,true,"Artwork and scripts refreshed without build");}
                else if(job.command=="avatars-prepare"){PrepareDefaultAvatar();Write(job,true,"Default Meadow multiplayer avatar prefab prepared; no build");}
                else if(job.command=="avatars-sidekick-inspect"){InspectSidekick();Write(job,true,"Sidekick source skeleton and geometry inspected; no build");}
                else if(job.command=="avatars-sidekick-prepare"){PrepareSidekickAvatar();Write(job,true,"Six selectable Sidekick characters, portraits and avatar catalogue prepared; no build");}
                else if(job.command=="avatars-sidekick-sources"){PreviewSidekickSources();Write(job,true,"Sidekick source appearance previews captured; no build");}
                else if(job.command=="avatars-shader-before"){CaptureAvatarShaderBaseline();Write(job,true,"Six avatar baselines captured under the corrected portrait key light; no build");}
                else if(job.command=="avatars-shader-apply"){ApplyAvatarShader();Write(job,true,"Avatar shader materials, shadow response and twelve portrait assets updated; no build");}
                else if(job.command=="avatars-shader-inspect"){InspectAvatarShader();Write(job,true,"Avatar shader and material references validated; no build");}
                else if(job.command=="avatars-normal-inspect"){InspectAvatarNormals();Write(job,true,"Original and generated avatar normals measured and baseline captured; no build");}
                else if(job.command=="avatars-parts-prepare"){PrepareModularAvatars();Write(job,true,"Independent modular avatar meshes and fit variants prepared; no build");}
                else if(job.command=="avatars-arrival-review"){ReviewAvatarArrival();Write(job,true,"Avatar arrival shader frames captured; no build");}
                else if(job.command=="avatars-parts-review"){ReviewModularAvatars();Write(job,true,"Mixed modular avatar structures rendered and bounded; no build");}
                else if(job.command=="validate-xr-avatars"){SessionState.SetBool("JRC.XR.AvatarsOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="vegetation-import-urp"){AssetDatabase.ImportPackage("Assets/Stylized Trees Pack/Upgrade_URP.unitypackage",false);Write(job,true,"Imported the vendor URP shader upgrade; project pipeline settings preserved");}
                else if(job.command=="vegetation-inspect"){InspectVegetationAssets();Write(job,true,"Vendor vegetation source diagnostics saved");}
                else if(job.command=="ghibli-review"){ReviewGhibliAssets();Write(job,true,"GHIBLI native prefab previews and geometry diagnostics saved");}
                else if(job.command=="vegetation-apply-style"){ApplyVegetationPalette();Write(job,true,"Meadow palette and tabletop foliage fade distances updated");}
                else if(job.command=="play-free"||job.command=="play-free-native"){bool started=StartFreePlay(job.command=="play-free");Write(job,started,started?"XR free play started; no validation or build":"Free play start cancelled");}
                else if(job.command=="free-play-status"){WriteFreePlayStatus(job);}
                else if(job.command=="free-play-window"){XRFreePlayWindow.Open();Write(job,true,"XR free play launcher opened");}
                else if(job.command=="near-hand-style"){ApplyNearHandPrefab();Write(job,true,"Local native rig saved with far casting and ray visuals disabled; no build");}
                else if(job.command=="validate-hand-style"){ValidateHandReference(job.id);}
                else if(job.command=="prepare-hand-visuals"){PrepareHandVisualMeshes();Write(job,true,"Smooth native hand visual meshes baked; source prefabs, tracking and colliders preserved; no build");}
                else if(job.command=="profile-ui-baseline"||job.command=="profile-ui-response"){ProfileXRUI(job.id,job.command);}
                else if(job.command=="restore-observer-ios-quality"){XRObserverIOSBuilder.RestoreQuality();Write(job,true,"Restored every original quality pipeline and anti-aliasing setting");}
                else if(job.command=="restore-observer-card-library"){XRObserverSetup.RestoreRokidCardData();Write(job,true,"Restored serialized Rokid card library after AR Foundation export cleanup");}
                else if(job.command=="build-ios-observer"){XRObserverIOSBuilder.Start();Write(job,true,"iOS observer export queued; progress: Builds/Observer/ios-export-report.json");}
                else if(job.command=="validate-phone-observer"){ValidateObserver(job.id);}
                else if(job.command=="validate-workshop-card"){XRWorkshopCardValidation.Run();Write(job,true,"Card calibration, physical world alignment, native anchor policy and acquisition verified; no build");}
                else if(job.command=="validate-observer-providers"){XRObserverSetup.ValidateConfiguration();Write(job,true,"ARCore/ARKit, Quest/Rokid image providers and native plugin isolation verified; original Android loaders restored; no build");}
                else if(job.command=="prepare-phone-observer"){XRObserverSetup.Prepare();Write(job,true,"Shared card, native image library and phone observer scene/profiles prepared; no build");}
                else if(job.command=="validate-plane-placement"){ValidatePlanePlacement(job.id);}
                else if(job.command=="validate-startup-guide"){SessionState.SetBool("JRC.XR.StartupGuideOnly",true);ValidatePalmEntrance(job.id);}
                else if(job.command=="validate-palm-entrance"){ValidatePalmEntrance(job.id);}
                else if(job.command=="validate-quest-ui-occlusion"){SessionState.SetBool("JRC.XR.QuestOcclusionOnly",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-replacement-cues"){SessionState.SetBool("JRC.XR.ReplacementCuesOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-grab-recycle"){SessionState.SetBool("JRC.XR.GrabRecycleOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-native-recovery"){SessionState.SetBool("JRC.XR.NativeRecoveryOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-part-approach"){SessionState.SetBool("JRC.XR.PartApproachOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-surface-polish"){SessionState.SetBool("JRC.XR.SurfacePolishOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-workbench"){SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-parity-review"){SessionState.SetBool("JRC.XR.ParityReviewOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-tape-swap"){SessionState.SetBool("JRC.XR.TapeSwapOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-bundles"){SessionState.SetBool("JRC.XR.BundleOnly",true);SessionState.SetBool("JRC.XR.WorkbenchCorrections",true);ValidateToolkitUI(job.id);}
                else if(job.command=="audit-toolkit-windows"){SessionState.SetBool("JRC.XR.WindowLayoutAudit",true);ValidateToolkitUI(job.id);}
                else if(job.command=="validate-toolkit-power"){ValidateToolkitUI(job.id,true);}
                else if(job.command=="validate-toolkit-ui"){ValidateToolkitUI(job.id);}
                else if(job.command=="validate-native-input"){ValidateDedicatedUI(job.id);}
                else if(job.command=="validate-interaction-fixes"){ValidateInteractionFixes(job.id);}
                else if(job.command=="prepare-window-palettes"){PrepareWindowPalettes();Write(job,true,"Window palette tokens prepared without changing the tabletop controls");}
                else if(job.command=="validate-window-polish"){ValidateInteractionFixes(job.id);SessionState.SetBool(WindowPolishValidation,true);}
                else if(job.command=="validate-mobile-parity-corrections"){ValidateInteractionFixes(job.id);SessionState.SetBool(MobileParityValidation,true);SessionState.SetBool(WindowPolishValidation,true);}
                else if(job.command=="configure-scene-flight-scale"){ConfigureSceneFlightScale();Write(job,true,"Launch model and flight mapping calibrated to the landscape; scene saved");}
                else if(job.command=="validate-scene-scale-sockets"){ValidateInteractionFixes(job.id);SessionState.SetBool(SceneScaleSocketsValidation,true);}
                else if(job.command=="profile-tabletop-startup"){ProfileTabletopStartup(job.id);}
                else if(job.command=="validate-adaptive-tabletop"){ValidateAdaptiveTabletop(job.id);}
                else if(job.command=="repair-adaptive-tabletop"){RepairAdaptiveReferences();Write(job,true,"Adaptive scene references saved and verified after reopening the scene");}
                else if(job.command=="validate-xr-ui"){ValidateDedicatedUI(job.id);}
                else if(job.command=="validate-radial-ui"){ValidateRadialUI(job.id);}
                else if(job.command=="validate-radial-layout"){SessionState.SetBool("JRC.XR.RadialLayoutOnly",true);ValidateRadialUI(job.id);}
                else if(job.command=="validate-spatial-controls-detail"){ValidateSpatialControls(job.id,true);}
                else if(job.command=="validate-spatial-controls"){ValidateSpatialControls(job.id);}
                else if(job.command=="validate-usability"){SessionState.SetBool(UsabilityValidation,true);ValidateRadialUI(job.id);}
                else if(job.command=="validate-loose-materials"){SessionState.SetBool(UsabilityValidation,true);SessionState.SetBool("JRC.XR.UsabilityOnly",true);ValidateRadialUI(job.id);}
                else if(job.command=="validate-countdown-ring"){SessionState.SetBool(UsabilityValidation,true);SessionState.SetBool("JRC.XR.CountdownOnly",true);ValidateRadialUI(job.id);}
                else if(job.command=="validate-dock-detach"){SessionState.SetBool("JRC.XR.DetachOnly",true);ValidateDedicatedUI(job.id);}
                else if(job.command=="validate-spatial-ui"){ValidateSpatialGlass(job.id);}
                else if(job.command=="prepare-ui-palettes"){XRUIColorPaletteAssets.Ensure();Write(job,true,"Editable XR UI palette library and candidates prepared; existing assets preserved");}
                else if(job.command=="validate-ui-palettes"){ValidatePalettes(job.id);}
                else if(job.command=="validate-camera"){ValidateCameraOwnership(job.id);}
                else if(job.command=="validate-text-focus"){ValidateDedicatedUI(job.id);}
                else if(job.command=="prepare"){SessionState.SetString("JRC.Hologram.PrepareId",job.id);Prepare();bool pending=SessionState.GetBool("JRC.Hologram.FinishPrepare",false);Write(job,!pending,pending?"Importing official samples; preparation resumes after compilation":"Official hands prefab prepared; no build executed");}
                else if(job.command=="validate"){ValidateDedicatedUI(job.id);}
                else if(job.command=="validate-mobile-ui"){ValidateDedicatedUI(job.id);}
                else if(job.command=="desktop-materials"){ApplyDesktopMaterialScene();Write(job,true,"Tabletop UI anchored; hologram projector and previews removed from the authored prefab");}
                else if(job.command=="capture-park-motion"){StartParkMotion(job.id);}
                else if(job.command=="capture-launch-park"){var park=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();CaptureParkView(park,"01-authored-park",false);CaptureParkView(park,"02-park-detail",true);Write(job,true,"Authored park captured after scene reload");}
                else if(job.command=="resize-launch-park"){ResizeLaunchPark();Write(job,true,"Shared arena saved at 1.8 metres with 80 percent local assembly presentation; production physics and camera unchanged");}
                else if(job.command=="validate-park-size"){ValidateParkSize(job.id);}
                else if(job.command=="build-launch-park"){BuildLaunchPark();Write(job,true,"Cartoon lakeside launch park composed and saved; no build");}
                else if(job.command=="validate-launch-park"){ValidateLaunchPark(job.id);}
                else if(job.command=="clean-mobile-scene"){ApplyCleanMobileScene();Write(job,true,"Furniture-free tabletop play space and native mechanical pressure slider saved; no build");}
                else if(job.command=="inspect-polish"){InspectPolish();Write(job,true,"Artwork inspected");}
                else if(job.command=="polish-scene"){PolishAssemblyScene();Write(job,true,"Authored scene refined without building");}
                else if(job.command=="scene"){OpenAssemblyScene();Write(job,true,AssemblyScene);}
                else if(job.command=="capture-scene"){CaptureAuthoredScene();Write(job,true,"Authored scene captured");}
                else if(job.command=="art"){PrepareArtwork();Write(job,true,"Baked PBR materials prepared without build");}
                else Write(job,false,"Unknown development command");
            }
            catch(Exception e){busy=false;Write(job,false,e.ToString());Debug.LogException(e);}
        }
        static void Write(Job job,bool passed,string message)
        {File.WriteAllText(Response,JsonUtility.ToJson(new Result{id=job.id,command=job.command,passed=passed,message=message,playing=EditorApplication.isPlaying},true));}

        public static void PrepareArtwork()
        {
            const string folder="Assets/JunkyardRocketClub/Resources/XRAssembly/";
            var timberPath=folder+"TableWoodPBR.mat";var timber=AssetDatabase.LoadAssetAtPath<Material>(timberPath);
            if(!timber){timber=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(timber,timberPath);}
            timber.SetColor("_BaseColor",new Color(1,.92f,.80f));timber.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/JunkyardRocketClub/Art/Textures/PolyHaven/wood_table_001_diff_2k.jpg"));
            timber.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/JunkyardRocketClub/Art/Textures/PolyHaven/wood_table_001_nor_gl_2k.jpg"));timber.EnableKeyword("_NORMALMAP");timber.SetFloat("_BumpScale",.35f);timber.SetFloat("_Smoothness",.24f);timber.enableInstancing=true;EditorUtility.SetDirty(timber);
            foreach(var name in new[]{"Projector","Fixture"})
            {
                bool refined=name=="Projector"&&AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"ProjectorRefined_BaseColor.png");
                string prefix=refined?"ProjectorRefined":name;
                foreach(var suffix in new[]{"BaseColor","Normal","Mask"})
                {
                    if(refined&&suffix=="Normal")continue;
                    var importer=AssetImporter.GetAtPath(folder+prefix+"_"+suffix+".png") as TextureImporter;if(importer==null)throw new InvalidOperationException("Missing baked map "+name+suffix);
                    importer.textureType=suffix=="Normal"?TextureImporterType.NormalMap:TextureImporterType.Default;importer.sRGBTexture=suffix=="BaseColor";importer.maxTextureSize=refined?2048:1024;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.SaveAndReimport();
                }
                var path=folder+name+"PBR.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
                mat.SetColor("_BaseColor",Color.white);mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+prefix+"_BaseColor.png"));
                mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+name+"_Normal.png"));mat.SetFloat("_BumpScale",refined?0:.30f);mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_MetallicGlossMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+prefix+"_Mask.png"));mat.EnableKeyword("_METALLICSPECGLOSSMAP");mat.SetFloat("_Smoothness",.62f);mat.enableInstancing=true;
                if(refined){mat.SetTexture("_BumpMap",null);mat.DisableKeyword("_NORMALMAP");mat.SetFloat("_Smoothness",.62f);}
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Junkyard Rocket Club/XR Hologram/Play single player (no build)")]
        public static void PlayHologram()
        {
            StartFreePlay(!UnityEngine.XR.XRSettings.isDeviceActive);
        }

        [MenuItem("Junkyard Rocket Club/XR Hologram/Prepare native hands (no build)")]
        public static void Prepare()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before preparing the native hands prefab.");
            bool importing=false;
            var hands=Sample.FindByPackage("com.unity.xr.hands","1.10.0").First(s=>s.displayName=="HandVisualizer");
            if(!hands.isImported){hands.Import(Sample.ImportOptions.OverridePreviousImports);importing=true;}
            var demo=Sample.FindByPackage("com.unity.xr.interaction.toolkit","3.6.1").First(s=>s.displayName=="Hands Interaction Demo");
            if(!demo.isImported){demo.Import(Sample.ImportOptions.OverridePreviousImports);importing=true;}
            var simulator=Sample.FindByPackage("com.unity.xr.interaction.toolkit","3.6.1").First(s=>s.displayName=="XR Interaction Simulator");
            if(!simulator.isImported){simulator.Import(Sample.ImportOptions.OverridePreviousImports);importing=true;}
            if(importing){SessionState.SetBool("JRC.Hologram.FinishPrepare",true);AssetDatabase.Refresh();return;}
            AssetDatabase.Refresh();
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Hands+"/Prefabs/XR Origin Hands (XR Rig).prefab");
            if(!source)throw new InvalidOperationException("The official XRI Hands rig has not finished importing. Run Prepare again after import.");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                instance.name="XRHologramOrigin";
                var locomotion=instance.transform.Find("Locomotion");if(locomotion)locomotion.gameObject.SetActive(false);
                var capsule=instance.GetComponent<CharacterController>();if(capsule)capsule.enabled=false;
                var saved=PrefabUtility.SaveAsPrefabAsset(instance,RigPath);
                if(!saved)throw new InvalidOperationException("Unity did not save the native Hands rig variant. Wait for sample compilation and run Prepare again.");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            foreach(var group in new[]{BuildTargetGroup.Android,BuildTargetGroup.Standalone})
            {
                var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(group);if(!settings)continue;
                foreach(var feature in settings.GetFeatures<OpenXRFeature>())
                    if(feature.GetType().Name=="HandTracking"||feature.GetType().Name=="MetaHandTrackingAim")feature.enabled=true;
                EditorUtility.SetDirty(settings);
            }
            if(EditorSceneManager.GetActiveScene().path==XRTabletopEditor.Scene||EditorSceneManager.GetActiveScene().path==AssemblyScene)
            {
                var boot=UnityEngine.Object.FindAnyObjectByType<WorkshopBoot>();
                if(boot){boot.tabletopRigPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);EditorUtility.SetDirty(boot);EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);EditorSceneManager.SaveScene(boot.gameObject.scene);}
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
