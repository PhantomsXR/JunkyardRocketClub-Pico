using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading;
namespace PhantomLab.Remote.Native
{
    // Bounded LAN media channel. RTP is authenticated/encrypted by libSRTP;
    // RTCP PLI requests an IDR after deadline loss rather than decoding broken P frames.
    public sealed class NativeTransport : IDisposable
    {
        readonly UdpClient udp;readonly SrtpContext video,feedback;readonly uint videoSsrc,feedbackSsrc;readonly bool sender;
        readonly object gate=new object();readonly Queue<EncodedVideoFrame> frames=new Queue<EncodedVideoFrame>();
        readonly RtpH264.Reassembler assembler=new RtpH264.Reassembler();readonly Thread reader,writer;readonly AutoResetEvent available=new AutoResetEvent(false),videoAvailable=new AutoResetEvent(false);
        readonly TrackingPackets.Reassembler trackingAssembler=new TrackingPackets.Reassembler();byte[] outgoingTracking,incomingTracking;ushort trackingSequence;
        readonly int bitrate;IPEndPoint peer;volatile bool stopped;bool waitForKey;ushort sequence;long lastPli;int receivedVideoFrames,queuedVideoDrops;
        public volatile bool KeyframeRequested;public string Error {get;private set;}public int LostFrames=>assembler.LostFrames;
        public int ReceivedVideoFrames=>Volatile.Read(ref receivedVideoFrames);public int QueuedVideoDrops=>Volatile.Read(ref queuedVideoDrops);
        public int LocalPort=>((IPEndPoint)udp.Client.LocalEndPoint).Port;
        public NativeTransport(bool sender,byte[] mediaKey,byte[] feedbackKey,uint videoSsrc,uint feedbackSsrc,int bitrate,int localPort=0,UdpClient socket=null)
        {
            this.sender=sender;this.videoSsrc=videoSsrc;this.feedbackSsrc=feedbackSsrc;this.bitrate=bitrate;
            try
            {
            udp=socket??new UdpClient(new IPEndPoint(IPAddress.Any,localPort));udp.Client.ReceiveTimeout=50;udp.Client.ReceiveBufferSize=2*1024*1024;udp.Client.SendBufferSize=256*1024;
            video=new SrtpContext(mediaKey,videoSsrc,sender);feedback=new SrtpContext(feedbackKey,feedbackSsrc,!sender);
            reader=new Thread(Read){IsBackground=true,Name="PhantomLab SRTP receive"};reader.Start();
            writer=new Thread(sender?(ThreadStart)Write:WriteTracking){IsBackground=true,Name=sender?"PhantomLab RTP pace":"PhantomLab tracking send"};writer.Start();
            }
            catch
            {
                stopped=true;udp?.Close();available.Set();if(reader?.IsAlive==true)reader.Join(2000);if(writer?.IsAlive==true)writer.Join(2000);
                video?.Dispose();feedback?.Dispose();available.Dispose();videoAvailable.Dispose();throw;
            }
        }
        public void SetPeer(string address,int port)
        {
            if(!IPAddress.TryParse(address,out var ip))throw new ArgumentException("Media peer address is unavailable or invalid.");
            if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
            if(ip.AddressFamily!=AddressFamily.InterNetwork)throw new ArgumentException("Native LAN media requires an IPv4 peer.");
            if(port<1||port>65535)throw new ArgumentOutOfRangeException(nameof(port),"Invalid media UDP port.");
            lock(gate)peer=new IPEndPoint(ip,port);
        }
        public void SendTracking(byte[] snapshot)
        {if(sender)throw new InvalidOperationException();if(snapshot==null||snapshot.Length>TrackingPackets.MaxBytes)throw new ArgumentException("Invalid tracking snapshot.");lock(gate)outgoingTracking=snapshot;available.Set();}
        public bool TryReadTracking(out byte[] snapshot){lock(gate){snapshot=incomingTracking;incomingTracking=null;return snapshot!=null;}}
        void WriteTracking()
        {
            try{while(!stopped){byte[] snapshot;IPEndPoint target;lock(gate){snapshot=outgoingTracking;outgoingTracking=null;target=peer;}if(snapshot==null||target==null){available.WaitOne(20);continue;}
                foreach(var packet in TrackingPackets.Encode(snapshot,feedbackSsrc,ref trackingSequence)){if(stopped)break;var bytes=new byte[packet.Length+256];Buffer.BlockCopy(packet,0,bytes,0,packet.Length);int size=packet.Length;if(!feedback.Transform(bytes,ref size))throw new InvalidOperationException("Tracking protection failed.");udp.Send(bytes,size,target);}}}
            catch(Exception e){if(!stopped)Error=e.Message;}
        }
        public void Enqueue(EncodedVideoFrame frame)
        {
            if(!sender)throw new InvalidOperationException();
            lock(gate)
            {
                if(frames.Count>=2){frames.Clear();waitForKey=true;KeyframeRequested=true;}
                if(waitForKey&&!frame.keyframe)return;if(frame.keyframe)waitForKey=false;frames.Enqueue(frame);
            }
            available.Set();
        }
        public bool TryRead(out EncodedVideoFrame frame){lock(gate){frame=frames.Count>0?frames.Dequeue():null;return frame!=null;}}
        public void WaitForVideo(int milliseconds){if(!stopped)videoAvailable.WaitOne(milliseconds);}
        void Write()
        {
            try
            {
                while(!stopped)
                {
                    EncodedVideoFrame frame;IPEndPoint target;
                    lock(gate){frame=frames.Count>0?frames.Dequeue():null;target=peer;}
                    if(frame==null||target==null){available.WaitOne(20);continue;}
                    var packets=RtpH264.Packetize(frame,videoSsrc,ref sequence);long began=Stopwatch.GetTimestamp();
                    double duration=Math.Min(.005,frame.bytes.Length*8d/Math.Max(1,bitrate));
                    for(int i=0;i<packets.Count&&!stopped;i++)
                    {
                        double due=i*duration/packets.Count;while(!stopped&&(Stopwatch.GetTimestamp()-began)/(double)Stopwatch.Frequency<due)Thread.Sleep(1);
                        var b=new byte[packets[i].Length+256];Buffer.BlockCopy(packets[i],0,b,0,packets[i].Length);int count=packets[i].Length;
                        if(!video.Transform(b,ref count))throw new InvalidOperationException("SRTP video protection failed.");udp.Send(b,count,target);
                    }
                }
            }
            catch(Exception e){if(!stopped)Error=e.Message;}
        }
        void Read()
        {
            try
            {
                while(!stopped)
                {
                    byte[] input;IPEndPoint source=new IPEndPoint(IPAddress.Any,0);
                    try{input=udp.Receive(ref source);}catch(SocketException e)when(e.SocketErrorCode==SocketError.TimedOut||e.SocketErrorCode==SocketError.WouldBlock){if(!sender){assembler.Expire(Now());if(assembler.NeedsKeyframe)RequestKeyframe();}continue;}
                    IPEndPoint target;lock(gate)target=peer;
                    if(target==null||!source.Equals(target)||input.Length<12||input.Length>1500)continue;
                    int size=input.Length;
                    if(sender)
                    {
                        if(input[0]==0x81&&input[1]==206){if(feedback.Transform(input,ref size,true)&&size==12&&RtpH264.U32(input,4)==feedbackSsrc&&RtpH264.U32(input,8)==videoSsrc)KeyframeRequested=true;}
                        else if(input[0]==0x80&&(input[1]&127)==97&&feedback.Transform(input,ref size)){var snapshot=trackingAssembler.Push(input,size,feedbackSsrc,Now());if(snapshot!=null)lock(gate)incomingTracking=snapshot;}
                        continue;
                    }
                    if(!video.Transform(input,ref size))continue;
                    var frame=assembler.Push(input,size,videoSsrc,Now());if(assembler.NeedsKeyframe)RequestKeyframe();
                    if(frame==null)continue;Interlocked.Increment(ref receivedVideoFrames);
                    lock(gate)
                    {
                        // Wi-Fi can deliver several complete frames in one burst. A
                        // two-frame limit turned ordinary jitter into an IDR stall.
                        // Consume immediately; this is a ceiling, not a playout delay.
                        if(frames.Count>=8||frames.Count>0&&frame.ptsUs-frames.Peek().ptsUs>100000){Interlocked.Add(ref queuedVideoDrops,frames.Count);frames.Clear();waitForKey=true;}
                        if(waitForKey&&!frame.keyframe){Interlocked.Increment(ref queuedVideoDrops);RequestKeyframe();continue;}if(frame.keyframe)waitForKey=false;frames.Enqueue(frame);
                    }
                    videoAvailable.Set();
                }
            }
            catch(Exception e){if(!stopped)Error=e.Message;}
        }
        static double Now()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
        public void RequestKeyframe()
        {
            if(sender||stopped)return;long now=Stopwatch.GetTimestamp();if(now-Interlocked.Read(ref lastPli)<Stopwatch.Frequency/4)return;Interlocked.Exchange(ref lastPli,now);
            IPEndPoint target;lock(gate)target=peer;if(target==null)return;
            var b=new byte[268];b[0]=0x81;b[1]=206;RtpH264.Put16(b,2,2);RtpH264.Put32(b,4,feedbackSsrc);RtpH264.Put32(b,8,videoSsrc);int count=12;
            if(feedback.Transform(b,ref count,true))try{udp.Send(b,count,target);}catch(SocketException){if(!stopped)throw;}
        }
        public void Dispose()
        {
            if(stopped)return;stopped=true;udp.Close();available.Set();videoAvailable.Set();reader.Join(2000);writer?.Join(2000);video.Dispose();feedback.Dispose();available.Dispose();videoAvailable.Dispose();lock(gate){frames.Clear();outgoingTracking=incomingTracking=null;}
        }
    }
}
