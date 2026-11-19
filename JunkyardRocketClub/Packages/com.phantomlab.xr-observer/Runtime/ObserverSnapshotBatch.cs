using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using XRObserver.Transport;
namespace XRObserver
{
    // A send transaction: construction/validation never changes the live image
    // baseline. Commit only after every ordered TLS write has completed.
    public sealed class ObserverSnapshotBatch
    {
        readonly Dictionary<string,string> staged;
        public readonly string Manifest;
        public readonly string[] Messages;
        public int ImageCharacters {get;private set;}
        public ObserverSnapshotBatch(string session,ObserverSnapshot[] frames,Dictionary<string,string> sent,string previousManifest,int imageBudget=393216,int imageRound=0)
        {
            Manifest=string.Join("\n",frames.Select(f=>$"{f.sourceId}/{f.streamId}/{f.referenceId}/{f.calibrationId}/{f.physicalReference}/{f.sourceWorldSpace}"));
            staged=Manifest==previousManifest?new Dictionary<string,string>(sent):new Dictionary<string,string>();
            var messages=new List<string>{JsonUtility.ToJson(new ObserverWireMessage{type="sources",session=session,sources=frames.Select(f=>f.sourceId).ToArray()})};
            int remaining=Math.Max(0,imageBudget);
            for(int step=0;step<frames.Length;step++)
            {
                var frame=frames[(Math.Max(0,imageRound)%frames.Length+step)%frames.Length];
                string json=JsonUtility.ToJson(new ObserverWireMessage{type="snapshot",session=session,snapshot=ObserverImageTransfer.Delta(frame,staged,ref remaining,imageRound/Math.Max(1,frames.Length))});
                if(Encoding.UTF8.GetByteCount(json)>ObserverProtocol.MaxPacketBytes)throw new InvalidOperationException("Observer snapshot exceeds the packet budget");
                messages.Add(json);
            }
            ImageCharacters=Math.Max(0,imageBudget)-remaining;Messages=messages.ToArray();
        }
        public void Commit(Dictionary<string,string> sent)
        {sent.Clear();foreach(var entry in staged)sent.Add(entry.Key,entry.Value);}
    }
}
