using UnityEngine;
namespace JunkyardRocketClub
{
    // SI thermodynamics inside the reservoir; the UI retains fictional pressure units.
    // Water expansion is polytropic; dry-gas discharge is adiabatic through a
    // converging orifice, including choked flow and nozzle pressure thrust.
    public sealed class RocketGasReservoir
    {
        public const float Ambient=101325,PressureUnit=8000,AirR=287.05f,Gamma=1.4f,InitialTemperature=293.15f,WaterExponent=1.25f;
        const float Cd=.68f,MinimumDelta=20,MaxStep=1f/1440;
        public float CapacityLitres {get;private set;}
        public float WaterLitres {get;private set;}
        public float GasMass {get;private set;}
        public float Temperature {get;private set;}
        RocketGasDefinition gas=RocketGasDefinition.Air;
        public string GasId=>gas.id;
        public void SelectGas(string id){gas=RocketGasDefinition.Get(id);}
        public float AbsolutePressure=>GasMass*gas.gasConstant*Temperature/Mathf.Max(.000001f,(CapacityLitres-WaterLitres)*.001f);
        public float GaugePressure=>Mathf.Max(0,(AbsolutePressure-Ambient)/PressureUnit);
        public float WaterForce {get;private set;}
        public float GasForce {get;private set;}
        public static float StoredGasMass(float capacity,float fill,float pressure,string gasId="air")=>(Ambient+Mathf.Max(0,pressure)*PressureUnit)*
            Mathf.Max(.001f,capacity*(1-Mathf.Clamp01(fill)))*.001f/(RocketGasDefinition.Get(gasId).gasConstant*InitialTemperature);
        public void Initialize(float capacity,float fill,float pressure,string gasId="air")
        {SelectGas(gasId);fill=Mathf.Clamp(fill,0,.95f);SetState(capacity,capacity*fill,StoredGasMass(capacity,fill,pressure,gasId),InitialTemperature);}
        public void SetState(float capacity,float water,float mass,float temperature)
        {CapacityLitres=Mathf.Max(.001f,capacity);WaterLitres=Mathf.Clamp(water,0,CapacityLitres-.001f);GasMass=Mathf.Max(0,mass);Temperature=Mathf.Max(1,temperature);}
        public void ExchangeHeat(float ambientKelvin,float seconds,float thermalSeconds)
        {if(seconds>0)Temperature=Mathf.Lerp(Temperature,ambientKelvin,1-Mathf.Exp(-seconds/thermalSeconds));}
        public float Advance(float seconds,float nozzleArea,float liquidDensity,float flowEfficiency=1)
        {
            WaterForce=GasForce=0;if(seconds<=0||nozzleArea<=0)return 0;
            int count=Mathf.Max(1,Mathf.CeilToInt(seconds/MaxStep));float dt=seconds/count;
            float waterImpulse=0,gasImpulse=0,rho=1000*Mathf.Max(.01f,liquidDensity);
            for(int i=0;i<count;i++)
            {
                float p=AbsolutePressure,delta=p-Ambient;if(delta<=MinimumDelta)break;
                if(WaterLitres>.000001f)
                {
                    float velocity=Mathf.Sqrt(2*delta/rho),airBefore=(CapacityLitres-WaterLitres)*.001f;
                    float expelled=Mathf.Min(WaterLitres*.001f,Cd*Mathf.Max(0,flowEfficiency)*nozzleArea*velocity*dt);
                    float equilibriumAir=airBefore*Mathf.Pow(p/Ambient,1/WaterExponent);
                    expelled=Mathf.Min(expelled,Mathf.Max(0,equilibriumAir-airBefore));
                    waterImpulse+=expelled*rho*velocity;WaterLitres=Mathf.Max(0,WaterLitres-expelled*1000);
                    float ratio=airBefore/Mathf.Max(.000001f,(CapacityLitres-WaterLitres)*.001f);
                    Temperature*=Mathf.Pow(ratio,WaterExponent-1);
                }
                else
                {
                    float heatRatio=gas.gamma,r=gas.gasConstant;
                    float ratio=Ambient/p,critical=Mathf.Pow(2/(heatRatio+1),heatRatio/(heatRatio-1));
                    float mdot,velocity,exitPressure;
                    if(ratio<=critical)
                    {
                        mdot=Cd*nozzleArea*p/Mathf.Sqrt(r*Temperature)*Mathf.Sqrt(heatRatio)*Mathf.Pow(2/(heatRatio+1),(heatRatio+1)/(2*(heatRatio-1)));
                        float exitTemperature=Temperature*2/(heatRatio+1);velocity=Mathf.Sqrt(heatRatio*r*exitTemperature);exitPressure=p*critical;
                    }
                    else
                    {
                        mdot=Cd*nozzleArea*p/Mathf.Sqrt(r*Temperature)*Mathf.Sqrt(Mathf.Max(0,2*heatRatio/(heatRatio-1)*(Mathf.Pow(ratio,2/heatRatio)-Mathf.Pow(ratio,(heatRatio+1)/heatRatio))));
                        velocity=Mathf.Sqrt(Mathf.Max(0,2*heatRatio/(heatRatio-1)*r*Temperature*(1-Mathf.Pow(ratio,(heatRatio-1)/heatRatio))));exitPressure=Ambient;
                    }
                    // Limit the last step to ambient equilibrium: no negative pressure or mass.
                    float minimumMass=GasMass*Mathf.Pow(ratio,1/heatRatio),expelled=Mathf.Min(mdot*dt,Mathf.Max(0,GasMass-minimumMass));
                    float fraction=mdot>0?expelled/(mdot*dt):0;
                    gasImpulse+=expelled*velocity+Cd*nozzleArea*Mathf.Max(0,exitPressure-Ambient)*dt*fraction;
                    float massRatio=GasMass>0?(GasMass-expelled)/GasMass:1;GasMass-=expelled;Temperature*=Mathf.Pow(massRatio,heatRatio-1);
                }
            }
            WaterForce=waterImpulse/seconds;GasForce=gasImpulse/seconds;return WaterForce+GasForce;
        }
    }
}
