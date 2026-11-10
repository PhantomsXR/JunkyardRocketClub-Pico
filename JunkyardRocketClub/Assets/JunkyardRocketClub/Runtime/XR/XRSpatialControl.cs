using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // A constrained physical handle driven by native XRI selection, not screen-pointer gestures.
    public sealed class XRSpatialControl:MonoBehaviour
    {
        public XRGrabInteractable Grab {get;private set;}
        public float Value {get;private set;}
        public Action<float,bool> Changed;public Action Began,Cancelled;
        public TMP_Text Readout;
        public Vector3 Axis=Vector3.right;
        public bool SpringReturn;public string Caption;public float Low,High=1,Travel=.18f,Step=.01f;
        Transform hand,rail;Vector3 rest,handStart;float start;WorkshopSession session;
        public void Setup(string caption,float low,float high,float value,Action<float,bool> changed)
        {
            Caption=caption;Low=low;High=high;Changed=changed;rail=transform.parent;rest=transform.localPosition;Value=value;session=GetComponentInParent<WorkshopSession>();
            var body=GetComponent<Rigidbody>()??gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            Grab=GetComponent<XRGrabInteractable>()??gameObject.AddComponent<XRGrabInteractable>();Grab.trackPosition=false;Grab.trackRotation=false;Grab.throwOnDetach=false;
            Grab.selectEntered.AddListener(e=>{hand=e.interactorObject.transform;handStart=hand.position;start=Value;Began?.Invoke();});
            Grab.selectExited.AddListener(e=>
            {
                bool cancelled=e.isCanceled||(session&&!session.rig.IsInteractorTracked(e.interactorObject.transform));hand=null;
                if(cancelled){Set(start,false);Cancelled?.Invoke();}else Changed?.Invoke(Value,true);
                if(SpringReturn)Display(0,Caption);
            });
            Display(value,caption);
        }
        public void Set(float value,bool commit=false)
        {
            Value=Mathf.Clamp(Mathf.Round(value/Step)*Step,Low,High);
            PositionOnRail();
            Changed?.Invoke(Value,commit);if(Readout)Readout.text=Caption+" · "+Value.ToString("F1");
        }
        public void Display(float value,string text)
        {if(hand)return;Value=value;PositionOnRail();if(Readout)Readout.text=text;}
        void PositionOnRail()
        {
            var local=rest+Axis.normalized*((Value-Low)/Mathf.Max(.001f,High-Low)*Travel-Travel*.5f);
            // XRI temporarily unparents grabbed objects, even when trackPosition
            // is false. Keep the constraint in the authored rail coordinate frame.
            transform.position=rail?rail.TransformPoint(local):local;
        }
        void Update()
        {
            if(!hand)return;
            if((rail&&!rail.gameObject.activeInHierarchy)||(session&&!session.rig.IsInteractorTracked(hand)))
            {Grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)Grab);return;}
            float delta=Vector3.Dot(rail?rail.InverseTransformVector(hand.position-handStart):hand.position-handStart,Axis.normalized);
            Set(start+delta/Travel*(High-Low));
        }
    }
}
