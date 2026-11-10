using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using JunkyardRocketClub.Verification;
namespace JunkyardRocketClub
{
    public sealed partial class WorkshopSession
    {
        internal RocketFlight BeginMatchSimulation(SavedDesign design,RocketPartDefinition[] catalog,RocketWeatherSnapshot weather=null)
        {
            enabled=false;shop=gameObject.AddComponent<WorkshopShop>();shop.enabled=false;shop.catalog=catalog;
            heightWorkshop=gameObject.AddComponent<HeightWorkshop>();heightWorkshop.SetupIsolatedMatch(this);
            gasId=design.gasId;fill=design.fill;pressure=design.preparedPressure;nozzleMode=design.nozzleMode;launchAngle=design.launchAngle;launchPower=design.power;
            liquid=WorkshopAssets.Active.liquids.First(l=>l.id==design.liquid);
            foreach(var piece in design.pieces.OrderBy(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Bottle?0:1))
            {
                var definition=catalog.First(d=>d.id==piece.id);
                var go=Instantiate(WorkshopAssets.Active.partPrefab,transform);var part=go.GetComponent<WorkshopPart>();part.Setup(definition,this,buildPosition);part.attached=true;part.slot=piece.slot;parts.Add(part);
                if(definition.kind==PartKind.Bottle){bottle=part;Place(part,transform,buildPosition,Quaternion.identity,false);}
                else
                {
                    Vector3 pos;Quaternion rot;
                    if(definition.kind==PartKind.Fin){pos=piece.position;rot=piece.rotation;}
                    else if(FindSlot(part,true,out pos,out rot)<0)throw new InvalidOperationException("Duplicate axial part");
                    installed.Add(part);Place(part,bottle.transform,pos,rot,true);
                }
            }
            if(!string.IsNullOrEmpty(design.tape)){tape=catalog.First(d=>d.id==design.tape);reinforced=true;}
            if(!heightWorkshop.Build.Restore(design.nodes))throw new InvalidOperationException("Invalid graph");
            if(!heightWorkshop.Build.Preflight(out var problem))throw new InvalidOperationException("Invalid graph: "+problem);
            foreach(var part in parts){foreach(var behaviour in part.GetComponentsInChildren<Behaviour>(true))behaviour.enabled=false;foreach(var renderer in part.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;}
            heightWorkshop.Build.enabled=false;
            var stand=GetComponent<WorkshopLaunchStand>();if(stand&&stand.Surfaces.Length>0)
            {
                var bounds=heightWorkshop.Build.LocalBounds();float lowest=float.PositiveInfinity;
                for(int i=0;i<8;i++){var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));lowest=Mathf.Min(lowest,(LaunchRotation*corner).y);}
                mountedLaunchPosition=new Vector3(0,Mathf.Max(1.1f,stand.Bounds.max.y-lowest+.025f),5.5f);
            }
            bottle.transform.SetPositionAndRotation(launchPosition,LaunchRotation);bottle.body.position=launchPosition;bottle.body.rotation=LaunchRotation;
            foreach(var part in parts)if(part!=bottle)part.SyncAssemblyPose();
            CurrentReport=new FlightReport{physicsVersion=FlightReport.CurrentPhysicsVersion,design=design.Copy()};phase=SessionPhase.Flying;
            var spec=WithWeather(Evaluate(),weather);if(spec.dryMass+spec.capacityLitres*fill*spec.liquidDensity>HeightCareerRules.Active.maximumMass)throw new InvalidOperationException("超过发射台质量上限");
            flight=new RocketFlight(spec);CurrentReport.launchSpec=spec;CurrentReport.launchMass=flight.CurrentMass;return flight;
        }
    }
}
namespace JunkyardRocketClub.Multiplayer
{
    public static class HeightMatchSimulation
    {
        public static async Task<HeightMatchReplay> Run(SavedDesign submitted,RocketPartDefinition[] catalog,HeightVerificationWorld world,string runId,CancellationToken cancellation,int budget=HeightMatchRules.Gold,RocketWeatherSnapshot weather=null)
        {
            var design=JsonUtility.FromJson<SavedDesign>(JsonUtility.ToJson(submitted));
            if(!HeightMatchRules.Validate(design,catalog,out var error,out _,budget))throw new InvalidOperationException(error);
            var output=new HeightMatchReplay{weather=weather?.Copy(),weatherHash=weather?.Hash,rootTape=design.tape,runId=runId,inputHash=HeightMatchRules.Hash(JsonUtility.ToJson(design))};
            var scene=SceneManager.CreateScene("Friend match "+runId,new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            try
            {
                var root=new GameObject("Friend match authority · isolated");root.SetActive(false);SceneManager.MoveGameObjectToScene(root,scene);var session=root.AddComponent<WorkshopSession>();session.enabled=false;
                var water=world.InstantiateIn(scene,session);if(water)water.SimulationTime=0;
                var random=UnityEngine.Random.state;RocketFlight flight;
                try{UnityEngine.Random.InitState(0);flight=session.BeginMatchSimulation(design,catalog,weather);}finally{UnityEngine.Random.state=random;}
                var tracked=session.parts.Where(p=>p.attached).ToArray();
                output.origin=session.launchPosition;
                output.tracks=tracked.Select((p,i)=>HeightMatchTrack.Capture(session,p,p==session.bottle?"root":session.heightWorkshop.Build.PartId(p)??"core-"+i)).ToArray();
                root.SetActive(true);var physics=session.bottle.gameObject.AddComponent<RocketPhysics>();physics.enabled=false;physics.Launch(session,flight,flight.CurrentSpec,water,true);
                // Sample the completed physics step, not an interpolated display transform. Attached
                // pieces follow the authoritative root pose; separated branches use their own body.
                HeightMatchPose Pose(WorkshopPart p)
                {
                    Vector3 position;Quaternion rotation;
                    if(p==session.bottle){position=p.body.position;rotation=p.body.rotation;}
                    else if(!p.flightDetached){position=session.bottle.body.position+session.bottle.body.rotation*p.MountPosition;rotation=session.bottle.body.rotation*p.assemblyRotation;}
                    else
                    {
                        var parent=p.transform.parent?p.transform.parent.GetComponent<Rigidbody>():null;
                        if(parent){position=parent.position+parent.rotation*p.transform.localPosition;rotation=parent.rotation*p.transform.localRotation;}
                        else {position=p.body.position;rotation=p.body.rotation;}
                    }
                    return new HeightMatchPose{detached=p.flightDetached,position=position-output.origin,rotation=rotation,liquid=p.definition.kind==PartKind.Bottle?Mathf.Clamp01(session.LiquidFractionFor(p)):0,visible=p.gameObject.activeSelf&&!(p==session.bottle&&flight.failure=="BOTTLE BURST")};
                }
                HeightMatchFrame Frame(float time)=>new HeightMatchFrame{time=time,height=Mathf.Max(-.5f,flight.position.y),waterThrust=flight.HasThrust?session.WaterThrust:0,gasThrust=flight.HasThrust?session.GasThrust:0,poses=tracked.Select(Pose).ToArray()};
                output.frames.Add(Frame(0));float next=1f/30;int ticks=0;float step=HeightCareerRules.Active.fixedStep;
                while(!flight.finished&&ticks<7200)
                {
                    for(int i=0;i<72&&!flight.finished&&ticks<7200;i++)
                    {cancellation.ThrowIfCancellationRequested();physics.SimulateStep(step,ticks*step);scene.GetPhysicsScene().Simulate(step);physics.Snapshot();ticks++;if(flight.elapsed>=next){output.frames.Add(Frame(flight.elapsed));next=flight.elapsed+(flight.elapsed<.5f?1f/30:.1f);}}
                    await Task.Yield();
                }
                if(!flight.finished||!float.IsFinite(flight.peak))throw new InvalidOperationException("比赛模拟未完成");
                output.duration=flight.elapsed;output.peak=flight.peak;output.score=HeightMatchRules.Quantize(flight.peak);output.failure=flight.failure;
                if(output.frames[output.frames.Count-1].time<output.duration)output.frames.Add(Frame(output.duration));
                output.events=session.CurrentReport.events.Select(e=>new FlightEvent{kind=e.kind,partId=e.partId,time=e.time,height=e.height}).ToList();HeightMatchReplayCodec.Validate(output);return output;
            }
            finally{var unload=SceneManager.UnloadSceneAsync(scene);while(unload!=null&&!unload.isDone)await Task.Yield();}
        }
    }
}
