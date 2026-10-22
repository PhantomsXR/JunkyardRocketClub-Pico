using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
namespace JunkyardRocketClub
{
    // Capture the completed workshop once; moving gameplay never triggers six extra cameras per frame.
    public sealed class WorkshopEnvironmentReflection:MonoBehaviour
    {
        ReflectionProbe probe;
        IEnumerator Start()
        {
            probe=gameObject.AddComponent<ReflectionProbe>();probe.size=new Vector3(6,4,5);probe.center=Vector3.zero;probe.boxProjection=true;probe.resolution=128;
            probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.clearFlags=ReflectionProbeClearFlags.Skybox;probe.intensity=.8f;
            yield return null;yield return null;probe.RenderProbe();
        }
        void OnDestroy(){if(probe)Destroy(probe);}
    }
}
