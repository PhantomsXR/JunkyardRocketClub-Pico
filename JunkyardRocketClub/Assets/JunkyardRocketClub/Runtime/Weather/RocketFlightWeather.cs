using System;
using System.Collections.Generic;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class FlightWeatherPart
    {public string id;public Vector3 position;public float mass,area;public bool paper,tape;}
    public sealed partial class RocketFlight
    {
        public RocketWeatherSnapshot Weather=>spec.weather;
        public bool HasWeather=>Weather!=null&&Weather.kind!=RocketWeatherKind.Clear;
        public float WeatherMass {get;private set;}
        public Vector3 WeatherMoment {get;private set;}
        public float WeatherDensity=>HasWeather?Weather.AirDensity:1.225f;
        public float Wetness=>!HasWeather?0:Weather.precipitation*(1-Mathf.Exp(-(Weather.exposure+elapsed)/5));
        public float WeatherStrength(bool paper)=>!HasWeather?1:Mathf.Lerp(1,paper?Weather.paperStrength:Weather.tapeStrength,Wetness);
        public Vector3 WeatherWind(Vector3 coursePosition,float seconds)=>HasWeather?Weather.Wind(coursePosition,seconds):RocketPhysics.WindAt(coursePosition,seconds);
        public float WeatherConnectionStrength
        {get {foreach(var p in spec.weatherParts??Array.Empty<FlightWeatherPart>())if(p.tape)return WeatherStrength(false);return 1;}}
        readonly HashSet<string> weatherRemoved=new HashSet<string>();
        public void RemoveWeatherPart(string id){if(!string.IsNullOrEmpty(id))weatherRemoved.Add(id);UpdateWeatherLoad();}
        void UpdateWeatherLoad()
        {
            WeatherMass=0;WeatherMoment=Vector3.zero;if(!HasWeather)return;
            float snow=Weather.snowLoad*(1-Mathf.Exp(-(Weather.exposure+elapsed)/12));
            foreach(var part in spec.weatherParts??Array.Empty<FlightWeatherPart>())
            {
                if(weatherRemoved.Contains(part.id)||removedParts.Contains(part.id))continue;
                float mass=(part.paper?part.mass*Weather.paperAbsorption*Wetness:0)+part.area*snow;
                WeatherMass+=mass;WeatherMoment+=part.position*mass;
            }
        }
        void WeatherHeat(float seconds)
        {
            if(!HasWeather)return;
            if(HasUnits){foreach(var u in units)if(!u.removed)u.tank.ExchangeHeat(Weather.temperature,seconds,Weather.thermalSeconds);}
            else reservoir.ExchangeHeat(Weather.temperature,seconds,Weather.thermalSeconds);
        }
        void InitializeWeather()
        {
            if(spec.weather!=null&&!spec.weather.Valid)throw new ArgumentException("Invalid frozen weather");
            spec.weather=spec.weather?.Copy();UpdateWeatherLoad();if(!HasWeather)return;WeatherHeat(Weather.exposure);
            pressure=RemainingPressure;LaunchPressure=pressure;
            if(HasUnits&&spec.launchImpulse>0)velocity=Vector3.up*spec.launchImpulse/CurrentMass;
        }
    }
    public sealed partial class ClubProgress
    {
        public float BestForWeather(RocketWeatherSnapshot weather)
        {int kind=(int)(weather?.kind??RocketWeatherKind.Clear);return kind==0?data.best:data.weatherBest!=null&&data.weatherBest.Length>kind?data.weatherBest[kind]:0;}
        public void RecordWeather(FlightReport report)
        {
            if(report?.launchSpec.weather==null||report.launchSpec.weather.kind==RocketWeatherKind.Clear||report.supportFlight)return;
            int kind=(int)report.launchSpec.weather.kind;if(data.weatherBest==null||data.weatherBest.Length!=4)data.weatherBest=new float[4];
            float peak=float.IsFinite(report.peak)?Mathf.Max(0,report.peak):0;data.weatherBest[kind]=Mathf.Max(data.weatherBest[kind],peak);
        }
    }
    public sealed partial class WorkshopSession
    {
        public RocketWeatherSnapshot ActiveWeather {get;internal set;}
        internal RocketSpec WithWeather(RocketSpec value,RocketWeatherSnapshot frozen=null)
        {
            if(frozen==null&&((Tabletop&&Tabletop.FreeRoom&&Tabletop.FreeRoom.Active)||(heightWorkshop&&heightWorkshop.Rankings&&heightWorkshop.Rankings.Participating)))return value;
            value.weather=(frozen??ActiveWeather)?.Copy();if(value.weather==null||value.weather.kind==RocketWeatherKind.Clear)return value;
            var exposure=new List<FlightWeatherPart>();
            foreach(var part in parts)if(part&&part.attached&&!part.flightDetached)
            {
                var d=part.definition;float radius=WorkshopPolishedArt.BottleRadius(d);
                exposure.Add(new FlightWeatherPart{id=heightWorkshop?heightWorkshop.Build.PartId(part)??MaterialPartId(part):MaterialPartId(part),mass=d.mass,
                    position=part==bottle?Vector3.zero:part.MountPosition,paper=d.id=="F01"||d.id=="F02",area=d.kind==PartKind.Fin?d.finArea*.25f:d.kind==PartKind.Bottle?Mathf.PI*radius*radius:d.kind==PartKind.Nose?.003f:.0004f});
            }
            if(reinforced&&tape)exposure.Add(new FlightWeatherPart{id="weather-root-tape",mass=tape.mass,position=new Vector3(0,-.08f,0),area=.001f,tape=tape.id=="R01"||tape.id=="R03"});
            value.weatherParts=exposure.ToArray();return value;
        }
    }
}
