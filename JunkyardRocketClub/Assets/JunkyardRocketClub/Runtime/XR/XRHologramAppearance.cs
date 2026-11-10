using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed class XRHologramAppearance:MonoBehaviour
    {
        Renderer[] renderers;Material[][] original;bool projected;Material projection;
        public void Setup(Transform art,Material material)
        {renderers=art.GetComponentsInChildren<Renderer>();original=renderers.Select(r=>r.sharedMaterials).ToArray();SetProjected(true,material);}
        public void SetProjected(bool value,Material material)
        {
            if(renderers==null||(projection==material&&projected==value))return;projection=material;projected=value;
            for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].sharedMaterials=value?original[i].Select(_=>material).ToArray():original[i];
        }
    }
}
