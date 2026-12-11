using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
using AOT;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace JunkyardRocketClub
{
#if UNITY_EDITOR
    [UnityEditor.XR.OpenXR.Features.OpenXRFeature(UiName="JRC Quest Workshop Card",BuildTargetGroups=new[]{UnityEditor.BuildTargetGroup.Android},Company="Junkyard Rocket Club",Version="1.0.0",FeatureId="club.jrc.quest-card",OpenxrExtensionStrings="XR_METAX1_spatial_entity_marker XR_EXT_spatial_entity XR_EXT_spatial_marker_tracking XR_EXT_future XR_FB_spatial_entity XR_META_spatial_entity_discovery",Category=UnityEditor.XR.OpenXR.Features.FeatureCategory.Feature)]
#endif
    public sealed class XRQuestCardFeature:OpenXRFeature
    {
        public static string Failure {get;private set;}
        static ulong instanceHandle,sessionHandle,space;static IntPtr originalProc;
        static bool requested,configured,permissionAsked;static volatile bool initialized;static long predicted;
        static Pose latest;static float latestAt=-100;static readonly ConcurrentQueue<Pose> samples=new();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int GetProc(ulong instance,[MarshalAs(UnmanagedType.LPStr)]string name,out IntPtr function);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Poll(ulong instance,IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int Wait(ulong session,IntPtr info,IntPtr state);
        static GetProc getProc;static Poll poll;static Wait wait;
        static readonly GetProc hookedProc=Proc;static readonly Poll hookedPoll=PollEvent;static readonly Wait hookedWait=WaitFrame;
        protected override IntPtr HookGetInstanceProcAddr(IntPtr func)
        {originalProc=func;getProc=Marshal.GetDelegateForFunctionPointer<GetProc>(func);return Marshal.GetFunctionPointerForDelegate(hookedProc);}
        [MonoPInvokeCallback(typeof(GetProc))]static int Proc(ulong instance,string name,out IntPtr function)
        {
            int result=getProc(instance,name,out function);if(result!=0)return result;
            if(name=="xrPollEvent"){poll=Marshal.GetDelegateForFunctionPointer<Poll>(function);function=Marshal.GetFunctionPointerForDelegate(hookedPoll);}
            else if(name=="xrWaitFrame"){wait=Marshal.GetDelegateForFunctionPointer<Wait>(function);function=Marshal.GetFunctionPointerForDelegate(hookedWait);}return result;
        }
        [MonoPInvokeCallback(typeof(Poll))]static int PollEvent(ulong instance,IntPtr data)
        {int result=poll(instance,data);if(result==0&&initialized)Native.OnOpenXrEvent(data);return result;}
        [MonoPInvokeCallback(typeof(Wait))]static int WaitFrame(ulong session,IntPtr info,IntPtr state)
        {int result=wait(session,info,state);if(result==0)Interlocked.Exchange(ref predicted,Marshal.ReadInt64(state,16));return result;}
        protected override bool OnInstanceCreate(ulong instance)
        {instanceHandle=instance;Failure=null;return true;}
        protected override void OnSessionCreate(ulong session){sessionHandle=session;}
        protected override void OnAppSpaceChange(ulong appSpace){space=appSpace;if(initialized)Native.SetBaseSpace(appSpace);}
        protected override void OnSessionDestroy(ulong session){Stop();sessionHandle=0;}
        protected override void OnInstanceDestroy(ulong instance){Stop();instanceHandle=0;}
        static void Stop()
        {if(initialized){initialized=false;Native.ConfigureTrackers(0);Native.ShutdownOpenXr();Native.DestroyGlobalContext();}initialized=configured=requested=false;latestAt=-100;while(samples.TryDequeue(out _)){} }
        public static void Request(bool value)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && !JRC_ROKID && !JRC_PICO && !JRC_SPECTATOR
            RequestAndroid(value);
#endif
        }
#if UNITY_ANDROID
        // Compile the adapter on Android-targeted Editors as well; it is only
        // invoked by the Quest player guard above. This keeps the ABI path checked.
        static void RequestAndroid(bool value)
        {
            requested=value;if(!value){if(initialized&&configured)Native.ConfigureTrackers(0);configured=false;return;}
            if(instanceHandle==0||sessionHandle==0||space==0)return;
            const string permission="com.oculus.permission.USE_SCENE";
            if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission))
            {if(!permissionAsked){permissionAsked=true;UnityEngine.Android.Permission.RequestUserPermission(permission);}return;}
            try
            {
                if(!initialized)
                {
                    var config=new Native.Config{path=Application.persistentDataPath,linear=QualitySettings.activeColorSpace==ColorSpace.Linear};
                    if(Native.CreateGlobalContext(ref config)!=0){Failure="QR 初始化失败";return;}
                    if(Native.InitOpenXr(instanceHandle,sessionHandle,originalProc,space,null,0)!=0){Native.DestroyGlobalContext();Failure="QR OpenXR 不可用";return;}
                    initialized=true;Native.SetTrackingSpacePoseGetter(identityPose);
                    var listener=new Native.Listener{added=onMarker,updated=onMarker,configured=onConfigured};Native.RegisterEventListener(listener);Native.SetTrackersUpdateInterval(150);
                }
                if(!configured){if(!Native.CheckQrCodeTrackingSupported()){Failure="设备不支持 QR 追踪";return;}Native.ConfigureTrackers(2);configured=true;}
                Native.TickGlobalContext((ulong)Math.Max(0,Interlocked.Read(ref predicted)));
                while(samples.TryDequeue(out var pose)){latest=pose;latestAt=Time.unscaledTime;}
            }
            catch(Exception error){Failure=error.Message;requested=false;}
        }
#endif
        public static bool TryRead(out Pose pose){pose=latest;return requested&&Time.unscaledTime-latestAt<.5f;}
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate Pose PoseGetter();
        static readonly PoseGetter identityPose=IdentityPose;
        [MonoPInvokeCallback(typeof(PoseGetter))]static Pose IdentityPose()=>Pose.identity;
        static readonly Native.MarkerCallback onMarker=Marker;static readonly Native.ConfiguredCallback onConfigured=Configured;
        [MonoPInvokeCallback(typeof(Native.ConfiguredCallback))]static void Configured(int result,IntPtr context){if(result!=0)Failure="QR 追踪未就绪："+result;}
        [MonoPInvokeCallback(typeof(Native.MarkerCallback))]static void Marker(ref Native.Trackable marker,IntPtr context)
        {
            if(marker.kind!=2||!marker.tracked||marker.payloadCount>128||marker.payload==IntPtr.Zero)return;
            string payload=Marshal.PtrToStringUTF8(marker.payload,(int)marker.payloadCount)?.TrimEnd('\0');if(payload!=XRWorkshopCard.ReferenceId)return;
            // Match official MRUK's pose and plane-rectangle conversion. The
            // native anchor origin is not assumed to be the code's exact centre.
            var plane=marker.plane;
            if(samples.Count<8)samples.Enqueue(ConvertMarkerPose(marker.pose,new Vector4(plane.x,plane.y,plane.width,plane.height),marker.hasPlane));
        }
        public static Pose ConvertMarkerPose(Pose source,Vector4 rectangle,bool hasPlane)
        {
            var p=source.position;var q=source.rotation;var rotation=new Quaternion(-q.z,q.w,-q.x,q.y);var point=new Vector3(p.x,p.y,-p.z);
            if(hasPlane)point+=rotation*new Vector3(-rectangle.x-rectangle.z*.5f,rectangle.y+rectangle.w*.5f,0);
            return new Pose(point,rotation);
        }
        // The following ABI layouts match the unmodified MRUK 83 generated C API.
        static class Native
        {
            const string Lib="mrutilitykitshared";
            [StructLayout(LayoutKind.Sequential)]internal struct Config {public string path;[MarshalAs(UnmanagedType.U1)]public bool flip,linear;}
            [StructLayout(LayoutKind.Sequential)]internal struct Volume {public Vector3 min,max;}
            [StructLayout(LayoutKind.Sequential)]internal struct Plane {public float x,y,width,height;}
            [StructLayout(LayoutKind.Sequential)]internal struct Trackable
            {public int kind,payloadType;public ulong space,entity;public Guid uuid;public Pose pose;public Volume volume;public Plane plane;public IntPtr boundary,payload;public uint boundaryCount,payloadCount;[MarshalAs(UnmanagedType.U1)]public bool hasVolume,hasPlane,tracked;}
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]internal delegate void MarkerCallback(ref Trackable marker,IntPtr context);
            [UnmanagedFunctionPointer(CallingConvention.Cdecl)]internal delegate void ConfiguredCallback(int result,IntPtr context);
            [StructLayout(LayoutKind.Sequential)]internal struct Listener
            {public IntPtr preRoom,roomAdded,roomUpdated,roomRemoved,sceneAdded,sceneUpdated,sceneRemoved,discovered;public ConfiguredCallback configured;public MarkerCallback added,updated,removed;public IntPtr context;}
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern int CreateGlobalContext(ref Config config);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void DestroyGlobalContext();
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern int InitOpenXr(ulong instance,ulong session,IntPtr proc,ulong space,[In] string[] extensions,uint count);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void ShutdownOpenXr();
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void SetTrackingSpacePoseGetter(PoseGetter getter);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void SetBaseSpace(ulong space);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void OnOpenXrEvent(IntPtr data);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void TickGlobalContext(ulong predictedTime);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void RegisterEventListener(Listener listener);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void ConfigureTrackers(uint mask);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]internal static extern void SetTrackersUpdateInterval(ulong milliseconds);
            [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)][return:MarshalAs(UnmanagedType.U1)]internal static extern bool CheckQrCodeTrackingSupported();
        }
    }
}
