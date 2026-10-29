using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using UnityEngine;

namespace JunkyardRocketClub
{
    [Serializable] public sealed class HeightOnlineRankingSettings
    {
        public bool enabled;
        public string projectId,environment="development",endpoint="HeightRankings";
    }
    [Serializable] public sealed class HeightRankingTicket
    {
        public string runId,inputHash,flightId,challengeId;
        public int physicsVersion,period;
    }
    // One instance per workshop. SDK tasks return to Unity's synchronization context.
    public sealed class HeightOnlineRankingSource:IHeightRankingSource,IDisposable
    {
        [Serializable, UnityEngine.Scripting.Preserve] sealed class Envelope {public string json;}
        readonly HeightOnlineRankingSettings settings;
        readonly Dictionary<string,HeightRankingPage> cache=new Dictionary<string,HeightRankingPage>();
        readonly Dictionary<string,HeightRankingReceipt> receipts=new Dictionary<string,HeightRankingReceipt>();
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();readonly CancellationToken lifetimeToken;
        [Serializable] sealed class Outbox {public List<string> flights=new List<string>();}
        Outbox outbox;bool recovering;readonly HashSet<string> polling=new HashSet<string>(),recoveringFlights=new HashSet<string>();
        string JournalPath=>Path.Combine(Application.persistentDataPath,"height-ranking-outbox-"+settings.environment+"-"+identity+".json");
        Task ready;string identity;
        bool disposed;
        public event Action Changed;
        public string PlayerId=>UnityServices.State==ServicesInitializationState.Initialized&&AuthenticationService.Instance.IsSignedIn?AuthenticationService.Instance.PlayerId:null;
        public bool Configured=>settings!=null&&settings.enabled&&Application.cloudProjectId==settings.projectId;
        public HeightOnlineRankingSource(HeightOnlineRankingSettings configuration){settings=configuration;lifetimeToken=lifetime.Token;}
        public Task EnsureReadyAsync()=>ready??=Initialize();
        async Task Initialize()
        {
            if(!Configured)throw new InvalidOperationException("排行榜尚未连接到指定云项目");
            if(UnityServices.State!=ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(settings.environment).SetProfile(PlayerPrefs.GetString("JRC.OnlineProfile","default")));
            if(!AuthenticationService.Instance.IsSignedIn)await AuthenticationService.Instance.SignInAnonymouslyAsync();
            identity=AuthenticationService.Instance.PlayerId;
        }
        public async Task<T> CallAsync<T>(string operation,object payload,CancellationToken cancellation=default)
        {
            cancellation.ThrowIfCancellationRequested();lifetimeToken.ThrowIfCancellationRequested();
            await EnsureReadyAsync();cancellation.ThrowIfCancellationRequested();lifetimeToken.ThrowIfCancellationRequested();
            if(identity!=AuthenticationService.Instance.PlayerId)throw new InvalidOperationException("排行榜账号已切换，请重新打开");
            var response=await CloudCodeService.Instance.CallEndpointAsync<Envelope>(settings.endpoint,new Dictionary<string,object>{{"op",operation},{"payload",JsonUtility.ToJson(payload)}});
            cancellation.ThrowIfCancellationRequested();lifetimeToken.ThrowIfCancellationRequested();
            if(response==null||string.IsNullOrEmpty(response.json))throw new InvalidOperationException("排行榜回复为空");
            return JsonUtility.FromJson<T>(response.json);
        }
        [Serializable] sealed class ReadRequest {public int period,range;}
        public async Task<HeightRankingPage> ReadAsync(HeightRankingPeriod period,HeightRankingRange range,CancellationToken cancellation)
        {
            if(!Configured)return new HeightRankingPage{state=HeightRankingState.Unavailable};
            string key=period+"/"+range;
            try
            {
                await EnsureReadyAsync();ResumeOutbox();
                var page=await CallAsync<HeightRankingPage>("read",new ReadRequest{period=(int)period,range=(int)range},cancellation);
                cache[key]=JsonUtility.FromJson<HeightRankingPage>(JsonUtility.ToJson(page));return page;
            }
            catch(OperationCanceledException){throw;}
            catch
            {
                cancellation.ThrowIfCancellationRequested();lifetimeToken.ThrowIfCancellationRequested();ready=null;
                if(Application.internetReachability==NetworkReachability.NotReachable)
                {
                    if(cache.TryGetValue(key,out var previous)){var offline=JsonUtility.FromJson<HeightRankingPage>(JsonUtility.ToJson(previous));offline.state=HeightRankingState.Offline;return offline;}
                    return new HeightRankingPage{state=HeightRankingState.Offline};
                }
                return new HeightRankingPage{state=HeightRankingState.Error};
            }
        }
        [Serializable] sealed class PrepareRequest {public string flightId,challengeId;public int period;public SavedDesign design;}
        [Serializable] sealed class FlightRequest {public string flightId;}
        public async Task<HeightRankingTicket> PrepareAsync(FlightReport report,HeightRankingChallenge challenge,HeightRankingPeriod period)
        {
            if(report==null||report.design==null)throw new ArgumentException("缺少发射蓝图");
            return await CallAsync<HeightRankingTicket>("prepare",new PrepareRequest{flightId=report.flightId,challengeId=challenge.id,period=(int)period,design=report.design});
        }
        public async Task SubmitAsync(string flightId)
        {
            await EnsureReadyAsync();RememberFlight(flightId);
            try{await SendSubmission(flightId);}
            catch(OperationCanceledException){throw;}
            catch{_=Recover(flightId);throw;}
        }
        async Task SendSubmission(string flightId)
        {
            var receipt=await CallAsync<HeightRankingReceipt>("submit",new FlightRequest{flightId=flightId});
            receipts[flightId]=receipt;Changed?.Invoke();
            if(receipt.state==HeightRankingReceiptState.Pending)_=PollReceipt(flightId);
        }
        void LoadOutbox()
        {
            if(outbox!=null)return;
            try{outbox=File.Exists(JournalPath)?JsonUtility.FromJson<Outbox>(File.ReadAllText(JournalPath)):null;}catch{}
            outbox??=new Outbox();outbox.flights??=new List<string>();outbox.flights=outbox.flights.Where(x=>x!=null&&x.Length==32&&x.All(Uri.IsHexDigit)).Distinct().Reverse().Take(20).Reverse().ToList();
        }
        void RememberFlight(string flight)
        {
            LoadOutbox();if(!outbox.flights.Contains(flight))outbox.flights.Add(flight);outbox.flights=outbox.flights.Skip(Math.Max(0,outbox.flights.Count-20)).ToList();
            try{File.WriteAllText(JournalPath,JsonUtility.ToJson(outbox));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void ResumeOutbox()
        {
            if(recovering)return;recovering=true;LoadOutbox();
            foreach(var flight in outbox.flights)_=Recover(flight);
        }
        async Task Recover(string flight)
        {
            if(!recoveringFlights.Add(flight))return;
            try
            {
                for(int i=0;i<60&&!disposed;i++)
                {
                    await Task.Delay(i<5?2000:10000,lifetimeToken);
                    if(Application.internetReachability==NetworkReachability.NotReachable)continue;
                    try{await SendSubmission(flight);return;}
                    catch(OperationCanceledException){throw;}catch{ready=null;}
                }
            }
            catch(OperationCanceledException){}
            finally{recoveringFlights.Remove(flight);}
        }
        async Task PollReceipt(string flightId)
        {
            if(!polling.Add(flightId))return;
            try
            {
                for(int i=0;i<60&&!disposed;i++)
                {
                    await Task.Delay(i<5?2000:10000,lifetimeToken);
                    HeightRankingReceipt receipt;
                    try{receipt=await CallAsync<HeightRankingReceipt>("receipt",new FlightRequest{flightId=flightId},lifetimeToken);}
                    catch(OperationCanceledException){throw;}catch{continue;}
                    receipts[flightId]=receipt;Changed?.Invoke();if(receipt.state!=HeightRankingReceiptState.Pending)return;
                }
            }
            catch(OperationCanceledException){}
            finally{polling.Remove(flightId);}
        }
        public bool TryGetReceipt(string flightId,out HeightRankingReceipt receipt)=>receipts.TryGetValue(flightId??"",out receipt);
        public void Dispose(){if(disposed)return;disposed=true;lifetime.Cancel();lifetime.Dispose();Changed=null;}
    }
}
