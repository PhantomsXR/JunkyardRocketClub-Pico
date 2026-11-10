using System.Collections.Generic;
using UnityEngine;
namespace JunkyardRocketClub
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed partial class RocketPhysics:MonoBehaviour
    {
        WorkshopSession session;RocketFlight model;Rigidbody body;
        RocketSpec spec;Vector3 origin;bool live, jointFailed;
        bool reachedTarget,overHeight,wasAscending,ringAttempted;Vector3 previousPosition;
        readonly List<GameObject> moduleDebris=new List<GameObject>();
        int autoEventIndex;
        GameObject compound;
        CapsuleCollider roundedShell;BoxCollider buildShell;
        bool settling;float contactAt,stableAt=-1,firstImpact;Vector3 contactLocation;
        float supportImpact;Collider[] landingShapes=System.Array.Empty<Collider>();
        readonly RaycastHit[] landingContacts=new RaycastHit[32];
        WorkshopLakeSurface lake;bool waterContact;float floatSpan,floatCapacity;
        public bool WaterContact=>waterContact;
        public bool IsSettling=>settling&&live;
        readonly Dictionary<WorkshopPart,Collider> shells=new Dictionary<WorkshopPart,Collider>();
        readonly List<Collider> ignoredDebris=new List<Collider>();
        readonly List<Collider> releaseShells=new List<Collider>();
        WorkshopLaunchStand launchStand;Vector3 pressureCenter;float crossflowArea;
        public bool PadCollisionArmed=>releaseShells.Count==0;
        public Vector3 PressureCenter=>transform.TransformPoint(pressureCenter);
        // Weak, repeatable outdoor air flow breaks an exact axial deadlock without an apogee animation.
        public static Vector3 WindAt(Vector3 position,float time)=>new Vector3(.28f+.07f*Mathf.Sin(time*.85f+position.z*.013f),0,.18f+.05f*Mathf.Sin(time*.63f+position.x*.017f));
        public bool IsLive=>live;
        public RocketSpec CurrentSpec=>spec;
        public int CompoundPartCount=>shells.Count;
        static WorkshopLakeSurface LakeInScene(WorkshopSession owner)
        {
            foreach(var root in owner.gameObject.scene.GetRootGameObjects())
            {var water=root.GetComponentInChildren<WorkshopLakeSurface>();if(water)return water;}
            return null;
        }
        public void Launch(WorkshopSession owner,RocketFlight flight,RocketSpec snapshot,WorkshopLakeSurface water=null,bool explicitWorld=false)
        {
            session=owner;model=flight;spec=snapshot;origin=owner.launchPosition;body=GetComponent<Rigidbody>();
            body.position=transform.position;body.rotation=owner.LaunchRotation;transform.rotation=owner.LaunchRotation;
            body.isKinematic=false;body.useGravity=true;body.detectCollisions=true;
            body.mass=flight.CurrentMass;body.linearDamping=0;body.angularDamping=owner.heightWorkshop?.12f:.6f;
            body.maxAngularVelocity=12;body.solverIterations=12;body.solverVelocityIterations=8;
            settling=false;stableAt=-1;supportImpact=0;waterContact=false;lake=owner.Tabletop&&owner.Tabletop.FreeRoom&&owner.Tabletop.FreeRoom.Active?null:explicitWorld?water:LakeInScene(owner);floatSpan=owner.heightWorkshop?owner.heightWorkshop.Build.LocalBounds().size.y:owner.bottle.definition.height;
            if(owner.heightWorkshop){buildShell=GetComponent<BoxCollider>();roundedShell=GetComponent<CapsuleCollider>();if(!roundedShell)roundedShell=gameObject.AddComponent<CapsuleCollider>();roundedShell.direction=1;roundedShell.radius=WorkshopPolishedArt.BottleRadius(owner.bottle.definition)*.98f;roundedShell.height=Mathf.Max(owner.bottle.definition.height+.01f,roundedShell.radius*2);roundedShell.center=Vector3.zero;roundedShell.sharedMaterial=Resources.Load<PhysicsMaterial>("Polish/PETContact");roundedShell.enabled=true;if(buildShell)buildShell.enabled=false;}
            body.linearVelocity=model.velocity;body.angularVelocity=Vector3.zero;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;
            if(compound)Destroy(compound);
            shells.Clear();autoEventIndex=0;jointFailed=false;reachedTarget=false;overHeight=false;wasAscending=false;ringAttempted=false;previousPosition=Vector3.zero;
            compound=new GameObject("Compound assembly collisions");compound.transform.SetParent(transform,false);
            foreach(var p in owner.parts)if(p.attached&&!p.flightDetached&&p!=owner.bottle)
            {
                var source=p.GetComponent<BoxCollider>();var shell=new GameObject(p.definition.id+" collision");shell.transform.SetParent(compound.transform,false);
                shell.transform.SetLocalPositionAndRotation(p.MountPosition,p.assemblyRotation);
                Collider shape;
                if(owner.heightWorkshop&&p.definition.kind==PartKind.Bottle){var capsule=shell.AddComponent<CapsuleCollider>();capsule.direction=1;capsule.radius=WorkshopPolishedArt.BottleRadius(p.definition)*.98f;capsule.height=Mathf.Max(p.definition.height+.01f,capsule.radius*2);capsule.sharedMaterial=Resources.Load<PhysicsMaterial>("Polish/PETContact");shape=capsule;}
                else{var box=shell.AddComponent<BoxCollider>();box.center=source.center;box.size=source.size;box.sharedMaterial=source.sharedMaterial;shape=box;}
                shells.Add(p,shape);p.body.detectCollisions=false;
            }
            UpdateMass();body.ResetInertiaTensor();RebuildAerodynamics();PreparePadRelease();body.WakeUp();live=true;
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,false);
        }
        void FixedUpdate()=>SimulateStep(Time.fixedDeltaTime,Time.time);
        // The live game and trusted worker share forces, mass changes and collisions.
        public void SimulateStep(float step,float simulationTime)
        {
            if(lake&&!float.IsNaN(lake.SimulationTime))lake.SimulationTime=simulationTime;
            if(waterContact&&lake&&session&&!session.IsPaused&&!body.isKinematic)lake.FloatBody(body,floatCapacity,floatSpan);
            if(!live||session.IsPaused)return;
            Snapshot();
            foreach(var returned in materialReturns)if(returned)returned.Tick(model.elapsed);
            UpdatePadRelease();
            if(!settling&&body.linearVelocity.y>.15f)supportImpact=0;
            // Recover a real support that arrived before the landing gate and
            // then went to sleep, or is still sliding/rolling horizontally.
            if(!settling&&model.elapsed>.65f&&!model.HasThrust&&!model.HasPendingPropulsion&&Mathf.Abs(body.linearVelocity.y)<=.15f&&
               RocketLandingContacts.TrySupport(body,landingShapes,landingContacts,out var supportedPoint))
                BeginGroundContact(Mathf.Max(supportImpact,body.linearVelocity.magnitude),supportedPoint);
            if(!live)return;
            if(!waterContact&&lake&&model.elapsed>.25f&&lake.Contains(body.position)&&body.linearVelocity.y<0)
            {
                float low=body.position.y;foreach(var shell in body.GetComponentsInChildren<Collider>())if(shell.enabled&&!shell.isTrigger&&shell.attachedRigidbody==body)low=Mathf.Min(low,shell.bounds.min.y);
                float level=lake.HeightAt(body.position,simulationTime);if(low<=level)EnterWater(level);
            }
            if(settling)
            {
                model.elapsed+=step;
                bool quiet=body.IsSleeping()||body.linearVelocity.sqrMagnitude<.05f&&body.angularVelocity.sqrMagnitude<.5f;
                if(quiet){if(stableAt<0)stableAt=model.elapsed;}else stableAt=-1;
                if(stableAt>=0&&model.elapsed-stableAt>.32f||model.elapsed-contactAt>1.8f)EndFlight(true,model.peak<.4f?"LOW THRUST":null,firstImpact,contactLocation);
                return;
            }
            if(!ringAttempted&&session.Mission.kind==MissionKind.TargetRing&&WorkshopMission.CrossesRing(previousPosition,model.position,out float miss))
            {ringAttempted=true;session.CurrentReport?.events.Add(new FlightEvent{kind=miss<=WorkshopMission.RingRadius?"RING_PASSED":"RING_MISSED",time=model.elapsed,height=WorkshopMission.RingCenter.y,distance=miss});}
            previousPosition=model.position;
            // A joint overloaded at launch fails once. Pick the actual weakest fin,
            // not the first catalogue entry or a cosmetic copy of it.
            if(!jointFailed&&model.elapsed>=.06f)
            {
                WorkshopPart weakest=null;
                foreach(var part in session.parts)if(part.attached&&!part.flightDetached&&part.definition.kind==PartKind.Fin&&
                    model.LaunchPressure>part.definition.strength*((part.definition.id=="F01"||part.definition.id=="F02")?model.WeatherStrength(true):1)*1.2f&&(!weakest||part.definition.strength<weakest.definition.strength))weakest=part;
                if(weakest){jointFailed=true;DetachFin(weakest);}
            }
            if(model.velocity.y>.1f)wasAscending=true;
            if(wasAscending&&model.velocity.y<=0&&model.peak>.4f&&!model.HasPendingPropulsion&&!model.HasThrust)
            {wasAscending=false;RecordEvent("APOGEE");}
            if(!reachedTarget&&session.Mission.kind!=MissionKind.TargetRing&&model.position.y>=session.Mission.minimumHeight)
            {reachedTarget=true;RecordEvent("TARGET_HEIGHT");}
            if(!overHeight&&session.Mission.kind==MissionKind.HeightWindow&&model.position.y>session.Mission.maximumHeight)
            {overHeight=true;RecordEvent("OVER_HEIGHT");}
            bool poweredBefore=model.HasThrust;
            var relativeAir=body.linearVelocity-(session.heightWorkshop?(model.HasWeather?model.WeatherWind(body.position-origin,model.elapsed):WindAt(body.position,model.elapsed)):Vector3.zero);
            Vector3 forces=model.PropulsionForces(step,relativeAir,(body.rotation*Vector3.up));
            if(spec.recovery!=null)
            {
                var part=session.heightWorkshop.Build.PartFor(spec.recovery.partId);
                if(part)part.GetComponentInChildren<HeightRecoveryVisual>(true)?.SetInflation(model.RecoveryInflation);
            }
            if(poweredBefore&&!model.HasThrust&&!model.HasPendingPropulsion)RecordEvent("PROPULSION_ENDED");
            while(autoEventIndex<model.AutomaticEvents.Count)
            {
                var e=model.AutomaticEvents[autoEventIndex++];session.CurrentReport?.events.Add(e);
                if(e.kind=="AUTO_SEPARATED"||e.kind=="TANK_BURST"||e.kind=="CONNECTION_FAILED")DetachModules(e.partId,e.kind=="TANK_BURST");
                if(e.kind=="STAGE_STARTED"||e.kind=="AUTO_SEPARATED"||e.kind=="CONNECTION_FAILED")session.feedback?.Flight?.StructuralAudio(e.kind,body.position);
            }
            UpdateMass();body.AddForce(forces,ForceMode.Force);
            if(model.HasUnits)body.AddTorque(body.rotation*model.LastLocalTorque,ForceMode.Force);
            if(session.heightWorkshop)
            {
                // Cross-flow pressure acts at the actual body/fin pressure centroid. The lever to
                // the changing centre of mass supplies restoring OR destabilising torque naturally.
                var point=body.position+body.rotation*pressureCenter;var air=body.GetPointVelocity(point)-(model.HasWeather?model.WeatherWind(point-origin,model.elapsed):WindAt(point,model.elapsed));
                var side=Vector3.ProjectOnPlane(air,body.rotation*Vector3.up);
                body.AddForceAtPosition(-side*air.magnitude*(.5f*model.WeatherDensity*crossflowArea*.8f),point,ForceMode.Force);
            }
            else
            {
                var airDirection=body.linearVelocity.sqrMagnitude>4?body.linearVelocity.normalized:(body.rotation*Vector3.up);
                var align=Vector3.Cross((body.rotation*Vector3.up),airDirection)*Mathf.Lerp(.3f,8f,spec.stability);
                if(!model.HasUnits&&spec.stability<.65f)align+=new Vector3(Mathf.Sin(model.elapsed*3),0,.3f)*(1-spec.stability)*2f;
                body.AddTorque(align-body.angularVelocity*1.5f,ForceMode.Acceleration);
            }
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,model.HasThrust);
            if(model.elapsed>90||body.position.y<-.5f)EndFlight(false,"FLIGHT INTERRUPTED",0);
        }
        void RecordEvent(string kind)
        {
            var report=session.CurrentReport;
            if(report!=null&&!report.events.Exists(e=>e.kind==kind))report.events.Add(new FlightEvent{
                kind=kind,time=model.elapsed,height=model.position.y});
            if(kind=="PROPULSION_ENDED"||kind=="APOGEE")session.feedback?.Flight?.Beat(kind,body.position);
        }
        void RebuildAerodynamics()
        {
            float area=0;Vector3 moment=Vector3.zero;
            foreach(var part in session.parts)if(part.attached&&!part.flightDetached)
            {
                float weight=part.definition.kind==PartKind.Bottle?2*WorkshopPolishedArt.BottleRadius(part.definition)*part.definition.height*.12f:
                    part.definition.kind==PartKind.Fin?part.definition.finArea*.65f:0;
                area+=weight;moment+=(part==session.bottle?Vector3.zero:part.MountPosition)*weight;
            }
            crossflowArea=Mathf.Max(.001f,area);pressureCenter=moment/crossflowArea;
            landingShapes=body.GetComponentsInChildren<Collider>();
        }
        void PreparePadRelease()
        {
            RestorePadCollisions();launchStand=session.GetComponent<WorkshopLaunchStand>();if(!launchStand)return;
            foreach(var shell in body.GetComponentsInChildren<Collider>())if(shell.enabled&&!shell.isTrigger&&shell.attachedRigidbody==body)
            {releaseShells.Add(shell);foreach(var surface in launchStand.Surfaces)Physics.IgnoreCollision(shell,surface,true);}
            UpdatePadRelease();
        }
        void UpdatePadRelease()
        {
            if(!launchStand||releaseShells.Count==0)return;
            bool clear=true;foreach(var shell in releaseShells)if(shell&&shell.enabled&&shell.bounds.min.y<=launchStand.Bounds.max.y+.02f)clear=false;
            // Also re-arm a failed launch that never clears the supply stem.
            if(clear||model.elapsed>.08f&&body.linearVelocity.y<=0)RestorePadCollisions();
        }
        void RestorePadCollisions()
        {if(launchStand)foreach(var shell in releaseShells)if(shell)foreach(var surface in launchStand.Surfaces)if(surface)Physics.IgnoreCollision(shell,surface,false);releaseShells.Clear();}
        void UpdateMass()
        {
            body.mass=model.CurrentMass;
            if(model.HasUnits){body.centerOfMass=(model.DryMoment+model.LiquidMoment+model.GasMoment+model.WeatherMoment)/Mathf.Max(.001f,body.mass);return;}
            Vector3 moment=Vector3.zero;
            foreach(var part in session.parts)if(part.attached&&!part.flightDetached&&part!=session.bottle)
                moment+=part.assemblyPosition*part.definition.mass;
            if(session.reinforced)moment+=new Vector3(0,-.08f,0)*(session.tape?session.tape.mass:.012f);
            float density=spec.liquidDensity>0?spec.liquidDensity:1;
            float fraction=model.water/Mathf.Max(.01f,spec.capacityLitres);
            // Approximate the liquid centroid near the nozzle; it moves as water drains.
            moment+=Vector3.up*session.bottle.definition.height*(-.4f+.4f*fraction)*model.water*density;
            body.centerOfMass=(moment+model.WeatherMoment)/Mathf.Max(.001f,body.mass);
        }
        void DetachFin(WorkshopPart part)
        {
            Vector3 mountPosition=part.MountPosition;float massBefore=model.CurrentMass,stabilityBefore=spec.stability;
            Vector3 velocity=body.GetPointVelocity(part.transform.position);
            Vector3 spin=body.angularVelocity;
            part.flightDetached=true;part.transform.SetParent(session.transform,true);
            if(shells.TryGetValue(part,out var shell)){shell.enabled=false;Destroy(shell.gameObject);shells.Remove(part);}
            part.body.isKinematic=false;part.body.useGravity=true;part.body.detectCollisions=true;
            part.body.interpolation=RigidbodyInterpolation.Interpolate;part.body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            part.body.position=part.transform.position;part.body.rotation=part.transform.rotation;
            part.body.mass=part.definition.mass;part.body.linearVelocity=velocity;part.body.angularVelocity=spin;
            if(lake){var floating=part.GetComponent<WorkshopLakeDebris>()??part.gameObject.AddComponent<WorkshopLakeDebris>();floating.Setup(lake,part.body,part.definition.mass*1.5f,.12f);}
            var debris=part.GetComponent<Collider>();ignoredDebris.Add(debris);
            foreach(var collider in body.GetComponentsInChildren<Collider>())if(collider.enabled)Physics.IgnoreCollision(debris,collider,true);
            model.RemoveWeatherPart(session.heightWorkshop?session.heightWorkshop.Build.PartId(part)??session.MaterialPartId(part):session.MaterialPartId(part));
            spec=session.Evaluate();if(model.HasUnits)model.RemoveDryMass(part.definition.mass,mountPosition,session.heightWorkshop?session.heightWorkshop.Build.PartId(part):null);model.UpdateAssembly(spec);model.shedding=true;
            UpdateMass();body.ResetInertiaTensor();RebuildAerodynamics();body.WakeUp();
            session.CurrentReport?.events.Add(new FlightEvent{kind="PART_DETACHED",partId=part.definition.id,
                time=model.elapsed,height=model.position.y,massBefore=massBefore,massAfter=model.CurrentMass,
                stabilityBefore=stabilityBefore,stabilityAfter=spec.stability});
            TrackMaterialBody(part.gameObject,new[]{part});
            session.feedback?.Flight?.StructuralAudio("PART_DETACHED",part.transform.position);
            session.Notify("尾翼实际脱落 · 火箭质量、重心与稳定性已改变");
        }
        void DetachModules(string id,bool burst=false)
        {
            if(!session.heightWorkshop)return;var pieces=session.heightWorkshop.Build.DetachVisuals(id);if(pieces.Length==0)return;
            var group=new GameObject("Separated structural branch");moduleDebris.Add(group);group.transform.SetParent(session.transform,false);group.transform.SetPositionAndRotation(pieces[0].transform.position,body.rotation);
            float mass=0;
            foreach(var part in pieces)
            {
                if(shells.TryGetValue(part,out var old)){old.enabled=false;Destroy(old.gameObject);shells.Remove(part);}
                var source=part.GetComponent<BoxCollider>();part.transform.SetParent(group.transform,true);part.body.isKinematic=true;part.body.useGravity=false;part.body.detectCollisions=false;
                var proxy=new GameObject("Branch collider");proxy.transform.SetParent(group.transform,false);proxy.transform.SetPositionAndRotation(part.transform.position,part.transform.rotation);
                Collider shape;
                if(part.definition.kind==PartKind.Bottle){var capsule=proxy.AddComponent<CapsuleCollider>();capsule.direction=1;capsule.radius=WorkshopPolishedArt.BottleRadius(part.definition)*.98f;capsule.height=Mathf.Max(part.definition.height+.01f,capsule.radius*2);capsule.sharedMaterial=Resources.Load<PhysicsMaterial>("Polish/PETContact");shape=capsule;}
                else{var box=proxy.AddComponent<BoxCollider>();box.center=source.center;box.size=source.size;box.sharedMaterial=source.sharedMaterial;shape=box;}
                ignoredDebris.Add(shape);
                foreach(var other in body.GetComponentsInChildren<Collider>())if(other.enabled)Physics.IgnoreCollision(shape,other,true);
                mass+=part.definition.mass+(part.definition.kind==PartKind.Bottle?model.UnitLiquidMass(session.heightWorkshop.Build.PartId(part)):0);
            }
            var debrisBody=group.AddComponent<Rigidbody>();debrisBody.mass=Mathf.Max(.01f,mass);debrisBody.linearVelocity=body.GetPointVelocity(group.transform.position);debrisBody.angularVelocity=body.angularVelocity;debrisBody.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;debrisBody.interpolation=RigidbodyInterpolation.Interpolate;
            if(burst)session.MaterialBurst(pieces,model.elapsed);
            TrackMaterialBody(group,pieces);
            if(burst)session.feedback?.Flight?.BottleBurst(group.transform.position,pieces[0].definition.color,debrisBody.linearVelocity,pieces);
            if(lake)group.AddComponent<WorkshopLakeDebris>().Setup(lake,debrisBody,System.Linq.Enumerable.Sum(pieces,p=>p.definition.kind==PartKind.Bottle?p.definition.capacity:0),.35f);
            body.ResetInertiaTensor();RebuildAerodynamics();
        }
        void EnterWater(float level)
        {
            floatCapacity=0;foreach(var part in session.parts)if(part.attached&&!part.flightDetached&&part.definition.kind==PartKind.Bottle)floatCapacity+=part.definition.capacity;
            floatSpan=session.heightWorkshop?session.heightWorkshop.Build.LocalBounds().size.y:session.bottle.definition.height;
            float impact=body.linearVelocity.magnitude;var point=new Vector3(body.position.x,level,body.position.z);
            // A landed hull can roll into the lake; that secondary contact must
            // not restart the existing settlement clock or rewrite first impact.
            if(!settling){settling=true;contactAt=model.elapsed;firstImpact=impact;contactLocation=point;}
            waterContact=true;
            session.MaterialContact(session.parts.FindAll(p=>p&&p.attached&&!p.flightDetached),impact,point,true,model.elapsed);
            model.StopThrustAtContact();body.linearDamping=.65f;body.angularDamping=.8f;lake.Impact(point,impact);
            // The splash takes momentum into the surrounding water before buoyancy settles the hull.
            body.AddForceAtPosition(-body.GetPointVelocity(point)*body.mass*.55f,point,ForceMode.Impulse);
            session.CurrentReport?.events.Add(new FlightEvent{kind="WATER_CONTACT",time=model.elapsed,height=model.position.y});
            session.feedback?.Flight?.WaterImpact(point,impact);session.Notify("落入湖中 · 水花与浮力会让火箭逐渐停稳");
        }
        public void Snapshot()
        {
            if(!live)return;
            model.position=body.position-origin;model.velocity=body.linearVelocity;model.peak=Mathf.Max(model.peak,model.position.y);
            session.CurrentReport?.Observe(model,(body.rotation*Vector3.up),body.angularVelocity,model.HasThrust);
        }
        void OnCollisionEnter(Collision contact){TryLand(contact);}
        void OnCollisionStay(Collision contact)
        {if(live&&model.elapsed>.5f)TryLand(contact);}
        void TryLand(Collision contact)
        {
            if(!live||settling||contact.contactCount==0||!RocketLandingContacts.IsSupport(contact.collider))return;
            var support=contact.GetContact(0);for(int i=1;i<contact.contactCount;i++)if(contact.GetContact(i).normal.y>support.normal.y)support=contact.GetContact(i);
            if(support.normal.y>.2f)supportImpact=Mathf.Max(supportImpact,contact.relativeVelocity.magnitude);
            if(model.elapsed<.25f)return;
            bool returning=support.normal.y>.2f&&(model.velocity.y<-.15f||model.peak<.4f&&model.elapsed>.65f);
            bool supportedRest=support.normal.y>.2f&&model.elapsed>.65f&&!model.HasThrust&&!model.HasPendingPropulsion&&body.linearVelocity.y<=.15f;
            if(returning||supportedRest)
                BeginGroundContact(contact.relativeVelocity.magnitude,support.point);
        }
        void BeginGroundContact(float impact,Vector3 point)
        {
            if(!session.heightWorkshop){EndFlight(true,model.peak<.4f?"LOW THRUST":null,impact,point);return;}
            settling=true;contactAt=model.elapsed;firstImpact=impact;contactLocation=point;model.StopThrustAtContact();
            session.MaterialContact(session.parts.FindAll(p=>p&&p.attached&&!p.flightDetached),firstImpact,contactLocation,false,model.elapsed);
            body.linearDamping=.025f;body.angularDamping=.12f;session.CurrentReport?.events.Add(new FlightEvent{kind="GROUND_CONTACT",time=model.elapsed,height=model.position.y});
            session.feedback?.Flight?.Beat("LANDED",contactLocation,firstImpact);
        }
        void EndFlight(bool landed,string reason,float impactSpeed,Vector3? contactPoint=null)
        {
            if(landed&&PendingMaterialBodies&&model.elapsed<90)return;
            if(!live)return;Snapshot();live=false;
            var report=session.CurrentReport;
            if(report!=null){report.landed=landed;report.landingSpeed=impactSpeed;report.events.Add(new FlightEvent{
                kind=landed?"LANDED":"INTERRUPTED",time=model.elapsed,height=model.position.y});}
            model.CompleteFlight(reason);
            if(landed&&!settling)session.feedback?.Flight?.Beat("LANDED",contactPoint??body.position,impactSpeed);
        }
        public void Stop()
        {
            RestorePadCollisions();
            live=settling=waterContact=false;if(session)foreach(var part in session.parts)if(part)part.GetComponentInChildren<HeightRecoveryVisual>(true)?.SetInflation(0);
            if(roundedShell)roundedShell.enabled=false;if(buildShell)buildShell.enabled=true;
            foreach(var debris in ignoredDebris)if(debris&&body)
                foreach(var collider in body.GetComponentsInChildren<Collider>())if(collider)Physics.IgnoreCollision(debris,collider,false);
            ignoredDebris.Clear();shells.Clear();foreach(var group in moduleDebris)if(group){foreach(var part in session.parts)if(part&&part.transform.IsChildOf(group.transform))part.transform.SetParent(session.transform,true);Destroy(group);}moduleDebris.Clear();
            foreach(var tracker in materialReturns)if(tracker)Destroy(tracker);materialReturns.Clear();
            if(compound){Destroy(compound);compound=null;}if(!body)body=GetComponent<Rigidbody>();
            if(!body.isKinematic){body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;body.isKinematic=true;body.useGravity=false;
        }
    }
}
