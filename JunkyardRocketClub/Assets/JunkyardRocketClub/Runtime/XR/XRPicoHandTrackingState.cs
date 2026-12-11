using System;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Hands.OpenXR.NativeInterop;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.NativeTypes;

namespace JunkyardRocketClub
{
#if UNITY_EDITOR
    [UnityEditor.XR.OpenXR.Features.OpenXRFeature(
        UiName = "JRC Pico Hand Tracking State",
        BuildTargetGroups = new[] { UnityEditor.BuildTargetGroup.Android },
        Company = "Junkyard Rocket Club",
        Version = "1.0.0",
        FeatureId = "club.jrc.pico-hand-tracking-state",
        OpenxrExtensionStrings = HandTracking.extensionString,
        Priority = -101)]
#endif
    public sealed class XRPicoHandTrackingState : OpenXRHandTrackingFeature
    {
        bool? leftActive, rightActive;

        [StructLayout(LayoutKind.Sequential)]
        struct TrackerCreateInfo
        {
            public XrStructureType type;
            public IntPtr next;
            public XrHandEXT hand;
            public XrHandJointSetEXT jointSet;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct JointLocations
        {
            public XrStructureType type;
            public IntPtr next;
            public uint active;
            public uint count;
            public IntPtr joints;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate XrResult GetProc(ulong instance, [MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr function);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate XrResult Create(ulong session, IntPtr info, out ulong tracker);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate XrResult Locate(ulong tracker, IntPtr info, IntPtr locations);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate XrResult Destroy(ulong tracker);

        static GetProc getProc;
        static Create create;
        static Locate locate;
        static Destroy destroy;
        static readonly GetProc GetProcHook = Intercept;
        static readonly Create CreateHook = CreateTracker;
        static readonly Locate LocateHook = LocateJoints;
        static readonly Destroy DestroyHook = DestroyTracker;
        static ulong leftTracker, rightTracker;
        static bool? leftPositionTracked, rightPositionTracked;
        static readonly int JointSize = Marshal.SizeOf<XrHandJointLocationEXT>();

        protected override IntPtr HookGetInstanceProcAddr(IntPtr func)
        {
            if (!XRDisplayPolicy.PicoDevice || func == IntPtr.Zero) return func;
            getProc = Marshal.GetDelegateForFunctionPointer<GetProc>(func);
            return Marshal.GetFunctionPointerForDelegate(GetProcHook);
        }

        [MonoPInvokeCallback(typeof(GetProc))]
        static XrResult Intercept(ulong instance, string name, out IntPtr function)
        {
            var result = getProc(instance, name, out function);
            if (result != XrResult.Success || function == IntPtr.Zero) return result;
            switch (name)
            {
                case "xrCreateHandTrackerEXT":
                    create = Marshal.GetDelegateForFunctionPointer<Create>(function);
                    function = Marshal.GetFunctionPointerForDelegate(CreateHook);
                    break;
                case "xrLocateHandJointsEXT":
                    locate = Marshal.GetDelegateForFunctionPointer<Locate>(function);
                    function = Marshal.GetFunctionPointerForDelegate(LocateHook);
                    break;
                case "xrDestroyHandTrackerEXT":
                    destroy = Marshal.GetDelegateForFunctionPointer<Destroy>(function);
                    function = Marshal.GetFunctionPointerForDelegate(DestroyHook);
                    break;
            }
            return result;
        }

        [MonoPInvokeCallback(typeof(Create))]
        static XrResult CreateTracker(ulong session, IntPtr info, out ulong tracker)
        {
            var result = create(session, info, out tracker);
            if (result == XrResult.Success && info != IntPtr.Zero)
            {
                var hand = Marshal.PtrToStructure<TrackerCreateInfo>(info).hand;
                if (hand == XrHandEXT.Left) { leftTracker = tracker; leftPositionTracked = null; }
                else if (hand == XrHandEXT.Right) { rightTracker = tracker; rightPositionTracked = null; }
            }
            return result;
        }

        [MonoPInvokeCallback(typeof(Locate))]
        static XrResult LocateJoints(ulong tracker, IntPtr info, IntPtr locations)
        {
            var result = locate(tracker, info, locations);
            if (tracker == 0 || (tracker != leftTracker && tracker != rightTracker)) return result;
            bool tracked = result == XrResult.Success && locations != IntPtr.Zero &&
                HasTrackedAnchor(Marshal.PtrToStructure<JointLocations>(locations));
            bool left = tracker == leftTracker;
            ref var previous = ref (left ? ref leftPositionTracked : ref rightPositionTracked);
#if DEVELOPMENT_BUILD || JRC_PICO_DEVICE_TEST
            if (previous != tracked)
                UnityEngine.Debug.Log($"[PICO Hands] {(left ? "left" : "right")} tracked anchor={tracked}");
#endif
            previous = tracked;
            return result;
        }

        static bool HasTrackedAnchor(JointLocations locations) =>
            locations.active != 0 && locations.joints != IntPtr.Zero &&
            (PositionTracked(locations, XrHandJointEXT.Wrist) || PositionTracked(locations, XrHandJointEXT.Palm));

        static bool PositionTracked(JointLocations locations, XrHandJointEXT joint)
        {
            if ((uint)joint >= locations.count) return false;
            // OpenXR places the location flag mask at the start of each joint.
            var flags = (XrSpaceLocationFlags)Marshal.ReadInt64(locations.joints, (int)joint * JointSize);
            const XrSpaceLocationFlags observed = XrSpaceLocationFlags.PositionValid | XrSpaceLocationFlags.PositionTracked;
            return (flags & observed) == observed;
        }

        [MonoPInvokeCallback(typeof(Destroy))]
        static XrResult DestroyTracker(ulong tracker)
        {
            var result = destroy(tracker);
            if (result == XrResult.Success && tracker != 0)
            {
                if (tracker == leftTracker) { leftTracker = 0; leftPositionTracked = false; }
                if (tracker == rightTracker) { rightTracker = 0; rightPositionTracked = false; }
            }
            return result;
        }

        protected override bool OnInstanceCreate(ulong instance) =>
            XRDisplayPolicy.PicoDevice &&
            OpenXRRuntime.IsExtensionEnabled(HandTracking.extensionString) &&
            base.OnInstanceCreate(instance);

        internal bool AllowsTracking(bool left) =>
            (left ? leftActive : rightActive) != false &&
            (left ? leftPositionTracked : rightPositionTracked) != false;

        protected override void OnLocateHandJointsResult(XrHandEXT hand, XrStructureChain outputChain,
            XrResult result, bool isActive)
        {
            SetActive(hand, result == XrResult.Success && isActive);
        }

        protected override void OnHandTrackerDestroyed(XrHandEXT hand, XrResult result) => SetActive(hand, false);

        protected override void OnSessionBegin(ulong session)
        {
            leftActive = rightActive = null;
            leftPositionTracked = rightPositionTracked = null;
        }

        protected override void OnSessionEnd(ulong session) => leftActive = rightActive = false;

        protected override void OnInstanceDestroy(ulong instance)
        {
            leftTracker = rightTracker = 0;
            leftPositionTracked = rightPositionTracked = null;
            base.OnInstanceDestroy(instance);
        }

        void SetActive(XrHandEXT hand, bool active)
        {
            if (hand == XrHandEXT.Left) leftActive = active;
            else if (hand == XrHandEXT.Right) rightActive = active;
        }
    }
}
