# Project integration

Official Rokid OpenXR Plugin 3.0.3, pinned to the AR Studio documentation version.
Source: https://npm.rokid.com/com.rokid.openxr/-/com.rokid.openxr-3.0.3.tgz
Archive SHA-1: `a5f3aa0daa9102601dbfbae5250c58881fd03ce4`.

Local changes are restricted to Editor integration:

- `DefineMacroOnImport.cs`: disable the initialization attribute that automatically writes a global platform define. The application's Build Profile supplies platform defines.
- `RokidImageLibraryBuildProcessor.cs`: skip image-library processing when the Rokid OpenXR feature is disabled, so unrelated builds do not invoke vendor tools.
- `RokidOpenxr.Editor.asmdef`: reference `Unity.XR.OpenXR` for that feature check.

SDK runtime C#, interaction profiles, native AAR, samples and dependency declarations are unchanged. Existing higher Unity package versions resolve without downgrades. No UXR interaction system or MRTK is installed, and the vendor's input-action replacement command is not used.

The project's `XRRokidSetup` installs a native-plugin inclusion delegate: the AAR and its manifest are included only when the Rokid Build Profile and Rokid runtime feature are active. The original importer remains Android-only and excludes Editor.
