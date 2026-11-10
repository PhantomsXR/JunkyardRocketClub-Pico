using TMPro;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Remote presentation only. The local player continues using native XRI hands.
    public sealed partial class XRTabletopAvatar:MonoBehaviour
    {
        public Transform head,leftHand,rightHand,torso;
        public Transform leftUpperArm,leftForearm,rightUpperArm,rightForearm;
        public XRAvatarHand leftFingers,rightFingers;
        public XRSidekickAvatarRig skeleton;
        public Renderer[] seatTint;
        public TMP_Text nameTag;
        public string appearanceId;
        public XRAvatarAssembly Assembly {get;private set;}
        XRTabletopPose target,previous;float received=-100;bool connected=true;
        Transform userView;string identity,userId;Color tint;bool speaking,arrivalPending=true,arrivalFinished;float arrivalAt=-100;
        MaterialPropertyBlock arrivalBlock;
        public int ArrivalCount {get;private set;}
        public float ArrivalProgress=>Mathf.Clamp01((Time.unscaledTime-arrivalAt)/.75f);
        public string UserId=>userId;
        public void PreserveArrival(int count){arrivalPending=false;arrivalFinished=true;arrivalAt=Time.unscaledTime-1;ArrivalCount=count;}
        public void SetUserLabel(string id,Transform viewer){if(userId==id&&userView==viewer)return;userId=id;userView=viewer;RefreshUserLabel();}
        public void SetSpeaking(bool value){if(speaking==value)return;speaking=value;RefreshUserLabel();}
        void RefreshUserLabel(){if(!nameTag)return;string shortId=string.IsNullOrEmpty(userId)?"":userId.Substring(0,Mathf.Min(8,userId.Length)).ToUpperInvariant();nameTag.text=identity+(string.IsNullOrEmpty(shortId)?"":"\nID · "+shortId)+(speaking?" · ●":"");}
        public bool Fresh=>connected&&target!=null&&Time.unscaledTime-received<1;
        public XRTabletopPose Target=>target;
        public void ClearPose(){target=previous=null;received=-100;RefreshVisibility();}
        public void SetConnected(bool value){connected=value;if(!value){arrivalPending=true;target=previous=null;received=-100;}RefreshVisibility();}
        public void Identity(string displayName,Color color)
        {
            if(identity==displayName&&tint==color)return;identity=displayName;tint=color;
            if(skeleton)skeleton.Seat(color);
            if(nameTag){nameTag.richText=false;nameTag.fontSize=.24f;nameTag.textWrappingMode=TextWrappingModes.NoWrap;nameTag.raycastTarget=false;nameTag.rectTransform.sizeDelta=new Vector2(.40f,.085f);nameTag.overflowMode=TextOverflowModes.Ellipsis;nameTag.color=Color.Lerp(color,Color.white,.70f);RefreshUserLabel();}
            var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",color);block.SetColor("_Color",color);
            if(seatTint!=null&&seatTint.Length>0){foreach(var renderer in seatTint)if(renderer)renderer.SetPropertyBlock(block);}
            else foreach(var renderer in GetComponentsInChildren<Renderer>())if(!renderer.GetComponent<TMP_Text>())renderer.SetPropertyBlock(block);
            Assembly?.ApplyMaterials();
        }
        internal void ReapplyIdentity(){string displayName=identity;Color colour=tint;identity=null;Identity(displayName,colour);}
        public void Apply(XRTabletopPose value)
        {
            if(ReferenceEquals(target,value)||value==null||!value.Valid())return;
            if(value.customAvatar&&value.appearance!=null&&XRAvatarParts.Active){if(!Assembly)Assembly=gameObject.AddComponent<XRAvatarAssembly>();Assembly.Configure(value.appearance);}else Assembly?.Restore();
            if(arrivalPending&&value.headTracked){arrivalPending=false;arrivalAt=Time.unscaledTime;arrivalFinished=false;ArrivalCount++;}
            bool snap=!Fresh||target.reference!=value.reference;previous=snap?value:target;target=value;received=Time.unscaledTime;
            leftFingers?.Apply(value.leftJoints,value.leftJointMask,value.leftController,snap||!previous.leftTracked);
            rightFingers?.Apply(value.rightJoints,value.rightJointMask,value.rightController,snap||!previous.rightTracked);RefreshVisibility();
        }
        void RefreshVisibility()
        {
            bool headVisible=HeadVisibility>.001f,leftVisible=LeftVisibility>.001f,rightVisible=RightVisibility>.001f;
            if(head)head.gameObject.SetActive(headVisible);if(torso)torso.gameObject.SetActive(headVisible);
            if(leftHand)leftHand.gameObject.SetActive(leftVisible);if(rightHand)rightHand.gameObject.SetActive(rightVisible);
            void Show(Transform part,bool visible){if(part&&part.gameObject.activeSelf!=visible)part.gameObject.SetActive(visible);}
            bool left=headVisible&&leftVisible,right=headVisible&&rightVisible;
            Show(leftUpperArm,left);Show(leftForearm,left);Show(rightUpperArm,right);Show(rightForearm,right);
            if(nameTag)nameTag.gameObject.SetActive(headVisible);
            if(skeleton)skeleton.SetTrackingVisibility(HeadVisibility,LeftVisibility,RightVisibility);
        }
        void LateUpdate()
        {
            TickTrackingVisibility();RefreshVisibility();if(!Fresh)return;
            float t=Mathf.Clamp01((Time.unscaledTime-received)/.1f);t=t*t*(3-2*t);
            void Pose(Transform part,Vector3 a,Quaternion aq,Vector3 b,Quaternion bq,bool before)
            {if(!part)return;part.localPosition=Vector3.Lerp(before?a:b,b,t);part.localRotation=Quaternion.Slerp(before?aq:bq,bq,t);}
            if(target.headTracked)
            {
                Pose(head,previous.head,previous.headRotation,target.head,target.headRotation,previous.headTracked);
                torso.localPosition=head.localPosition+Vector3.down*.32f;
                var forward=Vector3.ProjectOnPlane(head.localRotation*Vector3.forward,Vector3.up);
                if(forward.sqrMagnitude>.01f)torso.localRotation=Quaternion.Slerp(torso.localRotation,Quaternion.LookRotation(forward,Vector3.up),1-Mathf.Exp(-Time.unscaledDeltaTime*8));
                if(nameTag)
                {
                    nameTag.transform.localPosition=head.localPosition+Vector3.up*.29f;
                    var viewer=userView?userView:Camera.main?Camera.main.transform:null;
                    if(viewer){var direction=nameTag.transform.position-viewer.position;if(direction.sqrMagnitude>.001f)nameTag.transform.rotation=Quaternion.LookRotation(direction,Vector3.up);}
                }
            }
            if(target.leftTracked){Pose(leftHand,previous.left,previous.leftRotation,target.left,target.leftRotation,previous.leftTracked);leftFingers?.Render(t);}
            if(target.rightTracked){Pose(rightHand,previous.right,previous.rightRotation,target.right,target.rightRotation,previous.rightTracked);rightFingers?.Render(t);}
            if(target.headTracked&&target.leftTracked)Arm(true,leftHand.localPosition,leftUpperArm,leftForearm);
            if(target.headTracked&&target.rightTracked)Arm(false,rightHand.localPosition,rightUpperArm,rightForearm);
            if(skeleton)
            {
                skeleton.Render(this);float progress=ArrivalProgress;
                if(!arrivalFinished){foreach(var skin in skeleton.Skins)ApplyArrival(skin,progress);if(Assembly)Assembly.Arrival(progress,head.position.y-.75f);arrivalFinished=progress>=1;}
            }
        }
        void ApplyArrival(Renderer renderer,float progress)
        {
            arrivalBlock??=new MaterialPropertyBlock();renderer.GetPropertyBlock(arrivalBlock);arrivalBlock.SetFloat("_SpawnProgress",progress);arrivalBlock.SetFloat("_SpawnBaseY",head.position.y-.75f);arrivalBlock.SetFloat("_SpawnHeight",1.05f);renderer.SetPropertyBlock(arrivalBlock);
        }
        void Arm(bool left,Vector3 wrist,Transform upper,Transform lower)
        {
            if(!upper||!lower)return;
            var rotation=torso.localRotation;var shoulder=head.localPosition+Vector3.down*.18f+rotation*Vector3.right*(left?-.18f:.18f);
            var reach=wrist-shoulder;float length=reach.magnitude;if(length<.001f)return;var axis=reach/length;
            // Elbows are inferred, never advertised as tracked body data.
            float distance=Mathf.Min(length,.54f),bend=Mathf.Sqrt(Mathf.Max(0,.275f*.275f-distance*distance*.25f));
            var down=rotation*new Vector3(left?-.3f:.3f,-1,-.25f);var normal=Vector3.ProjectOnPlane(down,axis).normalized;
            var elbow=shoulder+axis*distance*.5f+normal*bend;
            void Link(Transform link,Vector3 a,Vector3 b,float width)
            {var direction=b-a;link.localPosition=(a+b)*.5f;link.localRotation=Quaternion.FromToRotation(Vector3.up,direction.normalized);link.localScale=new Vector3(width,direction.magnitude*.5f,width);}
            Link(upper,shoulder,elbow,.063f);Link(lower,elbow,wrist,.045f);
        }
    }
}
