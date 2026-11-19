using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
namespace XRObserver.ARFoundation
{
    [Serializable]
    public struct ObserverImageReference
    {
        public string imageName;
        public Pose referenceInImage;
        public Pose ToReference(Pose image) => ObserverReferenceMaintenance.Compose(image, referenceInImage);
    }

    // Reads an app-owned manager. Does not replace its library, enable/disable
    // tracking, request permissions or move the app's XR Origin.
    public sealed class TrackedImageObserverAlignment:ObserverAlignmentProvider
    {
        public ARTrackedImageManager imageManager;public string imageName="shared-reference";
        // Ordered by preference. Empty preserves the original single-image API.
        public ObserverImageReference[] references=Array.Empty<ObserverImageReference>();
        public string SelectedImageName{get;private set;}
        public TrackableId SelectedTrackableId{get;private set;}
        public Guid SelectedReferenceImageId{get;private set;}
        public int TrackedImages{get;private set;}public int LimitedImages{get;private set;}
        public bool ProviderRunning{get;private set;}
        public string CalibrationFailure { get; private set; }
        internal const float SizeToleranceMeters = .0001f;

        public static bool MatchesAuthoredSize(XRReferenceImage image, ObserverMarkerCalibration marker)
        {
            return image.specifySize &&
                Mathf.Abs(image.size.x - marker.sizeMeters.x) <= SizeToleranceMeters &&
                Mathf.Abs(image.size.y - marker.sizeMeters.y) <= SizeToleranceMeters;
        }
        // Native update revisions distinguish a new provider observation from
        // the manager's cached Tracking pose after focus/session recovery.
        public ulong ObservationRevision{get;private set;}
        public ulong SelectedObservationRevision{get;private set;}
        ARTrackedImageManager subscribedManager;
        readonly Dictionary<TrackableId,ulong> revisions=new Dictionary<TrackableId,ulong>();
        public void RefreshObservationSubscription()
        {
            if(subscribedManager==imageManager)return;
            if(subscribedManager)subscribedManager.trackablesChanged.RemoveListener(ImagesChanged);
            subscribedManager=imageManager;revisions.Clear();SelectedObservationRevision=0;
            if(subscribedManager)subscribedManager.trackablesChanged.AddListener(ImagesChanged);
        }
        void ImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> changes)
        {
            foreach(var image in changes.added)revisions[image.trackableId]=++ObservationRevision;
            foreach(var image in changes.updated)revisions[image.trackableId]=++ObservationRevision;
            foreach(var removed in changes.removed)revisions.Remove(removed.Key);
        }
        void OnDestroy(){if(subscribedManager)subscribedManager.trackablesChanged.RemoveListener(ImagesChanged);}
        public override bool TryGetObservation(out Pose pose)
        {
            RefreshObservationSubscription();
            pose=default;CalibrationFailure=null;TrackedImages=LimitedImages=0;ProviderRunning=imageManager&&imageManager.isActiveAndEnabled&&imageManager.subsystem!=null&&imageManager.subsystem.running;
            if(!ProviderRunning)return false;
            foreach(var image in imageManager.trackables){if(image.trackingState==TrackingState.Tracking)TrackedImages++;else if(image.trackingState==TrackingState.Limited)LimitedImages++;}
            if (ReferenceProfile) return TryGetCalibratedObservation(out pose);
            if(references!=null&&references.Length>0)
            {
                foreach(var reference in references)
                    foreach(var image in imageManager.trackables)
                        if(image.trackingState==TrackingState.Tracking&&image.referenceImage.name==reference.imageName)
                        {pose=reference.ToReference(new Pose(image.transform.position,image.transform.rotation));Select(image);return true;}
                return false;
            }
            foreach(var image in imageManager.trackables)if(image.trackingState==TrackingState.Tracking&&image.referenceImage.name==imageName)
            {pose=new Pose(image.transform.position,image.transform.rotation);Select(image);return true;}return false;
        }
        bool TryGetCalibratedObservation(out Pose pose)
        {
            _ = ReferenceIdentity;
            pose = default;
            ARTrackedImage selected = null;
            ObserverMarkerCalibration selectedMarker = default;
            foreach (var image in imageManager.trackables)
            {
                if (image.trackingState != TrackingState.Tracking ||
                    !ReferenceProfile.TryGetMarker(ObserverMarkerKind.Image, image.referenceImage.name, out var marker))
                    continue;
                if (!MatchesAuthoredSize(image.referenceImage, marker))
                {
                    CalibrationFailure = "Tracked image library size does not match the reference profile";
                    continue;
                }
                if (selected && marker.markerId != imageName &&
                    (selectedMarker.markerId == imageName || string.CompareOrdinal(marker.markerId, selectedMarker.markerId) >= 0))
                    continue;

                selected = image;
                selectedMarker = marker;
            }
            if (!selected) return false;
            CalibrationFailure = null;
            pose = selectedMarker.ToReference(new Pose(selected.transform.position, selected.transform.rotation));
            Select(selected);
            return true;
        }

        void Select(ARTrackedImage image){SelectedImageName=image.referenceImage.name;SelectedReferenceImageId=image.referenceImage.guid;SelectedTrackableId=image.trackableId;revisions.TryGetValue(image.trackableId,out var revision);SelectedObservationRevision=revision;}
    }
}
