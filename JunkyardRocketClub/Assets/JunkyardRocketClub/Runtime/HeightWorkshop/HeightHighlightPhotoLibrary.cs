using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Scripting;
namespace JunkyardRocketClub
{
    // A local export is retained even when Photos permission is denied or the save fails.
    public sealed class HeightHighlightPhotoLibrary:MonoBehaviour
    {
        [Serializable] public sealed class Result {public string request,status,detail;public bool Saved=>status=="saved";}
        static HeightHighlightPhotoLibrary instance;
        readonly Dictionary<string,Action<Result>> waiting=new Dictionary<string,Action<Result>>();
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void JRC_HighlightSaveToPhotos(string path,string receiver,string request);
#endif
#if UNITY_EDITOR
        public static Action<string,Action<Result>> EditorSave;
#endif
        public static bool Supported
        {
            get{
#if UNITY_EDITOR
                return EditorSave!=null;
#else
                return Application.platform==RuntimePlatform.IPhonePlayer;
#endif
            }
        }
        public static void Save(string path,Action<Result> finished)
        {
            if(!File.Exists(path)){finished(new Result{status="failed",detail="Export file does not exist"});return;}
#if UNITY_EDITOR
            if(EditorSave!=null){EditorSave(path,finished);return;}
#endif
            if(!Supported){finished(new Result{status="unsupported"});return;}
            if(!instance){instance=new GameObject("JRC Photo Library "+Guid.NewGuid().ToString("N")).AddComponent<HeightHighlightPhotoLibrary>();DontDestroyOnLoad(instance.gameObject);}
            string id=Guid.NewGuid().ToString("N");instance.waiting.Add(id,finished);
#if UNITY_IOS && !UNITY_EDITOR
            JRC_HighlightSaveToPhotos(path,instance.gameObject.name,id);
#endif
        }
        [Preserve] public void OnPhotoLibrarySaved(string json)
        {
            var result=JsonUtility.FromJson<Result>(json);if(result==null||result.request==null||!waiting.TryGetValue(result.request,out var done))return;
            waiting.Remove(result.request);done(result);
        }
    }
}
