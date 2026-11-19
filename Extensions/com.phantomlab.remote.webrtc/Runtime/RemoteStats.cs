using System.Collections;
using UnityEngine;
using Unity.WebRTC;

namespace PhantomLab.Remote
{
    public sealed class RemoteStats : MonoBehaviour
    {
        public RemotePeer peer;
        public double EncodedFps {get;private set;}
        public double DecodedFps {get;private set;}
        public string Encoder {get;private set;}
        public string Decoder {get;private set;}
        public double EncodeMilliseconds {get;private set;}
        public double DecodeMilliseconds {get;private set;}
        public int PacketsLost {get;private set;}
        public uint EncodedFrames {get;private set;}
        public uint DecodedFrames {get;private set;}
        uint oldEncoded,oldDecoded;double oldEncodeTime,oldDecodeTime;
        long encodedTimestamp,decodedTimestamp;
        RTCPeerConnection sampledConnection;
        void Start()=>StartCoroutine(Sample());
        IEnumerator Sample()
        {
            while(true)
            {
                yield return new WaitForSecondsRealtime(1);
                if(!peer||peer.Connection==null||peer.State!=RemoteState.Connected)continue;
                if(sampledConnection!=peer.Connection){sampledConnection=peer.Connection;oldEncoded=oldDecoded=0;oldEncodeTime=oldDecodeTime=0;encodedTimestamp=decodedTimestamp=0;}
                var op=peer.Connection.GetStats();yield return op;if(op.IsError)continue;
                using var report=op.Value;
                foreach(var value in report.Stats.Values)
                {
                    if(value is RTCOutboundRTPStreamStats outbound&&outbound.kind=="video")
                    {
                        uint count=outbound.framesEncoded-oldEncoded;EncodedFrames=outbound.framesEncoded;EncodedFps=encodedTimestamp==0?outbound.framesPerSecond:count*1000000d/(outbound.Timestamp-encodedTimestamp);Encoder=outbound.encoderImplementation;encodedTimestamp=outbound.Timestamp;
                        EncodeMilliseconds=count==0?0:(outbound.totalEncodeTime-oldEncodeTime)*1000/count;oldEncodeTime=outbound.totalEncodeTime;oldEncoded=outbound.framesEncoded;
                    }
                    if(value is RTCInboundRTPStreamStats inbound&&inbound.kind=="video")
                    {
                        uint count=inbound.framesDecoded-oldDecoded;DecodedFrames=inbound.framesDecoded;DecodedFps=decodedTimestamp==0?inbound.framesPerSecond:count*1000000d/(inbound.Timestamp-decodedTimestamp);Decoder=inbound.decoderImplementation;decodedTimestamp=inbound.Timestamp;
                        DecodeMilliseconds=count==0?0:(inbound.totalDecodeTime-oldDecodeTime)*1000/count;oldDecodeTime=inbound.totalDecodeTime;oldDecoded=inbound.framesDecoded;PacketsLost=inbound.packetsLost;
                    }
                }
            }
        }
    }
}
