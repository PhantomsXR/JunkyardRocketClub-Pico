using UnityEngine;
using UnityEngine.Rendering;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub
{
    // A bounded miniature weather volume; never a full-room fog or a physics/interactor surface.
    public sealed partial class XRTabletopWeather:MonoBehaviour
    {
        public RocketWeatherLibrary profiles;
        public RocketWeatherSnapshot Current {get;private set;}
        public float Wet {get;private set;}public float Snow {get;private set;}
        public Vector3 LocalWind {get;private set;}
        public int VisibleParticles {get;private set;}
        public Transform Volume=>rain?rain.transform:null;
        public AudioSource RainAudio {get;private set;}
        public float PresentationTime=>clock;
        public float WindMotion=>Current==null?1:Mathf.Clamp(1+LocalWind.magnitude*.32f,1,4);
        const int Capacity=160;
        readonly Vector3[] vertices=new Vector3[Capacity*4];readonly Color32[] colors=new Color32[Capacity*4];
        readonly Vector2[] uv=new Vector2[Capacity*4];readonly int[] indices=new int[Capacity*6];
        XRTabletopWorkshop table;XRSharedArenaLayout arena;Mesh mesh;MeshRenderer rain;Material material;AudioClip rainClip;
        int soloRound,soloSeed;bool completed,wasMultiplayer,wasRanked,wasFree,paused,focused=true,rainPaused;float clock,amount;string visualHash;RocketWeatherSnapshot solo,source;
        public void Setup(XRTabletopWorkshop owner)
        {
            table=owner;profiles=Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource);arena=table.Layout.GetComponent<XRSharedArenaLayout>();
            if(!profiles){enabled=false;return;}soloSeed=System.Guid.NewGuid().GetHashCode();SetSolo(0);CaptureWeatherSurfaces();
            var go=new GameObject("Meadow · local weather volume");go.layer=2;go.transform.SetParent(table.Layout.playSpaceAnchor,false);
            mesh=new Mesh{name="Bounded 160 weather sprites"};mesh.MarkDynamic();go.AddComponent<MeshFilter>().sharedMesh=mesh;rain=go.AddComponent<MeshRenderer>();rain.shadowCastingMode=ShadowCastingMode.Off;rain.receiveShadows=false;
            material=new Material(Shader.Find("JRC/XR/Weather"));rain.sharedMaterial=material;
            for(int i=0;i<Capacity;i++){int v=i*4,t=i*6;uv[v]=Vector2.zero;uv[v+1]=Vector2.right;uv[v+2]=Vector2.one;uv[v+3]=Vector2.up;indices[t]=v;indices[t+1]=v+1;indices[t+2]=v+2;indices[t+3]=v;indices[t+4]=v+2;indices[t+5]=v+3;}
            mesh.vertices=vertices;mesh.colors32=colors;mesh.uv=uv;mesh.triangles=indices;
            var audio=new GameObject("Miniature rain · speech ducked");audio.transform.SetParent(table.Layout.playSpaceAnchor,false);RainAudio=audio.AddComponent<AudioSource>();RainAudio.playOnAwake=false;RainAudio.loop=true;RainAudio.volume=0;RainAudio.spatialBlend=.6f;RainAudio.minDistance=.3f;RainAudio.maxDistance=3;RainAudio.dopplerLevel=0;RainAudio.priority=225;RainAudio.ignoreListenerPause=true;
            rainClip=Resources.Load<AudioClip>("XRLaunchPark/Audio/MeadowRain");RainAudio.clip=rainClip;
        }
        void SetSolo(int round){solo=profiles.Draw(unchecked(soloSeed+round*719));Set(solo);}
        void Set(RocketWeatherSnapshot value)
        {
            if(ReferenceEquals(source,value))return;source=value;string hash=value?.Hash;if(hash==visualHash)return;visualHash=hash;Current=value?.Copy();clock=0;
        }
        void Update()
        {
            if(!table||!profiles)return;var s=table.Session;var friends=s.heightWorkshop.Friends;bool multiplayer=friends.Active;bool ranked=s.heightWorkshop.Rankings&&s.heightWorkshop.Rankings.Participating;bool free=table.FreeRoom&&table.FreeRoom.Active;
            if(free){Set(null);completed=false;}
            else if(ranked)Set(System.Array.Find(profiles.presets,p=>p.kind==RocketWeatherKind.Clear));
            else if(multiplayer){var state=friends.Network?.State;Set(state?.weather);wasMultiplayer=true;}
            else
            {
                if(wasMultiplayer||wasRanked||wasFree){wasMultiplayer=false;Set(solo);}
                if(s.phase==SessionPhase.Result)completed=true;
                if(completed&&s.phase==SessionPhase.Build){completed=false;SetSolo(++soloRound);}
            }
            wasRanked=ranked;wasFree=free;s.ActiveWeather=Current;
            bool suspend=paused||(!focused&&!(Application.isEditor&&Application.runInBackground))||s.IsPaused;float dt=suspend?0:Time.unscaledDeltaTime;clock+=dt;
            // Artwork follows the continuous shared room clock in EVERY phase.
            // FlightTime is zero outside flight and a countdown freezes at zero;
            // neither is an environment clock. Rocket physics keeps its own clock.
            var shared=friends.Network?.State;if(multiplayer&&shared!=null&&!suspend)clock=(float)System.Math.Max(0,friends.Network.ServerNow-shared.weatherAt);
            // The physical flight uses its own elapsed clock. This clock affects artwork only.
            LocalWind=Current!=null&&Current.kind!=RocketWeatherKind.Clear?Current.Wind(Vector3.zero,clock):Vector3.zero;
            float wet=Current!=null&&(Current.kind==RocketWeatherKind.Rain||Current.kind==RocketWeatherKind.Typhoon)?Current.precipitation:0;
            Wet=free?0:Mathf.MoveTowards(Wet,wet,dt*.5f);Snow=free?0:Mathf.MoveTowards(Snow,Current?.kind==RocketWeatherKind.Snow?.75f:0,dt*.25f);UpdateWeatherSurfaces();
            Shader.SetGlobalVector("_JRCWeatherSurface",new Vector4(Wet,Snow,LocalWind.magnitude,0));
            var windDirection=table.Layout.playSpaceAnchor.TransformDirection(LocalWind);Shader.SetGlobalVector("_JRCWeatherWind",windDirection);
            bool active=Current!=null&&Current.kind!=RocketWeatherKind.Clear&&!suspend;
            amount=Mathf.MoveTowards(amount,active?1:0,dt*3);
            bool snow=Current?.kind==RocketWeatherKind.Snow,reduced=s.progress?.data.uiReduceMotion==true;
            int count=active?(reduced?24:Current.kind==RocketWeatherKind.Typhoon?144:snow?80:104):0;VisibleParticles=count;rain.enabled=count>0;
            if(count>0)Draw(count,snow,reduced);
            var mix=s.feedback.RoomMix;float speech=mix?mix.AmbienceGain:1;
            float goal=suspend||s.progress?.data.xrAmbienceMuted==true?0:s.feedback.soundVolume*speech*(s.phase==SessionPhase.Countdown?.45f:1)*Wet*(Current?.kind==RocketWeatherKind.Typhoon?.20f:.12f);
            RainAudio.volume=free?0:Mathf.MoveTowards(RainAudio.volume,goal,Time.unscaledDeltaTime*.25f);RainAudio.transform.position=Center;
            if(suspend&&RainAudio.isPlaying){RainAudio.Pause();rainPaused=true;}
            else if(!suspend&&goal>0&&RainAudio.clip&&RainAudio.enabled&&RainAudio.gameObject.activeInHierarchy)
            {if(rainPaused){RainAudio.UnPause();rainPaused=false;}if(!RainAudio.isPlaying)RainAudio.Play();}
            else if(goal==0&&RainAudio.volume==0&&!suspend){RainAudio.Stop();rainPaused=false;}
        }
        Vector3 Center=>table.FreeRoom&&table.FreeRoom.Active?table.Layout.assemblyAnchor.position:arena?arena.Center:table.Diorama.Root.position;
        void Draw(int count,bool snow,bool reduced)
        {
            var frame=rain.transform;var center=frame.InverseTransformPoint(Center);bool room=table.FreeRoom&&table.FreeRoom.Active;
            float width=room?.45f:arena?arena.EffectiveWidthMetres*.88f:1,depth=room?.40f:arena?arena.FieldDepthMetres*.86f:.8f,height=room?.30f:.42f;
            var view=table.Session.rig.view.transform;Vector3 right=frame.InverseTransformDirection(view.right),up=frame.InverseTransformDirection(view.up);
            var wind=LocalWind*.006f;wind=frame.InverseTransformDirection(table.Layout.playSpaceAnchor.TransformDirection(wind));
            for(int i=0;i<Capacity;i++)
            {
                int v=i*4;if(i>=count){for(int j=0;j<4;j++)colors[v+j]=new Color32(0,0,0,0);continue;}
                float a=Noise(i*3+1),b=Noise(i*3+2),c=Noise(i*3+3),fall=snow?.035f:Current.kind==RocketWeatherKind.Typhoon?.72f:.48f;
                float p=Mathf.Repeat(c+clock*fall/height,1),life=1-Mathf.Abs(p*2-1);var pos=center+new Vector3((a-.5f)*width,height*(1-p)+.015f,(b-.5f)*depth)+wind*(p-.5f);
                if(snow&&!reduced)pos+=right*(Mathf.Sin(clock*.8f+c*20)*.008f);
                bool splash=!snow&&i>=count-16;
                Vector3 x=right*(snow?.0025f:.0007f),y=snow?up*.0025f:frame.InverseTransformDirection(Vector3.up)*.014f;
                if(!snow)y+=wind*.10f;
                if(splash){pos.y=center.y+.004f;x=Vector3.right*.004f*p;y=Vector3.forward*.004f*p;}
                vertices[v]=pos-x-y;vertices[v+1]=pos+x-y;vertices[v+2]=pos+x+y;vertices[v+3]=pos-x+y;
                var color=snow?new Color(.95f,.98f,1,.8f):new Color(.70f,.89f,.94f,.50f);
                float edge=Mathf.Sqrt((a-.5f)*(a-.5f)*4+(b-.5f)*(b-.5f)*4);
                color.a*=Mathf.Clamp01(life*3)*amount*Mathf.Clamp01((1-edge)*8)*(splash?.6f:1);for(int j=0;j<4;j++)colors[v+j]=color;
            }
            material.SetFloat("_Snow",snow?1:0);mesh.vertices=vertices;mesh.colors32=colors;mesh.RecalculateBounds();
        }
        float Noise(int i){unchecked{uint x=(uint)(i*747796405+(Current?.seed??0));x=(x^(x>>16))*2246822519u;return (x&65535)/65535f;}}
        void OnApplicationPause(bool value){paused=value;}
        void OnApplicationFocus(bool value){focused=value;}
        void OnDisable(){Shader.SetGlobalVector("_JRCWeatherSurface",Vector4.zero);if(RainAudio)RainAudio.Stop();RestoreWeatherSurfaces();}
        void OnDestroy(){DisposeWeatherSurfaces();if(rain)Destroy(rain.gameObject);if(RainAudio)Destroy(RainAudio.gameObject);if(material)Destroy(material);if(mesh)Destroy(mesh);if(table&&table.Session)table.Session.ActiveWeather=null;}
    }
}
