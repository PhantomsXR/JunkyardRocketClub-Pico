using System;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
using UnityEngine.Android;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.XR.OpenXR.Features.PICOSupport;
using Unity.XR.PXR;
using UnityEngine.XR;
#endif

namespace JunkyardRocketClub
{
    internal sealed class XRPicoTabletopScanner
    {
        // The scene anchor pose is already in Unity tracking space. SDK 3.4
        // returns the Box3D center and orientation in raw OpenXR coordinates.
        internal static bool TryCreateTabletop(Transform trackingSpace, Guid uuid, Pose anchor,
            Pose box, Vector3 size, out XRPlacementPlane plane)
        {
            plane = default;
            if (uuid == Guid.Empty || !float.IsFinite(size.sqrMagnitude) ||
                size.x <= 0 || size.y <= 0 || size.z <= 0 ||
                !ValidRotation(anchor.rotation) || !ValidRotation(box.rotation))
                return false;

            var boxCenter = new Vector3(box.position.x, box.position.y, -box.position.z);
            var q = box.rotation;
            var rotation = anchor.rotation * new Quaternion(-q.x, -q.y, q.z, q.w);
            var top = anchor.position + anchor.rotation * boxCenter + rotation * Vector3.up * (size.y * .5f);
            var width = trackingSpace.TransformVector(rotation * Vector3.right).magnitude * size.x * .5f;
            var depth = trackingSpace.TransformVector(rotation * Vector3.forward).magnitude * size.z * .5f;
            var bytes = uuid.ToByteArray();
            plane = new XRPlacementPlane
            {
                id = new TrackableId(BitConverter.ToUInt64(bytes, 0), BitConverter.ToUInt64(bytes, 8)),
                pose = new Pose(trackingSpace.TransformPoint(top), trackingSpace.rotation * rotation),
                boundary = new[] { new Vector2(-width, -depth), new Vector2(width, -depth),
                    new Vector2(width, depth), new Vector2(-width, depth) },
                tracking = true
            };
            return XRPlacementPlaneSet.Valid(plane);
        }

        static bool ValidRotation(Quaternion q) =>
            Mathf.Abs(Quaternion.Dot(q, q) - 1f) <= .01f;

#if UNITY_ANDROID && !UNITY_EDITOR && JRC_PICO
        const PxrSenseDataProviderType Provider = PxrSenseDataProviderType.SceneCapture;
        const string SpatialPermission = "com.picovr.permission.SPATIAL_DATA";
        const float MaximumSnapshotAge = 1f;
        readonly List<(Guid uuid, Pose anchor, Pose box, Vector3 size)> tables = new();
        Task worker = Task.CompletedTask;
        CancellationTokenSource scan;
        bool attempted, permissionRequested;
        float snapshotAt = float.NegativeInfinity;

        public void Begin()
        {
            End();
            attempted = false;
        }

        public void End()
        {
            scan?.Cancel();
            ClearSnapshot();
        }

        public void ClearSnapshot()
        {
            tables.Clear();
            snapshotAt = float.NegativeInfinity;
        }

        public void Read(Transform trackingSpace, List<XRPlacementPlane> planes)
        {
            if (!attempted && worker.IsCompleted && XRSettings.isDeviceActive && PICOSceneCapture.isEnable &&
                PXR_Plugin.MixedReality.UPxr_GetSenseDataProviderHandle(Provider) != 0)
            {
                attempted = true;
                if (PXR_Plugin.MixedReality.UPxr_UseMRLegacyApi())
                    return;
                scan = new CancellationTokenSource();
                worker = ReadSceneAsync(scan);
            }

            if (Time.unscaledTime - snapshotAt > MaximumSnapshotAge)
                return;
            foreach (var table in tables)
                if (TryCreateTabletop(trackingSpace, table.uuid, table.anchor, table.box, table.size, out var plane))
                    planes.Add(plane);
        }

        async Task ReadSceneAsync(CancellationTokenSource lifetime)
        {
            var token = lifetime.Token;
            bool ownsProvider = false;
            try
            {
                if (!await EnsurePermissionAsync(token))
                    return;
                if (PXR_MixedReality.GetSenseDataProviderState(Provider, out var state) != PxrResult.SUCCESS ||
                    state != PxrSenseDataProviderState.Running)
                {
                    ownsProvider = true;
                    using var start = CancellationTokenSource.CreateLinkedTokenSource(token);
                    start.CancelAfter(TimeSpan.FromSeconds(8));
                    var result = await PXR_MixedReality.StartSenseDataProvider(Provider, start.Token);
                    if (result != PxrResult.SUCCESS)
                        return;
                }

                while (!token.IsCancellationRequested)
                {
                    if (Application.isFocused)
                    {
                        using var query = CancellationTokenSource.CreateLinkedTokenSource(token);
                        query.CancelAfter(TimeSpan.FromSeconds(2));
                        var result = await PXR_MixedReality.QuerySceneAnchorAsync(query.Token);
                        token.ThrowIfCancellationRequested();
                        ClearSnapshot();
                        if (Application.isFocused && result.result == PxrResult.SUCCESS)
                        {
                            foreach (var entry in result.anchorDictionary)
                                ReadTable(entry.Key, entry.Value);
                            snapshotAt = Time.unscaledTime;
                        }
                    }

                    await Task.Delay(250, token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                Debug.LogWarning("[PICO Scene Capture] Using palm placement. " + error.Message);
            }
            finally
            {
                ClearSnapshot();
                scan = null;
                lifetime.Dispose();
                if (ownsProvider && PICOSceneCapture.isEnable &&
                    PXR_MixedReality.GetSenseDataProviderState(Provider, out var state) == PxrResult.SUCCESS &&
                    state == PxrSenseDataProviderState.Running)
                    PXR_MixedReality.StopSenseDataProvider(Provider);
            }
        }

        async Task<bool> EnsurePermissionAsync(CancellationToken token)
        {
            if (Permission.HasUserAuthorizedPermission(SpatialPermission))
                return true;
            if (permissionRequested)
                return false;

            permissionRequested = true;
            var request = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var cancellation = token.Register(() => request.TrySetCanceled(token));
            PXR_PermissionRequest.RequestUserPermissionMR(
                _ => request.TrySetResult(false), _ => request.TrySetResult(true), _ => request.TrySetResult(false));
            return await request.Task;
        }

        void ReadTable(ulong handle, Guid uuid)
        {
            if (PXR_MixedReality.GetSceneSemanticLabel(handle, out var label) != PxrResult.SUCCESS ||
                label != PxrSemanticLabel.Table ||
                PXR_MixedReality.LocateAnchor(handle, out var position, out var rotation) != PxrResult.SUCCESS ||
                PXR_MixedReality.GetSceneBox3DData(handle, out var boxCenter, out var boxRotation, out var size) != PxrResult.SUCCESS)
                return;

            tables.Add((uuid, new Pose(position, rotation), new Pose(boxCenter, boxRotation), size));
        }
#endif
    }
}
