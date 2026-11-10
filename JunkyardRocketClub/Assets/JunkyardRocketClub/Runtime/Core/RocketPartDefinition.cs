using System;
using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    public enum PartKind { Bottle, Nose, Fin, Nozzle, Tape, Weight, Connector, Utility }
    public enum ModuleAbility { None, Serial, Parallel, Separation, Spring, Balloon, FinExtension, Fairing, DelayValve, Recovery, ImpactProtection }
    public enum SessionPhase { Build, Mounted, Pumping, Countdown, Flying, Result }

    [CreateAssetMenu(menuName = "Junkyard Rocket Club/Part")]
    public sealed class RocketPartDefinition : ScriptableObject
    {
        public string id;
        public string title;
        public ModuleAbility ability;
        public float impulse,auxiliaryThrust,auxiliaryDuration,connectionLoad=10000;
        public float finExtension,dragMultiplier=1,flowMultiplier=1;
        public float recoveryCdArea,recoveryInflation=1;
        public bool consumable;public float impactAbsorption;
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
        public string gasId;
        public RocketWeatherSnapshot weather;public FlightWeatherPart[] weatherParts;
        public float dryMass, capacityLitres, fill, pressure, drag, stability, strength, nozzleArea,finStrength;
        public float liquidDensity,flowEfficiency;
        public float motorThrust,motorDuration,motorFuelMass;
        public int finCount;
        public bool hasNozzle;
        public PropulsionUnitSpec[] units;
        public Vector3 dryMoment;
        public float launchImpulse,auxiliaryThrust,auxiliaryDuration,baseDrag;
        public FlightPartMass[] flightParts;
        public RecoveryDeviceSpec recovery;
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
        readonly float density,efficiency;
        readonly RocketGasReservoir reservoir=new RocketGasReservoir();
        bool propulsionStopped,singleGasStarted;
        public float WaterThrust {get;private set;}
        public float GasThrust {get;private set;}
        public float StoredGasMass=>HasUnits?units.Where(u=>!u.removed).Sum(u=>u.tank.GasMass):reservoir.GasMass;
        public float GasTemperature=>HasUnits?units.Where(u=>!u.removed).Select(u=>u.tank.Temperature).DefaultIfEmpty(RocketGasReservoir.InitialTemperature).Average():reservoir.Temperature;
        float asymmetry;
        public bool HasThrust {get;private set;}
        public RocketSpec CurrentSpec=>spec;
        public float LaunchPressure {get;private set;}

        public RocketFlight(RocketSpec snapshot)
        {
            spec = snapshot;density=snapshot.liquidDensity>0?snapshot.liquidDensity:1;efficiency=snapshot.flowEfficiency>0?snapshot.flowEfficiency:1;
            water = snapshot.capacityLitres * snapshot.fill;
            reservoir.Initialize(snapshot.capacityLitres,snapshot.fill,snapshot.pressure,snapshot.gasId);
            pressure = snapshot.pressure;
            LaunchPressure=snapshot.pressure;
            asymmetry = Mathf.Max(0f, .7f - snapshot.stability);
            if (!snapshot.hasNozzle) { failure = "MISSING NOZZLE"; finished = true; }
            InitializeUnits(snapshot);InitializeWeather();
            if (snapshot.pressure > snapshot.strength * 1.23f)
            { failure = "BOTTLE BURST"; finished = true; }
        }

        public float RemainingPressure=>HasUnits?UnitPressure:reservoir.GaugePressure;
        public float CurrentMass=>WeatherMass+(HasUnits?UnitMass:Mathf.Max(.04f,spec.dryMass+water*density+reservoir.GasMass+spec.motorFuelMass*Mathf.Clamp01(1-elapsed/Mathf.Max(.01f,spec.motorDuration))));
        // Shared water/air model supplies Newtons to PhysX at FixedUpdate.
        public Vector3 PropulsionForces(float dt,Vector3 currentVelocity,Vector3? orientation=null)
        {
            if(finished||dt<=0)return Vector3.zero;
            UpdateWeatherLoad();WeatherHeat(dt);
            if(HasUnits)return UnitForces(dt,currentVelocity,orientation??Vector3.up)+RecoveryForces(dt,currentVelocity);
            elapsed += dt;
            float thrust=0;WaterThrust=GasThrust=0;
            if(!propulsionStopped)
            {
                if(spec.motorDuration>0){thrust=elapsed<=spec.motorDuration?spec.motorThrust:0;pressure=0;}
                else
                {
                    thrust=reservoir.Advance(dt,spec.hasNozzle?spec.nozzleArea:0,density,efficiency);
                    water=reservoir.WaterLitres;pressure=reservoir.GaugePressure;
                    WaterThrust=reservoir.WaterForce;GasThrust=reservoir.GasForce;
                    if(GasThrust>.001f&&!singleGasStarted){singleGasStarted=true;AutomaticEvents.Add(new FlightEvent{kind="GAS_DISCHARGE_STARTED",partId="root",time=elapsed,height=position.y});}
                }
            }
            tilt = asymmetry * Mathf.Clamp(elapsed * .35f, 0f, 1f);
            var direction = new Vector3(Mathf.Sin(elapsed * 3f) * tilt, 1f - tilt * .5f, tilt * .3f).normalized;
            var speed = currentVelocity.magnitude;
                var dragForce = speed > .001f ? -currentVelocity.normalized * (.00045f * (WeatherDensity/1.225f) * spec.drag * speed * speed * (1f + tilt * 3f)) : Vector3.zero;
            HasThrust=thrust>.001f;
            return (orientation??direction)*thrust+dragForce+RecoveryForces(dt,currentVelocity);
        }
        public void UpdateAssembly(RocketSpec value)
        {if(HasUnits){spec.stability=value.stability;spec.finCount=value.finCount;spec.drag=value.drag;spec.baseDrag=value.baseDrag;}else {value.weather=spec.weather;value.weatherParts=spec.weatherParts;spec=value;}asymmetry=Mathf.Max(0,.7f-spec.stability);}
        public void StopThrustAtContact(){propulsionStopped=true;HasThrust=false;WaterThrust=GasThrust=0;}
        public void CompleteFlight(string reason)
        {StopThrustAtContact();finished=true;failure=reason;}

        public void Step(float dt)
        {
            if(finished||dt<=0)return;
            float massBefore=CurrentMass;var forces=PropulsionForces(dt,HasWeather?velocity-WeatherWind(position,elapsed):velocity);
            velocity+=(forces/massBefore+Vector3.down*9.81f)*dt;
            position+=velocity*dt;
            peak = Mathf.Max(peak, position.y);
            if (elapsed > .5f && position.y < .05f && peak < .4f)
            { failure = "LOW THRUST"; finished = true; }
            else if (elapsed > .5f && velocity.y <= 0f && peak > .4f && !HasPendingPropulsion && !HasThrust)
            {
                finished = true;
                failure = null; // Deterministic scan stops at apogee; it is not a live landing report.
            }
            if (elapsed > 60f) finished = true;
        }
    }
}
