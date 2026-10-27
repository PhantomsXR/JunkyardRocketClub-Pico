#if UNITY_EDITOR
using UnityEngine;
namespace JunkyardRocketClub
{
    // Retain the old validation type for saved automation commands.
    // The previous pad-level / chemical rules have been replaced by the GDD career suite.
    public sealed class HeightWorkshopValidation:MonoBehaviour
    {
        public void Begin()=>gameObject.AddComponent<HeightCareerValidation>().Begin();
    }
}
#endif
