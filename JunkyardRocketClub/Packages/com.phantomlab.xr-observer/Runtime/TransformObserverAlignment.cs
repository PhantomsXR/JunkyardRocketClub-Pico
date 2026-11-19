using UnityEngine;
namespace XRObserver
{
    public sealed class TransformObserverAlignment:ObserverAlignmentProvider
    {
        public Transform reference;
        public override bool TryGetObservation(out Pose pose){pose=reference?new Pose(reference.position,reference.rotation):default;return reference;}
    }
}
