#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.Threading;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace JunkyardRocketClub.Verification
{
    [Serializable] public sealed class HeightSimulationResult
    {public int score,repetitions=2;public float repeatSpread;public float[] peaks;public string failure;}
    public interface IHeightVerificationSimulator
    {Task<HeightSimulationResult> Run(HeightVerificationJob job,CancellationToken cancellation);}
    public sealed class HeightVerificationSimulation:IHeightVerificationSimulator
    {
        readonly HeightVerificationWorld world;readonly RocketPartDefinition[] catalog;
        public HeightVerificationSimulation(HeightVerificationWorld snapshot,RocketPartDefinition[] parts){world=snapshot;catalog=parts;}
        public async Task<HeightSimulationResult> Run(HeightVerificationJob job,CancellationToken cancellation)
        {
            if(job.physicsVersion!=FlightReport.CurrentPhysicsVersion||job.catalogHash!=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightParts").text)||job.rulesHash!=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightCareerRules").text)||(job.environmentHash!=world.revision&&job.environmentHash!=world.revision+":world:"+world.contentHash)||Application.unityVersion!="6000.6.5f1")throw new InvalidOperationException("Verifier version mismatch");
            if(job.inputHash!=HeightVerificationHash.Text(job.inputJson))throw new HeightInvalidSimulationException("invalid_blueprint");
            SavedDesign design;
            try{design=JsonUtility.FromJson<SavedDesign>(job.inputJson);}catch{throw new HeightInvalidSimulationException("invalid_blueprint");}
            if(design?.saved!=true||design.version!=1||design.nodes==null||design.nodes.Count!=0||design.pieces==null||design.pieces.Count<2||design.pieces.Count>16||!new[]{"air","nitrogen"}.Contains(design.gasId)||design.liquid!="water"||!float.IsFinite(design.fill)||design.fill<.02f||design.fill>.85f||!float.IsFinite(design.preparedPressure)||design.preparedPressure<12||design.preparedPressure>48||!float.IsFinite(design.launchAngle)||design.launchAngle<0||design.launchAngle>15||!float.IsFinite(design.power)||design.power<.45f||design.power>.85f||design.nozzleMode<0||design.nozzleMode>2)throw new HeightInvalidSimulationException("invalid_blueprint");
            var pool=new[]{"B01","B02","N01","F01","F02","P01","P02"};
            if(design.pieces.Any(p=>p==null||!pool.Contains(p.id))||design.pieces.Count(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Bottle)!=1||design.pieces.Count(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Nozzle)!=1||design.pieces.Count(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Nose)>1||(!string.IsNullOrEmpty(design.tape)&&design.tape!="R01"))throw new HeightInvalidSimulationException("invalid_blueprint");
            var fins=design.pieces.Where(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Fin).ToArray();
            var bottle=catalog.First(d=>d.id==design.pieces.First(p=>catalog.First(d=>d.id==p.id).kind==PartKind.Bottle).id);
            if(fins.Length>12||fins.Select(p=>p.slot).Distinct().Count()!=fins.Length||fins.Any(p=>!p.freePose||p.slot<0||p.slot>99||!float.IsFinite(p.position.sqrMagnitude)||!float.IsFinite(p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w)||new Vector2(p.position.x,p.position.z).magnitude<.025f||new Vector2(p.position.x,p.position.z).magnitude>.16f||p.position.y< -bottle.height*.4f-.001f||p.position.y>bottle.height*.26f+.001f||p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w<.99f||p.rotation.x*p.rotation.x+p.rotation.y*p.rotation.y+p.rotation.z*p.rotation.z+p.rotation.w*p.rotation.w>1.01f))throw new HeightInvalidSimulationException("invalid_blueprint");
            if(design.pieces.Sum(p=>catalog.First(d=>d.id==p.id).buildCost)+(!string.IsNullOrEmpty(design.tape)?catalog.First(d=>d.id==design.tape).buildCost:0)>60)throw new HeightInvalidSimulationException("invalid_blueprint");
            var result=new HeightSimulationResult{peaks=new float[2]};
            for(int repetition=0;repetition<2;repetition++)
            {
                cancellation.ThrowIfCancellationRequested();
                var scene=SceneManager.CreateScene("Independent verification "+Guid.NewGuid().ToString("N"),new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                try
                {
                    var root=new GameObject("Independent verification context");root.SetActive(false);SceneManager.MoveGameObjectToScene(root,scene);
                    var session=root.AddComponent<WorkshopSession>();session.enabled=false;
                    var water=world.InstantiateIn(scene,session);if(water)water.SimulationTime=0;
                    var random=UnityEngine.Random.state;RocketFlight flight;
                    try{UnityEngine.Random.InitState(0);flight=session.BeginVerification(design,catalog);}
                    finally{UnityEngine.Random.state=random;}
                    root.SetActive(true);
                    var physics=session.bottle.gameObject.AddComponent<RocketPhysics>();physics.enabled=false;
                    physics.Launch(session,flight,session.Evaluate(),water,true);
                    float step=HeightCareerRules.Active.fixedStep;int ticks=0;
                    while(!flight.finished&&ticks<7200)
                    {
                        for(int i=0;i<72&&!flight.finished&&ticks<7200;i++)
                        {cancellation.ThrowIfCancellationRequested();physics.SimulateStep(step,ticks*step);scene.GetPhysicsScene().Simulate(step);physics.Snapshot();ticks++;}
                        await Task.Yield();
                    }
                    if(!flight.finished||!float.IsFinite(flight.peak)||flight.peak<0)throw new HeightInvalidSimulationException("invalid_simulation");
                    result.peaks[repetition]=flight.peak;
                }
                finally
                {
                    var unload=SceneManager.UnloadSceneAsync(scene);while(unload!=null&&!unload.isDone)await Task.Yield();
                }
            }
            result.repeatSpread=Mathf.Abs(result.peaks[0]-result.peaks[1]);result.score=(int)Math.Round(result.peaks[0]*10,MidpointRounding.AwayFromZero);
            if(result.repeatSpread>.05f||result.score!=(int)Math.Round(result.peaks[1]*10,MidpointRounding.AwayFromZero))throw new HeightInvalidSimulationException("inconsistent_simulation");
            return result;
        }
    }
    public static class HeightVerificationHash
    {
        public static string Text(string value)
        {using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();}
    }
}
#endif
