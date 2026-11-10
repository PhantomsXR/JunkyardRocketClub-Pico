using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Capture the completed workshop once; moving gameplay never triggers six extra cameras per frame.
    public sealed class WorkshopEnvironmentReflection:MonoBehaviour
    {
        ReflectionProbe probe;bool configured;static bool previousRealtimeProbes;static int users;
        public int resolution=128;
        public Vector3 size=new Vector3(6,4,5);
        public float intensity=.8f;
        public int cullingMask=~(1<<31);public bool boxProjection=true;
        public float startDelaySeconds;
        IEnumerator Start()
        {
            if(startDelaySeconds>0)yield return new WaitForSecondsRealtime(startDelaySeconds);
            if(users++==0)previousRealtimeProbes=QualitySettings.realtimeReflectionProbes;configured=true;
            // RenderProbe silently produces no texture when this quality switch is disabled.
            // The probe still captures only once through ViaScripting on both quality tiers.
            QualitySettings.realtimeReflectionProbes=true;
            probe=gameObject.AddComponent<ReflectionProbe>();probe.size=size;probe.center=Vector3.zero;probe.boxProjection=boxProjection;probe.resolution=resolution;
            probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.clearFlags=ReflectionProbeClearFlags.Skybox;probe.intensity=intensity;probe.cullingMask=cullingMask;
            yield return null;yield return null;probe.RenderProbe();
        }
        void OnDestroy(){if(probe)Destroy(probe);if(configured&&--users==0)QualitySettings.realtimeReflectionProbes=previousRealtimeProbes;}
    }
}
