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
namespace JunkyardRocketClub.Multiplayer
{
    // Ephemeral room certificate; clients pin the complete SHA256 from the host's invite.
    // No global certificate bypass, account tokens or custom cryptographic algorithm.
    public sealed class HeightLanServer:IDisposable
    {
        readonly TcpListener listener;readonly X509Certificate2 certificate;
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly ConcurrentQueue<HeightLanConnection> accepted=new ConcurrentQueue<HeightLanConnection>();
        int handshakes,disposed;public readonly string Fingerprint;public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
        public HeightLanServer(int port=0)
        {
            certificate=HeightRoomCertificate.Create();
            Fingerprint=Pin(certificate);listener=new TcpListener(IPAddress.Any,port);listener.Start(8);_ = AcceptLoop();
        }
        public static string Pin(X509Certificate c){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(c.GetRawCertData())).Replace("-","").ToLowerInvariant();}
        async Task AcceptLoop()
        {
            try{while(!stop.IsCancellationRequested){var client=await listener.AcceptTcpClientAsync();if(Interlocked.Increment(ref handshakes)>8){Interlocked.Decrement(ref handshakes);client.Close();continue;}_ = Authenticate(client);}}
            catch(ObjectDisposedException){}catch(SocketException){}catch(InvalidOperationException){}
        }
        async Task Authenticate(TcpClient client)
        {
            try
            {
                var task=Task.Run(()=>{client.NoDelay=true;client.ReceiveTimeout=10000;client.SendTimeout=10000;var ssl=new SslStream(client.GetStream(),false);ssl.AuthenticateAsServer(certificate,false,SslProtocols.Tls12,false);return ssl;});
                if(await Task.WhenAny(task,Task.Delay(10000,stop.Token))!=task){client.Close();try{await task;}catch{}return;}
                var stream=await task;if(stop.IsCancellationRequested){stream.Dispose();client.Close();return;}
                accepted.Enqueue(new HeightLanConnection(client,stream,65536));
            }
            catch(Exception e) when(e is IOException||e is AuthenticationException||e is SocketException||e is ObjectDisposedException||e is OperationCanceledException){client.Close();}
            finally{Interlocked.Decrement(ref handshakes);}
        }
        public bool TryAccept(out HeightLanConnection connection)=>accepted.TryDequeue(out connection);
        public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();while(accepted.TryDequeue(out var c))c.Dispose();/* Existing streams finish independently; certificate is released after pending handshakes. */_ = ReleaseCertificate();}
        async Task ReleaseCertificate(){while(Volatile.Read(ref handshakes)>0)await Task.Delay(20);certificate.Dispose();stop.Dispose();}
    }
    public sealed class HeightLanConnection:IDisposable
    {
        const int MaxFrame=6*1024*1024;
        readonly TcpClient socket;readonly SslStream stream;readonly int maximumFrame;readonly ConcurrentQueue<byte[]> incoming=new ConcurrentQueue<byte[]>();
        readonly SemaphoreSlim write=new SemaphoreSlim(1,1);int queued,disposed,pendingWrites;
        public bool Closed=>Volatile.Read(ref disposed)!=0;public string Error {get;private set;}
        internal HeightLanConnection(TcpClient client,SslStream channel,int limit=MaxFrame){maximumFrame=limit;socket=client;stream=channel;_ = ReadLoop();}
        public static async Task<HeightLanConnection> Connect(string address,int port,string fingerprint,CancellationToken cancellation)
        {
            if(fingerprint==null||fingerprint.Length!=64||!System.Text.RegularExpressions.Regex.IsMatch(fingerprint,"^[a-f0-9]{64}$"))throw new ArgumentException("请粘贴房主完整邀请地址");
            var client=new TcpClient();
            try
            {
                using(cancellation.Register(()=>client.Close()))
                {
                    var connect=client.ConnectAsync(address,port);if(await Task.WhenAny(connect,Task.Delay(10000,cancellation))!=connect)throw new TimeoutException("局域网连接超时");await connect;
                    var authenticate=Task.Run(()=>{client.NoDelay=true;client.ReceiveTimeout=10000;client.SendTimeout=10000;var ssl=new SslStream(client.GetStream(),false,(_,c,chain,errors)=>c!=null&&HeightLanServer.Pin(c)==fingerprint);ssl.AuthenticateAsClient("JRC Friend Room",null,SslProtocols.Tls12,false);return ssl;});
                    if(await Task.WhenAny(authenticate,Task.Delay(10000,cancellation))!=authenticate){client.Close();try{await authenticate;}catch{}throw new TimeoutException("房间安全连接超时");}
                    var stream=await authenticate;cancellation.ThrowIfCancellationRequested();return new HeightLanConnection(client,stream);
                }
            }
            catch{client.Close();throw;}
        }
        public bool TryReceive(out string json)
        {if(incoming.TryDequeue(out var bytes)){Interlocked.Decrement(ref queued);json=Encoding.UTF8.GetString(bytes);return true;}json=null;return false;}
        public async Task Send(string json)
        {
            if(Closed)throw new IOException("房间连接已断开");var bytes=Encoding.UTF8.GetBytes(json);if(bytes.Length==0||bytes.Length>MaxFrame)throw new InvalidDataException("消息过大");
            if(Interlocked.Increment(ref pendingWrites)>8){Interlocked.Decrement(ref pendingWrites);Dispose();throw new IOException("房间发送队列已满");}
            bool held=false;
            try
            {
                held=await write.WaitAsync(10000);if(!held)throw new IOException("房间发送等待超时");if(Closed)throw new IOException("房间连接已断开");
                byte[] size=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(bytes.Length));
                var send=WritePacket(size,bytes);
                if(await Task.WhenAny(send,Task.Delay(10000))!=send){Dispose();try{await send;}catch{}throw new IOException("房间发送超时");}
                await send;
            }
            catch(Exception e) when(e is IOException||e is ObjectDisposedException||e is AuthenticationException){Error=e.Message;Dispose();throw;}
            finally{if(held)write.Release();Interlocked.Decrement(ref pendingWrites);}

        }
        async Task WritePacket(byte[] size,byte[] data){await stream.WriteAsync(size,0,size.Length);await stream.WriteAsync(data,0,data.Length);await stream.FlushAsync();}
        async Task ReadLoop()
        {
            try
            {
                var size=new byte[4];while(!Closed){await ReadExactly(size);int count=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(size,0));if(count<1||count>maximumFrame)throw new InvalidDataException("无效消息长度");if(Interlocked.Increment(ref queued)>32)throw new InvalidDataException("房间消息过多");var data=new byte[count];await ReadExactly(data);incoming.Enqueue(data);}
            }
            catch(Exception e) when(e is IOException||e is ObjectDisposedException||e is AuthenticationException||e is SocketException){if(!Closed)Error=e.Message;Dispose();}
        }
        async Task ReadExactly(byte[] data){int offset=0;while(offset<data.Length){int n=await stream.ReadAsync(data,offset,data.Length-offset);if(n<=0)throw new EndOfStreamException();offset+=n;}}
        public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;socket.Close();stream.Dispose();}
    }
}
