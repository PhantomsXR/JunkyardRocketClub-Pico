# PhantomLab XR Observer Recording 0.3

Optional camera-only MP4 recording for Unity 6 applications. Install this folder alongside the core observer packages when recording is needed. It can also be used independently: it has no dependency on XR Observer Core, application content, AR Foundation or a game assembly.

Add `XRObserver.Recording.ObserverRecorder` to the camera's GameObject so it receives that camera's game-audio filter callbacks. Call `Begin(camera)`, `Stop()` and `Save()` from the application's existing flow. Recording uses the render pipeline's `CameraCaptureBridge` before screen-space UI composition. The application must configure a pipeline/camera that implements this capture bridge; the package never hides controls or changes the XR camera.

## Capture contract

- Output is H.264/AAC MP4; audio is mono game output at 48 kHz. No microphone permission is requested.
- Defaults retain a maximum 720-pixel short edge / 1280-pixel long edge and 30 capture opportunities per second. `maximumShortEdge`, `maximumLongEdge` and `captureFramesPerSecond` may reduce capture cost without changing the 30-tick audio/video timeline. Dimensions are even and never upscale the input.
- Three independent GPU readback targets and four reusable worker buffers bound capture memory. Obsolete pending pictures may be dropped; their original timestamps and missing audio ticks retain elapsed duration.
- Android uses sparse timestamped pictures; iOS and the Editor currently fill the fixed-rate timeline. Lowering capture frequency therefore reduces readbacks on all platforms but does not remove iOS duplicate-picture encode work.
- `State`, `Error`, `Failure`, `SavePending` and `LastPath` expose processing/export results. `RecordingError` is a stable code; the application owns localized presentation. `Failure` retains the original default messages for existing integrations.
- `CapturesQueued`, `SkippedCaptureOpportunities`, `GpuReadbacksPending` and `EncodedVideoFrames` are diagnostics, not measured display FPS.

## Saving and lifecycle

The completed local MP4 remains in `Application.persistentDataPath/Highlights` when gallery export fails. `Save()` retries the same clip and coalesces with an already-running native save, including after a timeout. Android MediaStore requires Android 10 or newer; iOS add-only Photos export requires iOS 14 or newer. A successful Android export requires a committed MediaStore URI. Finishing and gallery operations have deadlines; failures release the busy state, retain the local clip and expose an error.

The default filename/album use `XR-Observer` / `XR Observer`. A project can subclass the recorder and override `FilePrefix` and `GalleryAlbum`. Existing projects can preserve their original component GUID with a thin subclass. Keep the component alive until finishing and saving complete. Disable/pause stops capture; destroying the component retires outstanding GPU targets safely but does not promise automatic gallery export after destruction.

Android source and JNI keep rules ship in the package. The iOS post-build callback links required frameworks, enables ARC only on the package's native sources and adds the Photos usage description when missing. Applications should supply their own localized permission explanation.

`ObserverNativeVideo` is the shared native codec backend; project-specific offline exporters may wrap it. Share sheets remain application-owned. Desktop Editor output is saved locally; no desktop system-gallery integration is provided.

## Validation

Repository runners (no player/archive build):

- `python3 Tools/xr/observer-package-tests/run.py --recording --ar`
- `python3 Tools/xr/observer-package-tests/run.py --platform PlayMode --recording --ar`
- `python3 Tools/xr/observer-recording-tests/run.py`

The recorder harness compiles production C#/Java unchanged with fake GPU/JNI/codec boundaries, and covers dropped/out-of-order frames, stale callbacks, timeline duration, codec deadlines, gallery retries and delayed Android/iOS success. Actual device capture, thermal behavior and platform export still require device validation.
