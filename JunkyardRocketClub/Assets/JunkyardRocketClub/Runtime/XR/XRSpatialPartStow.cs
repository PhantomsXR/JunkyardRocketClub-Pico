using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
namespace JunkyardRocketClub
{
    public static class XRMaterialStowGesture
    {
        public static bool Qualifies(Vector3 start,Vector3 end,Vector3 velocity,Vector3 assembly,float heldSeconds,bool tracked,bool nearSocket,bool stable)
        {
            if(!tracked||!stable||nearSocket||heldSeconds<.20f)return false;
            var away=Vector3.ProjectOnPlane(end-assembly,Vector3.up);
            var horizontal=Vector3.ProjectOnPlane(velocity,Vector3.up);
            return away.magnitude>=.20f&&horizontal.magnitude>=.65f&&velocity.magnitude<=3.5f&&
                Mathf.Abs(velocity.y)<=horizontal.magnitude*1.4f&&Vector3.Dot(horizontal.normalized,away.normalized)>=.8f&&
                Vector3.Dot(end-start,away.normalized)>=.10f;
        }
    }
    public sealed partial class XRSpatialPartToken
    {
        struct MotionSample{public Vector3 position;public float at;}
        readonly Queue<MotionSample> stowMotion=new();IXRSelectInteractor stowHand;
        Vector3 stowGripStart,stowFrameStart,stowVelocity;Quaternion stowFrameRotation;
        float stowHeldAt;bool stowTrackingValid;
        public bool Stowing {get;private set;}
        public bool CanStow=>!Stowing&&Floating&&Grab&&!Grab.isSelected&&gameObject.activeInHierarchy;
        void BeginStowGesture(IXRSelectInteractor hand)
        {
            stowHand=hand;stowMotion.Clear();stowTrackingValid=true;stowHeldAt=Time.unscaledTime;
            stowGripStart=hand.GetAttachTransform(Grab).position;stowFrameStart=Bench.Table.Layout.playSpaceAnchor.position;stowFrameRotation=Bench.Table.Layout.playSpaceAnchor.rotation;
            SampleStowGesture();
        }
        void SampleStowGesture()
        {
            if(stowHand==null)return;
            if(!Bench.Table.Session.rig.IsInteractorTracked(stowHand.transform))stowTrackingValid=false;
            float now=Time.unscaledTime;var at=stowHand.GetAttachTransform(Grab).position;
            if(stowMotion.Count>0)
            {
                var last=stowMotion.Last();float dt=now-last.at;if(dt<.002f)return;
                if(dt>.12f||Vector3.Distance(at,last.position)>.15f||Vector3.Distance(at,last.position)/dt>3.5f)
                {
                    // A frame hitch or initial attach correction is not lost hand
                    // tracking. Require a new continuous intentional motion after it.
                    stowMotion.Clear();stowGripStart=at;stowHeldAt=now;
                }
            }
            stowMotion.Enqueue(new MotionSample{position=at,at=now});
            while(stowMotion.Count>2&&now-stowMotion.Peek().at>.12f)stowMotion.Dequeue();
        }
        bool TryStowRelease(IXRSelectInteractor hand,bool tracked)
        {
            if(committed||cancelled||hand!=stowHand||!tracked)return false;
            SampleStowGesture();if(stowMotion.Count<2)return false;
            var first=stowMotion.Peek();var last=stowMotion.Last();float span=last.at-first.at;if(span<.055f)return false;
            stowVelocity=(last.position-first.position)/span;
            bool near=Bench.Sockets.Any(s=>s&&Vector3.Distance(s.transform.position,transform.position)<.14f);
            var frame=Bench.Table.Layout.playSpaceAnchor;
            bool stable=Vector3.Distance(frame.position,stowFrameStart)<.03f&&Quaternion.Angle(frame.rotation,stowFrameRotation)<5;
            if(!XRMaterialStowGesture.Qualifies(stowGripStart,last.position,stowVelocity,Bench.Table.Layout.assemblyAnchor.position,Time.unscaledTime-stowHeldAt,stowTrackingValid,near,stable))return false;
            // Only a tracked, intentional release can enter the ordinary idle-stow path.
            ReleasedForSocket=false;returnAt=0;
            return Bench.Materials.Stow(this);
        }
        Renderer[] stowRenderers;MaterialPropertyBlock stowBlock;Vector3 stowPosition,stowScale;float stowAt;
        public void BeginStow()
        {
            Stowing=true;ReleasedForSocket=false;returnAt=0;releaseSocket=null;IgnoreAssemblyContacts(false);
            var target=GetComponent<XRPartHoverTarget>();if(target)target.Highlight(false,Color.clear);
            Grab.throwOnDetach=false;Grab.forceGravityOnDetach=false;Grab.enabled=false;GetComponent<Collider>().enabled=false;
            var body=GetComponent<Rigidbody>();if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}body.isKinematic=true;body.useGravity=false;
            Bench.ReleaseMaterial(this);stowAt=Time.unscaledTime;stowPosition=transform.position;stowScale=transform.localScale;
            stowRenderers=artRoot.GetComponentsInChildren<Renderer>();stowBlock=new MaterialPropertyBlock();
            foreach(var renderer in stowRenderers)renderer.sharedMaterials=renderer.sharedMaterials.Select(Bench.Materials.StowMaterial).ToArray();
        }
        void AnimateStow()
        {
            bool reduced=Bench.Table.Session.progress.data.uiReduceMotion;float t=Mathf.Clamp01((Time.unscaledTime-stowAt)/(reduced?.10f:.24f));
            float ease=Mathf.SmoothStep(0,1,t);transform.localScale=stowScale*Mathf.Lerp(1,reduced?.8f:.15f,ease);
            if(!reduced)transform.position=stowPosition+Vector3.ClampMagnitude(stowVelocity*.08f,.07f)*ease;
            foreach(var renderer in stowRenderers)if(renderer){renderer.GetPropertyBlock(stowBlock);stowBlock.SetFloat("_Dissolve",ease);renderer.SetPropertyBlock(stowBlock);}
            if(t>=1)Bench.Materials.Consume(this);
        }
    }
}
