using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR;
namespace JunkyardRocketClub
{
    public sealed class WorkshopButton : MonoBehaviour
    {
        public Action<XRNode?> action;
        public FeedbackDirector feedback;
        public TMP_Text label;
        public Transform cap;
        public Renderer edge;
        public bool attention;
        public float pressMetres=.018f;
        public bool Available {get;private set;}=true;
        public void SetAvailable(bool value){Available=value;}
        float hoverUntil,hover,cooldown,travel;
        Vector3 capRest;
        MaterialPropertyBlock properties;Material capPaint;
        float WorldAxisScale=>Mathf.Max(.01f,transform.TransformVector(Vector3.up).magnitude);
        float LocalStroke=>pressMetres/WorldAxisScale;
        void Awake(){if(cap)capRest=cap.localPosition;properties=new MaterialPropertyBlock();}
        public void SetPaint(Material source){if(capPaint)Destroy(capPaint);capPaint=new Material(source);capPaint.SetFloat("_Smoothness",.63f);capPaint.SetFloat("_Metallic",.08f);cap.GetComponent<Renderer>().sharedMaterial=capPaint;}
        void OnDestroy(){if(capPaint)Destroy(capPaint);}
        public void Hover(){hoverUntil=Time.unscaledTime+.1f;}
        public void Configure(Action<XRNode?> callback,FeedbackDirector director){action=callback;feedback=director;}
        public void Press(XRNode? hand)
        {
            if(!Available||!isActiveAndEnabled||Time.unscaledTime<cooldown||action==null)return;
            cooldown=Time.unscaledTime+.3f;travel=LocalStroke;
            if(cap)cap.localPosition=capRest+Vector3.down*travel;
            if(feedback)feedback.Play("tap",transform.position,hand);
            action.Invoke(hand);
        }
        void OnTriggerEnter(Collider other)
        {
            var hand=other.GetComponentInParent<WorkshopHand>();if(hand&&hand.tracked)Press(hand.node);
        }
        void Update()
        {
            if(properties==null)properties=new MaterialPropertyBlock();
            travel=Mathf.MoveTowards(travel,0,Time.unscaledDeltaTime*.095f/WorldAxisScale);
            hover=Mathf.MoveTowards(hover,Time.unscaledTime<hoverUntil?1:0,Time.unscaledDeltaTime*8);
            if(cap)cap.localPosition=capRest+Vector3.down*travel;
            if(edge)
            {
                edge.enabled=true;var color=!Available?new Color(.08f,.12f,.11f):attention?new Color(.28f,1,.66f):Color.Lerp(new Color(.08f,.18f,.16f),new Color(1,.70f,.25f),Mathf.Max(hover,travel/Mathf.Max(.001f,LocalStroke)));
                edge.GetPropertyBlock(properties);properties.SetColor("_BaseColor",color);properties.SetColor("_Color",color);edge.SetPropertyBlock(properties);
            }
        }
    }
}
