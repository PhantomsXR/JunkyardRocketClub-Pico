using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UnityEngine.XR.Interaction.Toolkit.UI
{
    /// <summary>
    /// This component controls whether UI Toolkit support is enabled for
    /// compatible <see cref="IXRInteractor"/> components in the scene.
    /// </summary>
    [AddComponentMenu("XR/XR UI Toolkit Manager", 11)]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(XRInteractionUpdateOrder.k_XRUIToolkitManager)]
    [HelpURL(XRHelpURLConstants.k_XRUIToolkitManager)]
    public class XRUIToolkitManager : MonoBehaviour
    {
        /// <summary>
        /// See <see cref="MonoBehaviour"/>.
        /// </summary>
        public static bool supportEnabled => XRUIToolkitHandler.uiToolkitSupportEnabled;
        public static int registeredPointers => XRUIToolkitHandler.interactorCount;
        public static int pointerMoves => XRUIToolkitHandler.pointerMoves;
        public static int pointerPresses => XRUIToolkitHandler.pointerPresses;
        public static int pointerReleases => XRUIToolkitHandler.pointerReleases;
        public static bool IsPointer(IXRInteractor interactor,int pointerId)
        {
#if UIELEMENTS_MODULE_PRESENT && UNITY_6000_2_OR_NEWER
            return XRUIToolkitHandler.TryGetPointerIndex(interactor,out var index)&&UnityEngine.UIElements.PointerId.trackedPointerIdBase+index==pointerId;
#else
            return false;
#endif
        }
        public static string PointerHit(IXRInteractor interactor)
        {
#if UIELEMENTS_MODULE_PRESENT && UNITY_6000_2_OR_NEWER
            if (XRUIToolkitHandler.TryGetPointerHitData(interactor, out var hit))
                return (hit.hitDocument ? hit.hitDocument.name : "none") + "/" + hit.hitElement?.name + " blocker=" + (hit.hitCollider ? hit.hitCollider.name : "none");
#endif
            return "none";
        }

        protected void OnEnable()
        {
            XRUIToolkitHandler.uiToolkitSupportEnabled = true;
        }

        /// <summary>
        /// See <see cref="MonoBehaviour"/>.
        /// </summary>
        protected void OnDisable()
        {
            XRUIToolkitHandler.uiToolkitSupportEnabled = false;
        }
    }
}
