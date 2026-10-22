using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace JunkyardRocketClub
{
    public sealed class WorkshopMobileQuality:MonoBehaviour
    {
        static WorkshopMobileQuality current;UniversalRenderPipelineAsset pipeline;RenderPipelineAsset previous;
        int previousRate,previousSleep;
        public static bool High {get;private set;}=true;
        public void Setup(UniversalRenderPipelineAsset source)
        {
            current=this;High=PlayerPrefs.GetInt("JRC.Phone.HighQuality",1)!=0;
            previous=QualitySettings.renderPipeline;previousRate=Application.targetFrameRate;previousSleep=Screen.sleepTimeout;
            if(source){pipeline=Instantiate(source);pipeline.name="Phone pipeline instance";QualitySettings.renderPipeline=pipeline;}
            Apply();Screen.sleepTimeout=SleepTimeout.NeverSleep;
        }
        public static void Set(bool high){High=high;if(current)current.Apply();if(!Application.isEditor)PlayerPrefs.SetInt("JRC.Phone.HighQuality",high?1:0);}
        void Apply()
        {
            Application.targetFrameRate=High?60:30;
            if(pipeline){pipeline.renderScale=High?.85f:.70f;pipeline.msaaSampleCount=2;pipeline.shadowDistance=High?18:10;}
            if(Application.isMobilePlatform&&!Application.isEditor)
            {
                int max=High?1920:1440;float scale=Mathf.Min(1,(float)max/Mathf.Max(Screen.currentResolution.width,Screen.currentResolution.height));
                Screen.SetResolution(Mathf.RoundToInt(Mathf.Max(Screen.currentResolution.width,Screen.currentResolution.height)*scale),Mathf.RoundToInt(Mathf.Min(Screen.currentResolution.width,Screen.currentResolution.height)*scale),FullScreenMode.FullScreenWindow);
            }
        }
        void OnDestroy()
        {
            if(pipeline){if(QualitySettings.renderPipeline==pipeline)QualitySettings.renderPipeline=previous;Destroy(pipeline);}
            Application.targetFrameRate=previousRate;Screen.sleepTimeout=previousSleep;if(current==this)current=null;
        }
    }
}
