using System.Collections.Generic;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // Keep native XRI/UI Toolkit routing. Each finger gets its own surface and
    // native poke logic; a second hand cannot move the first hand's press plane.
    public sealed class XRAnchoredUIPokeFilter:MonoBehaviour,IXRPokeFilter,IXRHoverFilter,IPokeStateDataProvider
    {
        sealed class Contact
        {public Transform plane;public XRPokeFilter native;public XRSimpleInteractable surface;public bool hovered,pressed,armed;}
        public const float PressTolerance=.002f,ReleaseDistance=.006f;
        readonly Dictionary<IXRInteractor,Contact> contacts=new Dictionary<IXRInteractor,Contact>();
        readonly BindableVariable<PokeStateData> published=new BindableVariable<PokeStateData>();
        HeightWorkshopUI ui;WorkshopRig rig;XRSimpleInteractable target;BoxCollider volume;Vector3 baseSize;bool lastRaised,lastContact;bool sized;float lastScale;
        public bool HasContact {get{foreach(var c in contacts.Values)if(c.pressed)return true;return false;}}
        public bool canProcess=>isActiveAndEnabled&&ui;
        public IReadOnlyBindableVariable<PokeStateData> pokeStateData=>published;
        public void Setup(HeightWorkshopUI owner,XRSimpleInteractable interactable,BoxCollider collider)
        {
            ui=owner;rig=owner.GetComponent<WorkshopSession>().rig;target=interactable;volume=collider;baseSize=collider.size;
            target.selectFilters.Add(this);target.interactionStrengthFilters.Add(this);target.hoverFilters.Add(this);
            target.hoverEntered.AddListener(Enter);target.hoverExited.AddListener(Exit);ResizeVolume();
        }
        void ResizeVolume()
        {
            if(!volume)return;bool raised=ui.XRRaisedPopoverOpen,pressing=HasContact;float scale=Mathf.Max(.01f,transform.lossyScale.z);if(sized&&raised==lastRaised&&pressing==lastContact&&Mathf.Approximately(scale,lastScale))return;sized=true;lastRaised=raised;lastContact=pressing;lastScale=scale;
            // Only a live press needs deep follow-through. The idle strip stays thin
            // so grabbing material over it cannot encounter a large UI volume.
            float front=raised?.34f:pressing?.045f:.020f,back=raised||pressing?.065f:.005f;
            volume.center=new Vector3(0,0,(back-front)/2/scale);volume.size=new Vector3(baseSize.x,baseSize.y,(front+back)/scale);volume.isTrigger=true;
        }
        void LateUpdate()
        {
            foreach(var entry in contacts)if(!Allowed(entry.Key))
            {entry.Value.hovered=false;entry.Value.pressed=false;entry.Value.armed=false;}
            ResizeVolume();
        }
        Contact Get(IXRInteractor hand)
        {
            if(contacts.TryGetValue(hand,out var contact))return contact;
            var plane=new GameObject("Native UI contact plane · "+hand.transform.name).transform;plane.SetParent(ui.transform,false);
            plane.SetPositionAndRotation(transform.position,transform.rotation);
            var reference=plane.gameObject.AddComponent<BoxCollider>();reference.size=new Vector3(.001f,.001f,.024f);reference.enabled=false;
            var surface=plane.gameObject.AddComponent<XRSimpleInteractable>();surface.enabled=false;
            var native=plane.gameObject.AddComponent<XRPokeFilter>();native.pokeInteractable=surface;native.pokeCollider=reference;
            native.pokeConfiguration=new PokeThresholdDatumProperty(new PokeThresholdData{pokeDirection=PokeAxis.Z,enablePokeAngleThreshold=false,interactionDepthOffset=PressTolerance});
            contact=new Contact{plane=plane,native=native,surface=surface};contacts.Add(hand,contact);return contact;
        }
        void Surface(IXRInteractor hand,Contact contact)
        {
            if(contact.pressed)return;
            ui.XRPokeSurface(hand.GetAttachTransform(target).position,out var point,out var normal,out var up);
            contact.plane.SetPositionAndRotation(point,Quaternion.LookRotation(-normal,up));
        }
        float Distance(IXRInteractor hand,Contact contact)
        {float tipOffset=hand is XRPokeInteractor poke?poke.pokeInteractionOffset:0;return Vector3.Dot(hand.GetAttachTransform(target).position-contact.plane.position,-contact.plane.forward)-tipOffset;}
        bool Evaluate(IXRInteractor hand,Contact contact)
        {
            Surface(hand,contact);
            // XRI performs UI picking before it raises hoverEntered. Never use
            // a previous contact's armed state during that first preprocessing pass.
            if(!contact.hovered){published.Value=default;return false;}
            bool native=contact.native.Process((IXRSelectInteractor)hand,contact.surface);
            float distance=Distance(hand,contact);
            // The entire document is one interactable. Tracking can return with
            // a finger already inside it, so a lift must rearm without requiring
            // a hover exit from the whole document first.
            if(!contact.armed&&distance>=ReleaseDistance)contact.armed=true;
            // A shallow touch presses; tracking jitter does not release it. A
            // deliberate lift releases, preserving native slider pointer capture.
            if(contact.pressed){if(distance>=ReleaseDistance){contact.pressed=false;contact.armed=true;}}
            else if(contact.armed&&native&&distance<=PressTolerance)contact.pressed=true;
            var state=contact.native.pokeStateData.Value;state.meetsRequirements=contact.pressed;state.interactionStrength=contact.pressed?1:Mathf.Min(.98f,state.interactionStrength);published.Value=state;return contact.pressed;
        }
        public bool Process(IXRHoverInteractor hand,IXRHoverInteractable interactable)
        {
            if(!Allowed(hand))return false;var contact=Get(hand);Surface(hand,contact);float distance=Distance(hand,contact);
            return distance<.045f&&distance>-.065f;
        }
        public bool Process(IXRSelectInteractor hand,IXRSelectInteractable interactable)
            =>Allowed(hand)&&Evaluate(hand,Get(hand));
        public float Process(IXRInteractor hand,IXRInteractable interactable,float strength)
        {if(!Allowed(hand))return 0;Evaluate(hand,Get(hand));return Mathf.Max(strength,published.Value.interactionStrength);}
        bool Allowed(IXRInteractor hand)=>hand is XRPokeInteractor&&rig&&rig.IsInteractorTracked(hand.transform);
        void Enter(HoverEnterEventArgs args)
        {var hand=args.interactorObject;var c=Get(hand);c.pressed=false;Surface(hand,c);c.hovered=true;c.armed=Distance(hand,c)>=ReleaseDistance;c.surface.hoverEntered.Invoke(new HoverEnterEventArgs{interactorObject=hand,interactableObject=c.surface});}
        void Exit(HoverExitEventArgs args)
        {if(!contacts.TryGetValue(args.interactorObject,out var c))return;c.hovered=false;c.pressed=false;c.armed=false;c.surface.hoverExited.Invoke(new HoverExitEventArgs{interactorObject=args.interactorObject,interactableObject=c.surface});published.Value=default;}
        void OnDestroy()
        {
            if(target){target.selectFilters.Remove(this);target.interactionStrengthFilters.Remove(this);target.hoverFilters.Remove(this);target.hoverEntered.RemoveListener(Enter);target.hoverExited.RemoveListener(Exit);}
            foreach(var c in contacts.Values){if(c.plane)Destroy(c.plane.gameObject);}
        }
    }
}
