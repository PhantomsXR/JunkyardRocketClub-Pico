using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace XRObserver.Tests
{
    public sealed class ObserverCalibrationTests
    {
        readonly List<UnityEngine.Object> objects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in objects) UnityEngine.Object.DestroyImmediate(obj);
            objects.Clear();
        }

        static ObserverMarkerCalibration Image() => new ObserverMarkerCalibration
        {
            kind = ObserverMarkerKind.Image, markerId = "board-image", markerRevision = "art-1",
            sizeMeters = new Vector2(.13f, .148f),
            referenceInMarker = new Pose(new Vector3(.04f, 0, 0), Quaternion.Euler(0, 10, 0))
        };

        static ObserverMarkerCalibration Qr() => new ObserverMarkerCalibration
        {
            kind = ObserverMarkerKind.QrCode, markerId = "example/board", markerRevision = "1",
            sizeMeters = new Vector2(.05f, .05f),
            referenceInMarker = new Pose(new Vector3(-.067f, 0, 0), Quaternion.identity)
        };

        ObserverReferenceProfile Profile(string revision, params ObserverMarkerCalibration[] markers)
        {
            var profile = ObserverReferenceProfile.Create("example.board", revision, markers);
            objects.Add(profile);
            return profile;
        }

        static ObserverReferenceIdentity Identity(ObserverReferenceProfile profile)
        {
            Assert.That(profile.TryGetIdentity(out var identity), Is.True);
            return identity;
        }

        [Test]
        public void FingerprintIsStableAcrossMarkerOrderQuaternionSignAndLocale()
        {
            var image = Image();
            var expected = Identity(Profile("1", image, Qr()));
            var pose = image.referenceInMarker;
            var q = pose.rotation;
            pose.rotation = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            image.referenceInMarker = pose;

            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                Assert.That(Identity(Profile("1", Qr(), image)).Matches(expected), Is.True);
            }
            finally { CultureInfo.CurrentCulture = culture; }
        }

        [Test]
        public void FingerprintMatchesTheStableWireEncoding()
        {
            var identity = Identity(Profile("1", Qr()));
            Assert.That(identity.calibrationId, Is.EqualTo("af51b61e9d9bf6833b17df7c94912ec9b860a642d74751df7e28310c216310ec"));
        }

        [Test]
        public void ChangedDimensionsPoseAndRevisionsChangeFingerprint()
        {
            var expected = Identity(Profile("1", Image(), Qr()));
            var image = Image();
            image.sizeMeters.x += .001f;
            Assert.That(Identity(Profile("1", image, Qr())).Matches(expected), Is.False);
            image = Image();
            image.referenceInMarker.position += Vector3.right * .001f;
            Assert.That(Identity(Profile("1", image, Qr())).Matches(expected), Is.False);
            image = Image();
            image.markerRevision = "art-2";
            Assert.That(Identity(Profile("1", image, Qr())).Matches(expected), Is.False);
            Assert.That(Identity(Profile("2", Image(), Qr())).Matches(expected), Is.False);
        }

        [Test]
        public void RejectsBadSizesRotationsAndDuplicateMarkers()
        {
            var image = Image();
            image.sizeMeters.x = float.NaN;
            Assert.Throws<ArgumentException>(() => Profile("1", image));
            image = Image();
            image.referenceInMarker.rotation = default;
            Assert.Throws<ArgumentException>(() => Profile("1", image));
            Assert.Throws<ArgumentException>(() => Profile("1", Image(), Image()));
        }

        [Test]
        public void ImageAndNamedQrReconstructTheSameReference()
        {
            var root = new GameObject("Calibration fixture");
            objects.Add(root);
            var external = root.AddComponent<ExternalObserverAlignment>();
            var image = Image();
            var qr = Qr();
            var profile = Profile("1", image, qr);
            external.SetReferenceProfile(profile);

            var expected = new Pose(new Vector3(1, .7f, -2), Quaternion.Euler(25, 80, 10));
            Pose MarkerWorld(ObserverMarkerCalibration marker)
            {
                var rotation = expected.rotation * Quaternion.Inverse(marker.referenceInMarker.rotation);
                return new Pose(expected.position - rotation * marker.referenceInMarker.position, rotation);
            }

            Assert.That(external.TrySubmitUnityWorldPose(ObserverMarkerKind.QrCode, "unknown", expected), Is.False);
            Assert.That(external.TryGetObservation(out _), Is.False);
            Assert.That(external.TrySubmitUnityWorldPose(qr.kind, qr.markerId, MarkerWorld(qr)), Is.True);
            Assert.That(external.TryGetObservation(out var fromQr), Is.True);
            var fromImage = image.ToReference(MarkerWorld(image));
            Assert.That(Vector3.Distance(fromQr.position, fromImage.position), Is.LessThan(.00001f));
            Assert.That(Quaternion.Angle(fromQr.rotation, fromImage.rotation), Is.LessThan(.06f));
            Assert.That(ObserverMarkerCalibration.ImagePoint(Vector2.zero, image.sizeMeters),
                Is.EqualTo(new Vector3(-.065f, 0, .074f)));
            external.SetReferenceProfile(Profile("2", image, qr));
            Assert.That(external.TryGetObservation(out _), Is.False);
        }

        [Test]
        public void PublisherRenewsStreamWhenRegistrationChangesAndRelayPreservesIdentity()
        {
            var root = new GameObject("Publisher fixture");
            objects.Add(root);
            var alignment = root.AddComponent<TransformObserverAlignment>();
            alignment.SetReferenceProfile(Profile("1", Image()));
            var publisher = root.AddComponent<ObserverPublisher>();
            publisher.alignment = alignment;
            var waiting = publisher.Capture();
            for (int i = 0; i <= 10; i++) alignment.Alignment.Observe(Pose.identity, i * .1f);

            var physical = publisher.Capture();
            Assert.That(physical.Valid(), Is.True);
            Assert.That(physical.streamId, Is.Not.EqualTo(waiting.streamId));
            Assert.That(physical.sequence, Is.Zero);
            Assert.That(physical.ReferenceIdentity.Matches(alignment.ReferenceIdentity), Is.True);
            var copy = ObserverImageTransfer.Delta(physical, new Dictionary<string, string>());
            Assert.That(copy.ReferenceIdentity.Matches(physical.ReferenceIdentity), Is.True);
            alignment.ResetReference();
            Assert.That(publisher.Capture().streamId, Is.Not.EqualTo(physical.streamId));
            copy.physicalReference = false;
            Assert.That(copy.Valid(), Is.False);
        }
    }
}
