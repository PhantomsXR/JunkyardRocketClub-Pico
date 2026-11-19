using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace XRObserver
{
    // Optional read-only imagery uses the same authenticated snapshot stream.
    [Serializable]public sealed class ObserverImageFrame
    {
        public int width,height;public string hash,png;
        public bool Empty=>width==0&&height==0&&string.IsNullOrEmpty(hash)&&string.IsNullOrEmpty(png);
        public bool Valid()
        {
            if(width<=0||height<=0||width>1024||height>1024||hash?.Length!=64||!hash.All(Uri.IsHexDigit))return false;
            if(string.IsNullOrEmpty(png))return true;if(png.Length<32||png.Length>262144||ObserverProtocol.Hash(png)!=hash)return false;
            Span<byte> header=stackalloc byte[24];if(!Convert.TryFromBase64Chars(png.AsSpan(0,32),header,out int count)||count!=24)return false;
            return header[0]==137&&header[1]==80&&header[2]==78&&header[3]==71&&header[4]==13&&header[5]==10&&header[6]==26&&header[7]==10&&header[12]==73&&header[13]==72&&header[14]==68&&header[15]==82&&
                ((header[16]<<24)|(header[17]<<16)|(header[18]<<8)|header[19])==width&&((header[20]<<24)|(header[21]<<16)|(header[22]<<8)|header[23])==height;
        }
    }
    public static class ObserverImageTransfer
    {
        static ObserverSnapshot Copy(ObserverSnapshot value,ObserverEntityState[] entities)=>new ObserverSnapshot{sourceId=value.sourceId,streamId=value.streamId,sequence=value.sequence,hasCaptureTime=value.hasCaptureTime,captureTime=value.captureTime,referenceId=value.referenceId,calibrationId=value.calibrationId,physicalReference=value.physicalReference,sourceReferenceRotation=value.sourceReferenceRotation,sourceWorldSpace=value.sourceWorldSpace,worldOriginPosition=value.worldOriginPosition,worldOriginRotation=value.worldOriginRotation,hasContentOrientation=value.hasContentOrientation,contentRotationInReference=value.contentRotationInReference,events=value.events,entities=entities};
        static ObserverEntityState Copy(ObserverEntityState value,ObserverImageFrame image)=>new ObserverEntityState{id=value.id,visualKey=value.visualKey,variant=value.variant,payload=value.payload,visible=value.visible,position=value.position,rotation=value.rotation,scale=value.scale,image=image};
        public static ObserverSnapshot Delta(ObserverSnapshot frame,Dictionary<string,string> sent)
        {int budget=int.MaxValue;return Delta(frame,sent,ref budget);}
        // The caller supplies a staging baseline. Deferred images keep their
        // descriptor, but are not acknowledged until their actual pixels fit.
        public static ObserverSnapshot Delta(ObserverSnapshot frame,Dictionary<string,string> sent,ref int imageCharacters,int startIndex=0)
        {
            if(sent.Count>4096)sent.Clear();
            string prefix=frame.sourceId+"\0";string Key(ObserverEntityState e)=>prefix+frame.streamId+"\0"+e.id+"\0"+(e.variant??"");
            var current=new HashSet<string>(frame.entities.Where(e=>e.image!=null&&!e.image.Empty).Select(Key));
            foreach(var key in sent.Keys.Where(k=>k.StartsWith(prefix,StringComparison.Ordinal)&&!current.Contains(k)).ToArray())sent.Remove(key);
            var entities=new ObserverEntityState[frame.entities.Length];
            for(int step=0;step<entities.Length;step++)
            {
                int i=(Math.Max(0,startIndex)%entities.Length+step)%entities.Length;
                var e=frame.entities[i];entities[i]=e;if(e.image==null||e.image.Empty)continue;string key=Key(e);
                bool known=sent.TryGetValue(key,out string hash)&&hash==e.image.hash;
                if(!known&&!string.IsNullOrEmpty(e.image.png)&&e.image.png.Length<=imageCharacters)
                {imageCharacters-=e.image.png.Length;sent[key]=e.image.hash;}
                else entities[i]=Copy(e,new ObserverImageFrame{width=e.image.width,height=e.image.height,hash=e.image.hash});
            }
            return Copy(frame,entities);
        }
        public static ObserverSnapshot Restore(ObserverSnapshot frame,ObserverSnapshot previous)
        {
            if(!frame.SameStream(previous))return frame;
            return Copy(frame,frame.entities.Select(e=>
            {
                if(e.image==null||e.image.Empty||!string.IsNullOrEmpty(e.image.png))return e;
                var prior=previous.entities.FirstOrDefault(p=>p.id==e.id&&(p.variant??"")==(e.variant??""))?.image;
                return prior?.hash==e.image.hash?Copy(e,prior):e;
            }).ToArray());
        }
        // A viewer may receive several complete pose snapshots before its next
        // render. Restore image baselines and retain bounded one-shot events
        // before replacing the old pose with the newest one.
        public static ObserverSnapshot Coalesce(ObserverSnapshot frame,ObserverSnapshot previous)
        {
            var restored=Restore(frame,previous);
            if(!frame.SameStream(previous))return restored;
            var copy=Copy(restored,restored.entities);
            copy.events=previous.events.Concat(frame.events).GroupBy(e=>e.sequence).Select(g=>g.Last()).OrderByDescending(e=>e.sequence).Take(ObserverProtocol.MaxEvents).OrderBy(e=>e.sequence).ToArray();
            return copy;
        }
    }
}
