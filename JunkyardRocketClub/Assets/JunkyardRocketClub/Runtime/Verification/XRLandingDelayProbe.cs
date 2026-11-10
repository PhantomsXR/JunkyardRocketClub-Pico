#if UNITY_EDITOR
using UnityEngine;
namespace JunkyardRocketClub
{
    // Editor-only observation of PhysX contacts; never drives landing decisions.
    public sealed class XRLandingDelayProbe:MonoBehaviour
    {
        public WorkshopSession session;public float firstSupport=-1;public string surface;public float impact,normal;
        void OnCollisionEnter(Collision hit)=>Contact(hit);
        void OnCollisionStay(Collision hit)=>Contact(hit);
        void Contact(Collision hit)
        {
            if(firstSupport>=0||session.phase!=SessionPhase.Flying||session.CurrentReport.duration<.5f||session.LiveVelocity.y>.15f||hit.rigidbody&&!hit.rigidbody.isKinematic)return;
            for(int i=0;i<hit.contactCount;i++)if(hit.GetContact(i).normal.y>.2f)
            {firstSupport=session.CurrentReport.duration;surface=hit.collider.name;impact=hit.relativeVelocity.magnitude;normal=hit.GetContact(i).normal.y;return;}
        }
    }
}
#endif
