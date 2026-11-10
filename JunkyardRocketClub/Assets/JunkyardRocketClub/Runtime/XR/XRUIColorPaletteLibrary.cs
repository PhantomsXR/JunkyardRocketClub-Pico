using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR UI/Palette Library",fileName="PaletteLibrary")]
    public sealed class XRUIColorPaletteLibrary : ScriptableObject
    {
        public const string ResourcePath="XRUI/PaletteLibrary";
        [Tooltip("编辑或切换此资产即可更新所有运行中的 XR 界面；停止 Play 后选择仍会保存。")]
        public XRUIColorPalette activePalette;
        public XRUIColorPalette[] candidates=Array.Empty<XRUIColorPalette>();
        [NonSerialized] int revision;
        public int Revision=>revision;
        public XRUIColorPalette Active
        {
            get
            {
                if(activePalette)return activePalette;
                if(candidates!=null)foreach(var candidate in candidates)if(candidate)return candidate;
                return null;
            }
        }
        public void SetActive(XRUIColorPalette palette){if(activePalette==palette)return;activePalette=palette;NotifyChanged();}
        public void NotifyChanged(){unchecked{revision++;}}
        void OnValidate()=>NotifyChanged();
    }
}
