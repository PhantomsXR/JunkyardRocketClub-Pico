#!/usr/bin/env python3
"""Install the pinned PICO SDK locally with Unity 6.6 compatibility fixes."""

import json
from pathlib import Path
import subprocess
import tempfile


REPOSITORY = "https://github.com/Pico-Developer/PICO-Unity-Integration-SDK.git"
REVISION = "e0740bf309b26a0b9adae33c506514569bfe5d38"
LOCAL = Path(__file__).resolve().parents[2] / ".local"
DESTINATION = LOCAL / "pico-unity-integration-sdk"
PATCHES = (
    (
        "SpatialAudio/Runtime/PXR_Audio_Spatializer_SceneGeometry.cs",
        'GetInstanceID() + "_" +',
        'GetEntityId() + "_" +',
    ),
    (
        "Editor/PXR_BuildProcessor.cs",
        "PxrSettings.stereoRenderingModeAndroid == PXR_Settings.StereoRenderingModeAndroid.Multiview && firstGfxType == GraphicsDeviceType.OpenGLES2",
        "firstGfxType == GraphicsDeviceType.OpenGLES2 && PxrSettings?.stereoRenderingModeAndroid == PXR_Settings.StereoRenderingModeAndroid.Multiview",
    ),
    (
        "Editor/PXR_BuildProcessor.cs",
        "if (report.summary.platformGroup == BuildTargetGroup.Android)",
        "if (report.summary.platformGroup == BuildTargetGroup.Android && PXR_BuildProcessor.IsLoaderExists())",
    ),
    (
        "Editor/PXR_SDKBuildCheck.cs",
        "[InitializeOnLoad]",
        "// The project owns XR rig creation and build profile settings.",
    ),
    (
        "Editor/PXR_SDKSettingEditor.cs",
        "[InitializeOnLoadMethod]",
        "// Keep the vendor portal available through its menu.",
    ),
    (
        "Editor/Debugger/PXR_PicoDebuggerSetup.cs",
        "[InitializeOnLoad]",
        "// Do not copy optional debugger UI into the workshop project.",
    ),
    (
        "Runtime/Debugger/Scripts/Core/PXR_PicoDebuggerManager.cs",
        "[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]",
        "// The optional SDK debugger does not start with the workshop.",
    ),
    (
        "Runtime/Scripts/OpenXRFeatures/Features/PassthroughFeature.cs",
        """if (_enableVideoSeeThrough != 1)
                    {
                        _enableVideoSeeThrough = 1;
                        EnableSeeThroughManual(value);""",
        """if (_enableVideoSeeThrough != 1 && EnableSeeThroughManual(true))
                    {
                        _enableVideoSeeThrough = 1;""",
    ),
    (
        "Runtime/Scripts/OpenXRFeatures/Features/PassthroughFeature.cs",
        """if (!isInit)
            {
                isInit = initializePassthrough();
            }

            if (value)
            {
                createFullScreenLayer();""",
        """if (value)
            {
                if (!isInit)
                    isInit = initializePassthrough();
                if (!isInit || !createFullScreenLayer())
                    return false;""",
    ),
    (
        "Runtime/Scripts/OpenXRFeatures/Features/PassthroughFeature.cs",
        "        protected override void OnSessionStateChange(int oldState, int newState)",
        """        public static bool ReconstructionSessionFocused { get; private set; }

        protected override void OnSessionDestroy(ulong xrSessionId)
        {
            ReconstructionSessionFocused = false;
            isInit = false;
            isPause = false;
            _enableVideoSeeThrough = -1;
            base.OnSessionDestroy(xrSessionId);
        }

        protected override void OnSessionStateChange(int oldState, int newState)""",
    ),
    (
        "Runtime/Scripts/OpenXRFeatures/Features/PassthroughFeature.cs",
        "            base.OnSessionStateChange(oldState, newState);",
        """            base.OnSessionStateChange(oldState, newState);
            ReconstructionSessionFocused = newState == (int)UnityEngine.XR.OpenXR.NativeTypes.XrSessionState.Focused;""",
    ),
    (
        "Runtime/Scripts/OpenXRFeatures/Features/PassthroughFeature.cs",
        "EnableSeeThroughManual(EnableVideoSeeThrough);",
        "if (EnableVideoSeeThrough && !EnableSeeThroughManual(true)) _enableVideoSeeThrough = 0;",
    ),
)
SAMPLE_FOLDERS = ("Enterprise/Sample", "Platform/Samples", "SpatialAudio/Samples")
OPENXR_ASSEMBLIES = (
    "Runtime/Unity.XR.PICO.asmdef",
    "Editor/Unity.XR.PICO.Editor.asmdef",
    "Enterprise/PICOXR.TobSupport.asmdef",
    "Platform/Editor/PICO.Platform.Editor.asmdef",
)


def git(directory, *args):
    subprocess.run(["git", "-C", str(directory), *args], check=True)


def apply_patches(sdk):
    updates = {}
    for path, original, replacement in PATCHES:
        source = sdk / path
        contents = updates[source] if source in updates else source.read_bytes()
        line_ending = "\r\n" if b"\r\n" in contents else "\n"
        replacement = replacement.replace("\n", line_ending).encode()
        if replacement in contents:
            continue
        target = original.replace("\n", line_ending).encode()
        if target not in contents:
            raise SystemExit(f"Unexpected PICO SDK source in {path}")
        updates[source] = contents.replace(target, replacement)
    for source, contents in updates.items():
        source.write_bytes(contents)
    # Keep vendor demos out of the app's compilation, as with UPM Samples~.
    for path in SAMPLE_FOLDERS:
        samples = sdk / path
        if samples.is_dir():
            samples.rename(samples.with_name(samples.name + "~"))
            samples.with_suffix(".meta").unlink(missing_ok=True)
        samples.with_name(samples.name + "~.meta").unlink(missing_ok=True)
    # Keep OpenXR types available while switching profiles with PlayerSettings overrides.
    for path in OPENXR_ASSEMBLIES:
        assembly = sdk / path
        definition = json.loads(assembly.read_text(encoding="utf-8-sig"))
        defines = definition.setdefault("versionDefines", [])
        if not any(item["define"] == "PICO_OPENXR_SDK" for item in defines):
            defines.append({"name": "com.unity.xr.openxr", "expression": "1.16.0", "define": "PICO_OPENXR_SDK"})
            assembly.write_text(json.dumps(definition, indent=4) + "\n")


def main():
    marker = DESTINATION / ".jrc-sdk-revision"
    if DESTINATION.exists():
        if marker.is_file() and marker.read_text().strip() == REVISION:
            apply_patches(DESTINATION)
            print(f"PICO Unity Integration SDK 3.4.0 is ready at {DESTINATION}")
            return
        raise SystemExit(f"Review the existing SDK at {DESTINATION} before replacing it.")

    LOCAL.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="pico-sdk-", dir=LOCAL) as temp:
        directory = Path(temp)
        git(directory, "init", "--quiet")
        git(directory, "fetch", "--quiet", "--depth=1", REPOSITORY, REVISION)
        sdk = directory / "sdk"
        sdk.mkdir()
        command = ["git", "-C", str(directory), "archive", "FETCH_HEAD"]
        with subprocess.Popen(command, stdout=subprocess.PIPE) as archive:
            subprocess.run(["tar", "-xf", "-", "-C", str(sdk)], stdin=archive.stdout, check=True)
            if archive.wait():
                raise SystemExit("Could not extract the pinned PICO SDK.")
        apply_patches(sdk)
        (sdk / marker.name).write_text(REVISION + "\n")
        sdk.rename(DESTINATION)
    print(f"Installed PICO Unity Integration SDK 3.4.0 at {DESTINATION}")


if __name__ == "__main__":
    main()
