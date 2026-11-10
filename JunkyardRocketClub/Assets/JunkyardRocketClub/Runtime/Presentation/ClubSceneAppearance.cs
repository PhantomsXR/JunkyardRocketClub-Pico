using System.Linq;
using UnityEngine;

namespace JunkyardRocketClub
{
    // Scene themes never change colliders, gravity, launch limits, or flight rules.
    public sealed class ClubSceneAppearance:MonoBehaviour
    {
        HeightWorkshop owner;Color sky,equator,ground,fog,sunColor,haze;float sunIntensity;string applied,preview;float next;bool captured;
        public string AppliedTheme=>applied;
        public static bool Known(string id)=>id=="daylight"||ClubEconomyRules.Active.shop.Any(i=>i.kind=="scene"&&i.target==id);
        public void Setup(HeightWorkshop workshop)
        {
            owner=workshop;
        }
        void Capture()
        {
            if(captured)return;captured=true;
            sky=RenderSettings.ambientSkyColor;equator=RenderSettings.ambientEquatorColor;ground=RenderSettings.ambientGroundColor;fog=RenderSettings.fogColor;
            haze=Shader.GetGlobalColor("_ClubGroundHaze");if(RenderSettings.sun){sunColor=RenderSettings.sun.color;sunIntensity=RenderSettings.sun.intensity;}
        }
        public void Preview(string id){if(Known(id)){preview=id;Apply(id);}}
        public void EndPreview(){preview=null;applied=null;next=0;}
        void Update()
        {
            if(!owner||owner.PermanentProgress==null||Time.unscaledTime<next)return;next=Time.unscaledTime+.25f;
            var wallet=owner.PermanentProgress;string desired=wallet.data.sceneTheme??"daylight";
            var net=owner.Friends?.Network;
            if(net?.State!=null)
            {
                if(net.IsHost)net.SetSceneTheme(desired);
                else desired=Known(net.State.sceneTheme)?net.State.sceneTheme:"daylight";
            }
            desired=preview??desired;if(applied!=desired)Apply(desired);
        }
        void Apply(string id)
        {
            Capture();
            applied=Known(id)?id:"daylight";
            Color tint=id=="dusk"?new Color(1,.76f,.52f):id=="cool"?new Color(.68f,.82f,1):Color.white;
            RenderSettings.ambientSkyColor=sky*tint;RenderSettings.ambientEquatorColor=equator*tint;RenderSettings.ambientGroundColor=ground*tint;
            RenderSettings.fogColor=fog*Color.Lerp(Color.white,tint,.28f);Shader.SetGlobalColor("_ClubGroundHaze",haze*Color.Lerp(Color.white,tint,.25f));
            if(RenderSettings.sun){RenderSettings.sun.color=sunColor*tint;RenderSettings.sun.intensity=sunIntensity*(id=="dusk"?.85f:1);}
        }
        void OnDestroy(){if(captured)Apply("daylight");}
    }
}
