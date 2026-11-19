using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace PhantomLab.Remote
{
    [Serializable]
    public sealed class RemoteSignal
    {
        public string type, payload, mid;
        public int line;
    }

    // TLS is pinned before the six-digit code is sent. No plaintext code, SDP or
    // ICE. All ingress queues, frame sizes, attempts and handshake times are bounded.
    public sealed class RemoteSignaling : IDisposable
    {
        public const int MaxMessage=96*1024;
        readonly ConcurrentQueue<RemoteSignal> incoming=new ConcurrentQueue<RemoteSignal>();
        readonly SemaphoreSlim writer=new SemaphoreSlim(1,1);
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        readonly object gate=new object();
        TcpListener listener;TcpClient socket,pending;SslStream stream;
        bool disposed,claimed;string remoteAddress;
        int failures;long blockedUntil;
        public int Port {get;private set;}
        public bool Connected {get;private set;}
        // Retain the authenticated peer address after the socket closes; queued work
        // must not read a mutable/disposed socket endpoint during codec startup.
        public string RemoteAddress {get{lock(gate)return remoteAddress;}}
        public string Error {get;private set;}
        public event Action<RemoteSignal> Message;
        public void Listen(X509Certificate2 certificate,string code,int port)
        {
            if(certificate==null||!certificate.HasPrivateKey||code==null||code.Length!=6)throw new ArgumentException("A private TLS certificate and six-digit pairing code are required.");
            listener=new TcpListener(IPAddress.Any,port);listener.Start(4);Port=((IPEndPoint)listener.LocalEndpoint).Port;
            _=Accept(certificate,code);
        }
        async Task Accept(X509Certificate2 certificate,string code)
        {
            while(!lifetime.IsCancellationRequested)
            {
                TcpClient candidate=null;SslStream tls=null;
                try
                {
                    candidate=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    lock(gate){if(claimed||DateTime.UtcNow.Ticks<blockedUntil){candidate.Dispose();continue;}pending=candidate;}
                    candidate.NoDelay=true;candidate.ReceiveTimeout=10000;candidate.SendTimeout=10000;
                    tls=new SslStream(candidate.GetStream(),false);
                    using var deadline=new CancellationTokenSource(10000);
                    using var registration=deadline.Token.Register(()=>candidate.Close());
                    await tls.AuthenticateAsServerAsync(certificate,false,SslProtocols.Tls12,false).ConfigureAwait(false);
                    var hello=await Read(tls,lifetime.Token).ConfigureAwait(false);
                    if(hello.type!="pair" || !RemoteInvite.Equal(hello.payload,code))
                    {
                        lock(gate){if(++failures>=5){blockedUntil=DateTime.UtcNow.AddMinutes(1).Ticks;failures=0;}}
                        throw new AuthenticationException("Incorrect pairing code.");
                    }
                    lock(gate){if(disposed)throw new ObjectDisposedException(nameof(RemoteSignaling));socket=candidate;stream=tls;pending=null;remoteAddress=((IPEndPoint)candidate.Client.RemoteEndPoint).Address.ToString();claimed=true;Connected=true;Error=null;}
                    deadline.CancelAfter(Timeout.Infinite);
                    await SendAsync(new RemoteSignal{type="paired"}).ConfigureAwait(false);
                    Enqueue(new RemoteSignal{type="paired"});
                    await Receive(tls).ConfigureAwait(false);
                }
                catch(Exception e) when(e is IOException||e is SocketException||e is AuthenticationException||e is ObjectDisposedException||e is OperationCanceledException)
                {if(!disposed && claimed)Fail(e.Message);}
                finally
                {
                    tls?.Dispose();candidate?.Dispose();
                    lock(gate){if(ReferenceEquals(socket,candidate)){socket=null;stream=null;Connected=false;claimed=false;}if(ReferenceEquals(pending,candidate))pending=null;}
                }
            }
        }
        public async Task Connect(RemoteInvite invite,string code)
        {
            if(invite==null||code==null||code.Length!=6)throw new ArgumentException("A trusted invite and pairing code are required.");
            var candidate=new TcpClient{NoDelay=true};lock(gate){pending=candidate;}
            try
            {
                using var deadline=new CancellationTokenSource(10000);
                using var registration=deadline.Token.Register(()=>candidate.Close());
                await candidate.ConnectAsync(invite.address,invite.port).ConfigureAwait(false);
                var tls=new SslStream(candidate.GetStream(),false,(sender,cert,chain,errors)=>cert!=null&&RemoteInvite.Equal(RemoteInvite.Fingerprint(cert),invite.fingerprint));
                lock(gate){stream=tls;socket=candidate;pending=null;}
                await tls.AuthenticateAsClientAsync("PhantomLab XR Remote",null,SslProtocols.Tls12,false).ConfigureAwait(false);
                await SendAsync(new RemoteSignal{type="pair",payload=code}).ConfigureAwait(false);
                var response=await Read(tls,lifetime.Token).ConfigureAwait(false);
                if(response.type!="paired")throw new AuthenticationException("Pairing rejected.");
                deadline.CancelAfter(Timeout.Infinite);lock(gate){remoteAddress=((IPEndPoint)candidate.Client.RemoteEndPoint).Address.ToString();Connected=true;}Enqueue(response);_=ReceiveClient(tls);
            }
            catch{candidate.Dispose();Dispose();throw;}
        }
        async Task ReceiveClient(SslStream tls)
        {try{await Receive(tls).ConfigureAwait(false);}catch(Exception e){if(!disposed)Fail(e.Message);}finally{Connected=false;tls.Dispose();socket?.Dispose();}}
        async Task Receive(SslStream tls)
        {while(!lifetime.IsCancellationRequested)Enqueue(await Read(tls,lifetime.Token).ConfigureAwait(false));}
        void Enqueue(RemoteSignal message)
        {if(incoming.Count>=64)throw new IOException("Signaling queue limit exceeded.");incoming.Enqueue(message);}
        void Fail(string error){Error=error;Connected=false;}
        public void Tick()
        {for(int i=0;i<16&&incoming.TryDequeue(out var message);i++)Message?.Invoke(message);}
        public void Send(RemoteSignal message)=>_=SendSafe(message);
        async Task SendSafe(RemoteSignal message)
        {try{await SendAsync(message).ConfigureAwait(false);}catch(Exception e){if(!disposed){Fail(e.Message);socket?.Close();}}}
        async Task SendAsync(RemoteSignal message)
        {
            var bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(message));
            if(bytes.Length>MaxMessage)throw new IOException("Signaling message too large.");
            await writer.WaitAsync(lifetime.Token).ConfigureAwait(false);
            try
            {
                var tls=stream??throw new IOException("Signaling is closed.");
                var size=new byte[]{(byte)(bytes.Length>>24),(byte)(bytes.Length>>16),(byte)(bytes.Length>>8),(byte)bytes.Length};
                await tls.WriteAsync(size,0,4,lifetime.Token).ConfigureAwait(false);
                await tls.WriteAsync(bytes,0,bytes.Length,lifetime.Token).ConfigureAwait(false);
            }
            finally{writer.Release();}
        }
        static async Task<RemoteSignal> Read(Stream source,CancellationToken token)
        {
            var header=new byte[4];await Exact(source,header,token).ConfigureAwait(false);
            int size=(header[0]<<24)|(header[1]<<16)|(header[2]<<8)|header[3];
            if(size<2||size>MaxMessage)throw new IOException("Invalid signaling frame length.");
            var bytes=new byte[size];await Exact(source,bytes,token).ConfigureAwait(false);
            RemoteSignal value;
            try{value=JsonUtility.FromJson<RemoteSignal>(new UTF8Encoding(false,true).GetString(bytes));}
            catch(Exception e){throw new IOException("Invalid signaling JSON.",e);}
            if(value==null||value.type==null||value.type.Length>32)throw new IOException("Invalid signaling message.");
            return value;
        }
        static async Task Exact(Stream source,byte[] bytes,CancellationToken token)
        {int offset=0;while(offset<bytes.Length){int count=await source.ReadAsync(bytes,offset,bytes.Length-offset,token).ConfigureAwait(false);if(count==0)throw new EndOfStreamException("Signaling peer closed.");offset+=count;}}
        public void Dispose()
        {
            lock(gate){if(disposed)return;disposed=true;lifetime.Cancel();Connected=false;listener?.Stop();socket?.Close();pending?.Close();stream?.Dispose();}
            while(incoming.TryDequeue(out _)){}Message=null;
        }
    }
}
