using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class HeightHighlightNativeVideo:IHeightHighlightAsyncVideo
    {
#if UNITY_IOS && !UNITY_EDITOR
        IntPtr handle;
        [DllImport("__Internal")]static extern IntPtr JRC_HighlightBegin(string path,int width,int height);
        [DllImport("__Internal")]static extern int JRC_HighlightTryFrame(IntPtr handle,byte[] rgba,float[] pcm,int count);
        [DllImport("__Internal")][return:MarshalAs(UnmanagedType.I1)]static extern bool JRC_HighlightCanAccept(IntPtr handle);
        [DllImport("__Internal")]static extern int JRC_HighlightStatus(IntPtr handle);
        [DllImport("__Internal")]static extern void JRC_HighlightComplete(IntPtr handle);
        [DllImport("__Internal")]static extern void JRC_HighlightRelease(IntPtr handle);
        [DllImport("__Internal")]static extern IntPtr JRC_HighlightError(IntPtr handle);
        [DllImport("__Internal")]static extern void JRC_HighlightShare(string path);
#elif UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject encoder;
#endif
        public HeightHighlightNativeVideo(string path,int width,int height)
        {
#if UNITY_IOS && !UNITY_EDITOR
            handle=JRC_HighlightBegin(path,width,height);if(handle==IntPtr.Zero)throw new IOException(Marshal.PtrToStringAnsi(JRC_HighlightError(IntPtr.Zero)));
#elif UNITY_ANDROID && !UNITY_EDITOR
            encoder=new AndroidJavaObject("com.jrc.HighlightEncoder",path,width,height);
#else
            throw new PlatformNotSupportedException("Native mobile encoder unavailable on this platform");
#endif
        }
        public void Frame(Texture2D texture,float[] mono)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(!TryFrame(texture,mono))throw new IOException("Encoder queue is full; use the asynchronous export path");
#elif UNITY_ANDROID && !UNITY_EDITOR
            encoder.Call("frame",texture.GetRawTextureData<byte>().ToArray(),mono);
#endif
        }
        bool completed;
        public bool TryFrame(Texture2D texture,float[] mono)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(JRC_HighlightStatus(handle)<0)throw new IOException(Marshal.PtrToStringAnsi(JRC_HighlightError(handle)));
            if(!JRC_HighlightCanAccept(handle))return false;
            int accepted=JRC_HighlightTryFrame(handle,texture.GetRawTextureData<byte>().ToArray(),mono,mono.Length);
            if(accepted<0)throw new IOException(Marshal.PtrToStringAnsi(JRC_HighlightError(handle)));return accepted==1;
#else
            Frame(texture,mono);return true;
#endif
        }
        public void Complete()
        {
#if UNITY_IOS && !UNITY_EDITOR
            JRC_HighlightComplete(handle);
#else
            Dispose();completed=true;
#endif
        }
        public bool Completed
        {
            get{
#if UNITY_IOS && !UNITY_EDITOR
                int state=JRC_HighlightStatus(handle);if(state<0)throw new IOException(Marshal.PtrToStringAnsi(JRC_HighlightError(handle)));return state==2;
#else
                return completed;
#endif
            }
        }
        public void Dispose()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(handle==IntPtr.Zero)return;var h=handle;handle=IntPtr.Zero;JRC_HighlightRelease(h);
#elif UNITY_ANDROID && !UNITY_EDITOR
            if(encoder==null)return;try{encoder.Call("finish");}finally{encoder.Dispose();encoder=null;}
#endif
        }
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
