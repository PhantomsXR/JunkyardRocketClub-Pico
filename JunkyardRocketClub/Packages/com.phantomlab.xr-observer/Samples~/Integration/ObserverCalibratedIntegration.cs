using System;
using System.Threading.Tasks;
using UnityEngine;

namespace XRObserver.Samples
{
    // The application owns the player UI and the tracking provider.
    // Assign the same profile asset in the host and viewer scenes.
    public sealed class ObserverCalibratedIntegration : MonoBehaviour
    {
        [SerializeField] ObserverReferenceProfile profile;
        [SerializeField] ObserverHost host;
        [SerializeField] ObserverViewer viewer;
        [SerializeField] ExternalObserverAlignment externalMarkerProvider;

        public Task StartHosting(string password = null)
        {
            if (!host || !profile || !profile.TryGetIdentity(out var identity))
                throw new InvalidOperationException("Assign a host and a valid reference profile");

            host.ReferenceIdentity = identity;
            return host.StartHosting(password);
        }

        public Task ConnectViewer(string invite, string password = null)
        {
            if (!viewer || !viewer.alignment || !profile ||
                !profile.TryGetIdentity(out var identity) || !identity.Matches(viewer.alignment.ReferenceIdentity))
                throw new InvalidOperationException("Configure the viewer alignment with the same reference profile");

            viewer.mode = ObserverViewMode.AlignedMixedReality;
            return viewer.Connect(invite, password);
        }

        // Call when the platform SDK delivers a QR pose in Unity world space.
        public bool OnQrTracked(string payload, Pose markerInUnityWorld)
        {
            return externalMarkerProvider &&
                externalMarkerProvider.TrySubmitUnityWorldPose(ObserverMarkerKind.QrCode, payload, markerInUnityWorld);
        }
    }
}
