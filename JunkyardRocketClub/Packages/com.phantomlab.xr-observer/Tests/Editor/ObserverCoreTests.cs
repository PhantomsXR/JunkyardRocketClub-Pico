using System;
using NUnit.Framework;
using UnityEngine;
namespace XRObserver.Tests
{
    public class ObserverCoreTests
    {
        static ObserverSnapshot Frame(int sequence=0,string stream="stream")=>new ObserverSnapshot{sourceId="source",streamId=stream,sequence=sequence,referenceId="reference",entities=new[]{new ObserverEntityState{id="object",visualKey="box",position=new Vector3(1,2,3)}}};
        [Test]public void ProtocolAllowsNullOptionalPayloadAndVariant(){Assert.True(Frame().Valid());Assert.True(new ObserverSnapshot{sourceId="s",streamId="s",referenceId="r"}.Valid());}
        [Test]public void ProtocolRejectsNonFiniteAndZeroScale(){var f=Frame();f.entities[0].position.x=float.NaN;Assert.False(f.Valid());f=Frame();f.entities[0].scale=Vector3.zero;Assert.False(f.Valid());}
        [Test]public void ProtocolValidatesOptionalContentOrientationAndPreservesItAcrossImageDelta()
        {
            var f=Frame();f.hasContentOrientation=true;f.contentRotationInReference=Quaternion.Euler(12,55,-8);Assert.True(f.Valid());
            var copy=ObserverImageTransfer.Restore(ObserverImageTransfer.Delta(f,new System.Collections.Generic.Dictionary<string,string>()),f);
            Assert.True(copy.hasContentOrientation);Assert.Less(Quaternion.Angle(copy.contentRotationInReference,f.contentRotationInReference),.08f);
            f.contentRotationInReference=new Quaternion();Assert.False(f.Valid());f.hasContentOrientation=false;Assert.True(f.Valid());
        }
        [Test]public void ProtocolAllowsMirroredVisuals(){var f=Frame();f.entities[0].scale=new Vector3(-1,1,1);Assert.True(f.Valid());}
        [Test]public void ProtocolRejectsDuplicateEntities(){var f=Frame();f.entities=new[]{f.entities[0],f.entities[0]};Assert.False(f.Valid());}
        [Test]public void ProtocolRejectsOversizedPayload(){var f=Frame();f.entities[0].payload=new string('x',ObserverProtocol.MaxPayload+1);Assert.False(f.Valid());}
        [Test]public void ProtocolRejectsDuplicateEffects(){var f=Frame();var e=new ObserverVisualEvent{key="effect",sequence=1};f.events=new[]{e,e};Assert.False(f.Valid());}
        [Test]public void ProtocolKeepsEntityPathsButProtectsSourceDelimiter(){var f=Frame();f.entities[0].id="root/child";Assert.True(f.Valid());f.sourceId="source/other";Assert.False(f.Valid());}
        [Test]public void StableReferenceRequiresDuration(){var r=new StableObserverReference();for(int i=0;i<7;i++)r.Observe(Pose.identity,i*.1f);Assert.False(r.Ready);Assert.True(r.Observe(Pose.identity,.8f));}
        [Test]public void StableReferenceRejectsMovement(){var r=new StableObserverReference();for(int i=0;i<20;i++)r.Observe(new Pose(Vector3.right*i*.03f,Quaternion.identity),i*.1f);Assert.False(r.Ready);}
        [Test]public void StableReferenceSupportsVerticalMarkersUnlessTabletopRequested(){var r=new StableObserverReference();var pose=new Pose(Vector3.zero,Quaternion.Euler(90,0,0));for(int i=0;i<10;i++)r.Observe(pose,i*.1f);Assert.True(r.Ready);r=new StableObserverReference{HorizontalOnly=true};for(int i=0;i<10;i++)r.Observe(pose,i*.1f);Assert.False(r.Ready);}
        [Test]public void StableReferencePreservesMetricCoordinatesAndLocks(){var r=new StableObserverReference();var pose=new Pose(new Vector3(2,3,4),Quaternion.Euler(0,50,0));for(int i=0;i<10;i++)r.Observe(pose,i*.1f);var local=new Vector3(.4f,.1f,-.3f);Assert.Less(Vector3.Distance(r.ToReference(pose.position+pose.rotation*local),local),.0001f);r.Observe(Pose.identity,4);Assert.AreEqual(pose,r.Pose);}
        static StableObserverReference NoisyImageReference()=>new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.6f,MaximumGap=.25f,PositionTolerance=.018f,AngleTolerance=4};
        [Test]public void RobustReferenceLocksAnAverageOfStationaryImageJitter()
        {
            var r=NoisyImageReference();for(int i=0;i<20&&!r.Ready;i++)r.Observe(new Pose(Vector3.right*(i%2==0?.012f:-.012f),Quaternion.Euler(0,i%2==0?2.5f:-2.5f,0)),i*.1f);
            Assert.True(r.Ready);Assert.Less(r.Pose.position.magnitude,.002f);Assert.Less(Quaternion.Angle(r.Pose.rotation,Quaternion.identity),1);
            var locked=r.Pose;r.Observe(new Pose(Vector3.one,Quaternion.Euler(0,90,0)),10);Assert.AreEqual(locked,r.Pose);
        }
        [Test]public void RobustReferenceRejectsAnIsolatedSpikeWithoutRestartingTheWholeWindow()
        {
            var r=NoisyImageReference();for(int i=0;i<10&&!r.Ready;i++)r.Observe(i==3?new Pose(Vector3.right*.3f,Quaternion.Euler(0,70,0)):Pose.identity,i*.1f);
            Assert.True(r.Ready);Assert.Less(r.Pose.position.magnitude,.0001f);Assert.Less(Quaternion.Angle(r.Pose.rotation,Quaternion.identity),.001f);
        }
        [TestCase(.02f)][TestCase(.005f)]public void RobustReferenceRejectsFastMotionAndSlowDrift(float step)
        {var r=NoisyImageReference();for(int i=0;i<40;i++)r.Observe(new Pose(Vector3.right*i*step,Quaternion.identity),i*.1f);Assert.False(r.Ready);}
        [Test]public void RobustReferenceRejectsPersistentPlanarFlips()
        {var r=NoisyImageReference();for(int i=0;i<40;i++)r.Observe(new Pose(Vector3.zero,Quaternion.Euler(0,i%2*180,0)),i*.1f);Assert.False(r.Ready);}
        [Test]public void RobustReferenceRejectsSteadyRotation()
        {var r=NoisyImageReference();for(int i=0;i<40;i++)r.Observe(new Pose(Vector3.zero,Quaternion.Euler(0,i*1.2f,0)),i*.1f);Assert.False(r.Ready);}
        [Test]public void RobustReferenceCannotLockOnTheCurrentOutlier()
        {
            var r=NoisyImageReference();for(int i=0;i<6;i++)r.Observe(Pose.identity,i*.1f);
            Assert.False(r.Observe(new Pose(Vector3.one,Quaternion.Euler(0,80,0)),.6f));
            Assert.True(r.Observe(Pose.identity,.7f));Assert.Less(r.Pose.position.magnitude,.0001f);
        }
        [Test]public void RobustReferenceCannotBridgeTrackingGapsOrCountDuplicateTimestamps()
        {
            var r=NoisyImageReference();for(int i=0;i<5;i++)r.Observe(Pose.identity,i*.1f);
            for(int i=0;i<20;i++)r.Observe(Pose.identity,.8f);Assert.False(r.Ready);
            for(int i=0;i<3;i++)r.Observe(Pose.identity,.9f+i*.1f);Assert.False(r.Ready);
            for(int i=0;i<6;i++)r.Observe(Pose.identity,1.2f+i*.1f);Assert.True(r.Ready);
            r.Reset();Assert.False(r.Ready);r.Observe(Pose.identity,2);Assert.False(r.Ready);
        }
        [TestCase(60)][TestCase(90)][TestCase(120)]
        public void ThrottledWindowKeepsEverySampleAndOriginalLockAccuracy(int fps)
        {
            var r=new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.45f,MaximumGap=.25f,PositionTolerance=.015f,AngleTolerance=2.5f,ValidationInterval=.05f};
            int tick=0;float readyAt=-1;
            for(;tick<fps&&!r.Ready;tick++)
            {
                float offset=tick%2==0?1:-1;
                r.Observe(new Pose(Vector3.right*offset*.004f,Quaternion.Euler(0,offset,0)),tick/(float)fps);
                if(r.Ready)readyAt=tick/(float)fps;
            }
            Assert.True(r.Ready);Assert.That(readyAt,Is.InRange(.45f,.52f));
            Assert.AreEqual(tick,r.WindowSamples,"Throttling statistics must not downsample poses");
            Assert.Less(r.Pose.position.magnitude,.001f);Assert.Less(Quaternion.Angle(r.Pose.rotation,Quaternion.identity),.2f);
        }
        [TestCase(60)][TestCase(90)][TestCase(120)]
        public void ThrottledWindowReducesStatisticsWorkWithoutAcceptingPersistentFlips(int fps)
        {
            var original=new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.45f,MaximumGap=.25f};
            var limited=new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.45f,MaximumGap=.25f,ValidationInterval=.05f};
            var poses=new Pose[fps*3];for(int i=0;i<poses.Length;i++)poses[i]=new Pose(Vector3.zero,Quaternion.Euler(0,i%2*180,0));
            var timer=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<poses.Length;i++)original.Observe(poses[i],i/(float)fps);
            double originalMs=timer.Elapsed.TotalMilliseconds;timer.Restart();
            for(int i=0;i<poses.Length;i++)limited.Observe(poses[i],i/(float)fps);
            double limitedMs=timer.Elapsed.TotalMilliseconds;
            Assert.False(original.Ready);Assert.False(limited.Ready);
            Assert.AreEqual(original.WindowSamples,limited.WindowSamples);Assert.AreEqual(original.WindowSeconds,limited.WindowSeconds);
            Assert.Less(limited.ValidationPasses,original.ValidationPasses*.4f);
            Debug.Log($"IMAGE_WINDOW_PERFORMANCE fps={fps} originalPasses={original.ValidationPasses} limitedPasses={limited.ValidationPasses} editorOriginalMs={originalMs:F3} editorLimitedMs={limitedMs:F3}");
        }
        [Test]public void ThrottledWindowPreservesCurrentOutlierGapAndTimeResetChecks()
        {
            var r=new StableObserverReference{UseRobustWindow=true,MinimumSeconds=.45f,MaximumGap=.25f,ValidationInterval=.05f};
            for(int i=0;i<45;i++)r.Observe(Pose.identity,i*.01f);
            Assert.False(r.Observe(new Pose(Vector3.one,Quaternion.Euler(0,80,0)),.45f));
            Assert.False(r.Observe(Pose.identity,.46f),"No lock between statistics passes");
            r.Observe(Pose.identity,.8f);Assert.False(r.Ready);Assert.AreEqual(1,r.GapResets);Assert.AreEqual(1,r.WindowSamples);
            r.Observe(Pose.identity,.1f);Assert.False(r.Ready);Assert.AreEqual(2,r.GapResets);Assert.AreEqual(1,r.WindowSamples);
            for(int i=11;i<65&&!r.Ready;i++)r.Observe(Pose.identity,i*.01f);
            Assert.True(r.Ready);r.Reset();Assert.AreEqual(0,r.ValidationPasses);
        }
        [Test]public void InviteRejectsPublicAndUnpinnedAddresses(){Assert.Throws<ArgumentException>(()=>Transport.ObserverInvite.Parse("xrobs://8.8.8.8:1000/"+new string('a',64)));Assert.Throws<ArgumentException>(()=>Transport.ObserverInvite.Parse("xrobs://127.0.0.1:1000/short"));Assert.AreEqual(1000,Transport.ObserverInvite.Parse("xrobs://127.0.0.1:1000/"+new string('a',64)).Port);}
        sealed class Factory:IObserverVisualFactory
        {
            public int created,disposed;public bool Knows(string key)=>key=="box";
            public ObserverVisualInstance Create(ObserverEntityState state,Transform parent){created++;var root=new GameObject(state.id).transform;root.SetParent(parent,false);return new ObserverVisualInstance{Root=root,DisposeExtras=()=>disposed++};}
        }
        [TestCase(0)][TestCase(90)][TestCase(37)]
        public void SourceWorldOriginAndSceneSurviveRegistrationAndImageTransfer(float cardTilt)
        {
            var go=new GameObject("Explicit headset world origin");var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();catalog.proceduralKeys=new[]{"box"};
            try
            {
                var source=go.AddComponent<ExternalObserverAlignment>();source.enabled=false;source.referenceId="card";source.Alignment.MinimumSeconds=0;
                var phone=go.AddComponent<ExternalObserverAlignment>();phone.enabled=false;phone.referenceId="card";phone.Alignment.MinimumSeconds=0;
                var sourceCard=new Pose(new Vector3(2,.8f,-3),Quaternion.Euler(cardTilt,31,0));
                var between=new Pose(new Vector3(-4,.3f,1),Quaternion.Euler(0,-117,0));
                var phoneCard=ObserverReferenceMaintenance.Compose(between,sourceCard);
                for(int i=0;i<4;i++){source.Alignment.Observe(sourceCard,i*.1f);phone.Alignment.Observe(phoneCard,i*.1f);}
                var entity=new GameObject("scene").AddComponent<ObservableEntity>();entity.transform.SetParent(go.transform,false);entity.entityId="scene";entity.visualKey="box";
                var original=new Pose(new Vector3(3.4f,.72f,-2.1f),Quaternion.Euler(0,67,0));entity.transform.SetPositionAndRotation(original.position,original.rotation);
                var publisher=go.AddComponent<ObserverPublisher>();publisher.alignment=source;publisher.publishSourceWorld=true;publisher.entities=new[]{entity};publisher.orientationReference=entity.transform;
                var viewer=go.AddComponent<ObserverViewer>();viewer.enabled=false;viewer.catalog=catalog;viewer.VisualFactory=new Factory();viewer.alignment=phone;viewer.mode=ObserverViewMode.AlignedMixedReality;viewer.Prepare();viewer.World.InterpolationSeconds=0;
                // Even the legacy card-facing option cannot override this contract.
                viewer.followReferenceRotation=true;
                void Present(ObserverSnapshot frame)
                {
                    var copy=JsonUtility.FromJson<ObserverSnapshot>(JsonUtility.ToJson(ObserverImageTransfer.Restore(ObserverImageTransfer.Delta(frame,new System.Collections.Generic.Dictionary<string,string>()),frame)));
                    Assert.True(copy.sourceWorldSpace);Assert.AreEqual(original.position,copy.entities[0].position);
                    ((System.Collections.Generic.Dictionary<string,ObserverSnapshot>)viewer.Snapshots)[copy.sourceId]=copy;
                    typeof(ObserverViewer).GetField("primarySource",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(viewer,copy.sourceId);
                    typeof(ObserverViewer).GetMethod("Present",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(viewer,null);viewer.World.Tick(Time.unscaledTime);
                }
                Present(publisher.Capture());var origin=viewer.World.SourceFrame(publisher.SourceId);var observed=origin.GetChild(0);var expected=ObserverReferenceMaintenance.Compose(between,original);
                Assert.Less(Vector3.Distance(origin.position,between.position),.0001f,"Restore the source's world origin, not the image origin");
                Assert.Less(Quaternion.Angle(origin.rotation,between.rotation),.08f);
                Assert.Less(Vector3.Distance(observed.position,expected.position),.0001f);Assert.Less(Quaternion.Angle(observed.rotation,expected.rotation),.08f);
                Assert.Greater(Vector3.Distance(observed.position,phoneCard.position),1);
                Assert.Greater(Vector3.Dot(observed.up,Vector3.up),.999f,"An upright card cannot stand the horizontal source scene up");
                var maintained=new ObserverReferenceMaintenance(phone.Alignment){KeepSessionReference=true};
                // Acquire a maintained reference, then move/remove the image.
                phone.ResetReference();for(int i=0;i<4;i++)maintained.Tick(i*.1f,true,true,phoneCard,false,Pose.identity,Pose.identity);
                maintained.Tick(.5f,true,true,new Pose(phoneCard.position+Vector3.one,Quaternion.Euler(80,80,80)),false,Pose.identity,Pose.identity);
                maintained.Tick(60,true,false,Pose.identity,false,Pose.identity,Pose.identity);Present(publisher.Capture());
                Assert.Less(Vector3.Distance(observed.position,expected.position),.0001f,"A moved or absent image cannot drag the restored world");
                var next=publisher.Capture();publisher.Emit("spark",original.position,original.rotation);next=publisher.Capture();Vector3 effect=default;viewer.World.VisualEvent+=(id,cue)=>effect=viewer.World.SourceFrame(id).TransformPoint(cue.position);Present(next);
                Assert.Less(Vector3.Distance(effect,expected.position),.0001f,"Effects use the same restored world as their source");
                viewer.World.RemoveSource(publisher.SourceId);Assert.AreEqual(0,viewer.World.Count);Assert.False(origin);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(catalog);}
        }
        [Test]public void InvalidSourceWorldOriginIsRejected()
        {
            var frame=Frame();frame.sourceWorldSpace=true;frame.worldOriginPosition.x=float.NaN;Assert.False(frame.Valid());
            frame.worldOriginPosition=Vector3.zero;frame.worldOriginRotation=new Quaternion();Assert.False(frame.Valid());
        }
        [Test]public void EachDeviceRestoresItsOwnWorldOriginInOnePhysicalSpace()
        {
            var go=new GameObject("Independent device origins");var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(new Factory());replica.InterpolationSeconds=0;
            try
            {
                var card=new Pose(new Vector3(2,.8f,-3),Quaternion.Euler(90,31,0));
                var otherDevice=new Pose(new Vector3(5,.2f,1),Quaternion.Euler(0,93,0));
                var viewerWorld=new Pose(new Vector3(-4,.1f,2),Quaternion.Euler(0,-67,0));
                var phoneCard=ObserverReferenceMaintenance.Compose(viewerWorld,card);replica.ReferenceRoot.SetPositionAndRotation(phoneCard.position,phoneCard.rotation);
                var item=new Pose(new Vector3(3.2f,.72f,-2.1f),Quaternion.Euler(0,37,0));
                ObserverSnapshot Make(string id,Pose reference,Pose entity)
                {var inverse=Quaternion.Inverse(reference.rotation);return new ObserverSnapshot{sourceId=id,streamId="stream",referenceId="card",physicalReference=true,sourceWorldSpace=true,worldOriginPosition=inverse*(-reference.position),worldOriginRotation=inverse,entities=new[]{new ObserverEntityState{id="object",visualKey="box",position=entity.position,rotation=entity.rotation}}};}
                replica.Accept(Make("host",card,item));replica.Accept(Make("guest",ObserverReferenceMaintenance.Compose(otherDevice,card),ObserverReferenceMaintenance.Compose(otherDevice,item)));replica.Tick(Time.unscaledTime);
                var a=replica.SourceFrame("host");var b=replica.SourceFrame("guest");var expected=ObserverReferenceMaintenance.Compose(viewerWorld,item);
                Assert.Greater(Vector3.Distance(a.position,b.position),1,"Guest data must not reuse the host's native origin");
                foreach(var source in new[]{a,b}){Assert.Less(Vector3.Distance(source.GetChild(0).position,expected.position),.0001f);Assert.Less(Quaternion.Angle(source.GetChild(0).rotation,expected.rotation),.08f);}
                replica.Clear();Assert.AreEqual(0,replica.Count);Assert.False(a);Assert.False(b);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void ReplicaLifecycleAndMonotonicSequence()
        {
            var go=new GameObject("replica");var factory=new Factory();var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(factory);
            try{Assert.True(replica.Accept(Frame()));Assert.AreEqual(1,replica.Count);Assert.False(replica.Accept(Frame()));Assert.AreEqual(1,factory.created);var empty=Frame(1);empty.entities=Array.Empty<ObserverEntityState>();Assert.True(replica.Accept(empty));Assert.AreEqual(0,replica.Count);Assert.AreEqual(1,factory.disposed);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void ReplicaStreamResetAndUnknownVisuals()
        {
            var go=new GameObject("replica");var factory=new Factory();var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(factory);
            try{Assert.True(replica.Accept(Frame(99)));Assert.True(replica.Accept(Frame(0,"new")));Assert.AreEqual(1,replica.Count);Assert.AreEqual(2,factory.created);var bad=Frame(1,"new");bad.entities[0].visualKey="unregistered";Assert.False(replica.Accept(bad));Assert.AreEqual(2,factory.created);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void ReplicaDoesNotRebuildForAnimatedPayloadButDoesForVariant()
        {
            var go=new GameObject("replica");var factory=new Factory();var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(factory);
            try{replica.Accept(Frame());var next=Frame(1);next.entities[0].payload="state";replica.Accept(next);Assert.AreEqual(1,factory.created);next=Frame(2);next.entities[0].variant="different";replica.Accept(next);Assert.AreEqual(2,factory.created);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void EffectsAreNotReplayedForLateJoinOrRepeatedFrames()
        {
            var go=new GameObject("replica");var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(new Factory());int events=0;replica.VisualEvent+=(_,__)=>events++;
            try{var frame=Frame();frame.events=new[]{new ObserverVisualEvent{sequence=1,key="spark"}};replica.Accept(frame);Assert.AreEqual(0,events);frame.sequence++;frame.events=new[]{new ObserverVisualEvent{sequence=2,key="spark"}};replica.Accept(frame);Assert.AreEqual(1,events);frame.sequence++;replica.Accept(frame);Assert.AreEqual(1,events);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void StaleAndRemovedSourcesHideAndCleanReplicas()
        {
            var go=new GameObject("replica");var replica=go.AddComponent<ObserverReplicaWorld>();replica.Setup(new Factory());
            try{replica.Accept(Frame());replica.Tick(Time.unscaledTime+2);Assert.False(replica.ReferenceRoot.GetChild(0).gameObject.activeSelf);replica.ReconcileSources(Array.Empty<string>());Assert.AreEqual(0,replica.Count);}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void VisualCatalogRejectsGameplayPhysicsBeforeInstantiation()
        {
            var go=new GameObject("unsafe");go.AddComponent<BoxCollider>();try{Assert.Throws<InvalidOperationException>(()=>ObserverVisualCatalog.ValidateVisual(go));}finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void VisualCatalogSignatureIsProjectAndRevisionSpecific()
        {
            var a=ScriptableObject.CreateInstance<ObserverVisualCatalog>();var b=ScriptableObject.CreateInstance<ObserverVisualCatalog>();try{Assert.AreEqual(a.Signature,b.Signature);b.applicationId="other";Assert.AreNotEqual(a.Signature,b.Signature);b.applicationId=a.applicationId;b.contentRevision="2";Assert.AreNotEqual(a.Signature,b.Signature);}finally{UnityEngine.Object.DestroyImmediate(a);UnityEngine.Object.DestroyImmediate(b);}
        }
        [Test]public void ImageDeltasPreservePoseAndRestorePixelsForLateObservers()
        {
            var texture=new Texture2D(2,2);try
            {
                string png=Convert.ToBase64String(texture.EncodeToPNG());var frame=Frame();frame.sourceReferenceRotation=Quaternion.Euler(0,53,0);frame.entities[0].image=new ObserverImageFrame{width=2,height=2,png=png,hash=ObserverProtocol.Hash(png)};
                Assert.True(frame.Valid());var cache=new System.Collections.Generic.Dictionary<string,string>();var full=ObserverImageTransfer.Delta(frame,cache);var delta=ObserverImageTransfer.Delta(frame,cache);
                Assert.AreEqual(png,full.entities[0].image.png);Assert.IsNull(delta.entities[0].image.png);Assert.True(delta.Valid());
                var restored=ObserverImageTransfer.Restore(delta,full);Assert.AreEqual(png,restored.entities[0].image.png);Assert.AreEqual(frame.sourceReferenceRotation,restored.sourceReferenceRotation);
                Assert.AreEqual(png,ObserverImageTransfer.Delta(restored,new System.Collections.Generic.Dictionary<string,string>()).entities[0].image.png);
                var removed=Frame();removed.entities=Array.Empty<ObserverEntityState>();ObserverImageTransfer.Delta(removed,cache);Assert.AreEqual(png,ObserverImageTransfer.Delta(frame,cache).entities[0].image.png,"Hiding/showing the same UI must send its pixels again");
                frame.streamId="replacement";Assert.AreEqual(png,ObserverImageTransfer.Delta(frame,cache).entities[0].image.png);
            }finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
        [Test]public void ImageHeadersAndSourceRotationAreValidatedBeforeRendering()
        {
            var texture=new Texture2D(2,2);try
            {
                string png=Convert.ToBase64String(texture.EncodeToPNG());var frame=Frame();frame.entities[0].image=new ObserverImageFrame{width=3,height=2,png=png,hash=ObserverProtocol.Hash(png)};Assert.False(frame.Valid());
                frame.entities[0].image.width=2;Assert.True(frame.Valid());frame.sourceReferenceRotation=new Quaternion(0,0,0,0);Assert.False(frame.Valid());
            }finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
        [Test]public void JsonRoundTripsAbsentImagesAndImageDeltas()
        {
            var empty=JsonUtility.FromJson<ObserverSnapshot>(JsonUtility.ToJson(Frame()));Assert.True(empty.Valid(),"Unity may materialize an empty optional image object");
            var texture=new Texture2D(2,2);try
            {
                string png=Convert.ToBase64String(texture.EncodeToPNG());var full=Frame();full.entities[0].image=new ObserverImageFrame{width=2,height=2,png=png,hash=ObserverProtocol.Hash(png)};var cache=new System.Collections.Generic.Dictionary<string,string>();ObserverImageTransfer.Delta(full,cache);
                var wire=JsonUtility.FromJson<ObserverSnapshot>(JsonUtility.ToJson(ObserverImageTransfer.Delta(full,cache)));Assert.True(wire.Valid(),"Unity converts null PNG strings to empty strings");Assert.AreEqual(png,ObserverImageTransfer.Restore(wire,full).entities[0].image.png);
            }finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
    }
}
