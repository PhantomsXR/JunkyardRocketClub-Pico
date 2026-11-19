using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;
namespace XRObserver.ARFoundation.Tests
{
    public sealed class ObserverAnchorTestSubsystem:XRAnchorSubsystem
    {
        public sealed class TestProvider:Provider
        {
            public static int adds,removes;public static bool delay,fail;public static AwaitableCompletionSource<Result<XRAnchor>> completion;static ulong id;static Pose pendingPose;static readonly HashSet<TrackableId> live=new HashSet<TrackableId>();
            public override void Start(){}public override void Stop(){}public override void Destroy(){}
            public override bool TryAddAnchor(Pose pose,out XRAnchor anchor){if(fail){anchor=default;return false;}adds++;anchor=new XRAnchor(new TrackableId(++id,1),pose,TrackingState.Tracking,IntPtr.Zero);live.Add(anchor.trackableId);return true;}
            public override Awaitable<Result<XRAnchor>> TryAddAnchorAsync(Pose pose)
            {
                if(!delay)return base.TryAddAnchorAsync(pose);delay=false;pendingPose=pose;completion=new AwaitableCompletionSource<Result<XRAnchor>>();return completion.Awaitable;
            }
            public static void Complete(){adds++;var value=new XRAnchor(new TrackableId(++id,1),pendingPose,TrackingState.Tracking,IntPtr.Zero);live.Add(value.trackableId);completion.SetResult(new Result<XRAnchor>(true,value));completion=null;}
            public override bool TryRemoveAnchor(TrackableId value){bool removed=live.Remove(value);if(removed)removes++;return removed;}
            public override TrackableChanges<XRAnchor> GetChanges(XRAnchor value,Allocator allocator)=>new TrackableChanges<XRAnchor>(0,0,0,allocator);
        }
    }
    public class ObserverAnchorLifecycleTests
    {
        [UnityTest]public IEnumerator SharedSessionKeepsAlignmentWithoutUnsafeNativeAnchors()
        {
            var root=new GameObject("Shared session fixture");var source=root.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;source.anchorsAllowed=false;source.retainInTrackedSession=true;source.sessionFrame=Pose.identity;source.Alignment.MinimumSeconds=.3f;
            typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{true});
            try
            {
                for(int i=0;i<9;i++)source.TickReference(i*.05f);Assert.True(source.Ready&&source.HasSessionReference);var initial=source.Alignment.Pose;
                source.imageTracked=false;source.TickReference(60);Assert.True(source.Ready);Assert.Zero(source.managerAttempts);
                source.sessionFrame=new Pose(new Vector3(2,.2f,1),Quaternion.Euler(0,47,0));source.TickReference(60.1f);
                var expected=ObserverReferenceMaintenance.Compose(source.sessionFrame.Value,initial);Assert.Less(Vector3.Distance(expected.position,source.Alignment.Pose.position),.00001f);
                source.imageTracked=true;source.image=new Pose(Vector3.one*3,Quaternion.Euler(0,120,0));for(int i=0;i<20;i++)source.TickReference(60.2f+i*.05f);
                Assert.Less(Vector3.Distance(expected.position,source.Alignment.Pose.position),.00001f);
                source.sessionTracked=false;source.TickReference(62);Assert.False(source.Ready);source.sessionTracked=true;source.imageTracked=false;source.TickReference(63);Assert.False(source.Ready);
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return null;
        }
        [UnityTest]public IEnumerator DisabledNativeRuntimeNeverStartsAnchorManager()
        {
            var root=new GameObject("Unsafe native runtime fixture");var source=root.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;source.anchorsAllowed=false;source.Alignment.MinimumSeconds=.3f;
            typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{true});
            try
            {
                for(int i=0;i<9;i++)source.TickReference(i*.05f);
                Assert.True(source.Ready);Assert.Zero(source.managerAttempts);Assert.IsNull(source.anchorManager);Assert.IsNull(source.CurrentAnchor);Assert.NotNull(source.AnchorFailure);
                source.imageTracked=false;source.TickReference(.9f);Assert.False(source.Ready,"Unsafe native providers use reliable image fallback, not a frozen world pose");
            }
            finally{UnityEngine.Object.Destroy(root);}
            yield return null;
        }
        sealed class ProbeFactory:IObserverVisualFactory
        {
            public bool Knows(string key)=>key=="probe";
            public ObserverVisualInstance Create(ObserverEntityState state,Transform parent){var child=new GameObject(state.id).transform;child.SetParent(parent,false);return new ObserverVisualInstance{Root=child};}
        }
        [UnityTest]public IEnumerator MaintainsNativeAnchorAndRejectsLateCreation()
        {
            const string id="observer-anchor-lifecycle-test";XRAnchorSubsystemDescriptor.Register(new XRAnchorSubsystemDescriptor.Cinfo{id=id,providerType=typeof(ObserverAnchorTestSubsystem.TestProvider),subsystemTypeOverride=typeof(ObserverAnchorTestSubsystem)});
            var descriptors=new List<XRAnchorSubsystemDescriptor>();SubsystemManager.GetSubsystemDescriptors(descriptors);var subsystem=descriptors.First(d=>d.id==id).Create();subsystem.Start();
            var origin=new GameObject("Anchor origin",typeof(XROrigin));var manager=origin.AddComponent<ARAnchorManager>();
            var lifecycle=typeof(ARAnchorManager).BaseType.BaseType;lifecycle.GetProperty("subsystem").GetSetMethod(true).Invoke(manager,new object[]{subsystem});
            var sourceObject=new GameObject("Maintained source");var source=sourceObject.AddComponent<TestMaintainedImageAlignment>();source.enabled=false;typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,new object[]{true});source.anchorManager=manager;source.Alignment.MinimumSeconds=.3f;source.image=new Pose(new Vector3(.3f,.7f,.1f),Quaternion.Euler(0,23,0));
            ObserverAnchorTestSubsystem.TestProvider.adds=ObserverAnchorTestSubsystem.TestProvider.removes=0;ObserverAnchorTestSubsystem.TestProvider.fail=ObserverAnchorTestSubsystem.TestProvider.delay=false;
            var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();catalog.proceduralKeys=new[]{"probe"};var viewer=sourceObject.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new ProbeFactory();viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.alignment=source;viewer.Prepare();viewer.World.InterpolationSeconds=0;
            var frame=new ObserverSnapshot{sourceId="host",streamId="stream",referenceId=source.referenceId,physicalReference=true,entities=new[]{new ObserverEntityState{id="probe",visualKey="probe",position=new Vector3(.8f,.1f,.3f)}}};((Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[frame.sourceId]=frame;
            var present=typeof(ObserverViewer).GetMethod("Present",BindingFlags.NonPublic|BindingFlags.Instance);
            void Present(){present.Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);}
            void Acquire(float start){for(int i=0;i<9;i++)source.TickReference(start+i*.05f);}
            try
            {
                Acquire(0);yield return null;Assert.True(source.Ready);Assert.True(source.HasTrackedAnchor);Assert.AreEqual(1,ObserverAnchorTestSubsystem.TestProvider.adds);
                Present();Assert.Less(Vector3.Distance(viewer.presentationRoot.GetChild(0).position,source.image.position+source.image.rotation*frame.entities[0].position),.0001f);
                var first=source.CurrentAnchor.trackableId;var moved=source.CurrentAnchor.transform.position+Vector3.right*.05f;source.CurrentAnchor.transform.position=moved;source.imageTracked=false;source.TickReference(.6f);
                Assert.True(source.Ready);Assert.Less(Vector3.Distance(source.Alignment.Pose.position,moved),.0001f);Present();Assert.Less(Vector3.Distance(viewer.presentationRoot.GetChild(0).position,moved+source.image.rotation*frame.entities[0].position),.0001f);
                // AR/XR Origin may change during the before-render phase too.
                source.CurrentAnchor.transform.position+=Vector3.forward*.02f;
                typeof(MaintainedImageObserverAlignment).GetMethod("BeforeRender",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(source,null);
                typeof(ObserverViewer).GetMethod("BeforeRender",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(viewer,null);
                Assert.Less(Vector3.Distance(viewer.presentationRoot.GetChild(0).position,source.CurrentAnchor.transform.position+source.image.rotation*frame.entities[0].position),.0001f);
                source.sessionTracked=false;source.TickReference(.7f);Assert.False(source.Ready);Assert.IsNull(source.CurrentAnchor);Assert.AreEqual(1,ObserverAnchorTestSubsystem.TestProvider.removes);Present();Assert.False(viewer.presentationRoot.gameObject.activeSelf);yield return null;
                source.sessionTracked=true;source.TickReference(.8f);Assert.False(source.Ready);source.imageTracked=true;source.image.position+=Vector3.right*.08f;Acquire(.9f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);Assert.AreNotEqual(first,source.CurrentAnchor.trackableId);
                // The native async completion is deliberately delivered after a reset.
                source.ResetReference();ObserverAnchorTestSubsystem.TestProvider.delay=true;Acquire(1.5f);Assert.NotNull(ObserverAnchorTestSubsystem.TestProvider.completion);int removed=ObserverAnchorTestSubsystem.TestProvider.removes;
                source.ResetReference();ObserverAnchorTestSubsystem.TestProvider.Complete();yield return null;
                Assert.False(source.Ready);Assert.IsNull(source.CurrentAnchor);Assert.Greater(ObserverAnchorTestSubsystem.TestProvider.removes,removed);
                Acquire(2.1f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);
                var callback=typeof(MaintainedImageObserverAlignment).GetMethod("SessionChanged",BindingFlags.NonPublic|BindingFlags.Instance);callback.Invoke(source,new object[]{new ARSessionStateChangedEventArgs(ARSessionState.SessionInitializing)});Assert.False(source.Ready);Assert.IsNull(source.CurrentAnchor);
                ObserverAnchorTestSubsystem.TestProvider.fail=true;Acquire(2.7f);yield return null;Assert.True(source.Ready);Assert.False(source.HasTrackedAnchor);Assert.NotNull(source.AnchorFailure);
                source.imageTracked=false;source.TickReference(3.6f);Assert.False(source.Ready);
                source.imageTracked=true;ObserverAnchorTestSubsystem.TestProvider.fail=false;Acquire(3.7f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);
                subsystem.Stop();source.TickReference(4.4f);Assert.False(source.Ready);Assert.IsNull(source.CurrentAnchor);yield return null;
                subsystem.Start();Acquire(4.5f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);
                var focus=typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationFocus",BindingFlags.NonPublic|BindingFlags.Instance);
                focus.Invoke(source,new object[]{false});Acquire(5.1f);Assert.False(source.Ready);focus.Invoke(source,new object[]{true});Acquire(5.6f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);
                var pause=typeof(MaintainedImageObserverAlignment).GetMethod("OnApplicationPause",BindingFlags.NonPublic|BindingFlags.Instance);
                pause.Invoke(source,new object[]{true});Acquire(6.1f);Assert.False(source.Ready);pause.Invoke(source,new object[]{false});Acquire(6.6f);yield return null;Assert.True(source.Ready&&source.HasTrackedAnchor);
                UnityEngine.Object.Destroy(sourceObject);yield return null;Assert.True(manager&&manager.enabled);Assert.True(subsystem.running);
            }
            finally
            {
                if(sourceObject)UnityEngine.Object.Destroy(sourceObject);UnityEngine.Object.Destroy(catalog);UnityEngine.Object.Destroy(origin);subsystem.Destroy();
            }
        }
    }
}
