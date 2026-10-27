using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace JunkyardRocketClub
{
    [Serializable] public sealed class FlightPartMass
    {public string id;public float mass,drag,thrust,duration,noseMultiplier=1;public Vector3 position;public ModuleAbility ability;}
    public sealed partial class RocketFlight
    {
        sealed class Unit
        {public PropulsionUnitSpec definition;public float water,pressure,airTime,initialAir,lastForce;public bool started,removed;}
        Unit[] units;float removedDryMass;Vector3 removedMoment;
        readonly HashSet<string> removedParts=new HashSet<string>();
        public readonly List<FlightEvent> AutomaticEvents=new List<FlightEvent>();
        bool HasPendingUnit=>HasUnits&&units.Any(u=>!u.removed&&!u.started&&u.definition.startDelay>elapsed&&u.water>0);
        public bool HasUnits=>units!=null&&units.Length>0;
        public IEnumerable<(Vector3 position,float pressure)> ActiveJets=>HasUnits?units.Where(u=>!u.removed&&u.lastForce>.001f&&u.water>.0001f).Select(u=>(u.definition.position,u.pressure)):Enumerable.Empty<(Vector3,float)>();
        public float UnitFill(string id)
        {var u=units?.FirstOrDefault(u=>u.definition.id==id);return u==null?0:Mathf.Clamp01(u.water/Mathf.Max(.01f,u.definition.capacity));}
        public float UnitLiquidMass(string id)
        {var u=units?.FirstOrDefault(u=>u.definition.id==id);return u==null?0:u.water*density;}
        public Vector3 LastLocalTorque {get;private set;}
        public Vector3 LiquidMoment=>HasUnits?units.Where(u=>!u.removed).Aggregate(Vector3.zero,(v,u)=>v+(u.definition.liquidCenter+Vector3.up*u.definition.height*(-.4f+.4f*u.water/Mathf.Max(.01f,u.definition.capacity)))*u.water*density):Vector3.zero;
        public Vector3 DryMoment=>spec.dryMoment-removedMoment;
        float UnitMass=>Mathf.Max(.04f,spec.dryMass-removedDryMass+units.Where(u=>!u.removed).Sum(u=>u.water)*density);
        float UnitPressure=>units.Where(u=>!u.removed).Select(u=>u.water>0?u.pressure:u.pressure*Mathf.Clamp01(1-u.airTime/.3f)).DefaultIfEmpty(0).Max();
        void InitializeUnits(RocketSpec snapshot)
        {
            if(snapshot.units==null||snapshot.units.Length==0)return;
            if(spec.baseDrag<=0)spec.baseDrag=snapshot.drag;
            units=snapshot.units.Select(d=>new Unit{definition=d,water=d.capacity*snapshot.fill,pressure=snapshot.pressure,initialAir=Mathf.Max(.04f,d.capacity*(1-snapshot.fill))}).ToArray();
            water=units.Sum(u=>u.water);velocity=Vector3.up*snapshot.launchImpulse/UnitMass;
        }
        Vector3 UnitForces(float dt,Vector3 currentVelocity,Vector3 up)
        {
            elapsed+=dt;float thrust=0;LastLocalTorque=Vector3.zero;
            var center=(DryMoment+LiquidMoment)/CurrentMass;
            foreach(var u in units)
            {
                var d=u.definition;u.lastForce=0;if(u.removed)continue;
                if(d.detachId!=null&&elapsed>=.06f&&LaunchPressure>d.strength*1.23f){DetachUnit(u,"TANK_BURST");continue;}
                if(d.detachId!=null&&d.separationTime>=0&&elapsed>=d.separationTime){DetachUnit(u,"AUTO_SEPARATED");continue;}
                if(elapsed<d.startDelay)continue;
                if(!u.started){u.started=true;if(d.startDelay>0)AutomaticEvents.Add(new FlightEvent{kind="STAGE_STARTED",partId=d.id,time=elapsed,height=position.y});}
                if(d.feedsRoot)continue;
                float force=0;
                var group=d.id=="root"?units.Where(x=>!x.removed&&(x.definition.id=="root"||x.definition.feedsRoot)).ToArray():new[]{u};
                float groupWater=group.Sum(x=>x.water),capacity=group.Sum(x=>x.definition.capacity),initial=group.Sum(x=>x.initialAir);
                if(groupWater>0&&d.nozzleArea>0)
                {
                    float air=Mathf.Max(.04f,capacity-groupWater);
                    float gas=101325+LaunchPressure*8000;
                    float delta=Mathf.Max(0,gas*Mathf.Pow(initial/air,1.25f)-101325);
                    float exhaust=Mathf.Sqrt(2*delta/(1000*density));
                    float flow=.68f*efficiency*d.nozzleArea*exhaust*1000;
                    float expelled=Mathf.Min(groupWater,flow*dt);force=expelled*density/dt*exhaust;
                    foreach(var storage in group){storage.pressure=delta/8000;storage.water=Mathf.Max(0,storage.water-expelled*storage.water/groupWater);}
                }
                else if(groupWater<=.0001f&&u.airTime<.3f)
                {u.airTime+=dt;foreach(var storage in group)storage.airTime=u.airTime;force=Mathf.Max(0,u.pressure)*.026f*Mathf.Clamp01(1-u.airTime/.3f);}
                if(d.detachId!=null&&force>d.connectionLoad){DetachUnit(u,"CONNECTION_FAILED");continue;}
                u.lastForce=force;thrust+=force;LastLocalTorque+=Vector3.Cross(d.position-center,Vector3.up*force);
            }
            foreach(var storage in units.Where(u=>!u.removed&&u.definition.feedsRoot))
            {
                var d=storage.definition;float carried=d.detachedDryMass+units.Where(u=>!u.removed&&(d.detachNodeIds??Array.Empty<string>()).Contains(u.definition.id)).Sum(u=>u.water)*density;
                if(carried*thrust/Mathf.Max(.04f,CurrentMass)>d.connectionLoad)DetachUnit(storage,"CONNECTION_FAILED");
            }
            foreach(var part in spec.flightParts??Array.Empty<FlightPartMass>())
                if(part.ability==ModuleAbility.Balloon&&!removedParts.Contains(part.id)&&elapsed<part.duration)
                {float force=part.thrust*Mathf.Clamp01(1-elapsed/Mathf.Max(.01f,part.duration));thrust+=force;LastLocalTorque+=Vector3.Cross(part.position-center,Vector3.up*force);}
            water=units.Where(u=>!u.removed).Sum(u=>u.water);pressure=UnitPressure;HasThrust=thrust>.001f;
            tilt=currentVelocity.sqrMagnitude>.0001f?Vector3.Cross(up,currentVelocity.normalized).magnitude:0;
            var drag=currentVelocity.sqrMagnitude>.0001f?-currentVelocity.normalized*(.00045f*StructuralDrag(spec.baseDrag,spec.flightParts,removedParts)*currentVelocity.sqrMagnitude*(1+tilt*2)):Vector3.zero;
            return up*thrust+drag;
        }
        public static float StructuralDrag(float baseline,FlightPartMass[] parts,HashSet<string> removed=null)
        {
            float body=baseline,nose=1,balloon=0;
            foreach(var p in parts??Array.Empty<FlightPartMass>())
            {
                if(removed?.Contains(p.id)==true)continue;
                if(p.ability==ModuleAbility.Balloon)balloon+=p.drag;else body+=p.drag;
                if(p.noseMultiplier>0)nose*=p.noseMultiplier;
            }
            return Mathf.Max(.08f,body*nose+balloon);
        }
        void DetachUnit(Unit unit,string reason)
        {
            var d=unit.definition;var ids=d.detachNodeIds??new[]{d.id};float before=CurrentMass;float lost=units.Where(u=>!u.removed&&ids.Contains(u.definition.id)).Sum(u=>u.water);
            foreach(var u in units)if(ids.Contains(u.definition.id))u.removed=true;
            foreach(var p in spec.flightParts??Array.Empty<FlightPartMass>())if(ids.Contains(p.id)&&removedParts.Add(p.id))
            {removedDryMass+=p.mass;removedMoment+=p.position*p.mass;}
            AutomaticEvents.Add(new FlightEvent{kind=reason,partId=d.detachId,time=elapsed,height=position.y,massBefore=before,massAfter=CurrentMass,liquidDiscarded=lost});
        }
        public void RemoveDryMass(float mass,Vector3 localPosition,string partId=null)
        {if(!string.IsNullOrEmpty(partId))removedParts.Add(partId);spec.dryMass=Mathf.Max(.02f,spec.dryMass-mass);spec.dryMoment-=localPosition*mass;}
    }
}
