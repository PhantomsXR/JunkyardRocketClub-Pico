using UnityEngine;

namespace JunkyardRocketClub
{
    // Placement helper. MR result windows call Snap once and leave this component
    // disabled so the opened window remains fixed in world space.
    public sealed class XRHeadFollowPanel:MonoBehaviour
    {
        public Transform Head;
        public float Distance=.35f;
        public Vector2 Offset;
        public bool ChestFollow;
        public float ChestDrop=.32f,FollowSpeed=12;
        Vector3 heading;
        public void Snap()
        {
            if(!Head)return;
            heading=Vector3.ProjectOnPlane(Head.forward,Vector3.up).normalized;if(heading.sqrMagnitude<.01f)heading=Vector3.forward;
            Place(1);
        }
        void Place(float blend)
        {
            if(!Head)return;
            if(!ChestFollow){transform.SetPositionAndRotation(Head.TransformPoint(new Vector3(Offset.x,Offset.y,Distance)),Head.rotation);return;}
            var forward=Vector3.ProjectOnPlane(Head.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude>.01f&&Vector3.Angle(heading,forward)>12)heading=Vector3.Slerp(heading,forward,blend*.65f).normalized;
            var point=Head.position+heading*Distance+Vector3.down*ChestDrop+Vector3.Cross(Vector3.up,heading)*Offset.x;
            transform.position=Vector3.Lerp(transform.position,point,blend);
            transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(transform.position-Head.position,Vector3.up),blend);
        }
        void LateUpdate()=>Place(1-Mathf.Exp(-FollowSpeed*Time.unscaledDeltaTime));
        void OnEnable()=>Snap();
    }
}
