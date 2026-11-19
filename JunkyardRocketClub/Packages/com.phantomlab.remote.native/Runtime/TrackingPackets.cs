using System;
using System.Collections.Generic;
using System.IO;
namespace PhantomLab.Remote.Native
{
    // Complete tracking snapshots, split below the LAN MTU. This RTP stream uses
    // the authenticated feedback SSRC and its own sequence space (separate from SRTCP).
    public static class TrackingPackets
    {
        public const int Header=16,Payload=1100,MaxBytes=RemoteWire.MaxPacket;
        public static List<byte[]> Encode(byte[] snapshot,uint ssrc,ref ushort packetSequence)
        {
            if(snapshot==null||snapshot.Length<13||snapshot.Length>MaxBytes||snapshot[0]!=RemoteWire.Tracking)throw new InvalidDataException("Invalid tracking snapshot.");
            uint frame=(uint)(snapshot[5]|snapshot[6]<<8|snapshot[7]<<16|snapshot[8]<<24);
            int count=(snapshot.Length+Payload-1)/Payload;var result=new List<byte[]>(count);
            for(int i=0;i<count;i++){int size=Math.Min(Payload,snapshot.Length-i*Payload);var b=new byte[Header+size];b[0]=0x80;b[1]=(byte)(97|(i==count-1?128:0));RtpH264.Put16(b,2,packetSequence++);RtpH264.Put32(b,4,frame);RtpH264.Put32(b,8,ssrc);RtpH264.Put16(b,12,i);RtpH264.Put16(b,14,count);Buffer.BlockCopy(snapshot,i*Payload,b,Header,size);result.Add(b);}return result;
        }
        public sealed class Reassembler
        {
            uint assembling,delivered;bool hasAssembly,hasDelivered;byte[][] pieces;int received;double began;
            public byte[] Push(byte[] b,int size,uint ssrc,double now)
            {
                if(b==null||size>b.Length||size<=Header||size>Header+Payload||b[0]!=0x80||(b[1]&127)!=97||RtpH264.U32(b,8)!=ssrc)return null;
                uint id=RtpH264.U32(b,4);int index=RtpH264.U16(b,12),count=RtpH264.U16(b,14);
                if(count<1||count>(MaxBytes+Payload-1)/Payload||index>=count||((b[1]&128)!=0)!=(index==count-1)||hasDelivered&&!RemoteWire.Newer(id,delivered))return null;
                if(hasAssembly&&now-began>.1){hasAssembly=false;pieces=null;}
                if(!hasAssembly||RemoteWire.Newer(id,assembling)){assembling=id;pieces=new byte[count][];received=0;began=now;hasAssembly=true;}
                if(id!=assembling||pieces.Length!=count||pieces[index]!=null)return null;
                pieces[index]=new byte[size-Header];Buffer.BlockCopy(b,Header,pieces[index],0,size-Header);received++;
                if(received!=count)return null;
                int length=0;foreach(var piece in pieces)length+=piece.Length;if(length>MaxBytes){hasAssembly=false;return null;}
                var snapshot=new byte[length];int offset=0;foreach(var piece in pieces){Buffer.BlockCopy(piece,0,snapshot,offset,piece.Length);offset+=piece.Length;}
                hasAssembly=false;pieces=null;
                if(length<13||snapshot[0]!=RemoteWire.Tracking||(uint)(snapshot[5]|snapshot[6]<<8|snapshot[7]<<16|snapshot[8]<<24)!=id)return null;
                delivered=id;hasDelivered=true;return snapshot;
            }
        }
    }
}
