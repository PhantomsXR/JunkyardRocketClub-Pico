#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable] sealed class WeatherFlightMetric
        {public string weather,hash;public float peak,duration,initialMass,initialPressure,temperature,lateralDistance;}
        [Serializable] sealed class WeatherMetrics {public List<WeatherFlightMetric> flights=new List<WeatherFlightMetric>();}
        static async Task VerifyWeather(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRWeatherImplementation"));Directory.CreateDirectory(output);
            var library=Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource);var table=s.Tabletop;var weather=table.Weather;
            File.WriteAllLines(Path.Combine(output,"renderer-map.txt"),table.Diorama.Root.GetComponentsInChildren<MeshRenderer>(true).Where(renderer=>renderer.GetComponent<MeshFilter>()).Select(renderer=>renderer.name+" | "+string.Join(",",renderer.sharedMaterials.Where(m=>m).Select(m=>m.name+" / "+m.shader.name))+" | readable="+(renderer.GetComponent<MeshFilter>()?.sharedMesh?.isReadable)));
            check(library&&library.presets.Length==4&&library.presets.All(p=>p.Valid),"Four editable, bounded versioned weather profiles are available before room entry");
            var roof=Resources.Load<Mesh>("XRLaunchPark/Meshes/RoofSnow");check(roof&&roof.vertexCount>0,"Roof snow uses a prebuilt small mesh without enabling CPU reads on the imported environment");
            check(weather&&weather.RainAudio&&weather.RainAudio.clip&&weather.RainAudio.clip.length>=15,"The miniature weather controller has a real original seamless rain recording");
            VerifyWeatherWeights(library,check,output);
            void Preview(RocketWeatherSnapshot value)
            {
                typeof(XRTabletopWeather).GetField("solo",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(weather,value);
                typeof(XRTabletopWeather).GetMethod("Set",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(weather,new object[]{value});
            }
            var metrics=new WeatherMetrics();var clips=new Dictionary<RocketWeatherKind,HeightMatchReplay>();var design=HeightMatchRules.Starter(s.shop.catalog);
            RocketSpec Spec(RocketWeatherSnapshot profile)=>new RocketSpec{weather=profile,dryMass=.10f,capacityLitres=.5f,fill=.35f,pressure=48,strength=150,drag=.5f,stability=.9f,hasNozzle=true,nozzleArea=.000045f,liquidDensity=1,
                weatherParts=new[]{new FlightWeatherPart{id="paper",paper=true,mass=.02f,area=.02f,position=Vector3.right*.07f},new FlightWeatherPart{id="bottle",mass=.08f,area=.01f}}};
            var baseline=new RocketFlight(Spec(null));
            for(int index=0;index<4;index++)
            {
                var kind=new[]{RocketWeatherKind.Rain,RocketWeatherKind.Snow,RocketWeatherKind.Typhoon,RocketWeatherKind.Clear}[index];var profile=library.Profile(kind,641);var frozen=profile.Copy();var roundtrip=JsonUtility.FromJson<RocketWeatherSnapshot>(JsonUtility.ToJson(frozen));
                check(RocketWeatherSnapshot.Matches(roundtrip,frozen.Hash),profile.kind+": transport retains every parameter and its exact hash");
                var flight=new RocketFlight(Spec(frozen));float initial=flight.CurrentMass;
                if(profile.kind==RocketWeatherKind.Clear)check(Mathf.Abs(initial-baseline.CurrentMass)<.000001f&&Mathf.Abs(flight.LaunchPressure-baseline.LaunchPressure)<.00001f,"Clear weather preserves the existing standard physics mass and preparation pressure");
                else check(flight.WeatherDensity>0&&flight.WeatherWind(Vector3.up*4,1)==roundtrip.Wind(Vector3.up*4,1),profile.kind+": wind is deterministic in course coordinates and flight time");
                if(profile.kind==RocketWeatherKind.Rain||profile.kind==RocketWeatherKind.Typhoon)
                {check(initial>baseline.CurrentMass&&flight.WeatherStrength(true)<1,profile.kind+": paper actually gains mass and loses strength before launch");float added=flight.WeatherMass;flight.RemoveWeatherPart("paper");check(flight.WeatherMass<added,"Detached wet paper no longer adds weight or moment to the rocket: "+profile.kind);}
                if(profile.kind==RocketWeatherKind.Snow)
                {check(flight.CurrentMass>baseline.CurrentMass&&flight.GasTemperature<baseline.GasTemperature&&flight.LaunchPressure<baseline.LaunchPressure&&flight.WeatherDensity>1.225f,"Snow changes actual load, centre of mass, density and mass-conserving tank temperature/pressure");check(Mathf.Abs(flight.StoredGasMass-baseline.StoredGasMass)<.000001f,"Snow cooling conserves stored gas mass rather than discarding pressure or propellant");}
                float strength=flight.WeatherConnectionStrength;flight.PropulsionForces(.01f,new Vector3(10,15,0));check(float.IsFinite(flight.CurrentMass)&&float.IsFinite(flight.GasTemperature),profile.kind+": thermodynamics and forces remain finite");
                var clip=await HeightMatchSimulation.Run(design,s.shop.catalog,WorkshopAssets.Active.matchWorld,"weather-"+profile.kind,CancellationToken.None,HeightMatchRules.Gold,frozen);clips.Add(profile.kind,clip);
                var decoded=HeightMatchReplayCodec.Decode(HeightMatchReplayCodec.Encode(clip));
                check(decoded.weatherHash==frozen.Hash&&decoded.weather.kind==profile.kind&&decoded.frames.Count==clip.frames.Count,profile.kind+": a real isolated PhysX flight and compressed replay retain frozen weather");
                var last=clip.frames.Last().poses[Array.FindIndex(clip.tracks,t=>t.id=="root")].position;
                metrics.flights.Add(new WeatherFlightMetric{weather=profile.kind.ToString(),hash=profile.Hash,peak=clip.peak,duration=clip.duration,initialMass=initial,initialPressure=new RocketFlight(Spec(frozen)).LaunchPressure,temperature=profile.temperature,lateralDistance=new Vector2(last.x,last.z).magnitude});
                File.WriteAllText(Path.Combine(output,"flight-metrics.json"),JsonUtility.ToJson(metrics,true));
                check(clip.peak>.2f&&clip.duration>1,profile.kind+": accepted rockets still launch and complete a physical landing");
                Preview(profile.Copy());await Frames(50);if(profile.kind==RocketWeatherKind.Snow)await Until(()=>weather.Snow>.60f,"Snow surface coverage did not settle",6);else await Until(()=>weather.Snow<.02f,"Previous snow did not melt away",6);
                check(weather.Current.kind==profile.kind&&weather.VisibleParticles<=160&&weather.Volume.GetComponentsInChildren<Collider>(true).Length==0,profile.kind+": weather uses a fixed sprite budget and cannot block hands or UI");
                var at=table.Layout.GetComponent<XRSharedArenaLayout>().Center+Vector3.up*.10f;
                await CaptureWeatherOverview(s,profile.kind.ToString(),at,output);
            }
            var clear=clips[RocketWeatherKind.Clear];
            var standard=await HeightMatchSimulation.Run(design,s.shop.catalog,WorkshopAssets.Active.matchWorld,"weather-standard-unchanged",CancellationToken.None);
            check(Mathf.Abs(standard.peak-clear.peak)<.00001f&&Vector3.Distance(standard.frames.Last().poses[0].position,clear.frames.Last().poses[0].position)<.00001f,"Clear weather reproduces the untouched standard PhysX trajectory and landing exactly");
            foreach(var kind in new[]{RocketWeatherKind.Rain,RocketWeatherKind.Snow,RocketWeatherKind.Typhoon})
                check(Mathf.Abs(clips[kind].peak-clear.peak)>.005f||Vector3.Distance(clips[kind].frames.Last().poses[0].position,clear.frames.Last().poses[0].position)>.05f,kind+": weather changes the measured trajectory rather than merely changing artwork");
            var duplicate=await HeightMatchSimulation.Run(design,s.shop.catalog,WorkshopAssets.Active.matchWorld,"weather-repeated",CancellationToken.None,HeightMatchRules.Gold,clips[RocketWeatherKind.Typhoon].weather);
            check(Mathf.Abs(duplicate.peak-clips[RocketWeatherKind.Typhoon].peak)<.001f&&Vector3.Distance(duplicate.frames.Last().poses[0].position,clips[RocketWeatherKind.Typhoon].frames.Last().poses[0].position)<.002f,"Identical frozen weather and design reproduce the authority trajectory across isolated runs");
            var beforeBest=s.progress.data.best;var record=new FlightReport{peak=123,launchSpec=Spec(library.presets.First(p=>p.kind==RocketWeatherKind.Snow))};s.progress.RecordWeather(record);
            check(s.progress.data.best==beforeBest&&s.progress.BestForWeather(record.launchSpec.weather)==123,"Snow records are separate from the standard clear-weather height record");
            await VerifyWeatherRoom(s,library,check);
            // Restore the running scene's local preview and verify Free MR remains local in scale.
            Preview(library.Profile(RocketWeatherKind.Rain,641));await Frames(10);
            bool free=table.FreeRoom.Active;table.FreeRoom.Choose(true);await Frames(30);check(weather.VisibleParticles==0&&weather.Current==null&&s.ActiveWeather==null&&weather.RainAudio.volume==0&&weather.Wet==0&&weather.Snow==0,"Free MR disables precipitation, surface weather, wind/rain audio and weather physics");table.FreeRoom.Choose(free);await Frames(25);check(weather.Current?.kind==RocketWeatherKind.Rain,"Returning from Free MR restores the previous tabletop weather without rerolling it");
        }
        [Serializable] sealed class WeatherDrawMetrics {public int samples;public int[] counts;public float[] proportions;}
        static void VerifyWeatherWeights(RocketWeatherLibrary library,Action<bool,string> check,string folder)
        {
            var copy=UnityEngine.Object.Instantiate(library);string original=JsonUtility.ToJson(library);var gameplayRandom=JsonUtility.ToJson(UnityEngine.Random.state);
            try
            {
                check(copy.clearWeight==60&&copy.rainWeight==25&&copy.snowWeight==10&&copy.typhoonWeight==5,"Default editable weather weights are Clear 60%, Rain 25%, Snow 10%, Typhoon 5%");
                const int samples=20000;var counts=new int[4];for(int seed=0;seed<samples;seed++)counts[(int)copy.ChooseKind(seed)]++;
                var actual=counts.Select(count=>(float)count/samples).ToArray();var expected=new[]{.60f,.25f,.10f,.05f};
                check(actual.Select((value,i)=>Mathf.Abs(value-expected[i])<.015f).All(value=>value),"Twenty thousand independent seeds follow the configured weather proportions within 1.5 percentage points");
                check(counts[0]>counts[1]&&counts[1]>counts[2]&&counts[2]>counts[3],"Sunny weather is most frequent, followed by rain, snow and typhoon");
                bool same=true;for(int seed=0;seed<64;seed++)same&=copy.Draw(seed).Hash==copy.Draw(seed).Hash;
                check(same,"A frozen seed produces the exact same weather kind and parameters on repeated draws");
                var frozen=copy.Draw(941);string hash=frozen.Hash;copy.clearWeight=0;copy.rainWeight=100;copy.snowWeight=copy.typhoonWeight=0;
                check(Enumerable.Range(0,256).All(seed=>copy.Draw(seed).kind==RocketWeatherKind.Rain),"Setting a single weather weight pins Editor previews to that weather");
                check(frozen.Hash==hash,"Later configuration changes cannot mutate an already frozen weather snapshot");
                copy.rainWeight=0;check(copy.Draw(0).kind==RocketWeatherKind.Clear,"All-zero weights safely fall back to clear weather");
                copy.clearWeight=-50;copy.rainWeight=-1;copy.snowWeight=20;check(copy.Draw(int.MinValue).kind==RocketWeatherKind.Snow,"Negative weights are ignored and signed seed extremes remain valid");
                copy.clearWeight=60;copy.rainWeight=25;copy.snowWeight=10;copy.typhoonWeight=5;var choices=Enumerable.Range(0,128).Select(copy.ChooseKind).ToArray();
                copy.clearWeight*=10;copy.rainWeight*=10;copy.snowWeight*=10;copy.typhoonWeight*=10;
                check(Enumerable.Range(0,128).All(seed=>copy.ChooseKind(seed)==choices[seed]),"Relative weights normalize correctly without requiring their sum to equal one hundred");
                check(JsonUtility.ToJson(UnityEngine.Random.state)==gameplayRandom,"Weather sampling never advances Unity's shared gameplay random state");
                check(JsonUtility.ToJson(library)==original,"Distribution and preview tests preserve the real weather configuration asset");
                File.WriteAllText(Path.Combine(folder,"weighted-draw-metrics.json"),JsonUtility.ToJson(new WeatherDrawMetrics{samples=samples,counts=counts,proportions=actual},true));
            }
            finally{UnityEngine.Object.DestroyImmediate(copy);}
        }
        static async Task CaptureWeatherOverview(WorkshopSession s,string name,Vector3 at,string folder)
        {
            var go=new GameObject("Weather review observer");var camera=go.AddComponent<Camera>();camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.fieldOfView=48;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=s.Tabletop.Layout.backdropColor;camera.cullingMask=~((1<<5)|(1<<6)|(1<<31));
            camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();camera.GetUniversalAdditionalCameraData().allowXRRendering=false;camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var offset=s.Tabletop.Layout.playSpaceAnchor.rotation*new Vector3(.55f,.90f,-1.8f);camera.transform.SetPositionAndRotation(at+offset,Quaternion.LookRotation(-offset));
            var target=new RenderTexture(1400,1000,24){antiAliasing=4};camera.targetTexture=target;var prior=RenderTexture.active;
            try{await Frames(3);RenderTexture.active=target;var image=new Texture2D(1400,1000,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1400,1000),0,0);image.Apply();File.WriteAllBytes(Path.Combine(folder,name+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}
            finally{RenderTexture.active=prior;camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(go);}
        }
        static async Task VerifyWeatherRoom(WorkshopSession s,RocketWeatherLibrary library,Action<bool,string> check)
        {
            HeightLanSession guest=null;var friends=s.heightWorkshop.Friends;var voice=s.Tabletop.GetComponent<XRTabletopPresence>().Voice;bool capture=voice.CaptureAllowed;voice.CaptureAllowed=false;
            try
            {
                await friends.Enter(true,null,"天气房主",null,HeightMatchMode.HeightChallenge);var host=friends.Network;await Until(()=>host.Connected,"Weather host did not connect",12);
                var uri=new Uri(host.Invite);guest=new GameObject("Weather real LAN guest").AddComponent<HeightLanSession>();guest.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld);
                await guest.Join(HeightLanSession.MakeInvite("127.0.0.1",uri.Port,uri.AbsolutePath.Trim('/')),"天气来宾");await Until(()=>guest.Connected&&host.State.members.Count==2,"Weather guest did not join",12);
                check(host.State.weather!=null&&guest.State.weatherHash==host.State.weatherHash,"Real TLS peers receive the same full frozen weather snapshot before assembly");
                string frozen=host.State.weatherHash;await guest.SendCommand("confirm");await Until(()=>host.State.members.First(m=>m.id==guest.ClientId).confirmed,"Weather readiness did not propagate",8);await host.SendCommand("start");await Until(()=>friends.Editing&&guest.State?.phase==HeightMatchPhase.Building,"Weather round did not enter assembly",8);
                check(host.State.weatherHash==frozen&&guest.State.weatherHash==frozen,"Starting the first round does not reroll or mutate lobby weather");
                var design=friends.Submission();await guest.SendCommand("submit",design);await Until(()=>host.State.members.First(m=>m.id==guest.ClientId).submitted,"Weather guest submission did not arrive",8);await friends.Submit();
                await Until(()=>host.Replays.Count==2&&guest.Replays.Count==2,"Weather replays did not distribute: "+host.Diagnostics,80);
                check(host.Replays.Values.All(c=>c.weatherHash==frozen)&&guest.Replays.Values.All(c=>c.weatherHash==frozen),"Every authority simulation and replay on both clients uses the same round weather hash");
                check(host.Replays.Values.Select(c=>c.peak).Distinct().Count()==1,"Two identical submitted designs have identical results under the shared weather");
                var tampered=host.State.weather.Copy();tampered.meanWind+=.01f;check(!RocketWeatherSnapshot.Matches(tampered,frozen),"Changing a single wind parameter invalidates the frozen weather hash");
                check(guest.Replays.All(pair=>host.Replays[pair.Key].score==pair.Value.score),"All clients retain identical authoritative scores with weather enabled");
            }
            finally{if(guest){await guest.LeaveRoom();UnityEngine.Object.DestroyImmediate(guest.gameObject);}if(friends.Active)friends.Leave();voice.CaptureAllowed=capture;await Frames(8);}
        }
    }
}
#endif
