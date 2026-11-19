#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using PhantomLab.Remote;
using PhantomLab.Remote.Native;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static class JrcRemoteProjectValidation
    {
        [Serializable]sealed class Report
        {
            public bool passed,buildRun=false,headsetValidated=false;
            public string unity,error;
            public List<string> checks=new List<string>();
        }
        public static void Run()
        {
            var report=new Report{unity=Application.unityVersion};
            var setup=EditorSceneManager.GetSceneManagerSetup();
            void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.checks.Add(message);}
            try
            {
                Check(typeof(NativeRemoteHost).Assembly.GetName().Name=="PhantomLab.Remote.Native","Remote runtime compiles as an independent package assembly");
                Check(!typeof(NativeRemoteHost).Assembly.GetReferencedAssemblies().AnyGameAssembly(),"Remote core has no game or Observer assembly dependency");
                foreach(string name in new[]{"Hidden/PhantomLabRemote/NativeXR"})Check(Shader.Find(name),"Streaming shader is available: "+name);
                if(!File.Exists(JrcRemoteClientScene.ScenePath))JrcRemoteClientScene.Create();
                Check(File.Exists(JrcRemoteClientScene.ScenePath),"Dedicated Rokid Remote client scene exists");
                var profile=AssetDatabase.LoadAssetAtPath<BuildProfile>(JrcRemoteClientScene.ProfilePath);
                Check(profile&&profile.overrideGlobalScenes&&profile.scenes.Length==1&&profile.scenes[0].path==JrcRemoteClientScene.ScenePath,"Dedicated client profile contains only its client scene");
                Check(Array.IndexOf(profile.scriptingDefines,"JRC_ROKID")>=0&&Array.IndexOf(profile.scriptingDefines,"JRC_REMOTE_CLIENT")>=0,"Client profile retains Rokid loader selection and isolated role");
                var old=XRUIFieldOfView.ExternalViews;var go=new GameObject("Remote FOV validation");var camera=go.AddComponent<Camera>();
                try
                {
                    var projection=Matrix4x4.Perspective(42,1.3f,.05f,100);projection.m02=.12f;
                    XRUIFieldOfView.ExternalViews=(c,views)=>{if(c!=camera)return false;views.Add(new XRUIFieldOfView.View(projection,Matrix4x4.identity));views.Add(new XRUIFieldOfView.View(projection,Matrix4x4.identity));return true;};
                    var views=new List<XRUIFieldOfView.View>();
                    Check(XRUIFieldOfView.TryRead(camera,views,out var source)&&views.Count==2&&views[0].projection==projection&&source=="XR Remote per-eye projections","Existing FOV logic can read opt-in remote asymmetric projections");
                }
                finally{XRUIFieldOfView.ExternalViews=old;UnityEngine.Object.DestroyImmediate(go);}
                bool loaded=false;foreach(var item in setup)loaded|=item.isLoaded&&item.isActive;
                if(loaded)EditorSceneManager.RestoreSceneManagerSetup(setup);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                report.passed=true;
            }
            catch(Exception e){report.error=e.ToString();Debug.LogException(e);}
            finally
            {
                string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRemote"));Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,"project-validation.json"),JsonUtility.ToJson(report,true));
                EditorApplication.Exit(report.passed?0:1);
            }
        }
        static bool AnyGameAssembly(this System.Reflection.AssemblyName[] names)
        {foreach(var name in names)if(name.Name=="Assembly-CSharp"||name.Name.StartsWith("XRObserver",StringComparison.Ordinal))return true;return false;}
    }
}
#endif
