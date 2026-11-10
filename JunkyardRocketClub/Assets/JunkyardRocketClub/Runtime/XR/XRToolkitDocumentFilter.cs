using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    // Use Unity's own 3D picking and poke-depth implementation. The filter only
    // rejects the empty parts of a document and non-poke object grabbers.
    public sealed class XRToolkitDocumentFilter:MonoBehaviour,IXRHoverFilter,IXRSelectFilter
    {
        UIDocument document;XRBaseInteractable target;Func<IXRInteractor,bool> accepts;readonly HashSet<IXRInteractor> armed=new();readonly Dictionary<IXRInteractor,float> releasePeaks=new();
        public bool canProcess=>isActiveAndEnabled&&document&&document.isActiveAndEnabled;
        public void Setup(UIDocument doc,XRBaseInteractable interactable,Func<IXRInteractor,bool> hit){accepts=hit;document=doc;target=interactable;target.hoverFilters.Add(this);target.selectFilters.Add(this);}
        bool Hit(IXRInteractor hand)
        {
            if(hand is not XRPokeInteractor poke)return false;
            if(UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster.IsPokeSelectingWithUI(poke))return false;
            float distance=Vector3.Dot(hand.GetAttachTransform(null).position-transform.position,-transform.forward);
            // A replacement page must see a lift followed by a fresh approach.
            // XRI can otherwise emit a new press while the same finger is pulling
            // away from the button that opened the page.
            if(releasePeaks.TryGetValue(hand,out float peak))
            {
                if(distance>peak){releasePeaks[hand]=distance;peak=distance;}
                if(peak<.008f||distance>peak-.001f)return false;
                releasePeaks.Remove(hand);armed.Add(hand);
            }
            if(!armed.Contains(hand)){if(distance<.008f)return false;armed.Add(hand);XRUITouchTrace.Write("armed "+document.name+" depth="+distance.ToString("F3"));}
            return accepts(hand);
        }
        public bool AllowsPress(XRPokeInteractor hand)=>hand&&Hit(hand);
        public void ResetContacts(){XRUITouchTrace.Write("reset "+document.name);foreach(var hand in armed)releasePeaks[hand]=float.NegativeInfinity;armed.Clear();}
        public bool Process(IXRHoverInteractor hand,IXRHoverInteractable item)=>Hit(hand);
        public bool Process(IXRSelectInteractor hand,IXRSelectInteractable item)=>Hit(hand);
        void OnDestroy(){if(target){target.hoverFilters.Remove(this);target.selectFilters.Remove(this);}}
    }
}
