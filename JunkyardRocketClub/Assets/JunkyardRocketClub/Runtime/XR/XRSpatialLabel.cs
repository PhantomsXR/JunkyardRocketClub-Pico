using TMPro;
using UnityEngine;
namespace JunkyardRocketClub
{
    // Follow an object's pose without inheriting its non-uniform mesh scale.
    public sealed class XRSpatialLabel:MonoBehaviour
    {
        public Transform anchor;public Vector3 offset;TMP_Text text;
        void Awake(){text=GetComponent<TMP_Text>();}
        void LateUpdate()
        {
            if(!anchor){Destroy(gameObject);return;}
            transform.position=anchor.position+anchor.rotation*offset;
            text.enabled=anchor.gameObject.activeInHierarchy;
        }
    }
}
