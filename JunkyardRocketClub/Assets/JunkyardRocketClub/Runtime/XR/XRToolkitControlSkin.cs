using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    public sealed partial class XRToolkitWorkshopUI
    {
        public static Quaternion WithoutRoll(Quaternion rotation)
        {
            var forward=rotation*Vector3.forward;
            float yaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            float pitch=Mathf.Atan2(-forward.y,new Vector2(forward.x,forward.z).magnitude)*Mathf.Rad2Deg;
            return Quaternion.Euler(pitch,yaw,0);
        }
        static void Capsule(VisualElement element)
        {
            void Fit()
            {
                float radius=element.ClassListContains("xr-list-card")||element.parent?.ClassListContains("xr-list-card")==true?12:Mathf.Min(element.layout.width,element.layout.height)*.5f;
                if(!float.IsFinite(radius)||radius<=0)return;
                element.style.borderTopLeftRadius=element.style.borderTopRightRadius=element.style.borderBottomLeftRadius=element.style.borderBottomRightRadius=radius;
            }
            if(!element.ClassListContains("xr-capsule")){element.AddToClassList("xr-capsule");element.RegisterCallback<GeometryChangedEvent>(_=>Fit());}
            Fit();
        }
        void SkinSpatialControl(VisualElement element)
        {
            if(element is Button)
            {
                if(new[]{"experiment-goal-card","installed-choice","friend-mode-card","friend-room-card","friend-player-ticket","settings-hero","avatar-choice","ranking-preview","ranking-entry","gas-card","club-badge"}.Any(element.ClassListContains))element.AddToClassList("xr-list-card");
                Capsule(element);var sheen=element.Q(className:"interaction-sheen");if(sheen!=null)Capsule(sheen);
            }
            if(element.name=="unity-text-input"||element.ClassListContains("unity-base-popup-field__input"))
            {
                Capsule(element);Theme(element,XRUIColorRole.WindowInput,1);Theme(element,XRUIColorRole.WindowRule,2);Theme(element,XRUIColorRole.WindowText);
            }
            if(element is TextField field)
            {
                Capsule(field);var input=field.Q("unity-text-input");if(input!=null){Capsule(input);Theme(input,XRUIColorRole.WindowInput,1);Theme(input,XRUIColorRole.WindowRule,2);Theme(input,XRUIColorRole.WindowText);}
                field.textSelection.cursorColor=Colour(XRUIColorRole.Caret);field.textSelection.selectionColor=Colour(XRUIColorRole.TextSelection);
            }
            if(element is FloatField numeric){Capsule(numeric);numeric.textSelection.cursorColor=Colour(XRUIColorRole.Caret);numeric.textSelection.selectionColor=Colour(XRUIColorRole.TextSelection);}
            if(element.ClassListContains("settings-switch-knob")||element.ClassListContains("unity-toggle__checkmark"))Theme(element,XRUIColorRole.Thumb,1);
            if(element.ClassListContains("club-grip-line"))Theme(element,XRUIColorRole.WindowInput,1);
            if(element is ScrollView scroll)SkinScrollBars(scroll);
        }
        void RefreshTextSelectionColours()
        {
            foreach(var surface in surfaces)
            {
                foreach(var field in surface.Root.Query<TextField>().ToList()){field.textSelection.cursorColor=Colour(XRUIColorRole.Caret);field.textSelection.selectionColor=Colour(XRUIColorRole.TextSelection);}
                foreach(var field in surface.Root.Query<FloatField>().ToList()){field.textSelection.cursorColor=Colour(XRUIColorRole.Caret);field.textSelection.selectionColor=Colour(XRUIColorRole.TextSelection);}
            }
        }
        void SkinScrollBars(ScrollView scroll)
        {
            if(scroll.ClassListContains("xr-scroll-skin"))return;scroll.AddToClassList("xr-scroll-skin");
            void Skin(Scroller scroller,bool vertical)
            {
                scroller.style.backgroundColor=Color.clear;scroller.style.borderLeftWidth=scroller.style.borderRightWidth=scroller.style.borderTopWidth=scroller.style.borderBottomWidth=0;
                if(vertical){scroller.style.width=28;scroller.style.minWidth=28;}else{scroller.style.height=28;scroller.style.minHeight=28;}
                var slider=scroller.slider;var drag=slider.Q(className:"unity-base-slider__drag-container");var rail=slider.Q(className:"unity-base-slider__tracker");var thumb=slider.Q(className:"unity-base-slider__dragger");
                foreach(var part in new VisualElement[]{slider,slider.Q(className:"unity-base-slider__input"),drag,thumb})if(part!=null)
                {part.style.backgroundColor=Color.clear;part.style.borderLeftWidth=part.style.borderRightWidth=part.style.borderTopWidth=part.style.borderBottomWidth=0;}
                if(rail!=null)
                {
                    Capsule(rail);Theme(rail,XRUIColorRole.WindowRule,1);
                    rail.style.marginLeft=rail.style.marginRight=rail.style.marginTop=rail.style.marginBottom=0;
                    if(vertical){rail.style.left=13;rail.style.right=StyleKeyword.Auto;rail.style.width=2;rail.style.minWidth=2;rail.style.top=0;rail.style.bottom=0;rail.style.height=StyleKeyword.Auto;}
                    else{rail.style.top=13;rail.style.bottom=StyleKeyword.Auto;rail.style.height=2;rail.style.minHeight=2;rail.style.left=0;rail.style.right=0;rail.style.width=StyleKeyword.Auto;}
                }
                if(thumb!=null)
                {
                    if(vertical){thumb.style.left=0;thumb.style.width=28;thumb.style.minWidth=28;thumb.style.minHeight=32;}
                    else{thumb.style.top=0;thumb.style.height=28;thumb.style.minHeight=28;thumb.style.minWidth=32;}
                    var ink=new VisualElement{name="xr-scroll-thumb-ink",pickingMode=PickingMode.Ignore};thumb.Add(ink);ink.style.position=Position.Absolute;Capsule(ink);Theme(ink,XRUIColorRole.WindowControl,1);
                    if(vertical){ink.style.left=12;ink.style.width=4;ink.style.top=ink.style.bottom=0;}
                    else{ink.style.top=12;ink.style.height=4;ink.style.left=ink.style.right=0;}
                }
            }
            Skin(scroll.verticalScroller,true);Skin(scroll.horizontalScroller,false);
        }
    }
}
