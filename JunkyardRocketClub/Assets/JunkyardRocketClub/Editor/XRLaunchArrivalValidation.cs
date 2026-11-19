#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        static void VerifyLaunchArrivalStages(WorkshopSession s,Action<bool,string> check)
        {
            var shader=Shader.Find("JRC/XR/Teleport Dissolve");
            check(shader&&shader.isSupported&&!UnityEditor.ShaderUtil.ShaderHasError(shader),"Multiplayer arrival reuses the supported existing teleport shader");
            var rocket=new GameObject("Arrival lifecycle fixture");rocket.transform.position=s.Tabletop.Board.position;
            XRPartGeometry.Create(s.shop.catalog.First(d=>d.kind==PartKind.Bottle),rocket.transform);
            var renderers=rocket.GetComponentsInChildren<Renderer>(true);var materials=renderers.ToDictionary(r=>r,r=>r.sharedMaterials);
            var slotBlock=new MaterialPropertyBlock();slotBlock.SetColor("_BaseColor",Color.magenta);renderers[0].SetPropertyBlock(slotBlock,0);
            var fin=XRPartGeometry.Create(s.shop.catalog.First(d=>d.kind==PartKind.Fin),rocket.transform);
            var finRenderer=fin.GetComponentInChildren<MeshRenderer>();
            var state=new HeightMatchSnapshot{phase=HeightMatchPhase.Buffering,deadline=25};int effects=s.Tabletop.Effects.TeleportCount;
            bool Restored()=>renderers.All(r=>!r.forceRenderingOff&&r.sharedMaterials.SequenceEqual(materials[r]));
            try
            {
                using(var arrival=new XRLaunchArrival(s.Tabletop,rocket.transform,"arrival-lifecycle"))
                {
                    arrival.Render(state,10,false,rocket.transform.position);
                    check(arrival.Pending&&renderers.All(r=>r.forceRenderingOff)&&s.Tabletop.Effects.TeleportCount==effects,"Buffered actors remain hidden instead of popping onto the launch pad");
                    state.phase=HeightMatchPhase.Countdown;state.deadline=13;arrival.Render(state,10,false,rocket.transform.position);
                    check(arrival.Active&&arrival.Dissolve==1&&renderers.All(r=>!r.forceRenderingOff&&r.sharedMaterials.All(m=>m.shader==shader)),"The shared countdown starts with the complete model dissolved at its final pad position");
                    var finProperties=new MaterialPropertyBlock();finRenderer.GetPropertyBlock(finProperties);
                    var finSize=finRenderer.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                    check(Mathf.Abs(finProperties.GetFloat("_DissolveDensity")*Mathf.Max(finSize.x,Mathf.Max(finSize.y,finSize.z))-72)<.001f,"Small imported fin meshes receive the same visible dissolve detail as the bottle");
                    renderers[0].GetPropertyBlock(slotBlock,0);check(slotBlock.GetFloat("_Dissolve")==1&&slotBlock.GetColor("_BaseColor")==Color.magenta,"A material-slot property block preserves its existing finish while joining the full-rocket dissolve");
                    arrival.Render(state,10.18,false,rocket.transform.position);float halfway=arrival.Dissolve;
                    check(halfway>.45f&&halfway<.55f,"Arrival progresses from the shared authority clock rather than a local coroutine");
                    arrival.Render(state,10.18,false,rocket.transform.position);
                    check(arrival.Dissolve==halfway&&s.Tabletop.Effects.TeleportCount==effects+1,"Repeated renders at the same timestamp neither restart arrival nor duplicate its particle pulse");
                    arrival.Render(state,10.37,false,rocket.transform.position);
                    check(!arrival.Active&&!arrival.Pending&&arrival.Dissolve==0&&Restored(),"Arrival restores the original bottle materials and visibility before flight");
                }
                foreach(var phase in new[]{HeightMatchPhase.Countdown,HeightMatchPhase.Flying,HeightMatchPhase.Results})
                {
                    state.phase=phase;
                    using(var late=new XRLaunchArrival(s.Tabletop,rocket.transform,"late-arrival"))late.Render(state,11,false,rocket.transform.position);
                    check(Restored()&&s.Tabletop.Effects.TeleportCount==effects+1,"Late/reconnected actors show their current state without replaying historical teleport: "+phase);
                }
                state.phase=HeightMatchPhase.Countdown;
                using(var replay=new XRLaunchArrival(s.Tabletop,rocket.transform,"review-arrival"))replay.Render(state,10,true,rocket.transform.position);
                check(Restored()&&s.Tabletop.Effects.TeleportCount==effects+1,"Replay inspection never triggers a launch arrival");
                using(var cancelled=new XRLaunchArrival(s.Tabletop,rocket.transform,"cancelled-arrival"))
                {state.phase=HeightMatchPhase.Closed;cancelled.Render(state,10,false,rocket.transform.position);}
                check(Restored(),"Leaving before countdown restores hidden renderers and cannot strand a dissolve material");
                using(var interrupted=new XRLaunchArrival(s.Tabletop,rocket.transform,"interrupted-arrival"))
                {
                    state.phase=HeightMatchPhase.Countdown;interrupted.Render(state,10.1,false,rocket.transform.position);
                    state.phase=HeightMatchPhase.Flying;interrupted.Render(state,10.2,false,rocket.transform.position);
                    check(Restored()&&!interrupted.Active,"An early flight transition finishes presentation immediately without delaying the shared flight");
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(rocket);}
        }
    }
}
#endif
