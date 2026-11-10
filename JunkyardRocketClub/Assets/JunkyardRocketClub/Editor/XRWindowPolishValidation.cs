#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string WindowPolishValidation="JRC.XR.WindowPolishValidation";
        static readonly string WindowPolishOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWindowPolish"));
        static void PrepareWindowPalettes()
        {
            foreach(var palette in Resources.LoadAll<XRUIColorPalette>("XRUI/Palettes"))
            {
                void Set(XRUIColorSet colours)
                {
                    var surface=colours.surface;surface.a=palette.opticalSeeThrough?1:.96f;colours.windowSurface=surface;
                    var section=Color.Lerp(surface,colours.icon,.04f);section.a=.4f;colours.windowSection=section;
                    var rule=colours.icon;rule.a=palette.opticalSeeThrough?.38f:.16f;colours.windowRule=rule;
                    var control=colours.icon;control.a=.82f;colours.windowControl=control;
                    var input=Color.Lerp(surface,colours.icon,.035f);input.a=palette.opticalSeeThrough?1:.94f;colours.windowInput=input;
                }
                Set(palette.normal);Set(palette.highContrast);palette.NotifyChanged();EditorUtility.SetDirty(palette);
            }
            AssetDatabase.SaveAssets();
        }
        static async Task VerifyWindowFamily(WorkshopSession s,Action<bool,string> check)
        {
            Directory.CreateDirectory(WindowPolishOutput);var ui=s.Tabletop.Workspace.UI;var library=ui.PaletteLibrary;var original=library.activePalette;
            foreach(var entry in new[]{("settings-open","help"),("collection-open","blueprints"),("friends-open","friends"),("points","growth")})
            {
                ui.OpenUtility(entry.Item1);await Frames(5);
                var card=ui.Popover.GetComponentsInChildren<XRSpatialUISurface>().First(g=>g.Container);
                check(card.Refined&&card.Radius<=18&&card.StrokeWidth<1&&card.ColorRole==XRUIColorRole.WindowSurface,"Refined palette-driven card treatment is shared by the "+entry.Item2+" window");
                check(ui.Popover.GetComponentsInChildren<Button>().SelectMany(b=>b.GetComponentsInChildren<TMP_Text>()).All(t=>t.fontSize<=18),"The "+entry.Item2+" window uses lighter, smaller button typography");
                check(ui.Popover.GetComponentsInChildren<TMP_InputField>().All(field=>string.IsNullOrEmpty(field.text)||!field.placeholder.isActiveAndEnabled),"Populated inputs hide their placeholder instead of overlapping text in the "+entry.Item2+" window");
                var root=(RectTransform)ui.Popover.transform;var center=root.TransformPoint(root.rect.center);
                CaptureUsabilityDetail(s,"window-"+entry.Item2,center,-root.forward*.36f,WindowPolishOutput,60);ui.ClosePopover();await Frames(3);
            }
            ui.ShowInformation("窗口配色","文字、细线、输入和按钮共用当前 UI 的调色板。");await Frames(4);var popover=ui.Popover;var position=popover.transform.position;
            try
            {
                foreach(var candidate in library.candidates)
                {
                    library.SetActive(candidate);await Frames(5);
                    var card=popover.GetComponentsInChildren<XRSpatialUISurface>().First(g=>g.Container);
                    var colour=candidate.Resolve(XRUIColorRole.WindowSurface,s.progress.data.uiHighContrast,s.progress.data.uiReduceTransparency);
                    check(SameRGB(card.color,colour)&&popover==ui.Popover&&Vector3.Distance(position,popover.transform.position)<.001f,"An open window follows the editable palette without rebuilding or moving: "+candidate.name);
                }
            }
            finally{library.SetActive(original);ui.ClosePopover();await Frames(3);}
        }
        static async Task VerifyResultRecovery(WorkshopSession s,Action<bool,string> check)
        {
            var ui=s.Tabletop.Workspace.UI;var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var lastField=typeof(WorkshopSession).GetField("<LastReport>k__BackingField",flags);var currentField=typeof(WorkshopSession).GetField("<CurrentReport>k__BackingField",flags);
            var last=s.LastReport;var current=s.CurrentReport;string id=ui.DisplayedResult.flightId;
            try
            {
                lastField.SetValue(s,null);currentField.SetValue(s,null);ui.RefreshNow();await Frames(4);
                check(ui.DisplayedResult!=null&&ui.DisplayedResult.flightId==id&&ui.ResultCanvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="result-height"&&t.text==last.peak.ToString("F1")+" m"),"The settled report snapshot remains readable if the source report is temporarily unavailable");
                typeof(XRWorkshopUI).GetMethod("ResetResultSnapshot",flags).Invoke(ui,null);typeof(XRWorkshopUI).GetMethod("RebuildPhase",flags).Invoke(ui,null);await Frames(4);
                check(ui.DisplayedResult==null&&ui.ResultCanvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="result-loading"),"A result opened before its report is ready shows a loading state instead of empty or fabricated numbers");
                lastField.SetValue(s,last);currentField.SetValue(s,current);ui.RefreshNow();await Frames(6);
                check(ui.DisplayedResult!=null&&ui.DisplayedResult.flightId==last.flightId&&ui.ResultDetailsScroll&&ui.ResultCanvas.GetComponentsInChildren<TMP_Text>().Any(t=>t.name=="result-summary"),"Late settlement data automatically restores the full report without another phase transition");
            }
            finally{lastField.SetValue(s,last);currentField.SetValue(s,current);ui.RefreshNow();await Frames(5);}
            var all=ui.ResultCanvas.GetComponentsInChildren<TMP_Text>().ToDictionary(t=>t.name);
            check(all["result-duration"].text==last.duration.ToString("F1")+" s"&&all["result-distance"].text==last.maximumHorizontalDistance.ToString("F1")+" m"&&all["result-mass"].text==(last.launchMass*1000).ToString("F0")+" g"&&all["result-tilt"].text==last.maximumAscentTilt.ToString("F0")+"°","Time, distance, launch mass and tilt stay directly visible alongside the height metric");
            var panel=ui.ResultCanvas.GetComponentInChildren<XRSpatialUISurface>();
            check(panel.Refined&&panel.ColorRole==XRUIColorRole.WindowSurface&&ui.ResultCanvas.GetComponentsInChildren<Button>().All(b=>b.GetComponent<XRSpatialUISurface>().StrokeWidth<1),"The chin-height results window shares the refined window palette and thin action outlines");
            CaptureUsabilityDetail(s,"result-overview",ui.ResultCanvas.transform.position,-ui.ResultCanvas.transform.forward*.35f,WindowPolishOutput,60);
        }
    }
}
#endif
