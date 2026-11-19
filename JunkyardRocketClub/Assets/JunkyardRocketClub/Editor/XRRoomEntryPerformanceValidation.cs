using XRObserver.Transport;
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Diagnostics;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using JunkyardRocketClub.Multiplayer;
namespace JunkyardRocketClub.Editor
{
    public static partial class XRHologramEditor
    {
        [Serializable]sealed class RoomEntryTiming
        {public double synchronousCallMilliseconds,totalMilliseconds,maxEditorFrameGapMilliseconds;public int frames;public bool loadingVisible;}
        [Serializable]sealed class RoomEntryPerformanceReport
        {public double synchronousCertificateMilliseconds;public RoomEntryTiming join,create;public bool passed,headsetValidated,buildRun;}
        static async Task VerifyRoomEntryPerformance(WorkshopSession s,XRToolkitWorkshopUI ui,Action<bool,string> check)
        {
            var output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Design/XRRoomEntryPerformance"));Directory.CreateDirectory(output);
            var metrics=new RoomEntryPerformanceReport();var friends=s.heightWorkshop.Friends;var presence=s.Tabletop.GetComponent<XRTabletopPresence>();var voice=presence.Voice;bool capture=voice.CaptureAllowed;voice.CaptureAllowed=false;
            HeightLanSession authority=null,invalid=null,cancelled=null;
            async Task<RoomEntryTiming> Measure(Func<Task> action)
            {
                var timer=Stopwatch.StartNew();var entry=action();var result=new RoomEntryTiming{synchronousCallMilliseconds=timer.Elapsed.TotalMilliseconds};int frame=Time.frameCount;double previous=timer.Elapsed.TotalMilliseconds;
                while(!entry.IsCompleted)
                {
                    result.loadingVisible|=ui.RoomConnectionShowing&&ui.RoomConnectionSurface?.Visible==true;
                    if(timer.Elapsed.TotalSeconds>30)throw new TimeoutException("Room entry did not complete");
                    await Frames(1);double now=timer.Elapsed.TotalMilliseconds;result.maxEditorFrameGapMilliseconds=Math.Max(result.maxEditorFrameGapMilliseconds,now-previous);previous=now;
                }
                await entry;result.frames=Time.frameCount-frame;result.totalMilliseconds=timer.Elapsed.TotalMilliseconds;return result;
            }
            HeightLanSession Peer(string name){var peer=new GameObject(name).AddComponent<HeightLanSession>();peer.Configure(s.shop.catalog,WorkshopAssets.Active.matchWorld,Resources.Load<RocketWeatherLibrary>(RocketWeatherLibrary.Resource));return peer;}
            string Loopback(HeightLanSession net){var invite=new Uri(net.Invite);return HeightLanSession.MakeInvite("127.0.0.1",invite.Port,invite.AbsolutePath.Trim('/'));}
            try
            {
                // Reproduce the old RSA work once, under an isolated Editor fixture.
                var timer=Stopwatch.StartNew();using(var baseline=new ObserverTlsServer(XRObserver.Security.BouncyCastleObserverCertificate.Create))check(baseline.CreationThreadId==Thread.CurrentThread.ManagedThreadId,"The baseline reproduces synchronous room certificate initialization on the caller thread");metrics.synchronousCertificateMilliseconds=timer.Elapsed.TotalMilliseconds;
                authority=Peer("Entry performance authority");await authority.Host("性能房主","2468");await Until(()=>authority.Connected,"Authority did not connect",12);
                check(authority.TransportInitializedOffThread,"Both game and voice endpoints initialize off Unity's main thread before welcome");
                metrics.join=await Measure(()=>friends.Enter(false,Loopback(authority),"性能来宾","2468"));
                check(friends.Network.Connected&&authority.State.members.Count==2,"The real XR join path authenticates into the password-protected room");
                check(metrics.join.frames>=2&&metrics.join.loadingVisible,"Joining renders the existing tabletop loading status while asynchronous setup progresses");
                check(XRAvatarCatalog.PrepareAsync().IsCompleted&&XRAvatarParts.PrepareAsync().IsCompleted,"Avatar catalog and modular assets finish asynchronous preparation before room entry completes");
                authority.EnableVoice(true);await Until(()=>authority.VoiceConnected&&friends.Network.VoiceConnected,"Joined voice channels did not become ready",12);
                check(!voice.MicrophoneRunning,"Room entry and voice tests never open a real microphone");
                var pose=new XRTabletopPose{reference=1,avatarId="crew",headTracked=true,head=new Vector3(0,.6f,-.4f)};
                for(int i=0;i<8;i++){pose.sequence++;await authority.SendTabletopPose(pose);await Frames(2);}
                await Until(()=>presence.Avatars.TryGetValue(authority.ClientId,out var avatar)&&avatar.Fresh,"Remote avatar did not appear after async preparation",10);
                check(presence.AvatarCount==1&&!presence.Avatars.ContainsKey(friends.Network.ClientId)&&presence.Avatars[authority.ClientId].ArrivalCount==1,"The joined player sees one remote avatar with its original arrival, and no local avatar");
                friends.Leave();await Frames(8);authority.Dispose();UnityEngine.Object.Destroy(authority.gameObject);authority=null;
                metrics.create=await Measure(()=>friends.Enter(true,null,"性能创建","2468"));var host=friends.Network;
                check(host.Connected&&host.TransportInitializedOffThread,"The actual XR create path uses two worker-initialized TLS endpoints");
                check(metrics.create.frames>=2&&metrics.create.loadingVisible,"Creating renders the existing tabletop loading status before certificate work begins");
                check(metrics.create.synchronousCallMilliseconds<metrics.synchronousCertificateMilliseconds,"Click-to-async handoff returns before the old synchronous certificate cost");
                invalid=Peer("Wrong-password entry fixture");await invalid.Join(Loopback(host),"错误密码来宾","0000");await Until(()=>invalid.Failure!=null,"Wrong password was not rejected",10);
                check(invalid.Failure.Contains("密码")&&host.State.members.Count==1,"Async initialization preserves password rejection and room membership");invalid.Dispose();UnityEngine.Object.Destroy(invalid.gameObject);invalid=null;
                var endpoint=new Uri(Loopback(host));string pin=endpoint.AbsolutePath.Trim('/');pin=(pin[0]=='a'?"b":"a")+pin.Substring(1);bool rejected=false;
                using(var timeout=new CancellationTokenSource(8000))try{using(var wrong=await ObserverTlsConnection.Connect("127.0.0.1",endpoint.Port,pin,timeout.Token)){} }catch(AuthenticationException){rejected=true;}
                check(rejected&&host.Connected,"The transport still rejects the wrong full certificate pin without affecting the room");
                cancelled=Peer("Cancelled room creation fixture");var pending=cancelled.Host("取消创建");bool duplicate=false;
                try{await cancelled.Host("重复创建");}catch(InvalidOperationException){duplicate=true;}cancelled.Dispose();bool stopped=false;
                try{await pending;}catch(OperationCanceledException){stopped=true;}
                check(duplicate&&stopped&&!cancelled.IsHost,"Duplicate and cancelled asynchronous room creation cannot publish a late server");
                using(var draining=await ObserverTlsServer.StartAsync(XRObserver.Security.BouncyCastleObserverCertificate.Create,CancellationToken.None))
                {
                    var clients=new[]{new TcpClient(),new TcpClient(),new TcpClient()};
                    try
                    {
                        await Task.WhenAll(clients.Select(c=>c.ConnectAsync("127.0.0.1",draining.Port)));await Frames(3);draining.Dispose();
                        async Task<bool> Closed(TcpClient client)
                        {
                            try{var read=client.GetStream().ReadAsync(new byte[1],0,1);return await Task.WhenAny(read,Task.Delay(5000))==read&&await read==0;}
                            catch(IOException){return true;}catch(SocketException){return true;}
                        }
                        var closed=await Task.WhenAll(clients.Select(Closed));check(closed.All(v=>v),"Leaving during three in-flight TLS handshakes closes the pending sockets without publishing late peers");
                    }
                    finally{foreach(var client in clients)client.Dispose();}
                }
                metrics.passed=true;
            }
            finally
            {
                File.WriteAllText(Path.Combine(output,"network-diagnostics.txt"),string.Join("\n\n",new[]{authority,invalid,cancelled}.Where(p=>p).Select(p=>p.Diagnostics+" failure="+p.Failure+" spectator="+p.SpectatorHost?.Failure)));
                friends.Leave();foreach(var peer in new[]{authority,invalid,cancelled})if(peer){peer.Dispose();UnityEngine.Object.Destroy(peer.gameObject);}voice.CaptureAllowed=capture;
                File.WriteAllText(Path.Combine(output,"metrics.json"),JsonUtility.ToJson(metrics,true));
            }
        }
    }
}
#endif
