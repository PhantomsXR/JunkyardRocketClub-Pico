# Changelog

## Unreleased

- Add a shared fixed camera sample that publishes AR image-localized motion over Observer TLS to an AprilTag-localized desktop viewer.

- Add the Universal Spatial Card sample with an A5 print, a measured image crop and a shared image/QR calibration profile.

- Preserve acquisition progress when the same reference-image GUID receives a new native instance ID; retain pose stability, tracking recovery and different-image boundaries. Expose acquisition stage and reset reason diagnostics.

- Add opt-in tracked-session retention for co-location: image loss/recreation/motion cannot move an established shared reference; real tracking loss still requires fresh localization.
- Gate unsafe native anchor runtimes before creating a manager, with a tested image-tracking fallback.
- Maintain physical references through local anchors and continuous image observations.
- Invalidate stale alignment after tracking/session/origin/focus changes and reacquire safely.
- Require a native image update after invalidation/resume instead of reacquiring from cached Tracking objects.
- Reject late anchor results, retain caller ownership and synchronize the replica reference before rendering.

## 0.3.0

- Match XR Observer Core 0.3.0 / protocol 3. Update host and viewer together.

## 0.2.0

- Complete application integration through Package Host/Viewer/discovery/alignment.
- Bounded authenticated upstream aggregation, source manifests and procedural visual catalog keys.
- Protocol 2 prevents mixing incompatible observer clients.


## 0.1.0

Initial portable observer package extraction.
