using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class WorkshopOwnedMesh:MonoBehaviour
    {
        Mesh owned;public void Own(Mesh mesh){owned=mesh;}
        void OnDestroy(){if(owned)Destroy(owned);}
    }
}
