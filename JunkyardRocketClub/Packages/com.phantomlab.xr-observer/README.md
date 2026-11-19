# PhantomLab XR Observer Core 0.3

Read-only third-person observation for Unity applications that integrate this SDK. Each application ships its own viewer with its licensed visual content. Installing the SDK does not enable observation of unrelated, unmodified third-party applications.

The core uses Unity transforms and visual prefabs. It has no dependency on XRI, MRTK, Meta Avatars, Rokid SDK, a render pipeline, a game lobby or a player-seat implementation. It depends on Unity's built-in animation, particles, physics inspection and Android JNI modules. No camera, tracking rig, XR loader, project graphics setting, hand interaction, application UI or animation is replaced at installation.

## Install

Install this package by local folder, Git subdirectory, or the provided UPM `.tgz`. Unity 2022.3 is the declared core API baseline; validation in this repository uses Unity 6000.6.5f1. Earlier editor versions have not been validated.

Optional packages:

- `com.phantomlab.xr-observer.recording`: camera-only MP4 recording and Android/iOS gallery export. No game dependency; it can also be used independently.

- `com.phantomlab.xr-observer.tls-bouncycastle`: ephemeral TLS certificate provider, with the upstream Bouncy Castle DLL/license. Omit it when supplying your own `ObserverCertificateProvider`. Do not install a second copy of the same Bouncy Castle assembly if your application already supplies it.
- `com.phantomlab.xr-observer.arfoundation`: image-reference adapter and an AR viewer scene template. Requires Unity 6 and AR Foundation 6.x, plus the application's own ARKit/ARCore/device provider. It does not select loaders or install vendor SDKs.

Install the core archive first, then optional archives. Keep the same catalog asset and content revision in the XR host and its viewer.

## Minimal integration

1. Create an `ObserverVisualCatalog`. Give it an application ID and content revision; register stable keys and **visual-only prefabs**. Bump `contentRevision` whenever meshes, materials, shaders or visual binder behavior change. The handshake verifies the declared revision/key catalog; it is not an automatic asset-content hash.
2. Add `ObservableEntity` to each source object you explicitly want observed. Assign its visual key and optional `ObserverStateSource`. The SDK does not scan or export the whole application scene.
3. For procedural/dynamic scenes, assign an application `ObserverSceneSource` to the publisher and register `proceduralKeys` in the catalog. Set `ObserverViewer.VisualFactory` to the corresponding trusted factory before `Prepare()` or `Connect()`.
4. Configure an `ObserverPublisher` with those entities and a virtual reference transform, and an `ObserverHost` with the publisher, catalog and certificate provider. Call `await host.StartHosting(password)` from your existing app flow.
5. Build a separate viewer scene with a camera and `ObserverViewer`, using the same catalog. Connect from your own UI using `await viewer.Connect(invite, password)`. Invites include the complete ephemeral TLS certificate fingerprint.
6. For automatic LAN discovery, use `new ObserverDiscovery(catalog.Signature)`, `await BrowseAsync()`, then `Tick()` and `Offers`. Discovery is only an address book; project/content/password checks happen inside TLS.

The endpoint is independent of your game's multiplayer service. It does not join a lobby, occupy a player slot, send ready/submission commands or require your game to be multiplayer. Use the same snapshot/replica APIs with an existing network service when appropriate.

## Virtual and MR viewing

`Virtual3D` renders in a viewer-owned coordinate frame and requires no marker scanning. `AlignedMixedReality` waits for a matching, stable physical reference on host and viewer. A mobile camera background still needs its AR provider and renderer configured by the application.

`StableObserverReference` validates repeated poses and locks a stationary reference. It supports vertical markers by default; tabletop apps can request a horizontal reference. `TransformObserverAlignment` reads an existing shared anchor. `ExternalObserverAlignment.SubmitUnityWorldPose` accepts Unity-world marker poses from a vendor adapter, with an explicit `referenceInMarker` calibration. The AR Foundation add-on reads an app-owned tracked-image manager without changing its library or lifecycle.

The AR Foundation add-on now provides `MaintainedImageObserverAlignment` for continuous MR reference maintenance with native anchors, filtered visible-image refinement and fresh acquisition after tracking recovery. The core `ObserverReferenceMaintenance` policy is provider-independent; strict `StableObserverReference.Observe` retains its original acquisition/lock behavior unless a maintained provider explicitly applies a tracked pose.

Reset the provider when an AR session or tracking origin is reset. Move/re-localization recovery is application-owned; the SDK never moves the application's XR Origin. Locking a pose is not a substitute for a persistent spatial-anchor service.

`ObserverPublisher.publishSourceWorld = true` explicitly transmits the source world origin in the registration reference, while entity positions, rotations, UI lines and events remain in the source's original Unity world coordinates. The viewer restores a separate `Restored source world` transform per source: `viewerReference * worldOriginInReference`. The card does not become the source world origin or the content placement target. A vertical image therefore preserves the source scene's original orientation and offset when the provider poses are calibrated consistently. Source origins survive image delta/restore and authenticated multi-source relay. Use `ObserverReplicaWorld.SourceFrame(sourceId)` to transform events belonging to that source. Applications opting into this contract must update their catalog/content revision and update both endpoints; `ObserverViewer.requireSourceWorld` can reject legacy physical snapshots.

The default `publishSourceWorld = false` preserves the reference-local API for existing package consumers. `ObserverViewer.followReferenceRotation` defaults to `false`; its legacy card-facing presentation is ignored for explicit source-world snapshots. Neither mode moves the application camera or XR Origin.

## Custom visuals and effects

For co-located observation, a common physical reference relates each device's independent tracked space. Send objects and capture frames in common-reference coordinates, then map them through the receiving device's own localized frame. A host can arbitrate gameplay and publish the public stage's placement without defining other devices' native world origins. Room membership, state replication and physical localization are separate responsibilities. An application's avatar payload carries a room/reference/calibration-qualified capture frame; unlocalized peers are excluded from physical observation instead of being placed at the host's virtual seats. The application rebases its existing presentation after tracking-space corrections, and the observer invalidates localization when switching physical sessions.

Reference dimensions must match the actual complete printed image. A room compatibility fingerprint can reject different declared calibration profiles, but cannot infer an incorrectly printed, resized or cropped physical card.

- `ObserverSceneSource` captures a dynamic set of procedural visual entities; the publisher still owns source identity, stream sequencing and events.
- `ObserverStateSource` captures bounded, application-defined state as JSON.
- `ObserverVisualBehaviour` applies state to viewer-only visuals. `ObserverColorSource` / `ObserverColorVisual` demonstrate material property-block synchronization.
- `IObserverVisualFactory` and `ObserverReplicaWorld.Setup` support trusted application-specific procedural geometry and existing networking. Rocket-specific geometry is an adapter in the host repository, not SDK code.
- `publisher.Emit(key, worldPosition, worldRotation, payload)` sends visual events; `ObserverParticleEvents` maps known keys to a bounded particle pool.

Root transforms, scale, visibility and explicit state channels are synchronized. Arbitrary shader graphs, skeletal animation, physics, UI, audio, timeline behavior and custom VFX do not automatically reproduce themselves; provide visual prefabs/binders appropriate to the viewer's platform/render pipeline. The viewer does not receive code, asset paths or arbitrary prefabs over the network.

For opted-in world UI in Unity 6.6+, add `ObserverUIDocumentSource`, assign the application's world-space `UIDocument`/`Canvas` instances and explicitly selected procedural UI `geometryRoots` and set `Requested` only while needed. Include its entities in your scene source and register `ObserverUIDocumentSource.VisualKey` with `ObserverImageVisual.Create`. These replicas contain rendered pixels, not buttons or callbacks. `ObserverLineFrame` supplies matching projected tooltip lines. Their overlay projection follows the observer camera and is not depth-occluded by real objects.

UI images are bounded PNG snapshots, refreshed when content changes; the scene pose stream remains separate from image refresh. `ObserverHost` sends image data only when its hash changes for each viewer. `ObserverImageTransfer.Delta` and `Restore` support the same optimization on application-owned upstream links. Restore upstream images before forwarding them to late observers. Reset the sender cache after disconnects or observation stops. Projected observer UI uses screen-space composition, so a pre-overlay camera recorder excludes it along with the viewer's own controls. Register each surface once to avoid duplicate UI replicas.

## Read-only boundary

The default catalog rejects physics components, arbitrary MonoBehaviours, legacy animation and animation gameplay callbacks before instantiation. Only registered visual keys can create replicas. Custom factories/binders are trusted application code and must respect the same boundary.

The network accepts hello, heartbeat and leave from viewers. Commands or viewer-supplied snapshots are rejected server-side. Version, application, catalog revision and password are checked; frames, payload sizes, peer counts and queues are bounded. Protocol 3 full snapshots handle late joins, stream changes, visibility and removals. The host sends a bounded active-source manifest so removed sources are deleted rather than merely hidden.

For a multi-source application, authenticated application networking can pass validated upstream `ObserverSnapshot` objects to `host.SubmitSource`. The host checks catalog/sequence/bounds and expires idle sources after 1.5 seconds. Use `RemoveSource` on membership removal. Inactive image baselines remain bounded by the source limit for brief outage recovery; stale baselines are evicted when new source slots are needed. The application must authenticate source identity, validate its custom payload and enforce scene authority before submitting; no source-publication or gameplay command is accepted from a viewer. Duplicate frames/events are ignored; stale replicas hide. The SDK does not implement game input, economy, matchmaking, player seats, microphone capture or gameplay simulation.

## Editor preview

Save any untitled scene first. `XR Observer > Create isolated example assets` creates primitive-only example assets in a new folder without editing the current scene. Open the example, enter Play Mode, then open `XR Observer > Preview controls`, start the host and connect the viewer. The split view displays the original on the left and the replica on the right. `Animate source` changes only the example source. Install the TLS provider or assign your own provider before starting its host.

These controls are Editor-only. Nothing is added to a headset's existing UI. The AR Foundation add-on can separately create an AR viewer scene from the selected catalog; configure its reference-image library, provider, camera renderer and your own connection UI.

## Platform configuration and limits

Native TCP/TLS targets Android, iOS and desktop. Bonjour/NSD discovery adapters are provided for iOS, macOS, Android and Windows; other platforms can use invites. WebGL needs a different transport feeding the protocol/replica APIs. UWP/HoloLens transport, device SDK versions and older Unity versions are not certified by this release.

For iOS, call `XRObserver.Editor.ObserverIOSNetworking.ConfigureExport(outputPath)` in your project's post-build callback to add `_uxrobs._tcp` and the LAN usage description. AR camera usage/provider configuration belongs to your AR viewer build. Android's SDK library requests network/multicast access; Android 37 permission requests occur only when starting/browsing/connecting.

Initial scope is local IPv4/Wi-Fi and project-specific viewer assets. A mobile AR viewer follows its own native 6DoF camera once the project has configured the input subsystem and pose driver. No cloud relay, video streaming, dynamic remote content delivery, depth occlusion, universal cross-project mobile app or device-independent precision guarantee is included. Real device pose accuracy and performance require per-project validation.

See `Documentation~/Architecture.md`, package tests, and the host repository's portability report. Third-party code remains under its original license; no public redistribution license for the SDK project source has been chosen.

## Synchronization and image delivery contract

Protocol 3 accepts optional `hasCaptureTime` / `captureTime` fields. Time is monotonic seconds on the original publisher's clock, not UTC. Relays and snapshot copies must preserve it. The new publisher includes it; older protocol-3 publishers remain valid and retain arrival-based interpolation. The timestamp extension is additive and does not change application/content identity.

Each replica source independently estimates its clock offset from observed arrivals. `ObserverReplicaWorld` samples a bounded 16-pose capture-time buffer with `InterpolationSeconds` delay; it holds the latest pose when no future sample is available and never extrapolates. This handles arrival jitter without claiming synchronized clocks or measured end-to-end latency. `UseTimestampInterpolation = false` selects the previous interpolation behavior. New streams reset the clock and sample history.

The viewer restores all received image baselines and merges up to `MaxEvents` unique events before coalescing poses for the next render. Late-join events remain suppressed. Old network packets cannot simply be dropped: later hash-only images depend on earlier pixel data. `LastSnapshotAge`, `PendingNetworkMessages`, `ReceivedSnapshots` and `AcceptedSnapshots` expose internal diagnostics.

`ObserverSnapshotBatch` stages its own per-viewer image baseline. Construction/size validation and unsuccessful writes never acknowledge images. Call `Commit` only after every ordered write succeeds. The host does this automatically and closes failed connections. A batch has a shared image-character budget (default 393216); unselected images retain their descriptors and are retried later. Source/entity rotation avoids a frequently-changing first surface starving other surfaces. Manifest/stream changes require fresh image baselines.

For application-owned upstream links, `ObserverImageTransfer.Delta` is a low-level destructive baseline operation: pass a staging dictionary, then commit only on a successful send. A hash-only input is never treated as transmitted pixels. `Restore` reconstructs images and preserves source registration and timestamps. `Coalesce` additionally retains bounded one-shot events.

The read-only TLS transport is also used by this repository's existing game/voice adapters. Observer pose coalescing belongs above that transport; do not enable its voice-drop policy for snapshot/image connections. Wire protocol version, package version, visual content revision and physical calibration version are separate contracts.

State-only visual binders may set `ObserverVisualInstance.ApplyUnchangedState = false` or override `ObserverVisualBehaviour.RequiresEverySnapshot` to avoid reapplying identical JSON. Existing binders retain repeated-payload callbacks by default, because avatars and other visuals may use them as liveness heartbeats. Visibility callbacks fire on transitions, while `AfterPose` remains the per-render pose hook.

## Calibrated MR integration

Author a shared `ObserverReferenceProfile` for projects using printed images, QR tracking or an existing calibrated anchor. The host and viewer verify the reference identity during the TLS handshake. See [physical calibration and compatibility](Documentation~/CalibrationAndCompatibility.md) for coordinates, mixed-version behavior and the independent-project sample.

The **Fixed Camera AprilTag** sample uses a desktop RGB camera and a single printed tag to verify the shared reference without an AR session. Import it from **Samples**, open its scene, and follow the sample README to run the local OpenCV camera bridge. The core profile supports AprilTag markers alongside images and QR codes.
