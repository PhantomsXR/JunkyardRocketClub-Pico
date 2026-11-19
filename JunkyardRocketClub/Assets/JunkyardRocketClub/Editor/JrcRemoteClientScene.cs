#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Profile;
using UnityEngine;
using Unity.XR.CoreUtils;

namespace JunkyardRocketClub.Editor
{
    public static class JrcRemoteClientScene
    {
        public const string ScenePath="Assets/JunkyardRocketClub/Scenes/RokidRemoteClient.unity";
        const string RigPath="Assets/JunkyardRocketClub/Prefabs/Tabletop/XRHologramOrigin.prefab";
        public const string ProfilePath="Assets/Settings/Build Profiles/Rokid Remote Client.asset";
        [MenuItem("Junkyard Rocket Club/XR Remote/Create isolated Rokid client scene (no build)")]
        public static void Create()
        {
            if(System.IO.File.Exists(ScenePath))
            {
                EnsureProfile();
                return;
            }
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before creating the isolated client scene.");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(RigPath);if(!prefab)throw new InvalidOperationException("Missing authored XRI origin prefab: "+RigPath);
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var rig=(GameObject)PrefabUtility.InstantiatePrefab(prefab);var origin=rig.GetComponent<XROrigin>();
            var bootstrap=new GameObject("Rokid XR Remote client").AddComponent<JrcRokidRemoteClient>();bootstrap.origin=origin;
            EditorSceneManager.SaveScene(scene,ScenePath);AssetDatabase.Refresh();
            EnsureProfile();
        }
        static void EnsureProfile()
        {
            var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            if(!profile)
            {
                if(!AssetDatabase.CopyAsset(XRRokidSetup.ProfilePath,ProfilePath))throw new InvalidOperationException("Missing Rokid profile template.");
                profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfilePath);
            }
            profile.overrideGlobalScenes=true;
            profile.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            profile.scriptingDefines=new[]{"JRC_XR","JRC_ROKID","JRC_REMOTE_CLIENT"};
            var serialized=new SerializedObject(profile);serialized.FindProperty("m_HasScriptingDefines").boolValue=true;serialized.ApplyModifiedPropertiesWithoutUndo();
            ConfigureNativeGraphics(profile);
            EditorUtility.SetDirty(profile);AssetDatabase.SaveAssetIfDirty(profile);
        }
        // Unity 6000.6 exposes profile-local PlayerSettings through internal APIs.
        // Target the profile object explicitly; static global setters would alter the game.
        static void ConfigureNativeGraphics(BuildProfile profile)
        {
            const BindingFlags instance=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
            const BindingFlags statics=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
            var type=typeof(BuildProfile);var settingsProperty=type.GetProperty("playerSettings",instance);
            var create=type.GetMethod("CreatePlayerSettingsFromGlobal",instance);
            var serialize=type.GetMethod("SerializePlayerSettings",instance);
            var defaults=typeof(PlayerSettings).GetMethod("SetUseDefaultGraphicsAPIsImpl_Internal",statics,null,new[]{typeof(PlayerSettings),typeof(BuildTarget),typeof(bool)},null);
            var graphics=typeof(PlayerSettings).GetMethod("SetGraphicsAPIsImpl_Internal",statics,null,new[]{typeof(PlayerSettings),typeof(BuildTarget),typeof(GraphicsDeviceType[])},null);
            if(settingsProperty==null||create==null||serialize==null||defaults==null||graphics==null)
                throw new NotSupportedException("Native Remote profile settings require the supported Unity 6000.6 Build Profile API.");
            var settings=(PlayerSettings)settingsProperty.GetValue(profile);
            if(!settings){create.Invoke(profile,null);settings=(PlayerSettings)settingsProperty.GetValue(profile);}
            if(!settings)throw new InvalidOperationException("Could not create Remote profile Player Settings override.");
            defaults.Invoke(null,new object[]{settings,BuildTarget.Android,false});
            graphics.Invoke(null,new object[]{settings,BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3}});
            serialize.Invoke(profile,null);
        }
    }
}
#endif
