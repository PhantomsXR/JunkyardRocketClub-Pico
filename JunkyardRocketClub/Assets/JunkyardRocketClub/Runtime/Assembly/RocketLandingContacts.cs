using UnityEngine;
using UnityEngine.SceneManagement;
namespace JunkyardRocketClub
{
    // Short, non-allocating shape sweeps recover support when a sleeping body
    // no longer sends OnCollisionStay. Query the body's own physics scene.
    static class RocketLandingContacts
    {
        internal static bool IsSupport(Collider other)
        {
            if(!other||other.isTrigger)return false;
            var body=other.attachedRigidbody;if(body&&!body.isKinematic)return false;
            var part=other.GetComponentInParent<WorkshopPart>();
            // The released spring stays on the stand. Airborne/held rocket
            // pieces are not ground, even when temporarily kinematic.
            return !part||part.flightDetached&&part.definition.ability==ModuleAbility.Spring;
        }
        internal static bool TrySupport(Rigidbody body,Collider[] shapes,RaycastHit[] buffer,out Vector3 point)
        {
            point=default;float highest=.2f;bool found=false;
            var scene=body.gameObject.scene.GetPhysicsScene();
            var delta=body.rotation*Quaternion.Inverse(body.transform.rotation);int layer=-1,mask=0;
            foreach(var shape in shapes)
            {
                if(!shape||!shape.enabled||shape.isTrigger||shape.attachedRigidbody!=body)continue;
                var t=shape.transform;var raw=t.lossyScale;var scale=new Vector3(Mathf.Abs(raw.x),Mathf.Abs(raw.y),Mathf.Abs(raw.z));
                Vector3 Centre(Vector3 local)=>body.position+delta*(t.TransformPoint(local)-body.transform.position)+Vector3.up*.03f;
                float distance=.03f+Mathf.Clamp(shape.contactOffset*2,.002f,.02f);int count=0;
                // Respect the same layer matrix and per-pair exclusions as the
                // simulation. Decorative MR colliders must not become ground.
                if(layer!=shape.gameObject.layer){layer=shape.gameObject.layer;mask=0;for(int i=0;i<32;i++)if(!Physics.GetIgnoreLayerCollision(layer,i))mask|=1<<i;}
                if(shape is BoxCollider box)
                    count=scene.BoxCast(Centre(box.center),Vector3.Scale(box.size*.5f,scale),Vector3.down,buffer,delta*t.rotation,distance,mask,QueryTriggerInteraction.Ignore);
                else if(shape is CapsuleCollider capsule)
                {
                    var axis=capsule.direction==0?Vector3.right:capsule.direction==1?Vector3.up:Vector3.forward;
                    float axial=capsule.direction==0?scale.x:capsule.direction==1?scale.y:scale.z;
                    float radial=capsule.direction==0?Mathf.Max(scale.y,scale.z):capsule.direction==1?Mathf.Max(scale.x,scale.z):Mathf.Max(scale.x,scale.y);
                    float radius=capsule.radius*radial;var half=delta*t.TransformDirection(axis)*Mathf.Max(0,capsule.height*axial*.5f-radius);var centre=Centre(capsule.center);
                    count=scene.CapsuleCast(centre+half,centre-half,radius,Vector3.down,buffer,distance,mask,QueryTriggerInteraction.Ignore);
                }
                else if(shape is SphereCollider sphere)
                    count=scene.SphereCast(Centre(sphere.center),sphere.radius*Mathf.Max(scale.x,Mathf.Max(scale.y,scale.z)),Vector3.down,buffer,distance,mask,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)
                {
                    var hit=buffer[i];if(hit.normal.y<=highest||!IsSupport(hit.collider)||Physics.GetIgnoreCollision(shape,hit.collider))continue;
                    found=true;highest=hit.normal.y;point=hit.point;
                }
            }
            return found;
        }
    }
}
