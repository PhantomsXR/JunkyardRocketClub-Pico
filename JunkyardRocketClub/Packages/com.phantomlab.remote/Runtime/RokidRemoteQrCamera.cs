using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhantomLab.Remote
{
    // Use the SDK's headset preview, independent of Android camera enumeration.
    // The native callback's pointer is borrowed: copy before returning, decode on a worker.
    public sealed class RokidRemoteQrCamera : IRemoteQrCamera
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void CameraCallback(IntPtr data,int length,ushort width,ushort height,long timestamp);
        static readonly CameraCallback Callback=OnFrame;
        static readonly object Gate=new object();
        static RokidRemoteQrCamera owner;
        RemoteQrFrame pending;
        string error,invalidFrame;
        bool disposed,opened;
        long nextCapture,lastFrame;
        UnityEngine.Android.PermissionCallbacks permissions;
        [DllImport("rokid_openxr_api",CallingConvention=CallingConvention.Cdecl)]static extern int RokidOpenXR_API_OpenCameraPreview(CameraCallback callback);
        [DllImport("rokid_openxr_api",CallingConvention=CallingConvention.Cdecl)]static extern int RokidOpenXR_API_CloseCameraPreview();
        public void Start()
        {
            if(disposed)throw new ObjectDisposedException(nameof(RokidRemoteQrCamera));
            lock(Gate){if(owner!=null&&owner!=this)throw new InvalidOperationException("Rokid camera preview is already in use.");owner=this;}
            if(UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)){Open();return;}
            permissions=new UnityEngine.Android.PermissionCallbacks();
            permissions.PermissionGranted+=_=>{if(!disposed)try{Open();}catch(Exception e){lock(Gate)error=e.Message;}};
            permissions.PermissionDenied+=_=>{lock(Gate)error="需要允许相机权限才能扫码";};
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera,permissions);
        }
        void Open()
        {
            lastFrame=Stopwatch.GetTimestamp();
            // Mark as open before entering native code: a callback may arrive synchronously.
            opened=true;
            int result;
            try{result=RokidOpenXR_API_OpenCameraPreview(Callback);}
            catch{opened=false;throw;}
            if(result!=0){opened=false;throw new InvalidOperationException("Rokid camera preview failed ("+result+").");}
        }
        [AOT.MonoPInvokeCallback(typeof(CameraCallback))]
        static void OnFrame(IntPtr data,int length,ushort width,ushort height,long timestamp)
        {
            // No Unity calls and no exception can cross this native callback boundary.
            try
            {
                lock(Gate)
                {
                    var target=owner;long now=Stopwatch.GetTimestamp();
                    if(target==null||target.disposed||!target.opened)return;
                    if(data==IntPtr.Zero||width<16||height<16||width>4096||height>4096)
                    {target.invalidFrame="invalid frame ("+width+"×"+height+", "+length+" bytes)";return;}
                    int count=width*height;RemoteQrPixelFormat format;int bytes;
                    // Tightly packed grayscale or planar/semi-planar YUV: the first plane is Y.
                    if(length==count||length==count*3/2){format=RemoteQrPixelFormat.Luminance;bytes=count;}
                    else if(length==count*3){format=RemoteQrPixelFormat.RGB24;bytes=length;}
                    else if(length==count*4){format=RemoteQrPixelFormat.RGBA32;bytes=length;}
                    else{target.invalidFrame="unsupported format ("+width+"×"+height+", "+length+" bytes)";return;}
                    target.lastFrame=now;target.invalidFrame=null;
                    if(target.pending.pixels!=null||now<target.nextCapture)return;
                    var copy=new byte[bytes];Marshal.Copy(data,copy,0,bytes);
                    target.pending=new RemoteQrFrame{pixels=copy,width=width,height=height,format=format};
                    target.nextCapture=now+Stopwatch.Frequency/5;
                }
            }
            catch(Exception e){lock(Gate){if(owner!=null)owner.error=e.Message;}}
        }
        public bool TryTakeFrame(out RemoteQrFrame frame)
        {
            lock(Gate)
            {
                if(error!=null)throw new InvalidOperationException(error);
                if(opened&&Stopwatch.GetTimestamp()-lastFrame>Stopwatch.Frequency*8)throw new TimeoutException("Rokid 相机未返回有效画面"+(invalidFrame==null?"":"："+invalidFrame));
                frame=pending;pending=default;return frame.pixels!=null;
            }
        }
        public void Dispose()
        {
            bool close;
            lock(Gate){if(disposed)return;disposed=true;if(owner==this)owner=null;pending=default;close=opened;opened=false;}
            // Native close can wait for a callback; never hold Gate across it.
            if(close)RokidOpenXR_API_CloseCameraPreview();
        }
#else
        public void Start()=>throw new PlatformNotSupportedException("Rokid 扫码需要在头显运行");
        public bool TryTakeFrame(out RemoteQrFrame frame){frame=default;return false;}
        public void Dispose(){}
#endif
    }
}
