using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
namespace XRObserver.Recording
{
    public sealed class ObserverNativeVideo:IDisposable
    {
#if UNITY_IOS && !UNITY_EDITOR
        IntPtr handle;
        [DllImport("__Internal")]static extern IntPtr XROBS_VideoBegin(string path,int width,int height);
        [DllImport("__Internal")]static extern int XROBS_VideoTryFrame(IntPtr handle,byte[] rgba,float[] pcm,int count);
        [DllImport("__Internal")][return:MarshalAs(UnmanagedType.I1)]static extern bool XROBS_VideoCanAccept(IntPtr handle);
        [DllImport("__Internal")]static extern int XROBS_VideoStatus(IntPtr handle);
        [DllImport("__Internal")]static extern void XROBS_VideoComplete(IntPtr handle);
        [DllImport("__Internal")]static extern void XROBS_VideoRelease(IntPtr handle);
        [DllImport("__Internal")]static extern IntPtr XROBS_VideoError(IntPtr handle);
#elif UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject encoder;
        sbyte[] frameBytes;
#endif
        public ObserverNativeVideo(string path,int width,int height)
        {
#if UNITY_IOS && !UNITY_EDITOR
            handle=XROBS_VideoBegin(path,width,height);if(handle==IntPtr.Zero)throw new IOException(Marshal.PtrToStringAnsi(XROBS_VideoError(IntPtr.Zero)));
#elif UNITY_ANDROID && !UNITY_EDITOR
            frameBytes=new sbyte[checked(width*height*4)];
            encoder=new AndroidJavaObject("com.phantomlab.xrobserver.recording.VideoEncoder",path,width,height);
#else
            throw new PlatformNotSupportedException("Native mobile encoder unavailable on this platform");
#endif
        }
        public void Frame(Texture2D texture,float[] mono)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(!TryFrame(texture,mono))throw new IOException("Encoder queue is full; use the asynchronous export path");
#elif UNITY_ANDROID && !UNITY_EDITOR
            TryFrame(texture,mono);
#endif
        }
        bool completed;
        public bool TryFrame(Texture2D texture,float[] mono)
        {return TryRawFrame(texture.GetRawTextureData<byte>().ToArray(),mono);}
        // Raw buffers let live capture encode on a worker without accessing Unity textures there.
        public bool TryRawFrame(byte[] rgba,float[] mono)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(XROBS_VideoStatus(handle)<0)throw new IOException(Marshal.PtrToStringAnsi(XROBS_VideoError(handle)));
            if(!XROBS_VideoCanAccept(handle))return false;
            int accepted=XROBS_VideoTryFrame(handle,rgba,mono,mono.Length);
            if(accepted<0)throw new IOException(Marshal.PtrToStringAnsi(XROBS_VideoError(handle)));return accepted==1;
#elif UNITY_ANDROID && !UNITY_EDITOR
            CopyAndroidFrame(rgba);encoder.Call("frame",frameBytes,mono);return true;
#else
            throw new PlatformNotSupportedException("Native mobile encoder unavailable on this platform");
#endif
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        void CopyAndroidFrame(byte[] rgba)
        {
            if(rgba.Length!=frameBytes.Length)throw new ArgumentException("Unexpected video buffer size",nameof(rgba));
            // Java byte is signed. Reuse the signed buffer to avoid Unity's
            // deprecated byte[] JNI conversion and its two stack traces per frame.
            Buffer.BlockCopy(rgba,0,frameBytes,0,rgba.Length);
        }
        public bool TryRawFrameAt(byte[] rgba,float[] mono,int frame)
        {CopyAndroidFrame(rgba);encoder.Call("frameAt",frameBytes,mono,frame);return true;}
        public void RawAudioFrame(float[] mono)=>encoder.Call("audioFrame",mono);
#endif
        public void Cancel()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(encoder==null)return;try{encoder.Call("cancel");}finally{encoder.Dispose();encoder=null;}
#else
            Dispose();
#endif
        }
        public void Complete()
        {
#if UNITY_IOS && !UNITY_EDITOR
            XROBS_VideoComplete(handle);
#else
            Dispose();completed=true;
#endif
        }
        public bool Completed
        {
            get{
#if UNITY_IOS && !UNITY_EDITOR
                int state=XROBS_VideoStatus(handle);if(state<0)throw new IOException(Marshal.PtrToStringAnsi(XROBS_VideoError(handle)));return state==2;
#else
                return completed;
#endif
            }
        }
        public void Dispose()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if(handle==IntPtr.Zero)return;var h=handle;handle=IntPtr.Zero;XROBS_VideoRelease(h);
#elif UNITY_ANDROID && !UNITY_EDITOR
            if(encoder==null)return;try{encoder.Call("finish");}finally{encoder.Dispose();encoder=null;}
#endif
        }
    }
}
