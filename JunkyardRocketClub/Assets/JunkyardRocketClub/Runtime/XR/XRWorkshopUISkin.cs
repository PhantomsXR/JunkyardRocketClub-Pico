using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        [SerializeField] XRUIColorPaletteLibrary paletteLibrary;
        XRUIColorPalette fallbackPalette,lastPalette;
        int paletteRevision=int.MinValue,libraryRevision=int.MinValue;
        bool previousContrast,previousTransparency,previousMotion;
        public XRUIColorPaletteLibrary PaletteLibrary=>paletteLibrary;
        public XRUIColorPalette ActivePalette=>XRDisplayPolicy.Palette(paletteLibrary&&paletteLibrary.Active?paletteLibrary.Active:fallbackPalette);
        bool ReducedTransparency=>S.progress!=null&&S.progress.data.uiReduceTransparency;
        bool Opaque=>HighContrast||ReducedTransparency||ActivePalette&&ActivePalette.solidSurfaces;
        Color ColorFor(XRUIColorRole role)=>role==XRUIColorRole.PressureSafe||role==XRUIColorRole.PressureWarning||role==XRUIColorRole.PressureDanger||(int)role>=(int)XRUIColorRole.WindowSurface?ActivePalette.Resolve(role,HighContrast,ReducedTransparency):MinimalColor(role);
        Color Glass=>ColorFor(XRUIColorRole.Surface);
        Color ControlFill=>ColorFor(XRUIColorRole.Control);
        Color SelectedFill=>ColorFor(XRUIColorRole.Selected);
        Color SelectedInk=>ColorFor(XRUIColorRole.SelectedText);
        void InitializePalette()
        {
            paletteLibrary=Resources.Load<XRUIColorPaletteLibrary>(XRUIColorPaletteLibrary.ResourcePath);
            fallbackPalette=ScriptableObject.CreateInstance<XRUIColorPalette>();fallbackPalette.name="XR palette fallback";
            fallbackPalette.hideFlags=HideFlags.HideAndDontSave;owned.Add(fallbackPalette);
        }
        void RefreshPaletteIfNeeded()
        {
            var palette=ActivePalette;int revision=paletteLibrary?paletteLibrary.Revision:0;bool motion=S.progress.data.uiReduceMotion;
            if(palette==lastPalette&&paletteRevision==palette.Revision&&libraryRevision==revision&&previousContrast==HighContrast&&previousTransparency==ReducedTransparency&&previousMotion==motion)return;
            lastPalette=palette;paletteRevision=palette.Revision;libraryRevision=revision;previousContrast=HighContrast;previousTransparency=ReducedTransparency;previousMotion=motion;
            ApplySpatialTheme();
        }
        bool MainAction(string id)=>id=="primary"||id=="material-select"||id=="confirm"||id=="save-blueprint"||id=="result-save"||id=="rename-save"||id=="import-apply"||id=="stage-apply";
        void StyleButton(Button button,bool selected=false)
        {
            if(!button)return;var graphic=button.GetComponent<XRSpatialUISurface>();var feedback=button.GetComponent<XRUGUIButtonFeedback>();
            if(!graphic||!feedback)return;
            var fill=selected?SelectedFill:MainAction(button.name)?Gold:ControlFill;
            bool window=IsWindow(button.transform);
            if(window&&!selected){fill=ColorFor(XRUIColorRole.WindowControl);fill.a*=MainAction(button.name)?1:.65f;graphic.StrokeWidth=MainAction(button.name)?.85f:.65f;}
            if(!selected && button.transform.parent==utilityDock && button.name!="primary")fill=ColorFor(XRUIColorRole.Dock);
            feedback.Appearance(fill,selected?SelectedInk:window?ColorFor(XRUIColorRole.WindowText):MainAction(button.name)?ColorFor(XRUIColorRole.ActionText):Ink,selected,Opaque,S.progress!=null&&S.progress.data.uiReduceMotion,ActivePalette.disabledAlpha);
            feedback.SolidInk=ActivePalette.opticalSeeThrough?(window?ColorFor(XRUIColorRole.WindowText):Ink):window&&fill.grayscale<=.45f?Color.white:new Color(.035f,.045f,.055f);
            foreach(var label in button.GetComponentsInChildren<TMP_Text>(true))
                if(!selected&&textRoles.TryGetValue(label,out var role)&&(role==XRUIColorRole.SecondaryText||role==XRUIColorRole.WindowMuted))label.color=ColorFor(role);
            feedback.RefreshContentColours();
        }
        void RefreshSelectionStyles()
        {
            foreach(var pair in buttons)
            {
                bool applicable=false,selected=false;
                if(pair.Key.StartsWith("part-",StringComparison.Ordinal)){applicable=true;selected=Controller.Selected&&pair.Key=="part-"+Controller.Selected.id;}
                else if(pair.Key.StartsWith("quantity-",StringComparison.Ordinal)){applicable=true;selected=pair.Key=="quantity-"+Controller.Quantity;}
                else if(pair.Key.StartsWith("liquid-",StringComparison.Ordinal)){applicable=true;selected=S.liquid&&pair.Key=="liquid-"+S.liquid.id;}
                if(!applicable||!pair.Value)continue;var state=pair.Value.GetComponent<XRUGUIButtonFeedback>();
                if(state&&state.Selected!=selected)StyleButton(pair.Value,selected);
            }
        }
        void ApplySpatialTheme()
        {
            ActivePalette.ApplyTo(glassMaterial);glassMaterial.SetVector("_SurfaceLighting",new Vector4(.015f,ActivePalette.opticalSeeThrough?0:.015f,ActivePalette.opticalSeeThrough?1:0,0));glassMaterial.SetVector("_FeedbackStrength",new Vector4(.04f,.10f,.05f,0));
            ApplyWindowGraphics();
            foreach(var entry in textRoles)if(entry.Key)entry.Key.color=ColorFor(entry.Value);
            foreach(var canvas in new[]{Surface,Popover})
            {
                if(!canvas)continue;
                foreach(var image in canvas.GetComponentsInChildren<XRSpatialUISurface>(true))
                {
                    image.Contrast=Opaque;
                    image.color=ColorFor(image.ColorRole);
                    image.SetVerticesDirty();
                }
                foreach(var icon in canvas.GetComponentsInChildren<XRSpatialUIIcon>(true))icon.color=ColorFor(IsWindow(icon.transform)?XRUIColorRole.WindowIcon:XRUIColorRole.Icon);
                foreach(var field in canvas.GetComponentsInChildren<TMP_InputField>(true)){field.caretColor=ColorFor(XRUIColorRole.Caret);field.selectionColor=ColorFor(XRUIColorRole.TextSelection);}
                foreach(var chart in canvas.GetComponentsInChildren<XRFlightPlotGraphic>(true))chart.ApplyPalette(ActivePalette,HighContrast);
            }
            foreach(var pair in buttons)if(pair.Value){var feedback=pair.Value.GetComponent<XRUGUIButtonFeedback>();if(feedback)StyleButton(pair.Value,feedback.Selected);}
            foreach(var slider in sliders.Values)
            {
                if(!slider||!slider.handleRect)continue;var feedback=slider.handleRect.GetComponent<XRUGUIButtonFeedback>();
                if(feedback)feedback.Appearance(ColorFor(XRUIColorRole.Thumb),Ink,false,Opaque,S.progress.data.uiReduceMotion,ActivePalette.disabledAlpha);
            }
        }
        void AddDockIcon(Button button,string symbol,float size=20)
        {
            var rect=(RectTransform)button.transform;var label=button.GetComponentInChildren<TMP_Text>();
            var icon=Rect(rect,"Navigation icon",new Vector2(-rect.sizeDelta.x*.5f+16,0),new Vector2(size,size)).gameObject.AddComponent<XRSpatialUIIcon>();icon.Symbol=symbol;icon.color=ColorFor(XRUIColorRole.Icon);icon.raycastTarget=false;
            label.rectTransform.anchoredPosition=new Vector2(10,0);label.rectTransform.sizeDelta-=new Vector2(24,0);
            label.fontSize=18;
        }
        void AddReplayEvents(FlightReport report)
        {
            if(report==null||report.duration<=0)return;
            var peak=report.events.Find(e=>e.kind=="APOGEE");
            var landing=report.events.Find(e=>e.kind=="LANDED");
            float previous=float.NegativeInfinity;
            foreach(var item in new[]{peak,landing})
            {
                if(item==null)continue;float x=Mathf.Clamp01(item.time/report.duration)*380-190;
                var tick=Box(phasePanel,"Replay event marker",new Vector2(x,24),new Vector2(3,12),ColorFor(XRUIColorRole.EventMarker),false);tick.GetComponent<XRSpatialUISurface>().Radius=1;
                if(x-previous>=100)
                {var label=MakeText(phasePanel,"event-"+item.kind,item==peak?"最高点":"落地",new Vector2(Mathf.Clamp(x,-190,190),-27),new Vector2(100,24),13,XRUIColorRole.SecondaryText);label.alignment=TextAlignmentOptions.Center;previous=x;}
            }
        }
    }

    // A uGUI rendering of the project's existing HeightIcon line vocabulary.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class XRSpatialUIIcon : MaskableGraphic
    {
        public string Symbol;
        public RocketPartDefinition Definition;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var r=rectTransform.rect;float s=Mathf.Min(r.width,r.height)/24;
            Vector2 P(float x,float y)=>r.center+new Vector2(x-12,12-y)*s;
            void Segment(Vector2 a,Vector2 b)
            {
                var tangent=(b-a).normalized;var normal=new Vector2(-tangent.y,tangent.x)*s*.65f;int n=mesh.currentVertCount;
                mesh.AddVert(a-normal,color,Vector2.zero);mesh.AddVert(a+normal,color,Vector2.zero);mesh.AddVert(b+normal,color,Vector2.zero);mesh.AddVert(b-normal,color,Vector2.zero);
                mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n,n+2,n+3);
            }
            void Line(params float[] p){for(int i=2;i<p.Length;i+=2)Segment(P(p[i-2],p[i-1]),P(p[i],p[i+1]));}
            void Circle(float x,float y,float radius){for(int i=0;i<32;i++){float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;Segment(P(x+Mathf.Cos(a)*radius,y+Mathf.Sin(a)*radius),P(x+Mathf.Cos(b)*radius,y+Mathf.Sin(b)*radius));}}
            switch(Symbol)
            {
                case "close":Line(5,5,19,19);Line(19,5,5,19);break;
                case "users":Circle(8,7,3);Circle(18,8,2.5f);Line(2,21,2,17,5,13,11,13,15,17,15,21);Line(18,14,21,17,21,21);break;
                case "book":Line(12,5,8,3,3,3,3,20,8,20,12,22,16,20,21,20,21,3,16,3,12,5,12,22);break;
                case "account":Circle(9,7,4);Line(2,21,2,18,5,14,13,14,16,18,16,21);Line(19,6,19,14);Line(15,10,23,10);break;
                case "help":Circle(12,12,9);Line(9,8,10,6,14,6,16,8,16,10,12,13,12,15);Circle(12,18,.5f);break;
                case "coin":Circle(12,12,9);Circle(12,12,6);break;
                case "grid":Line(3,3,9,3,9,9,3,9,3,3);Line(15,3,21,3,21,9,15,9,15,3);Line(3,15,9,15,9,21,3,21,3,15);Line(15,15,21,15,21,21,15,21,15,15);break;
                case "target":Circle(12,12,9);Circle(12,12,5);Circle(12,12,1);break;
                case "menu":Line(4,6,20,6);Line(4,12,20,12);Line(4,18,20,18);break;
                case "arrow-up":Line(5,12,12,5,19,12);Line(12,5,12,20);break;
                case "arrow-down":Line(5,12,12,19,19,12);Line(12,4,12,19);break;
                case "detach":Line(3,9,3,3,9,3);Line(3,3,9,9);Line(15,3,21,3,21,9);Line(21,3,15,9);Line(21,15,21,21,15,21);Line(21,21,15,15);Line(9,21,3,21,3,15);Line(3,21,9,15);break;
                case "launch":Line(8,17,8,9,12,2,16,9,16,17,8,17);Line(8,12,4,20,8,18);Line(16,12,20,20,16,18);Line(10,20,10,23);Line(14,20,14,23);Circle(12,10,2);break;
                case "bottle":
                    float width=Definition?Mathf.Lerp(4,7,Mathf.InverseLerp(.33f,2,Definition.capacity)):5;
                    Line(9,2,15,2,15,5,12+width,8,12+width,19,15,22,9,22,12-width,19,12-width,8,9,5,9,2);Line(12-width,12,12+width,12);break;
                case "nose":Line(4,21,12,2,20,21,4,21);Line(12,2,12,21);break;
                case "fin":
                    float span=Definition?Mathf.Lerp(11,17,Mathf.InverseLerp(.008f,.019f,Definition.finArea)):15;
                    float tip=Definition&&Definition.id=="F05"?2:Definition&&Definition.id=="F06"?9:5;
                    Line(4,21,4,tip,4+span,18,4+span,21,4,21);break;
                case "connector":
                    if(Definition&&Definition.ability==ModuleAbility.Parallel){Line(3,5,8,5,8,19,3,19,3,5);Line(16,5,21,5,21,19,16,19,16,5);Line(8,10,16,10);Line(8,14,16,14);}
                    else{Line(6,3,18,3,18,8,21,8,21,16,18,16,18,21,6,21,6,16,3,16,3,8,6,8,6,3);Line(6,8,18,8);Line(6,16,18,16);}break;
                case "nozzle":Line(5,3,19,3,15,12,15,16,20,21,4,21,9,16,9,12,5,3);break;
                case "tape":Circle(12,11,8);Circle(12,11,4);Line(18,16,21,22,12,22);break;
                case "weight":Circle(12,5,3);Line(7,8,17,8,21,21,3,21,7,8);break;
                case "utility":
                    if(Definition&&Definition.ability==ModuleAbility.Spring)Line(6,2,18,2,6,6,18,10,6,14,18,18,6,22,18,22);
                    else if(Definition&&Definition.ability==ModuleAbility.Balloon){Circle(12,9,7);Line(12,16,10,18,14,18,12,16,12,22);}
                    else if(Definition&&Definition.ability==ModuleAbility.Fairing){Line(8,2,16,2,20,10,18,22,6,22,4,10,8,2);Line(8,6,8,19);Line(16,6,16,19);}
                    else if(Definition&&Definition.ability==ModuleAbility.Recovery){Line(3,10,6,4,12,2,18,4,21,10,3,10);Line(3,10,10,21,14,21,21,10);Line(12,10,12,21);}
                    else{Line(5,2,5,22,9,22,9,2,5,2);Line(15,2,15,22,19,22,19,2,15,2);Line(9,8,15,8);Line(9,16,15,16);}break;
            }
            // Centre the visible strokes, not their nominal 24-unit drawing
            // box. Narrow fins and asymmetrical utility glyphs otherwise lean
            // away from the caption even with identical RectTransforms.
            if(mesh.currentVertCount>0)
            {
                var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);var vertex=UIVertex.simpleVert;
                for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);min=Vector2.Min(min,vertex.position);max=Vector2.Max(max,vertex.position);}
                var center=(min+max)*.5f;float scale=Mathf.Min(r.width,r.height)*.84f/Mathf.Max(max.x-min.x,max.y-min.y);
                for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);var point=((Vector2)vertex.position-center)*scale+r.center;vertex.position=new Vector3(point.x,point.y,vertex.position.z);mesh.SetUIVertex(vertex,i);}
            }
        }
    }
}
