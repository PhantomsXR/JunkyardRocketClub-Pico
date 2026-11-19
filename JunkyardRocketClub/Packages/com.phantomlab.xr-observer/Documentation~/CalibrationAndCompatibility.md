# Physical calibration and compatibility

Use an `ObserverReferenceProfile` asset for a new MR integration. Share the same profile and visual catalog between the host and viewer projects. The Core package supplies the coordinate and wire contracts. The application owns its artwork, printed board, XR loader, camera, and tracking SDK.

## Author a reference profile

1. Create **XR Observer → Reference Profile**. Assign a stable reference ID unique to your application and board design. Give the calibration a revision such as `1`.
2. Add a marker entry for every image or QR that resolves to the common physical frame. For an image, the marker ID is the exact name in the AR reference image library. For a QR, the marker ID is the decoded payload. Give each entry a marker revision and its physical width and height in metres. Use the printed region that the SDK tracks. If the tracked image is a crop, use the crop dimensions and its centre. For a QR SDK that measures the coded square, exclude the quiet zone.
3. Set `referenceInMarker` to the common frame pose expressed in the marker's local axes. The translation points from the marker origin to the common origin, in metres. The rotation maps common-frame axes into marker axes. Use a unit quaternion. For AR Foundation images this package uses the image centre, +X to the right, +Z toward the top and +Y out of the printed face. Map vendor coordinates into Unity world space before submitting external poses. Use one Unity world unit per metre and a unit-scale tracking origin.
4. For a board with aligned axes, if the common origin is 40 mm to the right of the image centre, use `(+0.040, 0, 0)`. If the QR centre is 67 mm to the right of the common origin, its entry uses `(-0.067, 0, 0)`. Both observations then reconstruct the same world pose. The composition is `referenceInWorld = markerInWorld * referenceInMarker`. Rotate the marker-to-reference translation along with the marker.

The profile fingerprint includes the reference ID, calibration revision, marker kinds and IDs, marker revisions, dimensions and transforms. It is order-independent and encodes single-precision IEEE-754 values as eight lowercase hex digits. Equivalent quaternion signs and signed zero produce the same fingerprint. It describes authored settings and does not fingerprint a texture automatically. Advance the marker revision when artwork changes, and advance the calibration revision when releasing changed geometry or coordinate conventions. Treat a profile as immutable during a session. Stop hosting and reconnect with the updated assets after changing calibration. Use one shared reference frame per calibrated session. Different physical boards that cannot be used interchangeably need distinct identities.

## Connect tracking

- **AR Foundation.** Assign the profile to `TrackedImageObserverAlignment` and point it to your app's `ARTrackedImageManager`. Enable **Specify Size** in the reference image library and enter the actual dimensions. The adapter accepts known tracked images whose authored width and height each agree with the profile within 0.1 mm. `imageName` is a preference when several known markers are visible. `MaintainedImageObserverAlignment` reads the raw provider's identity when assigned to its `observations` field. Leave the profile field on the maintained component empty or assign the same profile to both.
- **Vendor QR or image tracking.** Assign the profile to `ExternalObserverAlignment`. Set the marker size in the vendor API from `profile.TryGetMarker(kind, id, out marker)` when the API accepts size. Submit poses through `TrySubmitUnityWorldPose(kind, id, markerInUnityWorld)`. The provider resolves the named marker and enforces stable acquisition.
- **An existing shared anchor.** Assign the profile to `TransformObserverAlignment` when the supplied Transform already represents the common frame. An existing app-specific provider can also override `ReferenceIdentity` with a stable reference ID and lowercase SHA-256 fingerprint of its own validated definition. Every device must agree on the physical frame and fingerprint.

Assign the host provider to `ObserverPublisher.alignment` and the viewer provider to `ObserverViewer.alignment`. Use `AlignedMixedReality` for the MR viewer. The host advertises its identity before the first successful scan. If the host's provider only becomes available later, use `profile.TryGetIdentity(out var identity)` and set `host.ReferenceIdentity = identity` before `StartHosting`. The eventual publisher and every physical upstream frame must agree with that identity. `ObserverSnapshot.calibrationId` must travel through external relays and be cleared when explicitly converting a frame to virtual coordinates. A publisher starts a new stream when its reference or coordinate space changes.

The **Existing app integration** sample includes `ObserverCalibratedIntegration` to wire these calls into an application's own entry points. The sample does not need the JRC project.

## Version rules

| Contract | Rule |
| --- | --- |
| UPM package SemVer | Describes the installed code and API. It does not participate in the network handshake. |
| Wire protocol | The sender explicitly provides `ObserverProtocol.Version`. A different or missing version is rejected. Optional metadata can extend protocol 3. A change that old receivers cannot safely ignore needs a new protocol or a negotiated capability. |
| Application and content | Both sides use the same application ID and visual catalog signature. Update the content revision for incompatible assets, payloads or visual behavior, even when the keys stay the same. |
| Physical calibration | In MR, a calibrated session requires the same reference ID and fingerprint on both devices. The host validates its publisher and physical upstreams. The viewer validates physical snapshots against the negotiated identity. |

| Viewer | Legacy protocol-3 host | Calibrated protocol-3 host |
| --- | --- | --- |
| Current Virtual3D | Connects with matching app/content | Connects with matching app/content without a physical profile |
| Current MR without a profile | Uses the legacy reference ID | Rejected with `calibration_required` |
| Current MR with a profile | Rejected with `calibration_required` | Requires an exact match |
| Older viewer without calibration support | Existing behavior | Rejected with `calibration_required` |

Read `ObserverViewer.CompatibilityFailureCode` after a rejected handshake to distinguish protocol, app, content and calibration mismatches. Stable codes are defined in `ObserverCompatibility`. `Failure` remains suitable for logging. The application owns any translated message it wants to display. LAN discovery keeps its separate announcement format and content filtering. The TLS handshake is authoritative for compatibility.

Profile validation checks declared metadata. Measure the printed marker and test image/QR alignment on the actual devices before shipping.

[Unity AR Foundation reference image metadata](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.0/api/UnityEngine.XR.ARSubsystems.XRReferenceImage.html)
