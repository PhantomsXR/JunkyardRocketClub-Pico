using UnityEngine;
namespace JunkyardRocketClub
{
    public sealed partial class XRTabletopAvatar
    {
        // Applies only to the isolated editor instance, never the user's room avatar.
        public void ConfigurationPose()
        {
            enabled=false;HeadVisibility=LeftVisibility=RightVisibility=1;
            head.gameObject.SetActive(true);torso.gameObject.SetActive(true);leftHand.gameObject.SetActive(true);rightHand.gameObject.SetActive(true);
            head.localPosition=new Vector3(0,1.6f,0);head.localRotation=Quaternion.identity;
            torso.localPosition=head.localPosition+Vector3.down*.32f;torso.localRotation=Quaternion.identity;
            skeleton.ConfigurationPose(head.position,transform.rotation);skeleton.SetTrackingVisibility(1,1,1);
            leftHand.SetPositionAndRotation(skeleton.leftWrist.position,skeleton.leftWrist.rotation);rightHand.SetPositionAndRotation(skeleton.rightWrist.position,skeleton.rightWrist.rotation);
            if(leftFingers.controller)leftFingers.controller.gameObject.SetActive(false);if(rightFingers.controller)rightFingers.controller.gameObject.SetActive(false);
            Assembly?.Visibility(true,target);Assembly?.TrackingVisibility(1);
            trackingBlock??=new MaterialPropertyBlock();
            foreach(var renderer in GetComponentsInChildren<Renderer>(true))
            {renderer.GetPropertyBlock(trackingBlock);trackingBlock.SetFloat("_TrackingVisibility",1);trackingBlock.SetFloat("_SpawnProgress",1);renderer.SetPropertyBlock(trackingBlock);}
            if(nameTag)nameTag.gameObject.SetActive(false);
        }
    }
}
