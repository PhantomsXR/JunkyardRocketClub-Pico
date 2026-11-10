using System;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class RecoveryDeviceSpec
    {
        public string partId,definitionId;
        // Effective drag area (Cd * area), independent of the packed part's drag.
        public float cdArea,inflationSeconds;
    }
    public sealed partial class RocketFlight
    {
        float recoveryAt=-1;
        public bool RecoveryDeployed=>recoveryAt>=0;
        public float RecoveryInflation=>!RecoveryDeployed?0:Mathf.Clamp01((elapsed-recoveryAt)/Mathf.Max(.1f,spec.recovery.inflationSeconds));
        Vector3 RecoveryForces(float dt,Vector3 relativeAir)
        {
            var device=spec.recovery;
            if(device==null||device.cdArea<=0||propulsionStopped)return Vector3.zero;
            // Never deploy during a coast before a delayed stage. The trigger uses
            // actual vertical velocity; wind-relative air only determines drag.
            if(!RecoveryDeployed&&elapsed>.3f&&peak>=2&&velocity.y<-.25f&&!HasThrust&&!HasPendingPropulsion)
            {
                recoveryAt=elapsed;
                AutomaticEvents.Add(new FlightEvent{kind="RECOVERY_DEPLOYED",partId=device.partId,time=elapsed,height=position.y});
            }
            if(!RecoveryDeployed||relativeAir.sqrMagnitude<.0001f)return Vector3.zero;
            float drag=.5f*WeatherDensity*device.cdArea*RecoveryInflation*relativeAir.sqrMagnitude;
            // Bound the impulse during inflation so drag cannot reverse velocity
            // in one integration step, including light rockets and fast descents.
            drag=Mathf.Min(drag,CurrentMass*relativeAir.magnitude/(2*Mathf.Max(.0001f,dt)));
            return -relativeAir.normalized*drag;
        }
    }
    public sealed partial class FlightReport
    {
        public const float SafeLandingSpeed=6;
        public bool RecoveryDeployed=>events.Exists(e=>e.kind=="RECOVERY_DEPLOYED");
        public bool HasDeployedRecovery(string definitionId)=>design?.nodes!=null&&events.Exists(e=>e.kind=="RECOVERY_DEPLOYED"&&
            design.nodes.Exists(n=>n.instanceId==e.partId&&n.definitionId==definitionId));
        public bool SafeRecovery(float maximumSpeed)=>completed&&landed&&HasFlight&&RecoveryDeployed&&peak>=5&&
            DetachedCount==0&&SeparatedCount==0&&MaterialLostCount==0&&string.IsNullOrEmpty(failure)&&!WaterLanding&&
            events.Exists(e=>e.kind=="GROUND_CONTACT")&&float.IsFinite(landingSpeed)&&landingSpeed>=0&&landingSpeed<=maximumSpeed;
        public string LandingAssessment=>!landed?"未完成着陆":WaterLanding?"落水，未完成陆地回收":
            DetachedCount>0||MaterialLostCount>0||!string.IsNullOrEmpty(failure)?"有材料损失，未完整回收":
            !events.Exists(e=>e.kind=="GROUND_CONTACT")||!float.IsFinite(landingSpeed)?"未记录接地速度":
            landingSpeed>SafeLandingSpeed?"硬着陆 · 接地 "+landingSpeed.ToString("F1")+" m/s":
            (RecoveryDeployed?"安全回收":"低速着陆")+" · 接地 "+landingSpeed.ToString("F1")+" m/s";
    }
}
