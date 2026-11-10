using System;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    public enum RocketWeatherKind { Clear, Rain, Snow, Typhoon }
    // Values describe the full-size physics world. Presentation scales only the weather artwork.
    [Serializable] public sealed class RocketWeatherSnapshot
    {
        public const int ModelVersion=1;
        public int version=ModelVersion,seed;
        public RocketWeatherKind kind;
        public float temperature=293.15f,airPressure=101325,meanWind,gust,period=4,direction;
        public float precipitation,paperAbsorption,paperStrength=1,tapeStrength=1,snowLoad,exposure=2,thermalSeconds=24;
        public float AirDensity=>kind==RocketWeatherKind.Clear?1.225f:airPressure/(287.05f*temperature);
        public string Hash=>HeightMatchRules.Hash(JsonUtility.ToJson(this));
        public RocketWeatherSnapshot Copy()=>JsonUtility.FromJson<RocketWeatherSnapshot>(JsonUtility.ToJson(this));
        public bool Valid=>version==ModelVersion&&Enum.IsDefined(typeof(RocketWeatherKind),kind)&&Range(temperature,250,315)&&Range(airPressure,95000,105000)&&Range(meanWind,0,18)&&Range(gust,0,12)&&Range(period,1,20)&&Range(direction,0,360)&&Range(precipitation,0,1)&&Range(paperAbsorption,0,1)&&Range(paperStrength,.3f,1)&&Range(tapeStrength,.4f,1)&&Range(snowLoad,0,.4f)&&Range(exposure,0,10)&&Range(thermalSeconds,8,120);
        static bool Range(float x,float a,float b)=>float.IsFinite(x)&&x>=a&&x<=b;
        public static bool Matches(RocketWeatherSnapshot weather,string hash)=>weather==null?string.IsNullOrEmpty(hash):weather.Valid&&weather.Hash==hash;
        public Vector3 Wind(Vector3 coursePosition,float flightSeconds)
        {
            float phase=(seed&65535)*(.0001f),t=flightSeconds/period*Mathf.PI*2;
            float gusting=Mathf.Sin(t+phase)*.65f+Mathf.Sin(t*2.17f+phase*1.7f+coursePosition.y*.011f)*.35f;
            float yaw=(direction+gusting*12)*Mathf.Deg2Rad;
            float speed=Mathf.Max(0,meanWind+gust*gusting);
            return new Vector3(Mathf.Sin(yaw)*speed,0,Mathf.Cos(yaw)*speed);
        }
    }
    [CreateAssetMenu(menuName="Junkyard Rocket Club/Weather profiles")]
    public sealed class RocketWeatherLibrary:ScriptableObject
    {
        public const string Resource="XRLaunchPark/WeatherProfiles";
        public RocketWeatherSnapshot[] presets=Defaults();
        // Relative weights are normalized at the existing flight/round boundary.
        [Min(0)] public int clearWeight=60,rainWeight=25,snowWeight=10,typhoonWeight=5;
        public static RocketWeatherSnapshot[] Defaults()=>new[]{
            new RocketWeatherSnapshot{kind=RocketWeatherKind.Clear},
            new RocketWeatherSnapshot{kind=RocketWeatherKind.Rain,temperature=285.15f,meanWind=1.3f,gust=.8f,direction=70,precipitation=.65f,paperAbsorption=.38f,paperStrength=.68f,tapeStrength=.82f},
            new RocketWeatherSnapshot{kind=RocketWeatherKind.Snow,temperature=268.15f,meanWind=.8f,gust=.5f,direction=110,precipitation=.5f,snowLoad=.14f,thermalSeconds=18},
            new RocketWeatherSnapshot{kind=RocketWeatherKind.Typhoon,temperature=289.15f,airPressure=98500,meanWind=6.5f,gust=3.5f,period=2.8f,direction=80,precipitation=1,paperAbsorption=.55f,paperStrength=.52f,tapeStrength=.72f}};
        RocketWeatherSnapshot Find(RocketWeatherKind kind)
        {
            foreach(var preset in presets??Array.Empty<RocketWeatherSnapshot>())
                if(preset!=null&&preset.kind==kind&&preset.Valid)return preset;
            return null;
        }
        public RocketWeatherSnapshot Profile(RocketWeatherKind kind,int seed)
        {
            var result=(Find(kind)??new RocketWeatherSnapshot()).Copy();result.seed=seed;return result;
        }
        double Weight(RocketWeatherKind kind)=>Math.Max(0,kind switch
        {RocketWeatherKind.Clear=>clearWeight,RocketWeatherKind.Rain=>rainWeight,RocketWeatherKind.Snow=>snowWeight,_=>typhoonWeight});
        public RocketWeatherKind ChooseKind(int seed)
        {
            double total=0;for(int i=0;i<4;i++)if(Find((RocketWeatherKind)i)!=null)total+=Weight((RocketWeatherKind)i);
            if(total<=0)return RocketWeatherKind.Clear;
            // An independent, stable avalanche hash: never consume Unity's gameplay RNG.
            uint random;unchecked{random=(uint)seed+0x9e3779b9u;random=(random^(random>>16))*0x7feb352du;random=(random^(random>>15))*0x846ca68bu;random^=random>>16;}
            double ticket=(random+.5)/4294967296.0*total;
            for(int i=0;i<4;i++)
            {
                var kind=(RocketWeatherKind)i;if(Find(kind)==null)continue;
                ticket-=Weight(kind);if(ticket<0)return kind;
            }
            return RocketWeatherKind.Clear;
        }
        public RocketWeatherSnapshot Draw(int seed)=>Profile(ChooseKind(seed),seed);
        public string Signature=>HeightMatchRules.Hash("weather-weighted-v1/"+JsonUtility.ToJson(this));
    }
}
