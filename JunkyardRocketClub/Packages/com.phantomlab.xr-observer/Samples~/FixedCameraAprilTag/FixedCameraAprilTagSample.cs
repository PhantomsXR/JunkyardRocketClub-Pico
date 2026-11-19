using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace XRObserver.Samples.FixedCamera
{
    [DisallowMultipleComponent]
    public sealed class FixedCameraAprilTagSample : MonoBehaviour
    {
        [SerializeField] Camera videoCamera;
        [SerializeField] ObserverReferenceProfile profile;
        [SerializeField] TransformObserverAlignment alignment;
        [SerializeField] Transform referenceRoot;
        [SerializeField] GameObject testOverlay;
        [SerializeField] Shader videoShader;
        [SerializeField, Range(1, 65535)] int port = 17896;

        [Serializable]
        sealed class Frame
        {
            public int version, width, height;
            public float fx, fy, cx, cy, markerSizeMetres, reprojectionPixels;
            public double timestamp;
            public string markerId, status;
            public bool valid;
            public Vector3 position, forward, up;
        }

        FixedCameraFeed feed;
        Texture2D video;
        Material background;
        GameObject videoPlane;
        Frame current;
        double receivedAt;
        int latestGeneration;
        public bool IsCalibrated { get; private set; }
        public int DisplayedFrames { get; private set; }
        public string State { get; private set; } = "waiting_for_camera";
        public TransformObserverAlignment Alignment => alignment;
        public float MarkerRmsPixels => IsCalibrated ? current.reprojectionPixels : float.NaN;

        void OnEnable()
        {
            if (!videoCamera || !profile || !profile.TryGetIdentity(out _) ||
                !alignment || !referenceRoot || !videoShader)
            {
                Debug.LogError("Fixed camera sample is missing a camera, calibration profile or scene binding", this);
                enabled = false;
                return;
            }

            alignment.horizontalOnly = false;
            alignment.SetReferenceProfile(profile);
            SetCalibrated(false, "waiting_for_camera");
            video = new Texture2D(2, 2, TextureFormat.RGB24, false);
            video.wrapMode = TextureWrapMode.Clamp;
            background = new Material(videoShader);
            background.mainTexture = video;
            background.renderQueue = (int)RenderQueue.Background;

            videoPlane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            videoPlane.name = "Rectified camera image";
            videoPlane.transform.SetParent(videoCamera.transform, false);
            Destroy(videoPlane.GetComponent<Collider>());
            videoPlane.GetComponent<MeshRenderer>().sharedMaterial = background;
            videoPlane.SetActive(false);
            feed = new FixedCameraFeed(port);
        }

        void Update()
        {
            if (feed == null) return;
            var packet = feed.TakeLatest();
            if (packet != null && packet.Generation == feed.Generation)
                ApplyPacket(packet);

            if (current != null && (Time.realtimeSinceStartupAsDouble - receivedAt > 1 || latestGeneration != feed.Generation))
            {
                current = null;
                SetCalibrated(false, "camera_disconnected");
                videoPlane.SetActive(false);
            }
            if (current != null) FitViewport(current);
        }

        void ApplyPacket(FixedCameraFeed.Packet packet)
        {
            Frame frame;
            try { frame = JsonUtility.FromJson<Frame>(packet.Metadata); }
            catch (ArgumentException) { return; }

            if (!ValidImage(frame) || !video.LoadImage(packet.Jpeg, markNonReadable: true) ||
                video.width != frame.width || video.height != frame.height)
            {
                current = null;
                SetCalibrated(false, "invalid_camera_frame");
                videoPlane.SetActive(false);
                return;
            }

            current = frame;
            receivedAt = Time.realtimeSinceStartupAsDouble;
            latestGeneration = packet.Generation;
            DisplayedFrames++;
            ConfigureProjection(frame);
            videoPlane.SetActive(true);

            if (!profile.TryGetMarker(ObserverMarkerKind.AprilTag, frame.markerId, out var marker) ||
                !Finite(frame.markerSizeMetres) ||
                Mathf.Abs(marker.sizeMeters.x - frame.markerSizeMetres) > .0001f ||
                Mathf.Abs(marker.sizeMeters.y - frame.markerSizeMetres) > .0001f)
            {
                SetCalibrated(false, "marker_profile_mismatch");
                return;
            }
            if (!frame.valid || !ValidPose(frame))
            {
                SetCalibrated(false, frame.valid ? "invalid_camera_pose" : frame.status);
                return;
            }

            var cameraRotation = Quaternion.LookRotation(frame.forward, frame.up);
            var referenceFromMarker = Quaternion.Inverse(marker.referenceInMarker.rotation);
            var cameraInReference = referenceFromMarker * (frame.position - marker.referenceInMarker.position);
            videoCamera.transform.SetPositionAndRotation(
                referenceRoot.position + referenceRoot.rotation * cameraInReference,
                referenceRoot.rotation * referenceFromMarker * cameraRotation
            );
            SetCalibrated(true, frame.status);
        }

        void SetCalibrated(bool valid, string state)
        {
            if (alignment)
            {
                alignment.reference = valid ? referenceRoot : null;
                if (!valid && alignment.Ready) alignment.ResetReference();
            }
            if (testOverlay && testOverlay.activeSelf != valid) testOverlay.SetActive(valid);
            IsCalibrated = valid;
            if (State != state)
            {
                State = state;
                Debug.Log("Fixed camera AprilTag: " + State, this);
            }
        }

        void ConfigureProjection(Frame f)
        {
            float near = videoCamera.nearClipPlane;
            // OpenCV integer coordinates are pixel centres, while viewport edges
            // are a half pixel beyond them. Both the image quad and projection use that convention.
            float cx = f.cx + .5f, cy = f.cy + .5f;
            float left = -cx * near / f.fx;
            float right = (f.width - cx) * near / f.fx;
            float bottom = (cy - f.height) * near / f.fy;
            float top = cy * near / f.fy;
            videoCamera.projectionMatrix = Matrix4x4.Frustum(left, right, bottom, top, near, videoCamera.farClipPlane);

            float depth = Mathf.Lerp(near, videoCamera.farClipPlane, .9f);
            float scale = depth / near;
            var plane = videoPlane.transform;
            plane.localPosition = new Vector3((left + right) * scale * .5f, (bottom + top) * scale * .5f, depth);
            plane.localScale = new Vector3((right - left) * scale, (top - bottom) * scale, 1);
        }

        void FitViewport(Frame f)
        {
            var target = videoCamera.targetTexture;
            float width = target ? target.width : Screen.width;
            float height = target ? target.height : Screen.height;
            if (width <= 0 || height <= 0) return;
            float aspect = f.width / (float)f.height;
            float screenAspect = width / height;
            float viewWidth = Mathf.Min(1, aspect / screenAspect);
            float viewHeight = Mathf.Min(1, screenAspect / aspect);
            videoCamera.rect = new Rect((1 - viewWidth) / 2, (1 - viewHeight) / 2, viewWidth, viewHeight);
        }

        static bool ValidImage(Frame f) => f != null && f.version == 1 && f.width > 0 && f.width <= 4096 &&
            f.height > 0 && f.height <= 4096 && Finite(f.fx) && Finite(f.fy) && f.fx > 0 && f.fy > 0 &&
            Finite(f.cx) && Finite(f.cy) && f.cx >= 0 && f.cx <= f.width && f.cy >= 0 && f.cy <= f.height;
        static bool ValidPose(Frame f) => Finite(f.position.sqrMagnitude) &&
            Mathf.Abs(f.forward.sqrMagnitude - 1) < .01f && Mathf.Abs(f.up.sqrMagnitude - 1) < .01f &&
            Mathf.Abs(Vector3.Dot(f.forward, f.up)) < .01f && Finite(f.reprojectionPixels) &&
            f.reprojectionPixels >= 0 && f.reprojectionPixels <= 2;
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        void OnDisable()
        {
            feed?.Dispose();
            feed = null;
            current = null;
            SetCalibrated(false, "waiting_for_camera");
            if (videoCamera)
            {
                videoCamera.rect = new Rect(0, 0, 1, 1);
                videoCamera.ResetProjectionMatrix();
            }
            if (videoPlane) Destroy(videoPlane);
            if (background) Destroy(background);
            if (video) Destroy(video);
        }
    }
}
