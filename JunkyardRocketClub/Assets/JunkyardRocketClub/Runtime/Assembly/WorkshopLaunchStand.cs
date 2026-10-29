using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    // The authored cradle meshes include the collar opening and the two separate jaws.
    // Keep these static surfaces solid after release; only the mounted rocket gets clearance.
    public sealed class WorkshopLaunchStand:MonoBehaviour
    {
        public Collider[] Surfaces {get;private set;}=System.Array.Empty<Collider>();
        public Bounds Bounds {get;private set;}
        public void SetVerificationSurfaces(Collider[] surfaces)
        {
            Surfaces=surfaces;if(surfaces.Length==0)return;
            var bounds=surfaces[0].bounds;foreach(var surface in surfaces)bounds.Encapsulate(surface.bounds);Bounds=bounds;
        }
        public void Setup()
        {
            var cradle=GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.StartsWith("LaunchCradle"));
            if(!cradle)return;
            foreach(var filter in cradle.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh||filter.GetComponent<Collider>())continue;
                var surface=filter.gameObject.AddComponent<MeshCollider>();surface.sharedMesh=filter.sharedMesh;surface.contactOffset=.002f;
            }
            Surfaces=cradle.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger).ToArray();
            if(Surfaces.Length==0)return;var bounds=Surfaces[0].bounds;foreach(var surface in Surfaces)bounds.Encapsulate(surface.bounds);Bounds=bounds;
        }
    }
}
