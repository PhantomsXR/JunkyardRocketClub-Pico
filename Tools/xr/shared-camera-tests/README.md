# Shared camera regression

Use an isolated Unity project with XR Observer Core, AR Foundation Adapter and the TLS certificate provider. Import **Fixed Camera AprilTag** and **Shared Fixed Camera** from Package Manager. Copy the test asmdef and the C# fixture into an Assets test folder and remove the `.txt` suffix from the C# copy.

Install the OpenCV requirement from the Core sample. Run `python Tools/xr/shared-camera-tests/prepare.py /tmp/shared-camera-fixtures` from the repository root. Launch Unity with `XROBS_SHARED_FIXTURES=/tmp/shared-camera-fixtures` and `XROBS_FIXED_PYTHON` set to the absolute path of that Python interpreter. Run the `SharedCameraTests` PlayMode tests with graphics enabled. The fixtures deliver synthetic AR image observations through AR Foundation, use the actual local camera bridge and TLS connection, and check the Unity render. They write one JSON report and one overlay PNG per orientation beside the replay files.
