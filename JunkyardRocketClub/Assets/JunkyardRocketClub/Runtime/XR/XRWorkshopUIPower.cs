using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JunkyardRocketClub
{
    public sealed partial class XRWorkshopUI
    {
        RectTransform powerControls;XRArcSlider waterArc,pressureArc;
        public bool PowerDragging=>Toolkit?Toolkit.PowerDragging:(waterArc&&waterArc.Dragging)||(pressureArc&&pressureArc.Dragging);
        void BuildArcPowerControls()
        {
            powerControls=Rect(Surface.transform,"XR power arcs",Vector2.zero,Vector2.zero);
            preparationOptions=Rect(Surface.transform,"XR preparation options",Vector2.zero,Vector2.zero);preparationOptions.gameObject.SetActive(false);BuildPreparationRow();
            XRArcSlider MakeArc(string id,int side,Color energy)
            {
                var plane=RadialPlane(powerControls,id+" arc plane",new Vector2(720,720),new Vector3(0,TablePlaneOffset,0),Quaternion.Euler(90,0,0),side<0?0:1);
                var rect=Rect(plane.transform,id,Vector2.zero,new Vector2(720,720));var slider=rect.gameObject.AddComponent<XRArcSlider>();slider.StartAngle=side*60;slider.EndAngle=side*120;slider.minValue=0;slider.maxValue=1;slider.navigation=new Navigation{mode=Navigation.Mode.None};slider.transition=Selectable.Transition.None;
                var graphic=rect.gameObject.AddComponent<XRArcSliderGraphic>();graphic.Owner=slider;graphic.Energy=energy;slider.Arc=graphic;slider.targetGraphic=graphic;
                slider.onValueChanged.AddListener(_=>graphic.SetVerticesDirty());slider.Begin=()=>S.BeginDesignEdit();slider.Commit=()=>S.SaveBlueprint();sliders[id]=slider;
                var caption=slider.LocalPoint(0)+new Vector2(side*26,-58);
                MakeText(plane.transform,id+"-title",side<0?"液体":"气体",caption,new Vector2(140,28),16,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
                MakeText(plane.transform,side<0?"water-value":"pressure-value","",caption+Vector2.down*36,new Vector2(140,36),22,XRUIColorRole.Text).alignment=TextAlignmentOptions.Center;
                if(side>0)MakeText(plane.transform,"pressure-risk","",caption+Vector2.down*73,new Vector2(174,44),14,XRUIColorRole.SecondaryText).alignment=TextAlignmentOptions.Center;
                return slider;
            }
            waterArc=MakeArc("water-slider",-1,new Color(.60f,.86f,1,1));pressureArc=MakeArc("pressure-slider",1,new Color(1,1,1,.96f));
            pressureArc.Arc.PressureScale=true;
            waterArc.onValueChanged.AddListener(v=>{if(Club.CanAddPower)Club.SetFill(v*.85f,false);});
            pressureArc.onValueChanged.AddListener(v=>{if(Club.CanAddPower)Club.SetPressure(v*Club.PressureLimit,false);});
            powerControls.gameObject.SetActive(false);
        }
        void RefreshArcPower()
        {
            if(!waterArc)return;bool available=Club.CanAddPower&&!Controller.InputBlocked;
            waterArc.interactable=available;pressureArc.interactable=available&&S.fill>.01f;
            if(!waterArc.Dragging)waterArc.SetValueWithoutNotify(S.fill/.85f);
            if(!pressureArc.Dragging)pressureArc.SetValueWithoutNotify(Club.PreparedPressure/Mathf.Max(1,Club.PressureLimit));
            waterArc.Arc.SetVerticesDirty();pressureArc.Arc.SetVerticesDirty();
            bool danger=Club.PressureRisk.StartsWith("危险"),edge=Club.PressureRisk.StartsWith("边缘");
            SetText("water-slider-title","液体 · "+(S.liquid?S.liquid.title:"水"));SetText("pressure-slider-title","气体 · "+RocketGasDefinition.Get(S.gasId).title);
            pressureArc.Arc.SafeEnd=Mathf.Clamp01(Club.WeakestBottle/Mathf.Max(1,Club.PressureLimit));pressureArc.Arc.DangerStart=Mathf.Clamp01(Club.WeakestBottle*1.23f/Mathf.Max(1,Club.PressureLimit));
            pressureArc.Arc.SafeColor=ColorFor(XRUIColorRole.PressureSafe);pressureArc.Arc.WarningColor=ColorFor(XRUIColorRole.PressureWarning);pressureArc.Arc.DangerColor=ColorFor(XRUIColorRole.PressureDanger);
            SetText("pressure-risk",S.fill<=.01f?"先加水，再加压":Club.PressureRisk);
            if(labels.TryGetValue("pressure-risk",out var risk))risk.color=danger?pressureArc.Arc.DangerColor:edge?pressureArc.Arc.WarningColor:ColorFor(XRUIColorRole.SecondaryText);
            SetText("water-value",Mathf.RoundToInt(S.fill*100)+" %");SetText("pressure-value",Club.PreparedPressure.ToString("F0")+" 格");
        }
    }
}
