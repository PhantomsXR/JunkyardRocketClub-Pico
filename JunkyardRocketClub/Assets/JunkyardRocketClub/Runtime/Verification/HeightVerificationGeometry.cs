#if UNITY_EDITOR || UNITY_SERVER
using UnityEngine;
namespace JunkyardRocketClub.Verification
{
    public sealed class HeightVerificationGeometry:MonoBehaviour
    {
        public Mesh mesh;public PhysicsMaterial material;
        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}
#endif
