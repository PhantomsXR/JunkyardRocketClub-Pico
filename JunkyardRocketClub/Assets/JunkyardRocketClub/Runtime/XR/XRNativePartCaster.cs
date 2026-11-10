using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
namespace JunkyardRocketClub
{
    // Cold hand prefabs can still serialize Default-only casting. Query only the
    // registered physical parts, leaving scene furniture and UI to their own paths.
    [DefaultExecutionOrder(100)]
    public sealed class XRNativePartCaster:MonoBehaviour
    {
        NearFarInteractor hand;bool configured;
        void OnEnable(){hand=GetComponent<NearFarInteractor>();configured=false;Configure();}
        void Configure()
        {
            if(!hand||hand.nearInteractionCaster is not SphereInteractionCaster sphere)return;
            int layer=LayerMask.NameToLayer("XR Materials");if(layer<0)return;
            sphere.physicsLayerMask=1<<layer;sphere.physicsTriggerInteraction=QueryTriggerInteraction.Ignore;configured=true;
        }
        void LateUpdate(){if(!configured)Configure();}
    }
}
