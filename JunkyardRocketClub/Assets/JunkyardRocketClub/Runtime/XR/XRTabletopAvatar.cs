using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Unity prefab representation; tracked input comes exclusively from the native XRI origin.
    public sealed class XRTabletopAvatar:MonoBehaviour
    {
        public Transform head,leftHand,rightHand,torso;
        public TMP_Text nameTag;
        XRTabletopPose target;float received=-100;
        public void Identity(string displayName,Color color)
        {
            if(nameTag)nameTag.text=displayName;
            var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);block.SetColor("_Color",color);
            foreach(var r in GetComponentsInChildren<Renderer>())if(!r.GetComponent<TMP_Text>())r.SetPropertyBlock(block);
        }
        public void Apply(XRTabletopPose value){if(ReferenceEquals(target,value))return;target=value;received=Time.unscaledTime;}
        void LateUpdate()
        {
            bool fresh=target!=null&&Time.unscaledTime-received<1;
            if(head)head.gameObject.SetActive(fresh&&target.headTracked);if(torso)torso.gameObject.SetActive(fresh&&target.headTracked);
            if(leftHand)leftHand.gameObject.SetActive(fresh&&target.leftTracked);if(rightHand)rightHand.gameObject.SetActive(fresh&&target.rightTracked);
            if(!fresh)return;float lerp=1-Mathf.Exp(-Time.unscaledDeltaTime*18);
            void Pose(Transform part,Vector3 p,Quaternion q){part.localPosition=Vector3.Lerp(part.localPosition,p,lerp);part.localRotation=Quaternion.Slerp(part.localRotation,q,lerp);}
            if(target.headTracked){Pose(head,target.head,target.headRotation);torso.localPosition=new Vector3(target.head.x,target.head.y-.32f,target.head.z);torso.localRotation=Quaternion.Euler(0,target.headRotation.eulerAngles.y,0);if(nameTag)nameTag.transform.localPosition=target.head+Vector3.up*.24f;}
            if(target.leftTracked)Pose(leftHand,target.left,target.leftRotation);if(target.rightTracked)Pose(rightHand,target.right,target.rightRotation);
        }
    }
}
