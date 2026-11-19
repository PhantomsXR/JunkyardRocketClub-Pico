using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace XRObserver.Transport
{
    // Ephemeral room certificate; clients pin the complete SHA256 from the host's invite.
    // No global certificate bypass, account tokens or custom cryptographic algorithm.
    public sealed class ObserverTlsServer:IDisposable
    {
        readonly TcpListener listener;readonly X509Certificate2 certificate;
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly ConcurrentQueue<ObserverTlsConnection> accepted=new ConcurrentQueue<ObserverTlsConnection>();
        readonly object handshakeGate=new object();
        int handshakes,disposed;public readonly string Fingerprint;public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
        public int CreationThreadId {get;}=Thread.CurrentThread.ManagedThreadId;
        public static async Task<ObserverTlsServer> StartAsync(Func<X509Certificate2> certificateFactory,CancellationToken cancellation,int port=0)
        {
            cancellation.ThrowIfCancellationRequested();
            // Key generation, certificate import and listener setup use no Unity API.
            var ready=await Task.Run(()=>new ObserverTlsServer(certificateFactory,port),cancellation).ConfigureAwait(false);
            if(cancellation.IsCancellationRequested){ready.Dispose();cancellation.ThrowIfCancellationRequested();}
            return ready;
        }
        public ObserverTlsServer(Func<X509Certificate2> certificateFactory,int port=0)
        {
            certificate=certificateFactory();
            try{Fingerprint=Pin(certificate);listener=new TcpListener(IPAddress.Any,port);listener.Start(8);_ = AcceptLoop();}
            catch{listener?.Stop();certificate.Dispose();stop.Dispose();throw;}
        }
        public static string Pin(X509Certificate c){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(c.GetRawCertData())).Replace("-","").ToLowerInvariant();}
        async Task AcceptLoop()
        {
            try{while(!stop.IsCancellationRequested){var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);lock(handshakeGate){if(disposed!=0||handshakes>=8){client.Close();continue;}Interlocked.Increment(ref handshakes);}_ = Authenticate(client);}}
            catch(ObjectDisposedException){}catch(SocketException){}catch(InvalidOperationException){}
        }
        async Task Authenticate(TcpClient client)
        {
            try
            {
                var task=Task.Run(()=>{client.NoDelay=true;client.ReceiveTimeout=10000;client.SendTimeout=10000;var ssl=new SslStream(client.GetStream(),false);ssl.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);return ssl;});
                if(await Task.WhenAny(task,Task.Delay(10000,stop.Token)).ConfigureAwait(false)!=task){client.Close();try{await task.ConfigureAwait(false);}catch{}return;}
                var stream=await task.ConfigureAwait(false);if(stop.IsCancellationRequested){stream.Dispose();client.Close();return;}
                accepted.Enqueue(new ObserverTlsConnection(client,stream,65536));
            }
            catch(Exception e) when(e is IOException||e is AuthenticationException||e is SocketException||e is ObjectDisposedException||e is OperationCanceledException){client.Close();}
            finally{Interlocked.Decrement(ref handshakes);}
        }
        public bool TryAccept(out ObserverTlsConnection connection)=>accepted.TryDequeue(out connection);
        public void Dispose(){lock(handshakeGate){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();}while(accepted.TryDequeue(out var c))c.Dispose();/* Existing streams finish independently; certificate is released after pending handshakes. */_ = ReleaseCertificate();}
        async Task ReleaseCertificate(){while(Volatile.Read(ref handshakes)>0)await Task.Delay(20).ConfigureAwait(false);while(accepted.TryDequeue(out var c))c.Dispose();certificate.Dispose();stop.Dispose();}
    }
    public sealed class ObserverTlsConnection:IDisposable
    {
        const int MaxFrame=6*1024*1024;
        readonly TcpClient socket;readonly SslStream stream;int maximumFrame;int realtime;readonly ConcurrentQueue<byte[]> incoming=new ConcurrentQueue<byte[]>();
        readonly SemaphoreSlim write=new SemaphoreSlim(1,1);int queued,disposed,pendingWrites,realtimeFramesDropped;
        public int RealtimeFramesDropped=>Volatile.Read(ref realtimeFramesDropped);
        public int QueuedMessages=>Math.Max(0,Volatile.Read(ref queued));
        public bool Closed=>Volatile.Read(ref disposed)!=0;public string Error {get;private set;}
        internal ObserverTlsConnection(TcpClient client,SslStream channel,int limit=MaxFrame){maximumFrame=limit;socket=client;stream=channel;_ = ReadLoop();}
        public static Task<ObserverTlsConnection> Connect(string address,int port,string fingerprint,CancellationToken cancellation)=>Connect(address,port,fingerprint,cancellation,MaxFrame);
        public static async Task<ObserverTlsConnection> Connect(string address,int port,string fingerprint,CancellationToken cancellation,int receiveLimit)
        {
            if(receiveLimit<1||receiveLimit>MaxFrame)throw new ArgumentOutOfRangeException(nameof(receiveLimit));
            if(fingerprint==null||fingerprint.Length!=64||!System.Text.RegularExpressions.Regex.IsMatch(fingerprint,"^[a-f0-9]{64}$"))throw new ArgumentException("请粘贴房主完整邀请地址");
            var client=new TcpClient();
            try
            {
                using(cancellation.Register(()=>client.Close()))
                {
                    var connect=client.ConnectAsync(address,port);if(await Task.WhenAny(connect,Task.Delay(10000,cancellation)).ConfigureAwait(false)!=connect)throw new TimeoutException("局域网连接超时");await connect.ConfigureAwait(false);
                    var authenticate=Task.Run(()=>{client.NoDelay=true;client.ReceiveTimeout=10000;client.SendTimeout=10000;var ssl=new SslStream(client.GetStream(),false,(_,c,chain,errors)=>c!=null&&ObserverTlsServer.Pin(c)==fingerprint);ssl.AuthenticateAsClient("Unity XR Observer",null,SslProtocols.Tls12,false);return ssl;});
                    if(await Task.WhenAny(authenticate,Task.Delay(10000,cancellation)).ConfigureAwait(false)!=authenticate){client.Close();try{await authenticate.ConfigureAwait(false);}catch{}throw new TimeoutException("房间安全连接超时");}
                    var stream=await authenticate.ConfigureAwait(false);cancellation.ThrowIfCancellationRequested();return new ObserverTlsConnection(client,stream,receiveLimit);
                }
            }
            catch{client.Close();throw;}
        }
        // Voice sockets prefer the newest frame after a device stall. Control
        // connections retain their strict lossless queue and size limits.
        public void ConfigureRealtime(){Volatile.Write(ref maximumFrame,2048);Volatile.Write(ref realtime,1);}
        public bool TryReceive(out string json)
        {if(incoming.TryDequeue(out var bytes)){Interlocked.Decrement(ref queued);json=Encoding.UTF8.GetString(bytes);return true;}json=null;return false;}
        public async Task Send(string json)
        {
            if(Closed)throw new IOException("房间连接已断开");var bytes=Encoding.UTF8.GetBytes(json);if(bytes.Length==0||bytes.Length>MaxFrame)throw new InvalidDataException("消息过大");
            if(Interlocked.Increment(ref pendingWrites)>8){Interlocked.Decrement(ref pendingWrites);Dispose();throw new IOException("房间发送队列已满");}
            bool held=false;
            try
            {
                held=await write.WaitAsync(10000).ConfigureAwait(false);if(!held)throw new IOException("房间发送等待超时");if(Closed)throw new IOException("房间连接已断开");
                byte[] size=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(bytes.Length));
                var send=WritePacket(size,bytes);
                if(await Task.WhenAny(send,Task.Delay(10000)).ConfigureAwait(false)!=send){Dispose();try{await send.ConfigureAwait(false);}catch{}throw new IOException("房间发送超时");}
                await send.ConfigureAwait(false);
            }
            catch(Exception e) when(e is IOException||e is ObjectDisposedException||e is AuthenticationException){Error=e.Message;Dispose();throw;}
            finally{if(held)write.Release();Interlocked.Decrement(ref pendingWrites);}

        }
        async Task WritePacket(byte[] size,byte[] data)
        {
            if(Volatile.Read(ref realtime)!=0)
            {var packet=new byte[size.Length+data.Length];Buffer.BlockCopy(size,0,packet,0,size.Length);Buffer.BlockCopy(data,0,packet,size.Length,data.Length);await stream.WriteAsync(packet,0,packet.Length).ConfigureAwait(false);}
            else {await stream.WriteAsync(size,0,size.Length).ConfigureAwait(false);await stream.WriteAsync(data,0,data.Length).ConfigureAwait(false);}
            await stream.FlushAsync().ConfigureAwait(false);
        }
        async Task ReadLoop()
        {
            try
            {
                var size=new byte[4];while(!Closed){await ReadExactly(size).ConfigureAwait(false);int count=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(size,0));if(count<1||count>maximumFrame)throw new InvalidDataException("无效消息长度");if(Volatile.Read(ref realtime)!=0&&Volatile.Read(ref queued)>=16&&incoming.TryDequeue(out _)){Interlocked.Decrement(ref queued);Interlocked.Increment(ref realtimeFramesDropped);}if(Interlocked.Increment(ref queued)>32)throw new InvalidDataException("房间消息过多");var data=new byte[count];await ReadExactly(data).ConfigureAwait(false);incoming.Enqueue(data);}
            }
            catch(Exception e) when(e is IOException||e is ObjectDisposedException||e is AuthenticationException||e is SocketException){if(!Closed)Error=e.Message;Dispose();}
        }
        async Task ReadExactly(byte[] data){int offset=0;while(offset<data.Length){int n=await stream.ReadAsync(data,offset,data.Length-offset).ConfigureAwait(false);if(n<=0)throw new EndOfStreamException();offset+=n;}}
        public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;socket.Close();stream.Dispose();}
    }
}
