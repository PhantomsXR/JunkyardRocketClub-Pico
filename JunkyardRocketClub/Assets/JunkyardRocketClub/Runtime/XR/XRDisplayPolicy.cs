using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace JunkyardRocketClub
{
    // Display capabilities only. Input, tracking space and interaction stay with Unity XR.
    public static class XRDisplayPolicy
    {
        static readonly List<XRDisplaySubsystem> displays=new();
        static XRUIColorPalette opticalPalette;
#if UNITY_EDITOR
        public static bool? OpticalSeeThroughOverride {get;set;}
        public static bool? RokidOverride {get;set;}
#endif
        public static float WorkspaceScale=>RokidDevice ? .7f : 1f;
        public static float EyeResolutionScale(bool highQuality)=>highQuality?(PicoDevice?1.10f:1f):.85f;
#if JRC_PICO
        public const bool PicoDevice = true;
#else
        public const bool PicoDevice = false;
#endif
        public static bool RokidDevice
        {
            get
            {
#if UNITY_EDITOR
                if(RokidOverride.HasValue)return RokidOverride.Value;
#endif
#if JRC_ROKID
                return true;
#else
                return false;
#endif
            }
        }
        public static bool OpticalSeeThrough
        {
            get
            {
#if UNITY_EDITOR
                if(OpticalSeeThroughOverride.HasValue)return OpticalSeeThroughOverride.Value;
#endif
#if JRC_ROKID
                return true;
#elif JRC_PICO
                return false;
#else
                if(!XRSettings.isDeviceActive)return false;
                SubsystemManager.GetSubsystems(displays);
                foreach(var display in displays)if(display.running&&!display.displayOpaque)return true;
                return false;
#endif
            }
        }
        public static XRUIColorPalette Palette(XRUIColorPalette selected)
        {
            if(!OpticalSeeThrough||selected&&selected.opticalSeeThrough)return selected;
            if(!opticalPalette)opticalPalette=Resources.Load<XRUIColorPalette>("XRUI/Palettes/OST-CoolWhite");
            return opticalPalette?opticalPalette:selected;
        }
    }
}
