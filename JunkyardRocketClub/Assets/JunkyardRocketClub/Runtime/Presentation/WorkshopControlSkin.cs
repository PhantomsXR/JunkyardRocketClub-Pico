using UnityEngine;
using UnityEngine.UIElements;

namespace JunkyardRocketClub
{
    // Keep Unity's native drag, wheel, capture and keyboard behavior; skin only genuine value sliders.
    public static class WorkshopControlSkin
    {
        static StyleSheet sheet;
        public static void Apply(VisualElement root,bool touch=false)
        {
            if(!sheet)sheet=Resources.Load<StyleSheet>("WorkshopControls");
            if(sheet&&!root.styleSheets.Contains(sheet))root.styleSheets.Add(sheet);
            root.AddToClassList("club-controls");root.EnableInClassList("club-controls-touch",touch);
            root.Query<Slider>().ForEach(ApplySlider);
        }
        public static void ApplySlider(Slider slider)
        {
            // A Scroller owns a Slider too. Never give it a parameter knob, fill, or grip.
            if(slider.GetFirstAncestorOfType<Scroller>()!=null||slider.ClassListContains("movie-seek")||slider.ClassListContains("club-value-slider"))return;
            slider.AddToClassList("club-value-slider");slider.fill=true;
            var thumb=slider.Q("unity-dragger");if(thumb==null)return;
            var grip=new VisualElement{pickingMode=PickingMode.Ignore};grip.AddToClassList("club-slider-grip");thumb.Add(grip);
            for(int i=0;i<3;i++){var line=new VisualElement{pickingMode=PickingMode.Ignore};line.AddToClassList("club-grip-line");grip.Add(line);}
        }
    }
}
