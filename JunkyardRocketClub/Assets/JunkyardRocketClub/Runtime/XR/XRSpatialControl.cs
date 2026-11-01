using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
namespace JunkyardRocketClub
{
    // A constrained physical handle driven by native XRI selection, not screen-pointer gestures.
    public sealed class XRSpatialControl:MonoBehaviour
    {
        public XRGrabInteractable Grab {get;private set;}
        public float Value {get;private set;}
        public Action<float,bool> Changed;public Action Began;
        public TMP_Text Readout;
        public bool SpringReturn;public string Caption;public float Low,High=1,Travel=.18f,Step=.01f;
        Transform hand;Vector3 rest,handStart;float start;
        public void Setup(string caption,float low,float high,float value,Action<float,bool> changed)
        {
            Caption=caption;Low=low;High=high;Changed=changed;rest=transform.localPosition;Value=value;
            var body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;
            Grab=gameObject.AddComponent<XRGrabInteractable>();Grab.trackPosition=false;Grab.trackRotation=false;Grab.throwOnDetach=false;
            Grab.selectEntered.AddListener(e=>{hand=e.interactorObject.transform;handStart=hand.position;start=Value;Began?.Invoke();});
            Grab.selectExited.AddListener(_=>{hand=null;Changed?.Invoke(Value,true);if(SpringReturn)Display(0,Caption);});
            Display(value,caption);
        }
        public void Set(float value,bool commit=false)
        {
            Value=Mathf.Clamp(Mathf.Round(value/Step)*Step,Low,High);
            transform.localPosition=rest+Vector3.right*((Value-Low)/Mathf.Max(.001f,High-Low)*Travel-Travel*.5f);
            Changed?.Invoke(Value,commit);if(Readout)Readout.text=Caption+" · "+Value.ToString("F1");
        }
        public void Display(float value,string text)
        {if(hand)return;Value=value;transform.localPosition=rest+Vector3.right*((Value-Low)/Mathf.Max(.001f,High-Low)*Travel-Travel*.5f);if(Readout)Readout.text=text;}
        void Update()
        {
            if(!hand)return;
            float delta=transform.parent.InverseTransformVector(hand.position-handStart).x;
            Set(start+delta/Travel*(High-Low));
        }
    }
}
