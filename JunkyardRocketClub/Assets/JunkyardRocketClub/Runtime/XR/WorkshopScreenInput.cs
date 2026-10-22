using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed class WorkshopScreenInput:MonoBehaviour
    {
        public WorkshopDashboard dashboard;float nextPress;
        public Vector2 HitUV(RaycastHit hit)
        {var local=transform.InverseTransformPoint(hit.point);return hit.collider is MeshCollider?hit.textureCoord:new Vector2(local.x/.764f+.5f,local.y/.573f+.5f);}
        public bool PressHit(RaycastHit hit){return Press(HitUV(hit));}
        public void HoverHit(RaycastHit hit){Hover(HitUV(hit));}
        public void Hover(Vector2 uv){dashboard.HoverAt(uv);}
        public bool Press(Vector2 uv)
        {if(Time.unscaledTime<nextPress)return false;nextPress=Time.unscaledTime+.25f;return dashboard.ActivateAt(uv);}
        void OnTriggerEnter(Collider other)
        {var hand=other.GetComponentInParent<WorkshopHand>();if(!hand||!hand.tracked)return;var local=transform.InverseTransformPoint(other.transform.position);Press(new Vector2(local.x/.764f+.5f,local.y/.573f+.5f));}
    }
}
