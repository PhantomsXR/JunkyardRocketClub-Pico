using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
namespace JunkyardRocketClub.Multiplayer
{
    [Serializable] public sealed class HeightMatchTrack
    {
        public string id,definitionId,partId,parentDefinitionId;
        public float mountHeight,mountRadius;
        public static HeightMatchTrack Capture(WorkshopSession session,WorkshopPart part,string id)
        {
            var graph=session.heightWorkshop.Build;string nodeId=graph.PartId(part);BuildNode node=null,parent=null;
            foreach(var candidate in graph.Nodes)if(candidate.instanceId==nodeId)node=candidate;
            if(node!=null&&node.parentId!="root")foreach(var candidate in graph.Nodes)if(candidate.instanceId==node.parentId)parent=candidate;
            var bottle=parent!=null?graph.Definition(parent):session.bottle.definition;
            return new HeightMatchTrack{id=id,definitionId=part.definition.id,partId=session.MaterialPartId(part),
                parentDefinitionId=bottle.id,mountHeight=part==session.bottle?0:part.assemblyPosition.y-(parent!=null?graph.Position(parent).y:0),
                mountRadius=part.definition.kind==PartKind.Fin?(node!=null?WorkshopPolishedArt.BottleRadius(bottle)+.004f:.067f):0};
        }
    }
    [Serializable] public sealed class HeightMatchPose {public Vector3 position;public Quaternion rotation;public bool visible=true,detached;public float liquid;}
    [Serializable] public sealed class HeightMatchFrame {public float time,height,waterThrust,gasThrust;public HeightMatchPose[] poses;}
    [Serializable] public sealed class HeightMatchReplay
    {
        public RocketWeatherSnapshot weather;public string weatherHash;
        public string rootTape;
        public Vector3 origin;
        public string runId,inputHash,version=HeightMatchRules.Version;
        public int score;public float peak,duration;public string failure;
        public HeightMatchTrack[] tracks;
        public List<HeightMatchFrame> frames=new List<HeightMatchFrame>();
        public List<FlightEvent> events=new List<FlightEvent>();
        public HeightMatchFrame At(float time)
        {if(frames.Count==0)throw new InvalidDataException("Empty replay");int low=0,high=frames.Count-1;while(low<high){int mid=(low+high+1)/2;if(frames[mid].time<=time)low=mid;else high=mid-1;}return frames[low];}
    }
    // No native Mesh/Material references and no JsonUtility allocation per animation frame.
    // Size/count limits are applied before allocating or decompressing untrusted network input.
    public static class HeightMatchReplayCodec
    {
        public const int MaxCompressed=4*1024*1024,MaxPlain=12*1024*1024;
        public static byte[] Encode(HeightMatchReplay replay)
        {
            Validate(replay);var text=JsonUtility.ToJson(replay);var bytes=System.Text.Encoding.UTF8.GetBytes(text);
            if(bytes.Length>MaxPlain)throw new InvalidDataException("Replay too large");
            using(var output=new MemoryStream()){using(var z=new DeflateStream(output,System.IO.Compression.CompressionLevel.Fastest,true))z.Write(bytes,0,bytes.Length);var result=output.ToArray();if(result.Length>MaxCompressed)throw new InvalidDataException("Compressed replay too large");return result;}
        }
        public static HeightMatchReplay Decode(byte[] payload)
        {
            if(payload==null||payload.Length==0||payload.Length>MaxCompressed)throw new InvalidDataException("Invalid replay size");
            using(var input=new MemoryStream(payload))using(var z=new DeflateStream(input,CompressionMode.Decompress))using(var output=new MemoryStream())
            {var buffer=new byte[8192];int n;while((n=z.Read(buffer,0,buffer.Length))>0){if(output.Length+n>MaxPlain)throw new InvalidDataException("Inflated replay exceeds limit");output.Write(buffer,0,n);}var r=JsonUtility.FromJson<HeightMatchReplay>(System.Text.Encoding.UTF8.GetString(output.ToArray()));Validate(r);return r;}
        }
        public static void Validate(HeightMatchReplay r)
        {
            if(r==null||!RocketWeatherSnapshot.Matches(r.weather,r.weatherHash)||r.version!=HeightMatchRules.Version||string.IsNullOrEmpty(r.runId)||r.runId.Length>128||r.inputHash?.Length!=64||r.tracks==null||r.tracks.Length<1||r.tracks.Length>24||r.frames==null||r.frames.Count<2||r.frames.Count>920||r.events==null||r.events.Count>512||!float.IsFinite(r.duration)||r.duration<=0||r.duration>92||!float.IsFinite(r.peak)||r.score!=HeightMatchRules.Quantize(r.peak))throw new InvalidDataException("Invalid replay manifest");
            if(!string.IsNullOrEmpty(r.rootTape)&&r.rootTape!="R01"&&r.rootTape!="R02")throw new InvalidDataException("Invalid reinforcement");
            if(!float.IsFinite(r.origin.sqrMagnitude)||r.origin.magnitude>100000)throw new InvalidDataException("Invalid replay origin");
            var ids=new HashSet<string>();foreach(var t in r.tracks)if(t==null||string.IsNullOrEmpty(t.id)||t.id.Length>64||!ids.Add(t.id)||!Array.Exists(HeightMatchRules.Pool,p=>p==t.definitionId))throw new InvalidDataException("Invalid replay track");
            foreach(var t in r.tracks)
                if(!float.IsFinite(t.mountHeight)||!float.IsFinite(t.mountRadius)||Mathf.Abs(t.mountHeight)>4||t.mountRadius<0||t.mountRadius>1||(!string.IsNullOrEmpty(t.parentDefinitionId)&&!Array.Exists(HeightMatchRules.Pool,p=>p==t.parentDefinitionId)))throw new InvalidDataException("Invalid replay attachment geometry");
            if(Array.FindAll(r.tracks,t=>t.id=="root"&&t.definitionId.StartsWith("B",StringComparison.Ordinal)).Length!=1)throw new InvalidDataException("Replay requires a main bottle");
            float last=-1;foreach(var f in r.frames)
            {
                if(f==null||!float.IsFinite(f.time)||f.time<=last||f.time>r.duration+.001f||!float.IsFinite(f.height)||f.height<-.6f||f.height>100000||!float.IsFinite(f.waterThrust)||f.waterThrust<0||f.waterThrust>100000||!float.IsFinite(f.gasThrust)||f.gasThrust<0||f.gasThrust>100000||f.poses?.Length!=r.tracks.Length)throw new InvalidDataException("Invalid replay time");last=f.time;
                foreach(var p in f.poses)
                {if(p==null||!float.IsFinite(p.position.sqrMagnitude)||p.position.magnitude>100000||!float.IsFinite(p.liquid)||p.liquid<0||p.liquid>1)throw new InvalidDataException("Invalid replay position");var q=p.rotation;float norm=q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w;if(!float.IsFinite(norm)||norm<.98f||norm>1.02f)throw new InvalidDataException("Invalid replay rotation");}
            }
            if(Mathf.Abs(r.frames[0].time)>.001f||Mathf.Abs(last-r.duration)>.001f)throw new InvalidDataException("Incomplete replay");
            foreach(var e in r.events)if(e==null||e.kind==null||e.kind.Length>64||!float.IsFinite(e.time)||e.time<0||e.time>r.duration+.1f)throw new InvalidDataException("Invalid replay event");
        }
    }
}
