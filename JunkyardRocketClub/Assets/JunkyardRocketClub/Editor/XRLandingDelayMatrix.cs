#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable] sealed class LandingMatrixCase
        {public string bottle,fin,mode,error,pending,failure;public float pressure,peak,duration,contact=-1,delay=-1;public bool finished,outOfWorld;}
        [Serializable] sealed class LandingMatrix{public List<LandingMatrixCase> cases=new();}
        static async Task ProbeLandingMatrix(WorkshopSession source,SavedDesign template,bool baseline,Action<bool,string> check)
        {
            var metrics=new LandingMatrix();var catalog=source.shop.catalog;
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLandingDelay"));
            void Save()=>File.WriteAllText(Path.Combine(folder,baseline?"baseline-matrix.json":"fixed-matrix.json"),JsonUtility.ToJson(metrics,true));
            var begin=typeof(WorkshopSession).GetMethod("BeginMatchSimulation",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var bottle in catalog.Where(d=>d.kind==PartKind.Bottle))foreach(string fin in new[]{"F01","F03"})foreach(bool free in new[]{false,true})
            {
                var row=new LandingMatrixCase{bottle=bottle.id,fin=fin,mode=free?"free":"tabletop",pressure=bottle.strength*1.10f};metrics.cases.Add(row);
                var scene=SceneManager.CreateScene("Landing diagnostics "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                try
                {
                    var root=new GameObject("Reported landing design · isolated");root.SetActive(false);SceneManager.MoveGameObjectToScene(root,scene);var session=root.AddComponent<WorkshopSession>();session.enabled=false;
                    WorkshopLakeSurface lake=null;
                    if(free)
                    {var ground=new GameObject("Free MR simulation floor");SceneManager.MoveGameObjectToScene(ground,scene);ground.transform.position=new Vector3(0,-.05f,5.5f);ground.AddComponent<BoxCollider>().size=new Vector3(200,.1f,200);}
                    else {lake=WorkshopAssets.Active.matchWorld.InstantiateIn(scene,session);if(lake)lake.SimulationTime=0;}
                    var design=template.Copy();design.fill=.35f;design.preparedPressure=row.pressure;
                    if(!design.nodes.Any(n=>n.definitionId=="U08"))design.nodes.Add(new BuildNode{instanceId="landing-honeycomb",definitionId="U08",parentId="root",socket="body"});
                    foreach(var piece in design.pieces){var kind=catalog.First(p=>p.id==piece.id).kind;if(kind==PartKind.Bottle)piece.id=bottle.id;else if(kind==PartKind.Fin)piece.id=fin;}
                    RocketFlight flight;
                    try{flight=(RocketFlight)begin.Invoke(session,new object[]{design,catalog,null});}
                    catch(TargetInvocationException e){row.error=e.InnerException?.Message??e.Message;continue;}
                    // Match sessions have no inventory and construct core parts
                    // without Register; supply the same distinct runtime identities
                    // that a normal workshop assigns before testing its ledger.
                    for(int i=0;i<session.parts.Count;i++)session.parts[i].instanceNumber=i+1;
                    session.CurrentReport.materials=session.CaptureMaterialManifest();session.heightWorkshop.Build.BeginFlight();root.SetActive(true);await Frames(2);
                    var physics=session.bottle.gameObject.AddComponent<RocketPhysics>();physics.enabled=false;physics.Launch(session,flight,flight.CurrentSpec,lake,true);
                    var probe=session.bottle.gameObject.AddComponent<XRLandingDelayProbe>();probe.session=session;
                    int ticks=0;float step=HeightCareerRules.Active.fixedStep;
                    while(!flight.finished&&ticks<7200)
                    {
                        for(int i=0;i<96&&!flight.finished&&ticks<7200;i++)
                        {physics.SimulateStep(step,ticks*step);scene.GetPhysicsScene().Simulate(step);physics.Snapshot();ticks++;}
                        await Task.Yield();
                    }
                    row.peak=flight.peak;row.duration=flight.elapsed;row.finished=flight.finished;row.failure=flight.failure;row.outOfWorld=session.bottle.body.position.y<-.5f;
                    row.contact=session.CurrentReport.events.Where(e=>e.kind=="GROUND_CONTACT"||e.kind=="WATER_CONTACT").Select(e=>e.time).DefaultIfEmpty(probe.firstSupport).Min();
                    row.delay=row.contact<0?-1:row.duration-row.contact;
                    row.pending=string.Join(";",session.CurrentReport.materials.items.Where(i=>i.state==MaterialReturn.InFlight).Select(i=>i.definitionId));
                }
                finally{var unload=SceneManager.UnloadSceneAsync(scene);while(unload!=null&&!unload.isDone)await Task.Yield();Save();}
                if(!baseline&&string.IsNullOrEmpty(row.error))check(row.finished&&(row.contact>=0&&row.delay<2.25f||row.contact<0&&row.outOfWorld&&row.failure=="FLIGHT INTERRUPTED"),row.bottle+"/"+fin+"/"+row.mode+": contact settles promptly or a genuine out-of-world flight interrupts");
            }
            check(metrics.cases.Any(c=>c.delay>=0),"Isolated PhysX orange-pressure matrix records support contacts in both tabletop and Free MR");
        }
    }
}
#endif
