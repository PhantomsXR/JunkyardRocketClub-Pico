using System;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace XRObserver
{
    public enum ObserverMarkerKind { Image, QrCode, AprilTag }

    [Serializable]
    public struct ObserverMarkerCalibration
    {
        public ObserverMarkerKind kind;
        public string markerId;
        public string markerRevision;
        public Vector2 sizeMeters;
        public Pose referenceInMarker;

        public Pose ToReference(Pose markerInWorld) =>
            ObserverReferenceMaintenance.Compose(markerInWorld, referenceInMarker);

        // Image centre is the origin. +X is right and +Z is toward the top.
        public static Vector3 ImagePoint(Vector2 uvFromTopLeft, Vector2 sizeMeters) =>
            new Vector3((uvFromTopLeft.x - .5f) * sizeMeters.x, 0, (.5f - uvFromTopLeft.y) * sizeMeters.y);
    }

    [Serializable]
    public struct ObserverReferenceIdentity
    {
        public string referenceId;
        public string calibrationId;

        public ObserverReferenceIdentity(string referenceId, string calibrationId)
        {
            this.referenceId = referenceId;
            this.calibrationId = calibrationId;
        }

        public bool IsCalibrated => !string.IsNullOrEmpty(calibrationId);
        public bool IsEmpty => string.IsNullOrEmpty(referenceId) && !IsCalibrated;
        public bool Valid
        {
            get
            {
                if (!ObserverProtocol.Identifier(referenceId)) return false;
                if (!IsCalibrated) return true;
                if (calibrationId.Length != 64) return false;
                foreach (char character in calibrationId)
                    if (!(character >= '0' && character <= '9' || character >= 'a' && character <= 'f'))
                        return false;
                return true;
            }
        }

        public bool Matches(ObserverReferenceIdentity other) =>
            referenceId == other.referenceId &&
            (calibrationId ?? "") == (other.calibrationId ?? "") && Valid;
    }

    [CreateAssetMenu(menuName = "XR Observer/Reference Profile")]
    public sealed class ObserverReferenceProfile : ScriptableObject
    {
        [SerializeField] string referenceId = "shared-reference";
        [SerializeField] string calibrationRevision = "1";
        [SerializeField] ObserverMarkerCalibration[] markers = Array.Empty<ObserverMarkerCalibration>();

        // Runtime integrations can construct the same definition without an authored Unity asset.
        public static ObserverReferenceProfile Create(string referenceId, string calibrationRevision,
            params ObserverMarkerCalibration[] markers)
        {
            var profile = CreateInstance<ObserverReferenceProfile>();
            profile.referenceId = referenceId;
            profile.calibrationRevision = calibrationRevision;
            profile.markers = markers?.ToArray();
            if (profile.TryGetIdentity(out _)) return profile;
            if (Application.isPlaying) Destroy(profile); else DestroyImmediate(profile);
            throw new ArgumentException("Invalid observer reference profile");
        }

        public bool TryGetMarker(ObserverMarkerKind kind, string markerId, out ObserverMarkerCalibration marker)
        {
            if (markers != null)
                foreach (var candidate in markers)
                    if (candidate.kind == kind && candidate.markerId == markerId)
                    {
                        marker = candidate;
                        return true;
                    }

            marker = default;
            return false;
        }

        public bool TryGetIdentity(out ObserverReferenceIdentity identity)
        {
            identity = default;
            if (!ObserverProtocol.Identifier(referenceId) || !ObserverProtocol.Identifier(calibrationRevision) ||
                markers == null || markers.Length == 0 || markers.Length > 64)
                return false;

            var sorted = markers.OrderBy(marker => marker.kind)
                .ThenBy(marker => marker.markerId, StringComparer.Ordinal);
            var canonical = new StringBuilder("xr-observer-reference/1");
            void Field(string value) => canonical.Append('\n').Append(value);
            // Encode IEEE-754 bits rather than runtime-dependent decimal formatting.
            void Number(float value) => Field(BitConverter.SingleToInt32Bits(value == 0f ? 0f : value)
                .ToString("x8", CultureInfo.InvariantCulture));

            Field(referenceId);
            Field(calibrationRevision);
            ObserverMarkerCalibration? previous = null;
            foreach (var marker in sorted)
            {
                var size = marker.sizeMeters;
                var pose = marker.referenceInMarker;
                var q = pose.rotation;
                if (!Enum.IsDefined(typeof(ObserverMarkerKind), marker.kind) ||
                    !ObserverProtocol.Identifier(marker.markerId, 128, true) ||
                    !ObserverProtocol.Identifier(marker.markerRevision) ||
                    !ObserverProtocol.Finite(size.x) || !ObserverProtocol.Finite(size.y) || size.x <= 0 || size.y <= 0 ||
                    !ObserverProtocol.Pose(pose.position, q, Vector3.one) || Mathf.Abs(Quaternion.Dot(q, q) - 1f) > .0001f ||
                    previous is ObserverMarkerCalibration last && last.kind == marker.kind && last.markerId == marker.markerId)
                    return false;

                previous = marker;
                // Unit quaternions q and -q represent the same orientation.
                if (q.w < 0 || q.w == 0 && (q.x < 0 || q.x == 0 && (q.y < 0 || q.y == 0 && q.z < 0)))
                    q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                Field(marker.kind switch
                {
                    ObserverMarkerKind.Image => "image",
                    ObserverMarkerKind.QrCode => "qr",
                    ObserverMarkerKind.AprilTag => "apriltag",
                    _ => throw new ArgumentOutOfRangeException(nameof(marker.kind))
                });
                Field(marker.markerId);
                Field(marker.markerRevision);
                Number(size.x); Number(size.y);
                Number(pose.position.x); Number(pose.position.y); Number(pose.position.z);
                Number(q.x); Number(q.y); Number(q.z); Number(q.w);
            }

            identity = new ObserverReferenceIdentity(referenceId, ObserverProtocol.Hash(canonical.ToString()));
            return true;
        }
    }
}
