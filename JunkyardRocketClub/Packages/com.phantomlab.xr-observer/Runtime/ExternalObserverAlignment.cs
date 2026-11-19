using UnityEngine;
namespace XRObserver
{
    public sealed class ExternalObserverAlignment:ObserverAlignmentProvider
    {
        public Pose referenceInMarker=Pose.identity;public float maximumObservationAge=.3f;
        Pose latest;float received=float.NegativeInfinity;
        // SDK adapter submits Unity-world marker poses, not native right-handed poses.
        public void SubmitUnityWorldPose(Pose marker)
        {
            if (ReferenceProfile) throw new System.InvalidOperationException("Submit a named marker when a reference profile is assigned");
            Submit(ObserverReferenceMaintenance.Compose(marker, referenceInMarker));
        }

        public bool TrySubmitUnityWorldPose(ObserverMarkerKind kind, string markerId, Pose markerInWorld)
        {
            if (!ReferenceProfile || !ReferenceProfile.TryGetMarker(kind, markerId, out var marker) ||
                !ObserverProtocol.Pose(markerInWorld.position, markerInWorld.rotation, Vector3.one))
                return false;

            _ = ReferenceIdentity; // Reject an invalid authored profile before accepting a pose.
            Submit(marker.ToReference(markerInWorld));
            return true;
        }

        void Submit(Pose reference)
        {
            latest = reference;
            received = Time.unscaledTime;
        }

        public override void ResetReference()
        {
            base.ResetReference();
            received = float.NegativeInfinity;
        }
        public override bool TryGetObservation(out Pose pose){pose=latest;return Time.unscaledTime-received<=maximumObservationAge;}
    }

}
