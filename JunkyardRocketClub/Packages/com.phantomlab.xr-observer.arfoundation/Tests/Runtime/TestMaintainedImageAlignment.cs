using UnityEngine;
namespace XRObserver.ARFoundation.Tests
{
    public sealed class TestMaintainedImageAlignment:MaintainedImageObserverAlignment
    {
        public bool sessionTracked=true,imageTracked=true,nativeObservations,anchorsAllowed=true;public int managerAttempts,preparationAttempts,observationAttempts;public Pose image=Pose.identity;
        protected override bool TrackingAvailable=>sessionTracked;
        public Pose? sessionFrame;
        protected override Pose? TrackingFrame=>sessionFrame??base.TrackingFrame;
        protected override bool NativeAnchorsAllowed=>anchorsAllowed;
        protected override void EnsureAnchorManager(){managerAttempts++;base.EnsureAnchorManager();}
        protected override void PrepareObservationProvider(){preparationAttempts++;if(observations)observations.RefreshObservationSubscription();}
        public override bool TryGetObservation(out Pose pose){observationAttempts++;if(nativeObservations)return base.TryGetObservation(out pose);pose=image;return imageTracked;}
    }
}
