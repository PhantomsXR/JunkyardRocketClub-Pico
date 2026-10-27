using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    public enum PartKind { Bottle, Nose, Fin, Nozzle, Tape, Weight, Connector, Utility }
    public enum ModuleAbility { None, Serial, Parallel, Separation, Spring, Balloon }
    public enum SessionPhase { Build, Mounted, Pumping, Countdown, Flying, Result }

    [CreateAssetMenu(menuName = "Junkyard Rocket Club/Part")]
    public sealed class RocketPartDefinition : ScriptableObject
    {
        public string id;
        public string title;
        public ModuleAbility ability;
        public float impulse,auxiliaryThrust,auxiliaryDuration,connectionLoad=10000;
        public string description;
        public PartKind kind;
        public string model;
        public GameObject visualPrefab;
        public Texture2D previewImage;
        public Color color = Color.white;
        public float mass = .02f;
        public float capacity = .5f;
        public float drag = .4f;
        public float strength = 80f;
        public float finArea = .01f;
        public float nozzleArea = .00007f;
        public float height = .36f;
        public int price;
        public int buildCost;
        public int unlockGoal;
        public bool starter;
        public Vector3 visualScale=Vector3.one;
    }

    [Serializable]
    public struct RocketSpec
    {
        public float dryMass, capacityLitres, fill, pressure, drag, stability, strength, nozzleArea,finStrength;
        public float liquidDensity,flowEfficiency;
        public float motorThrust,motorDuration,motorFuelMass;
        public int finCount;
        public bool hasNozzle;
        public PropulsionUnitSpec[] units;
        public Vector3 dryMoment;
        public float launchImpulse,auxiliaryThrust,auxiliaryDuration,baseDrag;
        public FlightPartMass[] flightParts;
    }

    /// <summary>Water/air force model shared by live PhysX flight and deterministic design checks.</summary>
    public sealed partial class RocketFlight
    {
        public Vector3 position, velocity;
        public float peak, water, pressure, elapsed, tilt;
        public bool finished;
        public string failure;
        public bool shedding;
        RocketSpec spec;
        readonly float initialAir, gasPressure,density,efficiency;
        float asymmetry;
        public bool HasThrust {get;private set;}
        public RocketSpec CurrentSpec=>spec;
        public float LaunchPressure {get;private set;}
        float airTime;

        public RocketFlight(RocketSpec snapshot)
        {
            spec = snapshot;density=snapshot.liquidDensity>0?snapshot.liquidDensity:1;efficiency=snapshot.flowEfficiency>0?snapshot.flowEfficiency:1;
            water = snapshot.capacityLitres * snapshot.fill;
            initialAir = Mathf.Max(.04f, snapshot.capacityLitres - water);
            // Game pressure units are converted internally; no real-world construction UI.
            gasPressure = 101325f + snapshot.pressure * 8000f;
            pressure = snapshot.pressure;
            LaunchPressure=snapshot.pressure;
            asymmetry = Mathf.Max(0f, .7f - snapshot.stability);
            if (!snapshot.hasNozzle) { failure = "MISSING NOZZLE"; finished = true; }
            InitializeUnits(snapshot);
            if (snapshot.pressure > snapshot.strength * 1.23f)
            { failure = "BOTTLE BURST"; finished = true; }
        }

        public float RemainingPressure=>HasUnits?UnitPressure:water>0?pressure:pressure*Mathf.Clamp01(1-airTime/.3f);
        public float CurrentMass=>HasUnits?UnitMass:Mathf.Max(.04f,spec.dryMass+water*density+spec.motorFuelMass*Mathf.Clamp01(1-elapsed/Mathf.Max(.01f,spec.motorDuration)));
        // Shared water/air model supplies Newtons to PhysX at FixedUpdate.
        public Vector3 PropulsionForces(float dt,Vector3 currentVelocity,Vector3? orientation=null)
        {
            if(finished||dt<=0)return Vector3.zero;
            if(HasUnits)return UnitForces(dt,currentVelocity,orientation??Vector3.up);
            elapsed += dt;
            var mass = Mathf.Max(.04f, spec.dryMass + water*density);
            float thrust = 0f;
            if(spec.motorDuration>0)
            {thrust=elapsed<=spec.motorDuration?spec.motorThrust:0;pressure=0;}
            else if (water > 0f)
            {
                var air = Mathf.Max(.04f, spec.capacityLitres - water);
                var delta = Mathf.Max(0f, gasPressure * Mathf.Pow(initialAir / air, 1.25f) - 101325f);
                pressure = delta / 8000f;
                var exhaust = Mathf.Sqrt(2f * delta / (1000f*density));
                var flow = .68f * efficiency * spec.nozzleArea * exhaust * 1000f;
                var expelled = Mathf.Min(water, flow * dt);
                thrust = expelled*density / dt * exhaust;
                water -= expelled;
            }
            else if (airTime < .3f)
            {
                airTime += dt;
                thrust = Mathf.Max(0f, pressure) * .026f * (1f - airTime / .3f);
            }
            tilt = asymmetry * Mathf.Clamp(elapsed * .35f, 0f, 1f);
            var direction = new Vector3(Mathf.Sin(elapsed * 3f) * tilt, 1f - tilt * .5f, tilt * .3f).normalized;
            var speed = currentVelocity.magnitude;
                var dragForce = speed > .001f ? -currentVelocity.normalized * (.00045f * spec.drag * speed * speed * (1f + tilt * 3f)) : Vector3.zero;
            HasThrust=thrust>.001f;
            return (orientation??direction)*thrust+dragForce;
        }
        public void UpdateAssembly(RocketSpec value)
        {if(HasUnits){spec.stability=value.stability;spec.finCount=value.finCount;spec.drag=value.drag;spec.baseDrag=value.baseDrag;}else spec=value;asymmetry=Mathf.Max(0,.7f-spec.stability);}
        public void StopThrustAtContact(){HasThrust=false;}
        public void CompleteFlight(string reason)
        {finished=true;failure=reason;}

        public void Step(float dt)
        {
            if(finished||dt<=0)return;
            float massBefore=CurrentMass;var forces=PropulsionForces(dt,velocity);
            velocity+=(forces/massBefore+Vector3.down*9.81f)*dt;
            position+=velocity*dt;
            peak = Mathf.Max(peak, position.y);
            if (elapsed > .5f && position.y < .05f && peak < .4f)
            { failure = "LOW THRUST"; finished = true; }
            else if (elapsed > .5f && velocity.y <= 0f && peak > .4f && !HasPendingUnit)
            {
                finished = true;
                failure = null; // Deterministic scan stops at apogee; it is not a live landing report.
            }
            if (elapsed > 60f) finished = true;
        }
    }
}
