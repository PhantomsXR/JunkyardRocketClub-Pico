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
        [Serializable] sealed class LandingContactEdge{public string name,state;public bool finished;public float duration;}
        [Serializable] sealed class LandingContactEdges{public List<LandingContactEdge> cases=new();}
        static async Task VerifyLandingContactEdges(WorkshopSession source,SavedDesign template,bool baseline,Action<bool,string> check)
        {
            var results=new LandingContactEdges();var begin=typeof(WorkshopSession).GetMethod("BeginMatchSimulation",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(string name in new[]{"sleeping-main-contact","airborne-stationary","sleeping-detached-fin","floating-detached-fin","out-of-world-fin"})
            {
                var result=new LandingContactEdge{name=name};results.cases.Add(result);
                var scene=SceneManager.CreateScene(name+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                try
                {
                    var floor=new GameObject("Edge case physical floor");SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.05f,5.5f);floor.AddComponent<BoxCollider>().size=new Vector3(200,.1f,200);
                    var root=new GameObject("Landing contact regression");root.SetActive(false);SceneManager.MoveGameObjectToScene(root,scene);var s=root.AddComponent<WorkshopSession>();s.enabled=false;
                    var design=template.Copy();design.fill=.35f;design.preparedPressure=48;
                    var flight=(RocketFlight)begin.Invoke(s,new object[]{design,source.shop.catalog,null});
                    for(int i=0;i<s.parts.Count;i++)s.parts[i].instanceNumber=i+1;
                    s.CurrentReport.materials=s.CaptureMaterialManifest();s.heightWorkshop.Build.BeginFlight();root.SetActive(true);await Frames(2);
                    var body=s.bottle.body;float step=HeightCareerRules.Active.fixedStep;
                    if(name=="sleeping-main-contact"||name=="airborne-stationary")
                    {
                        var physics=s.bottle.gameObject.AddComponent<RocketPhysics>();physics.enabled=false;physics.Launch(s,flight,flight.CurrentSpec,null,true);flight.StopThrustAtContact();flight.elapsed=.1f;flight.peak=5;
                        if(baseline)typeof(RocketPhysics).GetField("landingShapes",BindingFlags.Instance|BindingFlags.NonPublic)?.SetValue(physics,Array.Empty<Collider>());
                        Physics.SyncTransforms();for(int i=0;i<3;i++){physics.SimulateStep(step,i*step);scene.GetPhysicsScene().Simulate(step);physics.Snapshot();}
                        if(name=="sleeping-main-contact")
                        {
                            float low=body.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger&&c.attachedRigidbody==body).Min(c=>c.bounds.min.y);
                            floor.transform.position=new Vector3(0,low-.05f,5.5f);Physics.SyncTransforms();
                        }
                        else {body.position+=Vector3.up*5;Physics.SyncTransforms();}
                        for(int i=0;i<220&&!flight.finished;i++)
                        {physics.SimulateStep(step,i*step);if(i>2)body.Sleep();scene.GetPhysicsScene().Simulate(step);physics.Snapshot();}
                        result.finished=flight.finished;result.duration=flight.elapsed;result.state=string.Join(";",s.CurrentReport.events.Select(e=>e.kind));
                        var debugShapes=body.GetComponentsInChildren<Collider>().Where(c=>c.enabled&&!c.isTrigger&&c.attachedRigidbody==body).ToArray();
                        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLandingDelay/sleeping-support-state.txt")),"finished="+flight.finished+" settling="+physics.IsSettling+" events="+result.state+" body="+body.position+" transform="+body.transform.position+" velocity="+body.linearVelocity+"\n"+string.Join("\n",debugShapes.Select(c=>c.name+"/"+c.GetType().Name+" bounds="+c.bounds+" layer="+c.gameObject.layer)));
                        if(!baseline)check(name=="airborne-stationary"?!flight.finished&&!s.CurrentReport.events.Any(e=>e.kind=="GROUND_CONTACT"):flight.finished&&s.CurrentReport.landed&&s.CurrentReport.events.Any(e=>e.kind=="GROUND_CONTACT"),name=="airborne-stationary"?"Low velocity in midair never substitutes for a physical ground support":"A supported sleeping rocket settles even when contact callbacks ended before the landing gate opened");
                    }
                    else
                    {
                        body.isKinematic=true;body.transform.position=body.position+Vector3.up*10;body.position=body.transform.position;
                        var fin=s.parts.First(p=>p.definition.kind==PartKind.Fin);fin.flightDetached=true;fin.transform.SetParent(s.transform,true);var rb=fin.body;rb.isKinematic=false;rb.useGravity=true;rb.detectCollisions=true;
                        var box=fin.GetComponent<Collider>();float bottom=box.bounds.min.y;var position=rb.position+Vector3.up*(name=="out-of-world-fin"?-2-rb.position.y:.001f-bottom);fin.transform.position=position;rb.position=position;Physics.SyncTransforms();
                        if(name=="sleeping-detached-fin")for(int i=0;i<20;i++)scene.GetPhysicsScene().Simulate(step);
                        if(name=="sleeping-detached-fin"){floor.transform.position=new Vector3(0,box.bounds.min.y-.05f,5.5f);Physics.SyncTransforms();for(int i=0;i<2;i++)scene.GetPhysicsScene().Simulate(step);}
                        WorkshopLakeSurface water=null;
                        if(name=="floating-detached-fin")
                        {
                            floor.SetActive(false);var lakeObject=new GameObject("Floating material water");SceneManager.MoveGameObjectToScene(lakeObject,scene);water=lakeObject.AddComponent<WorkshopLakeSurface>();water.SimulationTime=1;
                            var at=new Vector3(WorkshopLakeSurface.Centre.x,0,WorkshopLakeSurface.Centre.y);at.y=water.HeightAt(at,1)+.02f;fin.transform.position=at;rb.position=at;rb.linearVelocity=Vector3.zero;Physics.SyncTransforms();
                        }
                        var tracker=fin.gameObject.AddComponent<MaterialReturnBody>();tracker.Setup(s,new[]{fin},water);
                        for(int i=0;i<80;i++){rb.Sleep();if(!baseline)tracker.Tick(1+i*step);scene.GetPhysicsScene().Simulate(step);}
                        var item=s.CurrentReport.materials.items.Single(i=>i.id==s.MaterialPartId(fin));result.state=item.state.ToString();result.finished=item.state!=MaterialReturn.InFlight;
                        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLandingDelay/"+name+"-state.txt")),result.state+" body="+rb.position+" bounds="+box.bounds+" floor="+floor.transform.position);
                        if(!baseline)check(name=="out-of-world-fin"?item.state==MaterialReturn.Lost:item.state==MaterialReturn.Recovered&&(name!="floating-detached-fin"||item.reason=="落水打捞"),"Detached material resolves physical ground/water contact or out-of-world loss without blocking the main landing: "+name);
                    }
                }
                finally{var unload=SceneManager.UnloadSceneAsync(scene);while(unload!=null&&!unload.isDone)await Task.Yield();}
            }
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRLandingDelay",baseline?"baseline-edge-contacts.json":"fixed-edge-contacts.json"));File.WriteAllText(output,JsonUtility.ToJson(results,true));
            if(baseline)check(results.cases.Count==5,"Callback-only baseline records missed sleeping/floating contacts and detached out-of-world material");
        }
    }
}
#endif
