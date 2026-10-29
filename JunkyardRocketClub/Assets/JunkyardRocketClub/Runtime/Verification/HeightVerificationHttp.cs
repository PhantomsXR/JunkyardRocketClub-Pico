#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
namespace JunkyardRocketClub.Verification
{
    // This entire transport is excluded from PC / mobile clients.
    public class HeightVerificationHttp:IHeightVerificationTransport
    {
        readonly string environmentId,environmentName,credentialPath;
        [Serializable] sealed class Credentials {public string keyId,secret;}
        [Serializable] sealed class Token {public string accessToken;}
        [Serializable] sealed class Parameters {public string op,payload;}
        [Serializable] sealed class Body {public Parameters @params;}
        [Serializable] sealed class Output {public Envelope output;}
        [Serializable] sealed class Envelope {public string json;}
        string token;DateTime expires;
        public HeightVerificationHttp(string credentials=null,string environment=HeightVerificationWorker.Development,bool productionApproved=false)
        {
            if(environment!=HeightVerificationWorker.Development&&environment!="5230607f-f508-4795-9975-6d413d37cfb4")throw new InvalidOperationException("Unknown verifier environment");
            if(environment!=HeightVerificationWorker.Development&&!productionApproved)throw new InvalidOperationException("Production worker has not been approved");
            environmentId=environment;environmentName=environment==HeightVerificationWorker.Development?"development":"production";
            credentialPath=credentials??System.Environment.GetEnvironmentVariable("JRC_UGS_CREDENTIAL_FILE")??Path.GetFullPath(Path.Combine(Application.dataPath,"../../.local/leaderboard/service-account.json"));
        }
        async Task Authenticate(CancellationToken cancellation)
        {
            if(token!=null&&DateTime.UtcNow<expires)return;
            var credentials=JsonUtility.FromJson<Credentials>(File.ReadAllText(credentialPath));
            if(string.IsNullOrEmpty(credentials?.keyId)||string.IsNullOrEmpty(credentials.secret))throw new InvalidOperationException("Invalid verifier credentials");
            using(var request=new UnityWebRequest("https://services.api.unity.com/auth/v2/token-exchange?projectId="+HeightVerificationWorker.Project+"&environmentId="+environmentId,"POST"))
            {
                request.downloadHandler=new DownloadHandlerBuffer();request.SetRequestHeader("Authorization","Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials.keyId+":"+credentials.secret)));request.timeout=25;
                await Send(request,cancellation);token=JsonUtility.FromJson<Token>(request.downloadHandler.text).accessToken;
                if(string.IsNullOrEmpty(token))throw new InvalidOperationException("Verifier token exchange failed");expires=DateTime.UtcNow.AddMinutes(10);
            }
        }
        static async Task Send(UnityWebRequest request,CancellationToken cancellation)
        {
            var operation=request.SendWebRequest();
            while(!operation.isDone){if(cancellation.IsCancellationRequested){request.Abort();cancellation.ThrowIfCancellationRequested();}await Task.Delay(20,cancellation);}
            cancellation.ThrowIfCancellationRequested();
            if(request.result!=UnityWebRequest.Result.Success)throw new InvalidOperationException("UGS verifier HTTP "+request.responseCode+" "+request.error);
        }
        public Task<HeightVerificationJob> Call(string operation,HeightVerifierRequest payload,CancellationToken cancellation)=>Call<HeightVerificationJob>(operation,payload,cancellation);
        public async Task<T> Call<T>(string operation,object payload,CancellationToken cancellation=default)
        {
            await Authenticate(cancellation);
            using(var request=new UnityWebRequest("https://cloud-code.services.api.unity.com/v1/projects/"+HeightVerificationWorker.Project+"/scripts/HeightVerification","POST"))
            {
                request.downloadHandler=new DownloadHandlerBuffer();request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Body{@params=new Parameters{op=operation,payload=JsonUtility.ToJson(payload)}})));
                request.SetRequestHeader("Content-Type","application/json");request.SetRequestHeader("UnityEnvironment",environmentName);request.SetRequestHeader("Authorization","Bearer "+token);request.timeout=25;
                try{await Send(request,cancellation);}catch{if(request.responseCode==401){token=null;expires=default;}throw;}
                var result=JsonUtility.FromJson<Output>(request.downloadHandler.text);if(result?.output==null)throw new InvalidOperationException("Empty verifier response");return JsonUtility.FromJson<T>(result.output.json);
            }
        }
    }
}
#endif
