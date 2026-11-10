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
        {public PropulsionUnitSpec definition;public readonly RocketGasReservoir tank=new RocketGasReservoir();public float water=>tank.WaterLitres;public float pressure=>tank.GaugePressure;public float lastForce;public bool started,removed,gasStarted;}
        readonly List<Unit> rootGroup=new List<Unit>();readonly RocketGasReservoir sharedReservoir=new RocketGasReservoir();
        Unit[] units;float removedDryMass;Vector3 removedMoment;
        readonly HashSet<string> removedParts=new HashSet<string>();
        public readonly List<FlightEvent> AutomaticEvents=new List<FlightEvent>();
        public bool HasPendingPropulsion=>!propulsionStopped&&HasUnits&&units.Any(u=>!u.removed&&!u.started&&!u.definition.feedsRoot&&u.definition.startDelay>elapsed&&u.pressure>0);
        public bool HasUnits=>units!=null&&units.Length>0;
        public IEnumerable<(Vector3 position,float pressure)> ActiveJets=>HasUnits?units.Where(u=>!u.removed&&u.lastForce>.001f&&u.water>.0001f).Select(u=>(u.definition.position,u.pressure)):Enumerable.Empty<(Vector3,float)>();
        public float UnitFill(string id)
        {var u=units?.FirstOrDefault(u=>u.definition.id==id);return u==null?0:Mathf.Clamp01(u.water/Mathf.Max(.01f,u.definition.capacity));}
        public float UnitLiquidMass(string id)
        {var u=units?.FirstOrDefault(u=>u.definition.id==id);return u==null?0:u.water*density;}
        public Vector3 LastLocalTorque {get;private set;}
        public Vector3 LiquidMoment=>HasUnits?units.Where(u=>!u.removed).Aggregate(Vector3.zero,(v,u)=>v+(u.definition.liquidCenter+Vector3.up*u.definition.height*(-.4f+.4f*u.water/Mathf.Max(.01f,u.definition.capacity)))*u.water*density):Vector3.zero;
        public Vector3 GasMoment=>HasUnits?units.Where(u=>!u.removed).Aggregate(Vector3.zero,(v,u)=>v+(u.definition.liquidCenter+Vector3.up*u.definition.height*.4f*u.water/Mathf.Max(.001f,u.definition.capacity))*u.tank.GasMass):Vector3.zero;
        public Vector3 DryMoment=>spec.dryMoment-removedMoment;
        float UnitMass=>Mathf.Max(.04f,spec.dryMass-removedDryMass+units.Where(u=>!u.removed).Sum(u=>u.water*density+u.tank.GasMass));
        float UnitPressure=>units.Where(u=>!u.removed).Select(u=>u.pressure).DefaultIfEmpty(0).Max();
        void InitializeUnits(RocketSpec snapshot)
        {
            if(snapshot.units==null||snapshot.units.Length==0)return;
            if(spec.baseDrag<=0)spec.baseDrag=snapshot.drag;
            sharedReservoir.SelectGas(snapshot.gasId);
            units=snapshot.units.Select(d=>{var unit=new Unit{definition=d};unit.tank.Initialize(d.capacity,snapshot.fill,snapshot.pressure,snapshot.gasId);return unit;}).ToArray();
            water=units.Sum(u=>u.water);velocity=Vector3.up*snapshot.launchImpulse/UnitMass;
        }
        Vector3 UnitForces(float dt,Vector3 currentVelocity,Vector3 up)
        {
            elapsed+=dt;float thrust=0;WaterThrust=GasThrust=0;LastLocalTorque=Vector3.zero;
            var center=(DryMoment+LiquidMoment+GasMoment+WeatherMoment)/CurrentMass;
            foreach(var u in units)
            {
                var d=u.definition;u.lastForce=0;if(u.removed||propulsionStopped)continue;
                if(d.detachId!=null&&elapsed>=.06f&&LaunchPressure>d.strength*1.23f){DetachUnit(u,"TANK_BURST");continue;}
                if(d.detachId!=null&&d.separationTime>=0&&elapsed>=d.separationTime){DetachUnit(u,"AUTO_SEPARATED");continue;}
                if(elapsed<d.startDelay)continue;
                if(!u.started){u.started=true;if(d.startDelay>0)AutomaticEvents.Add(new FlightEvent{kind="STAGE_STARTED",partId=d.id,time=elapsed,height=position.y});}
                if(d.feedsRoot)continue;
                float force=0;
                RocketGasReservoir active=u.tank;
                if(d.id=="root")
                {
                    rootGroup.Clear();foreach(var candidate in units)if(!candidate.removed&&(candidate.definition.id=="root"||candidate.definition.feedsRoot))rootGroup.Add(candidate);
                    float capacity=0,liquid=0,mass=0,heat=0;
                    foreach(var member in rootGroup){capacity+=member.definition.capacity;liquid+=member.water;mass+=member.tank.GasMass;heat+=member.tank.GasMass*member.tank.Temperature;}
                    sharedReservoir.SetState(capacity,liquid,mass,mass>0?heat/mass:RocketGasReservoir.InitialTemperature);active=sharedReservoir;
                }
                float beforeWater=active.WaterLitres;
                force=active.Advance(dt,d.nozzleArea,density,efficiency);
                if(d.id=="root")
                {
                    foreach(var member in rootGroup)
                    {
                        float liquid=beforeWater>0?active.WaterLitres*member.water/beforeWater:0;
                        float airVolume=member.definition.capacity-liquid;
                        member.tank.SetState(member.definition.capacity,liquid,active.GasMass*airVolume/Mathf.Max(.001f,active.CapacityLitres-active.WaterLitres),active.Temperature);
                    }
                }
                if(active.GasForce>.001f&&!u.gasStarted){u.gasStarted=true;AutomaticEvents.Add(new FlightEvent{kind="GAS_DISCHARGE_STARTED",partId=d.id,time=elapsed,height=position.y});}
                if(d.detachId!=null&&force>d.connectionLoad*WeatherConnectionStrength){DetachUnit(u,"CONNECTION_FAILED");continue;}
                u.lastForce=force;thrust+=force;WaterThrust+=active.WaterForce;GasThrust+=active.GasForce;LastLocalTorque+=Vector3.Cross(d.position-center,Vector3.up*force);
            }
            foreach(var storage in units.Where(u=>!u.removed&&u.definition.feedsRoot))
            {
                var d=storage.definition;float carried=d.detachedDryMass+units.Where(u=>!u.removed&&(d.detachNodeIds??Array.Empty<string>()).Contains(u.definition.id)).Sum(u=>u.water)*density;
                if(carried*thrust/Mathf.Max(.04f,CurrentMass)>d.connectionLoad*WeatherConnectionStrength)DetachUnit(storage,"CONNECTION_FAILED");
            }
            foreach(var part in spec.flightParts??Array.Empty<FlightPartMass>())
                if(!propulsionStopped&&part.ability==ModuleAbility.Balloon&&!removedParts.Contains(part.id)&&elapsed<part.duration)
                {float force=part.thrust*Mathf.Clamp01(1-elapsed/Mathf.Max(.01f,part.duration));thrust+=force;LastLocalTorque+=Vector3.Cross(part.position-center,Vector3.up*force);}
            water=units.Where(u=>!u.removed).Sum(u=>u.water);pressure=UnitPressure;HasThrust=thrust>.001f;
            tilt=currentVelocity.sqrMagnitude>.0001f?Vector3.Cross(up,currentVelocity.normalized).magnitude:0;
            var drag=currentVelocity.sqrMagnitude>.0001f?-currentVelocity.normalized*(.00045f*(WeatherDensity/1.225f)*StructuralDrag(spec.baseDrag,spec.flightParts,removedParts)*currentVelocity.sqrMagnitude*(1+tilt*2)):Vector3.zero;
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
