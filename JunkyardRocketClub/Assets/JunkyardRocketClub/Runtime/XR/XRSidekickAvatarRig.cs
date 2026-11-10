using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Retargets the existing validated pose stream onto the actual Sidekick skeleton.
    // It has no local input, physics, Animator, networking or room authority.
    public sealed class XRSidekickAvatarRig:MonoBehaviour
    {
        public Transform model,headBone,leftUpper,leftLower,leftWrist,rightUpper,rightLower,rightWrist;
        public Transform[] leftDigits,rightDigits;
        public SkinnedMeshRenderer headSkin,bodySkin,leftArmSkin,rightArmSkin,leftHandSkin,rightHandSkin;
        public Material[] seatMaterials;
        public Material headMaterial;
        public Vector3 eyeOffset=new Vector3(0,.07f,.065f);
        struct Rest{public Transform bone;public Vector3 position;public Quaternion rotation;public int hand;public bool arm;}
        Rest[] rest;Vector3 headPosition,leftUpperAxis,leftLowerAxis,rightUpperAxis,rightLowerAxis;
        Quaternion headRotation,leftBasis,rightBasis;Vector3[] leftAxes,rightAxes;float leftA,leftB,rightA,rightB;
        static readonly int[] Joints={2,7,12,17,22};
        public IEnumerable<SkinnedMeshRenderer> Skins=>new[]{headSkin,bodySkin,leftArmSkin,rightArmSkin,leftHandSkin,rightHandSkin};
        public void Seat(Color color)
        {
            if(seatMaterials==null||seatMaterials.Length!=4)return;int index=0;float distance=float.MaxValue;
            for(int i=0;i<4;i++){float d=Vector4.Distance(color,XRSharedArenaLayout.SeatColors[i]);if(d<distance){distance=d;index=i;}}
            foreach(var skin in Skins)skin.sharedMaterial=skin==headSkin&&headMaterial?headMaterial:seatMaterials[index];
        }
        void Awake()=>Initialize();
        void Initialize()
        {
            if(rest!=null)return;
            var changed=new[]{headBone,leftUpper,leftLower,leftWrist,rightUpper,rightLower,rightWrist}.Concat(leftDigits).Concat(rightDigits).Where(t=>t).Distinct().ToArray();
            rest=changed.Select(t=>new Rest{bone=t,position=t.localPosition,rotation=t.localRotation,hand=t==leftUpper||t==leftLower||t==leftWrist||leftDigits.Contains(t)?1:t==rightUpper||t==rightLower||t==rightWrist||rightDigits.Contains(t)?2:0,arm=t==leftUpper||t==leftLower||t==rightUpper||t==rightLower}).ToArray();
            headPosition=model.InverseTransformPoint(headBone.position);headRotation=Quaternion.Inverse(model.rotation)*headBone.rotation;
            leftUpperAxis=leftUpper.InverseTransformDirection(leftLower.position-leftUpper.position).normalized;leftLowerAxis=leftLower.InverseTransformDirection(leftWrist.position-leftLower.position).normalized;
            rightUpperAxis=rightUpper.InverseTransformDirection(rightLower.position-rightUpper.position).normalized;rightLowerAxis=rightLower.InverseTransformDirection(rightWrist.position-rightLower.position).normalized;
            leftA=Vector3.Distance(model.InverseTransformPoint(leftUpper.position),model.InverseTransformPoint(leftLower.position));leftB=Vector3.Distance(model.InverseTransformPoint(leftLower.position),model.InverseTransformPoint(leftWrist.position));rightA=Vector3.Distance(model.InverseTransformPoint(rightUpper.position),model.InverseTransformPoint(rightLower.position));rightB=Vector3.Distance(model.InverseTransformPoint(rightLower.position),model.InverseTransformPoint(rightWrist.position));
            Quaternion Basis(Transform wrist,Transform[] digits)
            {var forward=wrist.InverseTransformDirection(digits[6].position-wrist.position);var across=wrist.InverseTransformDirection(digits[3].position-digits[12].position);return PalmBasis(forward,across);}
            Vector3[] Axes(Transform[] digits)=>digits.Select((bone,i)=>bone.InverseTransformDirection(i%3<2?digits[i+1].position-bone.position:bone.position-bone.parent.position).normalized).ToArray();
            leftBasis=Basis(leftWrist,leftDigits);rightBasis=Basis(rightWrist,rightDigits);leftAxes=Axes(leftDigits);rightAxes=Axes(rightDigits);
        }
        static Quaternion PalmBasis(Vector3 forward,Vector3 across)
        {var up=Vector3.Cross(forward,across);return forward.sqrMagnitude>.000001f&&up.sqrMagnitude>.000001f?Quaternion.LookRotation(forward,up):Quaternion.identity;}
        public void SetVisibility(bool fresh,XRTabletopPose pose)
        {
            bool head=fresh&&pose.headTracked,left=fresh&&pose.leftTracked,right=fresh&&pose.rightTracked;
            headSkin.enabled=bodySkin.enabled=head;leftArmSkin.enabled=head&&left;rightArmSkin.enabled=head&&right;leftHandSkin.enabled=left;rightHandSkin.enabled=right;
        }
        public void SetTrackingVisibility(float head,float left,float right)
        {
            headSkin.enabled=bodySkin.enabled=head>.001f;leftArmSkin.enabled=Mathf.Min(head,left)>.001f;rightArmSkin.enabled=Mathf.Min(head,right)>.001f;leftHandSkin.enabled=left>.001f;rightHandSkin.enabled=right>.001f;
        }
        public void ConfigurationPose(Vector3 eyePosition,Quaternion heading)
        {
            Initialize();foreach(var item in rest)item.bone.SetLocalPositionAndRotation(item.position,item.rotation);
            var look=heading*headRotation;var eye=Vector3.Scale(eyeOffset,transform.lossyScale);
            model.SetPositionAndRotation(eyePosition-heading*Vector3.Scale(headPosition,model.lossyScale)-look*eye,heading);
            // Forward posing only: authored wrist/finger rotations are retained.
            // No hand targets, elbow IK or tracked palm-basis retargeting run here.
            void Arm(Transform upper,Transform lower,Transform wrist)
            {
                float side=model.InverseTransformPoint(upper.position).x<0?-1:1;var direction=model.right*side;
                upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,direction)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(wrist.position-lower.position,direction)*lower.rotation;
            }
            Arm(leftUpper,leftLower,leftWrist);Arm(rightUpper,rightLower,rightWrist);
            foreach(var skin in Skins)if(skin)skin.localBounds=new Bounds(new Vector3(0,1.3f,0),Vector3.one*3);
        }
        public void Render(XRTabletopAvatar avatar)
        {
            Initialize();var frame=avatar.Target;
            foreach(var item in rest)
            {
                if(item.hand==1&&!frame.leftTracked||item.hand==2&&!frame.rightTracked||item.arm&&!frame.headTracked)continue;
                item.bone.SetLocalPositionAndRotation(item.position,item.rotation);
            }
            var rotation=avatar.torso.rotation;var look=avatar.head.rotation*headRotation;
            var eye=Vector3.Scale(eyeOffset,avatar.transform.lossyScale);var size=model.lossyScale;
            model.SetPositionAndRotation(avatar.head.position-rotation*Vector3.Scale(headPosition,size)-look*eye,rotation);
            headBone.SetPositionAndRotation(avatar.head.position-look*eye,look);
            float limbScale=Mathf.Abs(size.x);
            if(frame.leftTracked)Hand(avatar.leftHand,avatar.leftFingers,leftUpper,leftLower,leftWrist,leftDigits,leftAxes,leftBasis,leftUpperAxis,leftLowerAxis,leftA*limbScale,leftB*limbScale,true,frame.headTracked);
            if(frame.rightTracked)Hand(avatar.rightHand,avatar.rightFingers,rightUpper,rightLower,rightWrist,rightDigits,rightAxes,rightBasis,rightUpperAxis,rightLowerAxis,rightA*limbScale,rightB*limbScale,false,frame.headTracked);
            // Conservative finite bounds account for hands reaching outside the bind pose.
            var centre=model.InverseTransformPoint((avatar.head.position+avatar.leftHand.position+avatar.rightHand.position)/3);
            var bounds=new Bounds(centre,Vector3.one*3f);
            headSkin.localBounds=bodySkin.localBounds=leftArmSkin.localBounds=rightArmSkin.localBounds=leftHandSkin.localBounds=rightHandSkin.localBounds=bounds;
        }
        void Hand(Transform target,XRAvatarHand data,Transform upper,Transform lower,Transform wrist,Transform[] digits,Vector3[] axes,Quaternion restBasis,Vector3 upperAxis,Vector3 lowerAxis,float a,float b,bool left,bool headTracked)
        {
            if(headTracked)
            {
                var reach=target.position-upper.position;float distance=Mathf.Clamp(reach.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);var forward=reach.sqrMagnitude>.000001f?reach.normalized:model.forward;
                float along=(a*a-b*b+distance*distance)/(2*distance),bend=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var down=Vector3.ProjectOnPlane(model.TransformDirection(new Vector3(left?-.3f:.3f,-1,-.25f)),forward).normalized;
                var elbow=upper.position+forward*along+down*bend;
                upper.rotation=Quaternion.FromToRotation(upper.TransformDirection(upperAxis),elbow-upper.position)*upper.rotation;
                lower.position=elbow;lower.rotation=Quaternion.FromToRotation(lower.TransformDirection(lowerAxis),target.position-elbow)*lower.rotation;
            }
            bool palm=(data.JointMask&(1<<7|1<<12|1<<22))==(1<<7|1<<12|1<<22);
            var basis=palm?PalmBasis(data.JointPosition(12)-data.JointPosition(0),data.JointPosition(7)-data.JointPosition(22)):Quaternion.identity;
            wrist.SetPositionAndRotation(target.position,target.rotation*basis*Quaternion.Inverse(restBasis));
            for(int finger=0;finger<5;finger++)for(int part=0;part<3;part++)
            {
                int index=Joints[finger]+part,next=index+1;int needed=1<<index|1<<next;if((data.JointMask&needed)!=needed)continue;
                var direction=target.TransformDirection(data.JointPosition(next)-data.JointPosition(index));if(direction.sqrMagnitude<.0000001f)continue;
                int at=finger*3+part;var bone=digits[at];bone.rotation=Quaternion.FromToRotation(bone.TransformDirection(axes[at]),direction)*bone.rotation;
            }
        }
    }
}
