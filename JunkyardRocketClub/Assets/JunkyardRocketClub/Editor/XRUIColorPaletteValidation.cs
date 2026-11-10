#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string PaletteValidation="JRC.XR.PaletteValidation";
        static readonly string PaletteOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/MRSpatialUIV1/PaletteValidation"));
        [MenuItem("Junkyard Rocket Club/XR Hologram/UI palettes/Validate palette switching (no build)")]
        public static void ValidatePalettesMenu()=>ValidatePalettes("menu");
        static void ValidatePalettes(string id)
        {XRUIColorPaletteAssets.Ensure();SessionState.SetBool(PaletteValidation,true);ValidateSpatialGlass(id);}
        static bool SameRGB(Color a,Color b)=>Mathf.Abs(a.r-b.r)<.01f&&Mathf.Abs(a.g-b.g)<.01f&&Mathf.Abs(a.b-b.b)<.01f;
        static async Task VerifyPaletteEditing(WorkshopSession session,Action<bool,string> check)
        {
            if(!SessionState.GetBool(PaletteValidation,false))return;
            var ui=session.Tabletop.Workspace.UI;var library=ui.PaletteLibrary;
            check(library&&library.candidates.Length>=6,"Editable palette library and six candidates are included in Resources");
            var original=library.activePalette;var candidates=library.candidates;
            bool contrast=session.progress.data.uiHighContrast,transparency=session.progress.data.uiReduceTransparency;
            var surface=ui.Surface;var utility=ui.ButtonWorldPoint("settings-open");
            var primary=ui.Buttons["primary"];XRUIColorPalette temporary=null;
            try
            {
                ui.Controller.Inspect(session.shop.catalog.First(d=>d.id=="B01"));await Frames(5);
                var popover=ui.Popover;var anchor=popover.transform.position;
                int parts=session.Tabletop.Spatial.Materials.Tokens.Count;
                for(int i=0;i<candidates.Length;i++)
                {
                    var palette=candidates[i];if(!palette)continue;
                    library.SetActive(palette);await Frames(6);
                    check(ui.ActivePalette==palette&&SameRGB(primary.GetComponent<XRSpatialUISurface>().color,palette.normal.action),"Live preset switches main action: "+palette.displayName);
                    check(SameRGB(ui.Popover.GetComponentsInChildren<TMP_Text>().First(t=>t.name=="popover-title").color,palette.normal.text),"Open popover recolors without reopening: "+palette.displayName);
                    check(ui.Surface==surface&&ui.Popover==popover&&Vector3.Distance(anchor,popover.transform.position)<.0001f&&Vector3.Distance(utility,ui.ButtonWorldPoint("settings-open"))<.0001f,"Palette switch keeps live canvases and interaction planes stable: "+palette.displayName);
                    if(palette.opticalSeeThrough)check(primary.GetComponent<XRSpatialUISurface>().material.GetVector("_SurfaceLighting").y==0,"OST preset uses positive feedback without press darkening: "+palette.displayName);
                    CaptureDedicatedUI(session,"palette-"+i,PaletteOutput);
                }
                temporary=UnityEngine.Object.Instantiate(candidates[0]);temporary.name="Temporary palette editing fixture";
                library.SetActive(temporary);await Frames(4);
                var edit=new SerializedObject(temporary);
                edit.FindProperty("normal.action").colorValue=new Color(.42f,.15f,.78f,1);
                edit.FindProperty("normal.text").colorValue=new Color(.66f,.98f,.73f,1);
                edit.FindProperty("normal.icon").colorValue=new Color(.18f,.91f,.62f,1);
                edit.FindProperty("normal.selectedText").colorValue=new Color(.93f,.65f,.32f,1);
                edit.FindProperty("hoverColor").colorValue=new Color(.90f,.25f,.65f,1);
                edit.ApplyModifiedProperties();await Frames(6);
                check(SameRGB(primary.GetComponent<XRSpatialUISurface>().color,temporary.normal.action),"Inspector-style SerializedObject color edits update the active action without recompiling");
                check(SameRGB(ui.Popover.GetComponentsInChildren<TMP_Text>().First(t=>t.name=="popover-title").color,temporary.normal.text),"Semantic text roles follow live color edits");
                check(ui.Surface.GetComponentsInChildren<XRSpatialUIIcon>().All(icon=>SameRGB(icon.color,temporary.normal.icon)),"Navigation icons follow their palette role");
                check(SameRGB(ui.Buttons["part-B01"].GetComponentsInChildren<TMP_Text>().First(t=>t.name=="material-name-B01").color,temporary.normal.selectedText),"Selected material text preserves its separate palette role");
                check(SameRGB(primary.GetComponent<XRSpatialUISurface>().material.GetColor("_HoverColor"),temporary.hoverColor),"Proximity highlight color comes from the asset, not shader constants");
                session.progress.data.uiHighContrast=true;ui.RefreshNow();await Frames(4);
                check(SameRGB(ui.Popover.GetComponentInChildren<XRSpatialUISurface>().color,temporary.highContrast.surface),"High contrast resolves its independently editable color set");
                session.progress.data.uiHighContrast=false;session.progress.data.uiReduceTransparency=true;ui.RefreshNow();await Frames(4);
                check(ui.Popover.GetComponentInChildren<XRSpatialUISurface>().color.a>.99f,"Reduced transparency overrides alpha without changing palette RGB");
                library.activePalette=null;library.candidates=Array.Empty<XRUIColorPalette>();library.NotifyChanged();await Frames(5);
                check(ui.ActivePalette&&ui.Surface==surface&&ui.Popover==popover,"An empty palette library uses a safe runtime fallback without dropping the interface");
                check(session.Tabletop.Spatial.Materials.Tokens.Count==parts,"Palette editing does not dispense materials or change gameplay state");
            }
            finally
            {
                library.candidates=candidates;library.activePalette=original;library.NotifyChanged();
                session.progress.data.uiHighContrast=contrast;session.progress.data.uiReduceTransparency=transparency;ui.ClosePopover();ui.Controller.CancelSelection();ui.RefreshNow();
                if(temporary)UnityEngine.Object.Destroy(temporary);
            }
            await Frames(5);
        }
        static void SavePaletteRegression(CameraReport report)
        {
            if(!SessionState.GetBool(PaletteValidation,false))return;
            Directory.CreateDirectory(PaletteOutput);File.WriteAllText(Path.Combine(PaletteOutput,"acceptance.json"),JsonUtility.ToJson(report,true));SessionState.SetBool(PaletteValidation,false);
        }
    }
}
#endif
