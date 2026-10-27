# Android presentation fixes · 2026-10-27

## Bottle and liquid shaders

The Android build log available at the start of this task recorded both `JunkyardRocketClub/Polished PET` and `JunkyardRocketClub/Contained Liquid PBR` with **8 variants after built-in stripping, 0 after scriptable stripping, and 0 Vulkan internal programs**. The Resources materials already referenced both shaders, so missing material references were not the bottle problem.

Both shaders declared `_REFLECTION_PROBE_BLENDING` and `_REFLECTION_PROBE_BOX_PROJECTION` in one mutually exclusive `multi_compile_fragment` set. The mobile pipeline enables both features. URP's `ShaderScriptableStripper.StripUnusedFeatures_ReflectionProbes` requires enabled variants for both; no previous variant could satisfy that combination.

The features now have independent keyword sets. Reflection atlas, screen-space main-light shadow and soft-shadow quality declarations follow the installed URP shader conventions. The minimum target is explicitly 3.5 (GLES 3 capable). Global stripping remains enabled; no blanket Always Included override was added.

The runtime sky and terrain now load Resources material templates, retaining their shader dependencies rather than relying only on runtime `Shader.Find` calls.

`shader-compilation.json`: **124 shader stage compilations passed, 0 failed**, using Unity Editor's `ShaderData.Pass.CompileVariant` for Android Vulkan and GLES3x. Includes bottle/liquid base and simultaneous reflection features, atlas, fog modes, instancing, main-light shadows and soft-shadow quality variants, plus all sky/terrain passes. These checks do not run the Android GPU driver or prove a future player build's final variant count.

Repeat without building: `JunkyardRocketClub.Editor.AndroidPresentationValidation.Shaders()`.

## Full-screen masks and safe controls

Previously the entire `height-hud`, including dimming and transition layers, was inset to `Screen.safeArea`. The masks now extend back to the full viewport. The modal dialog has a separate safe content wrapper. Only the dialog animates during entry, keeping its backdrop stationary at every frame. The camera's bench framing and vignette use full viewport coordinates after safe-area conversion. Android `renderOutsideSafeArea` was already enabled and remains enabled.

Editor Play Mode results:

| Preview | Resolution | Checks |
| --- | --- | --- |
| Mobile landscape | 2532 × 1170 | 96 passed, 0 failed |
| PC | 1600 × 900 | 96 passed, 0 failed |

Each checks 4 screen rectangles (full area, left cutout, right cutout, all-edge insets) at 100%, 125% and 150% UI scale. Verifies full scene shade, modal backdrop and camera fade bounds; safe HUD bounds; primary/settings/library buttons and modal contents inside the safe area. Screenshots are in `Mobile/` and `PC/`. Safe-area injection exists only under `UNITY_EDITOR` and is cleared after each run.

Repeat: `JunkyardRocketClub.Editor.HeightSafeAreaEditor.Mobile()` or `.PC()`.

## App icon

- Default and all 8 Standalone icon sizes reference `Assets/JunkyardRocketClub/Art/Branding/JunkyardRocketClub-AppIcon-v1.png`.
- All 6 Android Adaptive sizes (432, 324, 216, 162, 108, 81) have a solid blue background and a transparent, safely padded foreground. Layer 0 is background; layer 1 is foreground. Both saved references were read back from Player Settings.
- Final Android assets: `JunkyardRocketClub-AdaptiveBackground-v1.png` and `JunkyardRocketClub-AdaptiveForeground-v1.png` in the same Branding directory. Foreground generated with the built-in imagegen tool; background is a native solid-colour texture. Prompts and provenance: `ArtSource/Branding/AppIcon-v1/README.md`.

No APK/player build or device installation was performed. No Android phone was connected, so physical-device rendering and launcher appearance remain unverified. The validation harness exits Play Mode after completing its checks; the scene remained clean and Android remained the active target.

## References consulted

- [Installed URP's public shader/stripping source](https://github.com/Unity-Technologies/Graphics/tree/master/Packages/com.unity.render-pipelines.universal) (the actual implementation used for diagnosis is the project's installed URP package, `ShaderScriptableStripper.cs`, `ShaderStripTool.cs` and `Lit.shader`).
- [Unity shader variant troubleshooting](https://unity.com/blog/engine-platform/shader-variants-optimization-troubleshooting-tips).
- [Unity Shader.Find and player inclusion](https://docs.unity.cn/6000.7/Documentation/ScriptReference/Shader.Find.html).
- [Unity Discussions: custom shader pink only in a build](https://discussions.unity.com/t/custom-shader-turns-pink-when-built/22533) (developer discussion; the bottle diagnosis above comes from this project's actual build log and URP source).
- [Unity Android renderOutsideSafeArea](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityeditor/playersettings/android/renderoutsidesafearea).
- [Unity SetPlatformIcons](https://docs.unity3d.com/cn/6000.0/ScriptReference/PlayerSettings.SetPlatformIcons.html) and [Android adaptive icon layers](https://source.android.com/docs/core/display/adaptive-icons).
