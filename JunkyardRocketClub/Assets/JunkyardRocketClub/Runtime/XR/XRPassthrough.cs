using UnityEngine;
using UnityEngine.Rendering.Universal;
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
using Unity.XR.CompositionLayers.Layers;
using Unity.XR.CompositionLayers.Services;
using Unity.XR.OpenXR.Features.PICOSupport;
using UnityEngine.Experimental.Rendering;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR.CompositionLayers;
using UnityEngine.XR.OpenXR.NativeTypes;
#endif

namespace JunkyardRocketClub
{
    [DisallowMultipleComponent]
    public sealed class XRPassthrough : MonoBehaviour
    {
        internal static bool PicoRequested(Camera camera)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
            return camera&&camera.TryGetComponent<XRPassthrough>(out var bridge)&&bridge.requested;
#else
            return false;
#endif
        }

        public static void Apply(Camera camera, bool requested)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
            if (!camera) return;
            var bridge = camera.GetComponent<XRPassthrough>();
            if (!bridge && requested) bridge = camera.gameObject.AddComponent<XRPassthrough>();
            if (!bridge) return;
            bridge.requested = requested;
            if (requested) ConfigurePicoCamera(camera);
            else bridge.StopPicoLayer();
#else
            XRQuestPassthrough.Apply(camera, requested);
#endif
        }

        public static void ConfigurePicoCamera(Camera camera)
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        }

#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
        bool requested;
        bool paused;
        string lastFailure;
        float retryAt;
        ulong appliedSession;
        LayerData sceneLayerData;
        BlendType previousSceneBlend;

        void Update()
        {
            if (!requested || paused) return;
            var session = XRSettings.isDeviceActive ? OpenXRLayerUtility.GetXRSession() : 0;
            if (session == 0) { StopPicoLayer(); return; }
            if (appliedSession != 0 && appliedSession != session) StopPicoLayer();
            if (!PassthroughFeature.isExtensionEnable)
            {
                ReportPicoFailure("The XR_FB_passthrough extension is unavailable");
                return;
            }
            // Android window focus and OpenXR session focus can change at different times.
            if (!PassthroughFeature.ReconstructionSessionFocused || Time.realtimeSinceStartup < retryAt) return;
            if (appliedSession == session && PassthroughFeature.EnableVideoSeeThrough) return;
            PassthroughFeature.EnableVideoSeeThrough = true;
            if (!PassthroughFeature.EnableVideoSeeThrough)
            {
                ReportPicoFailure($"Native initialization or layer creation failed; device support={PassthroughFeature.IsPassthroughSupported()}");
                retryAt = Time.realtimeSinceStartup + .5f;
                return;
            }
            // URP has already multiplied the scene RGB by coverage. Keep Unity's
            // managed scene layer in the same mode if it resubmits the flags.
            var layerData = CompositionLayerManager.Instance?.DefaultSceneCompositionLayer?.LayerData;
            if (layerData != sceneLayerData)
            {
                RestoreSceneBlend();
                sceneLayerData = layerData;
                if (sceneLayerData != null)
                {
                    previousSceneBlend = sceneLayerData.BlendTypeDirectly;
                    sceneLayerData.BlendType = BlendType.Premultiply;
                }
            }
            // Enable source alpha even when Unity has no managed scene layer.
            OpenXRLayerUtility.SetDefaultLayerFlags(XrCompositionLayerFlags.SourceAlpha);
            appliedSession = session;
            lastFailure = null;
            var format = XRSettings.eyeTextureDesc.graphicsFormat;
            var details = PicoRenderDetails();
            if (format != GraphicsFormat.None && !GraphicsFormatUtility.HasAlphaChannel(format))
                Debug.LogWarning("[PICO Passthrough] Native layer created, but the eye texture has no alpha channel. " + details, this);
            else
                Debug.Log("[PICO Passthrough] Native underlay created. Scene projection uses premultiplied alpha. " + details, this);
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (paused) StopPicoLayer();
        }

        void ReportPicoFailure(string failure)
        {
            if (lastFailure == failure) return;
            lastFailure = failure;
            Debug.LogWarning("[PICO Passthrough] " + failure + ". " + PicoRenderDetails(), this);
        }

        static string PicoRenderDetails() =>
            $"Graphics={SystemInfo.graphicsDeviceType}; eye format={XRSettings.eyeTextureDesc.graphicsFormat}; preserve alpha={Graphics.preserveFramebufferAlpha}";

        void OnDisable() => StopPicoLayer();

        void RestoreSceneBlend()
        {
            if (sceneLayerData == null) return;
            sceneLayerData.BlendType = previousSceneBlend;
            sceneLayerData = null;
        }

        void StopPicoLayer()
        {
            if (appliedSession != 0)
            {
                if (PassthroughFeature.isExtensionEnable) PassthroughFeature.EnableVideoSeeThrough = false;
                RestoreSceneBlend();
                OpenXRLayerUtility.ClearDefaultLayerFlags();
            }
            appliedSession = 0;
            retryAt = 0;
            lastFailure = null;
        }
#endif
    }
}
