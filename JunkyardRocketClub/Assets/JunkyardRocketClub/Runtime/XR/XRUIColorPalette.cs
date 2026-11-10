using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    public enum XRUIColorRole
    {
        Surface, Control, Dock, Text, SecondaryText, Icon, Action, ActionText,
        Selected, SelectedText, Track, Thumb, Progress, Input, Caret, TextSelection,
        EventMarker, ChartGrid, ChartCurrent, ChartPrevious, PressureSafe, PressureWarning, PressureDanger,
        SocketAvailable, SocketCandidate, SocketReady,
        WindowSurface, WindowSection, WindowRule, WindowControl, WindowInput, WindowText, WindowMuted, WindowIcon, MaterialArea, MaterialAreaOutline, AssemblyArea,
        MemberReady, MemberNotReady, LaunchReady, LaunchUnavailable
    }

    [Serializable]
    public sealed class XRUIColorSet
    {
        [Header("容器与控件 / Surfaces")]
        public Color surface=new Color(.17f,.185f,.215f,.91f);
        public Color control=new Color(.24f,.26f,.30f,.58f);
        public Color dock=new Color(.22f,.24f,.28f,.18f);
        public Color input=new Color(.24f,.26f,.30f,.58f);
        [Header("文字与图标 / Content")]
        public Color text=new Color(.96f,.97f,.98f);
        public Color secondaryText=new Color(.75f,.78f,.83f);
        public Color icon=new Color(.96f,.97f,.98f);
        [Header("主操作与选中 / Actions and selection")]
        public Color action=new Color(1,.37f,.075f);
        public Color actionText=new Color(.96f,.97f,.98f);
        public Color selected=new Color(.86f,.88f,.91f,.98f);
        public Color selectedText=new Color(.085f,.10f,.13f);
        [Header("滑条与输入 / Sliders and editing")]
        public Color track=new Color(.45f,.48f,.54f);
        public Color thumb=new Color(.86f,.88f,.91f,.98f);
        public Color progress=new Color(.86f,.88f,.91f,.98f);
        public Color pressureSafe=new Color(.96f,.98f,1,1),pressureWarning=new Color(1,.57f,.17f,1),pressureDanger=new Color(1,.22f,.15f,1);
        public Color caret=new Color(.96f,.97f,.98f);
        public Color textSelection=new Color(1,.45f,.15f,.35f);
        [Header("事件与图表 / Reports")]
        public Color eventMarker=new Color(.86f,.88f,.91f,.98f);
        public Color chartGrid=new Color(.70f,.75f,.83f,.25f);
        public Color chartCurrent=new Color(1,.55f,.20f);
        public Color chartPrevious=new Color(.65f,.80f,.93f);
        [Header("装配接口 / Assembly sockets")]
        public Color socketAvailable=new Color(.82f,.94f,1),socketCandidate=new Color(1,.84f,.36f),socketReady=new Color(.48f,1,.76f);
        [Header("浮动窗口 / Floating windows")]
        public Color windowSurface=new Color(.105f,.135f,.17f,.94f),windowSection=new Color(.18f,.22f,.27f,.45f);
        public Color windowRule=new Color(.82f,.9f,1,.17f),windowControl=new Color(.87f,.93f,1,.72f),windowInput=new Color(.17f,.205f,.25f,.9f);

        [Header("材料区 / Material area")]
        [Tooltip("Alpha 最大 0.02，默认 2% 不透明（98% 透明）。")]
        public Color materialArea=new Color(1,1,1,.02f);
        public Color materialAreaOutline=Color.white;
        [Tooltip("装配圆盘底色。Alpha 最大 0.02，默认 2% 不透明（98% 透明）。")]
        public Color assemblyArea=new Color(1,1,1,.02f);

        [Header("成员准备状态 / Member readiness")]
        public Color memberReady=new Color(.3f,.95f,.5f,1),memberNotReady=new Color(1,.27f,.23f,1);
        [Header("发射操作状态 / Launch availability")]
        public Color launchReady=new Color(1,.25f,.16f,1),launchUnavailable=new Color(.35f,.38f,.42f,.85f);

        public Color Get(XRUIColorRole role)
        {
            switch(role)
            {
                case XRUIColorRole.MaterialArea:return materialArea;case XRUIColorRole.MaterialAreaOutline:return materialAreaOutline;case XRUIColorRole.AssemblyArea:return assemblyArea;case XRUIColorRole.Surface:return surface;case XRUIColorRole.Control:return control;
                case XRUIColorRole.Dock:return dock;case XRUIColorRole.Text:return text;
                case XRUIColorRole.SecondaryText:return secondaryText;case XRUIColorRole.Icon:return icon;
                case XRUIColorRole.Action:return action;case XRUIColorRole.ActionText:return actionText;
                case XRUIColorRole.Selected:return selected;case XRUIColorRole.SelectedText:return selectedText;
                case XRUIColorRole.Track:return track;case XRUIColorRole.Thumb:return thumb;
                case XRUIColorRole.Progress:return progress;case XRUIColorRole.Input:return input;
                case XRUIColorRole.Caret:return caret;case XRUIColorRole.TextSelection:return textSelection;
                case XRUIColorRole.SocketAvailable:return socketAvailable;case XRUIColorRole.SocketCandidate:return socketCandidate;case XRUIColorRole.SocketReady:return socketReady;
                case XRUIColorRole.WindowSurface:return windowSurface;case XRUIColorRole.WindowSection:return windowSection;case XRUIColorRole.WindowRule:return windowRule;
                case XRUIColorRole.WindowControl:return windowControl;case XRUIColorRole.WindowInput:return windowInput;case XRUIColorRole.WindowText:return text;case XRUIColorRole.WindowMuted:return secondaryText;case XRUIColorRole.WindowIcon:return icon;
                case XRUIColorRole.EventMarker:return eventMarker;case XRUIColorRole.ChartGrid:return chartGrid;
                case XRUIColorRole.ChartCurrent:return chartCurrent;case XRUIColorRole.ChartPrevious:return chartPrevious;
                case XRUIColorRole.PressureSafe:return pressureSafe;case XRUIColorRole.PressureWarning:return pressureWarning;case XRUIColorRole.PressureDanger:return pressureDanger;
                case XRUIColorRole.MemberReady:return memberReady;case XRUIColorRole.MemberNotReady:return memberNotReady;
                case XRUIColorRole.LaunchReady:return launchReady;case XRUIColorRole.LaunchUnavailable:return launchUnavailable;
                default:return text;
            }
        }
    }

    [CreateAssetMenu(menuName="Junkyard Rocket Club/XR UI/Color Palette",fileName="New XR UI Palette")]
    public sealed class XRUIColorPalette : ScriptableObject
    {
        public string displayName="Smoked Glass";
        [TextArea(2,5)] public string notes;
        [Tooltip("OST 起测方案。Alpha=1 不能遮挡真实背景，仍需在设备上验证。")]
        public bool opticalSeeThrough;
        public bool solidSurfaces;
        public XRUIColorSet normal=new XRUIColorSet();
        public XRUIColorSet highContrast=new XRUIColorSet
        {
            surface=new Color(.045f,.055f,.075f,1),control=new Color(.15f,.17f,.20f,1),
            dock=new Color(.15f,.17f,.20f,1),input=new Color(.15f,.17f,.20f,1),
            secondaryText=new Color(.88f,.90f,.93f)
        };
        [Header("接近、接触与边缘 / Feedback")]
        public Color rimColor=Color.white;
        public Color hoverColor=Color.white;
        public Color contactColor=Color.white;
        public Color sheenColor=Color.white;
        [Range(0,1)] public float rimStrength=.18f;
        [Range(0,1)] public float hoverStrength=.145f;
        [Range(0,1)] public float contactStrength=.11f;
        [Range(0,1)] public float sheenStrength=.055f;
        [Range(0,1)] public float gradientStrength=.065f;
        [Range(0,1)] public float pressDimming=.055f;
        [Range(0,1)] public float disabledAlpha=.60f;
        [NonSerialized] int revision;
        public int Revision=>revision;
        public void NotifyChanged(){unchecked{revision++;}}
        void OnValidate()
        {if(normal==null)normal=new XRUIColorSet();if(highContrast==null)highContrast=new XRUIColorSet();NotifyChanged();}
        public Color Resolve(XRUIColorRole role,bool contrast,bool reduceTransparency)
        {
            var set=contrast?highContrast:normal;var result=(set??normal??new XRUIColorSet()).Get(role);
            if((contrast||reduceTransparency||solidSurfaces)&&(role==XRUIColorRole.Surface||role==XRUIColorRole.Control||role==XRUIColorRole.Dock||role==XRUIColorRole.Input||role==XRUIColorRole.WindowSurface||role==XRUIColorRole.WindowInput))result.a=1;
            if(role==XRUIColorRole.MaterialArea)result.a=Mathf.Clamp(result.a,0,.02f);
            if(role==XRUIColorRole.AssemblyArea)result.a=Mathf.Clamp(result.a,0,.02f);
            return result;
        }
        public void ApplyTo(Material material)
        {
            if(!material)return;
            material.SetColor("_RimColor",rimColor);material.SetColor("_HoverColor",hoverColor);
            material.SetColor("_ContactColor",contactColor);material.SetColor("_SheenColor",sheenColor);
            material.SetVector("_FeedbackStrength",new Vector4(rimStrength,hoverStrength,contactStrength,sheenStrength));
            material.SetVector("_SurfaceLighting",new Vector4(gradientStrength,opticalSeeThrough?0:pressDimming,opticalSeeThrough?1:0,0));
        }
    }
}
