using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public sealed partial class XRTabletopAvatar
    {
        public float HeadVisibility {get;private set;}
        public float LeftVisibility {get;private set;}
        public float RightVisibility {get;private set;}
        MaterialPropertyBlock trackingBlock;Renderer[] fallbackHead,fallbackLeft,fallbackRight;XRTabletopWorkshop trackingTable;bool tableLocated;
        static float FollowTracking(float value,bool tracked,float dt,bool reduced)
        {return reduced?(tracked?1:0):Mathf.MoveTowards(value,tracked?1:0,dt/(tracked?.12f:.16f));}
        void TickTrackingVisibility()
        {
            bool fresh=Fresh;float dt=Mathf.Min(Time.unscaledDeltaTime,.05f);
            if(!tableLocated){trackingTable=GetComponentInParent<XRTabletopWorkshop>();tableLocated=true;}
            bool reduced=trackingTable?trackingTable.Session.progress.data.uiReduceMotion:XRAvatarAssembly.ReduceMotion;
            HeadVisibility=FollowTracking(HeadVisibility,fresh&&target.headTracked,dt,reduced);
            LeftVisibility=FollowTracking(LeftVisibility,fresh&&target.leftTracked,dt,reduced);
            RightVisibility=FollowTracking(RightVisibility,fresh&&target.rightTracked,dt,reduced);
            // Logical freshness is never extended by this cosmetic grace period.
            // Untracked transforms retain their last pose while their renderers fade.
            void Paint(Renderer renderer,float alpha)
            {
                if(!renderer)return;trackingBlock??=new MaterialPropertyBlock();renderer.GetPropertyBlock(trackingBlock);trackingBlock.SetFloat("_TrackingVisibility",alpha);renderer.SetPropertyBlock(trackingBlock);
            }
            if(skeleton)
            {
                Paint(skeleton.headSkin,HeadVisibility);Paint(skeleton.bodySkin,HeadVisibility);
                Paint(skeleton.leftArmSkin,Mathf.Min(HeadVisibility,LeftVisibility));Paint(skeleton.rightArmSkin,Mathf.Min(HeadVisibility,RightVisibility));
                Paint(skeleton.leftHandSkin,LeftVisibility);Paint(skeleton.rightHandSkin,RightVisibility);
            }
            else
            {
                fallbackHead??=new[]{head,torso}.Where(t=>t).SelectMany(t=>t.GetComponentsInChildren<Renderer>(true)).ToArray();
                fallbackLeft??=new[]{leftHand,leftUpperArm,leftForearm}.Where(t=>t).SelectMany(t=>t.GetComponentsInChildren<Renderer>(true)).ToArray();
                fallbackRight??=new[]{rightHand,rightUpperArm,rightForearm}.Where(t=>t).SelectMany(t=>t.GetComponentsInChildren<Renderer>(true)).ToArray();
                foreach(var renderer in fallbackHead)Paint(renderer,HeadVisibility);foreach(var renderer in fallbackLeft)Paint(renderer,LeftVisibility);foreach(var renderer in fallbackRight)Paint(renderer,RightVisibility);
            }
            Assembly?.TrackingVisibility(HeadVisibility);
            if(nameTag){var ink=Color.Lerp(tint,Color.white,.70f);ink.a*=HeadVisibility;nameTag.color=ink;}
        }
    }
}
