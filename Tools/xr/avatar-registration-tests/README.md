# Avatar / observer registration isolation regression

Run from the repository root (Editor validation only; no player build):

```sh
python3 Tools/xr/avatar-registration-tests/run.py
```

Use `--unity /absolute/path/to/Unity` for another Unity Editor location. Every run
creates a separate temporary project, writes `results.json` and `editor.log` there,
and exits nonzero on failure. It does not open or control the main project Editor.

The fixture compiles the production `XRTabletopPresence`, `XRTabletopAvatar`,
`XRAvatarTrackingVisibility`, `XRSharedPoseFrame`, `HeightLanTabletopPose`, and the
actual hand codec. It copies the observer's `CapturePhysicalPose` method verbatim
into a minimal adapter fixture. `Dependencies.cs.txt` supplies only the surrounding
scene, hardware, transport socket, cosmetics, TMPro and reference-math dependencies.
Avatar transforms, head/hand/name visibility, tracking transitions and arrival
counters execute the real production code in Unity. Tests also execute production
pose send/receive/relay validation; sockets themselves are deterministic doubles.

Coverage includes neither player localized, local-only / remote-only localization,
tracking loss after registration, repeated loss/recovery, absent observer component,
stable capture units, observer payload isolation, preserved identity/head/hands/
finger payloads, legacy calibration mismatch, and ordinary disconnect/untracked/
missing-pose behavior. Registration changes must not replay Avatar arrival.

`--presence /path/to/old/XRTabletopPresence.cs` can reproduce the old visibility
regression against the same fixture. For old sources that lack `WithSpatialFrame`,
the runner adds only that data-copy helper so the new adapter can compile; it keeps
the old capture and rendering branches intact.

`verification.json` records the baseline reproduction and latest successful run.
These tests do not replace device validation, actual TLS transport testing, native
tracking-provider testing, Sidekick skin rendering, or the full scene regression.
The full project's existing plane-placement validation was also updated to assert
that observer capture is a separate payload and preserves its actual frame scale.
