using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RocketPhysics:MonoBehaviour
    {
        WorkshopSession session;RocketFlight model;Rigidbody body;
        RocketSpec spec;Vector3 origin;bool live, jointFailed;
        bool reachedTarget,overHeight,wasAscending,ringAttempted;Vector3 previousPosition;
        GameObject compound;
        readonly Dictionary<WorkshopPart,Collider> shells=new Dictionary<WorkshopPart,Collider>();
        readonly List<Collider> ignoredDebris=new List<Collider>();
        public bool IsLive=>live;
        public RocketSpec CurrentSpec=>spec;
        public int CompoundPartCount=>shells.Count;
        public void Launch(WorkshopSession owner,RocketFlight flight,RocketSpec snapshot)
        {
            session=owner;model=flight;spec=snapshot;origin=owner.launchPosition;body=GetComponent<Rigidbody>();
            body.position=transform.position;body.rotation=owner.LaunchRotation;transform.rotation=owner.LaunchRotation;
            body.isKinematic=false;body.useGravity=true;body.detectCollisions=true;
            body.mass=flight.CurrentMass;body.linearDamping=0;body.angularDamping=.6f;
            body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;
            if(compound)Destroy(compound);
            shells.Clear();jointFailed=false;reachedTarget=false;overHeight=false;wasAscending=false;ringAttempted=false;previousPosition=Vector3.zero;
            compound=new GameObject("Compound assembly collisions");compound.transform.SetParent(transform,false);
            foreach(var p in owner.parts)if(p.attached&&!p.flightDetached&&p!=owner.bottle)
            {
                var source=p.GetComponent<BoxCollider>();var shell=new GameObject(p.definition.id+" collision");shell.transform.SetParent(compound.transform,false);
                shell.transform.SetLocalPositionAndRotation(p.assemblyPosition,p.assemblyRotation);
                var shape=shell.AddComponent<BoxCollider>();shape.center=source.center;shape.size=source.size;shape.sharedMaterial=source.sharedMaterial;
                shells.Add(p,shape);p.body.detectCollisions=false;
            }
            UpdateMass();body.ResetInertiaTensor();body.WakeUp();live=true;
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,false);
        }
        void FixedUpdate()
        {
            if(!live||session.IsPaused)return;
            Snapshot();
            if(!ringAttempted&&session.Mission.kind==MissionKind.TargetRing&&WorkshopMission.CrossesRing(previousPosition,model.position,out float miss))
            {ringAttempted=true;session.CurrentReport?.events.Add(new FlightEvent{kind=miss<=WorkshopMission.RingRadius?"RING_PASSED":"RING_MISSED",time=model.elapsed,height=WorkshopMission.RingCenter.y,distance=miss});}
            previousPosition=model.position;
            // A joint overloaded at launch fails once. Pick the actual weakest fin,
            // not the first catalogue entry or a cosmetic copy of it.
            if(!jointFailed&&model.elapsed>=.06f)
            {
                WorkshopPart weakest=null;
                foreach(var part in session.parts)if(part.attached&&!part.flightDetached&&part.definition.kind==PartKind.Fin&&
                    model.LaunchPressure>part.definition.strength*1.2f&&(!weakest||part.definition.strength<weakest.definition.strength))weakest=part;
                if(weakest){jointFailed=true;DetachFin(weakest);}
            }
            if(model.velocity.y>.1f)wasAscending=true;
            if(wasAscending&&model.velocity.y<=0&&model.peak>.4f)
            {wasAscending=false;RecordEvent("APOGEE");}
            if(!reachedTarget&&session.Mission.kind!=MissionKind.TargetRing&&model.position.y>=session.Mission.minimumHeight)
            {reachedTarget=true;RecordEvent("TARGET_HEIGHT");}
            if(!overHeight&&session.Mission.kind==MissionKind.HeightWindow&&model.position.y>session.Mission.maximumHeight)
            {overHeight=true;RecordEvent("OVER_HEIGHT");}
            bool poweredBefore=model.HasThrust;
            Vector3 forces=model.PropulsionForces(Time.fixedDeltaTime,body.linearVelocity,(body.rotation*Vector3.up));
            if(poweredBefore&&!model.HasThrust)RecordEvent("PROPULSION_ENDED");
            UpdateMass();body.AddForce(forces,ForceMode.Force);
            // Fins align with travel, so a tilted launch is not forced back toward world vertical.
            var airDirection=body.linearVelocity.sqrMagnitude>4?body.linearVelocity.normalized:(body.rotation*Vector3.up);
            var align=Vector3.Cross((body.rotation*Vector3.up),airDirection)*Mathf.Lerp(.3f,8f,spec.stability);
            if(spec.stability<.65f)align+=new Vector3(Mathf.Sin(model.elapsed*3),0,.3f)*(1-spec.stability)*2f;
            body.AddTorque(align-body.angularVelocity*1.5f,ForceMode.Acceleration);
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,model.HasThrust);
            if(model.elapsed>25||body.position.y<-.5f)EndFlight(false,"FLIGHT INTERRUPTED",0);
        }
        void RecordEvent(string kind)
        {
            var report=session.CurrentReport;
            if(report!=null&&!report.events.Exists(e=>e.kind==kind))report.events.Add(new FlightEvent{
                kind=kind,time=model.elapsed,height=model.position.y});
            if(kind=="PROPULSION_ENDED"||kind=="APOGEE")session.feedback.Flight?.Beat(kind,body.position);
        }
        void UpdateMass()
        {
            body.mass=model.CurrentMass;
            Vector3 moment=Vector3.zero;
            foreach(var part in session.parts)if(part.attached&&!part.flightDetached&&part!=session.bottle)
                moment+=part.assemblyPosition*part.definition.mass;
            if(session.reinforced)moment+=new Vector3(0,-.08f,0)*(session.tape?session.tape.mass:.012f);
            float density=spec.liquidDensity>0?spec.liquidDensity:1;
            float fraction=model.water/Mathf.Max(.01f,spec.capacityLitres);
            // Approximate the liquid centroid near the nozzle; it moves as water drains.
            moment+=Vector3.up*session.bottle.definition.height*(-.4f+.4f*fraction)*model.water*density;
            body.centerOfMass=moment/Mathf.Max(.001f,body.mass);
        }
        void DetachFin(WorkshopPart part)
        {
            float massBefore=model.CurrentMass,stabilityBefore=spec.stability;
            Vector3 velocity=body.GetPointVelocity(part.transform.position);
            Vector3 spin=body.angularVelocity;
            part.flightDetached=true;part.transform.SetParent(session.transform,true);
            if(shells.TryGetValue(part,out var shell)){shell.enabled=false;Destroy(shell.gameObject);shells.Remove(part);}
            part.body.isKinematic=false;part.body.useGravity=true;part.body.detectCollisions=true;
            part.body.interpolation=RigidbodyInterpolation.Interpolate;part.body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            part.body.position=part.transform.position;part.body.rotation=part.transform.rotation;
            part.body.mass=part.definition.mass;part.body.linearVelocity=velocity;part.body.angularVelocity=spin;
            var debris=part.GetComponent<Collider>();ignoredDebris.Add(debris);
            foreach(var collider in body.GetComponentsInChildren<Collider>())if(collider.enabled)Physics.IgnoreCollision(debris,collider,true);
            spec=session.Evaluate();model.UpdateAssembly(spec);model.shedding=true;
            UpdateMass();body.ResetInertiaTensor();body.WakeUp();
            session.CurrentReport?.events.Add(new FlightEvent{kind="PART_DETACHED",partId=part.definition.id,
                time=model.elapsed,height=model.position.y,massBefore=massBefore,massAfter=model.CurrentMass,
                stabilityBefore=stabilityBefore,stabilityAfter=spec.stability});
            session.feedback.Play("fail",part.transform.position);
            session.Notify("尾翼实际脱落 · 火箭质量、重心与稳定性已改变");
        }
        public void Snapshot()
        {
            if(!live)return;
            model.position=body.position-origin;model.velocity=body.linearVelocity;model.peak=Mathf.Max(model.peak,model.position.y);
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,model.HasThrust);
        }
        void OnCollisionEnter(Collision contact){TryLand(contact);}
        void OnCollisionStay(Collision contact)
        {if(live&&model.elapsed>.5f&&model.peak<.4f)TryLand(contact);}
        void TryLand(Collision contact)
        {
            if(!live||model.elapsed<.25f)return;
            if(contact.contactCount>0&&contact.GetContact(0).normal.y>.2f)
                EndFlight(true,model.peak<.4f?"LOW THRUST":null,contact.relativeVelocity.magnitude,contact.GetContact(0).point);
        }
        void EndFlight(bool landed,string reason,float impactSpeed,Vector3? contactPoint=null)
        {
            if(!live)return;Snapshot();live=false;
            var report=session.CurrentReport;
            if(report!=null){report.landed=landed;report.landingSpeed=impactSpeed;report.events.Add(new FlightEvent{
                kind=landed?"LANDED":"INTERRUPTED",time=model.elapsed,height=model.position.y});}
            model.CompleteFlight(reason);
            if(landed)session.feedback.Flight?.Beat("LANDED",contactPoint??body.position,impactSpeed);
        }
        public void Stop()
        {
            live=false;
            foreach(var debris in ignoredDebris)if(debris&&body)
                foreach(var collider in body.GetComponentsInChildren<Collider>())if(collider)Physics.IgnoreCollision(debris,collider,false);
            ignoredDebris.Clear();shells.Clear();
            if(compound){Destroy(compound);compound=null;}if(!body)body=GetComponent<Rigidbody>();
            if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.useGravity=false;
        }
    }
}
