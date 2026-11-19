# Fixed Camera AprilTag

Import **Fixed Camera AprilTag** from the XR Observer Core package's **Samples** tab and open `FixedCameraAprilTag.unity`. Tested in Unity 6000.6.5f1 on macOS with the Built-in Render Pipeline. The sample acquires a rectified RGB image and its matching pose over a local connection. It uses a desktop USB camera through OpenCV and does not need an XR session. It displays a green cross, two check points and a raised orange block in the calibrated frame.

## Physical setup

- Fix the camera to a mount. Keep the same resolution, lens settings and crop used for calibration. Disable autofocus and digital zoom if the camera permits it.
- Print `AprilTag-36h11-7-80mm.svg` at actual size. Measure the printed black detection edge. It should be 80 mm; the surrounding white margin makes the whole print 100 mm. Place the tag flat on a rigid surface, horizontal or upright.
- The default reference origin is the tag centre, with +X toward the printed right, +Y out of the print and +Z toward the printed top. Edit `AprilTagReference.asset` to define a measured offset for your own reference or choose a different tag. Keep the bridge's `--tag-id` and `--tag-mm` consistent with that asset.

## Run the camera bridge

Use Python 3.9 or later with OpenCV from the imported sample's `Tools` folder. On macOS allow camera access for the terminal or Python host if prompted.

```sh
python3 -m venv .venv
source .venv/bin/activate
python -m pip install -r requirements.txt
python fixed_camera.py capture --camera 0 --width 1280 --height 720 --directory calibration
python fixed_camera.py calibrate --images calibration/*.png --square-mm 25 --output intrinsics.json
python fixed_camera.py serve --camera 0 --intrinsics intrinsics.json
```

In `capture`, hold a checkerboard at different distances, angles and places in the image. Press Space to save at least 10 good views and Q to exit. The defaults are 9 × 6 **inner corners** and 25 mm squares. Pass `--cols`, `--rows` and the measured `--square-mm` when your board differs. Start Play Mode in Unity after the bridge reports that it is ready. `serve --video recording.avi --intrinsics intrinsics.json` can replay video made with the same lens settings.

The bridge listens only on `127.0.0.1:17896` and sends the rectified frame with the pose calculated from that frame. It locks after a stable set of detections. While the fixed camera and reference stay put, a hidden or ambiguous tag leaves the last calibration in place. When the tag is again visible and sustained movement is detected, the sample removes the overlay until it acquires a new pose. If you move the camera while the tag is hidden, expose the tag again to validate the placement. Only one matching tag instance should be visible at a time.

`FixedCameraAprilTagSample.Alignment` exposes the shared reference as an `ObserverAlignmentProvider` for future host/viewer integration. The camera intrinsics are local to the machine. The shared reference profile describes the tag and the application's origin.

For a physical check, use the same print once horizontally and once upright. Use an oblique camera angle, compare the cross against marked points, cover and reveal the tag, then move the camera and verify reacquisition. A regular RGB feed does not supply real-world depth for object occlusion.
