#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;

namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        const string SceneScaleSocketsValidation="JRC.XR.SceneScaleSocketsValidation";
        static readonly string ScaleSocketOutput=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRSceneScaleAndSockets"));
        [Serializable]sealed class SceneScalePhysicsReport
        {public float referenceModelScale,onePlayerModelScale,fourPlayerModelScale,trajectoryScale,peakOnePlayer,peakFourPlayers,durationOnePlayer,durationFourPlayers,peakAngled,peakLowWater,maxPositionError,visibleApogeeMetres,visibleLaunchMetresPerSecond,previousVisibleLaunchMetresPerSecond;public bool physicsUnchanged;}
        static void ConfigureSceneFlightScale()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before saving scene scale.");
            var layout=UnityEngine.Object.FindAnyObjectByType<XRAssemblySceneLayout>();if(!layout)throw new InvalidOperationException("Open the XR assembly scene first.");
            layout.launchDisplayScale=.12f;layout.flightDistanceScale=.025f;EditorUtility.SetDirty(layout);
            if(PrefabUtility.IsPartOfPrefabInstance(layout))PrefabUtility.RecordPrefabInstancePropertyModifications(layout);
            EditorSceneManager.MarkSceneDirty(layout.gameObject.scene);EditorSceneManager.SaveScene(layout.gameObject.scene);
        }
        static async Task VerifySceneScalePhysics(WorkshopSession s,Action<bool,string> check)
        {
            Directory.CreateDirectory(ScaleSocketOutput);var table=s.Tabletop;var layout=table.Layout;var arena=layout.GetComponent<XRSharedArenaLayout>();
            var original=s.CaptureDesign();var baseDesign=HeightMatchRules.Starter(s.shop.catalog);float gravity=Physics.gravity.y,step=Time.fixedDeltaTime;
            var report=new SceneScalePhysicsReport{referenceModelScale=layout.launchDisplayScale};
            var palette=table.Workspace.UI.ActivePalette;
            check(new[]{XRUIColorRole.SocketAvailable,XRUIColorRole.SocketCandidate,XRUIColorRole.SocketReady}.All(role=>palette.Resolve(role,false,false).maxColorComponent>.5f),"Existing editable palettes supply visible available, candidate and ready socket colours for OST");
            arena.SetParticipants(new[]{1});report.onePlayerModelScale=layout.FlightModelScale;report.trajectoryScale=layout.FlightDistanceScale;
            float normalized=layout.FlightModelScale/arena.EffectiveWidthMetres;
            for(int count=1;count<=4;count++)
            {
                arena.SetParticipants(Enumerable.Range(1,count).ToArray());
                check(Mathf.Abs(layout.FlightModelScale/arena.EffectiveWidthMetres-normalized)<.00001f,"Launch rocket follows the actual landscape scale for "+count+" players");
                check(Mathf.Abs(layout.FlightModelScale/layout.FlightDistanceScale-4.8f)<.001f,"Model readability and travel compression keep the same ratio for "+count+" players");
            }
            report.fourPlayerModelScale=layout.FlightModelScale;arena.SetParticipants(new[]{1});
            var baseline=await HeightMatchSimulation.Run(baseDesign,s.shop.catalog,WorkshopAssets.Active.matchWorld,"mr-scale-one",CancellationToken.None);
            arena.SetParticipants(new[]{1,2,3,4});
            var resized=await HeightMatchSimulation.Run(baseDesign,s.shop.catalog,WorkshopAssets.Active.matchWorld,"mr-scale-four",CancellationToken.None);
            report.peakOnePlayer=baseline.peak;report.peakFourPlayers=resized.peak;report.durationOnePlayer=baseline.duration;report.durationFourPlayers=resized.duration;
            float launchSpeed=baseline.frames.Zip(baseline.frames.Skip(1),(a,b)=>b.time<=.5f?Mathf.Max(0,b.poses[0].position.y-a.poses[0].position.y)/(b.time-a.time):0).Max();
            report.visibleLaunchMetresPerSecond=launchSpeed*report.trajectoryScale;report.previousVisibleLaunchMetresPerSecond=launchSpeed*.009375f*report.onePlayerModelScale/layout.launchDisplayScale;report.visibleApogeeMetres=baseline.peak*report.trajectoryScale;
            check(report.visibleLaunchMetresPerSecond>report.previousVisibleLaunchMetresPerSecond*2.6f&&report.visibleApogeeMetres>.7f&&report.visibleApogeeMetres<1.2f,"The standard launch has 2.67 times the previous visible takeoff speed and a readable tabletop apogee near one metre");
            report.maxPositionError=baseline.frames.Zip(resized.frames,(a,b)=>Vector3.Distance(a.poses[0].position,b.poses[0].position)).DefaultIfEmpty(0).Max();
            report.physicsUnchanged=Mathf.Abs(baseline.peak-resized.peak)<.001f&&Mathf.Abs(baseline.duration-resized.duration)<.001f&&report.maxPositionError<.001f;
            check(report.physicsUnchanged&&baseline.frames.Count==resized.frames.Count,"Changing tabletop scenery size leaves real physics, peak, flight time and sampled trajectory unchanged");
            check(baseline.peak>.4f&&baseline.events.Any(e=>e.kind=="APOGEE")&&baseline.events.Any(e=>e.kind=="LANDED"||e.kind=="WATER_CONTACT"),"The shared real-scale physics ascends, reaches apogee and makes a recorded surface contact");
            var angled=baseDesign.Copy();angled.launchAngle=8;var lowWater=baseDesign.Copy();lowWater.fill=.15f;
            var angleResult=await HeightMatchSimulation.Run(angled,s.shop.catalog,WorkshopAssets.Active.matchWorld,"mr-angle",CancellationToken.None);
            var waterResult=await HeightMatchSimulation.Run(lowWater,s.shop.catalog,WorkshopAssets.Active.matchWorld,"mr-water",CancellationToken.None);
            report.peakAngled=angleResult.peak;report.peakLowWater=waterResult.peak;
            check(float.IsFinite(angleResult.peak)&&float.IsFinite(waterResult.peak)&&angleResult.duration>0&&waterResult.duration>0,"Angled and low-water configurations complete the same Rigidbody solver without scaling mass, gravity or pressure");
            check(Physics.gravity.y==gravity&&Time.fixedDeltaTime==step&&s.CaptureDesign().pieces.Count==original.pieces.Count,"Scale verification preserves global gravity, solver timestep and the user's current assembly");
            arena.SetParticipants(new[]{1});File.WriteAllText(Path.Combine(ScaleSocketOutput,"physics.json"),JsonUtility.ToJson(report,true));
            var powered=new XRTabletopFlight(s,table.Board,"jet-test","jet test",baseline,-1,Color.white);
            try
            {
                var thrust=baseline.frames.First(frame=>frame.waterThrust>.001f);powered.Render(thrust.time,50,true,true,s.rig.view,true);
                var jet=powered.PresentationRoot.GetComponentsInChildren<ParticleSystem>().Single();jet.Simulate(.08f,true,false,true);
                check(powered.JetRate>0&&jet.particleCount>0&&jet.main.startLifetime.constantMax<.2f,"Actual recorded water thrust produces a short, visible jet at the miniature nozzle");
                CaptureUsabilityDetail(s,"powered-miniature-jet",powered.MarkerPosition,new Vector3(.12f,.10f,-.22f),ScaleSocketOutput,55);
                var coast=baseline.frames.First(frame=>frame.time>thrust.time+.5f&&frame.waterThrust<=.001f&&frame.gasThrust<=.001f);
                powered.Render(coast.time,50,true,true,s.rig.view,true);check(powered.JetRate==0,"The miniature jet stops when actual water and gas propulsion end");
            }
            finally{powered.Dispose();}
            // Use two identical root positions with different attitudes. A pure rotation
            // must not lift or translate the displayed centre of the rocket in midair.
            var clip=new HeightMatchReplay{duration=3,tracks=new[]{new HeightMatchTrack{id="root",definitionId="B01"}},frames=new System.Collections.Generic.List<HeightMatchFrame>()};
            for(int i=0;i<3;i++)clip.frames.Add(new HeightMatchFrame{time=i,height=i==0?0:10,poses=new[]{new HeightMatchPose{position=i==0?Vector3.zero:new Vector3(2,10,1),rotation=Quaternion.Euler(0,0,i==2?90:0)}}});
            var flight=new XRTabletopFlight(s,table.Board,"projection-test","projection test",clip,-1,Color.white);
            try
            {
                flight.Render(0,50,false,true,s.rig.view,false);var launch=flight.MarkerPosition;flight.Render(1,50,false,true,s.rig.view,false);var upright=flight.MarkerPosition;
                check(Vector3.Distance(upright-launch,table.Board.TransformVector(new Vector3(2,10,1)*flight.DistanceDisplayScale))<.00001f,"Airborne position maps the actual 3D displacement with a fixed launch datum");
                flight.Render(2,50,false,true,s.rig.view,false);check(Vector3.Distance(flight.MarkerPosition,upright)<.00001f,"Turning a rocket sideways does not artificially raise its centre during flight");
                flight.Render(1,50,true,true,s.rig.view,false);check(Vector3.Distance(flight.MarkerPosition,upright)<.00001f,"Scrubbing an older replay without a contact event keeps airborne poses above the ground until its end");
            }
            finally{flight.Dispose();}
            await Frames(5);
        }
    }
}
#endif
