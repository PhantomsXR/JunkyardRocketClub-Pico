# Architecture

```
Application source entities / explicit state / visual events
    -> ObserverPublisher
    -> ObserverSnapshot (versioned, bounded, renderer-independent)
    -> ObserverHost TLS endpoint OR application-owned network adapter
    -> application-specific viewer/catalog handshake
    -> ObserverReplicaWorld + trusted visual factory/binders
    -> viewer-owned render hierarchy
```

```
AR Foundation image / vendor marker SDK / shared anchor
    -> ObserverAlignmentProvider
    -> StableObserverReference
    -> metric reference poses
```

In explicit source-world mode (`publishSourceWorld`), the source sends its unmodified world-space entity and event poses plus `worldOriginPosition/Rotation = inverse(sourceReferencePose)`. The viewer reconstructs each independent source world as `viewerReferencePose * worldOriginInReference`, then applies the original entity poses under that restored origin. This is a complete rigid registration, not content placement at the image centre. The registration frame is an intermediate transform only. Image orientation is cancelled by the corresponding source-reference inverse; the source scene's own position and orientation remain intact. The application maintains the registration independently of continued image visibility, and reacquires after a real tracking reset.

Transport and spatial alignment are separate. A normal 3D viewer can connect without physical alignment. MR composition requires both ends to identify the same physical coordinate system. A QR/image reference is not a room-entry credential.

The application owns source object registration, identity, visual assets, legal rights to those assets, reference calibration, provider setup and rendering pipeline. The SDK owns bounded DTO validation, replica lifecycle/interpolation and a read-only observer endpoint. Optional TLS and AR Foundation packages isolate third-party/native XR dependencies.

The repository's rocket application now uses Package ObserverHost, ObserverPublisher, ObserverViewer and ObserverDiscovery end to end. Other authenticated gameplay members contribute generic ObserverSnapshot state to their host, where the trusted project adapter validates identity, custom payload and landscape authority before SubmitSource. The phone never creates a gameplay session. Old observer-role messages, observer discovery and frame DTOs have been removed; project UI, rocket geometry and native-provider calibration remain in the application adapter.

Protocol 3 source manifests reconcile disconnected/stale sources. At most 16 source streams and 4 viewers are supported by the generic endpoint; the rocket application retains its existing 4-player / 2-viewer limits.

The same project's phone viewer must include compatible visual content. Content revision is an explicit developer contract, not a claim that a generic phone app can load arbitrary materials or code from any Unity application.

References: [Unity custom package workflow](https://docs.unity.com/en-us/engine/6000.6/manual/packages-list/cus-pkg-lp/cus-pkg-development/custom-packages), [Unity project manifest](https://docs.unity.com/en-us/engine/6000.0/manual/packages-list/managing-packages-manifest/upm-manifest-prj).
