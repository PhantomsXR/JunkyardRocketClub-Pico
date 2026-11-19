using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using XRObserver.Recording;
namespace JunkyardRocketClub
{
    public sealed class HeightHighlightNativeVideo:IHeightHighlightAsyncVideo
    {
        readonly ObserverNativeVideo encoder;
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]static extern void JRC_HighlightShare(string path);
#endif
        public HeightHighlightNativeVideo(string path,int width,int height){encoder=new ObserverNativeVideo(path,width,height);}
        public void Frame(Texture2D texture,float[] mono)=>encoder.Frame(texture,mono);
        public bool TryFrame(Texture2D texture,float[] mono)=>encoder.TryFrame(texture,mono);
        public bool TryRawFrame(byte[] rgba,float[] mono)=>encoder.TryRawFrame(rgba,mono);
#if UNITY_ANDROID && !UNITY_EDITOR
        public bool TryRawFrameAt(byte[] rgba,float[] mono,int frame)=>encoder.TryRawFrameAt(rgba,mono,frame);
        public void RawAudioFrame(float[] mono)=>encoder.RawAudioFrame(mono);
#endif
        public void Cancel()=>encoder.Cancel();
        public void Complete()=>encoder.Complete();
        public bool Completed=>encoder.Completed;
        public void Dispose()=>encoder.Dispose();
        public static void Share(string path)
        {
            if(!File.Exists(path))throw new FileNotFoundException("Export file no longer exists");
#if UNITY_EDITOR
            UnityEditor.EditorUtility.RevealInFinder(path);
#elif UNITY_IOS
            JRC_HighlightShare(path);
#elif UNITY_ANDROID
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))using(var share=new AndroidJavaClass("com.jrc.HighlightShare"))share.CallStatic("share",activity,path);
#else
            Application.OpenURL(new Uri(Path.GetDirectoryName(path)).AbsoluteUri);
#endif
        }
    }
}
