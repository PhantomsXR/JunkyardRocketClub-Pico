using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace JunkyardRocketClub
{
    // A metre-authored mechanical fader. The production pressure model remains authoritative.
    public sealed class XRPressureSlider:MonoBehaviour
    {
        public XRSpatialControl control;
        WorkshopSession session;
        public XRGrabInteractable Grab=>control?control.Grab:null;
        public void Setup(WorkshopSession owner)
        {
            session=owner;control.Axis=Vector3.up;control.Travel=.20f;control.Step=1;
            control.Setup("压力",0,owner.heightWorkshop.PressureLimit,owner.heightWorkshop.PreparedPressure,
                (value,commit)=>{if(owner.heightWorkshop.SetPressure(value,false)&&commit){owner.SaveBlueprint();owner.feedback.Play("pump",transform.position);}});
            control.Began=()=>owner.BeginDesignEdit();
        }
        void Update()
        {
            if(!session||!control.Grab)return;
            var club=session.heightWorkshop;bool usable=club.CanAddPower&&session.fill>.01f&&!session.Tabletop.Workspace.Controller.PopoverOpen;
            if(control.Grab.enabled!=usable)control.Grab.enabled=usable;
            control.High=club.PressureLimit;control.Display(club.PreparedPressure,"压力");
        }
    }
}
