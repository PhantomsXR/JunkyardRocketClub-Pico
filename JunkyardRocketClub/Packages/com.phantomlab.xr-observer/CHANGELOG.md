# Changelog

## Unreleased

- Add a fixed RGB camera sample with single AprilTag registration and a rectified Unity overlay. Existing image and QR profile fingerprints are preserved.

- Add reusable metric reference profiles for image and QR tracking, with deterministic calibration identities.
- Add protocol-3 calibration negotiation and snapshot checks, preserving uncalibrated protocol-3 sessions.
- Add application, content, protocol and calibration failure codes and an integration sample.

- Fix transactional per-viewer image baselines, bounded/fair image batches and retry after packet validation failure.
- Add optional monotonic capture timestamps, bounded source-clock pose interpolation and event-preserving pose coalescing.
- Allow state-only binders to skip repeated payloads while preserving existing heartbeat callbacks; skip unchanged visibility callbacks and already-presented snapshot validation.
- Expose snapshot/capture diagnostics without adding application UI.

- Expose stable-window rejection reasons, sample duration and frame-gap resets for recognition latency diagnostics.

- Add opt-in explicit source-world origin transport and independent restored origins per source; preserve origin metadata through image transfer and map events through their own source world. Legacy card-facing orientation cannot override this contract.

- Preserve a localized common physical frame in tracked-session mode, independently of ongoing marker visibility; expose the authenticated viewer session ID for application localization scoping.
- Default to physical source-world alignment instead of turning the observed world to face the reference image.
- Maintain physical references through local anchors and continuous image observations.
- Invalidate stale alignment after tracking/session/origin/focus changes and reacquire safely.
- Reject late anchor results, retain caller ownership and synchronize the replica reference before rendering.

## 0.3.0

- Protocol 3 makes source orientation and optional UI imagery explicit; update publishers and viewers together.

- Preserve source orientation independently of the physical reference orientation.
- Optional bounded UI imagery on the existing snapshot connection, with per-viewer image deltas and late-join restoration.
- Opt-in Unity 6.6 world-space UI Toolkit/Canvas capture and read-only projected UI/tooltip lines. Source UI remains application-owned; the overlay is excluded from camera-only recording.
- Application adapters continue to own avatar appearance, skeletal pose and hand data.

## 0.2.0

- Complete application integration through Package Host/Viewer/discovery/alignment.
- Bounded authenticated upstream aggregation, source manifests and procedural visual catalog keys.
- Protocol 2 prevents mixing incompatible observer clients.


## 0.1.0

Initial portable observer package extraction.
