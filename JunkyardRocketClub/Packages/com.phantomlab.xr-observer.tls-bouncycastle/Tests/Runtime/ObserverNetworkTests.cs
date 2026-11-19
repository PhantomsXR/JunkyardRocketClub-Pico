using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using XRObserver.Security;
using XRObserver.Transport;
namespace XRObserver.Tests
{
    public class ObserverNetworkTests
    {
        [Serializable]sealed class ClientMessage
        {public string type,applicationId,signature,password;public int protocol=ObserverProtocol.Version;}
        static IEnumerator Until(Func<bool> test,string reason,double seconds=12){var timer=Stopwatch.StartNew();while(!test()){if(timer.Elapsed.TotalSeconds>seconds)Assert.Fail(reason);yield return null;}}
        [UnityTest]
        public IEnumerator CalibratedSessionChecksBothPeersBeforeAcceptingPhysicalFrames()
        {
            Application.runInBackground = true;
            var objects = new List<UnityEngine.Object>();
            T Keep<T>(T obj) where T : UnityEngine.Object { objects.Add(obj); return obj; }
            ObserverReferenceProfile Profile(float offset) => Keep(ObserverReferenceProfile.Create("example.board", "1",
                new ObserverMarkerCalibration
                {
                    kind = ObserverMarkerKind.Image, markerId = "board", markerRevision = "art-1",
                    sizeMeters = new Vector2(.2f, .1f),
                    referenceInMarker = new Pose(Vector3.right * offset, Quaternion.identity)
                }));

            try
            {
                var profile = Profile(.04f);
                var catalog = Keep(ScriptableObject.CreateInstance<ObserverVisualCatalog>());
                catalog.applicationId = "org.example.calibration";
                var visual = Keep(new GameObject("Calibration visual"));
                catalog.visuals = new[] { new ObserverVisualCatalog.Entry { key = "piece", prefab = visual } };
                var hostObject = Keep(new GameObject("Calibration host"));
                var host = hostObject.AddComponent<ObserverHost>();
                host.catalog = catalog;
                host.certificates = hostObject.AddComponent<BouncyCastleObserverCertificateProvider>();
                host.publisher = hostObject.AddComponent<ObserverPublisher>();
                host.publisher.publishSourceWorld = true;
                Assert.That(profile.TryGetIdentity(out var identity), Is.True);
                host.ReferenceIdentity = identity; // Start before a tracking provider exists.
                var starting = host.StartHosting();
                yield return Until(() => starting.IsCompleted, "Calibrated host start");
                starting.GetAwaiter().GetResult();

                ObserverViewer Viewer(ObserverReferenceProfile definition, ObserverViewMode mode)
                {
                    var go = Keep(new GameObject("Calibration viewer"));
                    var viewer = go.AddComponent<ObserverViewer>();
                    viewer.catalog = catalog;
                    viewer.mode = mode;
                    if (definition)
                    {
                        var provider = go.AddComponent<TransformObserverAlignment>();
                        provider.SetReferenceProfile(definition);
                        viewer.alignment = provider;
                    }
                    return viewer;
                }

                var mismatch = Viewer(Profile(.06f), ObserverViewMode.AlignedMixedReality);
                Task join = mismatch.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && mismatch.Failure != null, "Same ID and different calibration rejected");
                join.GetAwaiter().GetResult();
                Assert.That(mismatch.CompatibilityFailureCode, Is.EqualTo(ObserverCompatibility.CalibrationMismatch));

                var uncalibrated = Viewer(null, ObserverViewMode.AlignedMixedReality);
                join = uncalibrated.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && uncalibrated.Failure != null, "Missing calibration rejected");
                join.GetAwaiter().GetResult();
                Assert.That(uncalibrated.CompatibilityFailureCode, Is.EqualTo(ObserverCompatibility.CalibrationRequired));

                var address = ObserverInvite.Parse(host.Invite);
                var connectLegacy = ObserverTlsConnection.Connect(address.Address, address.Port, address.Pin, default);
                yield return Until(() => connectLegacy.IsCompleted, "Legacy peer connected to TCP");
                using (var legacy = connectLegacy.GetAwaiter().GetResult())
                {
                    var write = legacy.Send(JsonUtility.ToJson(new ClientMessage
                    {
                        type = "hello", applicationId = catalog.applicationId, signature = catalog.Signature
                    }));
                    yield return Until(() => write.IsCompleted && legacy.Closed, "Peer without calibration support rejected");
                    write.GetAwaiter().GetResult();
                    Assert.That(legacy.TryReceive(out var error) && error.Contains(ObserverCompatibility.CalibrationRequired), Is.True);
                }

                var viewer3D = Viewer(null, ObserverViewMode.Virtual3D);
                join = viewer3D.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && viewer3D.Connected, "3D supported without a tracking provider");
                join.GetAwaiter().GetResult();

                var matched = Viewer(Profile(.04f), ObserverViewMode.AlignedMixedReality);
                join = matched.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && matched.Connected, "Equal calibration handshake before scanning");
                join.GetAwaiter().GetResult();
                Assert.That(matched.alignment.Ready, Is.False);
                Assert.That(matched.World.Count, Is.Zero);

                var alignment = hostObject.AddComponent<TransformObserverAlignment>();
                alignment.SetReferenceProfile(profile);
                host.publisher.alignment = alignment;
                foreach (var provider in new[] { alignment, matched.alignment })
                    for (int i = 0; i < 10; i++) provider.Alignment.Observe(Pose.identity, i * .1f);

                var snapshot = new ObserverSnapshot
                {
                    sourceId = "remote-device", streamId = "capture-1", referenceId = identity.referenceId,
                    physicalReference = true, sourceWorldSpace = true,
                    entities = new[] { new ObserverEntityState { id = "piece", visualKey = "piece" } }
                };
                Assert.That(host.SubmitSource(snapshot), Is.False, "Uncalibrated upstream is excluded");
                snapshot.calibrationId = mismatch.alignment.ReferenceIdentity.calibrationId;
                Assert.That(host.SubmitSource(snapshot), Is.False, "Different calibration is excluded");
                snapshot.calibrationId = identity.calibrationId;
                Assert.That(host.SubmitSource(snapshot), Is.True);
                yield return Until(() => matched.World.Count == 1 && viewer3D.World.Count == 1, "Qualified source visible in both modes");

                matched.alignment.SetReferenceProfile(mismatch.alignment.ReferenceProfile);
                yield return Until(() => matched.World.Count == 0 && matched.WaitingForReference, "A changed profile cannot retain the old pose");
                Assert.That(matched.Connected, Is.True);

                host.StopHosting();
                host.ReferenceIdentity = default;
                host.publisher.alignment = null;
                starting = host.StartHosting();
                yield return Until(() => starting.IsCompleted, "Legacy host start");
                starting.GetAwaiter().GetResult();
                join = uncalibrated.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && uncalibrated.Connected, "Legacy protocol-3 project still connects");
                join.GetAwaiter().GetResult();
                join = mismatch.Connect(host.Invite);
                yield return Until(() => join.IsCompleted && mismatch.Failure != null, "Calibrated MR rejects a legacy session");
                Assert.That(mismatch.CompatibilityFailureCode, Is.EqualTo(ObserverCompatibility.CalibrationRequired));
            }
            finally
            {
                foreach (var obj in objects) UnityEngine.Object.Destroy(obj);
            }
            yield return null;
        }

        [UnityTest]public IEnumerator IndependentReadOnlyTlsSession()
        {
            Application.runInBackground=true;
            var visual=new GameObject("visual");
            Assert.IsTrue(visual != null,"Visual must exist");
            var catalog=ScriptableObject.CreateInstance<ObserverVisualCatalog>();
            Assert.IsTrue(catalog != null,"Catalog must exist after entering Play Mode");
            catalog.applicationId="org.example.independent";
            var entry=new ObserverVisualCatalog.Entry();
            entry.key="visual";
            entry.prefab=visual;
            catalog.visuals=new ObserverVisualCatalog.Entry[1];
            catalog.visuals[0]=entry;
            var source=new GameObject("original");
            Assert.IsTrue(source != null,"Source object must exist");
            var sourceTransform=source.GetComponent<Transform>();
            Assert.IsTrue(sourceTransform != null,"Source Transform must exist");
            sourceTransform.position=new Vector3(1,.5f,2);
            var entity=source.AddComponent<ObservableEntity>();
            Assert.IsTrue(entity != null,"ObservableEntity must be an attachable runtime component");
            entity.entityId="original";
            entity.visualKey="visual";
            var host=new GameObject("host").AddComponent<ObserverHost>();host.catalog=catalog;host.publisher=host.gameObject.AddComponent<ObserverPublisher>();host.publisher.entities=new[]{entity};host.certificates=host.gameObject.AddComponent<BouncyCastleObserverCertificateProvider>();
            var viewer=new GameObject("viewer").AddComponent<ObserverViewer>();viewer.catalog=catalog;var original=source.transform.position;
            var start=host.StartHosting("password");yield return Until(()=>start.IsCompleted,"Host start");start.GetAwaiter().GetResult();var connect=viewer.Connect(host.Invite,"password");yield return Until(()=>connect.IsCompleted,"Connect");connect.GetAwaiter().GetResult();yield return Until(()=>viewer.Connected&&viewer.World.Count==1,"Independent viewer full snapshot");
            Assert.AreEqual(1,host.ViewerCount);Assert.False(viewer.WaitingForReference);Assert.AreEqual(original,source.transform.position);Assert.IsEmpty(viewer.World.GetComponentsInChildren<Collider>(true));
            source.transform.position+=Vector3.up;yield return Until(()=>Vector3.Distance(viewer.World.ReferenceRoot.GetChild(0).position,source.transform.position)<.05f,"Transform synchronization");
            var upstream=new ObserverSnapshot{sourceId="upstream",streamId="stream",referenceId="virtual-world",sequence=0,entities=new[]{new ObserverEntityState{id="replica",visualKey="visual",position=Vector3.right*3}}};
            Assert.True(host.SubmitSource(upstream));Assert.False(host.SubmitSource(upstream));
            yield return Until(()=>viewer.World.Count==2&&viewer.Snapshots.Count==2,"Multi-source aggregation");
            host.RemoveSource("upstream");yield return Until(()=>viewer.World.Count==1&&viewer.Snapshots.Count==1,"Source manifest removes replicas");
            upstream.streamId="restart";upstream.sequence=0;Assert.True(host.SubmitSource(upstream));yield return Until(()=>viewer.World.Count==2,"Source restart");
            yield return Until(()=>viewer.World.Count==1,"Stale source expiry");
            var invite=ObserverInvite.Parse(host.Invite);var rawTask=ObserverTlsConnection.Connect(invite.Address,invite.Port,invite.Pin,System.Threading.CancellationToken.None);yield return Until(()=>rawTask.IsCompleted,"Raw TLS");var raw=rawTask.GetAwaiter().GetResult();
            var hello=raw.Send(JsonUtility.ToJson(new ClientMessage{type="hello",applicationId=catalog.applicationId,signature=catalog.Signature,password="password"}));yield return Until(()=>hello.IsCompleted,"Raw hello");hello.GetAwaiter().GetResult();yield return Until(()=>host.ViewerCount==2,"Raw observer accepted");
            var command=raw.Send(JsonUtility.ToJson(new ClientMessage{type="command"}));yield return Until(()=>command.IsCompleted,"Injected command");command.GetAwaiter().GetResult();yield return Until(()=>raw.Closed,"Read-only server rejection");Assert.True(host.Listening);Assert.AreEqual(original+Vector3.up,source.transform.position);raw.Dispose();
            string rejection=null;while(raw.TryReceive(out var response))if(response.Contains("read-only"))rejection=response;Assert.IsNotNull(rejection,"The current protocol must reach command authorization, not just fail version validation");
            var oldTask=ObserverTlsConnection.Connect(invite.Address,invite.Port,invite.Pin,System.Threading.CancellationToken.None);yield return Until(()=>oldTask.IsCompleted,"Legacy TLS");var legacy=oldTask.GetAwaiter().GetResult();
            var oldHello=legacy.Send(JsonUtility.ToJson(new ClientMessage{type="hello",protocol=ObserverProtocol.Version-1,applicationId=catalog.applicationId,signature=catalog.Signature,password="password"}));yield return Until(()=>oldHello.IsCompleted,"Legacy hello");oldHello.GetAwaiter().GetResult();yield return Until(()=>legacy.Closed,"Legacy protocol rejected");Assert.AreEqual(1,host.ViewerCount);legacy.Dispose();
            var wrong=new GameObject("wrong").AddComponent<ObserverViewer>();wrong.catalog=catalog;var bad=wrong.Connect(host.Invite,"wrong");yield return Until(()=>bad.IsCompleted,"Bad password connection");yield return Until(()=>!string.IsNullOrEmpty(wrong.Failure),"Password rejection");Assert.False(wrong.Connected);
            var otherCatalog=ScriptableObject.Instantiate(catalog);otherCatalog.applicationId="org.example.other";var other=new GameObject("other project").AddComponent<ObserverViewer>();other.catalog=otherCatalog;var otherTask=other.Connect(host.Invite,"password");yield return Until(()=>otherTask.IsCompleted,"Wrong project connection");yield return Until(()=>!string.IsNullOrEmpty(other.Failure),"Project isolation");Assert.False(other.Connected);Assert.AreEqual(ObserverCompatibility.ApplicationMismatch,other.CompatibilityFailureCode);
            viewer.Disconnect();yield return Until(()=>host.ViewerCount==0,"Observer cleanup");Assert.True(host.Listening);Assert.AreEqual(0,viewer.World.Count);
            host.StopHosting();UnityEngine.Object.Destroy(host.gameObject);UnityEngine.Object.Destroy(viewer.gameObject);UnityEngine.Object.Destroy(wrong.gameObject);UnityEngine.Object.Destroy(other.gameObject);UnityEngine.Object.Destroy(source);UnityEngine.Object.Destroy(visual);UnityEngine.Object.Destroy(catalog);UnityEngine.Object.Destroy(otherCatalog);yield return null;
        }
    }
}
