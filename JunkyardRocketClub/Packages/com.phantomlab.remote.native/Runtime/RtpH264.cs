using System;
using System.Collections.Generic;
using System.IO;
namespace PhantomLab.Remote.Native
{
    public sealed class EncodedVideoFrame
    {
        public byte[] bytes;public long ptsUs;public uint id;public bool keyframe;public VideoFrameView view;
    }
    public sealed class VideoFrameView
    {
        public uint origin,trackingSequence;public float x,y,z,w=1;
        public bool Valid=>float.IsFinite(x)&&float.IsFinite(y)&&float.IsFinite(z)&&float.IsFinite(w)&&Math.Abs(x*x+y*y+z*z+w*w-1)<.01f;
        public bool Same(VideoFrameView b)=>b!=null&&origin==b.origin&&trackingSequence==b.trackingSequence&&x==b.x&&y==b.y&&z==b.z&&w==b.w;
    }
    // RFC 6184 single NAL and FU-A. Private RTP extension binds each access unit's
    // frame ID, original microsecond PTS and bounded fragment indices atomically.
    public static class RtpH264
    {
        public const int Header=36,ViewHeader=64,Payload=1100,MaxFrame=4*1024*1024,MaxPackets=4096;
        public static ushort U16(byte[] b,int p)=>(ushort)((b[p]<<8)|b[p+1]);
        public static uint U32(byte[] b,int p)=>((uint)U16(b,p)<<16)|U16(b,p+2);
        public static void Put16(byte[] b,int p,int v){b[p]=(byte)(v>>8);b[p+1]=(byte)v;}
        public static void Put32(byte[] b,int p,uint v){Put16(b,p,(int)(v>>16));Put16(b,p+2,(int)v);}
        static void PutFloat(byte[] b,int offset,float value)=>Put32(b,offset,unchecked((uint)BitConverter.SingleToInt32Bits(value)));
        static float Float(byte[] b,int offset)=>BitConverter.Int32BitsToSingle(unchecked((int)U32(b,offset)));
        public static List<byte[]> Nals(byte[] frame)
        {
            if(frame==null||frame.Length>MaxFrame)throw new InvalidDataException("Invalid H.264 access unit.");
            var result=new List<byte[]>();int start=-1;
            for(int i=0;i+2<frame.Length;)
            {
                int prefix=frame[i]==0&&frame[i+1]==0?(frame[i+2]==1?3:i+3<frame.Length&&frame[i+2]==0&&frame[i+3]==1?4:0):0;
                if(prefix==0){i++;continue;}if(start>=0&&i>start){var n=new byte[i-start];Buffer.BlockCopy(frame,start,n,0,n.Length);result.Add(n);}start=i+prefix;i=start;
            }
            if(start>=0&&start<frame.Length){var n=new byte[frame.Length-start];Buffer.BlockCopy(frame,start,n,0,n.Length);result.Add(n);}
            if(result.Count==0)throw new InvalidDataException("Missing Annex B NAL units.");return result;
        }
        public static List<byte[]> Packetize(EncodedVideoFrame frame,uint ssrc,ref ushort sequence)
        {
            if(frame.ptsUs<0||frame.view!=null&&!frame.view.Valid)throw new InvalidDataException("Invalid video timestamp.");
            var payloads=new List<byte[]>();
            foreach(var nal in Nals(frame.bytes))
            {
                int type=nal[0]&31;if(type<1||type>23||(nal[0]&128)!=0)throw new InvalidDataException("Invalid H.264 NAL type.");
                if(nal.Length<=Payload){payloads.Add(nal);continue;}
                for(int offset=1;offset<nal.Length;)
                {int count=Math.Min(Payload-2,nal.Length-offset);var piece=new byte[count+2];piece[0]=(byte)((nal[0]&224)|28);piece[1]=(byte)(type|(offset==1?128:0)|(offset+count==nal.Length?64:0));Buffer.BlockCopy(nal,offset,piece,2,count);payloads.Add(piece);offset+=count;}
            }
            if(payloads.Count>MaxPackets)throw new InvalidDataException("Video fragment limit exceeded.");
            int header=frame.view==null?Header:ViewHeader;var packets=new List<byte[]>(payloads.Count);
            for(int i=0;i<payloads.Count;i++)
            {
                var b=new byte[header+payloads[i].Length];b[0]=0x90;b[1]=(byte)(96|(i==payloads.Count-1?128:0));Put16(b,2,sequence++);Put32(b,4,unchecked((uint)(frame.ptsUs*9/100)));Put32(b,8,ssrc);
                Put16(b,12,0x504c);Put16(b,14,(header-16)/4);Put32(b,16,frame.id);Put32(b,20,(uint)((ulong)frame.ptsUs>>32));Put32(b,24,(uint)frame.ptsUs);Put16(b,28,i);Put16(b,30,payloads.Count);Put32(b,32,frame.view==null?1u:2u);
                if(frame.view!=null){Put32(b,36,frame.view.origin);Put32(b,40,frame.view.trackingSequence);Put32(b,44,1);PutFloat(b,48,frame.view.x);PutFloat(b,52,frame.view.y);PutFloat(b,56,frame.view.z);PutFloat(b,60,frame.view.w);}
                Buffer.BlockCopy(payloads[i],0,b,header,payloads[i].Length);packets.Add(b);
            }
            return packets;
        }
        sealed class Pending
        {public uint id;public long pts;public double started;public byte[][] pieces;public int received;public VideoFrameView view;}
        public sealed class Reassembler
        {
            readonly Dictionary<uint,Pending> frames=new Dictionary<uint,Pending>();
            uint newest;bool hasNewest;
            public int LostFrames {get;private set;}
            public bool NeedsKeyframe {get;private set;}=true;
            public int PendingCount=>frames.Count;
            public EncodedVideoFrame Push(byte[] b,int length,uint ssrc,double now)
            {
                Expire(now);
                if(b==null||length>b.Length||length<Header+1||b[0]!=0x90||(b[1]&127)!=96||U32(b,8)!=ssrc||U16(b,12)!=0x504c)return null;
                uint version=U32(b,32);int header=version==1?Header:version==2?ViewHeader:0;
                if(header==0||length<=header||length>header+Payload||U16(b,14)!=(header-16)/4)return null;
                VideoFrameView view=null;if(version==2){if(U32(b,44)!=1)return null;view=new VideoFrameView{origin=U32(b,36),trackingSequence=U32(b,40),x=Float(b,48),y=Float(b,52),z=Float(b,56),w=Float(b,60)};if(!view.Valid)return null;}
                uint id=U32(b,16);long pts=(long)(((ulong)U32(b,20)<<32)|U32(b,24));int index=U16(b,28),count=U16(b,30);
                if(pts<0||count<1||count>MaxPackets||index>=count||((b[1]&128)!=0)!=(index==count-1)||U32(b,4)!=unchecked((uint)(pts*9/100)))return null;
                if(hasNewest&&!RemoteWire.Newer(id,newest))return null;
                if(!frames.TryGetValue(id,out var p))
                {
                    if(frames.Count>=3){uint oldest=0;double time=double.MaxValue;foreach(var item in frames)if(item.Value.started<time){oldest=item.Key;time=item.Value.started;}frames.Remove(oldest);LostFrames++;NeedsKeyframe=true;}
                    p=new Pending{id=id,pts=pts,view=view,started=now,pieces=new byte[count][]};frames.Add(id,p);
                }
                if(p.pts!=pts||p.pieces.Length!=count||(p.view==null)!=(view==null)||p.view!=null&&!p.view.Same(view))return null;
                if(p.pieces[index]!=null)return null;
                p.pieces[index]=new byte[length-header];Buffer.BlockCopy(b,header,p.pieces[index],0,length-header);p.received++;
                if(p.received!=count)return null;
                frames.Remove(id);
                using var output=new MemoryStream();bool fragmented=false,key=false;int fragmentNal=0;
                foreach(var piece in p.pieces)
                {
                    int type=piece[0]&31;
                    if(type==28)
                    {
                        if(piece.Length<3)return Reject();bool start=(piece[1]&128)!=0,end=(piece[1]&64)!=0;
                        int currentNal=(piece[0]&224)|(piece[1]&31);
                        if((piece[0]&128)!=0||start==fragmented||start&&end||(piece[1]&32)!=0||(!start&&currentNal!=fragmentNal))return Reject();
                        if(start){int nal=currentNal;fragmentNal=nal;if((nal&31)<1||(nal&31)>23)return Reject();output.Write(new byte[]{0,0,0,1,(byte)nal},0,5);key|=(nal&31)==5;fragmented=true;}
                        output.Write(piece,2,piece.Length-2);if(end)fragmented=false;
                    }
                    else
                    {if(fragmented||type<1||type>23||(piece[0]&128)!=0)return Reject();output.Write(new byte[]{0,0,0,1},0,4);output.Write(piece,0,piece.Length);key|=type==5;}
                    if(output.Length>MaxFrame)return Reject();
                }
                if(fragmented)return Reject();
                if(hasNewest&&id!=unchecked(newest+1)){LostFrames++;NeedsKeyframe=true;}
                if(NeedsKeyframe&&!key)return null;if(key)NeedsKeyframe=false;
                newest=id;hasNewest=true;var older=new List<uint>();foreach(var f in frames)if(!RemoteWire.Newer(f.Key,id))older.Add(f.Key);foreach(uint f in older)frames.Remove(f);
                return new EncodedVideoFrame{bytes=output.ToArray(),id=id,ptsUs=pts,keyframe=key,view=p.view};
            }
            EncodedVideoFrame Reject(){LostFrames++;NeedsKeyframe=true;return null;}
            public void Expire(double now){var old=new List<uint>();foreach(var p in frames)if(now-p.Value.started>.1)old.Add(p.Key);foreach(uint id in old){frames.Remove(id);LostFrames++;NeedsKeyframe=true;}}
        }
    }
}
