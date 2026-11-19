using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Collections;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
namespace XRObserver.ARFoundation.Tests
{
    public sealed class ObserverImageTestSubsystem:XRImageTrackingSubsystem
    {
        public sealed class TestProvider:Provider
        {
            public override void Start(){}public override void Stop(){}public override void Destroy(){}
            public override RuntimeReferenceImageLibrary imageLibrary{set{}}
            public override RuntimeReferenceImageLibrary CreateRuntimeLibrary(XRReferenceImageLibrary library)=>new TestLibrary();
            public override TrackableChanges<XRTrackedImage> GetChanges(XRTrackedImage value,Allocator allocator)=>new TrackableChanges<XRTrackedImage>(0,0,0,allocator);
        }
        public sealed class TestLibrary:RuntimeReferenceImageLibrary
        {
            public override int count=>0;
            protected override XRReferenceImage GetReferenceImageAt(int index)=>throw new IndexOutOfRangeException();
        }
    }
    public class ObserverImageRecoveryTests
    {
        [Test]
        public void CalibratedImageRequiresAuthoredPhysicalDimensions()
        {
            var marker = new ObserverMarkerCalibration { sizeMeters = new Vector2(.15f, .095f) };
            XRReferenceImage Image(Vector2? size) => new XRReferenceImage(default, default, size, "card", null);
            Assert.That(TrackedImageObserverAlignment.MatchesAuthoredSize(Image(marker.sizeMeters), marker), Is.True);
            Assert.That(TrackedImageObserverAlignment.MatchesAuthoredSize(Image(null), marker), Is.False);
            Assert.That(TrackedImageObserverAlignment.MatchesAuthoredSize(Image(marker.sizeMeters * 1.01f), marker), Is.False);
        }

        [UnityTest]public IEnumerator ProviderPreparationOverlapsLocalizationWithoutAcceptingUntrackedPoses()
        {
            var root=new GameObject("Provider warmup");
            try
            {
                var source=root.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;source.sessionTracked=false;source.anchorsAllowed=false;
                typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{true});
                for(int i=0;i<20;i++)source.TickReference(i*.05f);
                Assert.AreEqual(20,source.preparationAttempts);Assert.AreEqual(0,source.observationAttempts);Assert.False(source.Ready);Assert.AreEqual(0,source.Alignment.WindowSamples);
                source.sessionTracked=true;for(int i=20;i<40;i++)source.TickReference(i*.05f);
                Assert.True(source.Ready);Assert.Greater(source.observationAttempts,0);
                source.requested=false;int prepared=source.preparationAttempts;source.TickReference(3);Assert.AreEqual(prepared,source.preparationAttempts);
                source.requested=true;typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{false});
                source.TickReference(4);Assert.AreEqual(prepared,source.preparationAttempts,"Do not start providers while unfocused");
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return null;
        }
        [UnityTest]public IEnumerator SameReferenceNativeIdChurnDoesNotRestartStableAcquisition()
        {
            const string id="observer-image-id-churn-test";
            XRImageTrackingSubsystemDescriptor.Register(new XRImageTrackingSubsystemDescriptor.Cinfo{id=id,providerType=typeof(ObserverImageTestSubsystem.TestProvider),subsystemTypeOverride=typeof(ObserverImageTestSubsystem)});
            var descriptors=new List<XRImageTrackingSubsystemDescriptor>();SubsystemManager.GetSubsystemDescriptors(descriptors);
            var subsystem=descriptors.First(d=>d.id==id).Create();subsystem.imageLibrary=new ObserverImageTestSubsystem.TestLibrary();subsystem.Start();
            var root=new GameObject("Image churn origin",typeof(XROrigin));
            ObserverReferenceProfile wrong = null, calibrated = null;
            try
            {
                var manager=root.AddComponent<ARTrackedImageManager>();typeof(ARTrackedImageManager).BaseType.BaseType.GetProperty("subsystem").GetSetMethod(true).Invoke(manager,new object[]{subsystem});
                var image=new GameObject("Reference").AddComponent<ARTrackedImage>();image.transform.SetParent(root.transform,false);
                var reference=new XRReferenceImage(new UnityEngine.XR.ARSubsystems.SerializableGuid(1,1),default,new Vector2(.15f,.095f),"shared-reference",null);
                typeof(ARTrackedImage).GetProperty("referenceImage").GetSetMethod(true).Invoke(image,new object[]{reference});
                var trackables=(Dictionary<TrackableId,ARTrackedImage>)typeof(ARTrackedImageManager).BaseType.GetField("m_Trackables",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(manager);
                var raw=root.AddComponent<TrackedImageObserverAlignment>();raw.enabled=false;raw.imageManager=manager;
                var source=root.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;source.nativeObservations=true;source.observations=raw;source.anchorsAllowed=false;source.retainInTrackedSession=true;source.sessionFrame=Pose.identity;
                source.Alignment.UseRobustWindow=true;source.Alignment.MinimumSeconds=.45f;source.Alignment.MaximumGap=.25f;
                typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{true});
                void Sample(int tick,Vector3 point)
                {
                    trackables.Clear();var data=new XRTrackedImage(new TrackableId((ulong)(tick/3+1),1),reference.guid,Pose.identity,reference.size,TrackingState.Tracking,IntPtr.Zero);
                    typeof(ARTrackedImage).BaseType.GetMethod("SetSessionRelativeData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(image,new object[]{data});trackables.Add(data.trackableId,image);image.transform.position=point;
                    manager.trackablesChanged.Invoke(new ARTrackablesChangedEventArgs<ARTrackedImage>(null,new ReadOnlyList<ARTrackedImage>(new List<ARTrackedImage>{image}),null));source.TickReference(tick*.05f);
                }
                float readyAt=-1;for(int i=0;i<=12;i++){Sample(i,Vector3.zero);if(source.Ready&&readyAt<0)readyAt=i*.05f;}
                Assert.True(source.Ready,"The same physical reference with a fresh native ID every 150ms must still qualify its unchanged pose");
                Assert.GreaterOrEqual(readyAt,.45f);Assert.LessOrEqual(readyAt,.6f);
                Debug.Log("IMAGE_ID_CHURN_REGRESSION_READY_SECONDS="+readyAt.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                source.ResetReference();
                for(int i=20;i<=24;i++)Sample(i,Vector3.zero);
                for(int i=25;i<=28;i++)Sample(i,Vector3.right*.3f);
                Assert.False(source.Ready,"ID churn must not permit a moved reference to skip the original stability checks");
                for(int i=29;i<=46;i++)Sample(i,Vector3.right*.3f);
                Assert.True(source.Ready);Assert.Less(Vector3.Distance(source.Alignment.Pose.position,Vector3.right*.3f),.00001f);
                source.ResetReference();for(int i=60;i<=65;i++)Sample(i,Vector3.zero);
                reference=new XRReferenceImage(new UnityEngine.XR.ARSubsystems.SerializableGuid(2,1),default,new Vector2(.15f,.095f),"shared-reference",null);
                typeof(ARTrackedImage).GetProperty("referenceImage").GetSetMethod(true).Invoke(image,new object[]{reference});
                for(int i=66;i<=70;i++)Sample(i,Vector3.zero);
                Assert.False(source.Ready,"A different reference-image GUID must not inherit the first image's stability duration");
                for(int i=71;i<=84;i++)Sample(i,Vector3.zero);
                Assert.True(source.Ready);

                var marker = new ObserverMarkerCalibration
                {
                    kind = ObserverMarkerKind.Image, markerId = reference.name, markerRevision = "1",
                    sizeMeters = reference.size * 1.02f,
                    referenceInMarker = new Pose(Vector3.right * .04f, Quaternion.identity)
                };
                wrong = ObserverReferenceProfile.Create("fixture-board", "1", marker);
                raw.SetReferenceProfile(wrong);
                for (int i = 85; i <= 100; i++) Sample(i, Vector3.zero);
                Assert.False(source.Ready, "The new profile cannot reuse the retained pose or match an incorrectly sized library entry");
                Assert.That(raw.CalibrationFailure, Is.Not.Null);

                marker.sizeMeters = reference.size;
                calibrated = ObserverReferenceProfile.Create("fixture-board", "1", marker);
                raw.SetReferenceProfile(calibrated);
                for (int i = 101; i <= 116; i++) Sample(i, Vector3.zero);
                Assert.True(source.Ready);
                Assert.That(source.ReferenceIdentity.Matches(raw.ReferenceIdentity), Is.True);
                Assert.That(Vector3.Distance(source.Alignment.Pose.position, Vector3.right * .04f), Is.LessThan(.00001f));
            }
            finally
            {
                UnityEngine.Object.Destroy(root);
                UnityEngine.Object.Destroy(wrong);
                UnityEngine.Object.Destroy(calibrated);
                subsystem.Destroy();
            }
            yield return null;
        }
        [UnityTest]public IEnumerator RecoveryRequiresNativeObservationAfterResume()
        {
            const string id="observer-image-recovery-test";
            XRImageTrackingSubsystemDescriptor.Register(new XRImageTrackingSubsystemDescriptor.Cinfo{id=id,providerType=typeof(ObserverImageTestSubsystem.TestProvider),subsystemTypeOverride=typeof(ObserverImageTestSubsystem)});
            var descriptors=new List<XRImageTrackingSubsystemDescriptor>();SubsystemManager.GetSubsystemDescriptors(descriptors);
            var subsystem=descriptors.First(d=>d.id==id).Create();subsystem.imageLibrary=new ObserverImageTestSubsystem.TestLibrary();subsystem.Start();
            var root=new GameObject("Image recovery origin",typeof(XROrigin));
            try
            {
                var manager=root.AddComponent<ARTrackedImageManager>();
                typeof(ARTrackedImageManager).BaseType.BaseType.GetProperty("subsystem").GetSetMethod(true).Invoke(manager,new object[]{subsystem});
                var image=new GameObject("Reference image").AddComponent<ARTrackedImage>();image.transform.SetParent(root.transform,false);
                var reference=new XRReferenceImage(new UnityEngine.XR.ARSubsystems.SerializableGuid(1,1),default,new Vector2(.15f,.095f),"shared-reference",null);
                var data=new XRTrackedImage(new TrackableId(1,1),reference.guid,Pose.identity,reference.size,TrackingState.Tracking,IntPtr.Zero);
                typeof(ARTrackedImage).BaseType.GetMethod("SetSessionRelativeData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(image,new object[]{data});
                typeof(ARTrackedImage).GetProperty("referenceImage").GetSetMethod(true).Invoke(image,new object[]{reference});
                var trackables=(Dictionary<TrackableId,ARTrackedImage>)typeof(ARTrackedImageManager).BaseType.GetField("m_Trackables",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(manager);trackables.Add(data.trackableId,image);
                var raw=root.AddComponent<TrackedImageObserverAlignment>();raw.enabled=false;raw.imageManager=manager;
                var source=root.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;source.nativeObservations=true;source.observations=raw;
                source.anchorManager=root.AddComponent<ARAnchorManager>();source.anchorManager.enabled=false;source.Alignment.MinimumSeconds=.3f;
                var focus=typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance);focus.Invoke(source,new object[]{true});
                void Acquire(float start){for(int i=0;i<9;i++)source.TickReference(start+i*.05f);}
                void UpdateImage()=>manager.trackablesChanged.Invoke(new ARTrackablesChangedEventArgs<ARTrackedImage>(null,new ReadOnlyList<ARTrackedImage>(new List<ARTrackedImage>{image}),null));
                Acquire(0);Assert.False(source.Ready,"A cached Tracking object is not a new native observation");
                UpdateImage();Acquire(.5f);Assert.True(source.Ready,"A fresh provider update starts the original stable acquisition");Assert.AreEqual(1ul,raw.SelectedObservationRevision);
                focus.Invoke(source,new object[]{false});UpdateImage();Acquire(1);Assert.False(source.Ready);
                focus.Invoke(source,new object[]{true});Acquire(1.5f);Assert.False(source.Ready,"Updates received while unfocused cannot bypass recovery");
                UpdateImage();Acquire(2);Assert.True(source.Ready);
                source.sessionTracked=false;source.TickReference(2.5f);source.sessionTracked=true;Acquire(2.6f);Assert.False(source.Ready,"Session recovery also rejects the last cached pose");
                UpdateImage();Acquire(3.1f);Assert.True(source.Ready);
                source.ResetReference();source.sessionTracked=false;source.TickReference(3.6f);UpdateImage();
                source.sessionTracked=true;Acquire(3.7f);Assert.True(source.Ready,"The first native image event during localization is retained by the early subscription");
                source.ResetReference();manager.trackablesChanged.Invoke(new ARTrackablesChangedEventArgs<ARTrackedImage>(null,null,new ReadOnlyList<KeyValuePair<TrackableId,ARTrackedImage>>(new List<KeyValuePair<TrackableId,ARTrackedImage>>{new KeyValuePair<TrackableId,ARTrackedImage>(image.trackableId,image)})));
                Acquire(4.2f);Assert.False(source.Ready,"Removed image revisions cannot qualify a cached object");Assert.AreEqual(0ul,raw.SelectedObservationRevision);
                source.retainInTrackedSession=true;source.sessionFrame=Pose.identity;source.ResetReference();UpdateImage();Acquire(4.8f);Assert.True(source.Ready&&source.HasSessionReference);
                var established=source.Alignment.Pose;int epoch=source.ReferenceEpoch;trackables.Remove(image.trackableId);
                data=new XRTrackedImage(new TrackableId(2,1),reference.guid,Pose.identity,reference.size,TrackingState.Tracking,IntPtr.Zero);
                typeof(ARTrackedImage).BaseType.GetMethod("SetSessionRelativeData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(image,new object[]{data});trackables.Add(data.trackableId,image);image.transform.position=Vector3.right*.4f;
                manager.trackablesChanged.Invoke(new ARTrackablesChangedEventArgs<ARTrackedImage>(new ReadOnlyList<ARTrackedImage>(new List<ARTrackedImage>{image}),null,null));
                Acquire(5.4f);Assert.True(source.Ready);Assert.AreEqual(epoch,source.ReferenceEpoch,"A recreated native image ID cannot reset an established physical space");Assert.Less(Vector3.Distance(established.position,source.Alignment.Pose.position),.00001f);
            }
            finally{UnityEngine.Object.Destroy(root);subsystem.Destroy();}
            yield return null;
        }
    }
}
