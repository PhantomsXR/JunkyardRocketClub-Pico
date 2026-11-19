using UnityEngine;
namespace XRObserver
{
    // Application-owned visual capture. Identity, sequencing, events and transport
    // remain in ObserverPublisher/Host. No gameplay simulation runs in a viewer.
    public abstract class ObserverSceneSource:MonoBehaviour
    {
        public abstract ObserverEntityState[] CaptureObserverEntities(Pose reference);
    }
}
