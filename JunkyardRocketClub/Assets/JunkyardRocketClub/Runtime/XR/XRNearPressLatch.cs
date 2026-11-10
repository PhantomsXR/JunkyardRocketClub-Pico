using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace JunkyardRocketClub
{
    // A fingertip can pass through a virtual button. One inward press must not
    // activate again on the way back out, especially on ignition/playback toggles.
    public sealed class XRNearPressLatch:MonoBehaviour,IXRSelectFilter
    {
        struct Contact {public Vector3 center,normal;public float release;}
        readonly Dictionary<IXRSelectInteractor,Contact> contacts=new Dictionary<IXRSelectInteractor,Contact>();
        readonly List<IXRSelectInteractor> retired=new List<IXRSelectInteractor>();
        XRSimpleInteractable surface;Collider volume;
        public bool canProcess=>isActiveAndEnabled;
        public void Setup(XRSimpleInteractable value)
        {surface=value;volume=value.colliders[0];surface.selectFilters.Add(this);surface.selectEntered.AddListener(Pressed);}
        void Pressed(SelectEnterEventArgs args)
        {
            if(args.interactorObject is not XRPokeInteractor)return;
            var b=volume.bounds;var n=transform.up;
            contacts[args.interactorObject]=new Contact{center=b.center,normal=n,release=Vector3.Dot(b.extents,new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z)))+.015f};
        }
        public bool Process(IXRSelectInteractor interactor,IXRSelectInteractable interactable)
            =>interactor is not XRPokeInteractor||!contacts.ContainsKey(interactor)||interactor.IsSelecting(interactable);
        void Update()
        {
            retired.Clear();
            foreach(var entry in contacts)
            {
                if(!(entry.Key as Object)){retired.Add(entry.Key);continue;}
                var delta=entry.Key.GetAttachTransform(surface).position-entry.Value.center;
                if(Vector3.Dot(delta,entry.Value.normal)>entry.Value.release||Vector3.ProjectOnPlane(delta,entry.Value.normal).sqrMagnitude>.12f*.12f)retired.Add(entry.Key);
            }
            foreach(var key in retired)contacts.Remove(key);
        }
        void OnDisable()=>contacts.Clear();
        void OnDestroy(){if(surface){surface.selectFilters.Remove(this);surface.selectEntered.RemoveListener(Pressed);}}
    }
}
