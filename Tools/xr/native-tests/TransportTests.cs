using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using PhantomLab.Remote.Native;
class Program
{
 static int checks;
 static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);}
 static EncodedVideoFrame Frame(uint id,bool key=true,int size=6000)=>new EncodedVideoFrame{id=id,ptsUs=id*16667L+1,keyframe=key,bytes=new byte[]{0,0,0,1,(byte)(key?0x65:0x41)}.Concat(Enumerable.Repeat((byte)0x38,size)).ToArray()};
 static EncodedVideoFrame Feed(RtpH264.Reassembler r,EncodedVideoFrame f,double now=0,bool reverse=false){ushort seq=65534;var packets=RtpH264.Packetize(f,123,ref seq);if(reverse)packets.Reverse();EncodedVideoFrame output=null;foreach(var b in packets)output=r.Push(b,b.Length,123,now)??output;return output;}
 static void Main(){
  var r=new RtpH264.Reassembler();var first=Frame(1);var got=Feed(r,first,reverse:true);Check(got!=null&&got.bytes.SequenceEqual(first.bytes)&&got.ptsUs==first.ptsUs&&got.id==1,"FU-A reordered roundtrip + sequence wrap");
  Check(Feed(r,first)==null,"Duplicate access unit rejected");Check(Feed(r,Frame(2,false))!=null,"Sequential P frame");
  Check(Feed(r,Frame(4,false))==null&&r.NeedsKeyframe,"Gap discards dependent P frame");Check(Feed(r,Frame(5))!=null&&!r.NeedsKeyframe,"IDR recovers loss");
  ushort seq=0;var packets=RtpH264.Packetize(Frame(6),123,ref seq);r.Push(packets[0],packets[0].Length,123,0);r.Expire(.101);Check(r.PendingCount==0&&r.NeedsKeyframe,"Incomplete access unit deadline");
  var wrap=new RtpH264.Reassembler();Check(Feed(wrap,Frame(uint.MaxValue))!=null&&Feed(wrap,Frame(0,false))!=null,"Frame ID wrap");
  var multi=Frame(9);multi.bytes=new byte[]{0,0,0,1,0x67,0x12,0x34,0x56,0,0,1,0x68,0x78,0,0,0,1}.Concat(multi.bytes.Skip(4)).ToArray();
  var result=Feed(new RtpH264.Reassembler(),multi);Check(result!=null&&RtpH264.Nals(result.bytes).Count==3,"SPS PPS IDR access unit");
  var bounded=new RtpH264.Reassembler();for(uint id=1;id<20;id++){var p=RtpH264.Packetize(Frame(id),123,ref seq)[0];bounded.Push(p,p.Length,123,0);}Check(bounded.PendingCount<=3,"Bounded frame assemblies");
  var random=new Random(421);for(int i=0;i<20000;i++){var b=new byte[random.Next(0,1500)];random.NextBytes(b);bounded.Push(b,b.Length,123,1);}Check(true,"Malformed RTP fuzz");
  var bad=RtpH264.Packetize(Frame(20),123,ref seq);bad[1][RtpH264.Header+1]^=1;EncodedVideoFrame invalid=null;foreach(var p in bad)invalid=bounded.Push(p,p.Length,123,2)??invalid;Check(invalid==null,"FU-A type mutation rejected");
  var posed=Frame(100);posed.view=new VideoFrameView{origin=0xffff0001,trackingSequence=123,x=0,y=.38268343f,z=0,w=.9238795f};var posedResult=Feed(new RtpH264.Reassembler(),posed,reverse:true);Check(posedResult!=null&&posedResult.view!=null&&posedResult.view.Same(posed.view)&&posedResult.bytes.SequenceEqual(posed.bytes),"Frame pose and AU survive reordered RTP together");
  var wrongPose=RtpH264.Packetize(posed,123,ref seq);RtpH264.Put32(wrongPose[1],40,124);var poseAssembler=new RtpH264.Reassembler();EncodedVideoFrame mismatched=null;foreach(var p in wrongPose)mismatched=poseAssembler.Push(p,p.Length,123,0)??mismatched;Check(mismatched==null,"Mixed tracking IDs cannot bind to a video frame");
  byte[] Snapshot(uint id,int size=2000){var b=new byte[size];random.NextBytes(b);b[0]=1;for(int j=0;j<4;j++){b[j+1]=(byte)(1>>(8*j));b[j+5]=(byte)(id>>(8*j));}return b;}
  var snapshot=Snapshot(1);var tr=new TrackingPackets.Reassembler();ushort tq=65534;var parts=TrackingPackets.Encode(snapshot,456,ref tq);parts.Reverse();byte[] rebuilt=null;foreach(var p in parts)rebuilt=tr.Push(p,p.Length,456,0)??rebuilt;Check(rebuilt!=null&&rebuilt.SequenceEqual(snapshot),"Reordered tracking fragments and packet sequence wrap");
  Check(tr.Push(parts[0],parts[0].Length,456,0)==null,"Old tracking replay filtered");
  var rollover=new TrackingPackets.Reassembler();foreach(uint id in new[]{uint.MaxValue,0u}){rebuilt=null;foreach(var p in TrackingPackets.Encode(Snapshot(id,4096),456,ref tq))rebuilt=rollover.Push(p,p.Length,456,0)??rebuilt;Check(rebuilt!=null,"Tracking frame wrap and maximum bounded snapshot");}
  for(int i=0;i<10000;i++){var b=new byte[random.Next(0,1500)];random.NextBytes(b);tr.Push(b,b.Length,456,1);}Check(true,"Malformed tracking RTP fuzz");
  byte[] key=Enumerable.Range(1,30).Select(v=>(byte)v).ToArray(),fb=Enumerable.Range(31,30).Select(v=>(byte)v).ToArray();
  using(var tx=new SrtpContext(key,123,true))using(var rx=new SrtpContext(key,123,false)){
   var original=RtpH264.Packetize(Frame(1),123,ref seq)[0];var data=new byte[original.Length+256];original.CopyTo(data,0);int n=original.Length;Check(tx.Transform(data,ref n)&&n>original.Length,"SRTP protect");Check(!data.Skip(RtpH264.Header).Take(original.Length-RtpH264.Header).SequenceEqual(original.Skip(RtpH264.Header)),"Payload encrypted");var replay=(byte[])data.Clone();int replayLen=n;
   var tamper=(byte[])data.Clone();tamper[RtpH264.Header]^=1;int tn=n;Check(!rx.Transform(tamper,ref tn),"SRTP tampering rejected");Check(rx.Transform(data,ref n)&&data.Take(n).SequenceEqual(original),"SRTP decrypt exact bytes");Check(!rx.Transform(replay,ref replayLen),"SRTP replay rejected");
  }
  using(var tx=new SrtpContext(fb,456,true))using(var rx=new SrtpContext(fb,456,false)){var b=new byte[268];b[0]=0x81;b[1]=206;RtpH264.Put16(b,2,2);RtpH264.Put32(b,4,456);RtpH264.Put32(b,8,123);int n=12;Check(tx.Transform(b,ref n,true)&&rx.Transform(b,ref n,true)&&n==12,"SRTCP PLI roundtrip");}
  using(var tx=new NativeTransport(true,key,fb,123,456,15000000))using(var rx=new NativeTransport(false,key,fb,123,456,15000000)){
   tx.SetPeer("::ffff:127.0.0.1",rx.LocalPort);rx.SetPeer("127.0.0.1",tx.LocalPort);rx.RequestKeyframe();var sw=Stopwatch.StartNew();while(!tx.KeyframeRequested&&sw.ElapsedMilliseconds<2000)Thread.Sleep(1);Check(tx.KeyframeRequested,"UDP authenticated PLI reaches encoder");
   for(uint id=1;id<=120;id++){var f=Frame(id,id==1);tx.Enqueue(f);sw.Restart();EncodedVideoFrame output=null;while(sw.ElapsedMilliseconds<1000&&!rx.TryRead(out output))Thread.Sleep(1);Check(output!=null&&output.bytes.SequenceEqual(f.bytes)&&output.ptsUs==f.ptsUs&&output.id==id,"UDP SRTP frame "+id);}
   for(uint id=1;id<=30;id++){var state=Snapshot(id,id%2==0?4096:2000);rx.SendTracking(state);sw.Restart();byte[] received=null;while(sw.ElapsedMilliseconds<1000&&!tx.TryReadTracking(out received))Thread.Sleep(1);Check(received!=null&&received.SequenceEqual(state),"Encrypted tracking uplink "+id);}
   int mainId=Thread.CurrentThread.ManagedThreadId,feedThread=mainId;var fedIds=new List<uint>();string producerError=null;
   using(var pump=new NativeVideoFeed(rx,Frame(120),frame=>{feedThread=Thread.CurrentThread.ManagedThreadId;lock(fedIds)fedIds.Add(frame.id);return 1;},null))
   {
    var producer=new Thread(()=>{try{for(uint id=121;id<=150;id++){tx.Enqueue(Frame(id,id==121));Thread.Sleep(17);}}catch(Exception e){producerError=e.Message;}});producer.Start();
    // Deliberately do not service the receiver from this (Unity-like) thread.
    Thread.Sleep(700);producer.Join();sw.Restart();while(pump.FedFrames<31&&sw.ElapsedMilliseconds<1000)Thread.Sleep(1);
    Check(producerError==null&&pump.Error==null,"Background video feed threads healthy");
    Check(feedThread!=mainId&&pump.FedFrames==31,"Compressed decoder feed continues while the main thread is stalled");
    lock(fedIds)Check(fedIds.SequenceEqual(Enumerable.Range(120,31).Select(x=>(uint)x)),"Background decoder feed preserves access-unit order including first IDR");
    Check(rx.ReceivedVideoFrames==150&&rx.QueuedVideoDrops==0,"Receive counters distinguish network completion and queue drops");
   }
   int afterClose;lock(fedIds)afterClose=fedIds.Count;tx.Enqueue(Frame(151));Thread.Sleep(40);lock(fedIds)Check(fedIds.Count==afterClose,"Disposing feed stops decoder access before native teardown");
   Check(rx.TryRead(out var pending)&&pending.id==151,"Drain frame after feed shutdown");
   // Reproduce a Wi-Fi delivery burst while the consumer is briefly descheduled.
   // Preserve all dependent pictures; the former two-frame queue requested IDR.
   for(uint id=152;id<=157;id++){tx.Enqueue(Frame(id,false));sw.Restart();while(rx.ReceivedVideoFrames<id&&sw.ElapsedMilliseconds<1000)Thread.Sleep(1);Check(rx.ReceivedVideoFrames==id,"Burst access unit received "+id);}
   var burstIds=new List<uint>();while(rx.TryRead(out var burst))burstIds.Add(burst.id);
   Check(burstIds.SequenceEqual(Enumerable.Range(152,6).Select(x=>(uint)x))&&rx.QueuedVideoDrops==0,"Six-frame Wi-Fi burst preserves the dependency chain without added playout wait");
   tx.KeyframeRequested=false;
   for(uint id=158;id<=166;id++){tx.Enqueue(Frame(id,false));sw.Restart();while(rx.ReceivedVideoFrames<id&&sw.ElapsedMilliseconds<1000)Thread.Sleep(1);}
   sw.Restart();while(!tx.KeyframeRequested&&sw.ElapsedMilliseconds<1000)Thread.Sleep(1);
   Check(rx.QueuedVideoDrops>0&&tx.KeyframeRequested&&!rx.TryRead(out _),"Backlog beyond 100ms remains bounded and requests IDR instead of decoding broken P frames");
   tx.Enqueue(Frame(167));sw.Restart();EncodedVideoFrame recovered=null;while(sw.ElapsedMilliseconds<1000&&!rx.TryRead(out recovered))Thread.Sleep(1);
   Check(recovered!=null&&recovered.id==167&&recovered.keyframe,"Fresh IDR recovers an excessive backlog");
   Check(tx.Error==null&&rx.Error==null,"Transport threads healthy");
  }
  Console.WriteLine("{\"passed\":true,\"checks\":"+checks+",\"nativeSrtp\":true,\"udpLoopback\":true,\"headsetValidated\":false}");
 }
}
