#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
namespace JunkyardRocketClub.Verification
{
    [Serializable] public sealed class HeightVerificationHostSettings
    {
        public bool enabled=false,productionApproved=false;
        public string projectId=HeightVerificationWorker.Project,environmentId=HeightVerificationWorker.Development,credentialFile,checkpointFile,environmentHash;
    }
    // Future dedicated-server scene entry. No automatic execution in the Editor or a client.
    public sealed class HeightVerificationHost:MonoBehaviour
    {
        public WorkshopAssets assets;public HeightVerificationWorld world;
        CancellationTokenSource lifetime;
#if UNITY_SERVER
        async void Start()
        {
            try
            {
                var file=System.Environment.GetEnvironmentVariable("JRC_VERIFIER_CONFIG");
                if(string.IsNullOrEmpty(file))throw new InvalidOperationException("JRC_VERIFIER_CONFIG is required");
                var settings=JsonUtility.FromJson<HeightVerificationHostSettings>(File.ReadAllText(file));
                await Run(settings,Application.exitCancellationToken);
            }
            catch(OperationCanceledException){}
            catch(Exception e){Debug.LogError("Verifier stopped: "+e.GetType().Name);Application.Quit(1);}
        }
#endif
        public async Task Run(HeightVerificationHostSettings settings,CancellationToken cancellation)
        {
            if(lifetime!=null)throw new InvalidOperationException("Verifier is already running");
            if(settings?.enabled!=true||settings.projectId!=HeightVerificationWorker.Project||!assets||!world)throw new InvalidOperationException("Verifier host is disabled or incomplete");
            if(settings.environmentHash!=world.revision&&settings.environmentHash!=world.revision+":world:"+world.contentHash)throw new InvalidOperationException("World revision mismatch");
            if(string.IsNullOrEmpty(settings.checkpointFile)||!Path.IsPathRooted(settings.checkpointFile)||string.IsNullOrEmpty(settings.credentialFile)||!Path.IsPathRooted(settings.credentialFile))throw new InvalidOperationException("Explicit external credential and checkpoint paths are required");
            var connection=new HeightVerificationHttp(settings.credentialFile,settings.environmentId,settings.productionApproved);
            var previous=WorkshopAssets.Active;WorkshopAssets.Active=assets;
            var catalog=gameObject.AddComponent<HeightPartCatalog>();
            lifetime=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            try
            {
                var parts=catalog.Load(assets.parts);
                var versions=new HeightVerifierCapabilities{physicsVersion=FlightReport.CurrentPhysicsVersion,catalogHash=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightParts").text),rulesHash=HeightVerificationHash.Text(Resources.Load<TextAsset>("HeightCareerRules").text),environmentHash=settings.environmentHash};
                var worker=new HeightVerificationWorker(connection,new HeightVerificationSimulation(world,parts),new HeightVerificationJournal(settings.checkpointFile),versions,settings.projectId,settings.environmentId);
                await worker.RunContinuously(lifetime.Token);
            }
            finally{lifetime.Dispose();lifetime=null;Destroy(catalog);WorkshopAssets.Active=previous;}
        }
        public void Stop()=>lifetime?.Cancel();
        void OnDestroy()=>Stop();
    }
}
#endif
