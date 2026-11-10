using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace JunkyardRocketClub
{
    // Arbitration only: native poke, clicks and pointer capture remain owned by XRI.
    // A new object hover/grab cannot steal this hand while its finger approaches UI.
    public sealed class XRUIObjectPriority:MonoBehaviour,IXRHoverFilter,IXRSelectFilter
    {
        XRWorkshopUI ui;XRPokeInteractor finger;XRBaseInteractor owner;
        public bool canProcess=>isActiveAndEnabled&&ui&&finger;
        public void Setup(XRWorkshopUI value,XRPokeInteractor poke,XRBaseInteractor interactor)
        {
            ui=value;finger=poke;owner=interactor;
            owner.hoverFilters.Add(this);owner.selectFilters.Add(this);
        }
        public bool Process(IXRHoverInteractor interactor,IXRHoverInteractable interactable)
        {
            if(interactable is Component oldTarget&&!oldTarget)return false;
            return interactable is Component uiTarget&&uiTarget.GetComponent<UnityEngine.UIElements.UIDocument>()||interactor is IXRSelectInteractor selected&&interactable is IXRSelectInteractable item&&selected.IsSelecting(item)||!ui.BlocksObjectInteraction(finger);
        }
        public bool Process(IXRSelectInteractor interactor,IXRSelectInteractable interactable)
        {
            if(interactable is Component oldTarget&&!oldTarget)return false;
            return interactable is Component uiTarget&&uiTarget.GetComponent<UnityEngine.UIElements.UIDocument>()||interactor.IsSelecting(interactable)||!ui.BlocksObjectInteraction(finger);
        }
        void OnDestroy(){if(owner){owner.hoverFilters.Remove(this);owner.selectFilters.Remove(this);}}
    }

    public sealed partial class XRWorkshopUI
    {
        readonly List<Canvas> inputCanvases=new List<Canvas>();
        TrackedDeviceEventData priorityPointer;
        public void RegisterInputCanvas(Canvas canvas){if(canvas&&!inputCanvases.Contains(canvas))inputCanvases.Add(canvas);}
        public bool BlocksObjectInteraction(XRPokeInteractor finger)
        {
            if(!finger||!finger.isActiveAndEnabled||!S.rig.IsInteractorTracked(finger.transform))return false;
            if(Toolkit&&Toolkit.BlocksObjectInteraction(finger))return true;
            if(finger.TryGetUIModel(out var model)&&EventSystem.current)
            {
                priorityPointer??=new TrackedDeviceEventData(EventSystem.current);model.CopyTo(priorityPointer);
                if(priorityPointer.pointerPress||priorityPointer.dragging)return true;
            }
            // Query real, visible raycast shapes independently of the last UI frame:
            // a nearby object's hover can otherwise suppress the poke UI model first.
            var point=finger.GetAttachTransform(null).position;
            for(int i=inputCanvases.Count-1;i>=0;i--)
            {
                var canvas=inputCanvases[i];if(!canvas){inputCanvases.RemoveAt(i);continue;}
                if(!canvas.isActiveAndEnabled)continue;
                var graphics=GraphicRegistry.GetRaycastableGraphicsForCanvas(canvas);
                for(int j=0;j<graphics.Count;j++)
                {
                    var graphic=graphics[j];if(!graphic||!graphic.isActiveAndEnabled||!graphic.raycastTarget||graphic.canvasRenderer.cull||graphic.depth<0)continue;
                    var rect=graphic.rectTransform;float distance=Vector3.Dot(point-rect.position,-rect.forward);
                    if(distance>.045f||distance<-.025f)continue;
                    var projected=point+rect.forward*distance;
                    if(!rect.rect.Contains(rect.InverseTransformPoint(projected)))continue;
                    var screen=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,projected);
                    if(graphic.Raycast(screen,canvas.worldCamera))return true;
                }
            }
            return false;
        }
    }
}
