using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    public sealed class WorkshopMobileQuality:MonoBehaviour
    {
        static WorkshopMobileQuality current;UniversalRenderPipelineAsset pipeline;RenderPipelineAsset previous;
        int previousRate,previousSleep;bool ios,initialized,restricted;int width,height,thermal;float nextPoll,recoverAt;
        public static bool High {get;private set;}=true;
        public void Setup(UniversalRenderPipelineAsset source)
        {
            current=this;ios=WorkshopIOSDevice.Active;High=PlayerPrefs.GetInt("JRC.Phone.HighQuality",1)!=0;
            previous=QualitySettings.renderPipeline;previousRate=Application.targetFrameRate;previousSleep=Screen.sleepTimeout;
            if(ios)source=Resources.Load<UniversalRenderPipelineAsset>("Performance/iPhonePipeline")??source;
            if(source){pipeline=Instantiate(source);pipeline.name="Phone pipeline instance";QualitySettings.renderPipeline=pipeline;}
            initialized=true;Apply();Screen.sleepTimeout=SleepTimeout.NeverSleep;
        }
        public static void Set(bool high){High=high;if(current)current.Apply();if(!Application.isEditor)PlayerPrefs.SetInt("JRC.Phone.HighQuality",high?1:0);}
        void Apply()
        {
            if(ios)
            {
                width=Screen.width;height=Screen.height;
                Application.targetFrameRate=High&&!restricted?60:30;
                if(pipeline)
                {
                    pipeline.renderScale=IOSRenderScale(width,height,High,thermal,restricted);
                    pipeline.msaaSampleCount=2;pipeline.shadowDistance=High&&!restricted?28:14;
                }
                // Render scale affects the 3D camera only; UI, safe-area coordinates and window size stay native.
                return;
            }
            Application.targetFrameRate=High?60:30;
            if(pipeline){pipeline.renderScale=High?.85f:.70f;pipeline.msaaSampleCount=2;pipeline.shadowDistance=High?18:10;}
            if(Application.isMobilePlatform&&!Application.isEditor)
            {
                int max=High?1920:1440;float scale=Mathf.Min(1,(float)max/Mathf.Max(Screen.currentResolution.width,Screen.currentResolution.height));
                Screen.SetResolution(Mathf.RoundToInt(Mathf.Max(Screen.currentResolution.width,Screen.currentResolution.height)*scale),Mathf.RoundToInt(Mathf.Min(Screen.currentResolution.width,Screen.currentResolution.height)*scale),FullScreenMode.FullScreenWindow);
            }
        }
        public static float IOSRenderScale(int width,int height,bool high,int thermalState,bool powerLimited)
        {
            float pixels=Mathf.Max(1,(float)width*height),budget=high?2400000:1500000;
            if(thermalState>=1)budget*=.85f;if(powerLimited)budget=Mathf.Min(budget,1400000);
            return Mathf.Clamp(Mathf.Sqrt(budget/pixels),.35f,high?.95f:.8f);
        }
        void Update()
        {
            if(!initialized||!ios||Time.unscaledTime<nextPoll)return;nextPoll=Time.unscaledTime+1;
            int state=WorkshopIOSDevice.ThermalState;bool limit=WorkshopIOSDevice.LowPowerMode||state>=2,wasRestricted=restricted;
            // Avoid bouncing back to 60 FPS as the device repeatedly crosses a thermal boundary.
            if(limit){restricted=true;recoverAt=Time.unscaledTime+30;}
            else if(Time.unscaledTime>=recoverAt)restricted=false;
            bool changed=wasRestricted!=restricted||state!=thermal||width!=Screen.width||height!=Screen.height||Application.targetFrameRate!=(High&&!restricted?60:30);
            thermal=state;if(changed)Apply();
        }
        void OnDestroy()
        {
            if(pipeline){if(QualitySettings.renderPipeline==pipeline)QualitySettings.renderPipeline=previous;Destroy(pipeline);}
            if(initialized){Application.targetFrameRate=previousRate;Screen.sleepTimeout=previousSleep;}if(current==this)current=null;
        }
    }
}
