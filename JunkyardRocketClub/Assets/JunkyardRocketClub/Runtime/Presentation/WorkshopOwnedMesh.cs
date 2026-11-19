using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class WorkshopOwnedMesh:MonoBehaviour
    {
        Mesh owned;
        internal bool AssemblyTrim {get;private set;}
        public void Own(Mesh mesh,bool assemblyTrim=false){owned=mesh;AssemblyTrim=assemblyTrim;}
        void OnDestroy(){if(owned)Destroy(owned);}
    }
}
